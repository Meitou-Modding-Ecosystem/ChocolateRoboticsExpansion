using System.Numerics;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Elective surgery (docs/surgery.md): its numbers, its menu rows and the recovery.
/// </summary>
public sealed class SurgeryTests
{
    static readonly CharacterId Novice = new(1, 0), Doctor = new(2, 0), Patient = new(3, 0), Stranger = new(4, 0);

    [Theory]
    [InlineData(0, 0.6, 1.5, 30, 48)]
    [InlineData(50, 0.1, 1, 17.5, 30)]
    [InlineData(100, 0.02, 0.5, 5, 12)]
    [InlineData(1000, 0.02, 0.5, 5, 12)]
    public void Skill_makes_it_safer_and_quicker(float skill, float risk, double hours, float blood, float recovery)
    {
        Assert.Equal(risk, SurgeryNumbers.BotchChance(skill), 4);
        Assert.Equal(hours, SurgeryNumbers.Hours(skill), 4);
        Assert.Equal(blood, SurgeryNumbers.BloodLoss(skill, false), 3);
        Assert.Equal(blood * 2, SurgeryNumbers.BloodLoss(skill, true), 3);
        Assert.Equal(recovery, SurgeryNumbers.RecoveryHours(skill, false), 3);
        Assert.Equal(recovery * 2, SurgeryNumbers.RecoveryHours(skill, true), 3);
    }

    static PatientView View() => new("table", Patient, [0, 3], [new SparePart(Novice, "arm.mod", 40, "", "Arm", 0)],
        new Dictionary<CharacterId, float> { [Novice] = 5, [Doctor] = 45 });

    [Fact]
    public void The_best_of_the_selected_operates()
    {
        var orders = new List<OperateCommand>();
        var rows = SurgeryControls.Rows(View(), [Novice, Doctor, Patient], 7, orders.Add).ToList();
        Assert.Equal(["Fit Arm", "Amputate left arm (15% risk)", "Amputate right leg (15% risk)"], rows.Select(r => r.Caption));
        foreach (var row in rows) row.Choose();
        Assert.All(orders, o => Assert.Equal((Doctor, Patient, "table", 7L), (o.Surgeon, o.Patient, o.Site, o.Tick)));
        Assert.Equal([0, 0, 3], orders.Select(o => o.Slot));
        Assert.Equal([true, false, false], orders.Select(o => o.Part is not null));
    }

    [Fact]
    public void Nobody_able_selected_or_no_patient_gives_no_rows()
    {
        Assert.Empty(SurgeryControls.Rows(View(), [Patient, Stranger], 0, _ => { }));
        Assert.Empty(SurgeryControls.Rows(null, [Doctor], 0, _ => { }));
    }

    static (World World, CharacterId Who, CharacterCold Cold) Scene()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
        var cold = new CharacterCold { Name = "Beep", IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats() };
        var who = world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);
        world.RunTick();
        return (world, who, cold);
    }

    static int Weaknesses(World world, CharacterId who) => world.Modifiers.ForCharacter(who).All.Count(m => m.Key == SurgeryRecovery.Key);

    [Fact]
    public void A_patient_is_weak_until_the_hours_have_passed()
    {
        var (world, who, cold) = Scene();
        using var running = world;
        var recovery = new SurgeryRecovery();
        recovery.Start(world, who, 10);
        Assert.Equal(6, Weaknesses(world, who));
        recovery.Pass(world, 4);
        Assert.Equal(6, recovery.HoursLeft(cold), 4);
        Assert.Equal(6, Weaknesses(world, who));
        recovery.Start(world, who, 2); // a shorter one does not cut it short
        Assert.Equal(6, recovery.HoursLeft(cold), 4);
        recovery.Pass(world, 7);
        Assert.Equal(0, recovery.HoursLeft(cold));
        Assert.Equal(0, Weaknesses(world, who));
    }

    [Fact]
    public void It_passes_twice_as_fast_in_a_bed()
    {
        var (world, who, cold) = Scene();
        using var running = world;
        var recovery = new SurgeryRecovery();
        recovery.Start(world, who, 10);
        cold.InSomething = HeldState.Bed;
        recovery.Pass(world, 2);
        Assert.Equal(6, recovery.HoursLeft(cold), 4);
    }

    [Fact]
    public void It_is_saved()
    {
        var (world, who, cold) = Scene();
        using var running = world;
        var recovery = new SurgeryRecovery();
        recovery.Start(world, who, 10);
        using var stream = new MemoryStream();
        recovery.Write(stream, world);
        world.Modifiers.ForCharacter(who).RemoveAll(SurgeryRecovery.Key); // a loaded world has none
        stream.Position = 0;
        var loaded = new SurgeryRecovery();
        loaded.Read(stream);
        Assert.Equal(10, loaded.HoursLeft(cold), 4);
        loaded.Pass(world, 1);
        Assert.Equal(6, Weaknesses(world, who));
    }
}
