using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace ChocolateRoboticsExpansion.Network;

/// <summary>
/// Who plays (docs/multiplayer.md): in a shared game every clan is a human faction of its own, so an order is taken only for the characters and
/// buildings of the faction of the seat that gave it, never by the host's faction, and a message goes to the faction it is about.
/// </summary>
public static class Clans
{
    /// <summary>
    /// The faction of the seat <paramref name="command"/> came from (the host's or a single player's for seat 0), or -1 for a seat not at the world.
    /// </summary>
    public static int Of(World world, SimCommand command) =>
        world.Players.SeatOf(command) is { Faction.Index: >= 0 and var faction } ? faction : -1;

    /// <summary>
    /// Whether <paramref name="character"/> is alive in the world and of the sender's faction.
    /// </summary>
    public static bool Orders(World world, SimCommand command, CharacterId character) =>
        Of(world, command) is >= 0 and var faction && FactionOf(world, character) == faction;

    /// <summary>
    /// Whether building <paramref name="site"/> belongs to the sender's faction.
    /// </summary>
    public static bool Owns(World world, SimCommand command, string site) =>
        Of(world, command) is >= 0 and var faction && world.Buildings.Find(site) is BuildSite { } found && found.Owner == faction;

    /// <summary>
    /// The faction of <paramref name="character"/>, or -1 when it is gone.
    /// </summary>
    public static int FactionOf(World world, CharacterId character) =>
        world.Characters.TryResolveNext(character, out int slot) && world.Characters.Cold(slot) is { } cold ? cold.Faction : -1;

    /// <summary>
    /// Posts <paramref name="message"/> to the human faction <paramref name="faction"/>; nothing for a faction nobody plays.
    /// </summary>
    public static void Post(World world, int faction, string message)
    {
        if (world.Players.Of(faction) is { } played) world.Post(played, message);
    }

    /// <summary>
    /// Posts <paramref name="message"/> to the faction of <paramref name="character"/>; nothing when nobody plays it.
    /// </summary>
    public static void Post(World world, CharacterId character, string message) => Post(world, FactionOf(world, character), message);
}
