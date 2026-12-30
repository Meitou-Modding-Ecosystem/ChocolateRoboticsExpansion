using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The powered sets whose ability needs the whole set worn: cuirass, helm, greaves and boots (docs/exoskeletons.md "Abilities").
/// </summary>
public static class ArmourSets
{
    /// <summary>
    /// The pieces of the set of <paramref name="cuirass"/>.
    /// </summary>
    public static IReadOnlyList<string> Of(string cuirass) =>
        cuirass == CrabArmour.ChestId ? [CrabArmour.ChestId, CrabArmour.HelmId, CrabArmour.LegsId, CrabArmour.BootsId]
        : cuirass == SpikeArmour.CuirassId ? [SpikeArmour.CuirassId, SpikeArmour.HelmId, SpikeArmour.GreavesId, SpikeArmour.BootsId]
        : cuirass == RocketArmour.CuirassId ? [RocketArmour.CuirassId, RocketArmour.HelmId, RocketArmour.GreavesId, RocketArmour.BootsId]
        : cuirass == ChosenPlateArmour.CuirassId
            ? [ChosenPlateArmour.CuirassId, ChosenPlateArmour.HelmId, ChosenPlateArmour.GreavesId, ChosenPlateArmour.BootsId]
        : cuirass == HatamotoArmour.CuirassId ? [HatamotoArmour.CuirassId, HatamotoArmour.HelmId, HatamotoArmour.GreavesId, HatamotoArmour.BootsId]
        : cuirass == RedeemerArmour.RedeemerCuirassId
            ? [RedeemerArmour.RedeemerCuirassId, RedeemerArmour.RedeemerHelmId, RedeemerArmour.RedeemerGreavesId, RedeemerArmour.RedeemerBootsId]
        : cuirass == RedeemerArmour.DefilerCuirassId
            ? [RedeemerArmour.DefilerCuirassId, RedeemerArmour.DefilerHelmId, RedeemerArmour.DefilerGreavesId, RedeemerArmour.DefilerBootsId]
        : throw new ArgumentException($"No set for {cuirass}", nameof(cuirass));

    /// <summary>
    /// Whether every piece of the set of <paramref name="cuirass"/> is worn.
    /// </summary>
    public static bool Whole(Inventory inventory, string cuirass) =>
        Of(cuirass).All(id => inventory.Items.Any(i => i.Record == id && InventoryCommands.IsEquipmentSection(i.Section)));
}
