using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The power armour bench and its research (docs/armour-models.md "Power Armour Bench").
/// </summary>
public sealed class PowerArmourBenchTests
{
    const string PlateBench = "2296-gamedata.base";

    static GameDatabase Loaded()
    {
        var game = new FcsFile();
        var plate = new FcsRecord { StringId = PlateBench, Flags = 0x10, Name = "armour plate", RecordType = FcsRecordType.BuildingFunctionality };
        plate.Ints["function"] = 10;
        plate.Ints["stat used"] = 8;
        plate.References["consumes"] = [new FcsReference("2288-gamedata.base", 5, 100, 0)];
        plate.References["armour crafts"] = [new FcsReference("549-gamedata.base", 0, 100, 0)];
        game.Records.Add(plate);
        var db = new GameDatabase();
        db.Apply(game, "gamedata.base");
        var ours = new FcsFile();
        PowerArmourBench.AddTo(ours, db);
        CrabArmour.AddTo(ours, db);
        SpikeArmour.AddTo(ours, db);
        RocketArmour.AddTo(ours, db);
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    /// <summary>
    /// The pelvis is the greaves' to hide: a cuirass worn without them leaves no gap above the legs, unless its own mesh covers the pelvis (the
    /// Rocket Plate Cuirass, whose greaves hide nothing).
    /// </summary>
    [Fact]
    public void Only_greaves_and_a_cuirass_over_the_pelvis_hide_it()
    {
        var db = Loaded();
        Assert.Equal(0, db.Find(CrabArmour.ChestId)!.GetInt("hide parts") & HiddenBodies.Hips);
        Assert.Equal(0, db.Find(SpikeArmour.CuirassId)!.GetInt("hide parts") & HiddenBodies.Hips);
        Assert.Equal(HiddenBodies.Hips, db.Find(RocketArmour.CuirassId)!.GetInt("hide parts") & HiddenBodies.Hips);
        Assert.Equal(HiddenBodies.Hips, db.Find(SpikeArmour.GreavesId)!.GetInt("hide parts") & HiddenBodies.Hips);
    }

    [Fact]
    public void Is_a_crafting_bench_like_the_plate_armour_bench_for_the_powered_armour_only()
    {
        var db = Loaded();
        var bench = db.Find(PowerArmourBench.Id)!;
        Assert.Equal("CRAFTING", bench.GetString("building category"));
        var function = db.Find(Assert.Single(bench.GetReferences("functionality")).TargetStringId)!;
        Assert.Equal((10, 8), (function.GetInt("function"), function.GetInt("stat used")));
        Assert.Equal(["2288-gamedata.base"], function.GetReferences("consumes").Select(r => r.TargetStringId));

        string[] made = [CrabArmour.ChestId, CrabArmour.HelmId, CrabArmour.LegsId, CrabArmour.BootsId, SpikeArmour.CuirassId, SpikeArmour.HelmId,
            SpikeArmour.GreavesId, SpikeArmour.BootsId];
        Assert.Subset(function.GetReferences("armour crafts").Select(r => r.TargetStringId).ToHashSet(), made.ToHashSet());
        Assert.Equal([RocketArmour.PackId], function.GetReferences("backpack crafts").Select(r => r.TargetStringId));
        // The plate armour bench keeps what it made and gains nothing.
        Assert.Equal(["549-gamedata.base"], db.Find(PlateBench)!.GetReferences("armour crafts").Select(r => r.TargetStringId));
        Assert.Empty(db.Find(PlateBench)!.GetReferences("backpack crafts"));
    }

    [Fact]
    public void Its_research_is_tech_five_after_skeleton_arms_and_comes_before_every_powered_armour()
    {
        var db = Loaded();
        var research = db.Find(PowerArmourBench.ResearchId)!;
        Assert.Equal("Pre-Collapse Armor Patterns", research.Name);
        Assert.Equal((5, 6), (research.GetInt("level"), research.GetInt("time")));
        Assert.Equal([("43951-rebirth.mod", 1), ("16855-nodes_otto1.mod", 8)], research.GetReferences("cost").Select(r => (r.TargetStringId, r.Values.Value0)));
        Assert.Equal("1533521-rebirth.mod", Assert.Single(research.GetReferences("requirements")).TargetStringId); // Skeleton Arms
        Assert.Equal(PowerArmourBench.Id, Assert.Single(research.GetReferences("enable buildings")).TargetStringId);

        foreach (string id in (string[])[CrabArmour.ResearchId, SpikeArmour.ResearchId, RocketArmour.ResearchId])
            Assert.Equal(PowerArmourBench.ResearchId, Assert.Single(db.Find(id)!.GetReferences("requirements")).TargetStringId);
    }

    [Fact]
    public void Its_standing_spots_are_along_the_front_and_face_it()
    {
        var spots = Loaded().Find(PowerArmourBench.Id)!.Instances.Values.ToList();
        Assert.Equal(3, spots.Count);
        Assert.All(spots, s => Assert.True(s.Position.Z > 0));
        // The node figure faces -X unturned; turned, it faces -Z, the bench.
        Assert.All(spots, s => Assert.True(Vector3.Distance(-Vector3.UnitZ, Vector3.Transform(-Vector3.UnitX, s.Rotation)) < 0.001f));
    }

    [Fact]
    public void Ships_its_model()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "ChocolateRoboticsExpansion", "items", "powerbench");
        foreach (string file in (string[])["cre_power_bench.mesh", "cre_power_bench_col.xml", "cre_power_bench_d.dds", "cre_power_bench_n.dds",
                     "cre_power_bench_m.dds"])
            Assert.True(File.Exists(Path.Combine(root, file)), file);
    }
}
