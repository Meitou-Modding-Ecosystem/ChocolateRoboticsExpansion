using ChocolateRoboticsExpansion;
using Meitou.Data;
using Meitou.Data.Fcs;
using WikiExport;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The wiki's export (tools/WikiExport): the mod's own records, none of the dodge copies, and a file the game's reader reads back.
/// </summary>
public sealed class WikiExportTests
{
    [Fact]
    public void Exports_the_catalogue_and_the_mod_s_own_records()
    {
        var file = WikiData.Build(new GameDatabase());

        var ids = file.Records.Select(r => r.StringId).ToHashSet();
        foreach (var package in RoboticsMod.Catalogue())
            Assert.All(package.Records, r => Assert.Contains(RoboticsData.IdOf(r.Id), ids));
        Assert.Contains(HatamotoArmour.BootsId, ids);
    }

    [Fact]
    public void Leaves_out_the_dodge_copies()
    {
        var game = new GameDatabase();
        var dodges = new FcsFile();
        var dodge = new FcsRecord { StringId = "1-test.mod", Name = "Dodge", RecordType = FcsRecordType.CombatTechnique };
        dodge.Bools["is dodge"] = true;
        dodges.Records.Add(dodge);
        game.Apply(dodges, "test.mod");

        var all = new FcsFile();
        FastDodges.AddTo(all, game);
        Assert.Contains(all.Records, WikiData.IsDodgeCopy);

        Assert.DoesNotContain(WikiData.Build(game).Records, WikiData.IsDodgeCopy);
    }

    [Fact]
    public void Writes_a_file_the_reader_reads_back()
    {
        var file = WikiData.Build(new GameDatabase());
        var stream = new MemoryStream();
        FcsWriter.Write(file, stream);
        stream.Position = 0;

        var read = FcsReader.Read(stream);

        Assert.Equal(file.Records.Select(r => r.StringId), read.Records.Select(r => r.StringId));
    }
}
