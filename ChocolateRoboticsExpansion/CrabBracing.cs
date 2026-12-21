using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// A working Crazaku Storm Raider Cuirass holds its wearer on their feet (docs/armour-models.md): hits neither stagger nor knock them back, and a blow's
/// extra stun does not reach them. It works when the cuirass's exoskeleton bonuses do (<see cref="ExoskeletonSystem.Powered"/>).
/// </summary>
public sealed class CrabBracing(RoboticsSettings settings) : ITickSystem, IBlowReactionFilter, ICombatHitFilter
{
    public BlowReactionKind Reaction(World world, in BlowReactionAsk ask) => Braced(world, ask.Victim) ? BlowReactionKind.None : ask.Kind;

    public void HitLanding(World world, ref PendingHit hit)
    {
        if (hit.Packet.Stun > 0 && Braced(world, hit.Victim)) hit.Packet = hit.Packet with { Stun = 0 };
    }

    /// <summary>
    /// <paramref name="who"/> wears a working cuirass.
    /// </summary>
    bool Braced(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { Inventory: { } worn } cold
        && worn.Items.Any(i => i.Section == "armour" && i.Record == CrabArmour.ChestId) && ExoskeletonSystem.Powered(settings, cold);
}
