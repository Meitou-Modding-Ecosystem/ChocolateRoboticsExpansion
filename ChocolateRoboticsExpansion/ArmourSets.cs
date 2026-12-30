using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// What a powered set's ability needs worn: its cuirass and greaves (docs/exoskeletons.md "Abilities"). Helms and boots are not needed, as some
/// races cannot wear them.
/// </summary>
public static class ArmourSets
{
    /// <summary>
    /// The cuirass and greaves of the set of <paramref name="cuirass"/>.
    /// </summary>
    public static IReadOnlyList<string> Of(string cuirass) =>
        cuirass == CrabArmour.ChestId ? [CrabArmour.ChestId, CrabArmour.LegsId]
        : cuirass == SpikeArmour.CuirassId ? [SpikeArmour.CuirassId, SpikeArmour.GreavesId]
        : cuirass == RocketArmour.CuirassId ? [RocketArmour.CuirassId, RocketArmour.GreavesId]
        : cuirass == ChosenPlateArmour.CuirassId ? [ChosenPlateArmour.CuirassId, ChosenPlateArmour.GreavesId]
        : cuirass == HatamotoArmour.CuirassId ? [HatamotoArmour.CuirassId, HatamotoArmour.GreavesId]
        : cuirass == RedeemerArmour.RedeemerCuirassId ? [RedeemerArmour.RedeemerCuirassId, RedeemerArmour.RedeemerGreavesId]
        : cuirass == RedeemerArmour.DefilerCuirassId ? [RedeemerArmour.DefilerCuirassId, RedeemerArmour.DefilerGreavesId]
        : throw new ArgumentException($"No set for {cuirass}", nameof(cuirass));

    /// <summary>
    /// Whether the cuirass and greaves of the set of <paramref name="cuirass"/> are both worn.
    /// </summary>
    public static bool Worn(Inventory inventory, string cuirass) =>
        Of(cuirass).All(id => inventory.Items.Any(i => i.Record == id && InventoryCommands.IsEquipmentSection(i.Section)));
}
