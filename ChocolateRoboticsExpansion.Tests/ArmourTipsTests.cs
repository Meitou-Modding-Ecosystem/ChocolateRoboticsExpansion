using Meitou.Game.Ui;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// What the tooltips of suits and the Rocket Pack say (docs/exoskeletons.md "Tooltips").
/// </summary>
public sealed class ArmourTipsTests
{
    static string[] Texts(IEnumerable<UiItemTooltipLine> lines) => [.. lines.Select(l => $"{l.Label}: {l.Value}")];

    static string[] Suit(string record, int level, RoboticsSettings? settings = null) => Texts(ArmourTips.SuitLines(settings ?? new(), record, level));

    [Fact]
    public void The_storm_raider_cuirass_lists_all_it_gives_by_its_quality() => Assert.Equal(
        ["[Exoskeleton]: ", "-Strength: +12", "-Carrying capacity: +20%", "-Stagger, knockback and extra stun: immune", "-Melee defence: +25",
            "-Swimming: +10, 1.1x speed", "-Counter (with greaves): a blocked or harmless blow may stagger the attacker (10%)", "-Storm Raider Boots' dodge penalty: none"],
        Suit(CrabArmour.ChestId, 95));

    [Fact]
    public void The_rocket_cuirass_adds_its_own_strength_and_athletics() => Assert.Equal(
        ["[Exoskeleton]: ", "-Strength: +16", "-Carrying capacity: +20%", "-Athletics: +10",
            "-Stagger, knockback and extra stun: immune"], Suit(RocketArmour.CuirassId, 40));

    [Fact]
    public void Other_suits_list_strength_and_carrying_and_other_pieces_nothing()
    {
        string[] plain = ["[Exoskeleton]: ", "-Strength: +4", "-Carrying capacity: +20%"];
        const string braced = "-Stagger, knockback and extra stun: immune";
        Assert.Equal([.. plain, braced, "-Next attack that lands (with greaves): 2x damage, hits enemies within 1 m, every 30 s"], Suit(SpikeArmour.CuirassId, 20));
        Assert.Equal([.. plain, braced, "-Your attacks (with greaves): cannot be blocked"], Suit(ChosenPlateArmour.CuirassId, 20));
        Assert.Equal([.. plain, braced, "-Landed attacks (with greaves): 10% to stagger everyone within 2 m"], Suit(HatamotoArmour.CuirassId, 20));
        Assert.Equal([.. plain, braced, "-Downed squadmate (with greaves): healed to 10 within 10 m, every 60 s"], Suit(RedeemerArmour.RedeemerCuirassId, 20));
        Assert.Equal([.. plain, braced, "-Enemy knocked out (with greaves): +10 to your worst part, every 60 s"], Suit(RedeemerArmour.DefilerCuirassId, 20));
        foreach (int klr in (int[])[10, 14, 20]) Assert.All(UpgradeData.IdsOf(klr), id => Assert.Equal(plain, Suit(id, 20)));
        Assert.Empty(Suit(CrabArmour.HelmId, 95));
    }

    [Fact]
    public void The_storm_raider_boots_say_what_the_powered_cuirass_gives_back()
    {
        Assert.Equal(["[With a powered Storm Raider Cuirass]: ", "-Dodge penalty: none"], Suit(CrabArmour.BootsId, 40));
        Assert.Empty(Suit(CrabArmour.BootsId, 40, new() { WorkingExoskeletons = false }));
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
