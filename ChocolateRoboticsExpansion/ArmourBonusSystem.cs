using System.Collections.Concurrent;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The balance table's bonuses that an ARMOUR record has no field for, given while the piece is worn, powered or not: melee defence by the
/// piece's quality, athletics, and what counts only inside a building (<see cref="ArmourBalance"/>). The rocket pack's own defence and athletics
/// too.
/// </summary>
public sealed class ArmourBonusSystem : ITickSystem
{
    /// <summary>
    /// The key of the modifiers.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".armour";

    /// <summary>
    /// The ticks between two looks at one character.
    /// </summary>
    public const int Interval = 60;

    /// <summary>
    /// What each character's armour gives them now.
    /// </summary>
    readonly Dictionary<CharacterId, (int Defence, int Athletics, int Indoors)> _given = [];

    /// <summary>
    /// What <paramref name="inventory"/>'s worn pieces and rocket pack give; <paramref name="indoors"/>: whether what counts only inside does.
    /// </summary>
    public static (int Defence, int Athletics, int Indoors) Of(Inventory inventory, bool indoors)
    {
        var sum = (Defence: 0, Athletics: 0, Indoors: 0);
        foreach (var item in inventory.Items)
        {
            if (!InventoryCommands.IsEquipmentSection(item.Section) || ArmourBalance.Find(item.Record) is not { } balance) continue;
            sum.Defence += balance.Defence.AtGrade(ArmourTooltip.GradeOf(item.Level));
            sum.Athletics += balance.Athletics;
            if (indoors) sum.Indoors += balance.Indoors;
        }

        if (inventory.Backpack?.Record == RocketArmour.PackId)
        {
            sum.Defence += ArmourBalance.Pack.DefencePenalty;
            sum.Athletics += ArmourBalance.Pack.Athletics;
        }

        return sum;
    }

    public void SlowWorld(World world)
    {
        var table = world.Characters;
        for (int slot = (int)(world.Tick % Interval); slot < table.HighWater; slot += Interval)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { Stats: not null } cold) continue;

            var who = table.IdOf(slot);
            var bonus = cold.Inventory is { } inventory && cold.Medical is not { Dead: true }
                ? Of(inventory, world.Sight.InCloseQuarters(slot))
                : default;
            if (bonus == default && !_given.ContainsKey(who)) continue;

            var modifiers = world.Modifiers.ForCharacter(who);
            if (bonus == _given.GetValueOrDefault(who) && modifiers.All.Any(m => m.Key == Key)) continue; // a new body starts without them

            modifiers.RemoveAll(Key);
            if (bonus == default)
            {
                _given.Remove(who);
                continue;
            }

            _given[who] = bonus;
            Give(StatsEnumerated.MeleeAttack, bonus.Indoors);
            Give(StatsEnumerated.MartialArts, bonus.Indoors);
            Give(StatsEnumerated.MeleeDefence, bonus.Defence + bonus.Indoors);
            Give(StatsEnumerated.Athletics, bonus.Athletics);

            void Give(StatsEnumerated stat, int amount)
            {
                if (amount == 0) return;
                modifiers.Set(Key, ModifierTarget.Of(stat), ModifierOp.Add, amount);
                if (amount < 0) modifiers.Set(Key, ModifierTarget.Of(stat), ModifierOp.Floor, 1);
            }
        }

        if (world.Tick % (Interval * 60) == 0)
        {
            foreach (var gone in _given.Keys.Where(id => !table.TryResolveNext(id, out _)).ToList()) _given.Remove(gone);
        }
    }
}
