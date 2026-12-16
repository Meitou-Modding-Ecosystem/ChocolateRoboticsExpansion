using System.Collections.Frozen;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The upgrade chips of robotic limbs (docs/limb-chips.md): what each is called and where it fits, and the mark that keeps them on an item. A chip
/// is written as a short code; a limb's mark lists the codes of its chips, a Skill Chip's holds its one skill.
/// </summary>
public static class LimbChips
{
    /// <summary>
    /// Unarmed hits stun; arms only.
    /// </summary>
    public const string ShockPalm = "shock";

    /// <summary>
    /// Faster attacks; arms only.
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
    /// The most chips one limb takes.
    /// </summary>
    public const int PerLimb = 2;

    /// <summary>
    /// The game's skills with the names their chips show.
    /// </summary>
    static readonly (StatsEnumerated Stat, string Name)[] GameSkills =
    [
        (StatsEnumerated.Strength, "Strength"), (StatsEnumerated.Dexterity, "Dexterity"), (StatsEnumerated.Toughness, "Toughness"),
        (StatsEnumerated.Perception, "Perception"), (StatsEnumerated.Athletics, "Athletics"), (StatsEnumerated.Swimming, "Swimming"),
        (StatsEnumerated.MeleeAttack, "Melee Attack"), (StatsEnumerated.MeleeDefence, "Melee Defence"), (StatsEnumerated.Dodge, "Dodge"),
        (StatsEnumerated.MartialArts, "Martial Arts"), (StatsEnumerated.Katanas, "Katanas"), (StatsEnumerated.Sabres, "Sabres"),
        (StatsEnumerated.Hackers, "Hackers"), (StatsEnumerated.HeavyWeapons, "Heavy Weapons"), (StatsEnumerated.Blunt, "Blunt"),
        (StatsEnumerated.Polearms, "Polearms"), (StatsEnumerated.Turrets, "Turrets"), (StatsEnumerated.Crossbows, "Crossbows"),
        (StatsEnumerated.FriendlyFire, "Precision Shooting"), (StatsEnumerated.Stealth, "Stealth"), (StatsEnumerated.Lockpicking, "Lockpicking"),
        (StatsEnumerated.Thieving, "Thievery"), (StatsEnumerated.Assassination, "Assassination"), (StatsEnumerated.Medic, "Field Medic"),
        (StatsEnumerated.Engineering, "Engineer"), (StatsEnumerated.Robotics, "Robotics"), (StatsEnumerated.Science, "Science"),
        (StatsEnumerated.SmithingWeapon, "Weapon Smith"), (StatsEnumerated.SmithingArmour, "Armour Smith"),
        (StatsEnumerated.SmithingBow, "Crossbow Smith"), (StatsEnumerated.Labouring, "Labouring"), (StatsEnumerated.Farming, "Farming"),
        (StatsEnumerated.Cooking, "Cooking"),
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
        if (code.StartsWith(GameSkill, StringComparison.Ordinal))
            return StatsInfo.FromFieldName(code[GameSkill.Length..]) is var stat && stat != StatsEnumerated.None ? ModifierTarget.Of(stat) : null;

        return code.StartsWith(AddedSkill, StringComparison.Ordinal) && ModSkills.Find(code[AddedSkill.Length..]) is { } skill
            ? ModifierTarget.Of(skill)
            : null;
    }

    /// <summary>
    /// What the chip is called: a skill chip by its skill alone.
    /// </summary>
    public static string NameOf(string code)
    {
        if (code.StartsWith(AddedSkill, StringComparison.Ordinal)) return ModSkills.Find(code[AddedSkill.Length..])?.Label ?? "Unknown skill";
        if (code.StartsWith(GameSkill, StringComparison.Ordinal))
        {
            var stat = StatsInfo.FromFieldName(code[GameSkill.Length..]);
            return Array.Find(GameSkills, s => s.Stat == stat).Name ?? "Unknown skill";
        }

        return code switch { ShockPalm => "Shock Palm", Overclock => "Overclock", Frame => "Reinforced Frame", _ => "Unknown chip" };
    }

    /// <summary>
    /// Whether the chip runs on power cores.
    /// </summary>
    public static bool NeedsPower(string code) => code is ShockPalm or Overclock;

    /// <summary>
    /// Whether the chip fits arms alone.
    /// </summary>
    static bool ArmsOnly(string code) => code is ShockPalm or Overclock;

    /// <summary>
    /// The codes in a mark.
    /// </summary>
    public static string[] Read(string mark) => mark.Split(Separator, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// The chips of <paramref name="item"/>: a limb's, or a Skill Chip's own skill.
    /// </summary>
    public static string[] Of(ItemInstance item) => item.Tags.Length == 0 ? [] : Read(item.TagOf(RoboticsMod.Id));

    /// <summary>
    /// Whether <paramref name="limb"/> is a robotic limb that can take the chip: room for one more, none like it, and an arm for the arms' chips.
    /// </summary>
    /// <param name="limb">The limb.</param>
    /// <param name="code">The chip.</param>
    /// <param name="without">A chip of the limb that comes out first; null for none.</param>
    public static bool Fits(ItemInstance limb, string code, string? without = null)
    {
        if (!s_slots.TryGetValue(limb.Record, out int slot) || (ArmsOnly(code) && slot > 1)) return false;

        string[] chips = Of(limb);
        return !chips.Contains(code) && chips.Count(c => c != without) < PerLimb;
    }

    /// <summary>
    /// The code of the chip that <paramref name="item"/> is; null for anything else, and for a Skill Chip without a skill.
    /// </summary>
    public static string? CodeOf(ItemInstance item) => item.Record == ChipData.SkillChip
        ? Of(item).FirstOrDefault()
        : ChipData.Plain.Where(c => RoboticsData.IdOf(c.Number) == item.Record).Select(c => c.Code).FirstOrDefault();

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
