using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// What the two great helm sets do, worn as cuirass and greaves (docs/exoskeletons.md "Abilities"): the Holy Redeemer heals a downed squadmember near its wearer up
/// to a little health, and the Unholy Defiler mends its wearer's worst part when an enemy near them is knocked out. Each at most once a minute.
/// None of it is saved.
/// </summary>
public sealed class SetHealingSystem(RoboticsSettings settings) : ITickSystem
{
    /// <summary>
    /// The seconds after an ability works before it can again.
    /// </summary>
    public const float Cooldown = 60;

    /// <summary>
    /// How far both look: 10 metres, in the game's units.
    /// </summary>
    public const float Radius = 100;

    /// <summary>
    /// The health the Redeemer brings every part of a downed squadmember up to.
    /// </summary>
    public const float RedeemedHealth = 10;

    /// <summary>
    /// How long the Redeemer's healing takes, in seconds.
    /// </summary>
    public const float RedeemSeconds = 20;

    public const float RedeemedBlood = 26;

    /// <summary>
    /// The health the Defiler gives its wearer's worst part.
    /// </summary>
    public const float DefiledHealth = 10;

    public const float DefiledCooldown = 30;

    /// <summary>
    /// The ticks between two looks at one character for a worn set, and between two looks round a wearer.
    /// </summary>
    const int Find = 60, Look = 15;

    /// <summary>
    /// One healing under way: each part and the health it gets a tick, until <see cref="Until"/>.
    /// </summary>
    sealed record Mending(CharacterId Patient, (int Part, float PerTick)[] Parts, long Until);

    sealed class Wearer
    {
        public long ReadyAt;
        public Mending? Mending;

        /// <summary>
        /// The enemies near a Defiler wearer who were up at the last look.
        /// </summary>
        public readonly HashSet<CharacterId> Up = [];
    }

    readonly Dictionary<CharacterId, Wearer> _wearers = [];

    public void SlowWorld(World world)
    {
        var table = world.Characters;
        for (int slot = (int)(world.Tick % Find); slot < table.HighWater; slot += Find)
        {
            if (table.Next[slot].Alive && table.Cold(slot) is { } cold && SetOf(cold) is not null) _wearers.TryAdd(table.IdOf(slot), new Wearer());
        }

        foreach (var (who, wearer) in _wearers.ToList())
        {
            if (!table.TryResolveNext(who, out int at) || table.Cold(at) is not { Medical: { } medical } cold)
            {
                _wearers.Remove(who);
                continue;
            }

            if (wearer.Mending is { } mending) Mend(world, wearer, mending);
            if (world.Tick % Look != 0) continue;

            if (SetOf(cold) is not { } set || medical.Incapacitated || !ExoskeletonSystem.Powered(settings, cold))
            {
                wearer.Up.Clear();
                continue;
            }

            if (set == RedeemerArmour.RedeemerCuirassId) Redeem(world, wearer, at, cold);
            else Defile(world, wearer, at, cold, medical);
        }
    }

    /// <summary>
    /// The cuirass of the Redeemer or Defiler set whose cuirass and greaves <paramref name="cold"/> wears; null without one.
    /// </summary>
    static string? SetOf(CharacterCold cold)
    {
        if (cold.Inventory is not { } worn) return null;

        foreach (var item in worn.Items)
        {
            if (item.Section == "armour" && (item.Record == RedeemerArmour.RedeemerCuirassId || item.Record == RedeemerArmour.DefilerCuirassId))
                return ArmourSets.Worn(worn, item.Record) ? item.Record : null;
        }

        return null;
    }

    static bool Near(World world, int a, int b) =>
        Vector3.DistanceSquared(world.Characters.Next[a].Position, world.Characters.Next[b].Position) <= Radius * Radius;

    /// <summary>
    /// Starts healing the first downed squadmember near the wearer who has a part under <see cref="RedeemedHealth"/>.
    /// </summary>
    static void Redeem(World world, Wearer wearer, int at, CharacterCold cold)
    {
        if (wearer.Mending is not null || world.Tick < wearer.ReadyAt) return;

        var table = world.Characters;

        // one ally: whoever is out cold first, then the worst wounded
        int patient = -1;
        (bool Up, float Health) worst = default;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (slot == at || !table.Next[slot].Alive || table.Cold(slot) is not { Medical: { Dead: false } hurt } other
                || other.Faction != cold.Faction || !Near(world, at, slot))
                continue;

            float lowest = RedeemedHealth;
            foreach (var part in hurt.Parts)
                if (part.Limb == LimbState.Original) lowest = MathF.Min(lowest, Health(part));
            var found = (!hurt.Unconscious, lowest);
            if (lowest < RedeemedHealth && (patient < 0 || found.CompareTo(worst) < 0)) (patient, worst) = (slot, found);
        }

