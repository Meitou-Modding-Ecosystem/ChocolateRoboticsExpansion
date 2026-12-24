using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using System.Numerics;
using Meitou.Data.Ogre;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The Holy Redeemer and Unholy Defiler armour (docs/armour-models.md): one powered armour in two finishes, unlocked like the Hatamoto's with the
/// power armour bench.
/// </summary>
public sealed class RedeemerArmourTests
{
    /// <summary>
    /// Each Holy Redeemer piece's id with its Unholy Defiler counterpart's: cuirass, helm, greaves, boots.
    /// </summary>
    static readonly (string Redeemer, string Defiler)[] Pairs =
    [
        (RedeemerArmour.RedeemerCuirassId, RedeemerArmour.DefilerCuirassId), (RedeemerArmour.RedeemerHelmId, RedeemerArmour.DefilerHelmId),
        (RedeemerArmour.RedeemerGreavesId, RedeemerArmour.DefilerGreavesId), (RedeemerArmour.RedeemerBootsId, RedeemerArmour.DefilerBootsId),
    ];

    /// <summary>
    /// Every piece of both sets.
    /// </summary>
    static readonly string[] All = [.. Pairs.Select(p => p.Redeemer), .. Pairs.Select(p => p.Defiler)];

    static GameDatabase Loaded()
    {
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, new GameDatabase());
        RedeemerArmour.AddTo(file, new GameDatabase());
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

    /// <summary>
    /// The material a piece names.
    /// </summary>
    static GameRecord Look(GameDatabase db, GameRecord piece) => db.Find(Assert.Single(piece.GetReferences("material")).TargetStringId)!;

    public static TheoryData<string, AttachSlot, string> Pieces => new()
    {
        { RedeemerArmour.RedeemerCuirassId, AttachSlot.Body, "Holy Redeemer Cuirass" }, { RedeemerArmour.RedeemerHelmId, AttachSlot.Hat, "Holy Redeemer Helm" },
        { RedeemerArmour.RedeemerGreavesId, AttachSlot.Legs, "Holy Redeemer Greaves" }, { RedeemerArmour.RedeemerBootsId, AttachSlot.Boots, "Holy Redeemer Boots" },
        { RedeemerArmour.DefilerCuirassId, AttachSlot.Body, "Unholy Defiler Cuirass" }, { RedeemerArmour.DefilerHelmId, AttachSlot.Hat, "Unholy Defiler Helm" },
        { RedeemerArmour.DefilerGreavesId, AttachSlot.Legs, "Unholy Defiler Greaves" }, { RedeemerArmour.DefilerBootsId, AttachSlot.Boots, "Unholy Defiler Boots" },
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
        var look = Look(db, record);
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
    public void The_two_sets_have_the_same_stats_and_differ_only_in_their_look()
    {
        var db = Loaded();
        foreach (var (redeemer, defiler) in Pairs)
        {
            GameRecord a = db.Find(redeemer)!, b = db.Find(defiler)!;
            Assert.Equal(a.Ints.OrderBy(kv => kv.Key), b.Ints.OrderBy(kv => kv.Key));
            Assert.Equal(a.Floats.OrderBy(kv => kv.Key), b.Floats.OrderBy(kv => kv.Key));
            Assert.Equal(a.Bools.OrderBy(kv => kv.Key), b.Bools.OrderBy(kv => kv.Key));
            Assert.Equal(a.GetString("hide body"), b.GetString("hide body"));
            Assert.Equal(a.GetReferences("part coverage").Select(r => (r.TargetStringId, r.Values)), b.GetReferences("part coverage").Select(r => (r.TargetStringId, r.Values)));
            Assert.NotEqual(Look(db, a).GetPath("texture map"), Look(db, b).GetPath("texture map"));
        }
    }

    [Fact]
    public void The_cuirasses_hide_the_trunk_and_arms_and_the_greaves_the_thighs_and_shins_and_neither_the_hips()
    {
        var db = Loaded();
        foreach (var (redeemer, defiler) in Pairs)
            foreach (string id in new[] { redeemer, defiler })
            {
                var piece = db.Find(id)!;
                Assert.Equal(0, piece.GetInt("hide parts") & HiddenBodies.Hips);
                Assert.DoesNotContain("pelvis", piece.GetString("hide body") ?? "");
            }

        foreach (string cuirass in new[] { RedeemerArmour.RedeemerCuirassId, RedeemerArmour.DefilerCuirassId })
        {
            Assert.Equal(HiddenBodies.Cuirass, db.Find(cuirass)!.GetInt("hide parts"));
            Assert.Equal("trunk, left upper arm, right upper arm, left forearm, right forearm", db.Find(cuirass)!.GetString("hide body"));
        }

        foreach (string greaves in new[] { RedeemerArmour.RedeemerGreavesId, RedeemerArmour.DefilerGreavesId })
        {
            Assert.Equal(0, db.Find(greaves)!.GetInt("hide parts"));
            Assert.Equal("left thigh, right thigh, left shin, right shin", db.Find(greaves)!.GetString("hide body"));
        }

        foreach (string other in new[] { RedeemerArmour.RedeemerHelmId, RedeemerArmour.DefilerHelmId, RedeemerArmour.RedeemerBootsId, RedeemerArmour.DefilerBootsId })
        {
            Assert.Equal(0, db.Find(other)!.GetInt("hide parts"));
            Assert.True(string.IsNullOrEmpty(db.Find(other)!.GetString("hide body")));
        }

        Assert.True(db.Find(RedeemerArmour.RedeemerHelmId)!.GetBool("hide hair"));
        Assert.True(db.Find(RedeemerArmour.RedeemerHelmId)!.GetBool("hide beard"));
    }

    [Fact]
    public void The_boots_wear_the_Hatamoto_boots_meshes_and_normal_map_in_their_own_colours()
    {
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, new GameDatabase());
        HatamotoArmour.AddTo(file, new GameDatabase());
        RedeemerArmour.AddTo(file, new GameDatabase());
        var db = new GameDatabase();
        db.Apply(file, RoboticsData.FileName);
        var hatamoto = db.Find(HatamotoArmour.BootsId)!;

        foreach (string id in new[] { RedeemerArmour.RedeemerBootsId, RedeemerArmour.DefilerBootsId })
        {
            var boots = db.Find(id)!;
            Assert.Equal(hatamoto.GetPath("mesh"), boots.GetPath("mesh"));
            Assert.Equal(hatamoto.GetPath("mesh female"), boots.GetPath("mesh female"));
            Assert.Equal(Look(db, hatamoto).GetPath("normal map"), Look(db, boots).GetPath("normal map"));
            Assert.NotEqual(Look(db, hatamoto).GetPath("texture map"), Look(db, boots).GetPath("texture map"));
        }
    }

