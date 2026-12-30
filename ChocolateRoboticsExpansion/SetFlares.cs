using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// What a set's flash shows.
/// </summary>
public enum FlareKind : byte
{
    /// <summary>The Holy Redeemer bringing a squadmate up.</summary>
    Redeem,

    /// <summary>The Unholy Defiler taking strength from a fallen enemy.</summary>
    Defile,

    /// <summary>A Chosen Plate blow breaking through a block.</summary>
    BrokenBlock,
}

/// <summary>
/// One flash: over <see cref="Who"/>, or between them and <see cref="From"/>, whose blow it was.
/// </summary>
public readonly record struct Flare(int Number, FlareKind Kind, CharacterId Who, CharacterId From, long Until);

/// <summary>
/// The latest flashes.
/// </summary>
public sealed record SetFlares(IReadOnlyList<Flare> All)
{
    public static SetFlares None { get; } = new([]);
}

/// <summary>
/// Keeps what the set abilities just did, for every machine's frame to show (<see cref="FlareShow"/>). Nothing is saved: a flash lasts a moment.
/// </summary>
public sealed class FlareSystem : ITickSystem, ISnapshotSource
{
    /// <summary>
    /// How long a flash stays published, long enough for any frame to see it.
    /// </summary>
    const float Kept = 1;

    int _next;

    public SetFlares Flares { get; private set; } = SetFlares.None;

    public void Add(World world, FlareKind kind, CharacterId who, CharacterId from = default) =>
        Flares = new SetFlares([.. Flares.All, new Flare(++_next, kind, who, from, world.Tick + (long)MathF.Ceiling(Kept / world.TickSeconds))]);

    public void SlowWorld(World world)
    {
        if (Flares.All.Any(f => f.Until <= world.Tick)) Flares = new SetFlares([.. Flares.All.Where(f => f.Until > world.Tick)]);
    }

    public object? Publish(World world) => Flares;
}

/// <summary>
/// Plays each new flash once. Display only.
/// </summary>
public sealed class FlareShow
{
    /// <summary>
    /// How long each system emits.
    /// </summary>
    const float FlareEmits = 0.2f, SparksEmit = 0.12f;

    HashSet<int> _seen = [];
    IReadOnlyList<Flare> _flares = [];

    public void Show(IReadOnlyList<Flare> flares) => _flares = flares;

    public void Draw(ModContext c)
    {
        foreach (var flare in _flares)
        {
            if (!_seen.Add(flare.Number)) continue;

            if (flare.Kind == FlareKind.BrokenBlock) Sparks(c, flare);
            else Burst(c, flare.Kind == FlareKind.Redeem ? "cre_redeem_flare" : "cre_defile_flare", flare.Who);
        }

        _seen.IntersectWith(_flares.Select(f => f.Number));
    }

    static void Burst(ModContext c, string effect, CharacterId who)
    {
        if (!c.HasEffect(effect) || c.DrawnAt(EffectAnchor.Bone(who, "Bip01 L Foot")) is not { } left
            || c.DrawnAt(EffectAnchor.Bone(who, "Bip01 R Foot")) is not { } right) return;

        var ground = (left + right) / 2;
        ground.Y = MathF.Min(left.Y, right.Y) + 8; // high enough that uneven ground cuts little of it
        c.PlayEffect(effect, ground, FlareEmits);
    }

    /// <summary>
    /// Where the blade meets the block: the blocker's chest, a little towards the one who struck.
    /// </summary>
    static void Sparks(ModContext c, in Flare flare)
    {
        const string effect = "cre_chosen_sparks";
        if (!c.HasEffect(effect) || c.DrawnAt(EffectAnchor.Bone(flare.Who, "Bip01 Spine2")) is not { } chest) return;

        var at = c.DrawnAt(EffectAnchor.Bone(flare.From, "Bip01 Spine2")) is { } other ? Vector3.Lerp(chest, other, 0.35f) : chest;
        c.PlayEffect(effect, at, SparksEmit);
    }
}
