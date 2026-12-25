using System.Numerics;
using System.Reflection;
using ChocolateRoboticsExpansion.Network;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Network;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Chocolate Robotics in a shared game (docs/multiplayer.md, #135): every command and view crosses between machines, a server takes a joined
/// player's order only for their own clan's characters and buildings, and the interface shows each player only their own clan's patients,
/// furnaces, windows and questions. Catches a joined player's dropped orders and empty menus, and one clan working on another's people or
/// buildings.
/// </summary>
public sealed class MultiplayerTests
{
    /// <summary>
    /// The host's faction and a clan's.
    /// </summary>
    const int Host = 2, Clan = 5;

    static readonly CharacterId A = new(3, 1), B = new(7, 2);

    #region Commands

    [Fact]
    public void Every_command_the_interface_sends_is_registered_once_by_a_valid_name()
    {
        var types = Registered();
        var commands = typeof(RoboticsMod).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(SimCommand)) && !t.IsAbstract).ToHashSet();

        Assert.Equal(commands.OrderBy(t => t.Name), types.Select(t => t.Type).OrderBy(t => t.Name));
        Assert.Equal(types.Count, types.Select(t => t.Name).Distinct().Count());
        Assert.All(types, t => Assert.Matches("^[a-z][a-z-]{0,63}$", t.Name));
        Assert.All(types, t => Assert.NotNull(t.Allow));
    }

    public static TheoryData<SimCommand> Samples() =>
    [
        new OperateCommand(A, "table", B, 2, null) { Tick = 9 },
        new OperateCommand(A, "table", B, 1, new SparePart(A, "arm.mod", 40, "x|1", "Arm", 1)) { Tick = 9 },
        new MoveCoreCommand([A, B], "furnace", true) { Tick = 9 },
        new MoveCoreCommand([A], "furnace", false) { Tick = 9 },
        new CustomizeLimbsCommand([B, A], "bench") { Tick = 9 },
        new ChooseLimbCommand(12, 3) { Tick = 9 },
        new LimbSlotCommand(44, LimbConsole.ClosedRow, 1) { Tick = 9 },
    ];

    [Theory]
    [MemberData(nameof(Samples))]
    public void A_command_comes_back_as_it_was_written(SimCommand command)
    {
        var type = Registered().Single(t => t.Type == command.GetType());
        byte[] bytes = Bytes(type, command);
        var read = type.Read(new BinaryReader(new MemoryStream(bytes)), 41);

        Assert.Equal(41, read.Tick);
        Assert.Equal(bytes, Bytes(type, read));
        Assert.Equal(Fields(command), Fields(read));
    }

    [Fact]
    public void A_joined_player_operates_only_on_their_own_clan()
    {
        using var world = World(out int seat);
        var surgeon = Spawn(world, Clan);
        var patient = Spawn(world, Clan);
        var hosts = Spawn(world, Host);
        var allow = Allow<OperateCommand>();
        var part = new SparePart(surgeon, "arm.mod", 0, "", "Arm", 0);

        Assert.True(allow(world, new OperateCommand(surgeon, "table", patient, 0, part) { Seat = seat, Tick = 1 }));
        Assert.False(allow(world, new OperateCommand(surgeon, "table", hosts, 0, null) { Seat = seat, Tick = 1 }));
        Assert.False(allow(world, new OperateCommand(hosts, "table", patient, 0, null) { Seat = seat, Tick = 1 }));
        Assert.False(allow(world, new OperateCommand(surgeon, "table", patient, 0, part with { Owner = hosts }) { Seat = seat, Tick = 1 }));
        Assert.False(allow(world, new OperateCommand(surgeon, "table", patient, 0, null) { Seat = 0, Tick = 1 })); // nor the host on the clan's people
        Assert.False(allow(world, new OperateCommand(surgeon, "table", patient, 0, null) { Seat = 99, Tick = 1 }));
    }

    [Fact]
    public void A_joined_player_uses_only_their_own_clans_furnace_and_bench_with_their_own_people()
    {
        using var world = World(out int seat);
        var ours = Spawn(world, Clan);
        var hosts = Spawn(world, Host);
        Site(world, "own", Clan);
        Site(world, "hosts", Host);
        var core = Allow<MoveCoreCommand>();
        var bench = Allow<CustomizeLimbsCommand>();

        Assert.True(core(world, new MoveCoreCommand([ours], "own", true) { Seat = seat, Tick = 1 }));
        Assert.False(core(world, new MoveCoreCommand([ours], "hosts", true) { Seat = seat, Tick = 1 }));
        Assert.False(core(world, new MoveCoreCommand([ours, hosts], "own", true) { Seat = seat, Tick = 1 }));
        Assert.False(core(world, new MoveCoreCommand([], "own", true) { Seat = seat, Tick = 1 }));
        Assert.False(core(world, new MoveCoreCommand([ours], "gone", true) { Seat = seat, Tick = 1 }));
        Assert.True(core(world, new MoveCoreCommand([hosts], "hosts", false) { Seat = 0, Tick = 1 }));
        Assert.True(bench(world, new CustomizeLimbsCommand([ours], "own") { Seat = seat, Tick = 1 }));
        Assert.False(bench(world, new CustomizeLimbsCommand([ours], "hosts") { Seat = seat, Tick = 1 }));
        Assert.False(bench(world, new CustomizeLimbsCommand([hosts], "hosts") { Seat = seat, Tick = 1 }));
        Assert.False(bench(world, new CustomizeLimbsCommand([ours], "own") { Seat = 99, Tick = 1 }));
        Assert.True(Allow<ChooseLimbCommand>()(world, new ChooseLimbCommand(1, 0) { Seat = seat, Tick = 1 }));
        Assert.False(Allow<LimbSlotCommand>()(world, new LimbSlotCommand(1, 0, 0) { Seat = 99, Tick = 1 }));
    }

    #endregion

    #region Orders on the host

    [Fact]
    public void A_joined_clans_surgery_order_is_carried_out_on_the_host_and_the_host_cannot_give_it()
    {
        var db = SurgicalTableTests.Loaded();
        var data = new PopulationData { Db = db, Sites = [], Factions = [] };
        using var world = World(out int seat);
        world.Fixtures.RegisterPlayerBuilding(world, data, new BuildSite
        {
            Id = "table", Record = SurgicalTable.Id, Position = new Vector3(1000, 0, 1000), Owner = Clan, Materials = [], Complete = true,
        });
        var table = Assert.Single(world.Fixtures.All);
        string site = table.Id;
        var patient = Spawn(world, Clan, Body());
        Cold(world, patient).InSomething = HeldState.Bed;
        Cold(world, patient).InWhat = table.Id;
        table.Occupant = patient;
        var surgeon = Spawn(world, Clan, Body());
        var hosts = Spawn(world, Host, Body());
        var surgery = new SurgerySystem(data);

        surgery.Inputs(world, [new OperateCommand(hosts, site, patient, 0, null) { Seat = seat, Tick = world.Tick }]);
        surgery.Inputs(world, [new OperateCommand(surgeon, site, patient, 0, null) { Seat = 0, Tick = world.Tick }]);
        Assert.Empty(Cold(world, hosts).OrderQueue);
        Assert.Empty(Cold(world, surgeon).OrderQueue);

        surgery.Inputs(world, [new OperateCommand(surgeon, site, patient, 0, null) { Seat = seat, Tick = world.Tick }]);
        Assert.Contains(Cold(world, surgeon).OrderQueue, o => o.Row == SurgerySystem.Row);

        var view = Assert.IsType<SurgeryViews>(surgery.Publish(world));
        var shown = Assert.Single(view.Of(Clan));
        Assert.Equal(patient, shown.Patient);
        Assert.Equal([surgeon], shown.Surgeons.Keys.ToList()); // not the host's people
        Assert.Empty(view.Of(Host));
    }

    [Fact]
    public void A_joined_clan_moves_the_core_of_its_own_furnace_and_not_another_clans()
    {
        using var world = World(out int seat);
        var furnace = PowerCoreFurnaceTests.Furnace(0);
        AddMachine(world, furnace);
        Site(world, "furnace", Clan);
        var core = PowerCoreFurnaceTests.NewCore(0);
        var hosts = Spawn(world, Host, carrying: core);
        var system = new PowerCoreFurnace();

        system.Inputs(world, [new MoveCoreCommand([hosts], "furnace", true) { Seat = 0, Tick = world.Tick }]);
        Assert.Empty(furnace.Storage!.Items);

        Cold(world, hosts).Inventory!.Remove(core);
        var ours = Spawn(world, Clan, carrying: core);
        system.Inputs(world, [new MoveCoreCommand([ours], "furnace", true) { Seat = seat, Tick = world.Tick }]);
        Assert.Same(core, Assert.Single(furnace.Storage.Items));
        Assert.Equal(Clan, Assert.Single(Assert.IsType<FurnaceViews>(system.Publish(world)).All).Owner);
    }

    #endregion

    #region Views

    [Fact]
    public void Each_view_comes_back_as_it_was_written()
    {
        var surgery = new SurgeryViews([new PatientView("table", A, [0, 3], [new SparePart(B, "arm.mod", 40, "t", "Arm", 0)],
            new Dictionary<CharacterId, float> { [B] = 45, [A] = 3 }, Clan)], new Dictionary<CharacterId, double> { [A] = 12.5 });
        var furnaces = new FurnaceViews([new FurnaceView("f", new Vector3(1, 2, 3), new Quaternion(0, 1, 0, 0), 0.5f, true, Clan),
            new FurnaceView("g", Vector3.Zero, Quaternion.Identity, null, false, Host)]);
        var console = new LimbConsole.Views([new LimbConsole.View(3, 17, "Title", "Help", [new LimbConsole.Row("Arm", ["Overclock", "Empty"])], true)]);
        var choice = new LimbChoice.Questions([new LimbChoice.Question(4, -1, Clan, "Install", ["Right arm", "Back"])]);
        var arms = new ShockArms([(A, 0), (B, 1)]);

        AssertRoundTrip(new SurgeryCodec(), surgery);
        AssertRoundTrip(new FurnaceCodec(), furnaces);
        AssertRoundTrip(new ConsoleCodec(), console);
        AssertRoundTrip(new ChoiceCodec(), choice);
        AssertRoundTrip(new ShockCodec(), arms);
        var read = new SurgeryCodec().Read(new BinaryReader(new MemoryStream(Bytes(new SurgeryCodec(), surgery))));
        Assert.Equal(Clan, read.Patients[0].Faction);
        Assert.Equal(45, read.Patients[0].Surgeons[B]);
        Assert.Equal(12.5, read.Recovering[A]);
    }

    [Fact]
    public void A_player_sees_only_their_own_clans_patients_furnaces_window_and_questions()
    {
        var surgery = new SurgeryViews([new PatientView("a", A, [], [], new Dictionary<CharacterId, float>(), Clan),
            new PatientView("b", B, [], [], new Dictionary<CharacterId, float>(), Host)], new Dictionary<CharacterId, double>());
        Assert.Equal("a", Assert.Single(surgery.Of(Clan)).Site);
        Assert.Equal("b", Assert.Single(surgery.Of(Host)).Site);

        IReadOnlyList<FurnaceView> furnaces = [new("f", Vector3.Zero, Quaternion.Identity, null, false, Clan)];
        Assert.True(FurnaceControls.Own(furnaces, "f", Clan));
        Assert.False(FurnaceControls.Own(furnaces, "f", Host));

        var windows = new LimbConsole.Views([new LimbConsole.View(0, 1, "", "", [], false), new LimbConsole.View(4, 2, "", "", [], false)]);
        Assert.Equal(2, windows.For(4)!.Number);
        Assert.Null(windows.For(7));

        var questions = new LimbChoice.Questions([new LimbChoice.Question(1, -1, Clan, "", []), new LimbChoice.Question(2, 4, Clan, "", [])]);
        Assert.Equal(2, questions.For(4, Clan)!.Number); // its seat's own first
        Assert.Equal(1, questions.For(6, Clan)!.Number); // a co-op seat of the clan
        Assert.Null(questions.For(0, Host));
    }

    #endregion

    #region Helpers

    static void AssertRoundTrip<T>(ISnapshotExtraCodec<T> codec, T view) where T : class
    {
        byte[] bytes = Bytes(codec, view);
        Assert.Equal(bytes, Bytes(codec, codec.Read(new BinaryReader(new MemoryStream(bytes)))));
    }

    static byte[] Bytes<T>(ISnapshotExtraCodec<T> codec, T view) where T : class
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) codec.Write(writer, view);
        return buffer.ToArray();
    }

    static byte[] Bytes(ModCommandType type, SimCommand command)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) type.Write(writer, command);
        return buffer.ToArray();
    }

    /// <summary>
    /// A command's fields but its tick and seat, lists as their items, for comparing.
    /// </summary>
    static string Fields(SimCommand command) => string.Join("|", command.GetType().GetProperties()
        .Where(p => p.DeclaringType != typeof(SimCommand) && p.Name != "EqualityContract")
        .Select(p => p.GetValue(command) is System.Collections.IEnumerable list and not string
            ? string.Join(",", list.Cast<object>())
            : p.GetValue(command)?.ToString()));

    static Func<World, T, bool> Allow<T>() where T : SimCommand
    {
        var type = Registered().Single(t => t.Type == typeof(T));
        return (world, command) => type.Allow!(world, command);
    }

    static List<ModCommandType> Registered()
    {
        var sink = new ListSink();
        Commands.Register(sink);
        return sink.Types;
    }

    sealed class ListSink : ICommandSink
    {
        public List<ModCommandType> Types { get; } = [];

        public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
            Types.Add(ModCommandType.Of(RoboticsMod.Id, name, codec, allow));
    }

    static MedicalState Body() => new([Part(BodyPartType.Arm, BodySide.Left), Part(BodyPartType.Arm, BodySide.Right),
        Part(BodyPartType.Leg, BodySide.Left), Part(BodyPartType.Leg, BodySide.Right)]);

    static HealthPart Part(BodyPartType type, BodySide side) =>
        new(new BodyPartTemplate { StringId = $"{type}-{side}", Type = type, CollapsePart = side == BodySide.Left ? 4 : 2 }, 10, 100) { Flesh = 100 };

    static CharacterId Spawn(World world, int faction, MedicalState? medical = null, ItemInstance? carrying = null)
    {
        var cold = new CharacterCold
        {
            Name = "Beep", Faction = faction, IsPlayer = true, Medical = medical ?? new MedicalState([]), Stats = new CharacterStats(),
            Inventory = new Inventory(8, 10), Race = new RaceData { StringId = "17-gamedata.base", Name = "Greenlander" },
        };
        if (carrying is not null) Assert.True(cold.Inventory.Add(carrying));
        return world.Characters.Spawn(new CharacterHot { Position = new Vector3(1005, 0, 1000) }, cold, world.Tick);
    }

    static CharacterCold Cold(World world, CharacterId id)
    {
        Assert.True(world.Characters.TryResolveNext(id, out int slot));
        return world.Characters.Cold(slot)!;
    }

    static void Site(World world, string id, int owner) => world.Buildings.Add(new BuildSite
    {
        Id = id, Record = "bench", Position = new Vector3(1000, 0, 1000), Rotation = Quaternion.Identity, Owner = owner, Materials = [], Complete = true,
    });

    static void AddMachine(World world, Machine machine) =>
        (typeof(MachineRegistry).GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(Machine)])
            ?? throw new InvalidOperationException("MachineRegistry.Add(Machine) is gone: update the test's furnace setup."))
        .Invoke(world.Machines, [machine]);

    /// <summary>
    /// A world the host plays at <see cref="Host"/>, with a clan at <see cref="Clan"/> and a seat of the clan's.
    /// </summary>
    static World World(out int seat)
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var world = new World(new WorldSettings { Seed = 3, Threads = 1, PublishSnapshots = false }, ground, [new MovementSystem(new PathService(ground, true))]);
        world.Player.Faction = Host;
        seat = TestClans.Add(world, Clan);
        return world;
    }

    #endregion
}

/// <summary>
/// Clans in a test world: the roster's clans and seats are added by the server only, so the tests reach its internal members.
/// </summary>
static class TestClans
{
    /// <summary>
    /// Adds a clan at <paramref name="faction"/> with one seat, and returns the seat's number.
    /// </summary>
    public static int Add(World world, int faction)
    {
        var roster = typeof(PlayerRoster);
        var add = roster.GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        var clan = (PlayerFaction)add.Invoke(world.Players, [faction])!;
        var addSeat = roster.GetMethod("AddSeat", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PlayerFaction)])
            ?? throw new InvalidOperationException("PlayerRoster.AddSeat(PlayerFaction) is gone: update the test's seat setup.");
        return ((PlayerSeat)addSeat.Invoke(world.Players, [clan])!).Id;
    }
}
