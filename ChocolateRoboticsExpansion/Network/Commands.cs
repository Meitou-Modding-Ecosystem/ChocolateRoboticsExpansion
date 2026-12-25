using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;

namespace ChocolateRoboticsExpansion.Network;

/// <summary>
/// The mod's commands across machines (docs/multiplayer.md): each command type the interface sends, its codec and the check a server runs on one a
/// joined player sends. A player may order only their own faction's characters, at their own faction's buildings. The systems check the same again
/// for every command, the host's included.
/// </summary>
public static class Commands
{
    /// <summary>
    /// The most characters one command may name: more than any squad.
    /// </summary>
    public const int MaxCharacters = 256;

    /// <summary>
    /// Registers every command type the interface sends.
    /// </summary>
    public static void Register(ModContext context) => Register(new ContextSink(context));

    /// <summary>
    /// Hands every command type the interface sends to <paramref name="sink"/>.
    /// </summary>
    public static void Register(ICommandSink sink)
    {
        sink.Add("operate", Codec<OperateCommand>.Of(WriteOperate, ReadOperate), AllowsOperate);
        sink.Add("move-core", Codec<MoveCoreCommand>.Of(WriteMoveCore, ReadMoveCore), (world, c) => AtOwnBuilding(world, c, c.Characters, c.Site));
        sink.Add("customize-limbs", Codec<CustomizeLimbsCommand>.Of(WriteCustomize, ReadCustomize),
            (world, c) => AtOwnBuilding(world, c, c.Characters, c.Site));
        sink.Add("choose-limb", Codec<ChooseLimbCommand>.Of(WriteChoose, ReadChoose), Seated);
        sink.Add("limb-slot", Codec<LimbSlotCommand>.Of(WriteSlot, ReadSlot), Seated);
    }

    #region Checks

    /// <summary>
    /// Whether the surgeon, the patient and the prosthetic's carrier are all of the sender's faction.
    /// </summary>
    public static bool AllowsOperate(World world, OperateCommand c) =>
        Clans.Orders(world, c, c.Surgeon) && Clans.Orders(world, c, c.Patient) && (c.Part is not { } part || Clans.Orders(world, c, part.Owner));

    /// <summary>
    /// Whether the building is the sender's faction's and every one of <paramref name="characters"/> (one at least, not more than
    /// <see cref="MaxCharacters"/>) is of that faction.
    /// </summary>
    public static bool AtOwnBuilding(World world, SimCommand c, IReadOnlyList<CharacterId> characters, string site) =>
        characters.Count is > 0 and <= MaxCharacters && Clans.Owns(world, c, site) && characters.All(who => Clans.Orders(world, c, who));

    /// <summary>
    /// Whether the sender's seat is at the world: the answer goes only to a window shown to that seat (<see cref="LimbChoice"/>,
    /// <see cref="LimbConsole"/>).
    /// </summary>
    static bool Seated(World world, SimCommand c) => Clans.Of(world, c) >= 0;

    #endregion

    #region Codecs

    static void WriteOperate(BinaryWriter w, OperateCommand c)
    {
        Wire.WriteId(w, c.Surgeon);
        w.Write(c.Site);
        Wire.WriteId(w, c.Patient);
        w.Write(c.Slot);
        w.Write(c.Part is not null);
        if (c.Part is not { } part) return;

        Wire.WriteId(w, part.Owner);
        w.Write(part.Record);
        w.Write(part.Level);
        w.Write(part.Tag);
        w.Write(part.Name);
        w.Write(part.Slot);
    }

    static OperateCommand ReadOperate(BinaryReader r, long tick)
    {
        var surgeon = Wire.ReadId(r);
        string site = r.ReadString();
        var patient = Wire.ReadId(r);
        int slot = r.ReadInt32();
        var part = r.ReadBoolean()
            ? new SparePart(Wire.ReadId(r), r.ReadString(), r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadInt32())
            : null;
        return new OperateCommand(surgeon, site, patient, slot, part) { Tick = tick };
    }

    static void WriteMoveCore(BinaryWriter w, MoveCoreCommand c)
    {
        Wire.WriteList(w, c.Characters, Wire.WriteId);
        w.Write(c.Site);
        w.Write(c.In);
    }

    static MoveCoreCommand ReadMoveCore(BinaryReader r, long tick) =>
        new(Wire.ReadList(r, Wire.ReadId, MaxCharacters), r.ReadString(), r.ReadBoolean()) { Tick = tick };

    static void WriteCustomize(BinaryWriter w, CustomizeLimbsCommand c)
    {
        Wire.WriteList(w, c.Characters, Wire.WriteId);
        w.Write(c.Site);
    }

    static CustomizeLimbsCommand ReadCustomize(BinaryReader r, long tick) =>
        new(Wire.ReadList(r, Wire.ReadId, MaxCharacters), r.ReadString()) { Tick = tick };

    static void WriteChoose(BinaryWriter w, ChooseLimbCommand c)
    {
        w.Write(c.Question);
        w.Write(c.Row);
    }

    static ChooseLimbCommand ReadChoose(BinaryReader r, long tick) => new(r.ReadInt64(), r.ReadInt32()) { Tick = tick };

    static void WriteSlot(BinaryWriter w, LimbSlotCommand c)
    {
        w.Write(c.View);
        w.Write(c.Row);
        w.Write(c.Slot);
    }

    static LimbSlotCommand ReadSlot(BinaryReader r, long tick) => new(r.ReadInt64(), r.ReadInt32(), r.ReadInt32()) { Tick = tick };

    #endregion
}

/// <summary>
/// Where the mod's command types go: the mod's context in the game, a list in the tests.
/// </summary>
public interface ICommandSink
{
    /// <summary>
    /// Takes the command type <typeparamref name="T"/> by <paramref name="name"/>, with its codec and its check.
    /// </summary>
    void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand;
}

/// <summary>
/// Registers command types with the mod's context.
/// </summary>
sealed class ContextSink(ModContext context) : ICommandSink
{
    public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
        context.RegisterCommand(name, codec, allow);
}

/// <summary>
/// A command codec from a writer and a reader.
/// </summary>
public sealed class Codec<T>(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) : ICommandCodec<T> where T : SimCommand
{
    /// <summary>
    /// The codec of <paramref name="write"/> and <paramref name="read"/>.
    /// </summary>
    public static Codec<T> Of(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) => new(write, read);

    public void Write(BinaryWriter writer, T command) => write(writer, command);

    public T Read(BinaryReader reader, long tick) => read(reader, tick);
}
