using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The chips of the limbs characters wear, kept for the save: the game writes the mod tags of carried items but not those of a fitted limb, so a load
/// would empty it. Kept by lasting id; each character gets its chips back the first time it is seen in a world (docs/limb-chips.md "Saves").
/// </summary>
public sealed class FittedChips
{
    /// <summary>
    /// The format's number.
    /// </summary>
    const byte Version = 1;

    /// <summary>
    /// The limb slots of a body.
    /// </summary>
    const int Slots = 4;

    /// <summary>
    /// The chipped limbs of each character: slot, limb record and codes.
    /// </summary>
    readonly Dictionary<LastingId, List<(int Slot, string Limb, string Codes)>> _kept = [];

    /// <summary>
    /// The characters seen in this world.
    /// </summary>
    readonly HashSet<CharacterId> _seen = [];

    /// <summary>
    /// The first time a character is seen, puts its kept chips back on the limbs that came without; then keeps what its limbs hold. In a serial step.
    /// </summary>
    public void Look(World world, CharacterId who, CharacterCold cold, MedicalState medical)
    {
        if (_seen.Add(who) && !cold.LastingId.IsNone && _kept.TryGetValue(cold.LastingId, out var kept))
        {
            foreach (var (slot, limb, codes) in kept)
                if (medical.LimbPart(slot)?.ReplacementItem is { } item && item.Record == limb && item.TagOf(RoboticsMod.Id).Length == 0)
                    item.SetTag(RoboticsMod.Id, codes);
        }

        // Given ahead of need: none can be given during a save, and a chipped limb may be fitted just before one.
        if ((medical.HasProsthetics || cold.IsPlayer) && cold.LastingId.IsNone) world.LastingIds.GetOrGive(who);
        Keep(cold.LastingId, medical);
    }

    /// <summary>
    /// Forgets the characters that left the world; what their limbs hold stays kept.
    /// </summary>
    public void Forget(World world) => _seen.RemoveWhere(who => !world.Characters.TryResolveNext(who, out _));

    /// <summary>
    /// Writes the chips as they are now: those of the characters in <paramref name="world"/> read again, the others' as last seen, without those of
    /// characters gone for good. A null world has not run yet.
    /// </summary>
    public void Write(Stream stream, World? world)
    {
        if (world is not null)
        {
            foreach (var who in _seen)
                if (world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { Medical: { } medical } cold) Keep(cold.LastingId, medical);
            if (_kept.Count > 0)
            {
                var alive = world.LastingIds.KeptIds();
                foreach (var id in _kept.Keys.Where(id => !alive.Contains(id)).ToList()) _kept.Remove(id);
            }
        }

        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(_kept.Count);
        foreach (var (id, limbs) in _kept.OrderBy(k => k.Key.Value))
        {
            writer.Write(id.Value);
            writer.Write(limbs.Count);
            foreach (var (slot, limb, codes) in limbs)
            {
                writer.Write(slot);
                writer.Write(limb);
                writer.Write(codes);
            }
        }
    }

    /// <summary>
    /// Reads what <see cref="Write"/> wrote; a newer format is left alone.
    /// </summary>
    public void Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadByte() != Version) return;

        int count = reader.ReadInt32();
        for (int k = 0; k < count; k++)
        {
            var id = new LastingId(reader.ReadUInt64());
            var limbs = new List<(int, string, string)>();
            for (int left = reader.ReadInt32(); left > 0; left--) limbs.Add((reader.ReadInt32(), reader.ReadString(), reader.ReadString()));
            _kept[id] = limbs;
        }
    }

    /// <summary>
    /// Keeps what the limbs of <paramref name="medical"/> hold now.
    /// </summary>
    void Keep(LastingId id, MedicalState medical)
    {
        if (id.IsNone) return;

        List<(int, string, string)>? limbs = null;
        for (int slot = 0; slot < Slots; slot++)
        {
            if (medical.LimbPart(slot)?.ReplacementItem is not { } item || item.TagOf(RoboticsMod.Id) is not { Length: > 0 } codes) continue;
            (limbs ??= []).Add((slot, item.Record, codes));
        }

        if (limbs is null) _kept.Remove(id);
        else _kept[id] = limbs;
    }
}
