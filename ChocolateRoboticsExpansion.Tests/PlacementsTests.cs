using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// Where the packages' items turn up (docs/catalogue.md "Placements"), on synthetic game data.
/// </summary>
public sealed class PlacementsTests
{
    const string Soldier = "42196-rebirth.mod", Mercenary = "1227-gamedata.base";

    static FcsRecord Rec(string id, FcsRecordType type) => new() { StringId = id, Flags = 0x10, Name = id, RecordType = type };

    /// <summary>
    /// A game of the shops, the people, the stumps, the game's own limbs and <paramref name="extra"/>, with the mod's data phase applied.
    /// </summary>
    static GameDatabase Loaded(params FcsRecord[] extra)
    {
        var file = new FcsFile();
        foreach (string shop in (string[])[Placements.BestShops, Placements.MidShops]) file.Records.Add(Rec(shop, FcsRecordType.VendorList));
        foreach (string stump in Placements.Natural) file.Records.Add(Rec(stump, FcsRecordType.LimbReplacement));
        foreach (string limb in Placements.Groups.SelectMany(g => g.Limbs).SelectMany(l => l).Where(l => !l.EndsWith(RoboticsData.FileName, StringComparison.Ordinal)))
            file.Records.Add(Rec(limb, FcsRecordType.LimbReplacement));
        foreach (string person in Placements.Groups.SelectMany(g => g.People).Where(p => extra.All(e => e.StringId != p))) file.Records.Add(Rec(person, FcsRecordType.Character));
        file.Records.AddRange(extra);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        var (ours, _) = RoboticsData.Build(db, RoboticsMod.Catalogue(), _ => false);
        UpgradeData.AddTo(ours, db, false);
        db.Apply(ours, RoboticsData.FileName);
        return db;
    }

    [Fact]
    public void The_shops_sell_what_no_shop_sold()
    {
        var db = Loaded();
        int Weight(string shop, string list, int item) => db.Find(shop)!.GetReferences(list).Single(r => r.TargetStringId == RoboticsData.IdOf(item)).Values.Value0;

        Assert.Equal((100, 100), (Weight(Placements.BestShops, "robotics", 2008), Weight(Placements.BestShops, "robotics", 2009)));
        Assert.Equal((50, 50), (Weight(Placements.MidShops, "robotics", 2008), Weight(Placements.MidShops, "robotics", 2009)));
        Assert.Equal((100, 100), (Weight(Placements.BestShops, "clothing", 24), Weight(Placements.BestShops, "clothing", 25)));
    }

    [Fact]
    public void Each_limb_of_each_group_is_metal_at_its_percent_and_goes_on_the_right_place()
    {
        var db = Loaded();
        foreach (var group in Placements.Groups)
        {
            foreach (string person in group.People)
            {
                var limbs = db.Find(person)!.GetReferences("robot limbs");
                for (int place = 0; place < Placements.Natural.Count; place++)
                {
                    var natural = Assert.Single(limbs, r => r.TargetStringId == Placements.Natural[place]);
                    var metal = limbs.Where(r => group.Limbs[place].Contains(r.TargetStringId)).ToList();
                    Assert.Equal(group.Limbs[place].Length, metal.Count);
                    Assert.True(natural.Values.Value0 < 0);
                    Assert.All(metal, r => Assert.Equal(group.Level, r.Values.Value0));
                    int sum = metal.Sum(r => r.Values.Value1);
                    Assert.Equal(group.Percent / 100f, sum / (float)(sum + natural.Values.Value1), 4);
                    foreach (var r in metal.Where(r => r.TargetStringId.EndsWith(RoboticsData.FileName, StringComparison.Ordinal)))
                        Assert.Equal(50 + place, db.Find(r.TargetStringId)!.GetInt("slot"));
                }
            }
        }
    }

    [Fact]
    public void Another_mods_copy_of_a_limb_is_placed_and_a_character_with_limbs_of_its_own_is_left_alone()
    {
        const string copy = "1535101-Hive Prosthetics.mod", own = "another.mod";
        var merc = Rec(Mercenary, FcsRecordType.Character);
        merc.References["robot limbs"] = [new FcsReference(own, 100, 100, 0)];
        var db = Loaded(Rec(copy, FcsRecordType.LimbReplacement), Rec(own, FcsRecordType.LimbReplacement), merc);

        var soldier = db.Find(Soldier)!.GetReferences("robot limbs");
        Assert.Contains(soldier, r => r.TargetStringId == copy);
        Assert.DoesNotContain(soldier, r => r.TargetStringId == RoboticsData.IdOf(1002));
        Assert.Equal(own, Assert.Single(db.Find(Mercenary)!.GetReferences("robot limbs")).TargetStringId);
    }
}
