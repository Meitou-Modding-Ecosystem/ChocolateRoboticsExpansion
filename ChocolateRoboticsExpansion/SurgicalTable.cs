using GutenStructure.Localisation;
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
    /// How far the patient lies towards the foot from the middle of the bed, in model units (the bed is 26 long).
    /// </summary>
    const float TowardsFoot = 1.1f;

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
    /// Adds the table and the research that unlocks it to <paramref name="file"/>.
    /// </summary>
    internal static void AddTo(FcsFile file)
    {
        string part = BuildingData.AddPart(file, "Surgical Table", Part, Material, Assets);
        var table = BuildingData.New(Id, ModText.Get("Surgical Table"), part, Construction);
        table.Strings["building category"] = "INTERIOR";
        table.Strings["Description"] = ModText.Get("A bed with a surgeon's tools at its head. Limbs are taken off and prosthetics fitted here. Nobody sleeps on it"
            + " unless told to.");
        table.Ints["build materials"] = 8;
        table.Ints["select sound"] = 1;
        table.Floats["building height"] = 19;
        table.Floats["output rate"] = 8;
        table.Floats["scale"] = 0.99f;
        table.Bools["is interior furniture"] = true;
        table.References["functionality"] = [new FcsReference(Sleeping, 0, 0, 0)];
        // The game's Bed has a node on each side, and which end a sleeper's head is at goes with the side it came from. Only the one that puts it on
        // the pillow here.
        table.Instances.Add(new FcsInstance
        {
            Id = "usenode1", Target = UseNode, Position = new Vector3(BedMiddle + TowardsFoot, 0, -11.05f),
            Rotation = new Quaternion(0, 1, 0, 0),
        });
        file.Records.Add(table);

        file.Records.Add(BuildingData.NewResearch(Research, ModText.Get("Surgical Table"), "Medical",
            ModText.Get("A table for elective surgery: taking limbs off and fitting prosthetics."), level: 3, time: 8, books: 2, after: Beds, unlocks: Id));
    }

    /// <summary>
    /// Keeps the table out of every search for a bed to sleep in; an order to lie on this one still works.
    /// </summary>
    public bool Allows(World world, in BedAsk ask) => ask.Allowed && world.Fixtures.Find(ask.Bed)?.RecordId != Id;
}
