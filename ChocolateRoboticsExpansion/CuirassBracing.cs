using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// A working powered cuirass holds its wearer on their feet (docs/exoskeletons.md "Abilities"): hits neither stagger nor knock them back, and a blow's
/// extra stun does not reach them. It works when the cuirass's exoskeleton bonuses do (<see cref="ExoskeletonSystem.Powered"/>).
/// </summary>
public sealed class CuirassBracing(RoboticsSettings settings) : ITickSystem, IBlowReactionFilter, ICombatHitFilter
{
    public BlowReactionKind Reaction(World world, in BlowReactionAsk ask) => Braced(world, ask.Victim) ? BlowReactionKind.None : ask.Kind;

    public void HitLanding(World world, ref PendingHit hit)
    {
        if (hit.Packet.Stun > 0 && Braced(world, hit.Victim)) hit.Packet = hit.Packet with { Stun = 0 };
    }

    /// <summary>
    /// <paramref name="who"/> wears a working cuirass.
    /// </summary>
    bool Braced(World world, CharacterId who) => Braced(settings, world, who);

    /// <summary>
    /// The cuirasses that keep their wearer on their feet: every powered armour's.
    /// </summary>
    public static readonly IReadOnlySet<string> Cuirasses = new HashSet<string> { CrabArmour.ChestId, SpikeArmour.CuirassId,
        RocketArmour.CuirassId, HatamotoArmour.CuirassId, ChosenPlateArmour.CuirassId, RedeemerArmour.RedeemerCuirassId, RedeemerArmour.DefilerCuirassId };

    internal static bool Braced(RoboticsSettings settings, World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { Inventory: { } worn } cold
        && worn.Items.Any(i => i.Section == "armour" && Cuirasses.Contains(i.Record)) && ExoskeletonSystem.Powered(settings, cold);
}
