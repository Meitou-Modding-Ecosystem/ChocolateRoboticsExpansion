using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Textures;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The bodies hidden under the powered armour (docs/armour-models.md "Hidden bodies") beside Kenshi Races, which paints its races' ears and horns in
/// the part map's teal and has every hat hide it: our maps and items keep off that colour, or every hat hides a human's legs.
/// </summary>
public sealed class HiddenBodiesTests
{
    /// <summary>
    /// Every armour set of the mod, its records loaded.
    /// </summary>
    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, new GameDatabase());
        CrabArmour.AddTo(file, new GameDatabase());
        SpikeArmour.AddTo(file, new GameDatabase());
        RocketArmour.AddTo(file, new GameDatabase());
        HatamotoArmour.AddTo(file, new GameDatabase());
        ChosenPlateArmour.AddTo(file, new GameDatabase());
        RedeemerArmour.AddTo(file, new GameDatabase());
        var db = new GameDatabase();
        db.Apply(file, RoboticsData.FileName);
        return db;
    }

    [Fact]
    public void No_armour_of_ours_hides_the_Kenshi_Races_hat_parts()
    {
        var armour = Loaded().OfType(FcsRecordType.Armour).ToList();

        Assert.NotEmpty(armour);
        Assert.All(armour, a => Assert.Equal(0, a.GetInt("hide parts") & HiddenBodies.KenshiRacesHatParts));
    }

    [Fact]
    public void No_part_map_of_ours_paints_the_Kenshi_Races_hat_parts()
    {
        var maps = Directory.GetFiles(PartMapsFolder(), "*.png");

        Assert.NotEmpty(maps);
        foreach (string path in maps)
        {
            var image = TextureLoader.LoadFile(path, allMips: false).Levels[0];
            int teal = 0;
            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    if (image[x, y] is (0, 128, 128, > 0)) teal++;
                }
            }

            Assert.True(teal == 0, $"{Path.GetFileName(path)}: {teal} teal texels");
        }
    }

    [Fact]
    public void Greaves_that_hide_the_hips_hide_the_legs_by_name()
    {
        var greaves = Loaded()
            .OfType(FcsRecordType.Armour)
            .Where(a => a.GetInt("slot") == 6 && (a.GetInt("hide parts") & HiddenBodies.Hips) != 0)
            .ToList();

        Assert.Equal(4, greaves.Count);
        Assert.All(greaves, g => Assert.Equal(HiddenBodies.LegRegions, g.GetString("hide body")));
    }

    /// <summary>
    /// The mod's part maps folder, found up from the test's output folder.
    /// </summary>
    static string PartMapsFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "items", "partmaps");
            if (Directory.Exists(path)) return path;
        }

        throw new DirectoryNotFoundException("No ChocolateRoboticsExpansion/items/partmaps above the test's folder.");
    }
}