    [Fact]
    public void The_power_armour_bench_s_research_unlocks_them_and_the_bench_makes_them()
    {
        var db = Loaded();
        var research = db.Find(PowerArmourBench.ResearchId)!;
        Assert.Equal(All.Order(), research.GetReferences("enable armour").Select(r => r.TargetStringId).Order());
        Assert.Equal(PowerArmourBench.Id, Assert.Single(research.GetReferences("enable buildings")).TargetStringId);
        var crafts = db.Find(PowerArmourBench.FunctionalityId)!.GetReferences("armour crafts").Select(r => r.TargetStringId).ToHashSet();
        Assert.Subset(crafts, All.ToHashSet());
        // No research of their own: nothing else unlocks them.
        Assert.DoesNotContain(db.OfType(FcsRecordType.Research).Where(r => r.StringId != PowerArmourBench.ResearchId),
            r => r.GetReferences("enable armour").Any(e => All.Contains(e.TargetStringId)));
    }

    /// <summary>
    /// The handles of the pelvis and the thighs, the same in the game's male and female skeletons.
    /// </summary>
    const ushort Pelvis = 1, LeftThigh = 2, RightThigh = 7;

    [Fact]
    public void Each_cuirass_s_tabard_hangs_as_a_strip_LEAF_swings_pinned_on_the_pelvis_with_both_thighs_at_its_hem()
    {
        var db = Loaded();
        foreach (string id in (ReadOnlySpan<string>)[RedeemerArmour.RedeemerCuirassId, RedeemerArmour.DefilerCuirassId])
            foreach (string field in (ReadOnlySpan<string>)["mesh", "mesh female"])
            {
                var part = Assert.Single(OgreMeshReader.ReadFile(Shipped(db.Find(id)!.GetPath(field))).SubMeshes);
                var at = part.VertexData!.ReadPositions()!;
                var bones = part.BoneAssignments.Where(b => b.Weight > 0).ToLookup(b => b.VertexIndex, b => b.BoneIndex);
                // The tabard is the piece that hangs lowest. LEAF (AutoRig.h, Loosen) swings a piece of an armour as a strip, the plates staying
                // still with no leaf.json, when its bind-pose box is at least 0.6 tall and 2.5 times as tall as its larger side across, its
                // thinner side under 0.8, and it has under a third of the mesh's vertices; kept here with 3% to spare.
                var tabard = Islands(at, part.Indices.Indices).MinBy(p => p.Min(v => at[v].Y))!;
                float bottom = tabard.Min(v => at[v].Y), height = tabard.Max(v => at[v].Y) - bottom;
                float wide = tabard.Max(v => at[v].X) - tabard.Min(v => at[v].X), deep = tabard.Max(v => at[v].Z) - tabard.Min(v => at[v].Z);
                Assert.True(height >= 0.6f && height >= 2.5f * 1.03f * MathF.Max(wide, deep) && MathF.Min(wide, deep) < 0.8f,
                    $"{id} {field}: the tabard is {height:0.000} tall, {wide:0.000} wide and {deep:0.000} deep");
                Assert.True(tabard.Count * 3 < at.Length, $"{id} {field}: the tabard has {tabard.Count} of {at.Length} vertices");
                // Its top rides the pelvis (LEAF pins it there), and its hem blends both thighs across the middle instead of tearing between them.
                Assert.All(tabard.Where(v => at[v].Y > bottom + 0.96f * height), v => Assert.Contains(Pelvis, bones[v]));
                Assert.Contains(tabard.Where(v => at[v].Y < bottom + 0.2f * height), v => bones[v].Contains(LeftThigh) && bones[v].Contains(RightThigh));
            }
    }

