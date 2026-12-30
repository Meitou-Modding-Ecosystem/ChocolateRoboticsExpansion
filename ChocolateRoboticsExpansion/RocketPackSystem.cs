using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Rocket Pack at work (docs/armour-models.md "Rocket plate armour"). Worn with fuel in it, its thrusters carry the rocket plate armour: what the
/// worn pieces take from combat skills, dexterity, dodge, the speed of blows and running is given back. And the first time its wearer runs in a
/// fight, at the enemy or after one who flees, it fires for <see cref="BoostSeconds"/> seconds: it lifts the load too, and they run
/// <see cref="BoostSpeed"/> faster than they would carrying nothing. Without fuel it does nothing. A player's pack burns one fuel in
/// <see cref="FuelDays"/> days of wearing; another faction's needs fuel but burns none. The tank takes only fuel: anything else goes back to the
/// wearer's main grid. One per world; what is left of the lit fuel is that fuel's own charge, so nothing else is saved: someone loaded in the middle
/// of a fight, or given the pack during one, has their boost still to come.
/// </summary>
public sealed class RocketPackSystem : ITickSystem, ICombatSpeedFilter, IDitchItemFilter, ISnapshotSource
{
    /// <summary>
    /// The key of the pack's modifiers.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".rocket-pack";

    /// <summary>
    /// The ITEM Fuel (3x3 cells).
    /// </summary>
    public const string Fuel = "1514-gamedata.base";

    /// <summary>
    /// The days of wearing one fuel lasts.
    /// </summary>
    public const int FuelDays = 3;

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
    /// The game's caps of the attacks' and the blocks' play rate.
    /// </summary>
    const float AttackCap = 1.2f, BlockCap = 4;

    /// <summary>
    /// The pieces the pack carries.
    /// </summary>
    static readonly HashSet<string> Pieces = [RocketArmour.CuirassId, RocketArmour.HelmId, RocketArmour.GreavesId, RocketArmour.BootsId];

    /// <summary>
    /// The stats the pack gives back, each with its modifier's operation.
    /// </summary>
    static readonly (StatsEnumerated Stat, ModifierOp Op)[] Stats =
    [
        (StatsEnumerated.MeleeAttack, ModifierOp.Add), (StatsEnumerated.MeleeDefence, ModifierOp.Add), (StatsEnumerated.MartialArts, ModifierOp.Add),
        (StatsEnumerated.Dexterity, ModifierOp.Multiply), (StatsEnumerated.Dodge, ModifierOp.Multiply),
        (StatsEnumerated.Crossbows, ModifierOp.Multiply), (StatsEnumerated.Assassination, ModifierOp.Multiply),
    ];

    /// <summary>
    /// A wearer: whether the pack has fired in the fight they are in, the tick their boost ends (0: none running), and whether there is fuel.
    /// </summary>
    readonly record struct State(bool Fired, long Until, bool Fuelled);

    /// <summary>
    /// Each wearer.
    /// </summary>
    readonly Dictionary<CharacterId, State> _wearers = [];

    /// <summary>
    /// Those who took the pack off after it fired, in a fight that still runs: putting it on again gives no second boost.
    /// </summary>
    readonly HashSet<CharacterId> _spent = [];

    /// <summary>
    /// What the armour leaves of the speed of the blows of each wearer with fuel; read from any thread.
    /// </summary>
    readonly ConcurrentDictionary<CharacterId, float> _blows = new();

    /// <summary>
    /// What the boost adds to the running speed range of someone with this race and these stats, whose load leaves <paramref name="load"/> (0 to 1)
    /// of their speed, to run <paramref name="boost"/> faster than unloaded. The game takes the load off the speed after the range, so a plain +30%
    /// there is nearly all lost under heavy armour.
    /// </summary>
    public static float ScaleFor(RaceData race, CharacterStats stats, float load, float boost = BoostSpeed) => ScaleFor(Speed.RunValue(race, stats), load, boost);

    /// <summary>
    /// <see cref="ScaleFor(RaceData, CharacterStats, float, float)"/> from the run speed value itself.
    /// </summary>
    internal static float ScaleFor(float value, float load, float boost)
    {
        if (value <= Speed.Minimum) return boost;

        return ((value - Speed.Minimum) * (1 + boost) / Math.Clamp(load, LeastLoadFactor, 1) + Speed.Minimum) / value - 1;
    }

