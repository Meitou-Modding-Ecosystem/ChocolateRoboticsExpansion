using System.Runtime.CompilerServices;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The mod's patches, put in once before any test, as loading the mod does.
/// </summary>
static class Patched
{
#pragma warning disable CA2255 // the tests are one process, and a second PatchAll would apply every patch twice
    [ModuleInitializer]
    internal static void Apply() => new HarmonyLib.Harmony("cre.tests").PatchAll(typeof(RoboticsMod).Assembly);
#pragma warning restore CA2255
}
