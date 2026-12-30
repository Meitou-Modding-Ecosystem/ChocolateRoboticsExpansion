using GutenStructure.Localisation;
using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The power armour bench (docs/armour-models.md "Power Armour Bench"): the only bench that makes the mod's powered armour, unlocked by the research
/// Pre-Collapse Armor Patterns, which comes after the skeleton arms and before each powered armour's own research.
/// </summary>
public static class PowerArmourBench
{
    /// <summary>
    /// The record numbers of the building, its part, material and crafting function, and the research.
    /// </summary>
    const int Building = 4083, Part = 4084, Material = 4085, Functionality = 4086, Research = 4087;

    /// <summary>
    /// The model, as a record names it (made by tools/StructureImport, docs/armour-models.md).
    /// </summary>
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\powerbench\cre_power_bench";

    /// <summary>
    /// The game's records it starts from: the Heavy Armour Smithy (whole numbers, power, switches), the plate armour bench's crafting function and
    /// the node an operator stands on.
    /// </summary>
    const string Smithy = "2257-gamedata.base", PlateBench = "2296-gamedata.base", UseNode = "1183-gamedata.base";

    const string SkeletonArms = "1533521-rebirth.mod", EngineeringResearch = "43951-rebirth.mod", Books = "16855-nodes_otto1.mod";

    /// <summary>
    /// The building's record id.
    /// </summary>
    public static readonly string Id = RoboticsData.IdOf(Building);

    /// <summary>
    /// The crafting function (BUILDING_FUNCTIONALITY) whose lists the powered armour joins.
    /// </summary>
    public static readonly string FunctionalityId = RoboticsData.IdOf(Functionality);

    /// <summary>
    /// The research Pre-Collapse Armor Patterns, which every powered armour's research needs.
    /// </summary>
    public static readonly string ResearchId = RoboticsData.IdOf(Research);

    /// <summary>
    /// What it is built of: Iron Plates, Building Materials and Robotics Components.
    /// </summary>
    static readonly (string Item, int Count)[] Construction = [("42159-gamedata.base", 10), ("580-gamedata.base", 5), ("583-gamedata.base", 4)];

    /// <summary>
    /// Where an operator stands, in the game's units (tenths of a metre): along the front, the long side towards +Z, facing the bench, just off the
    /// hole the bench cuts in the navmesh (to about 30 out). One works at a time, as at the plate armour bench.
    /// </summary>
    static readonly Vector3[] Nodes = [new(-20, 0, 33), new(0, 0, 33), new(20, 0, 33)];

    /// <summary>
    /// Adds the bench, its crafting function and the research to <paramref name="file"/>. Before the armour that it makes.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        var function = UpgradeData.New(Functionality, FcsRecordType.BuildingFunctionality, "power armour");
        if (game.Find(PlateBench) is { } plate)
        {
            foreach (var (k, v) in plate.Ints) function.Ints[k] = v;
            foreach (var (k, v) in plate.Floats) function.Floats[k] = v;
            foreach (var (k, v) in plate.Bools) function.Bools[k] = v;
            foreach (var (k, v) in plate.Strings) function.Strings[k] = v;
            function.References["consumes"] = [.. plate.GetReferences("consumes").Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2))];
        }
        else
        {
            function.Ints["function"] = 10;
            function.Ints["max operators"] = 1;
            function.Ints["stat used"] = 8;
            function.Floats["production mult"] = function.Floats["hunger rate"] = 1;
            function.Floats["use range"] = 20;
            function.Bools["is production building"] = true;
        }

        // A worker stops within the use range of the nearest node; the plate bench's 20 had them stop at the bench's ends, so they walk to the node.
        function.Floats["use range"] = 6;
        function.References["armour crafts"] = [];
        file.Records.Add(function);

        string part = BuildingData.AddPart(file, "Power Armour Bench", Part, Material, Assets);
        // The model's metal reads as chrome at full gloss: dull it to the game's worn iron (its metalness map is a third of Meshy's too).
        file.Records.First(r => r.StringId == RoboticsData.IdOf(Material)).Floats["specular mult"] = 0.5f;
        var bench = BuildingData.New(Id, ModText.Get("Power Armour Bench"), part, Construction);
        if (game.Find(Smithy) is { } smithy)
        {
            foreach (var (k, v) in smithy.Ints) bench.Ints[k] = v;
            foreach (var (k, v) in smithy.Floats) bench.Floats[k] = v;
            foreach (var (k, v) in smithy.Bools) bench.Bools[k] = v;
        }

        bench.Strings["building category"] = "CRAFTING";
        bench.Strings["Description"] = ModText.Get("A long workbench with robotic arms over a fitting frame. The only place powered armour is made.");
        bench.Floats["building height"] = 20;
        bench.Floats["scale"] = 1;
        bench.Ints["build materials"] = 15;
        bench.References["functionality"] = [new FcsReference(FunctionalityId, 0, 100, 0)];
        // The game's node figure faces -X unturned (its placement ghost, seen in game): a quarter turn back points it at -Z, the bench.
        for (int i = 0; i < Nodes.Length; i++)
            bench.Instances.Add(new FcsInstance { Id = $"usenode{i + 1}", Target = UseNode, Position = Nodes[i], Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2) });
        file.Records.Add(bench);

        var research = BuildingData.NewResearch(Research, ModText.Get("Pre-Collapse Armor Patterns"), "Crafting",
            ModText.Get("Patterns for armour from before the Collapse, and the bench that builds it: the Power Armour Bench. Every powered armour is made there."),
            level: 5, time: 6, books: 1, after: SkeletonArms, unlocks: Id);
        research.References["cost"] = [new FcsReference(EngineeringResearch, 1, 0, 0), new FcsReference(Books, 8, 0, 0)];
        file.Records.Add(research);
    }

    /// <summary>
    /// Adds <paramref name="made"/> to the bench's list <paramref name="list"/> ("armour crafts", "backpack crafts") in <paramref name="file"/>.
    /// </summary>
    internal static void Makes(FcsFile file, string list, IEnumerable<string> made)
    {
        var function = file.Records.First(r => r.StringId == FunctionalityId);
        if (!function.References.TryGetValue(list, out var crafts)) function.References[list] = crafts = [];
        foreach (string id in made) crafts.Add(new FcsReference(id, 0, 0, 0));
    }
}
