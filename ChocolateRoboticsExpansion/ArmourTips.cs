using System.Globalization;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// What our systems give the wearer of a suit or a Rocket Pack, in its tooltip (docs/exoskeletons.md "Tooltips"): the game's own rows show only what
/// the item's record holds. All mods together have 8 lines, so a line that can hold two numbers does.
/// </summary>
public sealed class ArmourTips(RoboticsSettings settings) : IUiExtension
{
    /// <summary>
    /// The colour the game's tooltip gives a bonus.
    /// </summary>
    static readonly UiLineStyle Good = new(Value: new Vector4(0xa8 / 255f, 0xb7 / 255f, 0x74 / 255f, 1));

    static readonly UiLineStyle Bad = new(Value: new Vector4(0xc0 / 255f, 0x6c / 255f, 0x56 / 255f, 1));

    public string Id => RoboticsMod.Id + ".armour-tips";

    public void Register(UiRegistration registration) => registration.AddItemTooltipLines(item =>
        item.Record == RocketArmour.PackId ? PackLines(item.TagOf(RoboticsMod.Id)) : SuitLines(settings, item.Record, item.Level));

    /// <summary>
    /// What a suit of <paramref name="level"/> gives while it works, and what the Storm Raider Boots get from a powered Storm Raider Cuirass; none for
    /// anything else, or with working exoskeletons off.
    /// </summary>
    public static IReadOnlyList<UiItemTooltipLine> SuitLines(RoboticsSettings settings, string record, int level)
    {
        if (!settings.WorkingExoskeletons) return [];
        var balance = ArmourBalance.Find(record);
        bool suit = ExoskeletonSystem.IsSuit(record), crab = record == CrabArmour.ChestId;
        if (!suit && balance is null) return [];

        int grade = ArmourTooltip.GradeOf(level);
        List<UiItemTooltipLine> lines = [];
        if (suit) lines.Add(new(ModText.Get("[Exoskeleton]"), settings.PowerCores ? ModText.Get("needs a charged power core") : null));
        else if (settings.PowerCores) lines.Add(new(ModText.Get("[Power armour]"), ModText.Get("needs a charged power core")));
        if (balance is null)
        {
            lines.Add(Bonus(ModText.Get("Strength"), Plus(ExoskeletonSystem.StrengthOf(grade))));
            lines.Add(Bonus(ModText.Get("Carrying capacity"), Percent(ExoskeletonSystem.CarryBonus)));
        }
        else
        {
            // A cuirass's strength is by its own quality; another piece's by the cuirass it is worn with, so both ends are shown.
            var strength = balance.Strength;
            if (strength.Best != 0)
                lines.Add(Bonus(ModText.Get("Strength"), suit ? Plus(strength.AtGrade(grade)) : ModText.Format("+{1} to +{2} by the cuirass",
                    (int)strength.Worst, (int)strength.Best)));
            if (balance.Carry != 1) lines.Add(Bonus(ModText.Get("Carrying capacity"), Percent(balance.Carry - 1)));
            if (balance.Defence.AtGrade(grade) is var defence and not 0) lines.Add(Bonus(ModText.Get("Melee defence"), Signed(defence)));
            // The game's own rows leave a leg piece's attack and defence out.
            if (IsGreaves(record) && balance.Attack != 0) lines.Add(Bonus(ModText.Get("Melee attack"), Signed(balance.Attack)));
            if (IsGreaves(record) && balance.DefencePenalty != 0) lines.Add(Bonus(ModText.Get("Melee defence penalty"), Signed(balance.DefencePenalty)));
            if (balance.Athletics != 0) lines.Add(Bonus(ModText.Get("Athletics"), Signed(balance.Athletics)));
            if (balance.Indoors != 0) lines.Add(Bonus(ModText.Get("Attack and defence indoors"), Signed(balance.Indoors)));
        }

        if (CuirassBracing.Cuirasses.Contains(record)) lines.Add(Bonus(ModText.Get("Stagger, knockback and extra stun"), ModText.Get("immune")));
        if (record == SpikeArmour.CuirassId)
        {
            lines.Add(Bonus(WithGreaves(ModText.Get("Next attack that lands")), ModText.Format("{1}x damage, hits enemies within 1 m, {3}% slower swing behind a shockwave, every {2} s",
                (int)CuirassAbilitySystem.StrikeDamage, (int)CuirassAbilitySystem.StrikeCooldown,
                (int)MathF.Round((1 - CuirassAbilitySystem.StrikeSpeed) * 100))));
        }

        if (record == HatamotoArmour.CuirassId)
        {
            lines.Add(Bonus(WithGreaves(ModText.Get("Landed attacks")), ModText.Format("{1}% to stagger enemies within 2 m",
                CuirassAbilitySystem.ShockChance)));
        }

        if (record == RedeemerArmour.RedeemerCuirassId)
        {
            lines.Add(Bonus(WithGreaves(ModText.Get("Wounded ally")), ModText.Format("healed to {1} within 10 m, every {2} s",
                (int)SetHealingSystem.RedeemedHealth, (int)SetHealingSystem.Cooldown)));
        }

        if (record == RedeemerArmour.DefilerCuirassId)
        {
            lines.Add(Bonus(WithGreaves(ModText.Get("Enemy knocked out")), ModText.Format("+{1} to your worst part, every {2} s",
                (int)SetHealingSystem.DefiledHealth, (int)SetHealingSystem.DefiledCooldown)));
        }

        if (record == ChosenPlateArmour.CuirassId) lines.Add(Bonus(WithGreaves(ModText.Get("Your attacks")), ModText.Get("cannot be blocked")));
        if (crab)
        {
            lines.Add(Bonus(ModText.Get("Swimming"), ModText.Format("+{1}, {2}x speed", ExoskeletonSystem.SwimmingBonus,
                ExoskeletonSystem.SwimmingFactor.ToString("0.0", CultureInfo.InvariantCulture))));
            lines.Add(Bonus(WithGreaves(ModText.Get("Counter")), ModText.Format("a blocked or harmless blow may stagger the attacker for 1 damage ({1}%)",
                CuirassAbilitySystem.CounterChance)));
        }

        // Right under the game's skill effects, whose last row this is; else they come after the description.
        string last = UpgradeData.IdsOf(10).Contains(record) ? "Melee attack/defence bonus" : "Martial arts bonus";
        return [.. lines.Select(l => l with { After = last })];
    }

