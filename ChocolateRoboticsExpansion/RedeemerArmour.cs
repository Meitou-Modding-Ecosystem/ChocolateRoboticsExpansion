using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using static ChocolateRoboticsExpansion.CrabArmour;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Holy Redeemer and Unholy Defiler armour (docs/armour-models.md): one set in two finishes with the same stats, grey steel with a flame on
/// the breast, and darker gunmetal with the flame turned upside down. Like the Hatamoto armour they have no research of their own: Pre-Collapse
/// Armor Patterns unlocks them at the power armour bench, which makes them. Each cuirass carries its pauldrons and is an exoskeleton
/// (<see cref="ExoskeletonSystem"/>); the boots are the Hatamoto boots' meshes in each set's metal.
/// </summary>
public static class RedeemerArmour
{
    /// <summary>
    /// Where the sets' files are, before the set's own name.
    /// </summary>
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\holyredeemer\cre_";

    /// <summary>
    /// The Hatamoto boots' meshes and normal map, which both sets' boots wear with their own colour map.
    /// </summary>
    const string HatamotoBoots = @".\mods\ChocolateRoboticsExpansion\items\hatamoto\cre_hatamoto_boots";

    /// <summary>
    /// The Holy Redeemer pieces: the cuirass, the helm, the greaves and the boots.
    /// </summary>
    static readonly Piece[] Redeemer = Set(4104, "holyredeemer",
    [
        (ModText.Mark("Holy Redeemer Cuirass"),
            ModText.Mark("A grey steel breastplate edged in brass, with a cream flame on a brown shield at the breast, over a quilted brown coat."
            + " Plated sleeves reach the wrists under broad shoulder plates banded in red.")),
        (ModText.Mark("Holy Redeemer Helm"),
            ModText.Mark("A closed great helm of grey steel banded in brass, with a pointed visor, narrow eye slits, round plates over the ears and a"
            + " handle on the crown.")),
        (ModText.Mark("Holy Redeemer Greaves"),
            ModText.Mark("Quilted brown breeches under grey steel thigh plates and shin guards edged in brass, with brass pistons down the thighs and"
            + " plates over the knees.")),
        (ModText.Mark("Holy Redeemer Boots"),
            ModText.Mark("Heavy boots with steel toe caps and riveted straps at the ankle, on thick treaded soles, in the grey steel of the Holy"
            + " Redeemer plate.")),
    ]);

    /// <summary>
    /// The Unholy Defiler pieces, as <see cref="Redeemer"/>'s.
    /// </summary>
    static readonly Piece[] Defiler = Set(4112, "unholydefiler",
    [
        (ModText.Mark("Unholy Defiler Cuirass"),
            ModText.Mark("A dark gunmetal breastplate edged in brass, with a cream flame turned upside down on a brown shield at the breast, over a"
            + " quilted brown coat. Plated sleeves reach the wrists under broad shoulder plates banded in red.")),
        (ModText.Mark("Unholy Defiler Helm"),
            ModText.Mark("A closed great helm of dark gunmetal banded in brass, with a pointed visor, narrow eye slits, round plates over the ears and"
            + " a handle on the crown.")),
        (ModText.Mark("Unholy Defiler Greaves"),
            ModText.Mark("Quilted brown breeches under dark gunmetal thigh plates and shin guards edged in brass, with brass pistons down the thighs"
            + " and plates over the knees.")),
        (ModText.Mark("Unholy Defiler Boots"),
            ModText.Mark("Heavy boots with gunmetal toe caps and riveted straps at the ankle, on thick treaded soles, in the dark metal of the Unholy"
            + " Defiler plate.")),
    ]);

    /// <summary>
    /// The record ids of the Holy Redeemer cuirass, helm, greaves and boots.
    /// </summary>
    public static readonly string RedeemerCuirassId = RoboticsData.IdOf(4105), RedeemerHelmId = RoboticsData.IdOf(4107),
        RedeemerGreavesId = RoboticsData.IdOf(4109), RedeemerBootsId = RoboticsData.IdOf(4111);

