using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Economy;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Worn exoskeletons, power cores and the slots (docs/exoskeletons.md), on synthetic data and worlds.
/// </summary>
public sealed class ExoskeletonTests
{
    const int Standard = 40, Masterwork = 95;

    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// A game of the vendor lists that hold power cores and <paramref name="extra"/>, with the mod's whole data phase applied.
    /// </summary>
    static GameDatabase Loaded(bool powerCores, params FcsRecord[] extra)
    {
        var file = new FcsFile();
        foreach (var (list, _) in UpgradeData.Stock) file.Records.Add(Rec(list, FcsRecordType.VendorList, list));
        file.Records.AddRange(extra);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var (ours, _) = RoboticsData.Build(db, RoboticsMod.Catalogue(), _ => false);
        UpgradeData.AddTo(ours, db, powerCores);
        Assert.Equal(ours.Records.Count, ours.Records.Select(r => r.StringId).Distinct().Count());
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    static ItemInstance Suit(int level, string? record = null, string section = "belt") =>
        new() { Record = record ?? RoboticsData.IdOf(10), Type = FcsRecordType.Armour, Level = level, Section = section };

    static ItemInstance Core(float charge = UpgradeData.FullCharge) =>
        new() { Record = RoboticsData.IdOf(UpgradeData.PowerCore), Type = FcsRecordType.Item, Charges = charge, MaxCharges = UpgradeData.FullCharge };

    /// <summary>
    /// A world with the system and one character wearing and carrying <paramref name="items"/>.
    /// </summary>
    static (World World, CharacterId Who, Inventory Items) Scene(RoboticsSettings settings, bool player, params ItemInstance[] items)
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true)), new ExoskeletonSystem(settings)]);
        world.Player.Faction = 0;
        var cold = new CharacterCold
        {
            Name = "Beep",
            IsPlayer = player,
            Race = new RaceData { StringId = "17-gamedata.base", Name = "Greenlander" },
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Inventory = new Inventory(),
        };
        cold.Inventory.Items.AddRange(items);
        return (world, world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick), cold.Inventory);
    }

    static void Run(World world, int looks = 2)
    {
        for (int k = 0; k < looks * ExoskeletonSystem.Interval; k++) world.RunTick();
    }

    /// <summary>
    /// The carry share and the strength the system gives.
    /// </summary>
    static (float Carry, float Strength) Bonus(World world, CharacterId who)
    {
        var mine = world.Modifiers.ForCharacter(who).All.Where(m => m.Key == ExoskeletonSystem.Key).ToList();
        return (mine.Where(m => m.Target == ModifierTarget.Of(BodyNumber.Carry) && m.Op == ModifierOp.Scale).Sum(m => m.Amount),
            mine.Where(m => m.Target == ModifierTarget.Of(StatsEnumerated.Strength) && m.Op == ModifierOp.Add).Sum(m => m.Amount));
    }

    static float Athletics(World world, CharacterId who) => world.Modifiers.ForCharacter(who).All
        .Where(m => m.Key == ExoskeletonSystem.Key && m.Target == ModifierTarget.Of(StatsEnumerated.Athletics) && m.Op == ModifierOp.Add).Sum(m => m.Amount);

    [Theory]
    [InlineData(5, 2)]
    [InlineData(20, 4)]
    [InlineData(40, 6)]
    [InlineData(60, 8)]
    [InlineData(80, 10)]
    [InlineData(95, 12)]
    public void A_worn_suit_adds_a_fifth_to_carrying_and_two_strength_per_level_of_quality(int level, int strength)
    {
        var (world, who, items) = Scene(new RoboticsSettings(), player: true, Suit(level));
        using var running = world;
        Run(world);
        Assert.Equal((0.2f, (float)strength), Bonus(world, who));

        items.Items[0].Section = "main"; // taken off
        Run(world);
        Assert.Equal((0f, 0f), Bonus(world, who));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.3f)]
    public void The_boost_makes_up_for_the_load(float load)
    {
        var race = new RaceData { StringId = "17-gamedata.base", Name = "Greenlander", SpeedMinSkill = 80, SpeedMaxSkill = 160 };
        var stats = new CharacterStats();
        float scale = 1 + RocketPackSystem.ScaleFor(race, stats, load), unloaded = Speed.RunValue(race, stats) - Speed.Minimum;
        var boosted = race with { SpeedMinSkill = race.SpeedMinSkill * scale, SpeedMaxSkill = race.SpeedMaxSkill * scale };

        Assert.Equal(unloaded * (1 + RocketPackSystem.BoostSpeed), (Speed.RunValue(boosted, stats) - Speed.Minimum) * load, 2f);
    }

    [Fact]
    public void A_worn_rocket_pack_boosts_running_for_ten_seconds_when_its_wearer_first_runs_in_each_fight()
    {
        var pack = new ItemInstance { Record = RocketArmour.PackId, Type = FcsRecordType.Container, Section = "backpack_attach" };
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var system = new RocketPackSystem();
        var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true)), system]);
        using var running = world;
        var cold = new CharacterCold
        {
            Name = "Beep",
            Race = new RaceData { StringId = "17-gamedata.base", Name = "Greenlander" },
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Inventory = new Inventory(),
        };
        cold.Inventory.Items.Add(pack);
        var who = world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);
        float Speed() => world.Modifiers.ForCharacter(who).All
            .Where(m => m.Key == RocketPackSystem.Key && m.Target == ModifierTarget.Of(BodyNumber.RunSpeed) && m.Op == ModifierOp.Scale).Sum(m => m.Amount);
        void Seconds(float s) { for (int k = 0; k < s / world.TickSeconds; k++) world.RunTick(); }

        Seconds(3);
        Assert.Equal(0f, Speed());
        cold.InCombat = true;
        Seconds(1);
        Assert.Equal(0f, Speed()); // toe to toe: kept for a chase
        float boost = RocketPackSystem.ScaleFor(cold.Race!, cold.Stats, 1);
        cold.CombatRunning = true;
        Seconds(1);
        Assert.Equal(boost, Speed());
        Seconds(10);
        Assert.Equal(0f, Speed()); // spent for this fight

        cold.InCombat = false;
        Seconds(1);
        cold.InCombat = true; // the next fight
        Seconds(1);
        Assert.Equal(boost, Speed());

        pack.Section = "main"; // taken off
        Seconds(3);
        Assert.Equal(0f, Speed());
    }

    [Fact]
    public void The_rocket_pack_goes_in_the_backpack_slot_and_the_cuirass_is_a_suit()
    {
        var db = Loaded(false);
        Assert.Equal((int)Meitou.Data.Characters.AttachSlot.Backpack, db.Find(RocketArmour.PackId)!.GetInt("slot"));
        Assert.Equal(1.1f, db.Find(RocketArmour.PackId)!.GetFloat("athletics mult", 1));
        var (world, who, _) = Scene(new RoboticsSettings(), player: false, Suit(Standard, RocketArmour.CuirassId, "armour"));
        using var running = world;
        Run(world);
        Assert.Equal((0.2f, 16f), Bonus(world, who)); // 6 for its quality and 10 of its own
        Assert.Equal(10f, Athletics(world, who));
    }

    [Fact]
    public void Another_suit_in_place_of_the_rocket_cuirass_keeps_none_of_its_ten()
    {
        var (world, who, items) = Scene(new RoboticsSettings(), player: false, Suit(Standard, RocketArmour.CuirassId, "armour"), Suit(Standard));
        using var running = world;
        Run(world);
        Assert.Equal(10f, Athletics(world, who));

        items.Items[0].Section = "main";
        Run(world);
        Assert.Equal((0.2f, 6f), Bonus(world, who));
        Assert.Equal(0f, Athletics(world, who));
    }

    [Fact]
    public void The_best_of_two_suits_counts_the_originals_copy_included_and_the_switch_turns_it_off()
    {
        var settings = new RoboticsSettings();
        var (world, who, _) = Scene(settings, player: false, Suit(Standard), Suit(Masterwork, "20-Vanilla_robotics_expansion.mod", "shirt"));
        using var running = world;
        Run(world);
        Assert.Equal((0.2f, 12f), Bonus(world, who));

        settings.WorkingExoskeletons = false;
        Run(world);
        Assert.Equal((0f, 0f), Bonus(world, who));
    }

    [Fact]
    public void With_power_cores_on_the_players_suit_needs_a_charged_core_and_an_empty_one_stays()
    {
        var (world, who, items) = Scene(new RoboticsSettings { PowerCores = true }, player: true, Suit(Standard), Core(0.001f));
        using var running = world;
        Run(world, 1);
        Assert.Equal((0.2f, 6f), Bonus(world, who));
        Run(world);
        Assert.Equal((0f, 0f), Bonus(world, who));
        Assert.Equal(0, Assert.Single(items.Items, i => i.Type == FcsRecordType.Item).Charges);

        items.Items.Add(Core());
        Run(world);
        Assert.Equal((0.2f, 6f), Bonus(world, who));
    }

    [Fact]
    public void Other_peoples_suits_need_no_core()
    {
        var (world, who, _) = Scene(new RoboticsSettings { PowerCores = true }, player: false, Suit(Standard));
        using var running = world;
        Run(world);
        Assert.Equal((0.2f, 6f), Bonus(world, who));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 5)]
    [InlineData(2, 5)]
    [InlineData(3, 6)]
    [InlineData(4, 7)]
    [InlineData(5, 8)]
    public void A_core_lasts_five_days_and_a_day_more_for_each_grade_above_standard(int grade, int days)
    {
        var bag = new Inventory();
        bag.Items.Add(Core());
        int hours = 0;
        while (ExoskeletonSystem.Drain(bag, grade, 1)) hours++;
        Assert.InRange(hours, days * 24, days * 24 + 1); // rounding may leave a sliver
    }

    [Fact]
    public void The_partly_used_core_goes_first()
    {
        var bag = new Inventory();
        bag.Items.AddRange([Core(0), Core(), Core(50)]);
        Assert.True(ExoskeletonSystem.Drain(bag, 2, 12));
        Assert.Equal([0f, 100f, 40f], bag.Items.Select(i => i.Charges));
    }

    [Fact]
    public void Cores_are_found_and_sold_only_with_the_setting_but_always_exist()
    {
        string core = RoboticsData.IdOf(UpgradeData.PowerCore);
        var on = Loaded(powerCores: true);
        foreach (var (list, weight) in UpgradeData.Stock)
            Assert.Equal(weight, Assert.Single(on.Find(list)!.GetReferences("items"), r => r.TargetStringId == core).Values.Value0);
        float mult = PriceConstants.FromDatabase(on).TradePriceMult;
        Assert.InRange((int)(on.Find(core)!.GetInt("value") * mult), UpgradeData.PowerCorePrice, UpgradeData.PowerCorePrice + 1);
        Assert.Equal(FcsRecordType.MaterialSpecsClothing, on.Find(Assert.Single(on.Find(core)!.GetReferences("material")).TargetStringId)!.Type);

        var off = Loaded(powerCores: false);
        Assert.NotNull(off.Find(core));
        foreach (var (list, _) in UpgradeData.Stock) Assert.DoesNotContain(off.Find(list)!.GetReferences("items"), r => r.TargetStringId == core);
        Assert.True(RoboticsSettings.PowerCoresOn(new Dictionary<string, string> { [nameof(RoboticsSettings.PowerCores)] = "True" }));
        Assert.False(RoboticsSettings.PowerCoresOn(null));
    }

    [Fact]
    public void The_cores_files_ship_in_items()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "items"))) dir = dir.Parent;
        var db = Loaded(powerCores: false);
        var core = db.Find(RoboticsData.IdOf(UpgradeData.PowerCore))!;
        var material = db.Find(core.GetReferences("material")[0].TargetStringId)!;
        foreach (string path in new[] { core.GetPath("mesh"), core.GetPath("icon"), material.GetPath("texture map"), material.GetPath("normal map") })
            Assert.True(File.Exists(Path.Combine(dir!.FullName, path[@".\mods\".Length..].Replace('\\', Path.DirectorySeparatorChar))), path);
    }

    [Fact]
    public void The_eye_hands_and_boots_leave_the_belt_whichever_copy_is_used()
    {
        var ours = Loaded(powerCores: false);
        Assert.Equal(EquipmentSlots.Neck, ours.Find(RoboticsData.IdOf(25))!.GetInt("slot"));
        Assert.Equal(EquipmentSlots.Hands, ours.Find(RoboticsData.IdOf(24))!.GetInt("slot"));
        Assert.Equal(EquipmentSlots.Boots, ours.Find(RoboticsData.IdOf(13))!.GetInt("slot"));
        Assert.Equal(14, ours.Find(RoboticsData.IdOf(10))!.GetInt("slot"));

        var theirs = Loaded(powerCores: false, Rec("25-Vanilla_robotics_expansion.mod", FcsRecordType.Armour, "Robotic eye"));
        Assert.Equal(EquipmentSlots.Neck, theirs.Find("25-Vanilla_robotics_expansion.mod")!.GetInt("slot"));
        Assert.Null(theirs.Find(RoboticsData.IdOf(25)));
    }

    [Fact]
    public void The_neck_slot_is_left_to_a_mod_that_has_one()
    {
        Assert.True(EquipmentSlots.NeedsNeck(["gamedata.base", "Other.mod"], ["Other"], null));
        Assert.False(EquipmentSlots.NeedsNeck(["gamedata.base"], [], "nue.neck"));
        Assert.False(EquipmentSlots.NeedsNeck(["LivingWasteland.mod"], ["LivingWastelandMeitou"], null));
        Assert.True(EquipmentSlots.NeedsNeck(["LivingWasteland.mod"], ["Other"], null)); // its code was refused: only its data is there
        Assert.False(EquipmentSlots.NeedsNeck([@"C:\mods\ExtraInventorySections\ExtraInventorySections.mod"], [], null));
    }

    [Fact]
    public void The_crab_raider_cuirass_worn_as_body_armour_is_a_suit()
    {
        var (world, who, items) = Scene(new RoboticsSettings(), player: true, Suit(Standard, CrabArmour.ChestId, "armour"));
        using var running = world;
        Run(world);
        Assert.Equal((0.2f, 6f), Bonus(world, who));
    }

    /// <summary>
    /// A heavy stagger with extra stun, on <paramref name="who"/>, through <see cref="CrabBracing"/>: the reaction and the stun it leaves.
    /// </summary>
    static (BlowReactionKind Reaction, float Stun) Hit(RoboticsSettings settings, World world, CharacterId who)
    {
        var bracing = new CrabBracing(settings);
        var hit = new PendingHit { Victim = who, Packet = new DamagePacket(10, 10, 0, 30, 1, 0) };
        bracing.HitLanding(world, ref hit);
        var ask = new BlowReactionAsk(world.Tick, CombatHitSource.Melee, default, who, 1, 0, default, 50, 20, BlowReactionKind.Heavy);
        return (bracing.Reaction(world, ask), hit.Packet.Stun);
    }

    [Fact]
    public void A_working_crab_raider_cuirass_keeps_its_wearer_from_staggering_and_stun()
    {
        var settings = new RoboticsSettings { PowerCores = true };
        var (world, who, items) = Scene(settings, player: true, Suit(Standard, CrabArmour.ChestId, "armour"), Core());
        using var running = world;
        Assert.Equal((BlowReactionKind.None, 0f), Hit(settings, world, who));

        items.Items.RemoveAt(1); // no charged core
        Assert.Equal((BlowReactionKind.Heavy, 30f), Hit(settings, world, who));

        settings.PowerCores = false;
        Assert.Equal((BlowReactionKind.None, 0f), Hit(settings, world, who));

        items.Items[0].Section = "main"; // carried, not worn
        Assert.Equal((BlowReactionKind.Heavy, 30f), Hit(settings, world, who));
    }
}
