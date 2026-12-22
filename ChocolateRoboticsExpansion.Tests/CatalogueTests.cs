using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The embedded catalogue and the records the data phase makes from it, on synthetic game data.
/// </summary>
public sealed class CatalogueTests
{
    /// <summary>
    /// The repo's mod folder: the first ChocolateRoboticsExpansion/meitou.json found walking up from the test's output folder.
    /// </summary>
    static string ModFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "meitou.json");
            if (File.Exists(path)) return Path.GetDirectoryName(path)!;
        }

        throw new DirectoryNotFoundException("No ChocolateRoboticsExpansion folder above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// A record as a data file holds one.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// The game records the catalogue names (vendor lists, bench, research, materials, ...), each a stub of its type, plus <paramref name="extra"/>.
    /// </summary>
    static GameDatabase Game(params FcsRecord[] extra)
    {
        var file = new FcsFile();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var package in RoboticsMod.Catalogue())
        {
            foreach (var edit in package.Edits)
            {
                if (ids.Add(edit.Target!)) file.Records.Add(Rec(edit.Target!, Enum.Parse<FcsRecordType>(edit.Type), edit.Name));
            }

            foreach (var link in package.Records.SelectMany(r => r.Refs?.Values.AsEnumerable() ?? []).SelectMany(l => l))
            {
                if (!link.To.StartsWith('@') && ids.Add(link.To)) file.Records.Add(Rec(link.To, FcsRecordType.Item, link.To));
            }
        }

        file.Records.AddRange(extra);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    /// <summary>
    /// The game with the data phase's records applied, as the loader merges them.
    /// </summary>
    static GameDatabase Loaded(GameDatabase db, Func<string, bool> useOurs)
    {
        db.Apply(RoboticsData.Build(db, RoboticsMod.Catalogue(), useOurs).File, RoboticsData.FileName);
        return db;
    }

    static CataloguePackage Vre => RoboticsMod.Catalogue().Single(p => p.Key == "vre");

    [Fact]
    public void Every_package_is_embedded_with_unique_record_numbers_inside_its_block()
    {
        var packages = RoboticsMod.Catalogue();
        Assert.Contains(packages, p => p.Key == "vre");

        var numbers = packages.SelectMany(p => p.Records.Select(r => r.Id)).ToList();
        Assert.Equal(numbers.Count, numbers.Distinct().Count());
        foreach (var p in packages) Assert.All(p.Records, r => Assert.InRange(r.Id, p.FirstId, p.FirstId + 999));
    }

    [Fact]
    public void Every_model_the_catalogue_names_ships_in_items()
    {
        string folder = ModFolder();
        const string prefix = @".\mods\ChocolateRoboticsExpansion\";
        var paths = RoboticsMod.Catalogue().SelectMany(p => p.Records).SelectMany(r => r.Files?.Values.AsEnumerable() ?? []).Where(f => f.StartsWith(prefix, StringComparison.Ordinal));

        Assert.All(paths, p => Assert.True(File.Exists(Path.Combine(folder, p[prefix.Length..].Replace('\\', Path.DirectorySeparatorChar))), $"{p} is missing"));
    }

    [Fact]
    public void Without_the_original_installed_every_item_research_and_vendor_entry_is_ours()
    {
        var db = Loaded(Game(), _ => false);

        foreach (var record in Vre.Records) Assert.Equal(record.Name, db.Find(RoboticsData.IdOf(record.Id))?.Name);
        var vendor = db.Find("95829-__december17.mod")!;
        Assert.Contains(vendor.GetReferences("robotics"), r => r.TargetStringId == RoboticsData.IdOf(11));
        Assert.Contains(db.Find("96529-crafting.mod")!.GetReferences("armour crafts"), r => r.TargetStringId == RoboticsData.IdOf(25));
        Assert.Equal(RoboticsData.IdOf(23), Assert.Single(db.Find("96264-__Southern hive.mod")!.GetReferences("vendors")).TargetStringId);
        var research = db.Find(RoboticsData.IdOf(19))!;
        Assert.Equal(6, research.ReferenceCount("enable robotics"));
    }

    [Fact]
    public void Item_values_come_through_as_the_catalogue_has_them()
    {
        var db = Loaded(Game(), _ => false);
        var leg = db.Find(RoboticsData.IdOf(11))!;

        Assert.Equal(FcsRecordType.LimbReplacement, leg.Type);
        Assert.Equal(53, leg.GetInt("slot"));
        Assert.Equal(1.25f, leg.GetFloat("strength mult 1"));
        Assert.EndsWith("cre_vre_muscular_leg_R_M.mesh", leg.GetPath("mesh"), StringComparison.Ordinal);
    }

    [Fact]
    public void With_the_original_installed_its_records_are_used_and_nothing_is_added_twice()
    {
        var originals = Vre.Records.Select(r => Rec(r.Match[0], Enum.Parse<FcsRecordType>(r.Type), r.Name)).ToArray();
        var (file, outcomes) = RoboticsData.Build(Game(originals), RoboticsMod.Catalogue(), _ => false);

        var ours = Vre.Records.Select(v => RoboticsData.IdOf(v.Id)).ToHashSet();
        Assert.DoesNotContain(file.Records, r => ours.Contains(r.StringId));
        Assert.DoesNotContain(file.Records, r => r.References.Values.SelectMany(l => l).Any(l => ours.Contains(l.TargetStringId)));
        var vre = Assert.Single(outcomes, o => o.Key == "vre");
        Assert.Equal((0, Vre.Records.Count, 0), (vre.Added, vre.Reused, vre.Edits));
    }

    [Fact]
    public void With_one_original_item_installed_only_that_item_is_taken_from_it()
    {
        var eye = Vre.Records.Single(r => r.Name == "Robotic eye");
        var db = Loaded(Game(Rec(eye.Match[0], FcsRecordType.Armour, eye.Name)), _ => false);

        Assert.Null(db.Find(RoboticsData.IdOf(eye.Id)));
        var crafts = db.Find("96529-crafting.mod")!.GetReferences("armour crafts");
        Assert.DoesNotContain(crafts, r => r.TargetStringId == eye.Match[0]);
        Assert.Contains(crafts, r => r.TargetStringId == RoboticsData.IdOf(10));
        Assert.Contains(db.Find(RoboticsData.IdOf(19))!.GetReferences("enable armour"), r => r.TargetStringId == eye.Match[0]);
    }

    [Fact]
    public void Choosing_ours_adds_our_items_and_moves_the_originals_vendor_entries_to_them()
    {
        var eye = Vre.Records.Single(r => r.Name == "Robotic eye");
        var theirVendor = Rec("5-Other.mod", FcsRecordType.VendorList, "their shop");
        theirVendor.References["clothing"] = [new FcsReference(eye.Match[0], 40, 0, 0)];
        var db = Loaded(Game(Rec(eye.Match[0], FcsRecordType.Armour, eye.Name), theirVendor), key => key == "vre");

        Assert.NotNull(db.Find(RoboticsData.IdOf(eye.Id)));
        var stock = db.Find("5-Other.mod")!.GetReferences("clothing");
        Assert.Equal(RoboticsData.IdOf(eye.Id), Assert.Single(stock).TargetStringId);
        Assert.Equal(40, stock[0].Values.Value0);
        Assert.NotNull(db.Find(eye.Match[0]));
    }

    [Fact]
    public void A_saved_use_ours_switch_reads_from_the_user_file()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(Path.Combine(folder, "meitou.user.json"),
            """{"modSettings":{"chocolate.robotics":{"UseOursVre":"True","SeenVersion":"0.1.0"}}}""");

        var saved = RoboticsSettings.ReadSaved(RoboticsMod.Id, [Path.Combine(folder, "missing"), folder]);

        Assert.True(RoboticsSettings.UseOurs(saved, "vre"));
        Assert.False(RoboticsSettings.UseOurs(saved, "uwe"));
        Assert.Null(RoboticsSettings.ReadSaved("other.mod", [folder]));
        Assert.NotNull(typeof(RoboticsSettings).GetProperty(RoboticsSettings.UseOursKey("vre")));
    }

    static CataloguePackage Uwe => RoboticsMod.Catalogue().Single(p => p.Key == "uwe");

    /// <summary>
    /// An item record of <paramref name="type"/> as another mod defines it (a copy the package matches).
    /// </summary>
    static FcsRecord Theirs(string id, FcsRecordType type = FcsRecordType.LimbReplacement) => Rec(id, type, "theirs " + id);

    [Fact]
    public void Without_UWE_installed_its_crab_and_hive_limbs_are_ours_and_the_vanilla_limbs_get_its_icons()
    {
        var db = Loaded(Game(), _ => false);

        foreach (var record in Uwe.Records) Assert.Equal(record.Name, db.Find(RoboticsData.IdOf(record.Id))?.Name);
        Assert.Contains("cre_uwe_Stealth_Leg_(left).png", db.Find("95579-Newwworld.mod")!.GetPath("icon"), StringComparison.Ordinal);
        Assert.Equal(5, db.Find("65824-rebirth.mod")!.ReferenceCount("robotics"));
    }

    /// <summary>
    /// The game picks one of a limb's options for every new character, so without an option for the natural limb (v0 below 0) all would have metal.
    /// </summary>
    [Fact]
    public void A_crab_person_keeps_its_natural_limb_as_often_as_in_UWE()
    {
        var raider = Loaded(Game(), _ => false).Find("62826-rebirth.mod")!.GetReferences("robot limbs").ToList();

        Assert.Equal([94, 95, 95, 95], raider.Where(r => r.Values.Value0 < 0).Select(r => r.Values.Value1));
        Assert.Equal(5, raider.Count(r => r.Values.Value0 >= 0));
    }

    [Fact]
    public void The_natural_limbs_are_left_to_UWE_when_it_places_its_own()
    {
        var db = Loaded(Game([.. Uwe.Records.Select(r => Theirs(r.Match[0]))]), _ => false);

        Assert.Equal(0, db.Find("62826-rebirth.mod")!.ReferenceCount("robot limbs"));
    }

    [Fact]
    public void Every_limb_a_research_unlocks_can_be_made_at_a_bench()
    {
        IEnumerable<string> Listed(string list) => RoboticsMod.Catalogue().SelectMany(p => p.Records.Concat(p.Edits))
            .SelectMany(r => r.Refs?.GetValueOrDefault(list) ?? []).Select(l => l.To).Where(to => to.StartsWith('@')).Distinct().Order(StringComparer.Ordinal);

        Assert.NotEmpty(Listed("robotics crafts"));
        Assert.Equal(Listed("enable robotics"), Listed("robotics crafts"));
    }

    [Fact]
    public void A_crab_limb_from_any_mod_that_carries_it_is_used_over_ours()
    {
        var db = Game(Theirs("5065748-Universal Wasteland Expansion.mod"));
        var (file, outcomes) = RoboticsData.Build(db, RoboticsMod.Catalogue(), _ => false);

        var uwe = Assert.Single(outcomes, o => o.Key == "uwe");
        Assert.Equal(1, uwe.Reused);
        Assert.DoesNotContain(file.Records, r => r.Name == "Crab Arm (right)");
        db.Apply(file, RoboticsData.FileName);
        Assert.DoesNotContain(db.Find("65824-rebirth.mod")!.GetReferences("robotics"),
            r => r.TargetStringId == "5065748-Universal Wasteland Expansion.mod");
    }

    [Fact]
    public void With_UWE_loaded_its_vanilla_limb_changes_are_left_to_it_unless_ours_is_chosen()
    {
        var game = Game();
        game.Apply(new FcsFile(), "Universal Wasteland Expansion.mod");
        var (file, _) = RoboticsData.Build(game, RoboticsMod.Catalogue(), _ => false);
        Assert.DoesNotContain(file.Records, r => r.StringId == "95579-Newwworld.mod");

        (file, _) = RoboticsData.Build(game, RoboticsMod.Catalogue(), key => key == "uwe");
        Assert.Contains(file.Records, r => r.StringId == "95579-Newwworld.mod" && r.Filenames.ContainsKey("icon"));
    }

    [Fact]
    public void Every_packaged_icon_is_where_the_game_looks_for_a_mods_icons()
    {
        const string folder = @".\mods\ChocolateRoboticsExpansion\items\";
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "ChocolateRoboticsExpansion", "items"))) dir = dir.Parent;
        var icons = RoboticsMod.Catalogue().SelectMany(p => p.Records.Concat(p.Edits ?? []))
            .Select(r => r.Files?.GetValueOrDefault("icon")).OfType<string>().Where(i => i.StartsWith(folder, StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(icons);
        Assert.All(icons, icon =>
        {
            Assert.StartsWith(folder + @"icons\", icon, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(dir!.FullName, icon[@".\mods\".Length..].Replace('\\', Path.DirectorySeparatorChar))), icon);
        });
    }

    [Fact]
    public void Every_package_has_a_use_ours_switch()
    {
        var switches = typeof(RoboticsSettings).GetProperties().Select(p => p.Name).ToHashSet();
        Assert.All(RoboticsMod.Catalogue(), p => Assert.Contains(RoboticsSettings.UseOursKey(p.Key), switches));
    }

    [Fact]
    public void Without_Age_of_Ashtron_its_research_unlocks_our_limbs_and_limb_bench()
    {
        var db = Loaded(Game(), _ => false);
        var ash = RoboticsMod.Catalogue().Single(p => p.Key == "ash");
        var research = db.Find(RoboticsData.IdOf(ash.Records.Single(r => r.Name == "Adamantium Robotics").Id))!;

        Assert.Equal(8, research.ReferenceCount("enable robotics"));
        Assert.Equal(RoboticsData.IdOf(ash.Records.Single(r => r.Name == "Adamantium Limb Bench").Id),
            Assert.Single(research.GetReferences("enable buildings")).TargetStringId);
    }

    [Fact]
    public void Without_Bionic_Arm_its_limbs_are_sold_crafted_and_found_as_ours()
    {
        var db = Loaded(Game(), _ => false);
        var limbs = RoboticsMod.Catalogue().Single(p => p.Key == "bionic").Records.Where(r => r.Type == "LimbReplacement")
            .Select(r => RoboticsData.IdOf(r.Id)).ToList();

        Assert.Equal(10, limbs.Count);
        foreach (var (record, list) in new[] { ("95829-__december17.mod", "robotics"), ("96529-crafting.mod", "robotics crafts"), ("44877-rebirth.mod", "robotics") })
            Assert.All(limbs, id => Assert.Contains(db.Find(record)!.GetReferences(list), r => r.TargetStringId == id));
    }

    [Fact]
    public void The_best_robotics_vendors_sell_the_ASH_limbs_and_their_blueprint_only_without_Age_of_Ashtron()
    {
        var ash = RoboticsMod.Catalogue().Single(p => p.Key == "ash");
        var limbs = ash.Records.Where(r => r.Name.StartsWith("ASH-", StringComparison.Ordinal)).ToList();
        var research = ash.Records.Single(r => r.Name == "Adamantium Robotics");
        Assert.Equal(8, limbs.Count);

        var vendor = Loaded(Game(), _ => false).Find("95829-__december17.mod")!;
        foreach (var limb in limbs)
            Assert.Equal(20, Assert.Single(vendor.GetReferences("robotics"), r => r.TargetStringId == RoboticsData.IdOf(limb.Id)).Values.Value0);
        Assert.Equal(RoboticsData.IdOf(research.Id), Assert.Single(vendor.GetReferences("blueprints")).TargetStringId);

        var originals = ash.Records.Select(r => Rec(r.Match[0], Enum.Parse<FcsRecordType>(r.Type), r.Name)).ToArray();
        vendor = Loaded(Game(originals), _ => false).Find("95829-__december17.mod")!;
        Assert.Empty(vendor.GetReferences("blueprints"));
        Assert.DoesNotContain(vendor.GetReferences("robotics"), r => limbs.Any(l => r.TargetStringId == RoboticsData.IdOf(l.Id) || r.TargetStringId == l.Match[0]));
    }
}
