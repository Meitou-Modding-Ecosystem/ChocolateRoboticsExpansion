using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Rocket Pack's boost (docs/armour-models.md "Rocket plate armour"): the first time its wearer runs in a fight, at the enemy or after one who
/// flees, the pack fires for <see cref="BoostSeconds"/> seconds. It lifts the load too: they run <see cref="BoostSpeed"/> faster than they would
/// carrying nothing. It fires once a fight; out of the fight it is ready again. The pack's record gives the rest (athletics, and the penalties to
/// combat). One per world; nothing is saved, so a fight that a save cut short starts again without a boost.
/// </summary>
public sealed class RocketPackSystem : ITickSystem
{
    /// <summary>
    /// The key of the boost's modifier.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".rocket-pack";

    /// <summary>
    /// The share the boost adds to the running speed without a load.
    /// </summary>
    public const float BoostSpeed = 0.3f;

    /// <summary>
    /// How long one boost lasts, in game seconds.
    /// </summary>
    public const float BoostSeconds = 10;

    /// <summary>
    /// The ticks between two looks at one character for a worn pack.
    /// </summary>
    public const int Interval = 60;

    /// <summary>
    /// The least part of the speed a load is taken to leave: a wearer who can hardly move is not shot across the map.
    /// </summary>
    const float LeastLoadFactor = 0.1f;

    /// <summary>
    /// Each wearer: whether the pack has fired in the fight they are in, and the tick their boost ends (0: none running).
    /// </summary>
    readonly Dictionary<CharacterId, (bool Fired, long Until)> _wearers = [];

    /// <summary>
    /// What the boost adds to the running speed range of someone with this race and these stats, whose load leaves <paramref name="load"/> (0 to 1)
    /// of their speed. The game takes the load off the speed after the range, so a plain +30% there is nearly all lost under heavy armour.
    /// </summary>
    public static float ScaleFor(RaceData race, CharacterStats stats, float load)
    {
        float value = Speed.RunValue(race, stats);
        if (value <= Speed.Minimum) return BoostSpeed;

        return ((value - Speed.Minimum) * (1 + BoostSpeed) / Math.Clamp(load, LeastLoadFactor, 1) + Speed.Minimum) / value - 1;
    }

    public void SlowWorld(World world)
    {
        var table = world.Characters;
        for (int slot = (int)(world.Tick % Interval); slot < table.HighWater; slot += Interval)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { } cold) continue;
            var who = table.IdOf(slot);
            bool worn = cold.Inventory?.Backpack?.Record == RocketArmour.PackId;
            if (worn) _wearers.TryAdd(who, (cold.InCombat, 0)); // already fighting when put on: no boost until the next fight
            else if (_wearers.Remove(who, out var gone) && gone.Until != 0) world.Modifiers.ForCharacter(who).RemoveAll(Key);
        }

        foreach (var (who, state) in _wearers.ToList())
        {
            if (!table.TryResolveNext(who, out int at) || !table.Next[at].Alive || table.Cold(at) is not { } cold)
            {
                _wearers.Remove(who);
                continue;
            }

            var next = state with { Fired = state.Fired && cold.InCombat };
            if (cold is { InCombat: true, CombatRunning: true, Race: { } race, Stats: { } stats } && !state.Fired)
            {
                next = (true, world.Tick + (long)MathF.Ceiling(BoostSeconds / world.TickSeconds));
                world.Modifiers.ForCharacter(who).Set(Key, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Scale,
                    ScaleFor(race, stats, cold.Fighter?.EncumbranceFactor ?? 1));
            }
            else if (state.Until != 0 && (world.Tick >= state.Until || !cold.InCombat))
            {
                next = next with { Until = 0 };
                world.Modifiers.ForCharacter(who).RemoveAll(Key);
            }

            if (next != state) _wearers[who] = next;
        }
    }

    /// <summary>
    /// The wearer's boost is running.
    /// </summary>
    public bool Boosting(CharacterId who) => _wearers.TryGetValue(who, out var state) && state.Until != 0;
}
