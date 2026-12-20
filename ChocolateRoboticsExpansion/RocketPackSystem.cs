using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Rocket Pack's boost (docs/armour-models.md "Rocket plate armour"): when its wearer goes into a fight, the pack fires for
/// <see cref="BoostSeconds"/> seconds and adds <see cref="BoostSpeed"/> to running speed, to catch someone running away. It fires once a fight;
/// out of the fight it is ready again. The pack's record gives the rest (athletics, and the penalties to combat). One per world; nothing is saved,
/// so a fight that a save cut short starts again without a boost.
/// </summary>
public sealed class RocketPackSystem : ITickSystem
{
    /// <summary>
    /// The key of the boost's modifier.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".rocket-pack";

    /// <summary>
    /// The share of running speed the boost adds.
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
    /// Each wearer: whether they were in a fight at the last tick, and the tick their boost ends (0: none running).
    /// </summary>
    readonly Dictionary<CharacterId, (bool Fighting, long Until)> _wearers = [];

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

            var next = state with { Fighting = cold.InCombat };
            if (cold.InCombat && !state.Fighting)
            {
                next = next with { Until = world.Tick + (long)MathF.Ceiling(BoostSeconds / world.TickSeconds) };
                world.Modifiers.ForCharacter(who).Set(Key, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Scale, BoostSpeed);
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
