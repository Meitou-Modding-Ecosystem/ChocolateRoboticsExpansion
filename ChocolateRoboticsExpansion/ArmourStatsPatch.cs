using HarmonyLib;
using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The balance table's numbers that the game would work out from an armour's material and class instead: resistances by quality, stealth, the
/// piece's running and attack speed and its weight (<see cref="ArmourBalance"/>).
/// </summary>
[HarmonyPatch]
public static class ArmourStatsPatch
{
#pragma warning disable IDE1006 // Harmony finds these parameters by name
    [HarmonyPatch(typeof(ArmourPiece), nameof(ArmourPiece.Create))]
    [HarmonyPostfix]
    static void Create(ArmourData a, float quality, ref ArmourPiece __result)
    {
        if (ArmourBalance.Find(a.StringId) is not { } balance) return;

        __result = __result with
        {
            CutDefence = balance.Cut.At(quality),
            BluntDefence = balance.Blunt.At(quality),
            PierceDefence = balance.Harpoon.At(quality),
            Stealth = balance.Stealth,
        };
    }

    [HarmonyPatch(typeof(ArmourPiece), nameof(ArmourPiece.StealthOf))]
    [HarmonyPostfix]
    static void StealthOf(ArmourData a, ref float __result)
    {
        if (ArmourBalance.Find(a.StringId) is { } balance) __result = balance.Stealth;
    }

    [HarmonyPatch(typeof(ArmourData), nameof(ArmourData.WeightAt))]
    [HarmonyPostfix]
    static void WeightAt(ArmourData __instance, ref float? __result)
    {
        if (ArmourBalance.Find(__instance.StringId) is { } balance) __result = balance.Weight;
    }
#pragma warning restore IDE1006
}
