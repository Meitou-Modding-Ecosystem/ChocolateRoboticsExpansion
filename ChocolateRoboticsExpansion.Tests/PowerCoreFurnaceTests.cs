using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The power core furnace (docs/power-core-furnace.md), on synthetic data.
/// </summary>
public sealed class PowerCoreFurnaceTests
{
    static readonly string Core = RoboticsData.IdOf(UpgradeData.PowerCore);

    static GameDatabase Loaded(bool powerCores = true)
    {
        var db = new GameDatabase();
        var game = new FcsFile();
        game.Records.Add(new FcsRecord { StringId = "1514-gamedata.base", Flags = 0x10, RecordType = FcsRecordType.Item, Name = "Fuel" });
        db.Apply(game, "test.mod");
        var ours = new FcsFile();
        PowerCoreFurnace.AddTo(ours, powerCores);
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    internal static Machine Furnace(int fuel)
    {
        var db = Loaded();
        var data = MachineData.From(db, db.Find(PowerCoreFurnace.Id)!)!;
        var furnace = new Machine
        {
            Site = "furnace", Data = data, Inputs = [.. data.Inputs.Select(i => new InputSlot(i))],
            Storage = new Inventory(data.StorageWidth, data.StorageHeight),
        };
        furnace.Inputs[0].Count = fuel;
        return furnace;
    }

    internal static ItemInstance NewCore(float charge) =>
        new() { Record = Core, Name = "core", Width = 2, Height = 3, Charges = charge, MaxCharges = UpgradeData.FullCharge };

    static CharacterCold Carrier(params ItemInstance[] items)
    {
        var cold = new CharacterCold { Name = "Beep", IsPlayer = true, Inventory = new Inventory(8, 10) };
        foreach (var item in items) cold.Inventory.Add(item);
        return cold;
    }

    static float Fuel(Machine furnace) => furnace.Inputs[0].Count + furnace.Inputs[0].Level;

    /// <summary>
    /// The minutes of charging, one look a minute, until the core is full or the fuel is out.
    /// </summary>
    static int Run(Machine furnace, ItemInstance core)
    {
        int minutes = 0;
        while (core.Charges < UpgradeData.FullCharge && PowerCoreFurnace.Charge(furnace, core, 1 / 60.0)) minutes++;
        return minutes;
    }

    [Fact]
    public void Workers_fuel_it_and_it_gives_no_power()
    {
        var data = Furnace(0).Data;
        Assert.True(data.IsFuelGenerator && data.IsHauledAutomatic);
        Assert.False(data.IsGenerator || data.IsConsumer || data.IsBattery || data.IsStorage);
        Assert.Equal((2, 3), (data.StorageWidth, data.StorageHeight));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Its_research_comes_with_the_power_cores_setting(bool on) =>
        Assert.Equal(on, Loaded(on).Find(RoboticsData.IdOf(4027)) is not null);

    [Fact]
    public void An_empty_core_takes_eight_hours_and_two_fuel()
    {
        var furnace = Furnace(PowerCoreFurnace.FuelCapacity);
        var core = NewCore(0);
        Assert.InRange(Run(furnace, core), 479, 481);
        Assert.Equal(UpgradeData.FullCharge, core.Charges);
        Assert.Equal(PowerCoreFurnace.FuelCapacity - 2, Fuel(furnace), 2);
    }

    [Fact]
    public void A_partly_charged_core_goes_on_from_its_charge()
    {
        var furnace = Furnace(PowerCoreFurnace.FuelCapacity);
        var core = NewCore(50);
        Assert.True(PowerCoreFurnace.Charge(furnace, core, 2));
        Assert.Equal(75, core.Charges, 3);
        Assert.InRange(Run(furnace, core), 119, 121);
        Assert.Equal(PowerCoreFurnace.FuelCapacity - 1, Fuel(furnace), 2);
    }

    [Fact]
    public void Without_fuel_it_stops()
    {
        var furnace = Furnace(1);
        var core = NewCore(0);
        Run(furnace, core);
        Assert.Equal(50, core.Charges, 1);
        Assert.Equal(0, Fuel(furnace), 3);
        Assert.False(PowerCoreFurnace.Charge(furnace, core, 1));
    }

    [Fact]
    public void A_full_core_burns_nothing()
    {
        var furnace = Furnace(3);
        Assert.False(PowerCoreFurnace.Charge(furnace, NewCore(UpgradeData.FullCharge), 1));
        Assert.Equal(3, Fuel(furnace));
    }

    [Fact]
    public void The_emptiest_core_goes_in_and_only_one_fits()
    {
        var storage = Furnace(0).Storage!;
        var (low, high) = (NewCore(5), NewCore(60));
        var first = Carrier(high, NewCore(UpgradeData.FullCharge));
        var second = Carrier(low);
        Assert.Null(PowerCoreFurnace.PutIn(storage, [first, second]));
        Assert.Same(low, Assert.Single(storage.Items));
        Assert.Empty(second.Inventory!.Items);
        Assert.NotNull(PowerCoreFurnace.PutIn(storage, [first, second]));
        Assert.Equal(2, first.Inventory!.Items.Count);
    }

    [Fact]
    public void A_full_core_stays_with_its_carrier()
    {
        var storage = Furnace(0).Storage!;
        Assert.NotNull(PowerCoreFurnace.PutIn(storage, [Carrier(NewCore(UpgradeData.FullCharge))]));
        Assert.Empty(storage.Items);
    }

    [Fact]
    public void It_comes_out_to_the_first_with_room()
    {
        var storage = Furnace(0).Storage!;
        var core = NewCore(40);
        storage.Add(core);
        var full = new CharacterCold { Name = "Full", IsPlayer = true, Inventory = new Inventory(1, 1) };
        Assert.NotNull(PowerCoreFurnace.TakeOut(storage, [full]));
        Assert.Single(storage.Items);
        var roomy = Carrier();
        Assert.Null(PowerCoreFurnace.TakeOut(storage, [full, roomy]));
        Assert.Same(core, Assert.Single(roomy.Inventory!.Items));
        Assert.Empty(storage.Items);
    }
}
