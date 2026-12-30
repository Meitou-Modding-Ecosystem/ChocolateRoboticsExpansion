using HarmonyLib;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Takes powered armour's weight out of its wearer's carried weight (docs/exoskeletons.md "Weight"): the encumbrance factor and the inventory
/// window's Total Weight both read this total. The engine has no hook for an item's weight by who wears it.
/// </summary>
[HarmonyPatch(typeof(Inventory), nameof(Inventory.ContentWeight), typeof(bool))]
public static class WeightlessPatch
{
#pragma warning disable IDE1006 // Harmony finds these parameters by name
    static void Postfix(Inventory __instance, bool skipDeath, ref float __result) =>
        __result = MathF.Max(__result - ExoskeletonSystem.Weightless(__instance, skipDeath), 0);
#pragma warning restore IDE1006
}
