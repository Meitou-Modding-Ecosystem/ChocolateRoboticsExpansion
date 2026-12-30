using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Cannibals in rocket plate armour (docs/armour-models.md "Rocket plate armour"), on synthetic data and a synthetic world.
/// </summary>
public sealed class RocketRaidersTests
{
    /// <summary>
    /// A world where <paramref name="count"/> new characters are told of, each with two items of kit, then dressed.
    /// </summary>
    static List<Inventory> Spawned(int count, SquadRole role = SquadRole.Leader, int faction = 0, bool unique = false, bool player = false)
    {
        const string record = "boss";
        var file = new FcsFile();
        var character = new FcsRecord { StringId = record, Flags = 0x10, Name = record, RecordType = FcsRecordType.Character };
        character.Bools["unique"] = unique;
        file.Records.Add(character);
        file.Records.Add(new FcsRecord { StringId = "BLUEPRINT_ITEM", Flags = 0x10, Name = "Blueprint", RecordType = FcsRecordType.Item });
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var ours = new FcsFile();
        PowerArmourBench.AddTo(ours, db);
        RocketArmour.AddTo(ours, db);
        db.Apply(ours, RoboticsData.FileName);

        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var raiders = new RocketRaiders(new PopulationData { Db = db, Sites = [], Factions = [new FactionData { Id = RocketRaiders.Cannibals, Name = "Cannibals" }, new FactionData { Id = "16855-gamedata.base", Name = "Cannibal Hunters" }] });
        var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true)), raiders]);
        var kits = new List<Inventory>();
        for (int k = 0; k < count; k++)
        {
            var cold = new CharacterCold
            {
                Name = "Raider",
                RecordId = record,
                IsPlayer = player,
                Role = (int)role,
                Faction = faction,
                Race = new RaceData { StringId = "2603-gamedata.base", Name = "Cannibal" },
                Medical = new MedicalState([]),
                Stats = new CharacterStats(),
                Inventory = new Inventory(),
            };
            var who = world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000 + k * 5, 0, 1000) }, cold, world.Tick);
            for (int item = 0; item < 2; item++)
                raiders.Created(world, new ItemCreated(world.Tick, ItemCreatedKind.SpawnEquipment, new ItemInstance { Record = "kit" }, who, -1));
            kits.Add(cold.Inventory);
        }

        raiders.SlowWorld(world);
        return kits;
    }

    [Fact]
    public void One_leader_in_twenty_wears_the_whole_set_and_the_others_none_of_it()
    {
        var kits = Spawned(2000);
        foreach (var k in kits) k.Items.RemoveAll(i => i.Type == FcsRecordType.Blueprint);
        Assert.All(kits, k => Assert.True(k.Items.Count is 0 or 5));
        var dressed = kits.Where(k => k.Items.Count > 0).ToList();
        Assert.InRange(dressed.Count, 70, 130);
        Assert.All(dressed, k =>
        {
            Assert.Equal(RocketRaiders.Set.Order(), k.Items.Select(i => i.Record).Order());
            Assert.Equal(["armour", "backpack_attach", "boots", "head", "legs"], k.Items.Select(i => i.Section).Order(StringComparer.Ordinal));
            Assert.All(k.Items.Where(i => i.Type == FcsRecordType.Armour), i => Assert.Equal(CharacterGenerator.QualityOfGrade(1), i.Level));
        });
    }

    [Fact]
    public void One_wearer_in_ten_carries_the_schematic_and_nobody_else()
    {
        var kits = Spawned(12000);
        int wearers = kits.Count(k => k.Items.Exists(i => i.Record == RocketArmour.CuirassId));
        var carriers = kits.Where(k => k.Items.Exists(i => i.Type == FcsRecordType.Blueprint)).ToList();
        Assert.InRange(carriers.Count, wearers * 0.06f, wearers * 0.14f);
        Assert.All(carriers, k =>
        {
            Assert.Contains(k.Items, i => i.Record == RocketArmour.CuirassId);
            Assert.Equal(RocketArmour.SchematicId, Assert.Single(k.Items, i => i.Type == FcsRecordType.Blueprint).CompanyId);
        });
    }

    [Fact]
    public void The_schematic_needs_no_research_first_and_teaches_what_the_research_does()
    {
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, new GameDatabase());
        SpikeArmour.AddTo(file, new GameDatabase());
        RocketArmour.AddTo(file, new GameDatabase());
        FcsRecord Find(string id) => file.Records.Single(r => r.StringId == id);
        FcsRecord schematic = Find(RocketArmour.SchematicId), research = Find(RocketArmour.ResearchId);

        Assert.True(schematic.Bools["blueprint only"]);
        Assert.False(schematic.References.ContainsKey("requirements"));
        foreach (string list in (string[])["enable armour", "enable backpack"])
            Assert.Equal(research.References[list].Select(r => r.TargetStringId), schematic.References[list].Select(r => r.TargetStringId));
        foreach (string id in (string[])[SpikeArmour.ResearchId, RocketArmour.ResearchId])
            Assert.Equal(PowerArmourBench.ResearchId, Assert.Single(Find(id).References["requirements"]).TargetStringId);
    }

    [Fact]
    public void Nobody_else_does()
    {
        Assert.All(Spawned(500, SquadRole.Squad1), k => Assert.Empty(k.Items));
        Assert.All(Spawned(500, faction: 1), k => Assert.Empty(k.Items)); // a Cannibal Hunter captain
        Assert.All(Spawned(500, unique: true), k => Assert.Empty(k.Items)); // the Grand Wizard
        Assert.All(Spawned(500, player: true), k => Assert.Empty(k.Items));
    }
}
