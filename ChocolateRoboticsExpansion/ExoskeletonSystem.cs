using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Worn exoskeletons carry weight and lend strength (docs/exoskeletons.md): +20% carrying capacity, and +2 strength for each level of quality. With
/// power cores on, a player's suit does so only on a charged core its wearer carries, and drains it. One per world. Everything it keeps is worked
/// out again from what characters wear and carry, so nothing is saved: a core's charge is the item's own.
/// </summary>
public sealed class ExoskeletonSystem(RoboticsSettings settings) : ITickSystem
{
    /// <summary>
    /// The key of the suits' modifiers.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".exoskeleton";

    /// <summary>
    /// The share of carrying capacity a suit adds.
    /// </summary>
    public const float CarryBonus = 0.2f;

    /// <summary>
    /// The strength a suit adds for each level of quality.
    /// </summary>
    public const int StrengthPerGrade = 2;

    /// <summary>
    /// The days a Standard suit, or a worse one, runs on one core; each grade above adds one.
    /// </summary>
    public const int BaseDays = 5;

    /// <summary>
    /// The Standard grade's number (<see cref="ArmourTooltip.GradeNames"/>).
    /// </summary>
    const int StandardGrade = 2;

    /// <summary>
    /// The ticks between two looks at one character.
    /// </summary>
    public const int Interval = 60;

    /// <summary>
    /// The suits' records, ours and the original mod's: KLR Exoskeleton legs, KLR Exoskeleton TOP BETA, KLR full Exoskeleton BETA; and the Crab
    /// Raider Cuirass.
    /// </summary>
    static readonly HashSet<string> Suits = [.. new[] { 10, 14, 20 }.SelectMany(UpgradeData.IdsOf), CrabArmour.ChestId, SpikeArmour.CuirassId,
        RocketArmour.CuirassId];

    /// <summary>
    /// The key of the rocket pack's speed.
    /// </summary>
    public const string PackKey = Key + ".rocket";

    /// <summary>
    /// The power core's record.
    /// </summary>
    static readonly string Core = RoboticsData.IdOf(UpgradeData.PowerCore);

    /// <summary>
    /// The strength given to each character whose suit works.
    /// </summary>
    readonly Dictionary<CharacterId, int> _working = [];

    /// <summary>
    /// The characters whose rocket pack speeds them up.
    /// </summary>
    readonly HashSet<CharacterId> _flying = [];

    /// <summary>
    /// The strength a suit of <paramref name="grade"/> (0 Prototype to 5 Masterwork) lends.
    /// </summary>
    public static int StrengthOf(int grade) => StrengthPerGrade * (grade + 1);

    /// <summary>
    /// The days a suit of <paramref name="grade"/> runs on one full core.
    /// </summary>
    public static int DaysOf(int grade) => BaseDays + Math.Max(grade - StandardGrade, 0);

    public void SlowWorld(World world)
    {
        var table = world.Characters;
        for (int slot = (int)(world.Tick % Interval); slot < table.HighWater; slot += Interval)
        {
            if (table.Next[slot].Alive && table.Cold(slot) is { Stats: not null } cold) Look(world, table.IdOf(slot), cold);
        }

        if (world.Tick % (Interval * 60) == 0)
        {
            foreach (var gone in _working.Keys.Where(id => !table.TryResolveNext(id, out _)).ToList()) _working.Remove(gone);
            _flying.RemoveWhere(id => !table.TryResolveNext(id, out _));
        }
    }

    /// <summary>
    /// A suit of <paramref name="grade"/> worn by <paramref name="cold"/> works: the setting is on and, with power cores, a charged one is carried
    /// (another faction's suits need none).
    /// </summary>
    public static bool Powered(RoboticsSettings settings, CharacterCold cold) =>
        settings.WorkingExoskeletons && (!settings.PowerCores || !cold.IsPlayer || cold.Inventory is { } bag && bag.All().Any(i => i.Record == Core && i.Charges > 0));

    /// <summary>
    /// Brings one character's bonus in line with the suit it wears and the cores it carries, and takes the time since the last look from the core.
    /// </summary>
    void Look(World world, CharacterId who, CharacterCold cold)
    {
        int grade = settings.WorkingExoskeletons && cold.Inventory is { } worn ? GradeWorn(worn) : -1;
        bool suited = grade >= 0;
        double hours = Interval * world.TickSeconds / World.SecondsPerGameHour;
        if (suited && settings.PowerCores && cold.IsPlayer && !Drain(cold.Inventory!, grade, hours)) grade = -1;

        Pack(world, who, cold, grade >= 0);
        int strength = grade < 0 ? 0 : StrengthOf(grade);
        bool unchanged = strength == _working.GetValueOrDefault(who);
        if (unchanged && strength == 0) return;

        var modifiers = world.Modifiers.ForCharacter(who);
        if (unchanged && modifiers.All.Any(m => m.Key == Key)) return; // a new body starts without them

        if (strength == 0)
        {
            _working.Remove(who);
            modifiers.RemoveAll(Key);
            if (suited) world.Post(ModText.Format("{1}'s exoskeleton is out of power", cold.Name));
            return;
        }

        _working[who] = strength;
        modifiers.Set(Key, ModifierTarget.Of(BodyNumber.Carry), ModifierOp.Scale, CarryBonus);
        modifiers.Set(Key, ModifierTarget.Of(StatsEnumerated.Strength), ModifierOp.Add, strength);
    }

    /// <summary>
    /// The rocket pack's speed for one character: a worn pack adds <see cref="RocketArmour.PackSpeed"/> to running speed while a suit of theirs
    /// works (<paramref name="suit"/>).
    /// </summary>
    void Pack(World world, CharacterId who, CharacterCold cold, bool suit)
    {
        bool flying = suit && cold.Inventory?.Backpack?.Record == RocketArmour.PackId;
        if (flying == _flying.Contains(who) && (!flying || world.Modifiers.ForCharacter(who).All.Any(m => m.Key == PackKey))) return;

        var modifiers = world.Modifiers.ForCharacter(who);
        if (flying)
        {
            _flying.Add(who);
            modifiers.Set(PackKey, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Scale, RocketArmour.PackSpeed);
        }
        else
        {
            _flying.Remove(who);
            modifiers.RemoveAll(PackKey);
        }
    }

    /// <summary>
    /// The grade of the best suit worn; -1 without one. Two suits do not add up.
    /// </summary>
    public static int GradeWorn(Inventory inventory)
    {
        int best = -1;
        foreach (var item in inventory.Items)
        {
            if (item.Section is "belt" or "shirt" or "armour" && Suits.Contains(item.Record)) best = Math.Max(best, ArmourTooltip.GradeOf(item.Level));
        }

        return best;
    }

    /// <summary>
    /// Takes <paramref name="hours"/> game hours of a suit of <paramref name="grade"/> from the cores carried, the emptiest charged one first; false
    /// when none holds a charge. An empty core stays in the inventory for the player to charge or throw away.
    /// </summary>
    public static bool Drain(Inventory inventory, int grade, double hours)
    {
        ItemInstance? core = null;
        foreach (var item in inventory.All())
        {
            if (item.Record == Core && item.Charges > 0 && (core is null || item.Charges < core.Charges)) core = item;
        }

        if (core is null) return false;

        core.Charges = Math.Max(core.Charges - (float)(hours * UpgradeData.FullCharge / (DaysOf(grade) * 24)), 0);
        return true;
    }
}