    /// <summary>
    /// The record ids of the Unholy Defiler cuirass, helm, greaves and boots.
    /// </summary>
    public static readonly string DefilerCuirassId = RoboticsData.IdOf(4113), DefilerHelmId = RoboticsData.IdOf(4115),
        DefilerGreavesId = RoboticsData.IdOf(4117), DefilerBootsId = RoboticsData.IdOf(4119);

    /// <summary>
    /// Adds both sets' pieces and their materials to <paramref name="file"/>, the pieces to the power armour bench and to what its research
    /// unlocks. After <see cref="PowerArmourBench.AddTo"/>.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        Piece[] pieces = [.. Redeemer, .. Defiler];
        foreach (var piece in pieces) Add(file, piece, Assets);

        var ids = pieces.Select(p => RoboticsData.IdOf(p.Number)).ToList();
        PowerArmourBench.Makes(file, "armour crafts", ids);
        var research = file.Records.First(r => r.StringId == PowerArmourBench.ResearchId);
        if (!research.References.TryGetValue("enable armour", out var armour)) research.References["enable armour"] = armour = [];
        foreach (string id in ids) armour.Add(new FcsReference(id, 0, 0, 0));
    }

    /// <summary>
    /// One set's four pieces, numbered from <paramref name="first"/> (each piece's material, then the piece) and its files named from
    /// <paramref name="set"/>, with the names and descriptions in <paramref name="texts"/> in the pieces' order. The stats are placeholders for
    /// both sets: the Hatamoto pieces' (<see cref="HatamotoArmour"/>). The cuirass hides the trunk and the arms but the ends of the
    /// forearms, which its cuffs stop short of; the greaves the thighs and shins:
    /// neither hides the hips.
    /// </summary>
    static Piece[] Set(int first, string set, (string Name, string Description)[] texts) =>
    [
        new(first + 1, first, texts[0].Name, set + "_cuirass", 5, (4, 6), 24, [(Chest, 90), (Stomach, 80), (LeftArm, 75), (RightArm, 75)], -12.6f, 2.2f,
            [("combat speed mult", 0.95f), ("stealth mult", 0), ("cut def bonus", 0.1f), ("blunt def bonus", 0.1f), ("pierce def mult", 1.2f),
                ("cut into stun", 0.1f), ("dexterity mult", 0.75f), ("relative price mult", 5 * 0.8f)],
            [("level bonus", 0), ("combat attk bonus", 0), ("combat skill bonus", -5), ("unarmed bonus", -10)],
            texts[0].Description, Hide: HiddenBodies.Cuirass & ~HiddenBodies.Wrists, HideBody: HiddenBodies.UpperArmRegions),
        new(first + 3, first + 2, texts[1].Name, set + "_helm", 3, (3, 3), 6, [(Head, 100)], -19.4f, 2,
            [("combat speed mult", 1), ("stealth mult", 1), ("cut def bonus", 0), ("blunt def bonus", 0.1f), ("pierce def mult", 1), ("cut into stun", 0.15f),
                ("dexterity mult", 1), ("relative price mult", 5 * 1f)],
            [("level bonus", 5), ("combat skill bonus", -5)],
            texts[1].Description),
        new(first + 5, first + 4, texts[2].Name, set + "_greaves", 6, (4, 5), 18, [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], -7.5f, 2.35f,
            [("combat speed mult", 0.96f), ("stealth mult", 0.25f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0.1f),
                ("dexterity mult", 1), ("relative price mult", 5 * 1f)],
            [("level bonus", -5), ("unarmed bonus", -10)],
            texts[2].Description, Hide: 0, HideBody: HiddenBodies.Legs),
        new(first + 7, first + 6, texts[3].Name, set + "_boots", 9, (4, 2), 4, [(LeftLeg, 20), (RightLeg, 20)], -3, 1.6f,
            [("combat speed mult", 0.99f), ("stealth mult", 0.5f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0),
                ("dexterity mult", 1), ("relative price mult", 5 * 0.2f)],
            [],
            texts[3].Description, Hide: 0, Shape: HatamotoBoots),
    ];
}
