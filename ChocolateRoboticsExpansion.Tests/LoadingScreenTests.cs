namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The mod's loading screen pictures (docs/loading-screens.md): the engine adds every <c>loading_screen*.dds</c> of a mod's folders to the Meitou
/// loading screen and gives the mod a switch for them on the Mods page, so each must keep that name, be a real DDS and fill a 16:9 screen.
/// </summary>
public sealed class LoadingScreenTests
{
    [Fact]
    public void The_mod_ships_its_pictures()
    {
        var names = Pictures().Select(Path.GetFileName).ToArray();

        Assert.Contains("loading_screen_cre_crab.dds", names);
        Assert.Contains("loading_screen_cre_giant.dds", names);
    }

    [Fact]
    public void Every_picture_is_a_16_by_9_dds()
    {
        foreach (string picture in Pictures())
        {
            byte[] head = File.ReadAllBytes(picture)[..20];
            int height = BitConverter.ToInt32(head, 12);
            int width = BitConverter.ToInt32(head, 16);

            Assert.Equal("DDS ", System.Text.Encoding.ASCII.GetString(head, 0, 4));
            Assert.Equal(width * 9, height * 16);
        }
    }

    /// <summary>
    /// The <c>loading_screen*.dds</c> files of the mod's <c>items/gui</c> folder.
    /// </summary>
    static string[] Pictures() => Directory.GetFiles(Path.Combine(ModFolder(), "items", "gui"), "loading_screen*.dds");

    /// <summary>
    /// The repo's mod folder: the first ChocolateRoboticsExpansion/meitou.json found walking up from the test's output folder.
    /// </summary>
    static string ModFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "meitou.json");
            if (File.Exists(path)) return Path.GetDirectoryName(path)!;
        }

        throw new DirectoryNotFoundException("No ChocolateRoboticsExpansion folder above " + AppContext.BaseDirectory);
    }
}
