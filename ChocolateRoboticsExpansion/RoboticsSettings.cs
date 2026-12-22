using Meitou.Modding;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The mod's settings, shown under its row on the Settings screen's Mods page. Each "use ours" switch applies to one source mod's content when
/// that mod is installed too (docs/catalogue.md "Conflicts"); the records are made while the game data loads, so a change takes effect at the
/// next start. Keeps the hidden <see cref="SeenVersion"/> of the What's new window (GutenStructure docs/whats-new.md).
/// </summary>
public sealed class RoboticsSettings
{
    /// <summary>
    /// The hint every "use ours" switch shows.
    /// </summary>
    const string UseOursHint = "When that mod is installed too, its versions are used by default. On: this package's versions are added and"
        + " sold in their place. Takes effect after restarting the game.";

    /// <summary>
    /// Worn exoskeletons raise carrying capacity and strength (docs/exoskeletons.md).
    /// </summary>
    [Setting("Working exoskeletons", Hint = "A worn exoskeleton adds 20% carry weight, and 2 strength for each level of quality (Prototype +2 up to"
        + " Masterwork +12).")]
    public bool WorkingExoskeletons { get; set; } = true;

    /// <summary>
    /// The player's exoskeletons and powered limb chips run on power cores, which are then found and sold (docs/exoskeletons.md "Power cores").
    /// </summary>
    [Setting("Exoskeletons and chips need power cores", Hint = "Your exoskeletons, Shock Palm chips and Overclock chips work only while their wearer"
        + " carries a charged Exosuit Power Core. One core runs one of them for 5 days, and a day longer for each grade above Standard. Found in old tech ruins and sold by mechanical and robotics shops; restart the"
        + " game after changing this for ruins and shops to follow.")]
    public bool PowerCores { get; set; }

    /// <summary>
    /// Use this package's Vanilla Robotics Expansion items over the installed original's.
    /// </summary>
    [Setting("Use ours over Vanilla Robotics Expansion", Hint = UseOursHint)]
    public bool UseOursVre { get; set; }

    /// <summary>
    /// Use this package's Universal Wasteland Expansion limbs (Hive prosthetics, crab limbs) over the installed copies, from UWE or the mods it
    /// took them from (Hive Prosthetics, HTD Crab Raider, FU Crab Raiders), and its vanilla-limb changes while UWE is installed.
    /// </summary>
    [Setting("Use ours over Universal Wasteland Expansion", Hint = UseOursHint)]
    public bool UseOursUwe { get; set; }

    /// <summary>
    /// Use this package's Age of Ashtron limbs (ASH-W and ASH-X series), research and limb bench over the installed original's.
    /// </summary>
    [Setting("Use ours over Age of Ashtron", Hint = UseOursHint)]
    public bool UseOursAsh { get; set; }

    /// <summary>
    /// Use this package's Bionic Arm limbs and research over the installed original's.
    /// </summary>
    [Setting("Use ours over Bionic Arm", Hint = UseOursHint)]
    public bool UseOursBionic { get; set; }

    /// <summary>
    /// The mod version whose What's new window the player closed ("" for none). Never shown in the menu.
    /// </summary>
    [Setting("What's new seen at", VisibleWhen = nameof(HideSeenVersion))]
    public string SeenVersion { get; set; } = "";

    /// <summary>
    /// Always false: hides <see cref="SeenVersion"/> from the settings page.
    /// </summary>
    public bool HideSeenVersion => false;

    /// <summary>
    /// The setting key (property name) of a package's "use ours" switch: <c>UseOurs</c> and the key with its first letter upper case.
    /// </summary>
    public static string UseOursKey(string package) => "UseOurs" + char.ToUpperInvariant(package[0]) + package[1..];

    /// <summary>
    /// Whether the player chose the package's version, from the saved settings (mod setting key to invariant text). The data phase has no
    /// settings object, so it reads them as saved.
    /// </summary>
    public static bool UseOurs(IReadOnlyDictionary<string, string>? saved, string package) =>
        saved is not null && saved.TryGetValue(UseOursKey(package), out string? text) && bool.TryParse(text, out bool on) && on;

    /// <summary>
    /// Whether the player turned power cores on, from the saved settings as <see cref="UseOurs"/> reads them.
    /// </summary>
    public static bool PowerCoresOn(IReadOnlyDictionary<string, string>? saved) =>
        saved is not null && saved.TryGetValue(nameof(PowerCores), out string? text) && bool.TryParse(text, out bool on) && on;

    /// <summary>
    /// The mod's saved settings from <c>meitou.user.json</c> (<c>modSettings</c>, mod id to key to text), looked for in <paramref name="folders"/>
    /// in order as the game looks for it (the working directory, then beside the executable); null when there is none or it does not read.
    /// </summary>
    public static Dictionary<string, string>? ReadSaved(string modId, IEnumerable<string> folders)
    {
        string? path = folders.Select(f => Path.Combine(f, "meitou.user.json")).FirstOrDefault(File.Exists);
        if (path is null) return null;

        try
        {
            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            if (!json.RootElement.TryGetProperty("modSettings", out var all) || !all.TryGetProperty(modId, out var mine)
                || mine.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                return null;
            }

            return mine.EnumerateObject().Where(p => p.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                .ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
