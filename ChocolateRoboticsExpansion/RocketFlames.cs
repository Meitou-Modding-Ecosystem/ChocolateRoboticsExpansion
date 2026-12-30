using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Those whose rocket pack boost runs, published with each snapshot so that a joined player's game draws their flames too (docs/multiplayer.md).
/// </summary>
public sealed record RocketBoosts(IReadOnlyList<CharacterId> All);

/// <summary>
/// Flames and smoke behind those whose boost runs: from the two tanks of the pack and the two hip thrusters, down and backwards. The effects are
/// at points of the world, so what has left a nozzle stays behind the runner. Display only.
/// </summary>
public sealed class RocketFlames
{
    /// <summary>
    /// The mod's own particle systems (items/particles).
    /// </summary>
    public const string Flame = "cre_rocket_flame", Smoke = "cre_rocket_smoke";

    /// <summary>
    /// The seconds an effect emits without being renewed: it is renewed every frame.
    /// </summary>
    const float Lasts = 0.2f;

    /// <summary>
    /// The most wearers drawn at once; a mod may keep 64 effects.
    /// </summary>
    const int Most = 8;

    /// <summary>
    /// The wearers from the snapshot of the frame.
    /// </summary>
    IReadOnlyList<CharacterId> _wearers = [];

    /// <summary>
    /// Says whose boost runs from now on; the host's thread.
    /// </summary>
    public void Show(IReadOnlyList<CharacterId> wearers) => _wearers = wearers;

    /// <summary>
    /// The nozzles of someone facing <paramref name="forward"/> (level, length 1): the pack's two tanks below the chest, then the two hip
    /// thrusters.
    /// </summary>
    internal static Vector3[] Nozzles(Vector3 chest, Vector3 hips, Vector3 forward)
    {
        var right = Vector3.Cross(forward, Vector3.UnitY);
        var pack = chest - forward * 2.4f - Vector3.UnitY * 1.5f;
        var belt = hips - forward * 1.6f - Vector3.UnitY * 0.5f;

        return [pack - right * 0.8f, pack + right * 0.8f, belt - right * 1.8f, belt + right * 1.8f];
    }

    /// <summary>
    /// The way someone with these hip joints faces (level, length 1), running or standing; zero when the two are one above the other.
    /// </summary>
    internal static Vector3 Facing(Vector3 leftThigh, Vector3 rightThigh)
    {
        var forward = Vector3.Cross(Vector3.UnitY, rightThigh - leftThigh);

        return forward == Vector3.Zero ? forward : Vector3.Normalize(forward);
    }

    /// <summary>
    /// The turn that points a system's down (-Y) down and backwards from <paramref name="forward"/>.
    /// </summary>
    internal static Quaternion Backwards(Vector3 forward) => Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY)), -MathF.PI / 4);

    /// <summary>
    /// Keeps the flames going on those who are drawn; the host's thread, once a frame.
    /// </summary>
    public void Draw(ModContext c)
    {
        var wearers = _wearers;
        if (wearers.Count == 0 || !c.HasEffect(Flame)) return;

        int drawn = 0;
        foreach (var who in wearers)
        {
            if (c.DrawnAt(EffectAnchor.Bone(who, "Bip01 Spine2")) is not { } chest || c.DrawnAt(EffectAnchor.Bone(who, "Bip01 Pelvis")) is not { } hips) continue;

            if (c.DrawnAt(EffectAnchor.Bone(who, "Bip01 L Thigh")) is not { } left || c.DrawnAt(EffectAnchor.Bone(who, "Bip01 R Thigh")) is not { } right) continue;

            var forward = Facing(left, right);
            if (forward == Vector3.Zero) continue;

            var turn = Backwards(forward);
            var nozzles = Nozzles(chest, hips, forward);
            for (int i = 0; i < nozzles.Length; i++)
                c.KeepEffect(Flame, EffectAnchor.Tracked($"rocket-{who}-{i}", nozzles[i], turn), Lasts);
            c.KeepEffect(Smoke, EffectAnchor.Tracked($"rocket-{who}-smoke", (nozzles[0] + nozzles[1]) / 2, turn), Lasts);
            if (++drawn == Most) return;
        }
    }
}
