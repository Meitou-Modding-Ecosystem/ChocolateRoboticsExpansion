using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Ogre;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The Hatamoto armour (docs/armour-models.md): the default powered armour, unlocked with the power armour bench.
/// </summary>
public sealed class HatamotoArmourTests
{
    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, new GameDatabase());
        HatamotoArmour.AddTo(file, new GameDatabase());
        var db = new GameDatabase();
        db.Apply(file, RoboticsData.FileName);
        return db;
    }

    /// <summary>
    /// The file a record names, in the repo.
    /// </summary>
    static string Shipped(string named)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "items"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, named[@".\mods\".Length..].Replace('\\', Path.DirectorySeparatorChar));
    }

    public static TheoryData<string, AttachSlot, string> Pieces => new()
    {
        { HatamotoArmour.CuirassId, AttachSlot.Body, "Hatamoto Cuirass" }, { HatamotoArmour.HelmId, AttachSlot.Hat, "Hatamoto Helm" },
        { HatamotoArmour.GreavesId, AttachSlot.Legs, "Hatamoto Greaves" }, { HatamotoArmour.BootsId, AttachSlot.Boots, "Hatamoto Boots" },
    };

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Each_piece_is_named_worn_in_its_slot_and_covers_something(string id, AttachSlot slot, string name)
    {
        var record = Loaded().Find(id)!;
        Assert.Equal(name, record.Name);
        var armour = ArmourData.From(record);
        Assert.Equal((int)slot, armour.Slot);
        Assert.NotEmpty(armour.Coverage);
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Its_textures_and_meshes_are_shipped_and_every_vertex_has_at_most_four_bones(string id, AttachSlot _, string name)
    {
        var db = Loaded();
        var record = db.Find(id)!;
        Assert.Equal(name, record.Name);
        var look = db.Find(Assert.Single(record.GetReferences("material")).TargetStringId)!;
        Assert.True(File.Exists(Shipped(look.GetPath("texture map"))));
        Assert.True(File.Exists(Shipped(look.GetPath("normal map"))));
        foreach (var (field, skeleton) in new[] { ("mesh", "male_skeleton.skeleton"), ("mesh female", "female_skeleton.skeleton") })
        {
            var mesh = OgreMeshReader.ReadFile(Shipped(record.GetPath(field)));
            Assert.Equal(skeleton, mesh.SkeletonName);
            var part = Assert.Single(mesh.SubMeshes);
            var bones = part.BoneAssignments.ToLookup(b => b.VertexIndex);
            for (uint v = 0; v < part.VertexData!.VertexCount; v++)
            {
                Assert.InRange(bones[v].Count(), 1, 4);
                Assert.Equal(1, bones[v].Sum(b => b.Weight), 3);
            }
        }
    }

    [Fact]
    public void The_cuirass_hides_the_trunk_and_arms_and_the_greaves_the_legs_and_hips()
    {
        var db = Loaded();
        Assert.Equal(HiddenBodies.Cuirass, db.Find(HatamotoArmour.CuirassId)!.GetInt("hide parts"));
        Assert.Equal(HiddenBodies.Hips, db.Find(HatamotoArmour.GreavesId)!.GetInt("hide parts"));
        Assert.Equal(HiddenBodies.LegRegions, db.Find(HatamotoArmour.GreavesId)!.GetString("hide body"));
        Assert.Equal(0, db.Find(HatamotoArmour.HelmId)!.GetInt("hide parts"));
        Assert.Equal(0, db.Find(HatamotoArmour.BootsId)!.GetInt("hide parts"));
    }

    [Fact]
    public void The_power_armour_bench_s_research_unlocks_them_and_the_bench_makes_them()
    {
        var db = Loaded();
        string[] pieces = [HatamotoArmour.CuirassId, HatamotoArmour.HelmId, HatamotoArmour.GreavesId, HatamotoArmour.BootsId];
        var research = db.Find(PowerArmourBench.ResearchId)!;
        Assert.Equal(pieces, research.GetReferences("enable armour").Select(r => r.TargetStringId));
        Assert.Equal(PowerArmourBench.Id, Assert.Single(research.GetReferences("enable buildings")).TargetStringId);
        var crafts = db.Find(PowerArmourBench.FunctionalityId)!.GetReferences("armour crafts").Select(r => r.TargetStringId).ToHashSet();
        Assert.Subset(crafts, pieces.ToHashSet());
        // No research of its own: nothing else unlocks them.
        Assert.DoesNotContain(db.OfType(FcsRecordType.Research).Where(r => r.StringId != PowerArmourBench.ResearchId),
            r => r.GetReferences("enable armour").Any(e => pieces.Contains(e.TargetStringId)));
    }

    [Fact]
    public void The_cuirass_is_an_exoskeleton()
    {
        Assert.True(ExoskeletonSystem.IsSuit(HatamotoArmour.CuirassId));
        Assert.False(ExoskeletonSystem.IsSuit(HatamotoArmour.GreavesId));
    }
}
