using GutenStructure.Localisation;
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
public sealed class ChipInstall(ChipWork work) : IUiExtension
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
    static readonly string[] SlotNames = [ModText.Mark("Left arm"), ModText.Mark("Right arm"), ModText.Mark("Left leg"), ModText.Mark("Right leg")];

    /// <summary>
    /// Where a limb is that nobody wears.
    /// </summary>
    public const string Carried = "Carried";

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
    public static ChipInstall Add(ModContext c, ChipWork work)
    {
        LimbChips.Learn(c.Data);
        var install = new ChipInstall(work);
        install._choice.Add(c);
        foreach (var chip in ChipData.Items) c.AddItemUse(chip.Id, install.UseChip);
        c.AddUi(install);
        return install;
    }

    public void Register(UiRegistration registration)
    {
        registration.AddText(text => text.Kind == ShownTextKind.Record && text.Field == ShownText.RecordName && ChipData.TryFind(text.Key, out var chip)
            && LimbChips.CodeOf(text.Key, text.TagOf(RoboticsMod.Id)) is { } code ? ShownName(chip, code) : null);
        registration.AddItemTooltipLines(item => ChipData.TryFind(item.Record, out _)
            ? ChipLines(LimbChips.CodeOf(item.Record, item.TagOf(RoboticsMod.Id)))
            : item.Record == RocketArmour.PackId ? FuelLines(item.TagOf(RoboticsMod.Id))
            : item.Tags.Length == 0 ? [] : Lines(item.Record, item.TagOf(RoboticsMod.Id)));
    }

    /// <summary>
    /// A limb's tooltip lines: one for each chip.
    /// </summary>
    public static IEnumerable<UiItemTooltipLine> Lines(string record, string mark) => LimbChips.Read(mark)
        .Select(code => new UiItemTooltipLine("-Chip", $"{LimbChips.NameOf(code)} {ChipGrades.EffectOf(code, LimbChips.IsArm(record))}"));

    /// <summary>
    /// A Rocket Pack's tooltip line: the days its fuel lasts (<see cref="RocketPackSystem"/> writes them on it); none on one never worn.
    /// </summary>
    public static IEnumerable<UiItemTooltipLine> FuelLines(string days) =>
        days.Length == 0 ? [] : [new UiItemTooltipLine("-" + ModText.Get("Fuel left"), ModText.Format("{1} days", days))];

    /// <summary>
    /// A loose chip's name: a Skill Chip's with its skill; a chip of 0.11.0 with the grade its record does not have.
    /// </summary>
    static string? ShownName((string? Code, int Grade, string Name) chip, string code) => chip.Code is null ? ModText.Format("Skill Chip: {1}", LimbChips.NameOf(code))
        : ChipGrades.Of(code) != chip.Grade ? ChipGrades.Titled(chip.Name, ChipGrades.Of(code)) : null;

    /// <summary>
    /// A loose chip's tooltip lines: its grade and what it does; none for a Skill Chip without a skill.
    /// </summary>
    public static IEnumerable<UiItemTooltipLine> ChipLines(string? code) => code is null ? [] :
        [new UiItemTooltipLine("-Grade", ChipGrades.NameOf(ChipGrades.Of(code))), new UiItemTooltipLine("-Effect", ChipGrades.EffectOf(code))];

    /// <summary>
    /// Installs the clicked chip. A Skill Chip whose skill nobody rolled (a debug gift) is read by its first click instead.
    /// </summary>
    public bool UseChip(ItemUse use)
    {
        if (LimbChips.CodeOf(use.Item) is { } code) return Use(use, code);

        string skill = LimbChips.SkillBy(Rng.Hash(use.World.Seed, (ulong)use.World.Tick, Purpose));
        use.Item.SetTag(RoboticsMod.Id, skill);
        use.World.Post(ModText.Format("This Skill Chip teaches {1}", LimbChips.NameOf(skill)));
        return true;
    }

    /// <summary>
    /// Has the user install the clicked chip in the limb that can take it; with more than one such limb the player is asked which. The click is
    /// always used, so a chip that fits nowhere stays where it is. A co-op player of another faction has no window here: theirs goes into the first.
    /// </summary>
    public bool Use(ItemUse use, string code)
    {
        if (!use.World.Characters.TryResolveNext(use.User, out int slot) || use.World.Characters.Cold(slot) is not { } cold) return true;

        var limbs = Targets(cold.Medical, use.Inventory, code);
        if (limbs.Count == 0)
            use.World.Post(ModText.Format("{1} has no robotic limb that can take the {2} chip", cold.Name, LimbChips.NameOf(code)));
        else if (limbs.Count == 1 || cold.Faction != use.World.Player.Faction)
            Order(use, code, limbs[0].Limb);
        else
            _choice.Ask(ModText.Format("Install {1} in:", LimbChips.NameOf(code)), [.. limbs.Select(l => l.Line)], (_, row) => Order(use, code, limbs[row].Limb));
        return true;
    }

    /// <summary>
    /// Orders the work of installing the chip in the limb, which stops when one of them has moved.
    /// </summary>
    void Order(ItemUse use, string code, ItemInstance limb) => work.Order(use.World, new ChipWork.Job(use.User, limb, use.Item, code, null,
        world => Holder(world, use.User) is { Inventory: { } bag } cold && bag.All().Contains(use.Item) && Limbs(cold.Medical, bag) is var limbs
            && limbs.Exists(l => l.Limb == limb) && Takes(limbs, limb, code)
                ? null
                : ModText.Format("The {1} chip can no longer go in there", LimbChips.NameOf(code)),
        world => Holder(world, use.User) is { Inventory: { } bag } && Install(world, bag, use.Item, limb, code)));

    /// <summary>
    /// The character; null once it is gone.
    /// </summary>
    static CharacterCold? Holder(World world, CharacterId who) => world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Cold(slot) : null;

    /// <summary>
    /// Moves the chip from the inventory into the limb; false when either will not have it.
    /// </summary>
    public static bool Install(World world, Inventory inventory, ItemInstance chip, ItemInstance limb, string code)
    {
        if (!LimbChips.Fits(limb, code) || !inventory.RemoveOne(chip)) return false;

        LimbChips.Install(limb, code);
        world.Post(ModText.Format("{1} chip installed in {2}", LimbChips.NameOf(code), limb.ShownName()));
        return true;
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
        ModText.Format("{1}: {2} ({3})", ModText.Get(where), limb.ShownName(),
            LimbChips.Of(limb) is { Length: > 0 } chips ? string.Join(", ", chips.Select(LimbChips.NameOf)) : ModText.Get("no chips"));
}
