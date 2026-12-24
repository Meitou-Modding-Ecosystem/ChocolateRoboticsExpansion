using System.Text.RegularExpressions;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The mod's own equipment slot numbers against the README's "Equipment slots" table, which GutenStructure's registry mirrors: a slot number
/// is claimed among every loaded mod, so each one the mod adds must be listed.
/// </summary>
public sealed partial class EquipmentSlotTests
{
    /// <summary>
    /// A row of the table: the slot number and its section name.
    /// </summary>
    [GeneratedRegex(@"^\| (\d+) \| `([^`]+)` \|", RegexOptions.Multiline)]
    private static partial Regex Row();

    [Fact]
    public void Every_own_slot_is_listed_with_its_section()
    {
        var listed = Listed();

        Assert.Equal("cre_exohands", listed.GetValueOrDefault(EquipmentSlots.Hands));
        Assert.Equal("cre_exoboots", listed.GetValueOrDefault(EquipmentSlots.Boots));
        Assert.Equal(2, listed.Count);
    }

    /// <summary>
    /// The README's listed slots, by number.
    /// </summary>
    static Dictionary<int, string> Listed() =>
        Row().Matches(Section()).ToDictionary(m => int.Parse(m.Groups[1].Value), m => m.Groups[2].Value);

    /// <summary>
    /// The README's "Equipment slots" section.
    /// </summary>
    static string Section()
    {
        string text = File.ReadAllText(ReadmePath());
        int start = text.IndexOf("\n## Equipment slots", StringComparison.Ordinal);
        Assert.True(start >= 0, "The README has no '## Equipment slots' section (GutenStructure docs/numbers.md).");

        int end = text.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }

    /// <summary>
    /// The README above the test's folder.
    /// </summary>
    static string ReadmePath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "README.md");
            if (File.Exists(path)) return path;
        }

        throw new FileNotFoundException("No README.md above " + AppContext.BaseDirectory);
    }
}
