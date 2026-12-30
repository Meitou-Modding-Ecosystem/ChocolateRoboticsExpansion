using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The Rocket Pack's tank and what it gives (docs/armour-models.md "Rocket plate armour"), on synthetic data and a synthetic world.
/// </summary>
public sealed class RocketPackTests
{
    static readonly GameDatabase Db = Data();

    static GameDatabase Data()
    {
        var game = new FcsFile();
        var fuel = new FcsRecord { StringId = RocketPackSystem.Fuel, Flags = 0x10, Name = "Fuel", RecordType = FcsRecordType.Item };
        fuel.Ints["inventory footprint width"] = fuel.Ints["inventory footprint height"] = 3;
        fuel.Ints["stackable"] = 1;
        fuel.Floats["charges"] = 1;
        game.Records.Add(fuel);
        var ore = new FcsRecord { StringId = "ore", Flags = 0x10, Name = "Ore", RecordType = FcsRecordType.Item };
        ore.Ints["inventory footprint width"] = ore.Ints["inventory footprint height"] = 1;
        game.Records.Add(ore);
        var db = new GameDatabase();
        db.Apply(game, "gamedata.base");
        var ours = new FcsFile();
        PowerArmourBench.AddTo(ours, db);
        RocketArmour.AddTo(ours, db);
        SpikeArmour.AddTo(ours, db);
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    static readonly ItemFactory Items = new PopulationData { Db = Db, Sites = [], Factions = [] }.Items;

    static ItemInstance Worn(int fuel)
    {
        var pack = Items.Create(RocketArmour.PackId, 1)!;
        pack.Section = "backpack_attach";
        if (fuel > 0) Assert.True(pack.Contents!.AddTo("backpack_content", Items.Create(RocketPackSystem.Fuel, fuel)!));
        return pack;
    }

    static readonly string[] WornIn = ["armour", "head", "legs", "boots"];

    static int Units(ItemInstance pack) => pack.Contents!.Items.Where(i => i.Record == RocketPackSystem.Fuel).Sum(i => i.Quantity);

    /// <summary>
    /// A world with the system and one character wearing <paramref name="pack"/> and, with <paramref name="armoured"/>, the rocket plate armour.
    /// </summary>
    static (World World, RocketPackSystem System, CharacterId Who, CharacterCold Cold) Scene(ItemInstance pack, bool armoured = true, bool player = true)
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var system = new RocketPackSystem();
        var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true)), system]);
        world.Player.Faction = 0;
        string[] pieces = armoured ? [RocketArmour.CuirassId, RocketArmour.HelmId, RocketArmour.GreavesId, RocketArmour.BootsId] : [];
        var cold = new CharacterCold
        {
            Name = "Beep",
            IsPlayer = player,
            Race = new RaceData { StringId = "17-gamedata.base", Name = "Greenlander", SpeedMinSkill = 80, SpeedMaxSkill = 160 },
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Inventory = new Inventory(),
            Fighter = new Fighter(null, pieces.Select(p => ArmourPiece.Create(ArmourData.From(Db.Find(p)!), 0.4f)), 1)
            {
                ArmourItems = [.. pieces.Select(p => Items.Create(p, 1, 40)!)],
            },
        };
        foreach (var stat in (StatsEnumerated[])[StatsEnumerated.MeleeAttack, StatsEnumerated.MeleeDefence, StatsEnumerated.MartialArts, StatsEnumerated.Dexterity])
            cold.Stats[stat] = 20;
        cold.Inventory.Items.Add(pack);
        cold.Inventory.Items.AddRange(pieces.Select((p, k) => new ItemInstance { Record = p, Section = WornIn[k] }));
        return (world, system, world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick), cold);
    }

    static void Seconds(World world, float s)
    {
        for (int k = 0; k < s / world.TickSeconds; k++) world.RunTick();
    }

    static int Ours(World world, CharacterId who) => world.Modifiers.ForCharacter(who).All.Count(m => m.Key == RocketPackSystem.Key);

    /// <summary>
    /// The part of the running speed over the least one that armour, and load with <paramref name="load"/>, leave.
    /// </summary>
    static float Running(CharacterCold cold, float load = 1) => (Speed.RunValue(cold.Race!, cold.Stats!) - Speed.Minimum) * cold.Fighter!.AthleticsFactor * load;

    [Fact]
    public void Only_the_helm_and_the_vials_glow()
    {
        var glowing = Db.OfType(FcsRecordType.MaterialSpec).Where(r => r.Ints.GetValueOrDefault("material type") == 4);

        Assert.Equal(["Berserker Cuirass", "Rocket Plate Helm"], glowing.Select(r => r.Name).Order());
    }

    [Fact]
    public void The_tank_holds_one_stack_of_three_fuel()
    {
        var pack = Worn(0);
        var fuel = Items.Create(RocketPackSystem.Fuel, 4)!;
        Assert.Equal((3, 3), (fuel.Width, fuel.Height));
        Assert.False(pack.Contents!.AddTo("backpack_content", fuel));
        Assert.Equal((3, 1), (Units(pack), fuel.Quantity));
        Assert.Equal(1, new Inventory().LimitOf(fuel)); // anywhere else it does not stack
    }

    [Fact]
    public void Anything_else_goes_back_to_the_main_grid_and_waits_when_that_is_full()
    {
        var pack = Worn(0);
        var inventory = new Inventory();
        inventory.Items.Add(pack);
        pack.Contents!.AddTo("backpack_content", Items.Create("ore", 1)!);
        RocketPackSystem.KeepToFuel(inventory, pack);
        Assert.Empty(pack.Contents.Items);
        Assert.Equal("main", Assert.Single(inventory.Items, i => i.Record == "ore").Section);

        for (int k = 1; k < Inventory.MainWidth * Inventory.MainHeight; k++)
            inventory.Items.Add(new ItemInstance { Record = "full", Section = "main", X = k % Inventory.MainWidth, Y = k / Inventory.MainWidth, Width = 1, Height = 1 });
        pack.Contents.AddTo("backpack_content", new ItemInstance { Record = "rock", Width = 1, Height = 1 });
        RocketPackSystem.KeepToFuel(inventory, pack);
        Assert.Equal(("rock", "backpack_content"), (Assert.Single(pack.Contents.Items).Record, pack.Contents.Items[0].Section));
    }

    [Fact]
    public void One_fuel_burns_for_three_days_and_a_full_tank_for_nine()
    {
        var pack = Worn(3);
        Assert.Equal(9f, RocketPackSystem.DaysLeft(pack), 3f);
        Assert.False(RocketPackSystem.Burn(pack, 71));
        Assert.Equal(3, Units(pack));
        Assert.False(RocketPackSystem.Burn(pack, 2));
        Assert.Equal(2, Units(pack));
        Assert.Equal(6 - 1 / 24f, RocketPackSystem.DaysLeft(pack), 0.01f);
        Assert.False(RocketPackSystem.Burn(pack, 142));
        Assert.Equal(1, Units(pack));
        Assert.True(RocketPackSystem.Burn(pack, 2));
        Assert.Equal((0, 0f), (Units(pack), RocketPackSystem.DaysLeft(pack)));
        Assert.False(RocketPackSystem.Burn(pack, 2)); // told once
    }

    [Fact]
    public void With_fuel_the_armour_takes_nothing_and_without_it_the_pack_does_nothing()
    {
        var pack = Worn(1);
        var (world, system, who, cold) = Scene(pack);
        using var running = world;
        var race = cold.Race!;
        float bare = Speed.RunValue(race, cold.Stats!) - Speed.Minimum;
        Assert.True(Running(cold) < bare * 0.95f);
        Seconds(world, 6);

        var stats = cold.Stats!;
        Assert.Equal(24f, stats[StatsEnumerated.MeleeAttack] + cold.Fighter!.AttackBonus, 3f); // the set's +1 a piece stays
        Assert.Equal(20f, stats[StatsEnumerated.MeleeDefence] + cold.Fighter.DefenceBonus, 3f);
        Assert.Equal(20f, stats[StatsEnumerated.MartialArts] + cold.Fighter.UnarmedBonus, 3f);
        Assert.Equal(20f, stats[StatsEnumerated.Dexterity], 3f); // a gain of dexterity is nothing to give back
        Assert.Equal(bare, Running(cold), 0.1f);
        Assert.Equal(1.2f, system.Rate(world, new CombatSpeedAsk(world.Tick, who, CombatSpeedKind.Attack, cold.Fighter.CombatSpeed)), 3f); // the set's own gain, at the cap
        Assert.Equal(1.2f, system.Rate(world, new CombatSpeedAsk(world.Tick, who, CombatSpeedKind.Attack, 1.19f)), 3f); // the game's cap
        int held = Ours(world, who);
        Seconds(world, 10);
        Assert.Equal((held, bare), (Ours(world, who), Running(cold)), new Near(0.1f)); // does not add up over time

        pack.Contents!.Items.Clear();
        Seconds(world, 6);
        Assert.Equal(0, Ours(world, who));
        Assert.Equal(16f, stats[StatsEnumerated.MeleeDefence] + cold.Fighter.DefenceBonus, 3f);
        Assert.Equal(0.5f, system.Rate(world, new CombatSpeedAsk(world.Tick, who, CombatSpeedKind.Attack, 0.5f)));
        cold.InCombat = cold.CombatRunning = true;
        Seconds(world, 6);
        Assert.False(system.Boosting(who));
    }

    [Fact]
    public void Without_the_greaves_a_fuelled_pack_gives_no_penalty_back()
    {
        var (world, system, who, cold) = Scene(Worn(1));
        using var running = world;
        cold.Inventory!.Items.RemoveAll(i => i.Section == "legs"); // the greaves come off
        Seconds(world, 6);
        Assert.Equal(0, Ours(world, who));
        cold.InCombat = true;
        Seconds(world, 1);
        Assert.True(system.Boosting(who));
    }

    [Fact]
    public void Without_the_armour_a_fuelled_pack_gives_only_the_boost()
    {
        var (world, system, who, cold) = Scene(Worn(1), armoured: false);
        using var running = world;
        Seconds(world, 6);
        Assert.Equal(0, Ours(world, who));
        cold.InCombat = cold.CombatRunning = true;
        Seconds(world, 1);
        Assert.True(system.Boosting(who));
        Assert.Equal(1, Ours(world, who));
    }

    [Fact]
    public void It_fires_for_ten_seconds_when_its_wearer_first_runs_in_each_fight()
    {
        var pack = Worn(1);
        var (world, system, who, cold) = Scene(pack);
        using var running = world;
        float bare = Speed.RunValue(cold.Race!, cold.Stats!) - Speed.Minimum;
        Seconds(world, 6);
        cold.InCombat = true;
        Seconds(world, 1);
        Assert.True(system.Boosting(who));
        Assert.Equal(bare * 1.3f, Running(cold, cold.Fighter!.EncumbranceFactor), 0.1f);
        Seconds(world, 5);
        Assert.Equal(bare * 1.3f, Running(cold, cold.Fighter.EncumbranceFactor), 0.1f); // looked at again meanwhile
        Seconds(world, 5);
        Assert.False(system.Boosting(who)); // spent for this fight
        Assert.Equal(bare, Running(cold), 0.1f);

        cold.InCombat = false;
        Seconds(world, 1);
        cold.InCombat = true; // the next fight
        Seconds(world, 1);
        Assert.True(system.Boosting(who));

        pack.Section = "main"; // taken off
        Seconds(world, 6);
        Assert.Equal((false, 0), (system.Boosting(who), Ours(world, who)));
    }

    [Fact]
    public void It_fires_for_someone_already_fighting_when_first_seen_but_not_again_for_putting_the_pack_back_on()
    {
        var pack = Worn(1);
        var (world, system, who, cold) = Scene(pack);
        using var running = world;
        cold.InCombat = true; // as after loading a save made in a fight
        Seconds(world, 6);
        Assert.True(system.Boosting(who));

        pack.Section = "main";
        Seconds(world, 6);
        pack.Section = "backpack_attach";
        Seconds(world, 6);
        Assert.False(system.Boosting(who));

        pack.Section = "main";
        cold.InCombat = false;
        Seconds(world, 6);
        cold.InCombat = true; // the next fight
        pack.Section = "backpack_attach";
        Seconds(world, 6);
        Assert.True(system.Boosting(who));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_a_players_pack_burns_its_fuel(bool player)
    {
        var pack = Worn(1);
        var (world, _, _, _) = Scene(pack, player: player);
        using var running = world;
        Seconds(world, 60);
        double hours = 60 / World.SecondsPerGameHour;
        Assert.Equal(player ? 3 - hours / 24 : 3, RocketPackSystem.DaysLeft(pack), 0.01);
        Assert.Equal("3.0", pack.TagOf(RoboticsMod.Id)); // for the tooltip
    }

    [Fact]
    public void Ditching_leaves_the_fuel_in_a_worn_pack()
    {
        var pack = Worn(1);
        var (world, system, who, _) = Scene(pack);
        using var running = world;
        bool Keeps(ItemInstance item) => system.Keeps(world, new DitchItemAsk(world.Tick, who, DitchKind.Resources, item));
        Assert.True(Keeps(pack.Contents!.Items[0]));
        Assert.False(Keeps(Items.Create(RocketPackSystem.Fuel, 1)!)); // in the main grid
        Assert.False(Keeps(Items.Create("ore", 1)!));
    }

    /// <summary>
    /// Equal counts and speeds within <paramref name="by"/>.
    /// </summary>
    [Fact]
    public void Its_flames_point_behind_the_wearer_even_one_who_stands_still()
    {
        // Facing -Z with +Y up, the right hip is towards +X.
        var forward = RocketFlames.Facing(new(-1, 9, 0), new(1, 9, 0));

        Assert.Equal(-Vector3.UnitZ, forward);
        Assert.All(RocketFlames.Nozzles(new(0, 13, 0), new(0, 10, 0), forward), nozzle => Assert.True(nozzle.Z > 0));
    }

    sealed class Near(float by) : IEqualityComparer<(int, float)>
    {
        public bool Equals((int, float) a, (int, float) b) => a.Item1 == b.Item1 && MathF.Abs(a.Item2 - b.Item2) <= by;
        public int GetHashCode((int, float) v) => v.Item1;
    }
}
