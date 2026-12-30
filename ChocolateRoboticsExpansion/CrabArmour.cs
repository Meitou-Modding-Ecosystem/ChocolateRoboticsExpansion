using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The cybernetic crab armour, Crazaku Storm Raider in game (docs/armour-models.md): heavy plate in rusted copper and iron. The cuirass is also an exoskeleton
/// (<see cref="ExoskeletonSystem"/>, <see cref="CuirassBracing"/>). Made at the power armour bench after its research, and worn by the Crab Raiders' bosses
/// (<see cref="CrabBosses"/>); nothing sells it.
/// </summary>
public static class CrabArmour
{
    /// <summary>
    /// The start of its files, as a record names them.
    /// </summary>
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\crab\cre_crab_";

    /// <summary>
    /// The game's body parts an armour covers (LOCATIONAL_DAMAGE records).
    /// </summary>
    internal const string Head = "32-gamedata.quack", LeftArm = "28-gamedata.quack", RightArm = "29-gamedata.quack", Stomach = "100-gamedata.quack",
        Chest = "101-gamedata.quack", LeftLeg = "30-gamedata.quack", RightLeg = "31-gamedata.quack";

    /// <summary>
    /// The pieces: record number, material number, name, file name, slot (AttachSlot), footprint, icon height and zoom, description. Its numbers
    /// are <see cref="ArmourBalance"/>'s.
    /// </summary>
    static readonly Piece[] Pieces =
    [
        new(4054, 4053, ModText.Mark("Crazaku Storm Raider Cuirass"), "chest", 5, (4, 6), -12.6f, 2.2f,
            ModText.Mark("Riveted iron bands under a rusted copper mantle, with quilted sleeves and riveted copper cuffs. The left shoulder wears a spiked ball"
            + " pauldron, the right a plate strapped down the upper arm: a storm raider holds the plate up like a shield."),
            Hide: 7 | HiddenBodies.Upper), // the cuffs leave the wrists bare
        new(4056, 4055, ModText.Mark("Crazaku Storm Raider Helmet"), "helmet", 3, (3, 3), -19.4f, 2,
            ModText.Mark("A riveted bucket with an eye slit under a broad copper shell, its rim hung with iron tabs, and a braided hose around the neck. Rain"
            + " and arrows alike run off the shell.")),
        new(4058, 4057, ModText.Mark("Crazaku Storm Raider Greaves"), "legs", 6, (4, 5), -7.5f, 2.35f,
            ModText.Mark("Plated breeches with domed knee cops and pistons along each leg that take some of the weight off the knees. They leave the feet bare."),
            Hide: HiddenBodies.Hips, HideBody: HiddenBodies.LegRegions),
    ];

    /// <summary>
    /// The record ids of the cuirass, the helm, the greaves and the boots.
    /// </summary>
    public static readonly string ChestId = RoboticsData.IdOf(4054), HelmId = RoboticsData.IdOf(4056), LegsId = RoboticsData.IdOf(4058),
        BootsId = RoboticsData.IdOf(Boots);

    /// <summary>
    /// The Crazaku Storm Raider Boots: the game's Crab Shoes (<see cref="CrabShoes"/>) as they are loaded, with the balance table's numbers and made like
    /// the rest of the set.
    /// </summary>
    const int Boots = 4081, BootsLook = 4082;

    /// <summary>
    /// The boots' own look: the Crab Shoes' material with our copy of its colour map, in which the soles are metal (the diffuse alpha) and steel
    /// grey; the game's normal map.
    /// </summary>
    const string BootsTexture = Assets + "boots_d.dds", ShoesNormal = @".\data\items\armour\textures\Tank_Iron-Clad_NML_HI.dds";

    /// <summary>
    /// The game's Crab Shoes (ARMOUR; rebirth.mod changes them).
    /// </summary>
    public const string CrabShoes = "64890-Newwworld.mod";

