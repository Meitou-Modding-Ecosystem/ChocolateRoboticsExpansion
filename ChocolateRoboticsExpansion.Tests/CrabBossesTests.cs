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
/// The Crab Raiders' bosses in Crazaku Storm Raider armour (docs/armour-models.md), on synthetic data and a synthetic world.
/// </summary>
public sealed class CrabBossesTests
{
    const string Queen = "62827-rebirth.mod", Raider = "62826-rebirth.mod", Other = "other leader", Shop = "shop", Patrol = "patrol";

    /// <summary>
    /// The inventory of a new Crab Raider of <paramref name="record"/>, who came in an old cuirass, after the system looked.
    /// </summary>
    static Inventory Spawned(string record, SquadRole role = SquadRole.Leader, string template = Patrol, int faction = 0, bool player = false)
    {
        var file = new FcsFile();
        foreach (string id in new[] { Raider, Other }.Concat(CrabBosses.Bosses))
        {
            var character = new FcsRecord { StringId = id, Flags = 0x10, Name = id, RecordType = FcsRecordType.Character };
            character.Ints["armour grade"] = 3;
            file.Records.Add(character);
        }

        foreach (string id in new[] { Shop, Patrol }) file.Records.Add(new FcsRecord { StringId = id, Flags = 0x10, Name = id, RecordType = FcsRecordType.SquadTemplate });
        file.Records[^2].References["vendors"] = [new FcsReference("goods", 100, 0, 0)];
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var ours = new FcsFile();
        PowerArmourBench.AddTo(ours, db);
        CrabArmour.AddTo(ours, db);
        db.Apply(ours, RoboticsData.FileName);

        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var bosses = new CrabBosses(new PopulationData { Db = db, Sites = [], Factions = [new FactionData { Id = CrabBosses.CrabRaiders, Name = "Crab Raiders" }, new FactionData { Id = "16855-gamedata.base", Name = "Reavers" }] });
        using var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground, [new MovementSystem(new PathService(ground, true)), bosses]);
        var cold = new CharacterCold
        {
            Name = "Boss",
            RecordId = record,
            IsPlayer = player,
            Role = (int)role,
            SquadId = 1,
            Faction = faction,
            Race = new RaceData { StringId = "17-gamedata.base", Name = "Greenlander" },
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Inventory = new Inventory(),
        };
        cold.Inventory.Items.Add(new ItemInstance { Record = "old", Type = FcsRecordType.Armour, Section = "armour" });
        var who = world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);
        bosses.Created(world, new ItemCreated(world.Tick, ItemCreatedKind.SpawnEquipment, cold.Inventory.Items[0], who, -1));
        world.Squads.Add(new Squad { Id = 1, TemplateId = template, Faction = faction }); // after its members, as the game does
        bosses.SlowWorld(world);
        return cold.Inventory;
    }

    static void Wears(Inventory kit)
    {
        Assert.Equal(CrabBosses.Set.Order(), kit.Items.Select(i => i.Record).Order()); // the old cuirass is gone
        Assert.Equal(["armour", "boots", "head", "legs"], kit.Items.Select(i => i.Section).Order(StringComparer.Ordinal));
        Assert.All(kit.Items, i => Assert.Equal(CharacterGenerator.QualityOfGrade(3), i.Level));
    }

    [Fact]
    public void The_queen_and_the_captains_wear_the_set_wherever_they_stand()
    {
        foreach (string boss in CrabBosses.Bosses) Wears(Spawned(boss, SquadRole.Squad1, Shop));
        Assert.Contains(Queen, CrabBosses.Bosses);
    }

    [Fact]
    public void So_does_another_leader_of_a_squad_that_is_no_shop() => Wears(Spawned(Other));

    [Theory]
    [InlineData(Raider, SquadRole.Leader, Patrol, 0, false)] // rank and file
    [InlineData(Other, SquadRole.Squad1, Patrol, 0, false)] // no leader
    [InlineData(Other, SquadRole.Leader, Shop, 0, false)] // a shopkeeper
    [InlineData(Queen, SquadRole.Leader, Patrol, 1, false)] // another faction
    [InlineData(Queen, SquadRole.Leader, Patrol, 0, true)] // the player's
    public void Nobody_else_does(string record, SquadRole role, string template, int faction, bool player) =>
        Assert.Equal("old", Assert.Single(Spawned(record, role, template, faction, player).Items).Record);
}
