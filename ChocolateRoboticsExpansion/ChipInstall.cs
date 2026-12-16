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

    public string Id => RoboticsMod.Id;

    /// <summary>
    /// Adds the right clicks and the texts.
    /// </summary>
    public static void Add(ModContext c)
    {
        LimbChips.Learn(c.Data);
        foreach (var chip in ChipData.Plain) c.AddItemUse(RoboticsData.IdOf(chip.Number), use => Use(use, chip.Code));
        c.AddItemUse(ChipData.SkillChip, UseSkillChip);
        c.AddUi(new ChipInstall());
    }

    public void Register(UiRegistration registration)
    {
        registration.AddText(text => text.Kind == ShownTextKind.Record && text.Key == ChipData.SkillChip && text.Field == ShownText.RecordName
            && LimbChips.Read(text.TagOf(RoboticsMod.Id)) is [var skill] ? $"{text.Text}: {LimbChips.NameOf(skill)}" : null);
        registration.AddItemTooltipLines(item => item.Record == ChipData.SkillChip || item.Tags.Length == 0 ? [] : Lines(item.TagOf(RoboticsMod.Id)));
    }

    /// <summary>
    /// A limb's tooltip lines: one for each chip.
    /// </summary>
    public static IEnumerable<UiItemTooltipLine> Lines(string mark) => LimbChips.Read(mark)
        .Select(code => new UiItemTooltipLine("-Chip", LimbChips.NameOf(code) + (LimbChips.IsSkill(code) ? $" +{LimbChipSystem.SkillPoints}" : "")));

    /// <summary>
    /// Installs the clicked Skill Chip. One whose skill nobody rolled (a debug gift) is read by its first click instead.
    /// </summary>
    public static bool UseSkillChip(ItemUse use)
    {
        if (LimbChips.Of(use.Item) is [var skill]) return Use(use, skill);

        skill = LimbChips.SkillBy(Rng.Hash(use.World.Seed, (ulong)use.World.Tick, Purpose));
        use.Item.SetTag(RoboticsMod.Id, skill);
        use.World.Post($"This Skill Chip teaches {LimbChips.NameOf(skill)}");
        return true;
    }

    /// <summary>
    /// Installs the clicked chip in the first limb that can take it, and uses it up. The click is always used, so a chip that fits nowhere stays
    /// where it is.
    /// </summary>
    public static bool Use(ItemUse use, string code)
    {
        if (!use.World.Characters.TryResolveNext(use.User, out int slot) || use.World.Characters.Cold(slot) is not { } cold) return true;

        string name = LimbChips.NameOf(code);
        if (Target(cold.Medical, use.Inventory, code) is not { } limb)
        {
            use.World.Post($"{cold.Name} has no robotic limb that can take the {name} chip");
            return true;
        }

        if (!use.Inventory.RemoveOne(use.Item)) return true;

        LimbChips.Install(limb, code);
        use.World.Post($"{name} chip installed in {limb.ShownName()}");
        return true;
    }

    /// <summary>
    /// The limb a chip goes in: a fitted one, else one carried. A skill a fitted limb already has would not add up, so its chip goes only in a
    /// carried limb.
    /// </summary>
    public static ItemInstance? Target(MedicalState? medical, Inventory inventory, string code)
    {
        var fitted = SlotOrder.Select(slot => medical?.LimbPart(slot)).Where(part => part?.Limb == LimbState.Replaced)
            .Select(part => part!.ReplacementItem).OfType<ItemInstance>().ToList();
        bool known = LimbChips.IsSkill(code) && fitted.Exists(limb => LimbChips.Of(limb).Contains(code));
        return (known ? null : fitted.Find(limb => LimbChips.Fits(limb, code)))
            ?? inventory.All().FirstOrDefault(item => !fitted.Contains(item) && LimbChips.Fits(item, code));
    }
}
