using GutenStructure.Localisation;
using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.CompilerServices;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The upgrade chips of robotic limbs (docs/limb-chips.md): what each is called and where it fits, and the mark that keeps them on an item. A chip
/// is written as a short code, with its grade (<see cref="ChipGrades"/>); a limb's mark lists the codes of its chips, a Skill Chip's holds its one skill.
/// </summary>
public static class LimbChips
{
    /// <summary>
    /// Unarmed hits stun; arms only.
    /// </summary>
    public const string ShockPalm = "shock";

    /// <summary>
    /// Faster attacks in an arm, faster dodges in a leg.
    /// </summary>
    public const string Overclock = "overclock";

    /// <summary>
    /// A sturdier limb.
    /// </summary>
    public const string Frame = "frame";

    /// <summary>
    /// Starts the code of a game skill's chip, before the stat's field name in STATS records.
    /// </summary>
    const string GameSkill = "s:";

    /// <summary>
    /// Starts the code of a chip for another mod's skill, before the skill's id.
    /// </summary>
    const string AddedSkill = "m:";

    /// <summary>
    /// Between two codes of one mark.
    /// </summary>
    const char Separator = '|';

    /// <summary>
    /// Starts a loose chip's own number in its mark. Items with different marks never share a stack, not even in a backpack that stacks others.
    /// </summary>
    const char Serial = '~';

    /// <summary>
    /// The most chips one limb takes.
    /// </summary>
    public const int PerLimb = 2;

    /// <summary>
    /// The game's skills with the names their chips show.
    /// </summary>
    static readonly (StatsEnumerated Stat, string Name)[] GameSkills =
    [
        (StatsEnumerated.Strength, ModText.Mark("Strength")), (StatsEnumerated.Dexterity, ModText.Mark("Dexterity")), (StatsEnumerated.Toughness, ModText.Mark("Toughness")),
        (StatsEnumerated.Perception, ModText.Mark("Perception")), (StatsEnumerated.Athletics, ModText.Mark("Athletics")), (StatsEnumerated.Swimming, ModText.Mark("Swimming")),
        (StatsEnumerated.MeleeAttack, ModText.Mark("Melee Attack")), (StatsEnumerated.MeleeDefence, ModText.Mark("Melee Defence")), (StatsEnumerated.Dodge, ModText.Mark("Dodge")),
        (StatsEnumerated.MartialArts, ModText.Mark("Martial Arts")), (StatsEnumerated.Katanas, ModText.Mark("Katanas")), (StatsEnumerated.Sabres, ModText.Mark("Sabres")),
        (StatsEnumerated.Hackers, ModText.Mark("Hackers")), (StatsEnumerated.HeavyWeapons, ModText.Mark("Heavy Weapons")), (StatsEnumerated.Blunt, ModText.Mark("Blunt")),
        (StatsEnumerated.Polearms, ModText.Mark("Polearms")), (StatsEnumerated.Turrets, ModText.Mark("Turrets")), (StatsEnumerated.Crossbows, ModText.Mark("Crossbows")),
        (StatsEnumerated.FriendlyFire, ModText.Mark("Precision Shooting")), (StatsEnumerated.Stealth, ModText.Mark("Stealth")), (StatsEnumerated.Lockpicking, ModText.Mark("Lockpicking")),
        (StatsEnumerated.Thieving, ModText.Mark("Thievery")), (StatsEnumerated.Assassination, ModText.Mark("Assassination")), (StatsEnumerated.Medic, ModText.Mark("Field Medic")),
        (StatsEnumerated.Engineering, ModText.Mark("Engineer")), (StatsEnumerated.Robotics, ModText.Mark("Robotics")), (StatsEnumerated.Science, ModText.Mark("Science")),
        (StatsEnumerated.SmithingWeapon, ModText.Mark("Weapon Smith")), (StatsEnumerated.SmithingArmour, ModText.Mark("Armour Smith")),
        (StatsEnumerated.SmithingBow, ModText.Mark("Crossbow Smith")), (StatsEnumerated.Labouring, ModText.Mark("Labouring")), (StatsEnumerated.Farming, ModText.Mark("Farming")),
        (StatsEnumerated.Cooking, ModText.Mark("Cooking")),
    ];

    /// <summary>
    /// The limb slot (0 left arm, 1 right arm, 2 left leg, 3 right leg) of every robotic limb record, whichever mod it is from.
    /// </summary>
    static FrozenDictionary<string, int> s_slots = FrozenDictionary<string, int>.Empty;

