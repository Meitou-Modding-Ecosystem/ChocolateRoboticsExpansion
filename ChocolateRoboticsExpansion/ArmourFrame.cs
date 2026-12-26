using System.Collections.Concurrent;
using System.Globalization;
using Meitou.Game.Rendering.Frame;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Holds the wearers of some power armour in the cuirass's <see cref="FrameShape"/> over every animation (<see cref="FramePose"/>), so that its
/// plates clear the limbs: display only, on the engine's pose hook (Meitou 0.49.0). Who wears what is read from the drawn looks, so it works on a
/// multiplayer client too. The console command <c>armourframe</c> turns it off, scales it and tries a shape on the selected characters.
/// </summary>
public sealed class ArmourFrame : IPoseModifier
{
    #region Wearers

    /// <summary>
    /// How often the drawn looks are read again for who wears a frame, in seconds.
    /// </summary>
    const double ScanSeconds = 0.5;

    /// <summary>
    /// The cuirasses that hold a frame, by record string id.
    /// </summary>
    static readonly Dictionary<string, FrameShape> Cuirasses = new(StringComparer.Ordinal)
    {
        [RedeemerArmour.RedeemerCuirassId] = FrameShape.Redeemer,
        [RedeemerArmour.DefilerCuirassId] = FrameShape.Redeemer,
    };

    /// <summary>
    /// The characters drawn wearing a frame, with its shape.
    /// </summary>
    readonly ConcurrentDictionary<CharacterId, FrameShape> _wearers = new();

    /// <summary>
    /// The characters the console tries a shape on, which beats what they wear (not saved).
    /// </summary>
    readonly ConcurrentDictionary<CharacterId, FrameShape> _tried = new();

    /// <summary>
    /// When the looks were last read (the frame's clock).
    /// </summary>
    double _scanned = double.NegativeInfinity;

    /// <summary>
    /// Registers the modifier, the looks' reading and the console command.
    /// </summary>
    public static ArmourFrame Add(ModContext c)
    {
        var frame = new ArmourFrame();
        c.AddPoseModifier(frame);
        c.AddFrame(f => frame.Scan(f.Snapshot, f.Seconds));
        c.AddConsoleCommand("armourframe", "armourframe [on|off|<percent>|try <shape|none>]",
            "power armour frames: on or off, their size in percent (100 as made), or a shape (redeemer, chunky) tried on the selected characters",
            command => frame.Run(command.Arguments, command.Selected));
        return frame;
    }

    /// <summary>
    /// The shape of the cuirass among <paramref name="worn"/> (record string ids) that holds a frame; null when none does.
    /// </summary>
    public static FrameShape? ShapeOf(IEnumerable<string> worn)
    {
        foreach (var record in worn)
            if (Cuirasses.TryGetValue(record, out var shape)) return shape;
        return null;
    }

    /// <summary>
    /// Reads who wears a frame from the drawn looks, every <see cref="ScanSeconds"/>.
    /// </summary>
    void Scan(WorldSnapshot snapshot, double seconds)
    {
        if (seconds - _scanned < ScanSeconds && seconds >= _scanned) return;

        _scanned = seconds;
        var seen = new HashSet<CharacterId>();
        foreach (var character in snapshot.Characters)
        {
            if (character.DrawnLook() is not { } look || ShapeOf(look.Parts.Select(p => p.Record.StringId)) is not { } shape) continue;

            _wearers[character.Id] = shape;
            seen.Add(character.Id);
        }

        foreach (var id in _wearers.Keys)
            if (!seen.Contains(id)) _wearers.TryRemove(id, out _);
    }

    /// <summary>
    /// The shape <paramref name="character"/> is held in, scaled; null when none.
    /// </summary>
    FrameShape? Held(CharacterId? character)
    {
        if (!_on || character is not { } id) return null;

        return _tried.TryGetValue(id, out var tried) ? tried : _wearers.GetValueOrDefault(id);
    }

    #endregion

    #region Posing

