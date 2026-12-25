using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Gameplay.Economy;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Limb chips (docs/limb-chips.md), on synthetic data and worlds.
/// </summary>
[Collection("limb records")] // both teach LimbChips their own limbs
public sealed class LimbChipTests
{
    const string LeftArm = "left-arm.mod", RightArm = "right-arm.mod", LeftLeg = "left-leg.mod", RightLeg = "right-leg.mod";

    /// <summary>
    /// A dodge and a block of the loaded game.
    /// </summary>
    const string Dodge = "1-dodge.mod", Block = "2-block.mod";

    /// <summary>
    /// The game's skill chip for Katanas.
    /// </summary>
    const string Katanas = "s:katana";

    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    static FcsRecord LimbRecord(string id, int slot)
    {
        var record = Rec(id, FcsRecordType.LimbReplacement, id);
        record.Ints["slot"] = LimbReplacement.FirstSlot + slot;
        record.Floats["HP"] = 100;
        return record;
    }

    /// <summary>
    /// Three limbs, the vendor lists and the game's limb bench, with the mod's whole data phase applied.
    /// </summary>
    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        file.Records.AddRange([LimbRecord(LeftArm, 0), LimbRecord(RightArm, 1), LimbRecord(LeftLeg, 2), LimbRecord(RightLeg, 3)]);
        var dodge = Rec(Dodge, FcsRecordType.CombatTechnique, "Dodge back");
        dodge.Bools["is dodge"] = dodge.Bools["unarmed"] = true;
        dodge.Floats["anim speed mult"] = 1.1f;
        dodge.Strings["anim name"] = "dodgeback";
        var block = Rec(Block, FcsRecordType.CombatTechnique, "Block");
        block.Bools["is block"] = true;
        file.Records.AddRange([dodge, block]);
        foreach (string list in ChipData.Stock.Select(s => s.List)) file.Records.Add(Rec(list, FcsRecordType.VendorList, list));
        file.Records.Add(Rec(ChipData.Benches[0], FcsRecordType.BuildingFunctionality, "robot limb smith"));
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var (ours, _) = RoboticsData.Build(db, RoboticsMod.Catalogue(), _ => false);
        UpgradeData.AddTo(ours, db, powerCores: false);
        Assert.Equal(ours.Records.Count, ours.Records.Select(r => r.StringId).Distinct().Count());
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    public LimbChipTests() => LimbChips.Learn(Loaded());

    static ItemInstance Limb(string record, params string[] chips)
    {
        var limb = new ItemInstance { Record = record, Name = record, Type = FcsRecordType.LimbReplacement, Level = 40 };
        foreach (string chip in chips) Assert.True(LimbChips.Install(limb, chip));
        return limb;
    }

    static ItemInstance Chip(string code) =>
        new() { Record = RoboticsData.IdOf(ChipData.Plain.Single(c => c.Code == code).Number), Type = FcsRecordType.Item };

