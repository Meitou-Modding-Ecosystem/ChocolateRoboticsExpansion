using Meitou.Data.Fcs;
using Meitou.Modding;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The body hidden under powered armour, which keeps its model's own size (docs/armour-models.md, "Hidden bodies"): each race whose part map is
/// still the game's gets ours for its body mesh (items/partmaps, made by <c>ArmourImport partmaps</c>), which adds <see cref="Upper"/> (trunk and
/// arms), <see cref="Hips"/>, <see cref="Wrists"/> (the forearms' ends) and <see cref="Legs"/> (thighs and shins) to the game's regions. The head,
/// neck, hands, ankles and feet are never hidden.
/// </summary>
public static class HiddenBodies
{
    /// <summary>
    /// The part bits our maps add.
    /// </summary>
    public const int Hips = 0x10, Wrists = 0x80, Upper = 0x100, Legs = 0x200;

    /// <summary>
    /// What a cuirass with bracers hides: the trunk and the arms to the hands, with the game's own regions (chest, shoulders, hip band). The
    /// pelvis (<see cref="Hips"/>) is left to the greaves, so a cuirass worn without them leaves no gap above the legs; a cuirass whose own
    /// mesh covers the pelvis adds it.
    /// </summary>
    public const int Cuirass = 7 | Upper | Wrists;

    /// <summary>
    /// Where a record names the maps from.
    /// </summary>
    const string Maps = @".\mods\ChocolateRoboticsExpansion\items\partmaps\";

    /// <summary>
    /// Points each race with the game's part map, and a body mesh we have a map for, at ours.
    /// </summary>
    public static void Apply(ModDataContext c)
    {
        string folder = Path.Combine(c.Folder, "items", "partmaps");
        var ours = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.png").Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];
        int edited = 0;
        foreach (var race in c.Data.OfType(FcsRecordType.Race).ToList())
        {
            FcsRecord? edit = null;
            foreach (string sex in (ReadOnlySpan<string>)["male", "female"])
            {
                string map = Path.GetFileNameWithoutExtension(race.GetPath($"part map {sex}").Replace('\\', '/'));
                string mesh = Path.GetFileNameWithoutExtension(race.GetPath($"{sex} mesh").Replace('\\', '/'));
                if (!map.Equals("MaleMask_Default", StringComparison.OrdinalIgnoreCase) && !map.Equals("FemaleMask_Default", StringComparison.OrdinalIgnoreCase))
                    continue;

                string name = $"{mesh}_{map}.png".ToLowerInvariant();
                if (!ours.Contains(name)) continue;

                edit ??= c.Edit(race.StringId);
                edit.Filenames[$"part map {sex}"] = Maps + name;
            }

            if (edit is not null) edited++;
        }

        c.Log($"hidden bodies: {edited} races take our part maps ({ours.Count} maps)");
    }
}
