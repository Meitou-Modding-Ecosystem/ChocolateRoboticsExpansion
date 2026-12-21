using Meitou.Data.Characters;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Cannibals in rocket plate armour (docs/armour-models.md "Rocket plate armour"): each cannibal of the raiding parties' two kinds, wherever a squad of
/// theirs is made, has a <see cref="Chance"/> of coming in the whole set with the pack. One roll for the set, where the game's own clothing
/// lists roll each slot apart and would hand out single pieces. One per world; nothing is saved: the pieces are items like any other.
/// </summary>
public sealed class RocketRaiders(PopulationData data) : ITickSystem, IItemCreatedObserver
{
    /// <summary>
    /// The chance that a new cannibal wears the set.
    /// </summary>
    public const float Chance = 0.05f;

    /// <summary>
    /// The CHARACTER records that may: Cannibal and Scrawny Cannibal, the members of the cannibals' raids and roaming squads. Chiefs and the named
    /// ones never do.
    /// </summary>
    public static readonly IReadOnlyList<string> Raiders = ["2604-gamedata.base", "50517-rebirth.mod"];

    /// <summary>
    /// The set, in the order it is put on.
    /// </summary>
    public static readonly IReadOnlyList<string> Set =
        [RocketArmour.CuirassId, RocketArmour.HelmId, RocketArmour.GreavesId, RocketArmour.BootsId, RocketArmour.PackId];

    /// <summary>
    /// The random stream of the roll.
    /// </summary>
    const RngPurpose Purpose = (RngPurpose)8145;

    /// <summary>
    /// The last character told of: its kit is told item by item.
    /// </summary>
    CharacterId _last = CharacterId.None;

    /// <summary>
    /// Those who rolled the set and do not wear it yet: an observer may not change a character itself.
    /// </summary>
    readonly List<CharacterId> _chosen = [];

    public void Created(World world, in ItemCreated made)
    {
        if (made.Kind != ItemCreatedKind.SpawnEquipment || made.Character == _last) return;

        _last = made.Character;
        if (!world.Characters.TryResolveNext(made.Character, out int slot) || world.Characters.Cold(slot) is not { IsPlayer: false } cold
            || !Raiders.Contains(cold.RecordId))
            return;

        if (new RandomStream(world.Seed, Rng.Mix((ulong)made.Tick) ^ Rng.Key(made.Character), Purpose).NextFloat() < Chance) _chosen.Add(made.Character);
    }

    public void SlowWorld(World world)
    {
        if (_chosen.Count == 0) return;

        foreach (var who in _chosen)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { Inventory: { } inventory } cold) continue;

            // At the quality the game gives the rest of this character's armour.
            int quality = CharacterGenerator.QualityOfGrade(data.Db.Find(cold.RecordId)?.GetInt("armour grade", 1) ?? 1);
            foreach (string piece in Set)
            {
                if (data.Items.Create(piece, 1, quality) is not { } item) continue;
                if (!InventoryCommands.TryEquip(inventory, item, cold)) InventoryCommands.TryWearBag(inventory, item, cold);
            }

            CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);
        }

        _chosen.Clear();
    }
}