    /// <summary>
    /// The mesh's separate pieces, as their vertices: triangles sharing a corner's position (a mesh splits its vertices along UV seams) are one piece.
    /// </summary>
    static List<List<uint>> Islands(Vector3[] at, uint[] indices)
    {
        var place = new Dictionary<(int, int, int), uint>();
        var root = new uint[at.Length];
        for (uint v = 0; v < at.Length; v++)
        {
            var key = ((int)MathF.Round(at[v].X * 1e4f), (int)MathF.Round(at[v].Y * 1e4f), (int)MathF.Round(at[v].Z * 1e4f));
            root[v] = place.TryGetValue(key, out uint first) ? first : place[key] = v;
        }

        uint Find(uint v) => root[v] == v ? v : root[v] = Find(root[v]);
        for (int i = 0; i < indices.Length; i += 3)
        {
            uint a = Find(indices[i]);
            root[Find(indices[i + 1])] = a;
            root[Find(indices[i + 2])] = a;
        }

        return [.. Enumerable.Range(0, at.Length).Select(v => (uint)v).GroupBy(Find).Select(g => g.ToList())];
    }

    [Fact]
    public void Both_cuirasses_are_exoskeletons()
    {
        Assert.True(ExoskeletonSystem.IsSuit(RedeemerArmour.RedeemerCuirassId));
        Assert.True(ExoskeletonSystem.IsSuit(RedeemerArmour.DefilerCuirassId));
        Assert.False(ExoskeletonSystem.IsSuit(RedeemerArmour.RedeemerGreavesId));
        Assert.False(ExoskeletonSystem.IsSuit(RedeemerArmour.DefilerGreavesId));
    }

    [Fact]
    public void Its_records_are_numbered_inside_the_mod_s_block_and_clash_with_no_other_record()
    {
        var db = new GameDatabase();
        var (ours, _) = RoboticsData.Build(db, RoboticsMod.Catalogue(), _ => false);
        UpgradeData.AddTo(ours, db, true);
        Assert.Equal(ours.Records.Count, ours.Records.Select(r => r.StringId).Distinct().Count());
        foreach (string id in All)
        {
            Assert.Contains(ours.Records, r => r.StringId == id);
            Assert.InRange(int.Parse(id[..id.IndexOf('-')]), 4000, 4999);
        }
    }
}