    /// <summary>
    /// A world with the system and one unarmed character with <paramref name="limbs"/> fitted.
    /// </summary>
    sealed class Scene : IDisposable
    {
        public Scene(RoboticsSettings settings, params ItemInstance[] limbs)
        {
            System = new LimbChipSystem(settings);
            var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
            var db = Loaded();
            Combat = new CombatSystem(db.OfType(FcsRecordType.CombatTechnique).Select(CombatTechnique.From), CombatConstants.BaseGame, GameConstants.Default,
                BodyOptions.Default, new AnimationLengths());
            World = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
                [new MovementSystem(new PathService(ground, true)), System, Work, Combat]);
            World.Player.Faction = 0;
            Medical = new MedicalState([Part(BodyPartType.Arm, BodySide.Left), Part(BodyPartType.Arm, BodySide.Right), Part(BodyPartType.Leg, BodySide.Left),
                Part(BodyPartType.Leg, BodySide.Right)]);
            foreach (var limb in limbs) Assert.True(Medical.FitReplacement(LimbReplacement.From(db.Find(limb.Record)!), limb));
            Cold = new CharacterCold
            {
                Name = "Beep",
                IsPlayer = true,
                Race = new RaceData { StringId = "17-gamedata.base", Name = "Greenlander" },
                Medical = Medical,
                Stats = new CharacterStats(),
                Inventory = new Inventory(),
                Fighter = new Fighter(null),
            };
            Who = World.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, Cold, World.Tick);
        }

        public LimbChipSystem System { get; }

        public CombatSystem Combat { get; }

        public ChipWork Work { get; } = new();

        public World World { get; }

        public MedicalState Medical { get; }

        public CharacterCold Cold { get; }

        public CharacterId Who { get; }

        /// <summary>
        /// Runs the world for <paramref name="seconds"/>.
        /// </summary>
        public void Wait(double seconds)
        {
            for (double left = seconds; left > 0; left -= World.TickSeconds) World.RunTick();
        }

        public void Run()
        {
            for (int k = 0; k < 2 * LimbChipSystem.Interval; k++) World.RunTick();
        }

        /// <summary>
        /// The points the skill chips give in <paramref name="stat"/>.
        /// </summary>
        public float Points(StatsEnumerated stat) => World.Modifiers.ForCharacter(Who).All
            .Where(m => m.Key == LimbChipSystem.Key && m.Target == ModifierTarget.Of(stat) && m.Op == ModifierOp.Add).Sum(m => m.Amount);

        /// <summary>
        /// The speed of the technique the character defends with when the game picked <paramref name="technique"/>.
        /// </summary>
        public float Defence(string technique)
        {
            int at = Combat.Techniques.ToList().FindIndex(t => t.StringId == technique);
            return Combat.Techniques[System.Defence(World, new DefenceChoiceAsk(World.Tick, Who, CharacterId.None, 1, 1, 0, false, 0, 50, at))].AnimSpeedMult;
        }

        /// <summary>
        /// The stun a blow of the character lands with, from none.
        /// </summary>
        public float Stun(CombatHitSource source = CombatHitSource.Melee)
        {
            var hit = new PendingHit { Source = source, Attacker = Who, Packet = new DamagePacket(0, 10, 0, 0, 1, 0) };
            System.HitLanding(World, ref hit);
            Assert.Equal(10, hit.Packet.Blunt);
            return hit.Packet.Stun;
        }

        public float Rate(CombatSpeedKind kind) => System.Rate(World, new CombatSpeedAsk(World.Tick, Who, kind, 1));

        public float Max(int part) => System.Max(World, new PartMaxAsk(World.Tick, Who, part, "", 100));

        public void Dispose() => World.Dispose();

        static HealthPart Part(BodyPartType type, BodySide side) =>
            new(new BodyPartTemplate { StringId = $"{type}-{side}", Type = type, CollapsePart = side == BodySide.Left ? 4 : 2 }, 10, 100) { Flesh = 100 };
    }

    [Fact]
    public void A_limb_takes_two_different_chips_and_a_Shock_Palm_fits_no_leg()
    {
        var arm = Limb(LeftArm, LimbChips.ShockPalm);
        Assert.False(LimbChips.Install(arm, LimbChips.ShockPalm));
        Assert.True(LimbChips.Install(arm, Katanas));
        Assert.False(LimbChips.Install(arm, LimbChips.Frame));
        Assert.Equal([LimbChips.ShockPalm, Katanas], LimbChips.Of(arm));
        Assert.Equal([LimbChips.ShockPalm, Katanas], LimbChips.Of(arm.Copy()));

        var leg = Limb(LeftLeg);
        Assert.False(LimbChips.Install(leg, LimbChips.ShockPalm));
        Assert.True(LimbChips.Fits(leg, LimbChips.Overclock));
        Assert.True(LimbChips.Install(leg, LimbChips.Frame));
        Assert.False(LimbChips.Fits(new ItemInstance { Record = "sword" }, LimbChips.Frame));
    }

    [Fact]
    public void There_is_a_named_chip_for_every_skill()
    {
        var chips = LimbChips.SkillChips();
        Assert.Equal(StatsInfo.RecordStats.Count, chips.Distinct().Count());
        Assert.All(StatsInfo.RecordStats, stat => Assert.Single(chips, c => LimbChips.SkillOf(c) == ModifierTarget.Of(stat)));
        Assert.Equal(chips.Count, chips.Select(LimbChips.NameOf).Distinct().Count());
        Assert.DoesNotContain("Unknown skill", chips.Select(LimbChips.NameOf));
        Assert.Null(LimbChips.SkillOf("m:gone.skill"));
    }

    [Fact]
    public void Shock_palms_stun_with_fists_and_light_the_arm()
    {
        using var scene = new Scene(new RoboticsSettings(), Limb(LeftArm, LimbChips.ShockPalm), Limb(RightArm));
        scene.Run();
        Assert.Equal(15, scene.Stun());
        Assert.Equal(0, scene.Stun(CombatHitSource.Projectile));
        Assert.Equal([(scene.Who, 0)], scene.System.Shocked.All);
        Assert.Same(scene.System.Shocked, scene.System.Publish(scene.World));

        Assert.NotNull(scene.Medical.RemoveReplacement(0));
        scene.Run();
        Assert.Equal(0, scene.Stun());
        Assert.Empty(scene.System.Shocked.All);
        Assert.Null(scene.System.Publish(scene.World));
    }

    [Fact]
    public void Overclocks_speed_attacks_alone_and_a_frame_strengthens_its_own_limb()
    {
        using var scene = new Scene(new RoboticsSettings(), Limb(LeftArm, LimbChips.Overclock), Limb(RightArm, LimbChips.Overclock, LimbChips.Frame));
        scene.Run();
        Assert.Equal(1 + 2 * 0.15f, scene.Rate(CombatSpeedKind.Attack), 4);
        Assert.Equal(1, scene.Rate(CombatSpeedKind.Block));
        Assert.Equal(100, scene.Max(0));
        Assert.Equal(125, scene.Max(1));
        Assert.Equal(1.1f, scene.Defence(Dodge), 4); // arms do not dodge
    }

    [Fact]
    public void Overclocks_in_legs_speed_dodges_alone_by_as_much_as_attacks_in_arms()
    {
        using var scene = new Scene(new RoboticsSettings(), Limb(LeftLeg, LimbChips.Overclock), Limb(RightLeg, "overclock#5"));
        Assert.Equal(1.1f, scene.Defence(Dodge), 4); // not looked at yet
        scene.Run();
        Assert.Equal(1.1f * 1.45f, scene.Defence(Dodge), 4);
        Assert.Equal(1, scene.Defence(Block));
        Assert.Equal(1, scene.Rate(CombatSpeedKind.Attack));
        Assert.All(scene.Combat.Techniques.Where(t => t.StringId is not (Dodge or Block)), t => Assert.True(t is { Disabled: true, IsDodge: true }));
        Assert.Equal(11, scene.Combat.Techniques.Count - 2);
        Assert.Equal("Overclock +15% dodge speed", Assert.Single(ChipInstall.Lines(LeftLeg, LimbChips.Overclock)).Value);
        Assert.Equal("Overclock +15% attack speed", Assert.Single(ChipInstall.Lines(LeftArm, LimbChips.Overclock)).Value);
        Assert.Equal("+15% attack (arm) or dodge (leg) speed", ChipInstall.ChipLines(LimbChips.Overclock).Last().Value);
    }

    [Theory]
    [InlineData(40, 30, true)]
    [InlineData(32, 30, false)]
    public void A_faster_dodge_must_outlast_the_blow(float ticks, float left, bool evades) => Assert.Equal(evades, FastDodges.Evades(ticks, left));

    [Fact]
    public void A_skill_chip_adds_twenty_points_once_and_takes_them_back()
    {
        using var scene = new Scene(new RoboticsSettings(), Limb(LeftArm, Katanas), Limb(RightArm, Katanas, "m:gone.skill"));
        scene.Run();
        Assert.Equal(20, scene.Points(StatsEnumerated.Katanas));
        scene.Medical.RemoveReplacement(0);
        scene.Run();
        Assert.Equal(20, scene.Points(StatsEnumerated.Katanas));
        scene.Medical.RemoveReplacement(1);
        scene.Run();
        Assert.Equal(0, scene.Points(StatsEnumerated.Katanas));
    }

    [Fact]
    public void With_power_cores_on_shock_and_overclock_each_drain_and_the_others_do_not()
    {
        using var scene = new Scene(new RoboticsSettings { PowerCores = true }, Limb(LeftArm, LimbChips.ShockPalm, LimbChips.Overclock),
            Limb(LeftLeg, LimbChips.Frame, Katanas));
        scene.Run();
        Assert.Equal(0, scene.Stun());
        Assert.Equal(1, scene.Rate(CombatSpeedKind.Attack));
        Assert.Equal(125, scene.Max(2));
        Assert.Equal(20, scene.Points(StatsEnumerated.Katanas));

        var core = new ItemInstance
        {
            Record = RoboticsData.IdOf(UpgradeData.PowerCore), Type = FcsRecordType.Item, Charges = UpgradeData.FullCharge, MaxCharges = UpgradeData.FullCharge,
        };
        scene.Cold.Inventory!.Items.Add(core);
        scene.Run();
        Assert.Equal(15, scene.Stun());
        Assert.True(scene.Rate(CombatSpeedKind.Attack) > 1);
        double look = LimbChipSystem.Interval * scene.World.TickSeconds / World.SecondsPerGameHour * UpgradeData.FullCharge / (ExoskeletonSystem.BaseDays * 24);
        Assert.Equal(UpgradeData.FullCharge - 2 * 2 * look, core.Charges, 3);
    }

    [Fact]
    public void A_save_brings_back_the_chips_of_fitted_limbs_even_one_installed_since_the_last_look()
    {
        var first = Limb(LeftArm, LimbChips.ShockPalm);
        var second = Limb(RightArm);
        using var scene = new Scene(new RoboticsSettings(), first, second);
        scene.Run();
        LimbChips.Install(second, LimbChips.Overclock);
        using var save = new MemoryStream();
        scene.System.Write(save);

        // The game loads the limbs without their tags.
        first.SetTag(RoboticsMod.Id, "");
        second.SetTag(RoboticsMod.Id, "");
        save.Position = 0;
        var fitted = new FittedChips();
        fitted.Read(save);
        fitted.Look(scene.World, scene.Who, scene.Cold, scene.Medical);
        Assert.Equal([LimbChips.ShockPalm], LimbChips.Of(first));
        Assert.Equal([LimbChips.Overclock], LimbChips.Of(second));

        // Only once: a limb without chips fitted later stays without.
        first.SetTag(RoboticsMod.Id, "");
        fitted.Look(scene.World, scene.Who, scene.Cold, scene.Medical);
        Assert.Empty(LimbChips.Of(first));
    }

    [Fact]
    public void A_right_click_installs_the_chip_in_the_only_limb_that_takes_it()
    {
        var fitted = Limb(LeftArm);
        using var scene = new Scene(new RoboticsSettings(), fitted, Limb(LeftLeg));
        var bag = scene.Cold.Inventory!;
        var chips = new[] { Chip(LimbChips.ShockPalm), Chip(LimbChips.ShockPalm) };
        bag.Items.AddRange(chips);
        var install = new ChipInstall(scene.Work);
        foreach (var chip in chips)
        {
            Assert.True(install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.ShockPalm));
            scene.Wait(ChipWork.Seconds + 1);
        }

        Assert.Equal([LimbChips.ShockPalm], LimbChips.Of(fitted));
        Assert.Equal([chips[1]], bag.Items); // the second fits nowhere and is kept
        Assert.Null(install.Choice.OpenFor(0, 0));
    }

    [Fact]
    public void With_more_limbs_the_player_is_asked_and_the_chosen_one_gets_the_chip()
    {
        var left = Limb(LeftArm, LimbChips.Overclock);
        var right = Limb(RightArm);
        using var scene = new Scene(new RoboticsSettings(), left, right, Limb(LeftLeg));
        var bag = scene.Cold.Inventory!;
        var spare = Limb(RightArm);
        var chip = Chip(LimbChips.ShockPalm);
        bag.Items.AddRange([spare, Limb(RightArm), chip]);
        var install = new ChipInstall(scene.Work);
        Assert.True(install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.ShockPalm));

        var question = install.Choice.OpenFor(0, 0)!;
        Assert.Equal([$"Right arm: {RightArm} (no chips)", $"Left arm: {LeftArm} (Overclock)", $"Carried: {RightArm} (no chips)"], question.Lines);
        Assert.Contains(chip, bag.Items);

        install.Choice.Inputs(scene.World, [new ChooseLimbCommand(question.Number - 1, 0) { Tick = 0 }, new ChooseLimbCommand(question.Number, 1) { Tick = 0 }]);
        scene.Wait(ChipWork.Seconds + 1);
        Assert.Equal([LimbChips.Overclock, LimbChips.ShockPalm], LimbChips.Of(left));
        Assert.Empty(LimbChips.Of(right));
        Assert.DoesNotContain(chip, bag.Items);
        Assert.Null(install.Choice.OpenFor(0, 0));
    }

    [Fact]
    public void A_joined_clans_chip_question_goes_to_the_clan_and_only_the_clan_answers_it()
    {
        var left = Limb(LeftArm);
        var right = Limb(RightArm);
        using var scene = new Scene(new RoboticsSettings(), left, right);
        const int clan = 5;
        int seat = TestClans.Add(scene.World, clan);
        scene.Cold.Faction = clan;
        var bag = scene.Cold.Inventory!;
        var chip = Chip(LimbChips.ShockPalm);
        bag.Items.Add(chip);
        var install = new ChipInstall(scene.Work);
        Assert.True(install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.ShockPalm));

        Assert.Null(install.Choice.OpenFor(0, 0)); // not on the host's screen
        var question = install.Choice.OpenFor(seat, clan)!;
        Assert.Equal(clan, question.Faction);
        Assert.Same(question, Assert.IsType<LimbChoice.Questions>(install.Choice.Publish(scene.World)).For(seat, clan));

        install.Choice.Inputs(scene.World, [new ChooseLimbCommand(question.Number, 0) { Tick = 0, Seat = 0 }]);
        Assert.NotNull(install.Choice.OpenFor(seat, clan));
        install.Choice.Inputs(scene.World, [new ChooseLimbCommand(question.Number, 0) { Tick = 0, Seat = seat }]);
        scene.Wait(ChipWork.Seconds + 1);
        Assert.Equal([LimbChips.ShockPalm], LimbChips.Of(right));
        Assert.Null(install.Choice.OpenFor(seat, clan));
    }

    [Fact]
    public void A_chip_or_limb_gone_before_the_answer_changes_nothing()
    {
        var left = Limb(LeftArm);
        var right = Limb(RightArm);
        using var scene = new Scene(new RoboticsSettings(), left, right);
        var bag = scene.Cold.Inventory!;
        var chip = Chip(LimbChips.ShockPalm);
        bag.Items.Add(chip);
        var install = new ChipInstall(scene.Work);
        install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.ShockPalm);
        scene.Medical.RemoveReplacement(1);
        install.Choice.Inputs(scene.World, [new ChooseLimbCommand(install.Choice.OpenFor(0, 0)!.Number, 0) { Tick = 0 }]);
        scene.Wait(ChipWork.Seconds + 1);
        Assert.Contains(chip, bag.Items);
        Assert.Empty(LimbChips.Of(right));

        bag.Items.Add(Limb(RightArm));
        install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.ShockPalm);
        bag.Items.Remove(chip);
        install.Choice.Inputs(scene.World, [new ChooseLimbCommand(install.Choice.OpenFor(0, 0)!.Number, 0) { Tick = 0 }]);
        scene.Wait(ChipWork.Seconds + 1);
        Assert.Empty(LimbChips.Of(left));
    }

    [Fact]
    public void Installing_takes_ten_seconds_of_first_aid_and_repairs_the_limb()
    {
        var arm = Limb(LeftArm);
        using var scene = new Scene(new RoboticsSettings(), arm);
        var bag = scene.Cold.Inventory!;
        var chip = Chip(LimbChips.Frame);
        bag.Items.Add(chip);
        scene.Run();
        var part = scene.Medical.LimbPart(0)!;
        (part.Wear, part.Flesh, part.Stun) = (5, 10, 3);
        float whole = part.MaxHp + 5;
        new ChipInstall(scene.Work).Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.Frame);

        scene.Wait(ChipWork.Seconds - 1);
        Assert.Empty(LimbChips.Of(arm));
        Assert.Contains(chip, bag.Items);
        Assert.Equal("medic", scene.Cold.ModClip?.Name);
        Assert.InRange(scene.Cold.ModTaskBar!.Value.Progress, 0.8f, 0.95f);

        scene.Wait(1.5);
        Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
        Assert.Empty(bag.Items);
        Assert.Null(scene.Cold.ModTaskBar);
        Assert.Empty(scene.Cold.OrderQueue);
        Assert.Equal(whole, part.MaxHp, 2);
        Assert.Equal(part.MaxHp, part.Flesh, 2);
        Assert.Equal((0, 0), (part.Wear, part.Stun));
    }

    [Fact]
    public void Another_order_calls_the_work_off_and_the_chip_is_kept()
    {
        var arm = Limb(LeftArm);
        using var scene = new Scene(new RoboticsSettings(), arm);
        var bag = scene.Cold.Inventory!;
        var chip = Chip(LimbChips.Frame);
        bag.Items.Add(chip);
        var install = new ChipInstall(scene.Work);
        install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.Frame);
        scene.Wait(ChipWork.Seconds / 2);
        scene.Cold.OrderQueue.Clear(); // as any new order does
        scene.Wait(ChipWork.Seconds);
        Assert.Empty(LimbChips.Of(arm));
        Assert.Contains(chip, bag.Items);
        Assert.Null(scene.Cold.ModTaskBar);

        install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.Frame); // starts from nothing
        scene.Wait(ChipWork.Seconds - 1);
        Assert.Empty(LimbChips.Of(arm));
        scene.Wait(1.5);
        Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
    }

    [Fact]
    public void Two_chips_are_installed_one_after_the_other_and_a_carried_limb_is_repaired()
    {
        var arm = Limb(LeftArm);
        using var scene = new Scene(new RoboticsSettings());
        var bag = scene.Cold.Inventory!;
        (arm.LimbDamage, arm.LimbWear, arm.LimbStun) = (20, 10, 5);
        scene.Cold.SquadId = 0; // only a squad member takes the next order of its queue
        var chips = new[] { Chip(LimbChips.Frame), Chip(LimbChips.Overclock) };
        bag.Items.AddRange([arm, .. chips]);
        var install = new ChipInstall(scene.Work);
        foreach (var chip in chips) install.Use(new ItemUse(scene.World, scene.Who, chip, bag), LimbChips.CodeOf(chip)!);

        scene.Wait(ChipWork.Seconds + 1);
        Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
        Assert.Equal((0, 0, 0), (arm.LimbDamage, arm.LimbWear, arm.LimbStun));
        scene.Wait(ChipWork.Seconds + 2);
        Assert.Equal([LimbChips.Frame, LimbChips.Overclock], LimbChips.Of(arm));
    }

    [Fact]
    public void The_window_has_a_button_for_each_limb() =>
        Assert.Equal(4, LimbChoice.Layout(4).Widgets.Count(w => w.Type == "Button"));

    [Fact]
    public void A_skill_chip_nobody_rolled_is_read_by_the_first_click_and_installed_by_the_second()
    {
        var fitted = Limb(LeftArm);
        using var scene = new Scene(new RoboticsSettings(), fitted);
        var bag = scene.Cold.Inventory!;
        var chip = new ItemInstance { Record = ChipData.SkillChip, Type = FcsRecordType.Item };
        bag.Items.Add(chip);
        var install = new ChipInstall(scene.Work);
        Assert.True(install.UseChip(new ItemUse(scene.World, scene.Who, chip, bag)));
        string skill = Assert.Single(LimbChips.Of(chip));
        Assert.Empty(LimbChips.Of(fitted));
        Assert.True(install.UseChip(new ItemUse(scene.World, scene.Who, chip, bag)));
        scene.Wait(ChipWork.Seconds + 1);
        Assert.Equal([skill], LimbChips.Of(fitted));
        Assert.Empty(bag.Items);
        Assert.Equal($"{LimbChips.NameOf(skill)} +20", Assert.Single(ChipInstall.Lines(fitted.Record, fitted.TagOf(RoboticsMod.Id))).Value);
    }

    [Fact]
    public void Some_found_limbs_have_chips_more_than_sold_ones_and_every_skill_chip_has_a_skill()
    {
        using var scene = new Scene(new RoboticsSettings());
        (int One, int Two) Count(ItemCreatedKind kind, string record)
        {
            var limbs = Enumerable.Range(0, 4000).Select(_ => Limb(record)).ToList();
            foreach (var limb in limbs) scene.System.Created(scene.World, new ItemCreated(scene.World.Tick, kind, limb, CharacterId.None, -1));
            return (limbs.Count(l => LimbChips.Of(l).Length > 0), limbs.Count(l => LimbChips.Of(l).Length > 1));
        }

        var loot = Count(ItemCreatedKind.Loot, RightArm);
        Assert.InRange(loot.One, 240, 400);
        Assert.InRange(loot.Two, 40, 130);
        Assert.InRange(Count(ItemCreatedKind.ShopStock, LeftLeg).One, 70, 170);
        Assert.Equal((0, 0), Count(ItemCreatedKind.Crafted, RightArm));

        var chips = Enumerable.Range(0, 1000).Select(_ => new ItemInstance { Record = ChipData.SkillChip }).ToList();
        foreach (var chip in chips) scene.System.Created(scene.World, new ItemCreated(scene.World.Tick, ItemCreatedKind.Loot, chip, CharacterId.None, -1));
        Assert.Equal(LimbChips.SkillChips().Order(), chips.Select(c => ChipGrades.KindOf(Assert.Single(LimbChips.Of(c)))).Distinct().Order());
    }

    [Fact]
    public void Chips_are_stocked_researched_and_made_at_the_limb_benches()
    {
        var db = Loaded();
        string[] plain = [.. ChipData.Plain.Select(c => RoboticsData.IdOf(c.Number))];
        foreach (var (list, weight, skill) in ChipData.Stock)
        {
            var items = db.Find(list)!.GetReferences("items");
            foreach (string chip in plain) Assert.Equal(weight, items.FirstOrDefault(r => r.TargetStringId == chip).Values.Value0);
            Assert.Equal(skill, items.FirstOrDefault(r => r.TargetStringId == ChipData.SkillChip).Values.Value0);
        }

        foreach (string bench in ChipData.Benches.Take(2))
            Assert.Equal(plain, db.Find(bench)!.GetReferences("item crafts").Select(r => r.TargetStringId));
        Assert.NotEmpty(db.Find(ChipData.Benches[1])!.GetReferences("robotics crafts"));
        Assert.Equal(plain, db.Find(RoboticsData.IdOf(ChipData.Research))!.GetReferences("enable item").Select(r => r.TargetStringId));

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "items"))) dir = dir.Parent;
        Assert.Equal(20, ChipData.Items.Count);
        foreach (string chip in ChipData.Items.Select(c => c.Id))
        {
            string icon = db.Find(chip)!.GetPath("icon");
            Assert.True(File.Exists(Path.Combine(dir!.FullName, icon[@".\mods\".Length..].Replace('\\', Path.DirectorySeparatorChar))), icon);
        }
    }

    [Theory]
    [InlineData(1, 10, 0.10f, 0.15f, 15, 600)]
    [InlineData(2, 15, 0.15f, 0.25f, 20, 1600)]
    [InlineData(3, 20, 0.20f, 0.35f, 25, 2500)]
    [InlineData(4, 25, 0.25f, 0.45f, 30, 4500)]
    [InlineData(5, 30, 0.30f, 0.55f, 35, 11000)]
    public void Each_grade_has_its_own_numbers_and_price(int grade, float stun, float speed, float health, int points, int price)
    {
        string Graded(string kind) => ChipGrades.Code(kind, grade);
        Assert.Equal(grade, ChipGrades.Of(Graded(LimbChips.Frame)));
        Assert.Equal(LimbChips.Frame, ChipGrades.KindOf(Graded(LimbChips.Frame)));

        using var scene = new Scene(new RoboticsSettings(), Limb(LeftArm, Graded(LimbChips.ShockPalm), Graded(LimbChips.Overclock)),
            Limb(RightArm, Graded(LimbChips.Frame), Graded(Katanas)));
        scene.Run();
        Assert.Equal(stun, scene.Stun(), 3);
        Assert.Equal(1 + speed, scene.Rate(CombatSpeedKind.Attack), 4);
        Assert.Equal(100 * (1 + health), scene.Max(1), 2);
        Assert.Equal(points, scene.Points(StatsEnumerated.Katanas));

        foreach (string kind in new[] { LimbChips.ShockPalm, LimbChips.Overclock, LimbChips.Frame, Katanas })
        {
            var chip = Chip(LimbChips.Frame);
            LimbChips.Become(chip, Graded(kind), 1);
            Assert.Equal(Graded(kind), LimbChips.CodeOf(chip));
            var db = Loaded();
            var record = db.Find(chip.Record)!;
            Assert.Equal(record.Name, chip.Name);
            Assert.InRange((int)(record.GetInt("value") * PriceConstants.FromDatabase(db).TradePriceMult), price, price + 1);
        }
    }

    [Fact]
    public void One_kind_goes_into_a_limb_once_whatever_the_grade_but_may_be_swapped_for_a_better_one()
    {
        var arm = Limb(LeftArm, "frame#1");
        Assert.False(LimbChips.Fits(arm, "frame#5"));
        Assert.True(LimbChips.Fits(arm, "frame#5", without: "frame#1"));
        Assert.Equal("Reinforced Frame (Masterwork)", LimbChips.NameOf("frame#5"));
        Assert.Equal("Reinforced Frame", LimbChips.NameOf("frame"));
        Assert.Equal(["Masterwork", "+55% limb health"], ChipInstall.ChipLines("frame#5").Select(l => l.Value));
        Assert.Equal(["Standard", "+25% limb health"], ChipInstall.ChipLines("frame").Select(l => l.Value));
    }

    [Fact]
    public void Of_two_grades_of_one_skill_the_better_counts()
    {
        using var scene = new Scene(new RoboticsSettings(), Limb(LeftArm, Katanas + "#1"), Limb(RightArm, Katanas + "#5"));
        scene.Run();
        Assert.Equal(35, scene.Points(StatsEnumerated.Katanas));
    }

    [Fact]
    public void Found_chips_roll_their_grade_and_made_ones_follow_the_makers_skill()
    {
        using var scene = new Scene(new RoboticsSettings());
        int[] Grades(ItemCreatedKind kind, int count)
        {
            var chips = Enumerable.Range(0, count).Select(_ => Chip(LimbChips.Frame)).ToList();
            foreach (var chip in chips) scene.System.Created(scene.World, new ItemCreated(scene.World.Tick, kind, chip, scene.Who, -1));
            return [.. chips.Select(c => ChipGrades.Of(LimbChips.CodeOf(c)!))];
        }

        var found = Grades(ItemCreatedKind.Loot, 4000).CountBy(g => g).ToDictionary();
        Assert.InRange(found[1], 1050, 1350);
        Assert.InRange(found[2], 1450, 1750);
        Assert.InRange(found[3], 600, 840);
        Assert.InRange(found[4], 280, 440);
        Assert.InRange(found[5], 80, 160);

        foreach (var (skill, grade) in new[] { (0, 1), (19, 1), (20, 2), (50, 3), (75, 4), (95, 5), (120, 5) }) Assert.Equal(grade, ChipGrades.Made(skill));
        scene.Cold.Stats![StatsEnumerated.Robotics] = 80;
        Assert.Equal([4], Grades(ItemCreatedKind.Crafted, 1));
    }

    [Fact]
    public void Chips_take_four_cells_and_never_stack_even_in_a_backpack_that_stacks_others()
    {
        using var scene = new Scene(new RoboticsSettings());
        var factory = new ItemFactory(Loaded(), GameConstants.Default);
        var bag = new Inventory(8, 8) { StackBonusMult = 5 };
        for (int k = 0; k < 8; k++)
        {
            var chip = factory.Create(RoboticsData.IdOf(4012))!;
            Assert.Equal((2, 2), (chip.Width, chip.Height));
            scene.System.Created(scene.World, new ItemCreated(scene.World.Tick, ItemCreatedKind.Loot, chip, scene.Who, -1));
            Assert.True(bag.Add(chip));
        }

        Assert.Equal(8, bag.Items.Count);
        Assert.All(bag.Items, i => Assert.Equal(1, i.Quantity));
    }

    [Fact]
    public void Chips_of_the_first_graded_version_keep_their_grade()
    {
        Assert.Equal("frame#5", LimbChips.CodeOf(RoboticsData.IdOf(4012), "frame#5"));
        Assert.Equal("frame", LimbChips.CodeOf(RoboticsData.IdOf(4012), ""));
        Assert.Equal("s:katana#4", LimbChips.CodeOf(ChipData.SkillChip, "s:katana#4"));
        Assert.Null(LimbChips.CodeOf(ChipData.SkillChip, ""));
    }
}