    /// <summary>
    /// The clips (skeleton animation names) a weapon is held in: the guards, attacks and blocks of every weapon kind, those the shipped data
    /// disables too (a mod may turn them on again), and walking, running and standing with a weapon drawn.
    /// </summary>
    static readonly HashSet<string> WeaponClips = new(StringComparer.OrdinalIgnoreCase)
    {
        "stance1", "stance2", "stance3", "guard4", "guard5", "guard6", "guard 1h", "guard pole", "guard hi", "sword ready", "combatstance",
        "chop left", "downward combo", "chop down", "chop down static", "heavy swing", "heavy downcut", "bigchopv2", "desperate attack",
        "block up upper", "blk front hi", "block left upper", "blk right", "blk thrust", "blk rear hi", "blk rear left",
        "walk upper sword", "jog upper sword", "run upper sword", "run upper sword lefty", "stand 1 sword", "stand 1 sword lefty",
    };

    /// <summary>
    /// The polearm's stand, which is also the clip of a prisoner tied to a pole: counted only with a weapon drawn.
    /// </summary>
    const string PoleStand = "stand pole";

    /// <summary>
    /// A wearer is posed again every frame, so a change from the console shows at once, paused or not.
    /// </summary>
    public bool NeedsRepose(long characterKey, CharacterId? character) => Held(character) is not null;

    /// <summary>
    /// Holds a wearer's animated pose in its frame, before the IK, the skin and the held items follow it.
    /// </summary>
    public void AdjustPose(in PoseModifierContext context, PosedSkeleton pose)
    {
        if (context.IsRagdoll || context.IsPortrait || Held(context.Character) is not { } shape) return;

        FramePose.Apply(pose, shape, _percent / 100, OffArmShare(context.Animations, context.WeaponDrawn));
    }

    /// <summary>
    /// The share of <paramref name="animations"/> (by their blend weights) that hold a weapon, 0 to 1; <paramref name="weaponDrawn"/>: whether
    /// the weapon is drawn in hand.
    /// </summary>
    public static float OffArmShare(IReadOnlyList<CharacterPose>? animations, bool weaponDrawn)
    {
        if (animations is null) return 0;

        float share = 0;
        foreach (var animation in animations)
            if (WeaponClips.Contains(animation.Animation) || weaponDrawn && animation.Animation == PoleStand) share += animation.Weight;
        return Math.Clamp(share, 0, 1);
    }

    #endregion

    #region Console

    /// <summary>
    /// Whether frames are held.
    /// </summary>
    volatile bool _on = true;

    /// <summary>
    /// The frames' size, in percent of the shapes as made.
    /// </summary>
    volatile float _percent = 100;

    /// <summary>
    /// Runs <c>armourframe</c>: <c>on</c>, <c>off</c>, a percent, or <c>try</c> a shape (or <c>none</c>) on <paramref name="selected"/>.
    /// </summary>
    string Run(IReadOnlyList<string> words, IReadOnlyList<CharacterId> selected)
    {
        if (words.Count >= 2 && words[0].Equals("try", StringComparison.OrdinalIgnoreCase)) return Try(words[1], selected);
        if (words.Count > 0 && words[0].Equals("on", StringComparison.OrdinalIgnoreCase)) _on = true;
        else if (words.Count > 0 && words[0].Equals("off", StringComparison.OrdinalIgnoreCase)) _on = false;
        else if (words.Count > 0 && float.TryParse(words[0], CultureInfo.InvariantCulture, out float percent)) _percent = Math.Clamp(percent, 0, 200);

        return string.Create(CultureInfo.InvariantCulture,
            $"armourframe {(_on ? "on" : "off")}, {_percent}%, {_wearers.Count} wearer(s), {_tried.Count} trying a shape");
    }

    /// <summary>
    /// Tries shape <paramref name="name"/> on <paramref name="selected"/>, or stops trying with <c>none</c>.
    /// </summary>
    string Try(string name, IReadOnlyList<CharacterId> selected)
    {
        if (selected.Count == 0) return "armourframe try: select the characters first";

        bool none = name.Equals("none", StringComparison.OrdinalIgnoreCase);
        if (!none && !FrameShape.Named.ContainsKey(name)) return $"armourframe try: no shape {name} ({string.Join(", ", FrameShape.Named.Keys)}, none)";

        foreach (var id in selected)
            if (none) _tried.TryRemove(id, out _);
            else _tried[id] = FrameShape.Named[name];
        return string.Create(CultureInfo.InvariantCulture, $"armourframe try {name}: {selected.Count} character(s)");
    }

    #endregion
}
