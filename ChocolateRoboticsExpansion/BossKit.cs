using Meitou.Data.Characters;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Dresses a new character in a whole set of armour. The game's own clothing lists roll each slot apart and would hand out single pieces.
/// </summary>
static class BossKit
{
    /// <summary>
    /// Puts <paramref name="set"/> on <paramref name="cold"/>, each piece in place of what it wears there, at the quality the game gives the rest
    /// of this character's armour. The caller refreshes the character (<see cref="CharacterRefresh"/>).
    /// </summary>
    public static void Dress(PopulationData data, CharacterCold cold, Inventory inventory, IReadOnlyList<string> set)
    {
        int quality = CharacterGenerator.QualityOfGrade(data.Db.Find(cold.RecordId)?.GetInt("armour grade", 1) ?? 1);
        foreach (string piece in set)
        {
            if (data.Items.Create(piece, 1, quality) is not { } item) continue;

            var worn = inventory.Items.Where(i => i.Section == item.EquipmentSection && i.Section != "").ToList();
            foreach (var old in worn) inventory.Items.Remove(old);
            if (!InventoryCommands.TryEquip(inventory, item, cold) && !InventoryCommands.TryWearBag(inventory, item, cold)) inventory.Items.AddRange(worn);
        }
    }
}
