using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Worn exoskeletons carry weight and lend strength (docs/exoskeletons.md): +20% carrying capacity, and +2 strength for each level of quality; the Rocket
/// Plate Cuirass lends 10 more strength and 10 athletics, the Crazaku Storm Raider Cuirass melee defence by its quality,
/// and swimming, and gives back the dodge its boots take. A powered armour cuirass also gives back what its set takes from running and blows.
/// Every worn piece of powered armour weighs nothing on its wearer (<see cref="Weightless"/>). With power cores on, a player's suit or piece works
/// only on a charged core its wearer carries, and drains it; a piece without one costs dexterity, athletics and combat speed. One per world. Everything it keeps is worked
/// out again from what characters wear and carry, so nothing is saved: a core's charge is the item's own.
/// </summary>
public sealed class ExoskeletonSystem(RoboticsSettings settings) : ITickSystem, ICombatSpeedFilter
{
    /// <summary>
    /// The key of the suits' modifiers.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".exoskeleton";

    /// <summary>
    /// The key of the modifiers of powered armour worn without a charged core.
    /// </summary>
    public const string NoPowerKey = RoboticsMod.Id + ".no-power";

    /// <summary>
    /// What powered armour without a charged core costs its wearer: dexterity, athletics, and the share of combat speed it leaves. Once per
    /// wearer, however many pieces.
    /// </summary>
    public const int NoPowerDexterity = 10, NoPowerAthletics = 20;

    /// <inheritdoc cref="NoPowerDexterity"/>
    public const float NoPowerCombatSpeed = 0.9f;

    /// <summary>
    /// The share of carrying capacity a suit adds.
    /// </summary>
    public const float CarryBonus = 0.2f;

    /// <summary>
    /// The strength a suit adds for each level of quality.
    /// </summary>
    public const int StrengthPerGrade = 2;

    /// <summary>
    /// What the Rocket Plate Cuirass adds to strength, on top of its quality's, and to athletics.
    /// </summary>
    public const int RocketBonus = 10;

    /// <summary>
    /// What the Crazaku Storm Raider Cuirass adds to swimming, and what it multiplies the swimming speed's skill part by after that.
    /// </summary>
    public const int SwimmingBonus = 10;

    /// <inheritdoc cref="SwimmingBonus"/>
    public const float SwimmingFactor = 1.1f;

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
    /// The suits' records, ours and the original mod's: KLR Exoskeleton legs, KLR Exoskeleton TOP BETA, KLR full Exoskeleton BETA; and the
    /// cuirasses of our own armour.
    /// </summary>
    static readonly HashSet<string> Suits = [.. new[] { 10, 14, 20 }.SelectMany(UpgradeData.IdsOf), CrabArmour.ChestId, SpikeArmour.CuirassId,
        HatamotoArmour.CuirassId, ChosenPlateArmour.CuirassId, RocketArmour.CuirassId, RedeemerArmour.RedeemerCuirassId, RedeemerArmour.DefilerCuirassId];

    /// <summary>
    /// The cuirasses of the powered armour sets.
    /// </summary>
    static readonly HashSet<string> ArmourCuirasses = [CrabArmour.ChestId, SpikeArmour.CuirassId, HatamotoArmour.CuirassId, ChosenPlateArmour.CuirassId,
        RocketArmour.CuirassId, RedeemerArmour.RedeemerCuirassId, RedeemerArmour.DefilerCuirassId];

    /// <summary>
    /// The pieces of the powered armour sets, which a powered cuirass of any of them carries.
    /// </summary>
    static readonly HashSet<string> ArmourPieces = [.. ArmourCuirasses, CrabArmour.HelmId, CrabArmour.LegsId, CrabArmour.BootsId, SpikeArmour.HelmId,
        SpikeArmour.GreavesId, SpikeArmour.BootsId, HatamotoArmour.HelmId, HatamotoArmour.GreavesId, HatamotoArmour.BootsId, ChosenPlateArmour.HelmId,
        ChosenPlateArmour.GreavesId, ChosenPlateArmour.BootsId, RocketArmour.HelmId, RocketArmour.GreavesId, RocketArmour.BootsId,
        RedeemerArmour.RedeemerHelmId, RedeemerArmour.RedeemerGreavesId, RedeemerArmour.RedeemerBootsId, RedeemerArmour.DefilerHelmId,
        RedeemerArmour.DefilerGreavesId, RedeemerArmour.DefilerBootsId, RocketArmour.PackId];

