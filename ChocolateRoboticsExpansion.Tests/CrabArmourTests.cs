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
        PowerArmourBench.AddTo(file, new GameDatabase());
        CrabArmour.AddTo(file, new GameDatabase());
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

    [Theory]
    [MemberData(nameof(Pieces))]
    public void No_piece_slows_its_wearer_or_their_dodges(string id, AttachSlot _)
    {
        var record = Loaded().Find(id)!;
        Assert.Equal(1, record.GetFloat("athletics mult"));
        Assert.Equal(1, record.GetFloat("dodge mult"));
    }

    [Fact]
    public void The_cuirass_costs_no_attack_and_a_quarter_of_dexterity()
    {
        var record = Loaded().Find(CrabArmour.ChestId)!;
        Assert.Equal(0, record.GetInt("combat attk bonus"));
        Assert.Equal(0.75f, record.GetFloat("dexterity mult"));
    }

    /// <summary>
    /// The price of armour of one class and material type, at any quality, goes with relative price mult x the slot's factor (ItemValue), so five
    /// times the game's crab raider piece's (rebirth.mod: armour 0.8, helmet 1, trousers 0.8 and shoes 0.5 for the greaves) is five times the price.
    /// </summary>
    [Theory]
    [InlineData("chest", 0.8f * 1)]
    [InlineData("helm", 1f * 0.3f)]
    [InlineData("legs", 0.8f * 0.5f + 0.5f * 0.2f)]
    public void Each_piece_costs_five_times_the_game_s_crab_raider_piece(string piece, float game)
    {
        var record = Loaded().Find(piece switch { "chest" => CrabArmour.ChestId, "helm" => CrabArmour.HelmId, _ => CrabArmour.LegsId })!;
        Assert.Equal((3, 3), (record.GetInt("class"), record.GetInt("material type")));
        Assert.Equal(5 * game, record.GetFloat("relative price mult") * Meitou.Data.Gameplay.Economy.ItemValue.SlotFactor(record.GetInt("slot")), 3);
    }

    [Fact]
    public void Each_piece_is_made_of_armour_plating_and_skeleton_muscle_at_the_power_armour_bench_after_its_research()
    {
        var game = new FcsFile();
        game.Records.Add(new FcsRecord { StringId = "2296-gamedata.base", Flags = 0x10, Name = "armour plate", RecordType = FcsRecordType.BuildingFunctionality });
        var loaded = new GameDatabase();
        loaded.Apply(game, "gamedata.base");
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, loaded);
        CrabArmour.AddTo(file, loaded);
        loaded.Apply(file, RoboticsData.FileName);

        string[] pieces = [CrabArmour.ChestId, CrabArmour.HelmId, CrabArmour.LegsId, CrabArmour.BootsId];
        foreach (string id in pieces)
            Assert.Equal([CrabArmour.ArmourPlating, CrabArmour.SkeletonMuscle],
                loaded.Find(id)!.GetReferences("ingredients").Select(r => r.TargetStringId));
        Assert.Equal(pieces, loaded.Find(PowerArmourBench.FunctionalityId)!.GetReferences("armour crafts").Select(r => r.TargetStringId));
        Assert.Empty(loaded.Find("2296-gamedata.base")!.GetReferences("armour crafts"));
        var research = loaded.Find(CrabArmour.ResearchId)!;
        Assert.Equal("Powered Armor (Carcinized)", research.Name);
        Assert.Equal(PowerArmourBench.ResearchId, Assert.Single(research.GetReferences("requirements")).TargetStringId);
        Assert.Equal(pieces, research.GetReferences("enable armour").Select(r => r.TargetStringId));
        Assert.Equal([("43951-rebirth.mod", 1), ("43392-changes_otto.mod", 1), ("16855-nodes_otto1.mod", 6)],
            research.GetReferences("cost").Select(r => (r.TargetStringId, r.Values.Value0)));
    }

    /// <summary>
    /// No skin shows through the set: the trunk, arms and legs are hidden, but not the wrists, which its cuffs leave bare (docs/armour-models.md,
    /// "Hidden bodies"); a cuirass with bracers hides those too.
    /// </summary>
    [Fact]
    public void The_cuirass_and_greaves_hide_the_body_under_them_but_not_the_wrists()
    {
        var db = Loaded();
        Assert.Equal(HiddenBodies.Cuirass & ~HiddenBodies.Wrists, db.Find(CrabArmour.ChestId)!.GetInt("hide parts"));
        Assert.Equal(HiddenBodies.Hips, db.Find(CrabArmour.LegsId)!.GetInt("hide parts"));
        Assert.Equal(HiddenBodies.LegRegions, db.Find(CrabArmour.LegsId)!.GetString("hide body"));
        Assert.Equal(0, db.Find(CrabArmour.HelmId)!.GetInt("hide parts"));
    }

    /// <summary>
    /// A game with the Crab Shoes as rebirth.mod leaves them, and the set added.
    /// </summary>
    static GameDatabase WithShoes()
    {
        var game = new FcsFile();
        var shoes = new FcsRecord { StringId = CrabArmour.CrabShoes, Flags = 0x10, Name = "Crab Shoes", RecordType = FcsRecordType.Armour };
        shoes.Ints["slot"] = 9;
        shoes.Ints["class"] = shoes.Ints["material type"] = 3;
        shoes.Ints["level bonus"] = -10;
        shoes.Floats["weight kg"] = 8;
        shoes.Floats["dodge mult"] = 0.8f;
        shoes.Floats["stealth mult"] = 0.2f;
        shoes.Floats["relative price mult"] = 0.5f;
        shoes.Filenames["mesh"] = "crab shoes.mesh";
        shoes.Filenames["mesh female"] = "crab shoes_f.mesh";
        shoes.References["material"] = [new FcsReference("64889-Newwworld.mod", 0, 0, 0)];
        var suit = new FcsRecord { StringId = "64889-Newwworld.mod", Flags = 0x10, Name = "Iron Clad Suit", RecordType = FcsRecordType.MaterialSpecsClothing };
        suit.Ints["material type"] = 2;
        suit.Floats["specular mult"] = 1;
        suit.Filenames["texture map"] = @".\data\items\armour\textures\Tank_Iron-Clad_DIF_HI.dds";
        suit.Filenames["normal map"] = @".\data\items\armour\textures\Tank_Iron-Clad_NML_HI.dds";
        game.Records.Add(suit);
        shoes.References["part coverage"] = [new FcsReference(CrabArmour.LeftLeg, 25, 100, 0), new FcsReference(CrabArmour.RightLeg, 25, 100, 0)];
        shoes.References["goes well with"] = [new FcsReference("64888-Newwworld.mod", 0, 0, 0)];
        game.Records.Add(shoes);
        var db = new GameDatabase();
        db.Apply(game, "Newwworld.mod");
        var file = new FcsFile();
        PowerArmourBench.AddTo(file, db);
        CrabArmour.AddTo(file, db);
        db.Apply(file, RoboticsData.FileName);
        return db;
    }

    [Fact]
    public void The_boots_are_the_game_s_crab_shoes_at_five_times_the_price_keeping_their_dodge_penalty()
    {
        var boots = WithShoes().Find(CrabArmour.BootsId)!;
        Assert.Equal("Crazaku Storm Raider Boots", boots.Name);
        Assert.Equal((9, -10), (boots.GetInt("slot"), boots.GetInt("level bonus")));
        Assert.Equal((8f, 0.8f, 0.2f), (boots.GetFloat("weight kg"), boots.GetFloat("dodge mult"), boots.GetFloat("stealth mult")));
        Assert.Equal(2.5f, boots.GetFloat("relative price mult"), 3);
        Assert.Equal(("crab shoes.mesh", "crab shoes_f.mesh"), (boots.GetPath("mesh"), boots.GetPath("mesh female")));
        var look = WithShoes().Find(Assert.Single(boots.GetReferences("material")).TargetStringId)!;
        Assert.Equal(2, look.GetInt("material type"));
        Assert.Equal(@".\data\items\armour\textures\Tank_Iron-Clad_NML_HI.dds", look.GetPath("normal map"));
        Assert.True(File.Exists(Shipped(look.GetPath("texture map")))); // the colour map with metal soles
        Assert.Equal([25, 25], boots.GetReferences("part coverage").Select(r => r.Values.Value0));
        Assert.Empty(boots.GetReferences("goes well with"));
        Assert.Equal([CrabArmour.ArmourPlating, CrabArmour.SkeletonMuscle], boots.GetReferences("ingredients").Select(r => r.TargetStringId));
        Assert.Equal((int)AttachSlot.Boots, ArmourData.From(boots).Slot);
    }

    [Fact]
    public void Without_the_crab_shoes_the_boots_still_exist_with_their_stats()
    {
        var boots = Loaded().Find(CrabArmour.BootsId)!;
        Assert.Equal((int)AttachSlot.Boots, boots.GetInt("slot"));
        Assert.Equal(0.8f, boots.GetFloat("dodge mult"));
        Assert.NotEmpty(ArmourData.From(boots).Coverage);
        var look = Loaded().Find(Assert.Single(boots.GetReferences("material")).TargetStringId)!;
        Assert.True(File.Exists(Shipped(look.GetPath("texture map"))));
    }
}
