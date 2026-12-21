using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using static ChocolateRoboticsExpansion.CrabArmour;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The rocket plate armour (docs/armour-models.md): riveted steel plate with thrusters on the hips and shins, a cone helm, and a rocket pack of two
/// fuel tanks worn in the backpack slot. The cuirass is an exoskeleton (<see cref="ExoskeletonSystem"/>); the pack burns fuel to make up for what
/// the armour takes and to boost its wearer in a fight (<see cref="RocketPackSystem"/>). Made at the plate armour bench after its research, or from a looted schematic, and
/// worn by some cannibals (<see cref="RocketRaiders"/>); nothing sells it yet.
/// </summary>
public static class RocketArmour
{
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\rocket\cre_rocket_";

    // The spike pieces' stats.
    static readonly Piece[] Pieces =
    [
        new(4070, 4069, ModText.Mark("Rocket Plate Cuirass"), "cuirass", 5, (4, 6), 26, [(Chest, 90), (Stomach, 80), (LeftArm, 75), (RightArm, 75)], -12.6f, 2.2f,
            [("combat speed mult", 0.95f), ("stealth mult", 0), ("cut def bonus", 0.1f), ("blunt def bonus", 0.1f), ("pierce def mult", 1.2f),
                ("cut into stun", 0.1f), ("dexterity mult", 0.5f), ("relative price mult", 5 * 0.8f)],
            [("level bonus", 0), ("combat attk bonus", -10), ("combat skill bonus", -5), ("unarmed bonus", -10)],
            ModText.Mark("Riveted steel plate in overlapping chevrons over a padded coat, with spiked shoulders and a thruster hung behind each hip.")),
        new(4072, 4071, ModText.Mark("Rocket Plate Helm"), "helmet", 3, (3, 3), 7, [(Head, 100)], -19.4f, 2,
            [("combat speed mult", 1), ("stealth mult", 1), ("cut def bonus", 0), ("blunt def bonus", 0.1f), ("pierce def mult", 1), ("cut into stun", 0.15f),
                ("dexterity mult", 1), ("relative price mult", 5 * 1f)],
            [("level bonus", 5), ("combat skill bonus", -5)],
            ModText.Mark("A tall steel cone with two green lenses and a slotted grille, over a thick wrap for the neck.")),
        new(4074, 4073, ModText.Mark("Rocket Plate Greaves"), "greaves", 6, (4, 5), 14, [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], -7.5f, 2.35f,
            [("combat speed mult", 0.97f), ("stealth mult", 0.25f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0.1f),
                ("dexterity mult", 1), ("relative price mult", 5 * 0.8f)],
            [("level bonus", -5), ("unarmed bonus", -10)],
            ModText.Mark("Padded trousers under plated thighs and shins, a small thruster strapped to the outside of each shin."), Hide: 0),
        new(4076, 4075, ModText.Mark("Rocket Plate Boots"), "boots", 9, (3, 3), 4, [(LeftLeg, 20), (RightLeg, 20)], -3, 1.6f,
            [("combat speed mult", 0.99f), ("stealth mult", 0.5f), ("cut def bonus", 0), ("blunt def bonus", 0), ("pierce def mult", 1), ("cut into stun", 0),
                ("dexterity mult", 1), ("relative price mult", 5 * 0.2f)],
            [],
            ModText.Mark("Round-toed riveted boots on thick soles, strapped across the instep."), Hide: 0),
    ];

    /// <summary>
    /// The record ids of the cuirass, the helm, the greaves, the boots and the rocket pack.
    /// </summary>
    public static readonly string CuirassId = RoboticsData.IdOf(4070), HelmId = RoboticsData.IdOf(4072), GreavesId = RoboticsData.IdOf(4074),
        BootsId = RoboticsData.IdOf(4076), PackId = RoboticsData.IdOf(Pack);

    /// <summary>
    /// The research that unlocks crafting them, Powered Armor (Rocket): after the skeleton arms, for what the crab armour's costs.
    /// </summary>
    public static readonly string ResearchId = RoboticsData.IdOf(Research);

    /// <summary>
    /// What the schematic teaches: the same pieces, with no research needed first (a blueprint of <see cref="ResearchId"/> could not be read before
    /// the skeleton arms). Never on the research list; <see cref="RocketRaiders"/> hands the schematic out.
    /// </summary>
    public static readonly string SchematicId = RoboticsData.IdOf(Schematic);

    /// <summary>
    /// The fuel the pack holds.
    /// </summary>
    public const int FuelStack = 3;

    const int PackMaterial = 4077, Pack = 4078, Research = 4079, Schematic = 4080;
    const string SmallBackpack = "576-gamedata.base";
    const string AiCore = "43392-changes_otto.mod", EngineeringResearch = "43951-rebirth.mod", Books = "16855-nodes_otto1.mod";

    /// <summary>
    /// Adds the pieces, the rocket pack, their materials and the research to <paramref name="file"/>, and the pieces and the pack to
    /// <paramref name="game"/>'s plate armour bench.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        foreach (var piece in Pieces) Add(file, piece, Assets);
        AddPack(file, game);

        string[] made = [.. Pieces.Select(p => RoboticsData.IdOf(p.Number))];
        if (UpgradeData.Change(file, game, PlateBench) is { } bench)
        {
            if (!bench.References.TryGetValue("armour crafts", out var crafts)) bench.References["armour crafts"] = crafts = [];
            foreach (string id in made) crafts.Add(new FcsReference(id, 0, 0, 0));
            if (!bench.References.TryGetValue("backpack crafts", out var packs)) bench.References["backpack crafts"] = packs = [];
            packs.Add(new FcsReference(PackId, 0, 0, 0));
        }

