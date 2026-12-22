using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Crab Raiders' bosses all wear the Crazaku Storm Raider set (docs/armour-models.md "Crazaku Storm Raider armour"): the Crab Queen, the
/// captains, and whoever leads a squad of theirs that is no shop. One per world; nothing is saved: the pieces are items like any other.
/// </summary>
public sealed class CrabBosses(PopulationData data) : ITickSystem, IItemCreatedObserver
{
    /// <summary>
    /// The FACTION Crab Raiders.
    /// </summary>
    public const string CrabRaiders = "62806-rebirth.mod";

    /// <summary>
    /// The CHARACTER records that are bosses wherever they stand, as captains do among the crowd at the headquarters.
    /// </summary>
    public static readonly IReadOnlyList<string> Bosses =
    [
        "62827-rebirth.mod", // Crab Queen
        "5008403-HTDCrabRaiderPlus.mod", // Raider Captain (Universal Wasteland Expansion)
        "29-FU (Crab Raiders).mod", // Crab Captain
        "86-FU (Crab Raiders).mod", // Queen's Treasurer
    ];

    /// <summary>
    /// The rank and file, no bosses even at the head of a squad: Crab Raider, Crab Raider Civilian, Crab Patron.
    /// </summary>
    static readonly string[] Ordinary = ["62826-rebirth.mod", "62832-rebirth.mod", "65945-November.mod"];

    /// <summary>
    /// The set, in the order it is put on.
    /// </summary>
    public static readonly IReadOnlyList<string> Set = [CrabArmour.ChestId, CrabArmour.HelmId, CrabArmour.LegsId, CrabArmour.BootsId];

    /// <summary>
    /// The last character told of: its kit is told item by item.
    /// </summary>
    CharacterId _last = CharacterId.None;

    /// <summary>
    /// The new Crab Raiders not looked at yet: an observer may not change a character itself, and its squad is not in the world yet.
    /// </summary>
    readonly List<CharacterId> _new = [];

    public void Created(World world, in ItemCreated made)
    {
        if (made.Kind != ItemCreatedKind.SpawnEquipment || made.Character == _last) return;

        _last = made.Character;
        if (world.Characters.TryResolveNext(made.Character, out int slot) && world.Characters.Cold(slot) is { IsPlayer: false } cold
            && data.FactionId(cold.Faction) == CrabRaiders)
            _new.Add(made.Character);
    }

    public void SlowWorld(World world)
    {
        foreach (var who in _new)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { Inventory: { } inventory } cold
                || !IsBoss(world, cold))
                continue;

            BossKit.Dress(data, cold, inventory, Set);
            CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);
        }

        _new.Clear();
    }

    /// <summary>
    /// Whether <paramref name="cold"/>, a Crab Raider, is a boss.
    /// </summary>
    bool IsBoss(World world, CharacterCold cold)
    {
        if (Bosses.Contains(cold.RecordId)) return true;
        if (cold.Role != (int)SquadRole.Leader || Ordinary.Contains(cold.RecordId) || data.Db.Find(cold.RecordId)?.Type != FcsRecordType.Character)
            return false;

        return world.Squads.Find(cold.SquadId) is { } squad && !(data.Db.Find(squad.TemplateId)?.ReferenceCount("vendors") > 0);
    }
}
