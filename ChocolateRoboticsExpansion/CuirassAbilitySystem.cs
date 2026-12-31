using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// What four powered sets do in a fight, worn as cuirass and greaves (docs/exoskeletons.md "Abilities"): the Berserker's strike, which every half minute doubles the next
/// attack that lands and carries it to the enemies around the struck one; the Hatamoto's blows, which may stagger everyone round; the Chosen Plate's blows, which cannot be blocked; and the Storm Raider's
/// counter, which may stagger whoever's blow did it no harm, for a point of damage. None is saved: a strike is ready again after a load.
/// </summary>
public sealed class CuirassAbilitySystem(RoboticsSettings settings)
    : ITickSystem, ICombatHitFilter, ICombatDefenceFilter, ICombatDefenceObserver, IBlowReactionFilter, ICombatSpeedFilter, ISnapshotSource
{
    /// <summary>
    /// The seconds after a Berserker strike before the next.
    /// </summary>
    public const float StrikeCooldown = 30;

    /// <summary>
    /// How far round the struck one the strike reaches: 2 metres, in the game's units.
    /// </summary>
    public const float StrikeRadius = 20;

    /// <summary>
    /// What the strike multiplies the damage by.
    /// </summary>
    public const float StrikeDamage = 2;

    /// <summary>
    /// What the play rate of a swing that would be the strike is multiplied by: slower, so that it can be seen coming.
    /// </summary>
    public const float StrikeSpeed = 0.8f;

    /// <summary>
    /// The percent chance that a blow which did a Storm Raider cuirass's wearer no harm staggers the one who dealt it.
    /// </summary>
    public const int CounterChance = 10;

    /// <summary>
    /// The blunt damage a Storm Raider's counter deals to the chest of the one it staggers, so the player sees it happen.
    /// </summary>
    public const float CounterDamage = 1;

    /// <summary>
    /// The percent chance that a blow the Hatamoto set lands staggers everyone round its wearer.
    /// </summary>
    public const int ShockChance = 10;

    /// <summary>
    /// How far round the wearer that reaches: 2 metres, in the game's units.
    /// </summary>
    public const float ShockRadius = 20;

    const int SplashEffect = 1, CounterEffect = 2, ShockEffect = 3;

    /// <summary>
    /// One wearer's strike: ready from <see cref="ReadyAt"/>; while <see cref="Sequence"/> is set, that attack is the strike.
    /// </summary>
    sealed class Strike
    {
        public long ReadyAt;
        public int? Sequence;

        /// <summary>
        /// Who the attack already reached, so that the area does not strike them again.
        /// </summary>
        public readonly HashSet<CharacterId> Reached = [];

        public (CharacterId Victim, int Blow, int Technique)? Splash;
    }

    readonly Dictionary<CharacterId, Strike> _strikes = [];

    /// <summary>
    /// Attackers to stagger at the next commit.
    /// </summary>
    readonly List<CharacterId> _counters = [];

    /// <summary>
    /// Whose counter each of those staggers is, to colour its damage number.
    /// </summary>
    readonly Dictionary<CharacterId, CharacterId> _counteredBy = [];

    /// <summary>
    /// Hatamoto wearers whose blow shakes those round them at the next commit.
    /// </summary>
    readonly List<CharacterId> _shocks = [];

    /// <summary>
    /// Whether <paramref name="who"/> wears <paramref name="cuirass"/> and its greaves and the cuirass works.
    /// </summary>
    bool Wears(World world, CharacterId who, string cuirass) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { Inventory: { } worn } cold
        && ArmourSets.Worn(worn, cuirass) && ExoskeletonSystem.Powered(settings, cold);

    /// <summary>
    /// Whether <paramref name="who"/>'s strike is ready or under way.
    /// </summary>
    public bool StrikeReady(World world, CharacterId who) =>
        !_strikes.TryGetValue(who, out var strike) || strike.Sequence is not null || world.Tick >= strike.ReadyAt;

    public float Rate(World world, in CombatSpeedAsk ask) =>
        ask.Kind == CombatSpeedKind.Attack && Telegraphed(world, ask.Character) ? ask.Rate * StrikeSpeed : ask.Rate;

    /// <summary>
    /// Whether an attack of <paramref name="who"/>'s would be the strike.
    /// </summary>
    bool Telegraphed(World world, CharacterId who) => StrikeReady(world, who) && Wears(world, who, SpikeArmour.CuirassId);

    /// <summary>
    /// The attacks under way that would be a strike, as of the last tick; replaced whole when they change.
    /// </summary>
    public BerserkerSwings Swings { get; private set; } = BerserkerSwings.None;

    /// <summary>
    /// Publishes them, for every machine's frame to draw their warning (<see cref="BerserkerWave"/>).
    /// </summary>
    public object? Publish(World world) => Swings;

    void FindSwings(World world, CombatSystem combat)
    {
        var table = world.Characters;
        List<(CharacterId, int)>? found = null;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive) continue;

            var who = table.IdOf(slot);
            var state = combat.StateOf(who);
            if (state.AttackTech >= 0 && Telegraphed(world, who)) (found ??= []).Add((who, state.AttackSeq));
        }

        if (found is null) Swings = BerserkerSwings.None;
        else if (!found.SequenceEqual(Swings.All)) Swings = new BerserkerSwings(found);
    }

    public void HitLanding(World world, ref PendingHit hit)
    {
        if (hit.Source != CombatHitSource.Melee) return;

        if (Roll(world, hit.Attacker, hit.Sequence, hit.Blow) < ShockChance && Wears(world, hit.Attacker, HatamotoArmour.CuirassId)
            && !_shocks.Contains(hit.Attacker))
            _shocks.Add(hit.Attacker);

        if (!Wears(world, hit.Attacker, SpikeArmour.CuirassId) || SameSide(world, hit.Attacker, hit.Victim)) return;

        if (!_strikes.TryGetValue(hit.Attacker, out var strike)) _strikes[hit.Attacker] = strike = new Strike();
        if (strike.Sequence is null)
        {
            if (world.Tick < strike.ReadyAt) return;

            strike.Sequence = hit.Sequence;
            strike.Reached.Clear();
            int technique = world.SystemOf<CombatSystem>()?.StateOf(hit.Attacker).AttackTech ?? -1;
            strike.Splash = technique < 0 ? null : (hit.Victim, hit.Blow, technique);
        }

        if (strike.Sequence != hit.Sequence) return;

        strike.Reached.Add(hit.Victim);
        var p = hit.Packet;
        hit.Packet = p with { Cut = p.Cut * StrikeDamage, Blunt = p.Blunt * StrikeDamage, Pierce = p.Pierce * StrikeDamage, Stun = p.Stun * StrikeDamage };
    }

    public void Defended(World world, in CombatDefence defence)
    {
        // a blow of the strike that was blocked or dodged does not come back as part of the area
        if (_strikes.TryGetValue(defence.Attacker, out var strike) && strike.Sequence == defence.Sequence) strike.Reached.Add(defence.Defender);
        if (defence.Kind == CombatDefenceKind.Blocked) Counter(world, defence.Attacker, defence.Defender, defence.Sequence, defence.Blow);
    }

    public BlowReactionKind Reaction(World world, in BlowReactionAsk ask)
    {
        if (ask.Source == CombatHitSource.Melee && ask.StaggerDamage < 0.5f) Counter(world, ask.Attacker, ask.Victim, ask.Sequence, ask.Blow);
        return ask.Kind;
    }

    void Counter(World world, CharacterId attacker, CharacterId wearer, int sequence, int blow)
    {
        if (Roll(world, wearer, sequence, blow) < CounterChance && Wears(world, wearer, CrabArmour.ChestId) && !SameSide(world, attacker, wearer)
            && !_counters.Contains(attacker))
        {
            _counters.Add(attacker);
            _counteredBy[attacker] = wearer;
        }
    }

    /// <summary>
    /// 0 to 99, the same on every run of the same world.
    /// </summary>
    /// <summary>
    /// Whether two characters are of one faction: no ability harms its wearer's own side.
    /// </summary>
    static bool SameSide(World world, CharacterId a, CharacterId b) =>
        world.Characters.TryResolveNext(a, out int first) && world.Characters.TryResolveNext(b, out int second)
        && world.Characters.Cold(first) is { } one && world.Characters.Cold(second) is { } two && one.Faction == two.Faction;

    static int Roll(World world, CharacterId who, int sequence, int blow)
    {
        ulong x = (ulong)world.Seed ^ ((ulong)world.Tick << 32) ^ ((ulong)(uint)who.Slot << 16) ^ ((ulong)(uint)sequence << 4) ^ (uint)blow;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return (int)((x ^ (x >> 31)) % 100);
    }

    /// <summary>
    /// A block against the Chosen Plate fails (<see cref="UnblockablePatch"/>), so a defender whose pick is one dodges instead, at its dodge chance.
    /// </summary>
    public int Defence(World world, in DefenceChoiceAsk ask)
    {
        if (ask.Technique < 0 || world.SystemOf<CombatSystem>() is not { } combat || combat.Techniques[ask.Technique] is not { IsDodge: false, Animal: 0 }
            || !Unblockable(world, ask.Attacker, ask.Defender))
            return ask.Technique;

        if (Roll(world, ask.Defender, ask.Sequence, ask.Blow) >= ask.DodgeChance) return ask.Technique;

        for (int k = 0; k < combat.Techniques.Count; k++)
        {
            if (combat.Techniques[k] is { IsDodge: true, IsStumbleDodge: false, IsProne: false, Disabled: false, Animal: 0 }) return k;
        }

        return ask.Technique;
    }

    /// <summary>
    /// Whether the blows of <paramref name="attacker"/> cannot be blocked.
    /// </summary>
    public bool Unblockable(World world, CharacterId attacker, CharacterId defender) =>
        Wears(world, attacker, ChosenPlateArmour.CuirassId) && !SameSide(world, attacker, defender);

    public void SlowWorld(World world)
    {
        _counters.RemoveAll(who => !world.Characters.TryResolveNext(who, out _));
        foreach (var who in _counteredBy.Keys.Where(who => !_counters.Contains(who)).ToList()) _counteredBy.Remove(who);
        _shocks.RemoveAll(who => !world.Characters.TryResolveNext(who, out _));
        if (world.SystemOf<CombatSystem>() is not { } combat) return;

        FindSwings(world, combat);
        if (_strikes.Count == 0) return;

        foreach (var (who, strike) in _strikes.ToList())
        {
            if (!world.Characters.TryResolveNext(who, out _))
            {
                _strikes.Remove(who);
                continue;
            }

            // the half minute starts once the attack is over and its area dealt
            if (strike.Sequence is not { } sequence || strike.Splash is not null) continue;
            var state = combat.StateOf(who);
            if (state.AttackSeq == sequence && state.AttackTech >= 0) continue;

            strike.Sequence = null;
            strike.ReadyAt = world.Tick + (long)MathF.Ceiling(StrikeCooldown / world.TickSeconds);
        }
    }

    public void Act(World world, Partition partition, EffectBuffer effects)
    {
        foreach (var (who, strike) in _strikes)
        {
            if (strike.Splash is not null && world.Characters.TryResolveNext(who, out int at) && at >= partition.Start && at < partition.End)
                effects.Emit(at, at, SplashEffect);
        }

        foreach (var who in _shocks)
        {
            if (world.Characters.TryResolveNext(who, out int at) && at >= partition.Start && at < partition.End) effects.Emit(at, at, ShockEffect);
        }

        foreach (var who in _counters)
        {
            if (world.Characters.TryResolveNext(who, out int at) && at >= partition.Start && at < partition.End) effects.Emit(at, at, CounterEffect);
        }
    }

    /// <summary>
    /// Staggers everyone within <see cref="ShockRadius"/> of <paramref name="wearer"/>, friend or foe.
    /// </summary>
    void Shock(World world, CombatSystem combat, int wearer)
    {
        var table = world.Characters;
        if (table.Cold(wearer) is not { } cold) return;

        var at = table.Next[wearer].Position;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (slot == wearer || !table.Next[slot].Alive || Vector3.DistanceSquared(table.Next[slot].Position, at) > ShockRadius * ShockRadius
                || table.Cold(slot) is not { } other || other.Faction == cold.Faction || !combat.IsEnemyOf(world, slot, other, wearer, cold.Faction))
                continue;

            Stagger(world, combat, table.IdOf(slot), slot);
        }
    }

    public void Apply(World world, in Effect effect)
    {
        if (world.SystemOf<CombatSystem>() is not { } combat) return;

        var who = world.Characters.IdOf(effect.Source);
        if (effect.Kind == SplashEffect) Splash(world, combat, who, effect.Source);
        else if (effect.Kind == ShockEffect)
        {
            if (_shocks.Remove(who)) Shock(world, combat, effect.Source);
        }
        else if (_counters.Remove(who) && _counteredBy.Remove(who, out var wearer) && Stagger(world, combat, who, effect.Source))
        {
            Hurt(world, combat, effect.Source, wearer);
        }
    }

    /// <summary>
    /// Lands the strike's blow on every other enemy near the one it struck, through the game's own blow, so armour, reactions and the hit filters
    /// (which double it) apply.
    /// </summary>
    void Splash(World world, CombatSystem combat, CharacterId who, int attacker)
    {
        if (!_strikes.TryGetValue(who, out var strike) || strike is not { Splash: { } splash, Sequence: { } sequence }) return;

        strike.Splash = null;
        if (!world.Characters.TryResolveNext(splash.Victim, out int struck) || world.Characters.Cold(attacker) is not { } cold) return;

        var table = world.Characters;
        var at = table.Next[struck].Position;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (slot == attacker || !table.Next[slot].Alive || Vector3.DistanceSquared(table.Next[slot].Position, at) > StrikeRadius * StrikeRadius
                || table.Cold(slot) is not { Medical.Incapacitated: false } other || other.Faction == cold.Faction
                || strike.Reached.Contains(table.IdOf(slot)) || !combat.IsEnemyOf(world, slot, other, attacker, cold.Faction))
                continue;

            combat.Apply(world, new Effect
            {
                Kind = CombatSystem.BlowEffect,
                Source = attacker,
                Target = slot,
                Arg = splash.Blow,
                Amount = sequence,
                Position = new Vector3(splash.Technique, 0, 0),
            });
        }
    }

    delegate void StaggerCall(CombatSystem combat, World world, ref CombatSlot slot, int who, CharacterCold cold, bool heavy, int now, ulong counter,
        bool bolt);

    static readonly Lazy<StaggerCall> GameStagger = new(() => AccessTools.MethodDelegate<StaggerCall>(AccessTools.Method(typeof(CombatSystem), "Stagger")));

    /// <summary>
    /// A small stumble, as a light blow to the chest gives, which cuts off the attacker's swing. Powered armour keeps its wearer up. The engine
    /// has no call for a mod to stagger someone, so this is the game's own, reached by reflection.
    /// </summary>
    bool Stagger(World world, CombatSystem combat, CharacterId who, int slot)
    {
        if (CuirassBracing.Braced(settings, world, who) || world.Characters.Cold(slot) is not { Medical: { Incapacitated: false } medical } cold) return false;

        ref var state = ref UnblockablePatch.Slots(combat)[slot];
        state.HitPart = 0;
        for (int k = 0; k < medical.Parts.Count; k++)
        {
            if (medical.Parts[k].Template.Type == BodyPartType.Torso) state.HitPart = k;
        }

        state.HitBehind = false;
        GameStagger.Value(combat, world, ref state, slot, cold, false, (int)world.Tick, (ulong)world.Tick ^ (ulong)(uint)slot, false);
        return true;
    }

    delegate MedicalContext ContextCall(CombatSystem combat, World world, int slot, CharacterCold cold);

    static readonly Lazy<ContextCall> GameContext = new(() => AccessTools.MethodDelegate<ContextCall>(AccessTools.Method(typeof(CombatSystem), "MakeContext")));

    delegate void FloatCall(CombatSystem combat, World world, int slot, CharacterCold cold, bool sourceIsPlayer, int sourceFaction, int part,
        in HitDamage damage, in ArmourAbsorbed absorbed);

    static readonly Lazy<FloatCall> GameFloat = new(() => AccessTools.MethodDelegate<FloatCall>(AccessTools.Method(typeof(CombatSystem), "FloatHit")));

    /// <summary>
    /// The counter's point of damage to the chest, with the game's damage number. A chest it would put down is left alone, so the counter never
    /// knocks out or kills: those need the handling of a real blow.
    /// </summary>
    static void Hurt(World world, CombatSystem combat, int slot, CharacterId wearer)
    {
        if (world.Characters.Cold(slot) is not { Medical: { } medical } cold) return;

        int part = UnblockablePatch.Slots(combat)[slot].HitPart;
        if (part < 0 || part >= medical.Parts.Count || medical.Parts[part].Flesh - medical.Parts[part].Stun <= CounterDamage) return;

        var damage = new HitDamage(0, CounterDamage, 0);
        medical.ApplyHit(part, damage, GameContext.Value(combat, world, slot, cold));

        if (!world.Characters.TryResolveNext(wearer, out int by) || world.Characters.Cold(by) is not { } from) return;

        GameFloat.Value(combat, world, slot, cold, from.IsPlayer, from.Faction, part, damage, default);
    }
}

