using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The surgical table (docs/surgery.md), on synthetic data and a synthetic world.
/// </summary>
public sealed class SurgicalTableTests
{
    const string Bed = "bed.mod";

    /// <summary>
    /// The game's bed functionality, use node and a plain bed, with the table's records applied.
    /// </summary>
    internal static GameDatabase Loaded()
    {
        var file = new FcsFile();
        var sleeping = new FcsRecord { StringId = "1521-gamedata.base", Flags = 0x10, RecordType = FcsRecordType.BuildingFunctionality, Name = "sleeping" };
        sleeping.Ints["function"] = TownBuildings.BedFunction;
        var node = new FcsRecord { StringId = "1183-gamedata.base", Flags = 0x10, RecordType = FcsRecordType.Building, Name = "Node Use" };
        node.Bools["is node"] = true;
        node.Ints["node type"] = UseNodeMarkerLayout.UseNodeType;
        var bed = new FcsRecord { StringId = Bed, Flags = 0x10, RecordType = FcsRecordType.Building, Name = "Bed" };
        bed.References["functionality"] = [new FcsReference(sleeping.StringId, 0, 0, 0)];
        file.Records.AddRange([sleeping, node, bed]);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var ours = new FcsFile();
        SurgicalTable.AddTo(ours);
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    [Fact]
    public void Is_a_bed_with_one_place_to_lie()
    {
        var db = Loaded();
        var bed = FixtureRegistry.BedDataOf(db, db.Find(SurgicalTable.Id)!);
        Assert.NotNull(bed);
        Assert.Single(db.Find(SurgicalTable.Id)!.Instances);
    }

    [Fact]
    public void Its_research_unlocks_it()
    {
        var research = Loaded().Find(RoboticsData.IdOf(4023))!;
        Assert.Equal(SurgicalTable.Id, Assert.Single(research.GetReferences("enable buildings")).TargetStringId);
    }

    /// <summary>
    /// The table is the heavier pick for the bed search (more materials), so without the filter the sleeper would take it.
    /// </summary>
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    public void Nobody_looks_for_it_to_sleep_on(bool filter, bool bedToo, bool takesTable)
    {
        var db = Loaded();
        var data = new PopulationData { Db = db, Sites = [], Factions = [] };
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var systems = new List<ITickSystem> { new MovementSystem(new PathService(ground, true)) };
        if (filter) systems.Add(new SurgicalTable());
        using var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground, [.. systems]);
        world.Player.Faction = 0;
        var cold = new CharacterCold { Name = "Beep", IsPlayer = true };
        world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);

        void Build(string id, string record, float x) => world.Fixtures.RegisterPlayerBuilding(world, data,
            new BuildSite { Id = id, Record = record, Position = new Vector3(x, 0, 1000), Owner = 0, Materials = [], Complete = true });
        Build("table", SurgicalTable.Id, 1020);
        if (bedToo) Build("bed", Bed, 1060);
        world.RunTick();

        string? found = world.Fixtures.FindBed(world, 0, null)?.RecordId;
        Assert.Equal(takesTable ? SurgicalTable.Id : bedToo ? Bed : null, found);
    }
}
