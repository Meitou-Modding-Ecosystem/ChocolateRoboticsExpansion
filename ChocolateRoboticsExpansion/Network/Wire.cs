using Meitou.Simulation;

namespace ChocolateRoboticsExpansion.Network;

/// <summary>
/// The pieces the mod's commands and views are written of when they cross between machines (docs/multiplayer.md).
/// </summary>
public static class Wire
{
    /// <summary>
    /// The most items one list may hold: more than any squad, window or world's furnaces.
    /// </summary>
    public const int MostItems = 1 << 16;

    /// <summary>
    /// Writes a character id.
    /// </summary>
    public static void WriteId(BinaryWriter w, CharacterId id)
    {
        w.Write(id.Slot);
        w.Write(id.Generation);
    }

    /// <summary>
    /// Reads a character id.
    /// </summary>
    public static CharacterId ReadId(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32());

    /// <summary>
    /// Writes a list, each item by <paramref name="item"/>.
    /// </summary>
    public static void WriteList<T>(BinaryWriter w, IReadOnlyCollection<T> items, Action<BinaryWriter, T> item)
    {
        w.Write(items.Count);
        foreach (var x in items) item(w, x);
    }

    /// <summary>
    /// Reads a list written by <see cref="WriteList{T}"/>, refusing one longer than <paramref name="most"/>.
    /// </summary>
    public static List<T> ReadList<T>(BinaryReader r, Func<BinaryReader, T> item, int most = MostItems)
    {
        int count = r.ReadInt32();
        if (count < 0 || count > most) throw new InvalidDataException("Chocolate Robotics: a list of " + count + " items.");

        var list = new List<T>(count);
        for (int i = 0; i < count; i++) list.Add(item(r));
        return list;
    }

    /// <summary>
    /// Writes a text that may be missing.
    /// </summary>
    public static void WriteMaybe(BinaryWriter w, string? text)
    {
        w.Write(text is not null);
        if (text is not null) w.Write(text);
    }

    /// <summary>
    /// Reads a text written by <see cref="WriteMaybe"/>.
    /// </summary>
    public static string? ReadMaybe(BinaryReader r) => r.ReadBoolean() ? r.ReadString() : null;
}