    /// <summary>
    /// What the rocket pieces <paramref name="fighter"/> wears (or the pieces in <paramref name="of"/>) take: points of attack, defence and unarmed skill, and the shares they leave of
    /// dexterity, dodge, the speed of blows and running. Only what they take: a bonus stays.
    /// </summary>
    internal static (int Attack, int Defence, int Unarmed, float Dexterity, float Dodge, float Blows, float Running,
        float Crossbows, float Assassination) PenaltiesOf(Fighter? fighter,
        HashSet<string>? of = null)
    {
        var p = (Attack: 0, Defence: 0, Unarmed: 0, Dexterity: 1f, Dodge: 1f, Blows: 1f, Running: 1f, Crossbows: 1f,
            Assassination: 1f);
        if (fighter is null) return p;

        float most = 1, least = 1;
        for (int k = 0; k < fighter.Armour.Length && k < fighter.ArmourItems.Count; k++)
        {
            var piece = fighter.Armour[k];
            if (!(of ?? Pieces).Contains(fighter.ArmourItems[k].Record))
            {
                (most, least) = (MathF.Max(most, piece.Athletics), MathF.Min(least, piece.Athletics));
                continue;
            }

            p.Attack += Math.Max(-piece.Data.CombatAttackBonus, 0);
            p.Defence += Math.Max(-piece.Data.CombatDefenceBonus, 0);
            p.Unarmed += Math.Max(-piece.Data.UnarmedBonus, 0);
            p.Dexterity *= Share(piece.Data.DexterityMult);
            p.Dodge *= Share(piece.Data.DodgeMult);
            p.Blows *= Share(piece.CombatSpeed / MathF.Max(piece.Data.CombatSpeedMult, 1)); // the piece's own gain is not the armour class's to take back
            p.Crossbows *= Share(piece.Data.RangedSkillMult);
            p.Assassination *= Share(piece.Data.AssassinationMult);
        }

        p.Running = Share(fighter.AthleticsFactor / (most * least)); // the game takes the best piece times the worst
        return p;
    }

    /// <summary>
    /// What the pack gives back to <paramref name="cold"/>: the rocket pieces' penalties with the Rocket Plate Cuirass and greaves worn, else nothing.
    /// </summary>
    static (int Attack, int Defence, int Unarmed, float Dexterity, float Dodge, float Blows, float Running, float Crossbows,
        float Assassination) GivenBack(CharacterCold cold) =>
        cold.Inventory is { } worn && ArmourSets.Worn(worn, RocketArmour.CuirassId) ? PenaltiesOf(cold.Fighter) : (0, 0, 0, 1, 1, 1, 1, 1, 1);

    /// <summary>
    /// A factor as a share taken away: between a tenth and 1, so that nothing is divided by 0.
    /// </summary>
    static float Share(float factor) => float.IsFinite(factor) ? Math.Clamp(factor, 0.1f, 1) : 1;

    /// <summary>
    /// The units of fuel in <paramref name="pack"/>.
    /// </summary>
    static int UnitsIn(ItemInstance pack) => pack.Contents?.Items.Where(i => i.Record == Fuel).Sum(i => i.Quantity) ?? 0;

