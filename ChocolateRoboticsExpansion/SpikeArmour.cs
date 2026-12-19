using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using static ChocolateRoboticsExpansion.CrabArmour;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The powered spike armour (docs/armour-models.md): blackened riveted plate driven by green fuel cells and hoses, with a spiked ball for a helm.
/// The cuirass is an exoskeleton (<see cref="ExoskeletonSystem"/>). Made at the plate armour bench after its research, which follows the crab
/// raider armour's; nothing sells it yet.
/// </summary>
public static class SpikeArmour
{
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\spike\cre_spike_";

    // The crab raider pieces' stats, the boots taking the shoes' share of the crab greaves.
    static readonly Piece[] Pieces =
    [
        new(4061, 4060, ModText.Mark("Powered Spike Cuirass"), "cuirass", 5, (4, 6), 26, [(Chest, 90), (Stomach, 80), (LeftArm, 75), (RightArm, 75)], -12.6f, 2.2f,
            [("combat speed mult", 0.95f), ("stealth mult", 0), ("cut def bonus", 0.1f), ("blunt def bonus", 0.1f), ("pierce def mult", 1.2f),
                ("cut into stun", 0.1f), ("dexterity mult", 0.5f), ("relative price mult", 5 * 0.8f)],
            [("level bonus", 0), ("combat attk bonus", -10), ("combat skill bonus", -5), ("unarmed bonus", -10)],
            ModText.Mark("Blackened plate riveted over a padded coat, hung with hoses and green fuel cells that feed pistons along both arms, and spiked down"
            + " the flanks.")),
        new(4063, 4062, ModText.Mark("Powered Spike Helm"), "helmet", 3, (3, 3), 7, [(Head, 100)], -19.4f, 2,
            [("combat speed mult", 1), ("stealth mult", 1), ("cut def bonus", 0), ("blunt def bonus", 0.1f), ("pierce def mult", 1), ("cut into stun", 0.15f),
                ("dexterity mult", 1), ("relative price mult", 5 * 1f)],
            [("level bonus", 5), ("combat skill bonus", -5)],
            ModText.Mark("An iron ball bristling with spikes, three holes to see and breathe through. Nobody headbutts its wearer twice.")),
        new(4065, 4064, ModText.Mark("Powered Spike Greaves"), "greaves", 6, (4, 5), 14, [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], -7.5f, 2.35f,
            [("combat speed mult", 0.97f), ("stealth mult", 0.25f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0.1f),
                ("dexterity mult", 1), ("relative price mult", 5 * 0.8f)],
            [("level bonus", -5), ("unarmed bonus", -10)],
            ModText.Mark("Plated breeches with domed knee cops and brass pistons down each leg that take some of the weight off the knees."), Hide: 0),
        new(4067, 4066, ModText.Mark("Powered Spike Boots"), "boots", 9, (3, 3), 4, [(LeftLeg, 20), (RightLeg, 20)], -3, 1.6f,
            [("combat speed mult", 0.99f), ("stealth mult", 0.5f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0),
                ("dexterity mult", 1), ("relative price mult", 5 * 0.2f)],
            [],
            ModText.Mark("Heavy plated boots on thick soles, made to carry a man in powered plate."), Hide: 0),
    ];

    /// <summary>
    /// The record ids of the cuirass, the helm, the greaves and the boots.
    /// </summary>
    public static readonly string CuirassId = RoboticsData.IdOf(4061), HelmId = RoboticsData.IdOf(4063), GreavesId = RoboticsData.IdOf(4065),
        BootsId = RoboticsData.IdOf(4067);

    /// <summary>
    /// The research that unlocks crafting them, Powered Armor (Spiked): after Powered Armor (Carcinized), for what that costs.
    /// </summary>
    public static readonly string ResearchId = RoboticsData.IdOf(Research);

    const int Research = 4068;
    const string AiCore = "43392-changes_otto.mod", EngineeringResearch = "43951-rebirth.mod", Books = "16855-nodes_otto1.mod";

    /// <summary>
    /// Adds the pieces, their materials and the research to <paramref name="file"/>, and the pieces to <paramref name="game"/>'s plate armour bench.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        foreach (var piece in Pieces) Add(file, piece, Assets);

        if (UpgradeData.Change(file, game, PlateBench) is { } bench)
        {
            if (!bench.References.TryGetValue("armour crafts", out var crafts)) bench.References["armour crafts"] = crafts = [];
            foreach (var piece in Pieces) crafts.Add(new FcsReference(RoboticsData.IdOf(piece.Number), 0, 0, 0));
        }

        var research = UpgradeData.New(Research, FcsRecordType.Research, ModText.Get("Powered Armor (Spiked)"));
        research.Strings["category"] = "Crafting";
        research.Strings["description"] = ModText.Get("Powered spike armour at the plate armour bench, from Armour Plating and Skeleton Muscle. The cuirass"
            + " works as an exoskeleton.");
        research.Bools["blueprint only"] = research.Bools["is level upgrade"] = false;
        research.Floats["production mult"] = research.Floats["repeat mult"] = 1;
        research.Ints["level"] = 5;
        research.Ints["time"] = 18;
        foreach (string field in (string[])["money", "repeats", "power increase", "power capacity increase"]) research.Ints[field] = 0;
        research.References["cost"] = [new FcsReference(EngineeringResearch, 1, 0, 0), new FcsReference(AiCore, 1, 0, 0), new FcsReference(Books, 6, 0, 0)];
        research.References["requirements"] = [new FcsReference(CrabArmour.ResearchId, 0, 0, 0)];
        research.References["enable armour"] = [.. Pieces.Select(p => new FcsReference(RoboticsData.IdOf(p.Number), 0, 0, 0))];
        file.Records.Add(research);
    }
}
