using Meitou.Data.Ogre;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Worn body armour bound with the Kenshi tab carries no weight on the neck or head (docs/armour-models.md), or turning the head bends it at
/// the collar.
/// </summary>
public sealed class ArmourNeckWeightTests
{
    /// <summary>
    /// The handles of <c>Bip01 Neck</c> and <c>Bip01 Head</c>, the same in the game's male and female skeletons.
    /// </summary>
    const ushort Neck = 20, Head = 21;

    public static TheoryData<string> Meshes => new()
    {
        "spike/cre_spike_cuirass", "spike/cre_spike_greaves", "hatamoto/cre_hatamoto_cuirass", "hatamoto/cre_hatamoto_greaves",
        "chosenplate/cre_chosenplate_cuirass", "chosenplate/cre_chosenplate_greaves", "holyredeemer/cre_holyredeemer_cuirass",
        "holyredeemer/cre_holyredeemer_greaves", "holyredeemer/cre_unholydefiler_cuirass", "holyredeemer/cre_unholydefiler_greaves",
    };

    [Theory]
    [MemberData(nameof(Meshes))]
    public void Has_no_weight_on_the_neck_or_head(string piece)
    {
        foreach (string sex in (ReadOnlySpan<string>)["male", "female"])
        {
            var mesh = OgreMeshReader.Read(File.ReadAllBytes(Path.Combine(ItemsFolder(), $"{piece}_{sex}.mesh")));
            var weights = mesh.BoneAssignments.Concat(mesh.SubMeshes.SelectMany(s => s.BoneAssignments)).ToList();

            Assert.NotEmpty(weights);
            Assert.DoesNotContain(weights, w => w.BoneIndex is Neck or Head && w.Weight > 0);
        }
    }

    /// <summary>
    /// The mod's items folder, found up from the test's output folder.
    /// </summary>
    static string ItemsFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "items");
            if (Directory.Exists(path)) return path;
        }

        throw new DirectoryNotFoundException("No ChocolateRoboticsExpansion/items above the test's folder.");
    }
}
