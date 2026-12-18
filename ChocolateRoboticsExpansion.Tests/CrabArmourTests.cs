using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Ogre;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The crab raider armour (docs/armour-models.md): its records and the shipped files they name.
/// </summary>
public sealed class CrabArmourTests
{
    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        CrabArmour.AddTo(file);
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

    public static TheoryData<string, AttachSlot> Pieces => new()
    {
        { CrabArmour.ChestId, AttachSlot.Body }, { CrabArmour.HelmId, AttachSlot.Hat }, { CrabArmour.LegsId, AttachSlot.Legs },
    };

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Each_piece_is_worn_in_its_slot_and_covers_something(string id, AttachSlot slot)
    {
        var armour = ArmourData.From(Loaded().Find(id)!);
        Assert.Equal((int)slot, armour.Slot);
        Assert.NotEmpty(armour.Coverage);
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Its_textures_are_shipped(string id, AttachSlot _)
    {
        var db = Loaded();
        var look = db.Find(Assert.Single(db.Find(id)!.GetReferences("material")).TargetStringId)!;
        Assert.True(File.Exists(Shipped(look.GetPath("texture map"))));
        Assert.True(File.Exists(Shipped(look.GetPath("normal map"))));
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Its_meshes_hang_on_each_skeleton_and_every_vertex_has_at_most_four_bones(string id, AttachSlot _)
    {
        foreach (var (field, skeleton) in new[] { ("mesh", "male_skeleton.skeleton"), ("mesh female", "female_skeleton.skeleton") })
        {
            var mesh = OgreMeshReader.ReadFile(Shipped(Loaded().Find(id)!.GetPath(field)));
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
}