    public void SlowWorld(World world)
    {
        var table = world.Characters;
        for (int slot = (int)(world.Tick % Interval); slot < table.HighWater; slot += Interval)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { } cold) continue;
            Look(world, table.IdOf(slot), cold);
        }

        foreach (var (who, state) in _wearers.ToList())
        {
            if (!table.TryResolveNext(who, out int at) || !table.Next[at].Alive || table.Cold(at) is not { } cold)
            {
                _wearers.Remove(who);
                _blows.TryRemove(who, out _);
                _boosting.TryRemove(who, out _);
                continue;
            }

            var next = state with { Fired = state.Fired && cold.InCombat };
            if (state.Fuelled && cold.InCombat && !state.Fired && BoostDue(world, who))
                next = next with { Fired = true, Until = world.Tick + (long)MathF.Ceiling(BoostSeconds / world.TickSeconds) };
            else if (state.Until != 0 && (world.Tick >= state.Until || !cold.InCombat))
                next = next with { Until = 0 };
            if (next.Until != 0) _boosting[who] = true;
            else _boosting.TryRemove(who, out _);
            if (next == state) continue;

            _wearers[who] = next;
            if (next.Until != state.Until) Run(world, who, cold, next);
        }
    }

    /// <summary>
    /// Empties the tank of what is not fuel, burns the time since the last look, and brings what the pack gives in line with its fuel and the
    /// armour worn.
    /// </summary>
    void Look(World world, CharacterId who, CharacterCold cold)
    {
        if (cold.Inventory is not { Backpack: { } pack } inventory || pack.Record != RocketArmour.PackId)
        {
            if (!cold.InCombat) _spent.Remove(who);
            if (!_wearers.Remove(who, out var old)) return;
            if (old.Fired && cold.InCombat) _spent.Add(who);
            _blows.TryRemove(who, out _);
            _boosting.TryRemove(who, out _);
            world.Modifiers.ForCharacter(who).RemoveAll(Key);
            return;
        }

        bool known = _wearers.TryGetValue(who, out var state);
        if (!known) state = new State(_spent.Remove(who) && cold.InCombat, 0, false);

        KeepToFuel(inventory, pack);
        if (known && cold.IsPlayer && Burn(pack, Interval * world.TickSeconds / World.SecondsPerGameHour))
            Clans.Post(world, cold.Faction, ModText.Format("{1}'s Rocket Pack is out of fuel", cold.Name));
        ShowLeft(pack);

        state = state with { Fuelled = UnitsIn(pack) > 0 };
        if (state.Fuelled)
        {
            var taken = GivenBack(cold);
            var modifiers = world.Modifiers.ForCharacter(who);
            foreach (var (stat, op) in Stats)
            {
                float back = stat switch
                {
                    StatsEnumerated.MeleeAttack => taken.Attack,
                    StatsEnumerated.MeleeDefence => taken.Defence,
                    StatsEnumerated.MartialArts => taken.Unarmed,
                    StatsEnumerated.Dexterity => 1 / taken.Dexterity,
                    StatsEnumerated.Crossbows => 1 / taken.Crossbows,
                    StatsEnumerated.Assassination => 1 / taken.Assassination,
                    _ => 1 / taken.Dodge,
                };
                Hold(modifiers, ModifierTarget.Of(stat), op, back);
            }

            if (ExoskeletonSystem.Carries(world, who)) _blows.TryRemove(who, out _); // the powered cuirass already gives it back
            else _blows[who] = taken.Blows;
        }
        else
        {
            state = state with { Until = 0 };
            world.Modifiers.ForCharacter(who).RemoveAll(Key);
            _blows.TryRemove(who, out _);
        }

        _wearers[who] = state;
        Run(world, who, cold, state);
    }

    /// <summary>
    /// Sets the wearer's running speed: with fuel the armour does not slow them, and while the boost runs neither does their load, and they are
    /// <see cref="BoostSpeed"/> faster.
    /// </summary>
    static void Run(World world, CharacterId who, CharacterCold cold, State state)
    {
        var (modifiers, target) = (world.Modifiers.ForCharacter(who), ModifierTarget.Of(BodyNumber.RunSpeed));
        float factor = 1;
        if (state.Fuelled && cold is { Race: { } race, Stats: { } stats })
        {
            bool boosting = state.Until != 0;
            float running = ExoskeletonSystem.Carries(world, who) ? 1 : GivenBack(cold).Running;
            float load = running * (boosting ? cold.Fighter?.EncumbranceFactor ?? 1 : 1);
            float value = Speed.RunValue(race, stats) / (Held(modifiers, target, ModifierOp.Multiply) ?? 1); // the race carries our own factor
            factor = 1 + ScaleFor(value, load, boosting ? BoostSpeed : 0);
        }

        Hold(modifiers, target, ModifierOp.Multiply, factor);
    }

    /// <summary>
    /// The amount of the pack's modifier; null without one.
    /// </summary>
    static float? Held(ModifierSet modifiers, ModifierTarget target, ModifierOp op)
    {
        foreach (var m in modifiers.All)
            if (m.Key == Key && m.Target == target && m.Op == op) return m.Amount;
        return null;
    }

    /// <summary>
    /// Holds one modifier of the pack at <paramref name="amount"/>; one that changes nothing is taken off.
    /// </summary>
    static void Hold(ModifierSet modifiers, ModifierTarget target, ModifierOp op, float amount)
    {
        bool idle = MathF.Abs(amount - (op == ModifierOp.Add ? 0 : 1)) < 0.0005f;
        float? held = Held(modifiers, target, op);
        if (idle ? held is null : held == amount) return;

        if (idle) modifiers.Remove(Key, target, op);
        else modifiers.Set(Key, target, op, amount);
    }

    /// <summary>
    /// Moves what is not fuel from the tank to the wearer's main grid; with no room there it stays until there is, so nothing is lost.
    /// </summary>
    public static void KeepToFuel(Inventory inventory, ItemInstance pack)
    {
        if (pack.Contents is not { } tank || tank.Items.TrueForAll(i => i.Record == Fuel)) return;

        foreach (var item in tank.Items.Where(i => i.Record != Fuel).ToList())
        {
            var (section, x, y) = (item.Section, item.X, item.Y);
            tank.Items.Remove(item);
            if (inventory.AddTo("main", item)) continue;

            (item.Section, item.X, item.Y) = (section, x, y);
            tank.Items.Add(item);
        }
    }

    /// <summary>
    /// Burns <paramref name="hours"/> game hours of the fuel in <paramref name="pack"/>: the charge of the stack is the part left of the unit that is
    /// lit, and a unit leaves the tank when it is burnt. True when that was the last.
    /// </summary>
    public static bool Burn(ItemInstance pack, double hours)
    {
        double units = hours / (FuelDays * 24);
        while (pack.Contents?.Items.Find(i => i.Record == Fuel) is { } fuel)
        {
            float full = FullOf(fuel);
            fuel.Charges = (float)(Math.Clamp(fuel.Charges, 0, full) - units * full);
            if (fuel.Charges > 0) return false;

            units = -fuel.Charges / full;
            pack.Contents.RemoveOne(fuel);
            fuel.Charges = full;
            if (UnitsIn(pack) == 0) return true;
        }

        return false;
    }

    /// <summary>
    /// The charge of a whole unit of <paramref name="fuel"/>.
    /// </summary>
    static float FullOf(ItemInstance fuel) => fuel.MaxCharges > 0 ? fuel.MaxCharges : 1;

    /// <summary>
    /// The days the fuel in <paramref name="pack"/> lasts.
    /// </summary>
    public static float DaysLeft(ItemInstance pack) =>
        pack.Contents?.Items.Where(i => i.Record == Fuel).Sum(i => i.Quantity - 1 + Math.Clamp(i.Charges / FullOf(i), 0, 1)) * FuelDays ?? 0;

    /// <summary>
    /// Writes the days left on the pack as our mark, which is all its tooltip can read (<see cref="ArmourTips"/>).
    /// </summary>
    static void ShowLeft(ItemInstance pack)
    {
        string left = DaysLeft(pack).ToString("0.0", CultureInfo.InvariantCulture);
        if (pack.TagOf(RoboticsMod.Id) != left) pack.SetTag(RoboticsMod.Id, left);
    }

    /// <summary>
    /// Blows as fast as without the armour, within the game's caps.
    /// </summary>
    public float Rate(World world, in CombatSpeedAsk ask)
    {
        float rate = _blows.TryGetValue(ask.Character, out float left) ? Unslowed(ask, left) : ask.Rate;
        return ask.Kind == CombatSpeedKind.Attack && _boosting.ContainsKey(ask.Character) ? rate * (1 + BoostSpeed) : rate;
    }

    /// <summary>
    /// The wearers whose boost is running; read from any thread.
    /// </summary>
    readonly ConcurrentDictionary<CharacterId, bool> _boosting = new();

    /// <summary>
    /// Whether the boost should fire now: at once against someone faster than the wearer, else once the wearer is within a metre of them or has
    /// begun to swing at them.
    /// </summary>
    public static bool BoostDue(World world, CharacterId who)
    {
        if (world.SystemOf<CombatSystem>() is not { } combat) return true; // no fight to read a target from

        var table = world.Characters;
        var fight = combat.StateOf(who);
        if (!table.TryResolveNext(who, out int at) || fight.TargetSlot < 0 || fight.TargetSlot >= table.HighWater) return false;

        var target = table.Next[fight.TargetSlot];
        var self = table.Next[at];
        return target.MaxSpeed > self.MaxSpeed || fight.AttackTech >= 0
            || Vector3.DistanceSquared(self.Position, target.Position) <= CuirassAbilitySystem.StrikeRadius * CuirassAbilitySystem.StrikeRadius;
    }

    /// <summary>
    /// The rate of an attack or a block without the share <paramref name="left"/> that armour leaves of it, within the game's caps.
    /// </summary>
    internal static float Unslowed(in CombatSpeedAsk ask, float left)
    {
        if (ask.Kind is not (CombatSpeedKind.Attack or CombatSpeedKind.Block)) return ask.Rate;

        return MathF.Max(MathF.Min(ask.Rate / left, ask.Kind == CombatSpeedKind.Attack ? AttackCap : BlockCap), ask.Rate);
    }

    /// <summary>
    /// The fuel in a worn pack is not carried off to a storage with the rest of what its wearer carries.
    /// </summary>
    public bool Keeps(World world, in DitchItemAsk ask) => ask.Item is { Record: Fuel, Section: "backpack_content" }
        && world.Characters.TryResolveNext(ask.Character, out int slot) && world.Characters.Cold(slot)?.Inventory?.Backpack?.Record == RocketArmour.PackId;

    /// <summary>
    /// Publishes those whose boost runs, whose flames every machine's frame draws (<see cref="RocketFlames"/>).
    /// </summary>
    public object? Publish(World world)
    {
        var boosting = _wearers.Where(w => w.Value.Until != 0).Select(w => w.Key).ToList();

        return boosting.Count == 0 ? null : new RocketBoosts(boosting);
    }

    /// <summary>
    /// The wearer's boost is running.
    /// </summary>
    public bool Boosting(CharacterId who) => _wearers.TryGetValue(who, out var state) && state.Until != 0;
}
