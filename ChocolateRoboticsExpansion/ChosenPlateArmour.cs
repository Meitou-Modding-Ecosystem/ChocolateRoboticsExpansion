using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using static ChocolateRoboticsExpansion.CrabArmour;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Chosen Plate armour (docs/armour-models.md): ivory plate over a ribbed grey bodysuit, with a horned helm closed over the neck. Like the
/// other powered sets it is made at the power armour bench, once Powered Armor (Chosen) is researched after Pre-Collapse Armor Patterns.
/// The cuirass is an exoskeleton (<see cref="ExoskeletonSystem"/>).
/// </summary>
public static class ChosenPlateArmour
{
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\chosenplate\cre_chosenplate_";

    static readonly Piece[] Pieces =
    [
        new(4097, 4096, ModText.Mark("Chosen Plate Cuirass"), "cuirass", 5, (4, 6), -12.6f,
            2.2f,
            ModText.Mark("An ivory breastplate stamped with a bronze sigil, over a ribbed grey bodysuit with plated sleeves to the wrists, belted with"
            + " bronze buckles above a skull-faced plate."),
            HideBody: HiddenBodies.CuirassRegions),
        new(4099, 4098, ModText.Mark("Chosen Plate Helm"), "helm", 3, (3, 3), -19.4f, 2,
            ModText.Mark("An ivory helm with a dark visor, bronze discs over the ears and six curved horns, on a ribbed grey gorget closed over the"
            + " neck."),
            HideBody: "head, neck"),
        new(4101, 4100, ModText.Mark("Chosen Plate Greaves"), "greaves", 6, (4, 5), -7.5f, 2.35f,
            ModText.Mark("Padded grey leggings under long ivory plates on the thighs and shins, hinged at the knees with bronze joints."),
            Hide: HiddenBodies.Hips, HideBody: HiddenBodies.LegRegions),
        new(4103, 4102, ModText.Mark("Chosen Plate Boots"), "boots", 9, (4, 2), -3, 1.6f,
            ModText.Mark("Heavy bronze boots with riveted straps across the instep, on deep treaded soles."), Hide: 0, HideBody: "feet"),
    ];

    /// <summary>
    /// The number of the research that unlocks the set.
    /// </summary>
    const int Research = 4120;

    /// <summary>
    /// The record ids of the cuirass, the helm, the greaves and the boots.
    /// </summary>
    public static readonly string CuirassId = RoboticsData.IdOf(4097), HelmId = RoboticsData.IdOf(4099), GreavesId = RoboticsData.IdOf(4101),
        BootsId = RoboticsData.IdOf(4103);

    /// <summary>
    /// Adds the pieces and their materials to <paramref name="file"/>, the pieces to the power armour bench and to what its research unlocks.
    /// After <see cref="PowerArmourBench.AddTo"/>.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        foreach (var piece in Pieces) Add(file, piece, Assets);

        var ids = Pieces.Select(p => RoboticsData.IdOf(p.Number)).ToList();
        PowerArmourBench.Makes(file, "armour crafts", ids);
        var research = UpgradeData.New(Research, FcsRecordType.Research, ModText.Get("Powered Armor (Chosen)"));
        research.Strings["category"] = "Crafting";
        research.Strings["description"] = ModText.Get("Chosen Plate armour at the power armour bench, from Armour Plating and Skeleton Muscle. The cuirass"
            + " works as an exoskeleton.");
        research.Bools["blueprint only"] = research.Bools["is level upgrade"] = false;
        research.Floats["production mult"] = research.Floats["repeat mult"] = 1;
        research.Ints["level"] = 5;
        research.Ints["time"] = 18;
        foreach (string field in (string[])["money", "repeats", "power increase", "power capacity increase"]) research.Ints[field] = 0;
        research.References["cost"] = [new FcsReference(EngineeringResearch, 1, 0, 0), new FcsReference(AiCore, 1, 0, 0), new FcsReference(Books, 6, 0, 0)];
        research.References["requirements"] = [new FcsReference(PowerArmourBench.ResearchId, 0, 0, 0)];
        research.References["enable armour"] = [.. ids.Select(id => new FcsReference(id, 0, 0, 0))];
        file.Records.Add(research);
    }
}
