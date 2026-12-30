using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;

namespace ChocolateRoboticsExpansion.Network;

/// <summary>
/// The mod's snapshot views across machines (docs/multiplayer.md): what the surgery rows, the furnaces, the limb window, the chip question and the
/// Shock Palm sparks and rocket flames read crosses from the server to a joined player's game, where the mod's systems do not run. Each view holds every clan's; the
/// interface shows only the viewer's.
/// </summary>
public static class Views
{
    /// <summary>
    /// Registers every view's codec.
    /// </summary>
    public static void Register(ModContext c)
    {
        c.RegisterSnapshotExtra("surgery", new SurgeryCodec());
        c.RegisterSnapshotExtra("furnaces", new FurnaceCodec());
        c.RegisterSnapshotExtra("limb-console", new ConsoleCodec());
        c.RegisterSnapshotExtra("limb-choice", new ChoiceCodec());
        c.RegisterSnapshotExtra("shock-arms", new ShockCodec());
        c.RegisterSnapshotExtra("rocket-boosts", new BoostCodec());
    }
}

/// <summary>
/// Writes <see cref="SurgeryViews"/> and reads it back. Maps are written in key order, so an unchanged view gives the same bytes.
/// </summary>
public sealed class SurgeryCodec : ISnapshotExtraCodec<SurgeryViews>
{
    public void Write(BinaryWriter writer, SurgeryViews view)
    {
        Wire.WriteList(writer, view.Patients, WritePatient);
        Wire.WriteList(writer, [.. view.Recovering.OrderBy(r => r.Key.Slot).ThenBy(r => r.Key.Generation)], static (w, r) =>
        {
            Wire.WriteId(w, r.Key);
            w.Write(r.Value);
        });
    }

    public SurgeryViews Read(BinaryReader reader) => new(Wire.ReadList(reader, ReadPatient),
        Wire.ReadList(reader, static r => (Wire.ReadId(r), r.ReadDouble())).ToDictionary(r => r.Item1, r => r.Item2));

    static void WritePatient(BinaryWriter w, PatientView p)
    {
        w.Write(p.Site);
        Wire.WriteId(w, p.Patient);
        Wire.WriteList(w, p.Limbs, static (w, limb) => w.Write(limb));
        Wire.WriteList(w, p.Parts, static (w, part) =>
        {
            Wire.WriteId(w, part.Owner);
            w.Write(part.Record);
            w.Write(part.Level);
            w.Write(part.Tag);
            w.Write(part.Name);
            w.Write(part.Slot);
        });
        Wire.WriteList(w, [.. p.Surgeons.OrderBy(s => s.Key.Slot).ThenBy(s => s.Key.Generation)], static (w, s) =>
        {
            Wire.WriteId(w, s.Key);
            w.Write(s.Value);
        });
        w.Write(p.Faction);
    }

    static PatientView ReadPatient(BinaryReader r)
    {
        string site = r.ReadString();
        var patient = Wire.ReadId(r);
        var limbs = Wire.ReadList(r, static r => r.ReadInt32());
        var parts = Wire.ReadList(r, static r =>
            new SparePart(Wire.ReadId(r), r.ReadString(), r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadInt32()));
        var surgeons = Wire.ReadList(r, static r => (Wire.ReadId(r), r.ReadSingle())).ToDictionary(s => s.Item1, s => s.Item2);
        return new PatientView(site, patient, limbs, parts, surgeons, r.ReadInt32());
    }
}

/// <summary>
/// Writes <see cref="FurnaceViews"/> and reads it back.
/// </summary>
public sealed class FurnaceCodec : ISnapshotExtraCodec<FurnaceViews>
{
    public void Write(BinaryWriter writer, FurnaceViews view) => Wire.WriteList(writer, view.All, static (w, f) =>
    {
        w.Write(f.Site);
        w.Write(f.Position.X);
        w.Write(f.Position.Y);
        w.Write(f.Position.Z);
        w.Write(f.Rotation.X);
        w.Write(f.Rotation.Y);
        w.Write(f.Rotation.Z);
        w.Write(f.Rotation.W);
        w.Write(f.Charge.HasValue);
        if (f.Charge is { } charge) w.Write(charge);
        w.Write(f.Burning);
        w.Write(f.Owner);
    });

    public FurnaceViews Read(BinaryReader reader) => new(Wire.ReadList(reader, static r => new FurnaceView(r.ReadString(),
        new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
        r.ReadBoolean() ? r.ReadSingle() : null, r.ReadBoolean(), r.ReadInt32())));
}

/// <summary>
/// Writes the limb windows (<see cref="LimbConsole.Views"/>) and reads them back.
/// </summary>
public sealed class ConsoleCodec : ISnapshotExtraCodec<LimbConsole.Views>
{
    public void Write(BinaryWriter writer, LimbConsole.Views views) => Wire.WriteList(writer, views.All, static (w, v) =>
    {
        w.Write(v.Seat);
        w.Write(v.Number);
        w.Write(v.Title);
        w.Write(v.Help);
        Wire.WriteList(w, v.Rows, static (w, row) =>
        {
            w.Write(row.Limb);
            Wire.WriteList(w, row.Chips, static (w, chip) => w.Write(chip));
        });
        w.Write(v.More);
    });

    public LimbConsole.Views Read(BinaryReader reader) => new(Wire.ReadList(reader, static r => new LimbConsole.View(r.ReadInt32(), r.ReadInt64(),
        r.ReadString(), r.ReadString(),
        Wire.ReadList(r, static r => new LimbConsole.Row(r.ReadString(), Wire.ReadList(r, static r => r.ReadString())),
            LimbConsole.MostRows),
        r.ReadBoolean())));
}

/// <summary>
/// Writes the questions waiting for an answer (<see cref="LimbChoice.Questions"/>) and reads them back.
/// </summary>
public sealed class ChoiceCodec : ISnapshotExtraCodec<LimbChoice.Questions>
{
    public void Write(BinaryWriter writer, LimbChoice.Questions questions) => Wire.WriteList(writer, questions.All, static (w, q) =>
    {
        w.Write(q.Number);
        w.Write(q.Seat);
        w.Write(q.Faction);
        w.Write(q.Title);
        Wire.WriteList(w, q.Lines, static (w, line) => w.Write(line));
    });

    public LimbChoice.Questions Read(BinaryReader reader) => new(Wire.ReadList(reader, static r => new LimbChoice.Question(r.ReadInt64(),
        r.ReadInt32(), r.ReadInt32(), r.ReadString(), Wire.ReadList(r, static r => r.ReadString(), LimbChoice.MostRows))));
}

/// <summary>
/// Writes the lit arms (<see cref="ShockArms"/>) and reads them back.
/// </summary>
public sealed class ShockCodec : ISnapshotExtraCodec<ShockArms>
{
    public void Write(BinaryWriter writer, ShockArms arms) => Wire.WriteList(writer, arms.All, static (w, a) =>
    {
        Wire.WriteId(w, a.Who);
        w.Write(a.Arm);
    });

    public ShockArms Read(BinaryReader reader) => new(Wire.ReadList(reader, static r => (Wire.ReadId(r), r.ReadInt32())));
}

/// <summary>
/// Writes those whose boost runs (<see cref="RocketBoosts"/>) and reads them back.
/// </summary>
public sealed class BoostCodec : ISnapshotExtraCodec<RocketBoosts>
{
    public void Write(BinaryWriter writer, RocketBoosts boosts) => Wire.WriteList(writer, boosts.All, Wire.WriteId);

    public RocketBoosts Read(BinaryReader reader) => new(Wire.ReadList(reader, Wire.ReadId));
}
