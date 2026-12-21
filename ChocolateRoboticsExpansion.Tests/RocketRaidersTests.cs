using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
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
    /// A world where <paramref name="count"/> new characters of <paramref name="record"/> are told of, each with two items of kit, then dressed.
    /// </summary>
    static List<Inventory> Spawned(string record, int count, bool player = false)
    {
        var file = new FcsFile();
        file.Records.Add(new FcsRecord { StringId = record, Flags = 0x10, Name = record, RecordType = FcsRecordType.Character });
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var ours = new FcsFile();
        RocketArmour.AddTo(ours, db);
        db.Apply(ours, RoboticsData.FileName);

        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var raiders = new RocketRaiders(new PopulationData { Db = db, Sites = [], Factions = [] });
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

    [Theory]
    [InlineData("2604-gamedata.base")]
    [InlineData("50517-rebirth.mod")]
    public void One_cannibal_in_twenty_wears_the_whole_set_and_the_others_none_of_it(string record)
    {
        var kits = Spawned(record, 2000);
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

    [Theory]
    [InlineData("50518-rebirth.mod", false)] // Cannibal Chief
    [InlineData("2604-gamedata.base", true)]
    public void Nobody_else_does_nor_a_player_s_character(string record, bool player) =>
        Assert.All(Spawned(record, 500, player), k => Assert.Empty(k.Items));
}
