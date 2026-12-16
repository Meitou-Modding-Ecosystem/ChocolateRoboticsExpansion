using System.Globalization;
using Meitou.Game.Ui;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's side of limb chips (docs/limb-chips.md): a right click on a chip installs it, a Skill Chip is named after its skill, and a limb's
/// tooltip lists its chips.
/// </summary>
public sealed class ChipInstall : IUiExtension
{
    /// <summary>
    /// The random stream of a Skill Chip read by its first click.
    /// </summary>
    const RngPurpose Purpose = (RngPurpose)8141;

    /// <summary>
    /// The limb slots in the order a chip tries them: right arm, left arm, right leg, left leg.
    /// </summary>
    static readonly int[] SlotOrder = [1, 0, 3, 2];

    /// <summary>
    /// The limb slots' names.
    /// </summary>
    static readonly string[] SlotNames = ["Left arm", "Right arm", "Left leg", "Right leg"];

    /// <summary>
    /// Where a limb is that nobody wears.
    /// </summary>
    const string Carried = "Carried";

    /// <summary>
    /// Asks the player when a chip could go into more than one limb.
    /// </summary>
    readonly LimbChoice _choice = new();

    /// <summary>
    /// The question waiting for an answer.
    /// </summary>
    public LimbChoice Choice => _choice;

    public string Id => RoboticsMod.Id;

    /// <summary>
    /// Adds the right clicks and the texts.
    /// </summary>
    public static ChipInstall Add(ModContext c)
    {
        LimbChips.Learn(c.Data);
        var install = new ChipInstall();
        install._choice.Add(c);
        foreach (var chip in ChipData.Plain) c.AddItemUse(RoboticsData.IdOf(chip.Number), use => install.Use(use, LimbChips.CodeOf(use.Item) ?? chip.Code));
        c.AddItemUse(ChipData.SkillChip, install.UseSkillChip);
        c.AddUi(install);
        return install;
    }

    public void Register(UiRegistration registration)
    {
        registration.AddText(text => text.Kind == ShownTextKind.Record && text.Key == ChipData.SkillChip && text.Field == ShownText.RecordName
            && LimbChips.Read(text.TagOf(RoboticsMod.Id)) is [var skill] ? $"{text.Text}: {LimbChips.NameOf(skill)}" : null);
        registration.AddText(text => text.Kind == ShownTextKind.Record && text.Field == ShownText.RecordName && LimbChips.PlainOf(text.Key) is not null
            && LimbChips.CodeOf(text.Key, text.TagOf(RoboticsMod.Id)) is { } code && ChipGrades.Of(code) != ChipGrades.Standard
            ? $"{text.Text} ({ChipGrades.NameOf(ChipGrades.Of(code))})" : null);
        registration.AddItemTooltipLines(item => item.Record == ChipData.SkillChip || LimbChips.PlainOf(item.Record) is not null
            ? ChipLines(LimbChips.CodeOf(item.Record, item.TagOf(RoboticsMod.Id)))
            : item.Tags.Length == 0 ? [] : Lines(item.TagOf(RoboticsMod.Id)));
    }

    /// <summary>
    /// A limb's tooltip lines: one for each chip.
    /// </summary>
    public static IEnumerable<UiItemTooltipLine> Lines(string mark) => LimbChips.Read(mark)
        .Select(code => new UiItemTooltipLine("-Chip", $"{LimbChips.NameOf(code)} {ChipGrades.EffectOf(code)}"));

    /// <summary>
    /// The grade's name, with its price against a Standard chip's when that differs.
    /// </summary>
    static string GradeLine(string code) => ChipGrades.NameOf(ChipGrades.Of(code))
        + (ChipGrades.Of(code) == ChipGrades.Standard ? "" : string.Create(CultureInfo.InvariantCulture, $" (trades at x{ChipGrades.PriceOf(code)})"));

    /// <summary>
    /// A loose chip's tooltip lines: its grade and what it does; none for a Skill Chip without a skill. The game's own Value line outside a trade
    /// window is a Standard chip's, so the grade's line says what it is worth against that.
    /// </summary>
    public static IEnumerable<UiItemTooltipLine> ChipLines(string? code) => code is null ? [] :
        [new UiItemTooltipLine("-Grade", GradeLine(code)), new UiItemTooltipLine("-Effect", ChipGrades.EffectOf(code))];

    /// <summary>
    /// Installs the clicked Skill Chip. One whose skill nobody rolled (a debug gift) is read by its first click instead.
    /// </summary>
    public bool UseSkillChip(ItemUse use)
    {
        if (LimbChips.Of(use.Item) is [var skill]) return Use(use, skill);

        skill = LimbChips.SkillBy(Rng.Hash(use.World.Seed, (ulong)use.World.Tick, Purpose));
        use.Item.SetTag(RoboticsMod.Id, skill);
        use.World.Post($"This Skill Chip teaches {LimbChips.NameOf(skill)}");
        return true;
    }

