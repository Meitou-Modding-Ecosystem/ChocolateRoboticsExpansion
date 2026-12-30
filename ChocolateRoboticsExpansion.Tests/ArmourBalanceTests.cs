using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The balance table's numbers as the game works them out (docs/exoskeletons.md "Balance").
/// </summary>
public sealed class ArmourBalanceTests
{
    static readonly GameDatabase Db = Loaded();

    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        var game = new GameDatabase();
        PowerArmourBench.AddTo(file, game);
        CrabArmour.AddTo(file, game);
        SpikeArmour.AddTo(file, game);
        RocketArmour.AddTo(file, game);
        HatamotoArmour.AddTo(file, game);
        ChosenPlateArmour.AddTo(file, game);
        RedeemerArmour.AddTo(file, game);
        var db = new GameDatabase();
        db.Apply(file, RoboticsData.FileName);
        return db;
    }

    static ArmourData Armour(int number) => ArmourData.From(Db.Find(RoboticsData.IdOf(number))!);

    [Fact]
    public void Every_armour_record_has_a_row() => Assert.All(Db.OfType(FcsRecordType.Armour), r => Assert.NotNull(ArmourBalance.Find(r.StringId)));

    [Theory]
    [InlineData(0.05f, 0.2f, 0.08f, 5)]
    [InlineData(0.95f, 0.9f, 0.66f, 103)]
    public void Resistances_go_from_the_worst_grade_s_to_the_best_s(float quality, float cut, float blunt, float harpoon)
    {
        var piece = ArmourPiece.Create(Armour(4054), quality);
        Assert.Equal(cut, piece.CutDefence, 3);
        Assert.Equal(blunt, piece.BluntDefence, 3);
        Assert.Equal(harpoon, piece.PierceDefence, 2);
        Assert.Equal(0.25f, piece.Stealth);
    }

    [Fact]
    public void A_piece_weighs_and_hides_as_the_table_says()
    {
        Assert.Equal(34f, Armour(4054).WeightAt(40));
        Assert.Equal(0.5f, ArmourPiece.StealthOf(Armour(4063), 0.4f)); // the Berserker Helm: a helm, and still under 1
    }
}
