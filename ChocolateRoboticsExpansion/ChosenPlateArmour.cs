using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using static ChocolateRoboticsExpansion.CrabArmour;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Chosen Plate armour (docs/armour-models.md): ivory plate over a ribbed grey bodysuit, with a horned helm closed over the neck. Like the
/// Hatamoto armour it has no research of its own: Pre-Collapse Armor Patterns unlocks it at the power armour bench, which makes it.
/// The cuirass is an exoskeleton (<see cref="ExoskeletonSystem"/>).
/// </summary>
public static class ChosenPlateArmour
{
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\chosenplate\cre_chosenplate_";

    // Placeholders: the Hatamoto pieces' stats (HatamotoArmour), until the set gets its own.
    static readonly Piece[] Pieces =
    [
        new(4097, 4096, ModText.Mark("Chosen Plate Cuirass"), "cuirass", 5, (4, 6), 24, [(Chest, 90), (Stomach, 80), (LeftArm, 75), (RightArm, 75)], -12.6f,
            2.2f,
            [("combat speed mult", 0.95f), ("stealth mult", 0), ("cut def bonus", 0.1f), ("blunt def bonus", 0.1f), ("pierce def mult", 1.2f),
                ("cut into stun", 0.1f), ("dexterity mult", 0.75f), ("relative price mult", 5 * 0.8f)],
            [("level bonus", 0), ("combat attk bonus", 0), ("combat skill bonus", -5), ("unarmed bonus", -10)],
            ModText.Mark("An ivory breastplate stamped with a bronze sigil, over a ribbed grey bodysuit with plated sleeves to the wrists, belted with"
            + " bronze buckles above a skull-faced plate."),
            HideBody: "trunk, left upper arm, right upper arm, left forearm, right forearm"),
        new(4099, 4098, ModText.Mark("Chosen Plate Helm"), "helm", 3, (3, 3), 6, [(Head, 100)], -19.4f, 2,
            [("combat speed mult", 1), ("stealth mult", 1), ("cut def bonus", 0), ("blunt def bonus", 0.1f), ("pierce def mult", 1), ("cut into stun", 0.15f),
                ("dexterity mult", 1), ("relative price mult", 5 * 1f)],
            [("level bonus", 5), ("combat skill bonus", -5)],
            ModText.Mark("An ivory helm with a dark visor, bronze discs over the ears and six curved horns, on a ribbed grey gorget closed over the"
            + " neck."),
            HideBody: "head, neck"),
        new(4101, 4100, ModText.Mark("Chosen Plate Greaves"), "greaves", 6, (4, 5), 18, [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], -7.5f, 2.35f,
            [("combat speed mult", 0.96f), ("stealth mult", 0.25f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0.1f),
                ("dexterity mult", 1), ("relative price mult", 5 * 1f)],
            [("level bonus", -5), ("unarmed bonus", -10)],
            ModText.Mark("Padded grey leggings under long ivory plates on the thighs and shins, hinged at the knees with bronze joints."),
            Hide: HiddenBodies.Legs | HiddenBodies.Hips, HideBody: "pelvis, left thigh, right thigh, left shin, right shin"),
        new(4103, 4102, ModText.Mark("Chosen Plate Boots"), "boots", 9, (3, 3), 4, [(LeftLeg, 20), (RightLeg, 20)], -3, 1.6f,
            [("combat speed mult", 0.99f), ("stealth mult", 0.5f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0),
                ("dexterity mult", 1), ("relative price mult", 5 * 0.2f)],
            [],
            ModText.Mark("Heavy bronze boots with riveted straps across the instep, on deep treaded soles."), Hide: 0, HideBody: "feet"),
    ];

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
        var research = file.Records.First(r => r.StringId == PowerArmourBench.ResearchId);
        if (!research.References.TryGetValue("enable armour", out var armour)) research.References["enable armour"] = armour = [];
        foreach (string id in ids) armour.Add(new FcsReference(id, 0, 0, 0));
    }
}