    /// <summary>
    /// Installs the clicked chip in the limb that can take it, and uses it up; with more than one such limb the player is asked which. The click is
    /// always used, so a chip that fits nowhere stays where it is. A co-op player of another faction has no window here: theirs goes into the first.
    /// </summary>
    public bool Use(ItemUse use, string code)
    {
        if (!use.World.Characters.TryResolveNext(use.User, out int slot) || use.World.Characters.Cold(slot) is not { } cold) return true;

        var limbs = Targets(cold.Medical, use.Inventory, code);
        if (limbs.Count == 0)
            use.World.Post($"{cold.Name} has no robotic limb that can take the {LimbChips.NameOf(code)} chip");
        else if (limbs.Count == 1 || cold.Faction != use.World.Player.Faction)
            Install(use.World, use.Inventory, use.Item, limbs[0].Limb, code);
        else
            _choice.Ask($"Install {LimbChips.NameOf(code)} in:", [.. limbs.Select(l => l.Line)], (world, row) => Chosen(world, use, code, limbs[row].Limb));
        return true;
    }

    /// <summary>
    /// Installs the chip in the limb the player picked, unless one of them has moved while the window was open.
    /// </summary>
    static void Chosen(World world, ItemUse use, string code, ItemInstance limb)
    {
        if (!world.Characters.TryResolveNext(use.User, out int slot) || world.Characters.Cold(slot) is not { Inventory: { } inventory } cold) return;

        if (inventory.All().Contains(use.Item) && Targets(cold.Medical, inventory, code).Exists(t => t.Limb == limb))
            Install(world, inventory, use.Item, limb, code);
        else
            world.Post($"{cold.Name} can no longer install the {LimbChips.NameOf(code)} chip there");
    }

    /// <summary>
    /// Moves the chip from the inventory into the limb.
    /// </summary>
    public static void Install(World world, Inventory inventory, ItemInstance chip, ItemInstance limb, string code)
    {
        if (!inventory.RemoveOne(chip)) return;

        LimbChips.Install(limb, code);
        world.Post($"{LimbChips.NameOf(code)} chip installed in {limb.ShownName()}");
    }

    /// <summary>
    /// The limbs a chip could go in, with the line that names each: the fitted ones, then those carried, limbs that read the same only once. A
    /// skill a fitted limb already has would not add up, so its chip goes only in a carried limb.
    /// </summary>
    public static List<(ItemInstance Limb, string Line)> Targets(MedicalState? medical, Inventory inventory, string code)
    {
        var limbs = Limbs(medical, inventory);
        return
        [
            .. limbs.Where(l => Takes(limbs, l.Limb, code)).Select(l => (l.Limb, Line(l.Where, l.Limb)))
                .DistinctBy(l => l.Item2).Take(LimbChoice.MostRows),
        ];
    }

    /// <summary>
    /// Whether the chip can go into <paramref name="limb"/>, one of <paramref name="limbs"/>, after <paramref name="without"/> has come out of it.
    /// </summary>
    internal static bool Takes(List<(ItemInstance Limb, string Where)> limbs, ItemInstance limb, string code, string? without = null) =>
        LimbChips.Fits(limb, code, without) && !(LimbChips.IsSkill(code) && limbs.Exists(l => l.Limb == limb && l.Where != Carried)
            && limbs.Exists(l => l.Where != Carried && LimbChips.Has(LimbChips.Of(l.Limb).Where(c => l.Limb != limb || c != without), code)));

    /// <summary>
    /// The items fitted as limbs, right arm first, then everything carried, each with where it is.
    /// </summary>
    public static List<(ItemInstance Limb, string Where)> Limbs(MedicalState? medical, Inventory inventory)
    {
        var fitted = SlotOrder.Select(slot => (Slot: slot, Part: medical?.LimbPart(slot)))
            .Where(l => l.Part is { Limb: LimbState.Replaced, ReplacementItem: not null })
            .Select(l => (Limb: l.Part!.ReplacementItem!, Where: SlotNames[l.Slot])).ToList();
        return [.. fitted, .. inventory.All().Where(item => !fitted.Exists(l => l.Limb == item)).Select(item => (item, Carried))];
    }

    /// <summary>
    /// How the window names a limb: where it is, what it is and the chip it has.
    /// </summary>
    static string Line(string where, ItemInstance limb) =>
        $"{where}: {limb.ShownName()} ({(LimbChips.Of(limb) is { Length: > 0 } chips ? string.Join(", ", chips.Select(LimbChips.NameOf)) : "no chips")})";
}
