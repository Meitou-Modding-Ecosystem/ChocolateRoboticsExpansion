using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The surgical table (docs/surgery.md): its records, a bed to the game whose one use node puts the patient's head on the pillow, and the rule that
/// nobody goes to sleep on it unasked.
/// </summary>
public sealed class SurgicalTable : IBedFilter
{
    /// <summary>
    /// The record numbers of its part, material and research.
    /// </summary>
    const int Part = 4021, Material = 4022, Research = 4023;

    /// <summary>
    /// How far the middle of the bed is from the middle of the whole model, which has the tool table past the head, in model units along X.
    /// </summary>
    const float BedMiddle = 3.32f;

    /// <summary>
    /// How far the patient lies towards the pillow from the middle of the bed, in model units.
    /// </summary>
    const float TowardsPillow = 1.5f;

    /// <summary>
    /// The folder of the model, as a record names it.
    /// </summary>
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\surgery\cre_surgical_table";

    /// <summary>
    /// The game's records it refers to: the functionality of every bed, the node an occupant stands on, the research Beds.
    /// </summary>
    const string Sleeping = "1521-gamedata.base", UseNode = "1183-gamedata.base", Beds = "42179-rebirth.mod";

    /// <summary>
    /// The building's record id.
    /// </summary>
    public static readonly string Id = RoboticsData.IdOf(4020);

    /// <summary>
    /// What it is built of: the item and how many.
    /// </summary>
    static readonly (string Item, int Count)[] Construction =
        [("580-gamedata.base", 2), ("584-gamedata.base", 4), ("42159-gamedata.base", 2)]; // Building Material, Fabrics, Iron Plates

    /// <summary>
    /// The building's whole numbers, the game's Bed's but for the build materials.
    /// </summary>
    static readonly (string Name, int Value)[] Ints =
    [
        ("build materials", 8), ("desirability", 0), ("door axis", 0), ("door navmesh axis", 0), ("door type", 0), ("exterior material", 2),
        ("interior ambience", 0), ("interior material", 3), ("itemtype limit", 4), ("link type", 0), ("lock level bonus", 0), ("max operators", -1),
        ("node type", 1), ("path mode", 2), ("power capacity", 0), ("power output", 0), ("select sound", 1), ("storage size height", 18),
        ("storage size width", 18),
    ];

    /// <summary>
    /// The building's other numbers, the game's Bed's but for the height.
    /// </summary>
    static readonly (string Name, float Value)[] Floats =
    [
        ("build speed mult", 1), ("build threshold", 0), ("building height", 19), ("door comes out", 0), ("door move dist", 30), ("door move speed", 1),
        ("hardness", 30), ("interior integrity", 100), ("link length", 0), ("max slope", 25), ("output rate", 8), ("scale", 1.1f),
        ("stackable bonus mult", 1), ("vertical position tolerance", 20),
    ];

    /// <summary>
    /// The building's switches that are off, as on the game's Bed.
    /// </summary>
    static readonly string[] Off =
    [
        "allow animals", "always locks", "cavernous", "ceiling placement", "destroyed navmesh", "enforce ceiling", "has inventory", "has lock",
        "interior terrain", "is exterior furniture", "is feature", "is foliage", "is gateway", "is node", "is shelter", "is sign", "is wall gate",
        "links together", "match slope",
    ];

    /// <summary>
    /// Adds the table and the research that unlocks it to <paramref name="file"/>.
    /// </summary>
    internal static void AddTo(FcsFile file)
    {
        var material = UpgradeData.New(Material, FcsRecordType.MaterialSpec, "Surgical Table");
        material.Filenames["texture map"] = Assets + "_d.dds";
        material.Filenames["normal map"] = Assets + "_n.dds";
        material.Filenames["metalness map"] = Assets + "_m.dds";
        material.Ints["material type"] = 0;
        material.Floats["scaffolding tex scale"] = 4;
        material.Floats["specular mult"] = material.Floats["tile X"] = material.Floats["tile Y"] = 1;
        file.Records.Add(material);

        var part = UpgradeData.New(Part, FcsRecordType.BuildingPart, "Surgical Table");
        part.Filenames["phs or mesh"] = Assets + ".mesh";
        part.Filenames["xml collision"] = Assets + "_col.xml";
        part.Ints["material match chance"] = 100;
        part.Ints["rotation axis"] = 1;
        part.Floats["density"] = 1;
        part.Bools["above ground"] = part.Bools["affects footprint"] = true;
        part.References["material"] = [new FcsReference(material.StringId, 0, 0, 0)];
        file.Records.Add(part);

        var table = new FcsRecord { StringId = Id, Flags = 0x10, RecordType = FcsRecordType.Building, Name = "Surgical Table" };
        table.Strings["building category"] = "INTERIOR";
        table.Strings["Description"] = "A bed with a surgeon's tools at its head. Limbs are taken off and prosthetics fitted here. Nobody sleeps on it"
            + " unless told to.";
        foreach (var (name, value) in Ints) table.Ints[name] = value;
        foreach (var (name, value) in Floats) table.Floats[name] = value;
        foreach (string name in Off) table.Bools[name] = false;
        table.Bools["creates player town"] = table.Bools["is interior furniture"] = true;
        table.References["functionality"] = [new FcsReference(Sleeping, 0, 0, 0)];
        table.References["parts"] = [new FcsReference(part.StringId, 0, 100, 0)];
        table.References["construction"] = [.. Construction.Select(c => new FcsReference(c.Item, c.Count, 0, 0))];
        // The game's Bed has a node on each side, and which end a sleeper's head is at goes with the side it came from. Only the one that puts it on
        // the pillow here.
        table.Instances.Add(new FcsInstance
        {
            Id = "usenode1", Target = UseNode, Position = new Vector3(BedMiddle - TowardsPillow, 0, -11.05f),
            Rotation = new Quaternion(0, 1, 0, 0),
        });
        file.Records.Add(table);

        var research = UpgradeData.New(Research, FcsRecordType.Research, "Surgical Table");
        research.Strings["category"] = "Medical";
        research.Strings["description"] = "A table for elective surgery: taking limbs off and fitting prosthetics.";
        research.Bools["blueprint only"] = research.Bools["is level upgrade"] = false;
        research.Floats["production mult"] = research.Floats["repeat mult"] = 1;
        research.Ints["level"] = 3;
        research.Ints["time"] = 8;
        foreach (string name in (string[])["money", "repeats", "power increase", "power capacity increase"]) research.Ints[name] = 0;
        research.References["cost"] = [new FcsReference("43951-rebirth.mod", 2, 0, 0)];
        research.References["requirements"] = [new FcsReference(Beds, 0, 0, 0)];
        research.References["enable buildings"] = [new FcsReference(Id, 0, 0, 0)];
        file.Records.Add(research);
    }

    /// <summary>
    /// Keeps the table out of every search for a bed to sleep in; an order to lie on this one still works.
    /// </summary>
    public bool Allows(World world, in BedAsk ask) => ask.Allowed && world.Fixtures.Find(ask.Bed)?.RecordId != Id;
}
