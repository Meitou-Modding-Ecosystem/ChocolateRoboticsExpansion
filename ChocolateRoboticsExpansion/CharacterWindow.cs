using System.Globalization;
using System.Xml.Linq;
using Meitou.Content;
using Meitou.Modding;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Room in the character window for Extra Inventory Sections' slots and this mod's (docs/exoskeletons.md "Slots"). That mod's places lie on
/// ours and on the backpack grid's title, so with it the window is the game's with a band added below, and every extra slot in it.
/// </summary>
public static class CharacterWindow
{
    const string Layout = "Kenshi_InventoryCharacterWindow.layout";

    /// <summary>
    /// The assembly of Extra Inventory Sections' Meitou port.
    /// </summary>
    const string ExtraSections = "ExtraInventorySections";

    /// <summary>
    /// The height added, and that of the window's inside before it, in layout pixels at UI scale 1.
    /// </summary>
    const float Added = 112, Inside = 573;

    /// <summary>
    /// Where the panel's inside starts, from the window's top-left corner, and how wide it is.
    /// </summary>
    const float Left = 3, Top = 41, Width = 487;

    /// <summary>
    /// Each section's box, from the window's top-left corner: Extra Inventory Sections' five (its eyes, belt and hat stacked), then ours.
    /// </summary>
    public static readonly (string Section, float X, float Y, float W, float H)[] Places =
    [
        ("eyes_eyes", 20, 630, 72, 24), ("eyes_belts", 20, 657, 72, 24), ("eyes_hats", 20, 684, 72, 24), ("gloves", 125, 630, 48, 48),
        ("neck", 210, 630, 48, 48), ("cre_exohands", 300, 630, 48, 48), ("cre_exoboots", 395, 630, 48, 48),
    ];

    /// <summary>
    /// Replaces the character window when Extra Inventory Sections runs. A mod earlier in the load order that replaces it keeps its own.
    /// </summary>
    public static void Add(ModContext c)
    {
        if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == ExtraSections)) return;
        if (GameInstall.Locate() is not { } install) return;

        try
        {
            string source = Path.Combine(install.DataDirectory, "gui", "layout", Layout);
            string copy = Path.Combine(Path.GetTempPath(), "cre-" + Layout);
            File.WriteAllText(copy, WithBand(File.ReadAllText(source)));
            c.AddLayoutReplacement(Layout, copy);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            c.Log($"character window left as it is: {e.Message}");
        }
    }

    /// <summary>
    /// <paramref name="layout"/>, the game's character window, made taller, with every widget at its old place and size and an empty widget
    /// named after each section of <see cref="Places"/>: the game puts the mod slot of that name where it is.
    /// </summary>
    public static string WithBand(string layout)
    {
        var document = XDocument.Parse(layout);
        var window = document.Root!.Elements("Widget").First(w => (string?)w.Attribute("type") == "Window");
        var panel = window.Elements("Widget").First();

        // positions are fractions of the parent: the window grows, so its panel's children shrink by as much
        Scale(window, 3, (Inside + 45 + Added) / (Inside + 45));
        float shrink = Inside / (Inside + Added);
        foreach (var child in panel.Elements("Widget"))
        {
            Scale(child, 1, shrink);
            Scale(child, 3, shrink);
        }

        foreach (var (section, x, y, w, h) in Places)
        {
            panel.Add(new XElement("Widget", new XAttribute("type", "Widget"), new XAttribute("skin", "PanelEmpty"),
                new XAttribute("position_real", Join([(x - Left) / Width, (y - Top) / (Inside + Added), w / Width, h / (Inside + Added)])),
                new XAttribute("name", section)));
        }

        return document.ToString();
    }

    static void Scale(XElement widget, int part, float by)
    {
        if (widget.Attribute("position_real") is not { } position) return;

        var parts = position.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        parts[part] *= by;
        position.Value = Join(parts);
    }

    static string Join(float[] parts) => string.Join(' ', parts.Select(v => v.ToString("0.######", CultureInfo.InvariantCulture)));
}
