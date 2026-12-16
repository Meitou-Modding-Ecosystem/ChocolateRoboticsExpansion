using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The limb chips' records (docs/limb-chips.md): the four items, where they are found and sold, and the research that lets a limb bench make the
/// three plain ones.
/// </summary>
public static class ChipData
{
    /// <summary>
    /// The research's record number.
    /// </summary>
    public const int Research = 4014;

    /// <summary>
    /// The Skill Chip's price before a shop's markup.
    /// </summary>
    public const int SkillPrice = 40000;

    /// <summary>
    /// The research that comes first, Skeleton Arms.
    /// </summary>
    internal const string SkeletonArms = "1533521-rebirth.mod";

    /// <summary>
    /// What the research costs, AI Cores.
    /// </summary>
    const string AiCore = "43392-changes_otto.mod";

    /// <summary>
    /// The Skill Chip's record id. One record for every skill: the skill is a mark on the item, so a skill another mod adds gets a chip as well.
    /// </summary>
    public static readonly string SkillChip = RoboticsData.IdOf(4013);

    /// <summary>
    /// The plain chips: record number, code, name, price before a shop's markup, icon and description.
    /// </summary>
    public static readonly IReadOnlyList<(int Number, string Code, string Name, int Price, string Icon, string Description)> Plain =
    [
        (4010, LimbChips.ShockPalm, "Shock Palm Chip", 12000, "cre_chip_shock",
            "For a robotic arm. Unarmed hits stun their target. With the power core setting on, it draws on the cores its wearer carries."),
        (4011, LimbChips.Overclock, "Overclock Chip", 12000, "cre_chip_overclock",
            "For a robotic arm. Attacks are faster. With the power core setting on, it draws on the cores its wearer carries."),
        (4012, LimbChips.Frame, "Reinforced Frame Chip", 8000, "cre_chip_frame", "For any robotic limb. The limb can take more damage."),
    ];

    /// <summary>
    /// The vendor lists that hold chips, with the weight of each plain chip and of the Skill Chip in each.
    /// </summary>
    public static readonly IReadOnlyList<(string List, int Plain, int Skill)> Stock =
    [
        ("48675-rebirth.mod", 5, 3),       // ancient lab
        ("51378-rebirth.mod", 5, 3),       // ancient lab ruins
        ("49936-rebirth.mod", 0, 1),       // library loot
        ("49375-rebirth.mod", 2, 1),       // hi-tech junk
        ("49941-rebirth.mod", 3, 1),       // lost armoury debris
        ("95829-__december17.mod", 12, 3), // robotics limb vendor (best)
        ("95772-rebirth.mod", 12, 0),      // robot limbs mid
    ];

    /// <summary>
    /// The limb benches' functionality records: the game's, and the Adamantium Limb Bench's, this package's or Age of Ashtron's own.
    /// </summary>
    public static readonly IReadOnlyList<string> Benches = ["96529-crafting.mod", RoboticsData.IdOf(2017), "1536674-Age of Ashtron.mod"];

    /// <summary>
    /// Adds the chips to <paramref name="file"/>.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game, float priceMult)
    {
        foreach (var chip in Plain) file.Records.Add(Item(RoboticsData.IdOf(chip.Number), chip.Name, chip.Price, chip.Icon, chip.Description, priceMult));
        file.Records.Add(Item(SkillChip, "Skill Chip", SkillPrice, "cre_chip_skill",
            $"For any robotic limb. Adds {LimbChipSystem.SkillPoints} points to one skill. Among the rarest things the old world left behind.", priceMult));

        foreach (var (list, plain, skill) in Stock)
        {
            if (UpgradeData.Change(file, game, list) is not { } record) continue;
            if (plain > 0) ReferToPlain(record, "items", plain);
            if (skill > 0) Refer(record, "items", SkillChip, skill);
        }

        foreach (string bench in Benches)
            if (UpgradeData.Change(file, game, bench) is { } record) ReferToPlain(record, "item crafts", 1);

        var research = UpgradeData.New(Research, FcsRecordType.Research, "Limb Upgrade Chips");
        research.Strings["category"] = "Crafting";
        research.Strings["description"] = "Chips for robotic limbs, made at a limb bench: Shock Palm, Overclock and Reinforced Frame.";
        research.Bools["blueprint only"] = false;
        research.Bools["is level upgrade"] = false;
        research.Floats["production mult"] = 1;
        research.Floats["repeat mult"] = 1;
        research.Ints["level"] = 5;
        research.Ints["time"] = 18;
        research.Ints["money"] = 0;
        research.Ints["repeats"] = 0;
        research.Ints["power increase"] = 0;
        research.Ints["power capacity increase"] = 0;
        Refer(research, "cost", AiCore, 2);
        Refer(research, "requirements", SkeletonArms, 0);
        ReferToPlain(research, "enable item", 0);
        file.Records.Add(research);
    }

    /// <summary>
    /// Adds the three plain chips to a record's list.
    /// </summary>
    static void ReferToPlain(FcsRecord record, string list, int value)
    {
        foreach (var chip in Plain) Refer(record, list, RoboticsData.IdOf(chip.Number), value);
    }

    /// <summary>
    /// Adds a reference to a record's list.
    /// </summary>
    static void Refer(FcsRecord record, string list, string to, int value)
    {
        if (!record.References.TryGetValue(list, out var all)) record.References[list] = all = [];
        all.Add(new FcsReference(to, value, 0, 0));
    }

    /// <summary>
    /// A chip's item record, lying on the ground as the game's CPU Unit does.
    /// </summary>
    static FcsRecord Item(string id, string name, int price, string icon, string description, float priceMult)
    {
        var chip = new FcsRecord { StringId = id, Flags = 0x10, RecordType = FcsRecordType.Item, Name = name };
        chip.Strings["description"] = description + " Right-click to install it in a fitted or carried limb. Only a Limb Workbench takes it out again.";
        chip.Filenames["mesh"] = chip.Filenames["ground mesh"] = @".\data\items\meshes\Item_CPU_Unit.mesh";
        chip.Filenames["physics file"] = @".\data\items\meshes\Item_Generic.xml";
        chip.Filenames["icon"] = $@".\mods\ChocolateRoboticsExpansion\items\icons\{icon}.png";
        chip.Bools["auto icon image"] = false;
        chip.Bools["artifact"] = false;
        chip.Bools["food crop"] = false;
        chip.Bools["has collision"] = true;
        chip.Bools["trade item"] = false;
        chip.Floats["charges"] = 1;
        chip.Floats["quality"] = 1;
        chip.Floats["weight kg"] = 1;
        chip.Ints["inventory footprint width"] = 2;
        chip.Ints["inventory footprint height"] = 2;
        chip.Ints["inventory sound"] = 14;
        chip.Ints["item function"] = 0;
        chip.Ints["production time"] = 12;
        chip.Ints["slot"] = 7; // none
        chip.Ints["stackable"] = 1;
        chip.Ints["value"] = UpgradeData.ValueFor(price, priceMult);
        chip.References["material"] = [new FcsReference("5263-lanterns_otto.mod", 0, 0, 0)];
        return chip;
    }
}
