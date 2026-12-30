using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The attacks under way that would strike all round (<see cref="CuirassAbilitySystem"/>): each wearer with the attack's number.
/// </summary>
public sealed record BerserkerSwings(IReadOnlyList<(CharacterId Who, int Attack)> All)
{
    public static BerserkerSwings None { get; } = new([]);
}

/// <summary>
/// Sends a shockwave along the ground from a Berserker as each such attack starts, so it can be seen coming. Display only.
/// </summary>
public sealed class BerserkerWave
{
    const string Effect = "cre_berserk_wave";

    /// <summary>
    /// How long the system emits: long enough for its one ring.
    /// </summary>
    const float Emits = 0.2f;

    HashSet<(CharacterId, int)> _seen = [];
    IReadOnlyList<(CharacterId Who, int Attack)> _swings = [];

    public void Show(IReadOnlyList<(CharacterId Who, int Attack)> swings) => _swings = swings;

    public void Draw(ModContext c)
    {
        var swings = _swings;
        if (swings.Count > 0 && c.HasEffect(Effect))
        {
            foreach (var swing in swings)
            {
                if (_seen.Contains(swing)) continue;

                // the ground between the feet, a little above it so that the ring is not lost in it
                if (c.DrawnAt(EffectAnchor.Bone(swing.Who, "Bip01 L Foot")) is not { } left
                    || c.DrawnAt(EffectAnchor.Bone(swing.Who, "Bip01 R Foot")) is not { } right) continue;

                var ground = (left + right) / 2;
                ground.Y = MathF.Min(left.Y, right.Y) + 2.5f;
                c.PlayEffect(Effect, ground, Emits);
                _seen.Add(swing);
            }
        }

        _seen.IntersectWith(swings);
    }
}