/// <summary>
/// Lets no block stop a blow of a wearer of the working Chosen Plate Cuirass and greaves: the defender's block, a held one too, is dropped as the blow arrives. Dodges work.
/// </summary>
[HarmonyPatch(typeof(CombatSystem), "ApplyBlow")]
public static class UnblockablePatch
{
    internal static readonly AccessTools.FieldRef<CombatSystem, CombatSlot[]> Slots = AccessTools.FieldRefAccess<CombatSystem, CombatSlot[]>("_write");

    /// <summary>
    /// A block held from before the blow. Only newer engines have it, so it is null on one without (a name Harmony cannot find would
    /// throw inside the combat system and close the game).
    /// </summary>
    static readonly AccessTools.StructFieldRef<CombatSlot, int>? HeldBlock =
        typeof(CombatSlot).GetField("HeldBlockTech", BindingFlags.Instance | BindingFlags.NonPublic) is { } field
            ? AccessTools.StructFieldRefAccess<CombatSlot, int>(field)
            : null;

#pragma warning disable IDE1006 // Harmony finds this parameter by name
    static void Prefix(CombatSystem __instance, World world, in Effect e)
    {
        if (world.SystemOf<CuirassAbilitySystem>() is not { } abilities || !abilities.Unblockable(world, world.Characters.IdOf(e.Source), world.Characters.IdOf(e.Target)))
            return;

        ref var defender = ref Slots(__instance)[e.Target];
        bool broke = false;
        if (HeldBlock is not null && HeldBlock(ref defender) >= 0)
        {
            HeldBlock(ref defender) = -1;
            broke = true;
        }

        if (defender.ReactTech >= 0 && !__instance.Techniques[defender.ReactTech].IsDodge)
        {
            defender.ReactTech = -1;
            broke = true;
        }

        if (broke)
            world.SystemOf<FlareSystem>()?.Add(world, FlareKind.BrokenBlock, world.Characters.IdOf(e.Target), world.Characters.IdOf(e.Source));
    }
#pragma warning restore IDE1006
}