    /// <summary>
    /// What each piece is made of, at the power armour bench, in place of the bench's Armour Plating and Fabrics: Armour Plating and Skeleton
    /// Muscle, each as much as the game asks of plate armour (its coverage / 100).
    /// </summary>
    public const string ArmourPlating = "2288-gamedata.base", SkeletonMuscle = "43395-changes_otto.mod";


    /// <summary>
    /// The research that unlocks crafting them, Powered Armor (Carcinized): after Pre-Collapse Armor Patterns, for one Engineering Research, one AI Core
    /// and six Books.
    /// </summary>
    public static readonly string ResearchId = RoboticsData.IdOf(Research);

    const int Research = 4059;
    internal const string SkeletonArms = "1533521-rebirth.mod", AiCore = "43392-changes_otto.mod", EngineeringResearch = "43951-rebirth.mod",
        Books = "16855-nodes_otto1.mod";

    /// <summary>
    /// Adds the pieces, their materials and the research to <paramref name="file"/>, and the pieces to the power armour bench.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        foreach (var piece in Pieces) Add(file, piece, Assets);
        AddBoots(file, game);
        string[] made = [.. Pieces.Select(p => RoboticsData.IdOf(p.Number)), BootsId];

        PowerArmourBench.Makes(file, "armour crafts", made);

