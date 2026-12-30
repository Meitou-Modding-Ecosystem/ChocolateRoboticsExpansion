using GutenStructure.Localisation;
using Meitou.Localisation;
using System.Globalization;
using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The grades of chips (docs/limb-chips.md "Grades"): the game's own, from Shoddy to Masterwork. A chip's code ends in <c>#</c> and its grade's
/// number, except a Standard one's, so the chips of older saves are Standard.
/// </summary>
public static class ChipGrades
{
    /// <summary>
    /// The lowest, the usual and the highest grade, by their numbers in <see cref="ArmourTooltip.GradeNames"/>.
    /// </summary>
    public const int Shoddy = 1, Standard = 2, Masterwork = 5;

    /// <summary>
    /// Starts the grade in a code.
    /// </summary>
    const char Mark = '#';

    /// <summary>
    /// For each grade from Shoddy up: how often a found or sold chip has it, in percent, its price before a shop's markup, and the Robotics skill
    /// that makes it at a bench.
    /// </summary>
    static readonly (int Percent, int Price, float Skill)[] Table = [(30, 600, 0), (40, 1600, 20), (18, 2500, 50), (9, 4500, 75), (3, 11000, 95)];

    /// <summary>
    /// The code without its grade: what kind of chip it is.
    /// </summary>
    public static string KindOf(string code) => Split(code).Kind;

    /// <summary>
    /// The grade of the chip.
    /// </summary>
    public static int Of(string code) => Split(code).Grade;

    /// <summary>
    /// The code of a chip of <paramref name="kind"/> and <paramref name="grade"/>.
    /// </summary>
    public static string Code(string kind, int grade) =>
        Math.Clamp(grade, Shoddy, Masterwork) is var number && number == Standard ? kind : kind + Mark + number.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The grade's name.
    /// </summary>
    public static string NameOf(int grade) => Loc.Tr(ArmourTooltip.GradeNames[grade]);

    /// <summary>
    /// <paramref name="name"/> with the grade, unless that is Standard.
    /// </summary>
    public static string Titled(string name, int grade) => grade == Standard ? ModText.Get(name) : $"{ModText.Get(name)} ({NameOf(grade)})";

    /// <summary>
    /// The price of a chip of <paramref name="grade"/>, whatever its kind, before a shop's markup.
    /// </summary>
    public static int PriceOf(int grade) => Table[grade - Shoddy].Price;

    /// <summary>
    /// The grade of a found or sold chip, for a <paramref name="roll"/> from 0 up to 1.
    /// </summary>
    public static int Rolled(float roll)
    {
        float left = roll * 100;
        for (int grade = Shoddy; grade < Masterwork; grade++)
        {
            left -= Table[grade - Shoddy].Percent;
            if (left < 0) return grade;
        }

        return Masterwork;
    }

    /// <summary>
    /// The grade of a chip made by someone with <paramref name="robotics"/> skill.
    /// </summary>
    public static int Made(float robotics) => Shoddy + Array.FindLastIndex(Table, g => robotics >= g.Skill || g.Skill == 0);

    /// <summary>
    /// The stun a Shock Palm adds to an unarmed blow.
    /// </summary>
    public static float Stun(string code) => 5 + 5 * Of(code);

    /// <summary>
    /// The share of attack speed, or in a leg of dodge speed, an Overclock adds.
    /// </summary>
    public static float Speed(string code) => 0.05f + 0.05f * Of(code);

    /// <summary>
    /// The share of its health a Reinforced Frame adds to its limb.
    /// </summary>
    public static float Health(string code) => 0.05f + 0.1f * Of(code);

    /// <summary>
    /// The points a skill chip adds.
    /// </summary>
    public static int Points(string code) => 10 + 5 * Of(code);

    /// <summary>
    /// What the chip does, in a few words.
    /// </summary>
    /// <param name="code">The chip.</param>
    /// <param name="inArm">Whether it is in an arm rather than a leg; null for a loose one.</param>
    public static string EffectOf(string code, bool? inArm = null) => KindOf(code) switch
    {
        LimbChips.ShockPalm => ModText.Format("+{1} stun", Stun(code).ToString("0", CultureInfo.InvariantCulture)),
        LimbChips.Overclock => ModText.Format(inArm switch { true => "+{1}% attack speed", false => "+{1}% dodge speed", _ => "+{1}% attack (arm) or dodge (leg) speed" },
            (Speed(code) * 100).ToString("0", CultureInfo.InvariantCulture)),
        LimbChips.Frame => ModText.Format("+{1}% limb health", (Health(code) * 100).ToString("0", CultureInfo.InvariantCulture)),
        _ => string.Create(CultureInfo.InvariantCulture, $"+{Points(code)}"),
    };

    /// <summary>
    /// Kind and grade of a code; one with a grade there is not is read as Standard.
    /// </summary>
    static (string Kind, int Grade) Split(string code)
    {
        if (code.Length < 3 || code[^2] != Mark) return (code, Standard);

        int grade = code[^1] - '0';
        return (code[..^2], grade is >= Shoddy and <= Masterwork ? grade : Standard);
    }
}