    /// <summary>
    /// Learns the robotic limbs of the loaded <paramref name="game"/>; once, before the first world.
    /// </summary>
    public static void Learn(GameDatabase game) =>
        s_slots = game.OfType(FcsRecordType.LimbReplacement).ToFrozenDictionary(r => r.StringId, r => LimbReplacement.From(r).LimbSlot);

    /// <summary>
    /// Every skill chip there is now: one for each of the game's skills, then one for each skill the loaded mods added.
    /// </summary>
    public static IReadOnlyList<string> SkillChips() =>
        [.. GameSkills.Select(s => GameSkill + StatsInfo.FieldName(s.Stat)), .. ModSkills.All.Select(s => AddedSkill + s.Id)];

    /// <summary>
    /// Whether <paramref name="code"/> is a skill chip's.
    /// </summary>
    public static bool IsSkill(string code) =>
        code.StartsWith(GameSkill, StringComparison.Ordinal) || code.StartsWith(AddedSkill, StringComparison.Ordinal);

    /// <summary>
    /// The skill a skill chip raises; null for another chip, or when the mod that added the skill is gone.
    /// </summary>
    public static ModifierTarget? SkillOf(string code)
    {
        code = ChipGrades.KindOf(code);
        if (code.StartsWith(GameSkill, StringComparison.Ordinal))
            return StatsInfo.FromFieldName(code[GameSkill.Length..]) is var stat && stat != StatsEnumerated.None ? ModifierTarget.Of(stat) : null;

        return code.StartsWith(AddedSkill, StringComparison.Ordinal) && ModSkills.Find(code[AddedSkill.Length..]) is { } skill
            ? ModifierTarget.Of(skill)
            : null;
    }

    /// <summary>
    /// What the chip is called, with its grade unless that is Standard: a skill chip by its skill alone.
    /// </summary>
    public static string NameOf(string code) =>
        ChipGrades.Titled(KindName(ChipGrades.KindOf(code)), ChipGrades.Of(code));

    /// <summary>
    /// What a kind of chip is called.
    /// </summary>
    static string KindName(string code)
    {
        if (code.StartsWith(AddedSkill, StringComparison.Ordinal)) return ModSkills.Find(code[AddedSkill.Length..])?.Label ?? ModText.Get("Unknown skill");
        if (code.StartsWith(GameSkill, StringComparison.Ordinal))
        {
            var stat = StatsInfo.FromFieldName(code[GameSkill.Length..]);
            return Array.Find(GameSkills, s => s.Stat == stat).Name ?? ModText.Mark("Unknown skill");
        }

        return code switch
        {
            ShockPalm => ModText.Mark("Shock Palm"), Overclock => ModText.Mark("Overclock"), Frame => ModText.Mark("Reinforced Frame"),
            _ => ModText.Mark("Unknown chip"),
        };
    }

    /// <summary>
    /// Whether the chip runs on power cores.
    /// </summary>
    public static bool NeedsPower(string code) => ChipGrades.KindOf(code) is ShockPalm or Overclock;

    /// <summary>
    /// Whether the chip fits arms alone.
    /// </summary>
    static bool ArmsOnly(string code) => ChipGrades.KindOf(code) == ShockPalm;

    /// <summary>
    /// Whether limb slot <paramref name="slot"/> is an arm's.
    /// </summary>
    public static bool IsArm(int slot) => slot is 0 or 1;

    /// <summary>
    /// Whether the limb with record <paramref name="record"/> is an arm; null when it is no robotic limb.
    /// </summary>
    public static bool? IsArm(string record) => s_slots.TryGetValue(record, out int slot) ? IsArm(slot) : null;

    /// <summary>
    /// The codes in a mark.
    /// </summary>
    public static string[] Read(string mark) => [.. mark.Split(Separator, StringSplitOptions.RemoveEmptyEntries).Where(c => c[0] != Serial)];

    /// <summary>
    /// The chips of <paramref name="item"/>: a limb's, or a Skill Chip's own skill.
    /// </summary>
    public static string[] Of(ItemInstance item) => item.Tags.Length == 0 ? [] : Read(item.TagOf(RoboticsMod.Id));