        var research = UpgradeData.New(Research, FcsRecordType.Research, ModText.Get("Powered Armor (Carcinized)"));
        research.Strings["category"] = "Crafting";
        research.Strings["description"] = ModText.Get("Crazaku Storm Raider armour at the power armour bench, from Armour Plating and Skeleton Muscle. The cuirass works"
            + " as an exoskeleton.");
        research.Bools["blueprint only"] = research.Bools["is level upgrade"] = false;
        research.Floats["production mult"] = research.Floats["repeat mult"] = 1;
        research.Ints["level"] = 5;
        research.Ints["time"] = 18;
        foreach (string field in (string[])["money", "repeats", "power increase", "power capacity increase"]) research.Ints[field] = 0;
        research.References["cost"] = [new FcsReference(EngineeringResearch, 1, 0, 0), new FcsReference(AiCore, 1, 0, 0), new FcsReference(Books, 6, 0, 0)];
        research.References["requirements"] = [new FcsReference(PowerArmourBench.ResearchId, 0, 0, 0)];
        research.References["enable armour"] = [.. made.Select(id => new FcsReference(id, 0, 0, 0))];
        file.Records.Add(research);
    }

    /// <summary>
    /// Adds the boots: a copy of the loaded Crab Shoes, or, without them, plain boots of their stats and no look of their own.
    /// </summary>
    static void AddBoots(FcsFile file, GameDatabase game)
    {
        var boots = UpgradeData.New(Boots, FcsRecordType.Armour, ModText.Get(ModText.Mark("Crazaku Storm Raider Boots")));
        if (game.Find(CrabShoes) is { } shoes)
        {
            foreach (var (k, v) in shoes.Bools) boots.Bools[k] = v;
            foreach (var (k, v) in shoes.Floats) boots.Floats[k] = v;
            foreach (var (k, v) in shoes.Ints) boots.Ints[k] = v;
            foreach (var (k, v) in shoes.Strings) boots.Strings[k] = v;
            foreach (var (k, v) in shoes.Filenames) boots.Filenames[k] = v;
            boots.References["part coverage"] = [.. shoes.GetReferences("part coverage")
                .Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2))];
        }
        else
        {
            foreach (var (field, value) in (ReadOnlySpan<(string, int)>)[("class", 3), ("material type", 3), ("slot", 9), ("value", 100),
                ("inventory footprint width", 2), ("inventory footprint height", 2), ("level bonus", -10)])
                boots.Ints[field] = value;
        }

        boots.Strings["description"] = ModText.Get(ModText.Mark("The Crab Raiders' own iron-shod shoes, refitted to the Storm Raider plate."));
                boots.Strings["class name"] = "Heavy";
        boots.References["ingredients"] = [new FcsReference(ArmourPlating, 100, 0, 0), new FcsReference(SkeletonMuscle, 100, 0, 0)];
        boots.References.Remove("goes well with");
        boots.References["material"] = [new FcsReference(AddBootsLook(file, game, game.Find(CrabShoes)), 0, 0, 0)];
        Balance(boots, ArmourBalance.Of(Boots));
        file.Records.Add(boots);
    }

    /// <summary>
    /// Adds the boots' look, a copy of <paramref name="shoes"/>' material (if loaded) with our colour map; its string id.
    /// </summary>
    static string AddBootsLook(FcsFile file, GameDatabase game, GameRecord? shoes)
    {
        var look = UpgradeData.New(BootsLook, FcsRecordType.MaterialSpecsClothing, "Crazaku Storm Raider Boots");
        if (shoes?.GetReferences("material").FirstOrDefault() is { TargetStringId: { } id } && game.Find(id) is { } theirs)
        {
            foreach (var (k, v) in theirs.Floats) look.Floats[k] = v;
            foreach (var (k, v) in theirs.Ints) look.Ints[k] = v;
            foreach (var (k, v) in theirs.Filenames) look.Filenames[k] = v;
        }
        else
        {
            look.Floats["paint factor 1"] = look.Floats["paint factor 2"] = 0;
            look.Floats["specular mult"] = 1;
            look.Ints["material type"] = 0;
            look.Filenames["normal map"] = ShoesNormal;
            look.Filenames["color map"] = "";
        }

        look.Filenames["texture map"] = BootsTexture;
        file.Records.Add(look);
        return look.StringId;
    }

    /// <summary>
    /// Adds one piece and its material, its files named from <paramref name="prefix"/> and the piece's file name (its meshes and normal map from
    /// its <see cref="Piece.Shape"/>, when it has one).
    /// </summary>
    internal static void Add(FcsFile file, Piece piece, string prefix)
    {
        string assets = prefix + piece.File, shape = piece.Shape ?? assets;
        var type = piece.Glows ? FcsRecordType.MaterialSpec : FcsRecordType.MaterialSpecsClothing;
        var look = UpgradeData.New(piece.Material, type, piece.Name);
        look.Floats["paint factor 1"] = look.Floats["paint factor 2"] = 0;
        look.Floats["specular mult"] = 1;
        look.Ints["material type"] = piece.Glows ? Emissive : 0;
        look.Filenames["texture map"] = assets + "_d.dds";
        look.Filenames["normal map"] = shape + "_n.dds";
        look.Filenames["color map"] = "";
        file.Records.Add(look);

        var armour = UpgradeData.New(piece.Number, FcsRecordType.Armour, ModText.Get(piece.Name));
        foreach (var (field, value) in (ReadOnlySpan<(string, int)>)[("class", 3), ("material type", 3), ("slot", piece.Slot), ("value", 100),
            ("lock level", 20), ("inventory footprint width", piece.Footprint.Width),
            ("inventory footprint height", piece.Footprint.Height), ("combat skill bonus", 0),
            ("hide parts", piece.Hide ?? (piece.Slot == 5 ? HiddenBodies.Cuirass : 0)), ("hide stump", 0), ("ranged bonus", 0), ("stigma", 0),
            ("weather protection0", 0)])
            armour.Ints[field] = value;

        foreach (var (field, value) in (ReadOnlySpan<(string, float)>)[("boot height", 0), ("fabrics amount", 0.2f), ("fist injury mult", 1), ("hardness", 20),
            ("weather protection amount", 0), ("icon offset H", 0), ("icon offset V", piece.IconHeight),
            ("icon offset pitch", 0), ("icon offset roll", 0), ("icon offset yaw", 90), ("icon zoom", piece.IconZoom)])
            armour.Floats[field] = value;
        var balance = ArmourBalance.Of(piece.Number);
        armour.Ints["level bonus"] = piece.Slot switch { 3 => 5, 6 => -5, _ => 0 };
        Balance(armour, balance);

        armour.Bools["auto icon image"] = armour.Bools["has collision"] = armour.Bools["dont colorise"] = armour.Bools["hide hair"] = true;
        armour.Bools["hide beard"] = piece.Slot == 3;
        armour.Bools["is locked"] = armour.Bools["hide part b"] = armour.Bools["hide part g"] = armour.Bools["hide part r"] = false;
        armour.Strings["description"] = ModText.Get(piece.Description);
        if (piece.HideBody is { } regions) armour.Strings["hide body"] = regions;   // body regions a newer engine hides; an older one ignores it
        armour.Strings["class name"] = "Heavy";
        armour.Filenames["mesh"] = shape + "_male.mesh";
        armour.Filenames["mesh female"] = shape + "_female.mesh";
        foreach (string field in (ReadOnlySpan<string>)["ground mesh", "icon", "overlap mesh", "overlap mesh female", "physics file", "vest colormap",
            "vest colormap female", "vest normalmap", "vest normalmap female", "vest texture", "vest texture female"])
            armour.Filenames[field] = "";
        armour.References["material"] = [new FcsReference(look.StringId, 0, 0, 0)];
        armour.References["ingredients"] = [new FcsReference(ArmourPlating, 100, 0, 0), new FcsReference(SkeletonMuscle, 100, 0, 0)];
                file.Records.Add(armour);
    }

    /// <summary>
    /// Writes <paramref name="balance"/>'s numbers that the game reads from an ARMOUR record. The rest are <see cref="ArmourStatsPatch"/>'s,
    /// <see cref="ArmourBonusSystem"/>'s and <see cref="ExoskeletonSystem"/>'s.
    /// </summary>
    static void Balance(FcsRecord armour, Balance balance)
    {
        foreach (var (field, value) in (ReadOnlySpan<(string, int)>)[("combat attk bonus", balance.Attack), ("combat def bonus", balance.DefencePenalty),
            ("unarmed bonus", balance.MartialArts), ("perception bonus", balance.Perception)])
            armour.Ints[field] = value;
        foreach (var (field, value) in (ReadOnlySpan<(string, float)>)[("weight kg", balance.Weight), ("cut into stun", balance.Stun),
            ("relative price mult", balance.Price), ("athletics mult", 1), ("combat speed mult", balance.CombatSpeed), ("dexterity mult", balance.Dexterity),
            ("dodge mult", balance.Dodge), ("ranged skill mult", balance.Crossbows), ("damage output mult", balance.Damage),
            ("asassination mult", balance.Assassination), ("stealth mult", balance.Stealth), ("cut def bonus", 0), ("blunt def bonus", 0),
            ("pierce def mult", 1)])
            armour.Floats[field] = value;
        armour.References["part coverage"] = [.. balance.Coverage.Select(c => new FcsReference(c.Part, c.Percent, 100, 0))];
    }

    /// <summary>
    /// The <c>material type</c> of a worn item that glows. Only a <c>MATERIAL_SPEC</c> record glows (MeitouClient docs/characters.md "Emissive
    /// items"); an older engine draws it as any other.
    /// </summary>
    const int Emissive = 4;

    /// <summary>
    /// One piece of the set. <see cref="Shape"/>: the files (path and name, without the ending) of another piece whose meshes and normal map this
    /// one wears with its own colour map, for a piece that is another's in a new colour. <see cref="Glows"/>: its material adds light where its
    /// normal map's alpha is low.
    /// </summary>
    internal sealed record Piece(int Number, int Material, string Name, string File, int Slot, (int Width, int Height) Footprint, float IconHeight,
        float IconZoom, string Description, int? Hide = null, string? HideBody = null, string? Shape = null, bool Glows = false);
}
