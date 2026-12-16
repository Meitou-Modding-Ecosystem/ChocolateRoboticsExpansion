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
/// The limb workbench (docs/limb-workbench.md), on synthetic data and a synthetic world.
/// </summary>
[Collection("limb records")] // both teach LimbChips their own limbs
public sealed class LimbWorkbenchTests : IDisposable
{
    const string Arm = "arm.mod", GameBench = "bench.mod";

    readonly LimbChoice _choice = new();
    readonly LimbWorkbench _bench;
    readonly World _world;
    readonly CharacterCold _cold;
    readonly CharacterId _who;
    readonly GameDatabase _db;

    public LimbWorkbenchTests()
    {
        _db = Loaded(gameBench: true);
        LimbChips.Learn(_db);
        _bench = new LimbWorkbench(_choice, new ItemFactory(_db, GameConstants.Default));
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        _world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground, [new MovementSystem(new PathService(ground, true))]);
        _world.Player.Faction = 0;
        _cold = new CharacterCold
        {
            Name = "Beep", IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats(), Inventory = new Inventory(),
        };
        _who = _world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, _cold, _world.Tick);
        _world.Buildings.Add(new BuildSite { Id = "site", Record = LimbWorkbench.Id, Position = new Vector3(1050, 0, 1000), Owner = 0, Materials = [], Complete = true });
        _world.RunTick();
    }

    public void Dispose() => _world.Dispose();

    static GameDatabase Loaded(bool gameBench)
    {
        var file = new FcsFile();
        var arm = new FcsRecord { StringId = Arm, Flags = 0x10, RecordType = FcsRecordType.LimbReplacement, Name = "Arm" };
        arm.Ints["slot"] = LimbReplacement.FirstSlot;
        file.Records.Add(arm);
        var bench = new FcsRecord { StringId = GameBench, Flags = 0x10, RecordType = FcsRecordType.Building, Name = "Bench" };
        bench.References["functionality"] = [new FcsReference(ChipData.Benches[0], 0, 0, 0)];
        bench.References["parts"] = [new FcsReference("part.mod", 0, 100, 0)];
        if (gameBench) file.Records.Add(bench);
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

    void Order(string site = "site") => _bench.Inputs(_world, [new TakeChipsCommand([_who], site) { Tick = _world.Tick }]);

    void Pick(int row) => _choice.Inputs(_world, [new ChooseLimbCommand(_choice.Open!.Number, row) { Tick = _world.Tick }]);

    [Fact]
    public void Looks_like_the_games_limb_bench_and_is_researched()
    {
        Assert.Equal("part.mod", Assert.Single(_db.Find(LimbWorkbench.Id)!.GetReferences("parts")).TargetStringId);
        Assert.Equal(LimbWorkbench.Id, Assert.Single(_db.Find(RoboticsData.IdOf(4033))!.GetReferences("enable buildings")).TargetStringId);
        Assert.Null(Loaded(gameBench: false).Find(LimbWorkbench.Id));
    }

    [Theory]
    [InlineData(0, 0.6)]
    [InlineData(40, 0.2)]
    [InlineData(100, 0.02)]
    public void Robotics_lowers_the_risk(float skill, float risk) => Assert.Equal(risk, LimbWorkbench.BreakChance(skill), 4);

    [Fact]
    public void Chips_come_out_one_by_one_whole_or_broken()
    {
        int whole = 0, broken = 0;
        for (int k = 0; k < 40; k++)
        {
            _cold.Inventory!.Items.Clear();
            var arm = CarryArm(LimbChips.Frame, "s:katana");
            Order();
            Assert.Equal(["Reinforced Frame: Carried, Arm", "Katanas: Carried, Arm"], _choice.Open!.Lines);
            Pick(1);
            Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
            Assert.Equal(["Reinforced Frame: Carried, Arm"], _choice.Open!.Lines); // asked again for the one left
            if (_cold.Inventory.Items.Find(i => i.Record == ChipData.SkillChip) is { } chip)
            {
                whole++;
                Assert.Equal(["s:katana"], LimbChips.Of(chip));
            }
            else
            {
                broken++;
            }

            Pick(0);
            Assert.Empty(LimbChips.Of(arm));
            Assert.Null(_choice.Open);
            _world.RunTick();
        }

        Assert.InRange(broken, 12, 36); // 60% without skill
        Assert.True(whole > 0);
    }

    [Fact]
    public void Nothing_is_asked_without_a_chip_or_too_far_away()
    {
        CarryArm();
        Order();
        Assert.Null(_choice.Open);

        CarryArm(LimbChips.Frame);
        _world.Buildings.Add(new BuildSite { Id = "far", Record = LimbWorkbench.Id, Position = new Vector3(9000, 0, 1000), Owner = 0, Materials = [], Complete = true });
        Order("far");
        Assert.Null(_choice.Open);
        Order();
        Assert.NotNull(_choice.Open);
    }

    [Fact]
    public void A_limb_put_away_before_the_answer_keeps_its_chip()
    {
        var arm = CarryArm(LimbChips.Frame);
        Order();
        _cold.Inventory!.Items.Remove(arm);
        Pick(0);
        Assert.Equal([LimbChips.Frame], LimbChips.Of(arm));
        Assert.Empty(_cold.Inventory.Items);
    }
}
