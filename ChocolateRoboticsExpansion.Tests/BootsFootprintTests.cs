using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Boots take the boots slot's own shape in the inventory: four wide and two high, like the game's boots.
/// </summary>
public sealed class BootsFootprintTests
{
    public static TheoryData<string> Boots => new() { "hatamoto", "spike", "rocket", "chosen", "redeemer", "defiler" };

    [Theory]
    [MemberData(nameof(Boots))]
    public void Powered_armour_boots_are_four_wide_and_two_high(string set)
    {
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, new GameDatabase());
        string id;
        switch (set)
        {
            case "hatamoto": HatamotoArmour.AddTo(file, new GameDatabase()); id = HatamotoArmour.BootsId; break;
            case "spike": SpikeArmour.AddTo(file, new GameDatabase()); id = SpikeArmour.BootsId; break;
            case "rocket": RocketArmour.AddTo(file, new GameDatabase()); id = RocketArmour.BootsId; break;
            case "chosen": ChosenPlateArmour.AddTo(file, new GameDatabase()); id = ChosenPlateArmour.BootsId; break;
            case "redeemer": RedeemerArmour.AddTo(file, new GameDatabase()); id = RedeemerArmour.RedeemerBootsId; break;
            default: RedeemerArmour.AddTo(file, new GameDatabase()); id = RedeemerArmour.DefilerBootsId; break;
        }
        var db = new GameDatabase();
        db.Apply(file, RoboticsData.FileName);
        var boots = db.Find(id)!;
        Assert.Equal((4, 2), (boots.GetInt("inventory footprint width"), boots.GetInt("inventory footprint height")));
    }
}
