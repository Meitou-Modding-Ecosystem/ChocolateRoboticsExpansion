using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Ogre;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The tentacle arms (docs/limb-models.md): their records and the shipped files they name.
/// </summary>
public sealed class TentacleArmTests
{
    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        TentacleArm.AddTo(file);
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

    [Fact]
    public void There_is_one_for_each_side()
    {
        var db = Loaded();
        Assert.Equal(1, LimbReplacement.From(db.Find(TentacleArm.RightId)!).LimbSlot);
        Assert.Equal(0, LimbReplacement.From(db.Find(TentacleArm.LeftId)!).LimbSlot);
    }

    [Fact]
    public void Their_textures_are_shipped()
    {
        var db = Loaded();
        var look = db.Find(Assert.Single(db.Find(TentacleArm.RightId)!.GetReferences("material")).TargetStringId)!;
        Assert.True(File.Exists(Shipped(look.GetPath("texture map"))));
        Assert.True(File.Exists(Shipped(look.GetPath("normal map"))));
    }

    [Theory]
    [InlineData(false, "mesh", "male_skeleton.skeleton")]
    [InlineData(false, "mesh female", "female_skeleton.skeleton")]
    [InlineData(true, "mesh", "male_skeleton.skeleton")]
    [InlineData(true, "mesh female", "female_skeleton.skeleton")]
    public void Each_mesh_hangs_on_its_side_and_every_vertex_has_at_most_four_bones(bool left, string field, string skeleton)
    {
        var mesh = OgreMeshReader.ReadFile(Shipped(Loaded().Find(left ? TentacleArm.LeftId : TentacleArm.RightId)!.GetPath(field)));
        Assert.Equal(skeleton, mesh.SkeletonName);
        var part = Assert.Single(mesh.SubMeshes);
        Assert.All(part.VertexData!.ReadPositions()!, v => Assert.True(left ? v.X > 0 : v.X < 0));

        var bones = part.BoneAssignments.ToLookup(b => b.VertexIndex);
        for (uint v = 0; v < part.VertexData!.VertexCount; v++)
        {
            Assert.InRange(bones[v].Count(), 1, 4);
            Assert.Equal(1, bones[v].Sum(b => b.Weight), 3);
        }
    }
}