        if (patient < 0) return;

        var body = table.Cold(patient)!.Medical!;
        float ticks = MathF.Ceiling(RedeemSeconds / world.TickSeconds);
        var parts = Enumerable.Range(0, body.Parts.Count)
            .Where(k => body.Parts[k] is { Limb: LimbState.Original } p && Health(p) < RedeemedHealth)
            .Select(k => (k, (RedeemedHealth - Health(body.Parts[k])) / ticks))
            .ToArray();

        wearer.Mending = new Mending(table.IdOf(patient), parts, world.Tick + (long)ticks);
        wearer.ReadyAt = world.Tick + (long)MathF.Ceiling(Cooldown / world.TickSeconds);
        world.SystemOf<FlareSystem>()?.Add(world, FlareKind.Redeem, table.IdOf(at));
    }

    /// <summary>
    /// What the health panel shows for a part: stun counts against it as much as a cut does.
    /// </summary>
    static float Health(HealthPart part) => part.Flesh - part.Stun + part.Rig;

    static void Mend(World world, Wearer wearer, Mending mending)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(mending.Patient, out int at) || table.Cold(at) is not { Medical: { Dead: false } hurt })
        {
            wearer.Mending = null;
            return;
        }

        bool last = world.Tick >= mending.Until;
        foreach (var (k, step) in mending.Parts)
        {
            var part = hurt.Parts[k];
            float missing = RedeemedHealth - Health(part);
            if (part.Limb != LimbState.Original || missing <= 0) continue;

            float gain = last ? missing : MathF.Min(missing, step);
            float stun = MathF.Min(part.Stun, gain);
            part.Stun -= stun;
            part.Flesh += gain - stun;
        }

        if (!last) return;

        wearer.Mending = null;
        if (!hurt.Unconscious) return;

        // on their feet again, with blood enough not to drop at once
        hurt.Blood = MathF.Max(hurt.Blood, RedeemedBlood);
        if (hurt.WakeUp()) table.Next[at].Velocity = Vector3.Zero;
    }

    /// <summary>
    /// Heals the wearer's worst part when an enemy near them, up at the last look, has been knocked out.
    /// </summary>
    static void Defile(World world, Wearer wearer, int at, CharacterCold cold, MedicalState medical)
    {
        var table = world.Characters;
        bool fell = false;
        foreach (var other in wearer.Up.ToList())
        {
            if (table.TryResolveNext(other, out int slot) && table.Cold(slot)?.Medical is { } m && !m.Incapacitated) continue;

            wearer.Up.Remove(other);
            fell |= table.TryResolveNext(other, out int down) && table.Cold(down)?.Medical is { Unconscious: true, Dead: false };
        }

        if (fell && world.Tick >= wearer.ReadyAt && Worst(medical) is { } worst)
        {
            worst.Flesh = MathF.Min(worst.MaxHp, worst.Flesh + DefiledHealth);
            wearer.ReadyAt = world.Tick + (long)MathF.Ceiling(DefiledCooldown / world.TickSeconds);
            world.SystemOf<FlareSystem>()?.Add(world, FlareKind.Defile, table.IdOf(at));
        }

        if (world.SystemOf<CombatSystem>() is not { } combat) return;

        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (slot != at && table.Next[slot].Alive && table.Cold(slot) is { Medical.Incapacitated: false } other && other.Faction != cold.Faction
                && Near(world, at, slot) && combat.IsEnemyOf(world, slot, other, at, cold.Faction))
                wearer.Up.Add(table.IdOf(slot));
        }
    }

    /// <summary>
    /// The part with the least of its health left; null when none is hurt.
    /// </summary>
    static HealthPart? Worst(MedicalState medical) =>
        medical.Parts.Where(p => p.Limb == LimbState.Original && p.Flesh < p.MaxHp).MinBy(p => p.Flesh / MathF.Max(p.MaxHp, 1));
}
