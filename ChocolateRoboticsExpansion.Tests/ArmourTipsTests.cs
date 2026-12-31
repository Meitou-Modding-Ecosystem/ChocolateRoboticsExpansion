using Meitou.Game.Ui;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// What the tooltips of suits and the Rocket Pack say (docs/exoskeletons.md "Tooltips").
/// </summary>
public sealed class ArmourTipsTests
{
    static string[] Texts(IEnumerable<UiItemTooltipLine> lines) => [.. lines.Select(l => $"{l.Label}: {l.Value}")];

    static string[] Suit(string record, int level, RoboticsSettings? settings = null) => Texts(ArmourTips.SuitLines(settings ?? new(), record, level));

    const string Braced = "-Stagger, knockback and extra stun: immune";

    [Fact]
    public void The_storm_raider_cuirass_lists_all_it_gives_by_its_quality() => Assert.Equal(
        ["[Exoskeleton]: ", "-Strength: +8", "-Carrying capacity: +20%", "-Melee defence: +25", Braced,
            "-Swimming: +10, 1.1x speed", "-Counter (with greaves): a blocked or harmless blow may stagger the attacker for 1 damage (10%)"],
        Suit(CrabArmour.ChestId, 95));

    [Fact]
    public void The_berserker_cuirass_lists_what_it_takes_as_well() => Assert.Equal(
        ["[Exoskeleton]: ", "-Strength: +6", "-Carrying capacity: +100%", "-Melee defence: +2", "-Athletics: -10", "-Attack and defence indoors: -2",
            Braced, "-Next attack that lands (with greaves): 2x damage, hits enemies within 2 m, 20% slower swing behind a shockwave, every 30 s"],
        Suit(SpikeArmour.CuirassId, 5));

    [Fact]
    public void Greaves_give_their_strength_by_the_cuirass_and_name_what_the_game_leaves_out() => Assert.Equal(
        ["-Strength: +1 to +5 by the cuirass", "-Carrying capacity: +10%", "-Melee defence: +12", "-Melee attack: -1"],
        Suit(CrabArmour.LegsId, 95));

    [Fact]
    public void Other_suits_list_strength_and_carrying_and_other_items_nothing()
    {
        foreach (int klr in (int[])[10, 14, 20])
            Assert.All(UpgradeData.IdsOf(klr), id => Assert.Equal(["[Exoskeleton]: ", "-Strength: +4", "-Carrying capacity: +20%"], Suit(id, 20)));
        Assert.Empty(Suit("anything", 95));
    }

    [Fact]
    public void No_item_takes_more_rows_than_a_tooltip_has_for_a_mod()
    {
        foreach (int first in (int[])[4054, 4056, 4058, 4081, 4061, 4063, 4065, 4067, 4070, 4072, 4074, 4076, 4089, 4093, 4097, 4101, 4105, 4113])
            Assert.InRange(Suit(RoboticsData.IdOf(first), 95, new() { PowerCores = true }).Length, 0, 8);
        Assert.InRange(ArmourTips.PackLines("4.5").Count, 0, 8);
    }

    [Fact]
    public void The_settings_decide_whether_a_suit_works_and_needs_a_core()
    {
        Assert.Empty(Suit(CrabArmour.ChestId, 95, new() { WorkingExoskeletons = false }));
        Assert.Equal("[Exoskeleton]: needs a charged power core", Suit(CrabArmour.ChestId, 95, new() { PowerCores = true })[0]);
    }

    [Fact]
    public void The_rocket_pack_describes_its_boost_and_its_fuel()
    {
        var never = Texts(ArmourTips.PackLines(""));
        Assert.Contains("-Rocket boost: +30% running and attack speed for 10 s", never);
        Assert.Contains("-Fuel use: 1 in 3 days", never);
        Assert.Equal([.. never, "-Fuel left: 4.5 days"], Texts(ArmourTips.PackLines("4.5")));
    }
}