        var research = AddResearch(file, Research, ModText.Get("Powered Armor (Rocket)"), ModText.Get("Rocket plate armour and the rocket pack at the plate armour bench, from Armour Plating and Skeleton"
            + " Muscle. The cuirass works as an exoskeleton; the pack burns fuel to make up for the armour's penalties."), made);
        research.References["cost"] = [new FcsReference(EngineeringResearch, 1, 0, 0), new FcsReference(AiCore, 1, 0, 0), new FcsReference(Books, 6, 0, 0)];
        research.References["requirements"] = [new FcsReference(SkeletonArms, 0, 0, 0)];

        AddResearch(file, Schematic, ModText.Get("Rocket Plate Armour Schematic"), ModText.Get("Scorched drawings, taken from a raider who wore the real"
            + " thing. They show how to make rocket plate armour and the rocket pack at the plate armour bench."), made).Bools["blueprint only"] = true;
    }

    /// <summary>
    /// Adds a research that lets the plate armour bench make <paramref name="made"/> and the rocket pack.
    /// </summary>
    static FcsRecord AddResearch(FcsFile file, int number, string name, string description, string[] made)
    {
        var research = UpgradeData.New(number, FcsRecordType.Research, name);
        research.Strings["category"] = "Crafting";
        research.Strings["description"] = description;
        research.Bools["blueprint only"] = research.Bools["is level upgrade"] = false;
        research.Floats["production mult"] = research.Floats["repeat mult"] = 1;
        research.Ints["level"] = 5;
        research.Ints["time"] = 18;
        foreach (string field in (string[])["money", "repeats", "power increase", "power capacity increase"]) research.Ints[field] = 0;
        research.References["enable armour"] = [.. made.Select(id => new FcsReference(id, 0, 0, 0))];
        research.References["enable backpack"] = [new FcsReference(PackId, 0, 0, 0)];
        file.Records.Add(research);
        return research;
    }

    /// <summary>
    /// The rocket pack: the game's Small Backpack (its fields, where the game has it) with our model, the weight of two tanks,
    /// and in place of a bag a tank of one stack of three fuel. The record itself gives and takes nothing: <see cref="RocketPackSystem"/> does.
    /// </summary>
    static void AddPack(FcsFile file, GameDatabase game)
    {
        string assets = Assets + "backpack";
        var look = UpgradeData.New(PackMaterial, FcsRecordType.MaterialSpecsClothing, "Rocket Pack");
        look.Floats["paint factor 1"] = look.Floats["paint factor 2"] = 0;
        look.Floats["specular mult"] = 1;
        look.Ints["material type"] = 0;
        look.Filenames["texture map"] = assets + "_d.dds";
        look.Filenames["normal map"] = assets + "_n.dds";
        look.Filenames["color map"] = "";
        file.Records.Add(look);

        var pack = UpgradeData.New(Pack, FcsRecordType.Container, ModText.Get(ModText.Mark("Rocket Pack")));
        if (game.Find(SmallBackpack) is { } small)
        {
            foreach (var (k, v) in small.Bools) pack.Bools[k] = v;
            foreach (var (k, v) in small.Floats) pack.Floats[k] = v;
            foreach (var (k, v) in small.Ints) pack.Ints[k] = v;
            foreach (var (k, v) in small.Strings) pack.Strings[k] = v;
            foreach (var (k, v) in small.Filenames) pack.Filenames[k] = v;
        }

        pack.Ints["slot"] = (int)AttachSlot.Backpack;
        pack.Floats["athletics mult"] = pack.Floats["combat speed mult"] = pack.Floats["stealth mult"] = 1;
        pack.Ints["combat skill bonus"] = 0;
        pack.Ints["storage size width"] = 3; // one stack of fuel, which takes 3x3 cells
        pack.Ints["storage size height"] = 3;
        pack.Ints["stackable bonus minimum"] = FuelStack; // fuel does not stack elsewhere
        pack.Floats["stackable bonus mult"] = 1;
        pack.Ints["inventory footprint width"] = 4;
        pack.Ints["inventory footprint height"] = 4;
        pack.Ints["value"] = 100;
        pack.Floats["weight kg"] = 18;
        pack.Bools["auto icon image"] = pack.Bools["dont colorise"] = pack.Bools["has collision"] = true;
        pack.Strings["description"] = ModText.Get(ModText.Mark("Two riveted fuel tanks on a frame, piped to small thrusters. While there is fuel in"
            + " them they carry the rocket plate armour, so that it no longer slows its wearer or spoils their aim, and fire for ten seconds to run down an enemy."
            + " One fuel lasts three days, and they hold three. Without fuel they are only a weight."));
        pack.Filenames["mesh"] = assets + "_male.mesh";
        pack.Filenames["mesh female"] = assets + "_female.mesh";
        foreach (string field in (ReadOnlySpan<string>)["ground mesh", "icon", "physics file"]) pack.Filenames[field] = "";
        pack.References["material"] = [new FcsReference(look.StringId, 0, 0, 0)];
        pack.References["ingredients"] = [new FcsReference(ArmourPlating, 100, 0, 0), new FcsReference(SkeletonMuscle, 100, 0, 0)];
        file.Records.Add(pack);
    }
}
