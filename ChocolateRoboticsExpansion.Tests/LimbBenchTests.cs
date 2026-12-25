using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Limb customization at the limb benches (docs/limb-bench.md), on synthetic data and a synthetic world.
/// </summary>
[Collection("limb records")] // both teach LimbChips their own limbs
public sealed class LimbBenchTests : IDisposable
{
    const string Arm = "arm.mod", GameBench = "bench.mod";

    readonly LimbChoice _choice = new();
    readonly LimbConsole _console = new();
    readonly ChipWork _work = new();
    readonly LimbBench _bench;
    readonly World _world;
    readonly CharacterCold _cold;
    readonly CharacterId _who;
    readonly GameDatabase _db;

    public LimbBenchTests()
    {
        _db = Loaded();
        LimbChips.Learn(_db);
        LimbBench.Learn(_db);
        _bench = new LimbBench(_console, _choice, _work, new ItemFactory(_db, GameConstants.Default));
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        _world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground, [new MovementSystem(new PathService(ground, true)), _work]);
        _world.Player.Faction = 0;
        _cold = new CharacterCold
        {
            Name = "Beep", IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats(), Inventory = new Inventory(),
        };
        _who = _world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, _cold, _world.Tick);
        _world.Buildings.Add(new BuildSite { Id = "site", Record = GameBench, Position = new Vector3(1050, 0, 1000), Owner = 0, Materials = [], Complete = true });
        _world.RunTick();
    }

    public void Dispose() => _world.Dispose();

    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        var arm = new FcsRecord { StringId = Arm, Flags = 0x10, RecordType = FcsRecordType.LimbReplacement, Name = "Arm" };
        arm.Ints["slot"] = LimbReplacement.FirstSlot;
        file.Records.Add(arm);
        var bench = new FcsRecord { StringId = GameBench, Flags = 0x10, RecordType = FcsRecordType.Building, Name = "Bench" };
        bench.References["functionality"] = [new FcsReference(ChipData.Benches[0], 0, 0, 0)];
        file.Records.Add(bench);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var ours = new FcsFile();
        UpgradeData.AddTo(ours, db, powerCores: false);
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    ItemInstance CarryArm(params string[] chips)
    {
        var arm = new ItemInstance { Record = Arm, Name = "Arm", Type = FcsRecordType.LimbReplacement };
        foreach (string chip in chips) Assert.True(LimbChips.Install(arm, chip));
        _cold.Inventory!.Items.Add(arm);
        return arm;
    }

    void CarryChip(string code)
    {
        var chip = new ItemFactory(_db, GameConstants.Default).Create(LimbChips.IsSkill(code) ? ChipData.SkillChip
            : RoboticsData.IdOf(ChipData.Plain.Single(c => c.Code == code).Number))!;
        if (LimbChips.IsSkill(code)) chip.SetTag(RoboticsMod.Id, code);
        _cold.Inventory!.Items.Add(chip);
    }

    void Wait(double seconds = ChipWork.Seconds + 1)
    {
        for (double left = seconds; left > 0; left -= _world.TickSeconds) _world.RunTick();
    }

    void Order(string site = "site") => _bench.Inputs(_world, [new CustomizeLimbsCommand([_who], site) { Tick = _world.Tick }]);

    void Click(int row, int slot) => _console.Inputs(_world, [new LimbSlotCommand(_console.OpenFor(0)!.Number, row, slot) { Tick = _world.Tick }]);

    void Pick(string line)
    {
        var question = _choice.OpenFor(0, 0)!;
        _choice.Inputs(_world, [new ChooseLimbCommand(question.Number, question.Lines.ToList().IndexOf(line)) { Tick = _world.Tick }]);
    }

    int Count(string code) => _cold.Inventory!.Items.Count(i => LimbChips.CodeOf(i) == code);

    [Fact]
    public void Every_building_that_works_as_a_limb_bench_is_one()
    {
        Assert.True(LimbBench.IsBench(GameBench));
        Assert.False(LimbBench.IsBench(Arm));
        Assert.False(LimbBench.IsBench(null));
    }

    [Theory]
    [InlineData(0, 0.6)]
    [InlineData(40, 0.2)]
    [InlineData(100, 0.02)]
    public void Robotics_lowers_the_risk(float skill, float risk) => Assert.Equal(risk, LimbBench.BreakChance(skill), 4);

    [Fact]
    public void A_chip_at_hand_goes_into_an_empty_slot()
    {
        var arm = CarryArm(LimbChips.Frame);
        CarryChip(LimbChips.Frame);
        CarryChip(LimbChips.Overclock);
        CarryChip("s:katana");
        Order();
        var row = Assert.Single(_console.OpenFor(0)!.Rows);
        Assert.Equal("Carried: Arm", row.Limb);
        Assert.Equal(["Reinforced Frame"], row.Chips);

        Click(0, 1);
        Assert.Null(_console.OpenFor(0)); // gives way to the choice
        Assert.Equal(["Overclock", "Katanas", "Back"], _choice.OpenFor(0, 0)!.Lines); // no second frame
        Pick("Overclock");
        Assert.Equal(["Reinforced Frame", "Installing..."], Assert.Single(_console.OpenFor(0)!.Rows).Chips);
        Wait();
        Assert.Equal([LimbChips.Frame, LimbChips.Overclock], LimbChips.Of(arm));
        Assert.Equal(0, Count(LimbChips.Overclock));
        Assert.Equal(["Reinforced Frame", "Overclock"], Assert.Single(_console.OpenFor(0)!.Rows).Chips); // and back
    }

    [Fact]
    public void Chips_come_out_whole_or_broken_and_swap()
    {
        int whole = 0, broken = 0;
        for (int k = 0; k < 40; k++)
        {
            _cold.Inventory!.Items.Clear();
            var arm = CarryArm(LimbChips.Frame, "s:katana");
            CarryChip(LimbChips.ShockPalm);
            bool swap = k % 2 == 1;
            Order();
            Click(0, 1);
            Assert.Equal(["Take it out", "Swap for Shock Palm", "Back"], _choice.OpenFor(0, 0)!.Lines);
            Pick(swap ? "Swap for Shock Palm" : "Take it out");
            if (swap)
            {
                Assert.Equal([LimbChips.Frame, "s:katana"], LimbChips.Of(arm)); // the old one stays until the new one is in
                Wait();
            }

            Assert.Equal(swap ? [LimbChips.Frame, LimbChips.ShockPalm] : [LimbChips.Frame], LimbChips.Of(arm));
            Assert.Equal(swap ? 0 : 1, Count(LimbChips.ShockPalm));
            if (Count("s:katana") == 1) whole++;
            else broken++;
            _world.RunTick();
        }

        Assert.InRange(broken, 12, 36); // 60% without skill
        Assert.True(whole > 0);
    }

    [Fact]
    public void Back_changes_nothing()
    {
        var arm = CarryArm(LimbChips.Frame);
        Order();
        Click(0, 0);
        Pick("Back");
        Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
        Assert.NotNull(_console.OpenFor(0));
    }

    [Fact]
    public void Without_a_chip_at_hand_an_empty_slot_stays()
    {
        CarryArm();
        Order();
        long before = _console.OpenFor(0)!.Number;
        Click(0, 0);
        Assert.Null(_choice.OpenFor(0, 0));
        Assert.True(_console.OpenFor(0)!.Number > before); // shown again
    }

    [Fact]
    public void It_needs_a_limb_and_someone_near_at_an_own_bench()
    {
        Order();
        Assert.Null(_console.OpenFor(0));

        CarryArm();
        _world.Buildings.Add(new BuildSite { Id = "far", Record = GameBench, Position = new Vector3(9000, 0, 1000), Owner = 0, Materials = [], Complete = true });
        _world.Buildings.Add(new BuildSite { Id = "bed", Record = "bed.mod", Position = new Vector3(1050, 0, 1000), Owner = 0, Materials = [], Complete = true });
        _world.Buildings.Add(new BuildSite { Id = "shop", Record = GameBench, Position = new Vector3(1050, 0, 1000), Owner = 3, Materials = [], Complete = true });
        foreach (string site in new[] { "far", "bed", "shop" }) Order(site);
        Assert.Null(_console.OpenFor(0));
        Order();
        Assert.NotNull(_console.OpenFor(0));
    }

    [Fact]
    public void A_limb_put_away_before_the_answer_keeps_its_chip()
    {
        var arm = CarryArm(LimbChips.Frame);
        Order();
        Click(0, 0);
        _cold.Inventory!.Items.Remove(arm);
        Pick("Take it out");
        Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
        Assert.Empty(_cold.Inventory.Items);
    }

    [Fact]
    public void A_joined_clan_customizes_limbs_only_at_its_own_bench_and_on_its_own_screen()
    {
        const int clanFaction = 5;
        int seat = TestClans.Add(_world, clanFaction);
        var cold = new CharacterCold
        {
            Name = "Clank", Faction = clanFaction, IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats(), Inventory = new Inventory(),
        };
        var clan = _world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1010) }, cold, _world.Tick);
        var arm = new ItemInstance { Record = Arm, Name = "Arm", Type = FcsRecordType.LimbReplacement };
        Assert.True(LimbChips.Install(arm, LimbChips.Frame));
        cold.Inventory.Items.Add(arm);
        CarryArm();
        _world.Buildings.Add(new BuildSite { Id = "clan", Record = GameBench, Position = new Vector3(1050, 0, 1000), Owner = clanFaction, Materials = [], Complete = true });

        _bench.Inputs(_world, [new CustomizeLimbsCommand([clan], "clan") { Seat = 0, Tick = _world.Tick }]); // the host at the clan's bench
        _bench.Inputs(_world, [new CustomizeLimbsCommand([_who], "site") { Seat = seat, Tick = _world.Tick }]); // the clan at the host's
        _bench.Inputs(_world, [new CustomizeLimbsCommand([_who], "clan") { Seat = seat, Tick = _world.Tick }]); // the host's people at the clan's
        Assert.Null(_console.OpenFor(0));
        Assert.Null(_console.OpenFor(seat));

        _bench.Inputs(_world, [new CustomizeLimbsCommand([clan], "clan") { Seat = seat, Tick = _world.Tick }]);
        var view = _console.OpenFor(seat)!;
        Assert.Equal("Customize Limbs: Clank", view.Title);
        Assert.Null(_console.OpenFor(0)); // not on the host's screen
        Assert.Same(view, Assert.IsType<LimbConsole.Views>(_console.Publish(_world)).For(seat));

        _console.Inputs(_world, [new LimbSlotCommand(view.Number, 0, 0) { Seat = 0, Tick = _world.Tick }]); // the host cannot click it
        Assert.Same(view, _console.OpenFor(seat));
        _console.Inputs(_world, [new LimbSlotCommand(view.Number, 0, 0) { Seat = seat, Tick = _world.Tick }]);
        var question = _choice.OpenFor(seat, clanFaction)!;
        Assert.Equal(seat, question.Seat);
        Assert.Null(_choice.OpenFor(0, 0));

        int takeOut = question.Lines.ToList().IndexOf("Take it out");
        _choice.Inputs(_world, [new ChooseLimbCommand(question.Number, takeOut) { Seat = 0, Tick = _world.Tick }]); // nor answer for it
        Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
        _choice.Inputs(_world, [new ChooseLimbCommand(question.Number, takeOut) { Seat = seat, Tick = _world.Tick }]);
        Assert.Empty(LimbChips.Of(arm));
        Assert.Equal("Customize Limbs: Clank", _console.OpenFor(seat)!.Title); // and back on the clan's screen
    }

    [Fact]
    public void A_window_the_player_closes_is_forgotten()
    {
        CarryArm();
        Order();
        Click(LimbConsole.ClosedRow, 0);
        Assert.Null(_console.OpenFor(0));
        Assert.Null(_console.Publish(_world));
        Assert.Null(_choice.OpenFor(0, 0));
    }

    [Fact]
    public void The_window_holds_up_to_eight_limbs()
    {
        for (int k = 0; k < 12; k++) CarryArm();
        Order();
        Assert.Equal(LimbConsole.MostRows, _console.OpenFor(0)!.Rows.Count);
        for (int rows = 1; rows <= LimbConsole.MostRows; rows++) Assert.NotNull(LimbConsole.Layout(rows, more: rows % 2 == 0));
    }
}
