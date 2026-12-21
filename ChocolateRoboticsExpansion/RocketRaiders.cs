using Meitou.Data.Characters;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Cannibal bosses in rocket plate armour (docs/armour-models.md "Rocket plate armour"): the leader of a new cannibal squad has a
/// <see cref="Chance"/> of coming in the whole set with the pack. One roll for the set, where the game's own clothing lists roll each slot apart
/// and would hand out single pieces. The pack comes with one fuel. Some of them carry the schematic it is made from. One per world; nothing is saved: the pieces are items like any other.
/// </summary>
public sealed class RocketRaiders(PopulationData data) : ITickSystem, IItemCreatedObserver
{
    /// <summary>
    /// The chance that a cannibal squad's leader wears the set.
    /// </summary>
    public const float Chance = 0.05f;

    /// <summary>
    /// The chance that one who wears the set carries its schematic (<see cref="RocketArmour.SchematicId"/>).
    /// </summary>
    public const float SchematicChance = 0.1f;

    /// <summary>
    /// The FACTION Cannibals. By faction, not by CHARACTER record: a raid's leader is an ordinary Cannibal in the base game and a boss of its own
    /// with Universal Wasteland Expansion.
    /// </summary>
    public const string Cannibals = "518-gamedata.base";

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
    /// Those who rolled the set and do not wear it yet, and whether they carry the schematic: an observer may not change a character itself.
    /// </summary>
    readonly List<(CharacterId Who, bool Schematic)> _chosen = [];

    public void Created(World world, in ItemCreated made)
    {
        if (made.Kind != ItemCreatedKind.SpawnEquipment || made.Character == _last) return;

        _last = made.Character;
        if (!world.Characters.TryResolveNext(made.Character, out int slot) || world.Characters.Cold(slot) is not { IsPlayer: false, Role: (int)SquadRole.Leader } cold
            || data.FactionId(cold.Faction) != Cannibals || UniqueCharacters.IsUnique(data.Db.Find(cold.RecordId)))
            return;

        var roll = new RandomStream(world.Seed, Rng.Mix((ulong)made.Tick) ^ Rng.Key(made.Character), Purpose);
        if (roll.NextFloat() < Chance) _chosen.Add((made.Character, roll.NextFloat() < SchematicChance));
    }

    public void SlowWorld(World world)
    {
        if (_chosen.Count == 0) return;

        foreach (var (who, schematic) in _chosen)
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { Inventory: { } inventory } cold) continue;

            // At the quality the game gives the rest of this character's armour.
            int quality = CharacterGenerator.QualityOfGrade(data.Db.Find(cold.RecordId)?.GetInt("armour grade", 1) ?? 1);
            foreach (string piece in Set)
            {
                if (data.Items.Create(piece, 1, quality) is not { } item) continue;
                if (!InventoryCommands.TryEquip(inventory, item, cold)) InventoryCommands.TryWearBag(inventory, item, cold);
            }

            if (inventory.Backpack is { Contents: { } tank } pack && pack.Record == RocketArmour.PackId && data.Items.Create(RocketPackSystem.Fuel, 1) is { } fuel)
                tank.AddTo("backpack_content", fuel);
            if (schematic && data.Db.Find(RocketArmour.SchematicId) is { } plans && data.Items.Blueprint(plans) is { } blueprint) inventory.Add(blueprint);
            CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);
        }

        _chosen.Clear();
    }
}
