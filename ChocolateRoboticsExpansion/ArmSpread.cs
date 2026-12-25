using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// A test of holding a Holy Redeemer or Unholy Defiler wearer's hanging arms out from the body, over every animation. Display only. The console
/// command <c>armspread</c> sets the angle.
/// </summary>
public sealed class ArmSpread : ITickSystem, IPoseModifier
{
    /// <summary>
    /// The most the angle can be set to, in degrees.
    /// </summary>
    const float Most = 45;

    /// <summary>
    /// The draw keys of the characters wearing one of the cuirasses (without the world epoch in the top byte).
    /// </summary>
    static readonly ConcurrentDictionary<long, bool> Wearers = new();

    /// <summary>
    /// The angle in degrees; 0 turns the test off.
    /// </summary>
    static volatile float s_degrees = 17;

    /// <summary>
    /// Registers the system, the modifier, the patch and the console command.
    /// </summary>
    public static void Add(ModContext c)
    {
        var spread = new ArmSpread();
        c.AddSystem("arm-spread", _ =>
        {
            Wearers.Clear();
            return spread;
        }, SystemAnchor.End);
        c.AddPoseModifier(spread);

        c.AddConsoleCommand("armspread", "armspread [degrees]", "hold Redeemer and Defiler arms out from the body (0 turns it off)", command =>
        {
            if (command.Arguments.Count > 0 && float.TryParse(command.Arguments[^1], CultureInfo.InvariantCulture, out float degrees))
                s_degrees = Math.Clamp(degrees, 0, Most);
            return string.Create(CultureInfo.InvariantCulture, $"armspread {s_degrees} degrees, {Wearers.Count} wearer(s)");
        });
    }

    /// <summary>
    /// Notes who wears one of the cuirasses, each character once a second or so.
    /// </summary>
    public void SlowWorld(World world)
    {
        var table = world.Characters;
        for (int slot = (int)(world.Tick % 30); slot < table.HighWater; slot += 30)
        {
            if (!table.Next[slot].Alive) continue;

            var id = table.IdOf(slot);
            long key = ((long)id.Slot << 32 | (uint)id.Generation) + 1;
            string? cuirass = table.Cold(slot)?.Inventory?.Items.FirstOrDefault(i => i.Section == "armour")?.Record;
            if (cuirass == RedeemerArmour.RedeemerCuirassId || cuirass == RedeemerArmour.DefilerCuirassId) Wearers[key] = true;
            else Wearers.TryRemove(key, out _);
        }
    }

    /// <summary>
    /// A wearer is posed again every frame, so a new angle shows at once, paused or not.
    /// </summary>
    public bool NeedsRepose(long characterKey) => Wearers.ContainsKey(characterKey & 0x00FF_FFFF_FFFF_FFFF);

    /// <summary>
    /// Holds each hanging arm of a wearer at least the angle out from the body (a ragdoll's is left alone).
    /// </summary>
    public void AdjustPose(in PoseModifierContext context, PosedSkeleton pose)
    {
        float degrees = s_degrees;
        if (degrees <= 0 || context.IsRagdoll || !Wearers.ContainsKey(context.CharacterKey & 0x00FF_FFFF_FFFF_FFFF)) return;

        Spread(pose, "L", "R", degrees);
        Spread(pose, "R", "L", degrees);
    }

    /// <summary>
    /// One arm: full while it hangs, nothing once it is raised or reaches forward, so blows and two-handed guards are left alone.
    /// </summary>
    static void Spread(PosedSkeleton pose, string side, string other, float degrees)
    {
        if (pose.Bone($"Bip01 {side} UpperArm") is not { } upper || pose.Bone($"Bip01 {side} Forearm") is not { } fore
            || pose.Bone($"Bip01 {other} UpperArm") is not { } opposite) return;

        var shoulder = pose.Position(upper);
        float hanging = Math.Clamp((-Vector3.Normalize(pose.Position(fore) - shoulder).Y - 0.5f) / 0.4f, 0, 1);
        if (hanging > 0) pose.LeanAtLeast(upper, fore, shoulder - pose.Position(opposite), float.DegreesToRadians(degrees), hanging);
    }
}