    /// <summary>
    /// The power core's record.
    /// </summary>
    static readonly string Core = RoboticsData.IdOf(UpgradeData.PowerCore);

    /// <summary>
    /// The inventories whose worn powered armour weighs nothing, each with whether a powered cuirass there gives back running and blows. Kept by
    /// inventory, not by item, so a piece weighs again the moment it leaves its slot.
    /// </summary>
    static readonly ConditionalWeakTable<Inventory, StrongBox<bool>> Powering = [];

    /// <summary>
    /// The wearers of powered armour that has no charged core; read from any thread.
    /// </summary>
    readonly ConcurrentDictionary<CharacterId, bool> _unpowered = new();

    /// <summary>
    /// The strength, athletics and melee defence given to each character whose suit works.
    /// </summary>
    readonly Dictionary<CharacterId, (int Strength, int Athletics, int Defence, float Dodge, float Run)> _working = [];

    /// <summary>
    /// The share of the speed of blows that the armour each wearer's cuirass carries would take; read from any thread.
    /// </summary>
    readonly ConcurrentDictionary<CharacterId, float> _blows = new();

    /// <summary>
    /// Whether this system carries the armour <paramref name="who"/> wears, so nothing else should give back what it takes from running and blows.
    /// </summary>
    internal static bool Carries(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { Inventory: { } worn }
        && Powering.TryGetValue(worn, out var cuirass) && cuirass.Value;

    /// <summary>
    /// The kilograms <paramref name="inventory"/>'s worn powered armour is relieved of; 0 unless it is powered. The rocket pack's own weight counts,
    /// not what it holds.
    /// </summary>
    public static float Weightless(Inventory inventory, bool skipDeath)
    {
        if (!Powering.TryGetValue(inventory, out _)) return 0;

        float weight = 0;
        foreach (var item in inventory.Items)
        {
            if (IsWornPiece(item) && !(skipDeath && item.Death)) weight += item.UnitWeight * item.Quantity;
        }

        return weight;
    }

    /// <summary>
    /// A piece of powered armour in one of its wearer's slots, not merely carried.
    /// </summary>
    static bool IsWornPiece(ItemInstance item) => ArmourPieces.Contains(item.Record) && InventoryCommands.IsEquipmentSection(item.Section);

    /// <summary>
    /// Whether <paramref name="record"/> is a suit that lends strength.
    /// </summary>
    public static bool IsSuit(string record) => Suits.Contains(record);

    /// <summary>
    /// Whether <paramref name="record"/> is a piece of powered armour.
    /// </summary>
    public static bool IsPiece(string record) => ArmourPieces.Contains(record);

    /// <summary>
    /// The strength a suit of <paramref name="grade"/> (0 Prototype to 5 Masterwork) lends.
    /// </summary>
    public static int StrengthOf(int grade) => StrengthPerGrade * (grade + 1);

    /// <summary>
    /// The melee defence a Crazaku Storm Raider Cuirass of <paramref name="grade"/> lends: 10 at Shoddy to 25 at Masterwork in even steps (6 at
    /// Prototype).
    /// </summary>
    public static int DefenceOf(int grade) => (int)MathF.Round(10 + (grade - 1) * 3.75f, MidpointRounding.AwayFromZero);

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
            foreach (var gone in _working.Keys.Where(id => !table.TryResolveNext(id, out _)).ToList())
            {
                _working.Remove(gone);
                _blows.TryRemove(gone, out _);
                _unpowered.TryRemove(gone, out _);
            }
        }
    }

    /// <summary>
    /// A suit of <paramref name="grade"/> worn by <paramref name="cold"/> works: the setting is on and, with power cores, a charged one is carried
    /// (another faction's suits need none).
    /// </summary>
    public static bool Powered(RoboticsSettings settings, CharacterCold cold) =>
        settings.WorkingExoskeletons && (!settings.PowerCores || !cold.IsPlayer || cold.Inventory is { } bag && bag.All().Any(i => i.Record == Core && i.Charges > 0));

    /// <summary>
    /// Brings one character's bonus in line with what it wears and the cores it carries, and takes the time since the last look from the core.
    /// </summary>
    void Look(World world, CharacterId who, CharacterCold cold)
    {
        var inventory = settings.WorkingExoskeletons && cold.Medical is not { Dead: true } ? cold.Inventory : null;
        int suit = inventory is null ? -1 : GradeWorn(inventory);
        int piece = inventory is null ? -1 : PieceGradeWorn(inventory);
        bool powered = true;
        if (Math.Max(suit, piece) >= 0 && settings.PowerCores && cold.IsPlayer)
            powered = Drain(inventory!, Math.Max(suit, piece), Interval * world.TickSeconds / World.SecondsPerGameHour);

        // What worked at the last look; said once when the cores run out.
        bool was = _working.ContainsKey(who) || cold.Inventory is { } before && Powering.TryGetValue(before, out _);
        if (!powered && was) Clans.Post(world, cold.Faction, ModText.Format("{1}'s exoskeleton is out of power", cold.Name));

        int grade = powered ? suit : -1;
        var cuirass = grade >= 0 ? inventory!.Items.FirstOrDefault(i => i.Section == "armour") : null;
        bool carries = cuirass is not null && ArmourCuirasses.Contains(cuirass.Record);
        if (powered && piece >= 0) Powering.AddOrUpdate(inventory!, new StrongBox<bool>(carries));
        else if (cold.Inventory is { } held) Powering.Remove(held);

        Penalise(world, who, !powered && piece >= 0);

        int rocket = cuirass?.Record == RocketArmour.CuirassId ? RocketBonus : 0;
        int defence = cuirass?.Record == CrabArmour.ChestId ? DefenceOf(ArmourTooltip.GradeOf(cuirass.Level)) : 0;
        float dodge = defence > 0 ? BootsDodge(cold.Fighter) : 1;
        var (run, blows) = (1f, 1f);
        if (carries)
        {
            var taken = RocketPackSystem.PenaltiesOf(cold.Fighter, ArmourPieces);
            (run, blows) = (RunFactor(world, who, cold, taken.Running), taken.Blows);
        }

        if (blows < 1) _blows[who] = blows;
        else _blows.TryRemove(who, out _);
        var bonus = grade < 0 ? default
            : (Strength: StrengthOf(grade) + rocket, Athletics: rocket, Defence: defence, Dodge: dodge, Run: run);
        bool unchanged = bonus == _working.GetValueOrDefault(who);
        if (unchanged && bonus == default) return;

        var modifiers = world.Modifiers.ForCharacter(who);
        if (unchanged && modifiers.All.Any(m => m.Key == Key)) return; // a new body starts without them

        if (bonus == default)
        {
            _working.Remove(who);
            modifiers.RemoveAll(Key);
            return;
        }

        _working[who] = bonus;
        modifiers.Set(Key, ModifierTarget.Of(BodyNumber.Carry), ModifierOp.Scale, CarryBonus);
        Give(StatsEnumerated.Strength, bonus.Strength);
        Give(StatsEnumerated.Athletics, bonus.Athletics);
        Give(StatsEnumerated.MeleeDefence, bonus.Defence);
        Give(StatsEnumerated.Swimming, bonus.Defence > 0 ? SwimmingBonus : 0);
        if (bonus.Defence > 0) modifiers.Set(Key, ModifierTarget.Of(BodyNumber.SwimSpeed), ModifierOp.Multiply, SwimmingFactor);
        else modifiers.Remove(Key, ModifierTarget.Of(BodyNumber.SwimSpeed), ModifierOp.Multiply);
        if (bonus.Dodge < 1) modifiers.Set(Key, ModifierTarget.Of(StatsEnumerated.Dodge), ModifierOp.Multiply, 1 / bonus.Dodge);
        else modifiers.Remove(Key, ModifierTarget.Of(StatsEnumerated.Dodge), ModifierOp.Multiply);
        if (bonus.Run != 1) modifiers.Set(Key, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Multiply, bonus.Run);
        else modifiers.Remove(Key, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Multiply);

        void Give(StatsEnumerated stat, int amount)
        {
            if (amount > 0) modifiers.Set(Key, ModifierTarget.Of(stat), ModifierOp.Add, amount);
            else modifiers.Remove(Key, ModifierTarget.Of(stat), ModifierOp.Add);
        }
    }

    /// <summary>
    /// Sets or clears what powered armour without power costs <paramref name="who"/>. The floors keep a beginner's skills from going below 1.
    /// </summary>
    void Penalise(World world, CharacterId who, bool penalised)
    {
        if (!penalised && !_unpowered.ContainsKey(who)) return;

        var modifiers = world.Modifiers.ForCharacter(who);
        if (!penalised)
        {
            _unpowered.TryRemove(who, out _);
            modifiers.RemoveAll(NoPowerKey);
            return;
        }

        _unpowered[who] = true;
        if (modifiers.All.Any(m => m.Key == NoPowerKey)) return;

        Take(StatsEnumerated.Dexterity, NoPowerDexterity);
        Take(StatsEnumerated.Athletics, NoPowerAthletics);

        void Take(StatsEnumerated stat, int amount)
        {
            modifiers.Set(NoPowerKey, ModifierTarget.Of(stat), ModifierOp.Add, -amount);
            modifiers.Set(NoPowerKey, ModifierTarget.Of(stat), ModifierOp.Floor, 1);
        }
    }

    /// <summary>
    /// What the running speed is multiplied by so that armour leaving <paramref name="share"/> of it (0 to 1) takes nothing.
    /// </summary>
    static float RunFactor(World world, CharacterId who, CharacterCold cold, float share)
    {
        if (share >= 1 || cold is not { Race: { } race, Stats: { } stats }) return 1;

        float held = 1;
        foreach (var m in world.Modifiers.ForCharacter(who).All)
            if (m.Key == Key && m.Target == ModifierTarget.Of(BodyNumber.RunSpeed) && m.Op == ModifierOp.Multiply) held = m.Amount;
        // the race carries our own factor
        return MathF.Round(1 + RocketPackSystem.ScaleFor(Speed.RunValue(race, stats) / held, share, 0), 3);
    }

    /// <summary>
    /// Blows as fast as without the carried armour, within the game's caps.
    /// </summary>
    public float Rate(World world, in CombatSpeedAsk ask)
    {
        if (_unpowered.ContainsKey(ask.Character)) return ask.Rate * NoPowerCombatSpeed;
        return _blows.TryGetValue(ask.Character, out float left) ? RocketPackSystem.Unslowed(ask, left) : ask.Rate;
    }

    /// <summary>
    /// The share of dodge that worn Crazaku Storm Raider Boots leave <paramref name="fighter"/>, between a tenth and 1; 1 without them. The powered
    /// Storm Raider cuirass gives it back.
    /// </summary>
    static float BootsDodge(Fighter? fighter)
    {
        if (fighter is null) return 1;

        for (int k = 0; k < fighter.Armour.Length && k < fighter.ArmourItems.Count; k++)
        {
            if (fighter.ArmourItems[k].Record != CrabArmour.BootsId) continue;

            float mult = fighter.Armour[k].Data.DodgeMult;
            return float.IsFinite(mult) ? Math.Clamp(mult, 0.1f, 1) : 1;
        }

        return 1;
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
    /// The grade of the best piece of powered armour worn, the rocket pack included; -1 without one.
    /// </summary>
    public static int PieceGradeWorn(Inventory inventory)
    {
        int best = -1;
        foreach (var item in inventory.Items)
        {
            if (IsWornPiece(item)) best = Math.Max(best, ArmourTooltip.GradeOf(item.Level));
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
