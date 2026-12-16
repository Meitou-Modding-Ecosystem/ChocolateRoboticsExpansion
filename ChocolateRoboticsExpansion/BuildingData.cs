using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// What the records of the mod's own buildings have in common.
/// </summary>
static class BuildingData
{
    /// <summary>
    /// Engineering Research, what the buildings' research costs.
    /// </summary>
    const string EngineeringResearch = "43951-rebirth.mod";

    /// <summary>
    /// A building's whole numbers, the game's Bed's unless the building says otherwise.
    /// </summary>
    static readonly (string Name, int Value)[] Ints =
    [
        ("build materials", 8), ("desirability", 0), ("door axis", 0), ("door navmesh axis", 0), ("door type", 0), ("exterior material", 2),
        ("interior ambience", 0), ("interior material", 3), ("itemtype limit", 4), ("link type", 0), ("lock level bonus", 0), ("max operators", -1),
        ("node type", 1), ("path mode", 2), ("power capacity", 0), ("power output", 0), ("select sound", 1), ("storage size height", 18),
        ("storage size width", 18),
    ];

    /// <summary>
    /// A building's other numbers, the game's Bed's unless the building says otherwise.
    /// </summary>
    static readonly (string Name, float Value)[] Floats =
    [
        ("build speed mult", 1), ("build threshold", 0), ("building height", 20), ("door comes out", 0), ("door move dist", 30), ("door move speed", 1),
        ("hardness", 30), ("interior integrity", 100), ("link length", 0), ("max slope", 25), ("output rate", 1), ("scale", 1),
        ("stackable bonus mult", 1), ("vertical position tolerance", 20),
    ];

    /// <summary>
    /// The switches that are off unless the building says otherwise.
    /// </summary>
    static readonly string[] Off =
    [
        "allow animals", "always locks", "cavernous", "ceiling placement", "destroyed navmesh", "enforce ceiling", "has inventory", "has lock",
        "interior terrain", "is exterior furniture", "is feature", "is foliage", "is gateway", "is interior furniture", "is node", "is shelter",
        "is sign", "is wall gate", "links together", "match slope",
    ];

    /// <summary>
    /// Adds the part and the material of a model to <paramref name="file"/>: the mesh, its textures and its collision share the path
    /// <paramref name="assets"/> as a record names it. Returns the part's id.
    /// </summary>
    public static string AddPart(FcsFile file, string name, int part, int material, string assets)
    {
        var look = UpgradeData.New(material, FcsRecordType.MaterialSpec, name);
        look.Filenames["texture map"] = assets + "_d.dds";
        look.Filenames["normal map"] = assets + "_n.dds";
        look.Filenames["metalness map"] = assets + "_m.dds";
        look.Ints["material type"] = 0;
        look.Floats["scaffolding tex scale"] = 4;
        look.Floats["specular mult"] = look.Floats["tile X"] = look.Floats["tile Y"] = 1;
        file.Records.Add(look);

        var shape = UpgradeData.New(part, FcsRecordType.BuildingPart, name);
        shape.Filenames["phs or mesh"] = assets + ".mesh";
        shape.Filenames["xml collision"] = assets + "_col.xml";
        shape.Ints["material match chance"] = 100;
        shape.Ints["rotation axis"] = 1;
        shape.Floats["density"] = 1;
        shape.Bools["above ground"] = shape.Bools["affects footprint"] = true;
        shape.References["material"] = [new FcsReference(look.StringId, 0, 0, 0)];
        file.Records.Add(shape);
        return shape.StringId;
    }

    /// <summary>
    /// A building of one part, built of <paramref name="construction"/> (item and count).
    /// </summary>
    public static FcsRecord New(string id, string name, string part, (string Item, int Count)[] construction)
    {
        var building = new FcsRecord { StringId = id, Flags = 0x10, RecordType = FcsRecordType.Building, Name = name };
        foreach (var (field, value) in Ints) building.Ints[field] = value;
        foreach (var (field, value) in Floats) building.Floats[field] = value;
        foreach (string field in Off) building.Bools[field] = false;
        building.Bools["creates player town"] = true;
        building.References["parts"] = [new FcsReference(part, 0, 100, 0)];
        building.References["construction"] = [.. construction.Select(c => new FcsReference(c.Item, c.Count, 0, 0))];
        return building;
    }

    /// <summary>
    /// The research that unlocks building <paramref name="unlocks"/>, for <paramref name="books"/> Engineering Research.
    /// </summary>
    public static FcsRecord NewResearch(int number, string name, string category, string description, int level, int time, int books, string after,
        string unlocks)
    {
        var research = UpgradeData.New(number, FcsRecordType.Research, name);
        research.Strings["category"] = category;
        research.Strings["description"] = description;
        research.Bools["blueprint only"] = research.Bools["is level upgrade"] = false;
        research.Floats["production mult"] = research.Floats["repeat mult"] = 1;
        research.Ints["level"] = level;
        research.Ints["time"] = time;
        foreach (string field in (string[])["money", "repeats", "power increase", "power capacity increase"]) research.Ints[field] = 0;
        research.References["cost"] = [new FcsReference(EngineeringResearch, books, 0, 0)];
        research.References["requirements"] = [new FcsReference(after, 0, 0, 0)];
        research.References["enable buildings"] = [new FcsReference(unlocks, 0, 0, 0)];
        return research;
    }
}
