using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Characters;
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
    static volatile float s_degrees = 12;

    /// <summary>
    /// The rig of the wearer this thread is about to pose; null when it poses anyone else.
    /// </summary>
    [ThreadStatic]
    static SkeletonRig? s_posing;

    /// <summary>
    /// Each rig's two arms.
    /// </summary>
    static readonly ConditionalWeakTable<SkeletonRig, Arm[]> Arms = new();

    /// <summary>
    /// An arm: its upper arm and forearm bones, every bone below the upper arm (itself included), and the other side's upper arm.
    /// </summary>
    sealed record Arm(int Upper, int Fore, int Other, int[] Bones);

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

        var posed = AccessTools.Method(typeof(PoseScratch), nameof(PoseScratch.PoseDerived),
            [typeof(BodyShapeData), typeof(ReadOnlySpan<ActiveLayer>), typeof(BonePose), typeof((float, float)), typeof(bool)]);
        c.Harmony.Patch(posed, postfix: new HarmonyMethod(typeof(ArmSpread), nameof(Posed)));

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
    /// Runs on the posing thread just before the pose is worked out: notes whether it is a wearer's (not a ragdoll's).
    /// </summary>
    public BonePose? ResolveBonePose(in PoseModifierContext context, BonePose? current)
    {
        s_posing = current is null && Wearers.ContainsKey(context.CharacterKey & 0x00FF_FFFF_FFFF_FFFF) ? context.Rig : null;
        return current;
    }

    /// <summary>
    /// After the bones are posed and before the skin and the held items are placed from them: turns each hanging arm outwards.
    /// </summary>
#pragma warning disable IDE1006 // Harmony names the instance so
    static void Posed(PoseScratch __instance)
#pragma warning restore IDE1006
    {
        var rig = s_posing;
        s_posing = null;
        float degrees = s_degrees;
        if (rig is null || degrees <= 0 || __instance.DerivedPosition.Length != rig.BoneCount) return;

        var positions = __instance.DerivedPosition;
        var rotations = __instance.DerivedRotation;
        foreach (var arm in Arms.GetValue(rig, ArmsOf))
        {
            var shoulder = positions[arm.Upper];
            var along = Vector3.Normalize(positions[arm.Fore] - shoulder);
            var outwards = Vector3.Normalize(shoulder - positions[arm.Other]);
            var axis = Vector3.Cross(along, outwards);

            // Full while the arm hangs, nothing once it is raised or reaches forward, so blows and two-handed guards are left alone.
            float hanging = Math.Clamp((-along.Y - 0.5f) / 0.4f, 0, 1);
            if (hanging <= 0 || axis.LengthSquared() < 1e-6f) continue;

            var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), float.DegreesToRadians(degrees) * hanging);
            foreach (int bone in arm.Bones)
            {
                positions[bone] = shoulder + Vector3.Transform(positions[bone] - shoulder, turn);
                rotations[bone] = turn * rotations[bone];
            }
        }
    }

    /// <summary>
    /// The arms <paramref name="rig"/> has.
    /// </summary>
    static Arm[] ArmsOf(SkeletonRig rig)
    {
        int? left = rig.Handle("Bip01 L UpperArm"), right = rig.Handle("Bip01 R UpperArm");
        int? leftFore = rig.Handle("Bip01 L Forearm"), rightFore = rig.Handle("Bip01 R Forearm");
        if (left is not { } l || right is not { } r || leftFore is not { } lf || rightFore is not { } rf) return [];

        return [new(l, lf, r, Below(rig, l)), new(r, rf, l, Below(rig, r))];
    }

    /// <summary>
    /// <paramref name="top"/> and every bone under it.
    /// </summary>
    static int[] Below(SkeletonRig rig, int top)
    {
        var under = new HashSet<int> { top };
        foreach (int bone in rig.Order)
            if (under.Contains(rig.Parent[bone])) under.Add(bone);
        return [.. under];
    }
}
