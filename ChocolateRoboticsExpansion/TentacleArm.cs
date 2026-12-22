using GutenStructure.Localisation;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The tentacle arms (docs/limb-models.md): a prosthetic with three tentacles for a hand. Nothing sells or makes it yet.
/// </summary>
public static class TentacleArm
{
    /// <summary>
    /// The record numbers.
    /// </summary>
    const int Right = 4050, Left = 4051, Material = 4052;

    /// <summary>
    /// The start of its files, as a record names them.
    /// </summary>
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\tentacle\cre_tentacle_arm";

    /// <summary>
    /// The arms' record ids.
    /// </summary>
    public static readonly string RightId = RoboticsData.IdOf(Right), LeftId = RoboticsData.IdOf(Left);

    /// <summary>
    /// Each multiplier at the lowest and the highest quality: deft and at home in water, weaker and worse with a crossbow than a Skeleton Arm.
    /// </summary>
    static readonly (string Field, float Low, float High)[] Multipliers =
    [
        ("athletics mult", 1, 1), ("dexterity mult", 0.85f, 1.2f), ("ranged mult", 0.4f, 0.75f), ("stealth mult", 1, 1), ("strength mult", 0.8f, 1.1f),
        ("swimming mult", 1, 1.25f), ("thievery mult", 0.7f, 1.2f),
    ];

    /// <summary>
    /// Adds the arms and their material to <paramref name="file"/>.
    /// </summary>
    internal static void AddTo(FcsFile file)
    {
        var look = UpgradeData.New(Material, FcsRecordType.MaterialSpecsClothing, "Tentacle Arm");
        look.Floats["paint factor 1"] = look.Floats["paint factor 2"] = 0;
        look.Floats["specular mult"] = 1;
        look.Ints["material type"] = 0;
        look.Filenames["texture map"] = Assets + "_d.dds";
        look.Filenames["normal map"] = Assets + "_n.dds";
        look.Filenames["color map"] = "";
        file.Records.Add(look);

        AddArm(file, Right, ModText.Mark("Tentacle Arm (right)"), LimbReplacement.FirstSlot + 1, "_R_", look.StringId);
        AddArm(file, Left, ModText.Mark("Tentacle Arm (left)"), LimbReplacement.FirstSlot, "_L_", look.StringId);
    }

    /// <summary>
    /// Adds the arm for one side: its meshes have <paramref name="mesh"/> in their names.
    /// </summary>
    static void AddArm(FcsFile file, int number, string name, int slot, string mesh, string material)
    {
        var arm = UpgradeData.New(number, FcsRecordType.LimbReplacement, ModText.Get(name));
        foreach (var (field, low, high) in Multipliers)
        {
            arm.Floats[field] = low;
            arm.Floats[field + " 1"] = high;
        }

        foreach (var (field, value) in (ReadOnlySpan<(string, float)>)[("overall mult", 1), ("combat speed mult", 1), ("encumbrance mult", 1),
            ("craft time hrs", 25), ("weight kg", 10), ("offset", 0), ("icon offset H", 0), ("icon offset V", -11), ("icon offset pitch", 90),
            ("icon offset roll", 90), ("icon offset yaw", 0), ("icon zoom", 1.5f)])
            arm.Floats[field] = value;

        foreach (var (field, value) in (ReadOnlySpan<(string, int)>)[("slot", slot), ("HP", 110), ("HP 1", 250),
            ("unarmed damage bonus", 2), ("unarmed damage bonus 1", 7), ("value", 6000), ("value 1", 40000), ("speed limit", 100),
            ("inventory footprint width", 2), ("inventory footprint height", 6)])
            arm.Ints[field] = value;

        arm.Bools["auto icon image"] = arm.Bools["has collision"] = true;
        arm.Strings["description"] = ModText.Get("Braided copper tentacles on a steel frame, under a stitched hide sleeve that straps over the shoulder. Three of them"
            + " make a hand: a soft touch, a strong grip, and quite at home in water.");
        arm.Filenames["mesh"] = Assets + mesh + "male.mesh";
        arm.Filenames["mesh female"] = Assets + mesh + "female.mesh";
        arm.Filenames["icon"] = arm.Filenames["ground mesh"] = arm.Filenames["physics file"] = "";
        arm.References["material"] = [new FcsReference(material, 0, 0, 0)];
        file.Records.Add(arm);
    }
}