    /// <summary>
    /// Whether <paramref name="limb"/> is a robotic limb that can take the chip: room for one more, none of its kind whatever
    /// the grade, and an arm for an arm's chip.
    /// </summary>
    /// <param name="limb">The limb.</param>
    /// <param name="code">The chip.</param>
    /// <param name="without">A chip of the limb that comes out first; null for none.</param>
    public static bool Fits(ItemInstance limb, string code, string? without = null)
    {
        if (!s_slots.TryGetValue(limb.Record, out int slot) || (ArmsOnly(code) && !IsArm(slot))) return false;

        string[] chips = [.. Of(limb).Where(c => c != without)];
        return chips.Length < PerLimb && !Has(chips, code);
    }

    /// <summary>
    /// Whether one of <paramref name="chips"/> is of the same kind as <paramref name="code"/>.
    /// </summary>
    public static bool Has(IEnumerable<string> chips, string code) => chips.Any(c => ChipGrades.KindOf(c) == ChipGrades.KindOf(code));

    /// <summary>
    /// The code of the chip that <paramref name="item"/> is; null for anything else, and for a Skill Chip without a skill.
    /// </summary>
    public static string? CodeOf(ItemInstance item) => CodeOf(item.Record, item.Tags.Length == 0 ? "" : item.TagOf(RoboticsMod.Id));

    /// <summary>
    /// The code of a chip item by its record and mark. Chips of 0.11.0 have the Standard record and their grade in the mark.
    /// </summary>
    public static string? CodeOf(string record, string mark)
    {
        if (!ChipData.TryFind(record, out var chip)) return null;

        string? marked = Read(mark).FirstOrDefault();
        string? kind = chip.Code ?? (marked is null ? null : ChipGrades.KindOf(marked));
        if (kind is null) return null;

        bool byMark = chip.Grade == ChipGrades.Standard && marked is not null && ChipGrades.KindOf(marked) == kind;
        return ChipGrades.Code(kind, byMark ? ChipGrades.Of(marked!) : chip.Grade);
    }

    /// <summary>
    /// Makes a new chip item, of whatever kind and grade, the one with <paramref name="code"/>, which nothing stacks with. Only for an item that is
    /// not in the world yet: one made here, or one the game asks the mods about as it makes it.
    /// </summary>
    /// <param name="chip">The item; all chip records are alike but for their names, icons and prices.</param>
    /// <param name="code">The chip it becomes.</param>
    /// <param name="serial">A number of its own.</param>
    public static void Become(ItemInstance chip, string code, ulong serial)
    {
        if (ChipData.RecordOf(code) is not { } record || !ChipData.TryFind(record, out var found)) return;

        SetRecord(chip, record);
        SetName(chip, found.Name);
        string own = Serial + serial.ToString("x", CultureInfo.InvariantCulture);
        chip.SetTag(RoboticsMod.Id, IsSkill(code) ? ChipGrades.KindOf(code) + Separator + own : own);
    }

    /// <summary>
    /// The setter of <see cref="ItemInstance.Record"/>, which C# lets only an object initializer call. The engine's hook for new items hands over a
    /// finished item and has no way to put another in its place.
    /// </summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_" + nameof(ItemInstance.Record))]
    static extern void SetRecord(ItemInstance item, string record);

    /// <summary>
    /// The setter of <see cref="ItemInstance.Name"/>, as <see cref="SetRecord"/>.
    /// </summary>
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_" + nameof(ItemInstance.Name))]
    static extern void SetName(ItemInstance item, string name);

    /// <summary>
    /// Whether <paramref name="item"/> is a robotic limb.
    /// </summary>
    public static bool IsLimb(ItemInstance item) => s_slots.ContainsKey(item.Record);

    /// <summary>
    /// Takes a chip off a limb.
    /// </summary>
    public static void Remove(ItemInstance limb, string code) => limb.SetTag(RoboticsMod.Id, string.Join(Separator, Of(limb).Where(c => c != code)));

    /// <summary>
    /// Puts a chip on a limb it <see cref="Fits"/>; false, the limb unchanged, when it does not.
    /// </summary>
    public static bool Install(ItemInstance limb, string code)
    {
        if (!Fits(limb, code)) return false;

        limb.SetTag(RoboticsMod.Id, string.Join(Separator, Of(limb).Append(code)));
        return true;
    }

    /// <summary>
    /// A skill chip's code drawn from all there are by <paramref name="roll"/>.
    /// </summary>
    public static string SkillBy(ulong roll)
    {
        var all = SkillChips();
        return all[Rng.Int(roll, all.Count)];
    }
}
