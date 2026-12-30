using HarmonyLib;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The compiler checks none of the engine members the mod finds by name, and a missing one throws in the middle of a fight. A field
/// that only some engines have (HeldBlockTech) is not listed: the mod must do without it.
/// </summary>
public sealed class EngineNamesTests
{
    [Fact]
    public void The_engine_has_every_member_the_mod_needs_by_name()
    {
        Assert.NotNull(AccessTools.DeclaredField(typeof(CombatSystem), "_write"));
        Assert.NotNull(AccessTools.DeclaredMethod(typeof(CombatSystem), "Stagger"));
        Assert.NotNull(AccessTools.DeclaredMethod(typeof(CombatSystem), "MakeContext"));
        Assert.NotNull(AccessTools.DeclaredMethod(typeof(CombatSystem), "FloatHit"));
        Assert.NotNull(AccessTools.DeclaredMethod(typeof(CombatSystem), "ApplyBlow"));
    }

    [Fact]
    public void Every_patch_s_static_lookups_succeed()
    {
        var patches = typeof(CuirassAbilitySystem).Assembly.GetTypes()
            .Where(t => t.IsDefined(typeof(HarmonyPatch), false) || t.GetNestedTypes().Any(n => n.IsDefined(typeof(HarmonyPatch), false)));
        foreach (var type in patches.Append(typeof(CuirassAbilitySystem)))
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);
    }
}
