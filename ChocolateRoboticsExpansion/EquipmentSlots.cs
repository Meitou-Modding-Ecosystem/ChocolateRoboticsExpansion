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
    /// The data files of mods that add a section for the neck slot themselves, whatever the load order: Extra Inventory Sections (which does not
    /// start when the slot is taken) and The Wasteland Remembers.
    /// </summary>
    static readonly string[] NeckOwners = ["ExtraInventorySections.mod", "LivingWasteland.mod"];

    /// <summary>
    /// Adds the hands and boots slots, and a neck slot unless another mod has one (the eye then goes in that one).
    /// </summary>
    public static void Add(ModContext c)
    {
        c.AddEquipmentSlot(new ModSlot("cre_exohands", Hands, 2, 2, 298, Top) { Label = "EXOHANDS" });
        c.AddEquipmentSlot(new ModSlot("cre_exoboots", Boots, 2, 2, 434, Top) { Label = "EXOBOOTS" });
        if (NeedsNeck(c.Data.Files, ModSlots.SectionOf(Neck))) c.AddEquipmentSlot(new ModSlot("cre_neck", Neck, 2, 2, 366, Top) { Label = "NECK" });
    }

    /// <summary>
    /// Whether the neck slot is this mod's to add: no section has it yet (<paramref name="taken"/>) and no loaded file's mod will claim it.
    /// </summary>
    public static bool NeedsNeck(IEnumerable<string> files, string? taken) =>
        taken is null && !files.Any(f => NeckOwners.Contains(Path.GetFileName(f.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase));
}
