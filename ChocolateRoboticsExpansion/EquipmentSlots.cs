using GutenStructure.Localisation;
using Meitou.Modding;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The equipment slots of the items that leave the belt (docs/exoskeletons.md "Slots"), side by side under the character window's information box.
/// </summary>
public static class EquipmentSlots
{
    /// <summary>
    /// The game's neck slot (ATTACH_NECK), which has no section until a mod adds one.
    /// </summary>
    public const int Neck = 11;

    /// <summary>
    /// The Exohands' slot: a number of this mod's own, so other mods' gloves (slot 10) and theirs stay apart.
    /// </summary>
    public const int Hands = 8141;

    /// <summary>
    /// The Exoboots' slot: a number of this mod's own.
    /// </summary>
    public const int Boots = 8142;

    /// <summary>
    /// The slots' top edge in the character window.
    /// </summary>
    const int Top = 236;

    /// <summary>
    /// The data file of Extra Inventory Sections, which adds a section for the neck slot itself, whatever the load order, and does not start when
    /// the slot is taken.
    /// </summary>
    const string ExtraSections = "ExtraInventorySections.mod";

    /// <summary>
    /// The assembly of The Wasteland Remembers, which adds a section for the neck slot too. Its data file says nothing: the game loads that even
    /// when it refuses the code, as for a Meitou newer than the mod allows, and then nobody adds the slot.
    /// </summary>
    const string WastelandRemembers = "LivingWastelandMeitou";

    /// <summary>
    /// Adds the hands and boots slots, and a neck slot unless another mod has one (the eye then goes in that one).
    /// </summary>
    public static void Add(ModContext c)
    {
        c.AddEquipmentSlot(new ModSlot("cre_exohands", Hands, 2, 2, 298, Top) { Label = ModText.Get("EXOHANDS") });
        c.AddEquipmentSlot(new ModSlot("cre_exoboots", Boots, 2, 2, 434, Top) { Label = ModText.Get("EXOBOOTS") });
        if (NeedsNeck(c.Data.Files, CodeLoaded(), ModSlots.SectionOf(Neck))) c.AddEquipmentSlot(new ModSlot("cre_neck", Neck, 2, 2, 366, Top) { Label = ModText.Get("NECK") });
    }

    /// <summary>
    /// Whether the neck slot is this mod's to add: no section has it yet (<paramref name="taken"/>) and no mod among the data <paramref name="files"/> and the
    /// loaded <paramref name="assemblies"/> will claim it.
    /// </summary>
    public static bool NeedsNeck(IEnumerable<string> files, IEnumerable<string?> assemblies, string? taken) =>
        taken is null && !assemblies.Contains(WastelandRemembers, StringComparer.OrdinalIgnoreCase)
        && !files.Any(f => string.Equals(Path.GetFileName(f.Replace('\\', '/')), ExtraSections, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The names of the loaded assemblies. The game loads every code mod's before it starts the first mod, and none of a mod it refuses by version.
    /// </summary>
    static IEnumerable<string?> CodeLoaded() => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name);
}