    /// <summary>
    /// What a Rocket Pack does while it has fuel, and the <paramref name="days"/> its fuel lasts (<see cref="RocketPackSystem"/> writes them on it;
    /// "" on one never worn).
    /// </summary>
    public static IReadOnlyList<UiItemTooltipLine> PackLines(string days)
    {
        List<UiItemTooltipLine> lines =
        [
            new(ModText.Get("[While it has fuel]")),
            Bonus(ModText.Get("Rocket armour's penalties"), ModText.Get("with cuirass and greaves, none but stealth")),
            Bonus(ModText.Get("Rocket boost"), ModText.Format("{1} running and attack speed for {2} s", Percent(RocketPackSystem.BoostSpeed), (int)RocketPackSystem.BoostSeconds)),
            new("-" + ModText.Get("Boost fires"), ModText.Get("once a fight, at a faster enemy or within 1 m")),
            new("-" + ModText.Get("Fuel use"), ModText.Format("1 in {1} days", RocketPackSystem.FuelDays)),
        ];
        lines.Add(Bonus(ModText.Get("Melee defence"), Signed(ArmourBalance.Pack.DefencePenalty)));
        lines.Add(Bonus(ModText.Get("Athletics"), Signed(ArmourBalance.Pack.Athletics)));
        if (days.Length > 0) lines.Add(new("-" + ModText.Get("Fuel left"), ModText.Format("{1} days", days)));
        return lines;
    }

    /// <summary>
    /// The label of an ability that needs the greaves too.
    /// </summary>
    static bool IsGreaves(string record) => record == CrabArmour.LegsId || record == SpikeArmour.GreavesId || record == RocketArmour.GreavesId
        || record == HatamotoArmour.GreavesId || record == ChosenPlateArmour.GreavesId || record == RedeemerArmour.RedeemerGreavesId
        || record == RedeemerArmour.DefilerGreavesId;

    static string Signed(int amount) => amount.ToString("+0;-0", CultureInfo.InvariantCulture);

    static string WithGreaves(string label) => ModText.Format("{1} (with greaves)", label);

    /// <summary>
    /// A bonus as the game's tooltip shows one.
    /// </summary>
    static UiItemTooltipLine Bonus(string label, string value) =>
        new("-" + label, value) { Style = value.StartsWith('-') ? Bad : Good };

    static string Plus(int amount) => "+" + amount.ToString(CultureInfo.InvariantCulture);

    static string Percent(float share) => Plus((int)MathF.Round(share * 100)) + "%";
}
