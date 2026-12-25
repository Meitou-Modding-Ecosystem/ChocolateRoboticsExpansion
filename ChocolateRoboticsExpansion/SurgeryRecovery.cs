using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The patients still weak from an operation (docs/surgery.md "Recovery"), by lasting id, with the game hours each has left. Saved.
/// </summary>
public sealed class SurgeryRecovery
{
    /// <summary>
    /// The key of the weakness among a character's modifiers.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".surgery";

    /// <summary>
    /// The share of each weak skill that is gone while recovering.
    /// </summary>
    public const float Weakness = 0.3f;

    /// <summary>
    /// How many times as fast it passes in a bed.
    /// </summary>
    public const float InBed = 2;

    /// <summary>
    /// The skills that are weak.
    /// </summary>
    static readonly StatsEnumerated[] Weak =
    [
        StatsEnumerated.Strength, StatsEnumerated.Dexterity, StatsEnumerated.Athletics, StatsEnumerated.MeleeAttack, StatsEnumerated.MeleeDefence,
        StatsEnumerated.Dodge,
    ];

    /// <summary>
    /// The format's number.
    /// </summary>
    const byte Version = 1;

    /// <summary>
    /// The hours left of each patient.
    /// </summary>
    readonly Dictionary<LastingId, double> _left = [];

    /// <summary>
    /// The hours a character has left to recover; 0 for one that is well.
    /// </summary>
    public double HoursLeft(CharacterCold cold) => cold.LastingId.IsNone ? 0 : _left.GetValueOrDefault(cold.LastingId);

    /// <summary>
    /// Makes a patient weak for <paramref name="hours"/>, or for what is left of an earlier operation when that is longer.
    /// </summary>
    public void Start(World world, CharacterId patient, double hours)
    {
        var id = world.LastingIds.GetOrGive(patient);
        _left[id] = Math.Max(_left.GetValueOrDefault(id), hours);
        Weaken(world, patient);
    }

    /// <summary>
    /// Passes <paramref name="hours"/> for the patients in the world, twice that for those in a bed.
    /// </summary>
    public void Pass(World world, double hours)
    {
        if (_left.Count == 0) return;

        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { Stats: not null } cold || HoursLeft(cold) is not (> 0 and var left)) continue;

            var who = table.IdOf(slot);
            left -= hours * (cold.InSomething == HeldState.Bed ? InBed : 1);
            if (left > 0 && cold.Medical is { Dead: false })
            {
                _left[cold.LastingId] = left;
                Weaken(world, who);
                continue;
            }

            _left.Remove(cold.LastingId);
            world.Modifiers.ForCharacter(who).RemoveAll(Key);
            if (left <= 0 && cold.IsPlayer) Clans.Post(world, cold.Faction, ModText.Format("{1} has recovered from surgery", cold.Name));
        }
    }

    /// <summary>
    /// Sets the weakness unless it is there already, as after a load it is not.
    /// </summary>
    static void Weaken(World world, CharacterId who)
    {
        var modifiers = world.Modifiers.ForCharacter(who);
        if (modifiers.All.Count(m => m.Key == Key) == Weak.Length) return;

        foreach (var skill in Weak) modifiers.Set(Key, ModifierTarget.Of(skill), ModifierOp.Scale, -Weakness);
    }

    /// <summary>
    /// Writes the hours left, without those of characters gone for good. A null world has not run yet.
    /// </summary>
    public void Write(Stream stream, World? world)
    {
        if (world is not null && _left.Count > 0)
        {
            var kept = world.LastingIds.KeptIds();
            foreach (var id in _left.Keys.Where(id => !kept.Contains(id)).ToList()) _left.Remove(id);
        }

        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(_left.Count);
        foreach (var (id, hours) in _left.OrderBy(p => p.Key.Value))
        {
            writer.Write(id.Value);
            writer.Write(hours);
        }
    }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote; a newer format is left alone.
    /// </summary>
    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadByte() != Version) return;

        for (int count = reader.ReadInt32(); count > 0; count--) _left[new LastingId(reader.ReadUInt64())] = reader.ReadDouble();
    }
}
