using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The arms (0 left, 1 right) whose Shock Palm works, published with each snapshot so that a joined player's game lights them too
/// (docs/multiplayer.md).
/// </summary>
public sealed record ShockArms(IReadOnlyList<(CharacterId Who, int Arm)> All)
{
    /// <summary>
    /// No arm lit.
    /// </summary>
    public static ShockArms None { get; } = new([]);
}

/// <summary>
/// Blue sparks on the hands whose Shock Palm works: the snapshot says which (<see cref="ShockArms"/>), the frame draws them. Display only.
/// </summary>
public sealed class ShockGlow
{
    /// <summary>
    /// The mod's own particle system (items/particles/cre_shock_palm.pu).
    /// </summary>
    const string Effect = "cre_shock_palm";

    /// <summary>
    /// The seconds between two renewals.
    /// </summary>
    const double Every = 0.5;

    /// <summary>
    /// The seconds one renewal lasts.
    /// </summary>
    const float Lasts = 1;

    /// <summary>
    /// The most hands lit at once; a mod may keep 64 effects.
    /// </summary>
    const int Most = 24;

    /// <summary>
    /// The arms to light (0 left, 1 right), from the snapshot of the frame.
    /// </summary>
    IReadOnlyList<(CharacterId Who, int Arm)> _arms = [];

    /// <summary>
    /// The seconds left until the next renewal.
    /// </summary>
    double _wait;

    /// <summary>
    /// The arms lit now.
    /// </summary>
    public IReadOnlyList<(CharacterId Who, int Arm)> Arms => _arms;

    /// <summary>
    /// Says which arms are lit from now on; the host's thread.
    /// </summary>
    public void Show(IReadOnlyList<(CharacterId Who, int Arm)> arms) => _arms = arms;

    /// <summary>
    /// Keeps the sparks going on the hands that are drawn; the host's thread, once a frame, with the real <paramref name="seconds"/> since the last one.
    /// </summary>
    public void Draw(ModContext c, double seconds)
    {
        _wait -= seconds;
        if (_wait > 0) return;

        _wait = Every;
        var arms = _arms;
        if (arms.Count == 0 || !c.HasEffect(Effect)) return;

        int lit = 0;
        foreach (var (who, arm) in arms)
        {
            var hand = EffectAnchor.Bone(who, arm == 0 ? "Bip01 L Hand" : "Bip01 R Hand");
            if (c.DrawnAt(hand) is null) continue;

            c.KeepEffect(Effect, hand, Lasts);
            if (++lit == Most) return;
        }
    }
}
