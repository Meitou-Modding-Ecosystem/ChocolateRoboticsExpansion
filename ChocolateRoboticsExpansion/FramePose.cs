using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Data.Characters;
using Meitou.Modding;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Holds an animated pose in a <see cref="FrameShape"/>, in order: the shoulders moved out, the legs spread with the feet kept on the ground, the
/// hanging wrists leant out (measured from the moved shoulders) and the off arm held clear. Model space: +X left, +Y up, +Z forward.
/// </summary>
public static class FramePose
{
    #region Bones

    /// <summary>
    /// The most a hanging arm is leant out beyond where the animation holds it, in degrees.
    /// </summary>
    const float MostLean = 45;

    /// <summary>
    /// Each rig's bones; <see cref="Bones.None"/> for a rig without a person's arms and legs.
    /// </summary>
    static readonly ConditionalWeakTable<SkeletonRig, Bones> Rigs = new();

    /// <summary>
    /// An arm: its upper arm, forearm and hand.
    /// </summary>
    readonly record struct Arm(int Upper, int Fore, int Hand);

    /// <summary>
    /// A leg: its thigh, calf and foot.
    /// </summary>
    readonly record struct Leg(int Thigh, int Calf, int Foot);

    /// <summary>
    /// The bones the frame moves; <see cref="Valid"/> false when the rig lacks one.
    /// </summary>
    sealed record Bones(bool Valid, int Pelvis, int Spine, int Neck, Arm Left, Arm Right, Leg LeftLeg, Leg RightLeg)
    {
        /// <summary>
        /// A rig the frame leaves alone.
        /// </summary>
        public static readonly Bones None = new(false, 0, 0, 0, default, default, default, default);
    }

    /// <summary>
    /// The bones of <paramref name="rig"/>.
    /// </summary>
    static Bones BonesOf(SkeletonRig rig) => Rigs.GetValue(rig, Find);

    /// <summary>
    /// Looks the frame's bones up by their names.
    /// </summary>
    static Bones Find(SkeletonRig rig)
    {
        int? pelvis = rig.Handle("Bip01 Pelvis"), spine = rig.Handle("Bip01 Spine2"), neck = rig.Handle("Bip01 Neck");
        if (pelvis is not { } p || spine is not { } s || neck is not { } n) return Bones.None;
        if (ArmOf(rig, "L") is not { } left || ArmOf(rig, "R") is not { } right) return Bones.None;
        if (LegOf(rig, "L") is not { } leftLeg || LegOf(rig, "R") is not { } rightLeg) return Bones.None;

        return new(true, p, s, n, left, right, leftLeg, rightLeg);
    }

    /// <summary>
    /// The arm of <paramref name="side"/> (L or R); null when a bone is missing.
    /// </summary>
    static Arm? ArmOf(SkeletonRig rig, string side) =>
        rig.Handle($"Bip01 {side} UpperArm") is { } upper && rig.Handle($"Bip01 {side} Forearm") is { } fore
            && rig.Handle($"Bip01 {side} Hand") is { } hand ? new Arm(upper, fore, hand) : null;

    /// <summary>
    /// The leg of <paramref name="side"/> (L or R); null when a bone is missing.
    /// </summary>
    static Leg? LegOf(SkeletonRig rig, string side) =>
        rig.Handle($"Bip01 {side} Thigh") is { } thigh && rig.Handle($"Bip01 {side} Calf") is { } calf
            && rig.Handle($"Bip01 {side} Foot") is { } foot ? new Leg(thigh, calf, foot) : null;

    #endregion

    #region Frame

    /// <summary>
    /// Holds <paramref name="pose"/> in <paramref name="shape"/>, its distances and angles times <paramref name="share"/> (1: as made), the off arm
    /// as far as <paramref name="offArm"/> (0 to 1: the share of the pose's animations it is held clear in).
    /// </summary>
    public static void Apply(PosedSkeleton pose, FrameShape shape, float share, float offArm)
    {
        var bones = BonesOf(pose.Rig);
        if (!bones.Valid || share <= 0) return;

        MoveShoulders(pose, bones, shape.ShoulderOut * share);
        SpreadLegs(pose, bones, shape.LegSpread * share);
        LeanWrists(pose, bones, (shape.WristNarrowest, shape.WristPerThigh), share);
        if (shape.OffArmClear) HoldOffArm(pose, bones, shape, Math.Clamp(offArm, 0, 1) * Math.Min(share, 1));
    }

    #endregion

    #region Shoulders

    /// <summary>
    /// Moves each shoulder joint <paramref name="distance"/> out along the line between the shoulders, its arm with it.
    /// </summary>
    static void MoveShoulders(PosedSkeleton pose, Bones bones, float distance)
    {
        if (distance <= 0 || Direction(pose.Position(bones.Left.Upper) - pose.Position(bones.Right.Upper)) is not { } leftwards) return;

        pose.Move(bones.Left.Upper, leftwards * distance);
        pose.Move(bones.Right.Upper, -leftwards * distance);
    }

    #endregion

    #region Legs

    /// <summary>
    /// Turns each thigh <paramref name="degrees"/> out about the hips' forward line and its shin back by as much, then brings the pelvis down by
    /// what that lifted the feet and lets the leg that rose less reach its foot's own height again, each foot turned as it was.
    /// </summary>
    static void SpreadLegs(PosedSkeleton pose, Bones bones, float degrees)
    {
        var across = pose.Position(bones.LeftLeg.Thigh) - pose.Position(bones.RightLeg.Thigh);
        if (degrees <= 0 || Direction(new Vector3(across.X, 0, across.Z)) is not { } leftwards) return;

        var forward = Vector3.Cross(leftwards, Vector3.UnitY);
        var left = Footing.Of(pose, bones.LeftLeg);
        var right = Footing.Of(pose, bones.RightLeg);
        float radians = float.DegreesToRadians(degrees);
        Spread(pose, bones.LeftLeg, Quaternion.CreateFromAxisAngle(forward, radians));
        Spread(pose, bones.RightLeg, Quaternion.CreateFromAxisAngle(forward, -radians));

        float drop = Math.Max(left.Rise(pose), right.Rise(pose));
        if (drop > 0) pose.Move(bones.Pelvis, new Vector3(0, -drop, 0));

        left.Plant(pose);
        right.Plant(pose);
    }

    /// <summary>
    /// Turns <paramref name="leg"/>'s thigh by <paramref name="turn"/> and its calf back, so the shin keeps its line and the foot its turn.
    /// </summary>
    static void Spread(PosedSkeleton pose, Leg leg, Quaternion turn)
    {
        pose.Turn(leg.Thigh, turn);
        pose.Turn(leg.Calf, Quaternion.Inverse(turn));
    }

    /// <summary>
    /// A leg's foot as the animation had it: where its joint was and how it was turned.
    /// </summary>
    readonly record struct Footing(Leg Leg, Vector3 Was, Quaternion Turned)
    {
        /// <summary>
        /// <paramref name="leg"/>'s foot now.
        /// </summary>
        public static Footing Of(PosedSkeleton pose, Leg leg) => new(leg, pose.Position(leg.Foot), pose.Rotation(leg.Foot));

        /// <summary>
        /// How far the foot is above where it was.
        /// </summary>
        public float Rise(PosedSkeleton pose) => pose.Position(Leg.Foot).Y - Was.Y;

        /// <summary>
        /// Brings the foot to the height it had (the knee bends) where it stands now, and turns it as it was.
        /// </summary>
        public void Plant(PosedSkeleton pose)
        {
            var now = pose.Position(Leg.Foot);
            if (MathF.Abs(now.Y - Was.Y) > 1e-4f) Reach(pose, Leg.Thigh, Leg.Calf, Leg.Foot, now with { Y = Was.Y });

            pose.Turn(Leg.Foot, Turn(pose.Rotation(Leg.Foot), Turned));
        }
    }

    #endregion

    #region Wrists

    /// <summary>
    /// Leans each hanging arm out from the shoulder until its wrist is <paramref name="width"/>'s distance from the middle (narrowest plus per
    /// thigh unit, times <paramref name="share"/>), at most <see cref="MostLean"/> beyond the animation's; an arm raised or reaching forward stays.
    /// </summary>
    static void LeanWrists(PosedSkeleton pose, Bones bones, (float Narrowest, float PerThigh) width, float share)
    {
        if (width.Narrowest <= 0 && width.PerThigh <= 0) return;

        float thigh = MathF.Abs(pose.Position(bones.LeftLeg.Thigh).X);
        float least = (width.Narrowest + width.PerThigh * thigh) * share;
        LeanWrist(pose, bones.Left, bones.Right.Upper, least);
        LeanWrist(pose, bones.Right, bones.Left.Upper, least);
    }

    /// <summary>
    /// Leans <paramref name="arm"/> out (away from <paramref name="otherShoulder"/>) until its wrist is <paramref name="least"/> from the middle.
    /// </summary>
    static void LeanWrist(PosedSkeleton pose, Arm arm, int otherShoulder, float least)
    {
        var shoulder = pose.Position(arm.Upper);
        var reach = pose.Position(arm.Hand) - shoulder;
        float length = reach.Length();
        if (Direction(shoulder - pose.Position(otherShoulder)) is not { } outwards || length < 1e-3f) return;

        // Full while the arm hangs, nothing once it is raised or reaches forward, so blows and guards are left alone.
        var along = Direction(pose.Position(arm.Fore) - shoulder) ?? -Vector3.UnitY;
        float hanging = Math.Clamp((-along.Y - 0.5f) / 0.4f, 0, 1);
        if (hanging <= 0) return;

        float needed = MathF.Asin(Math.Clamp((least - Vector3.Dot(shoulder, outwards)) / length, -1, 1));
        float now = MathF.Asin(Math.Clamp(Vector3.Dot(reach / length, outwards), -1, 1));
        pose.LeanAtLeast(arm.Upper, arm.Hand, outwards, Math.Min(needed, now + float.DegreesToRadians(MostLean)), hanging);
    }

    #endregion

    #region Off arm

    /// <summary>
    /// Holds the left arm in <paramref name="shape"/>'s clear pose, set by the chest (so it follows the body's turns), by <paramref name="weight"/>.
    /// </summary>
    static void HoldOffArm(PosedSkeleton pose, Bones bones, FrameShape shape, float weight)
    {
        if (weight <= 0 || Chest(pose, bones) is not { } chest) return;

        var (upper, fore) = OffArmLines(chest, shape);
        var arm = bones.Left;
        pose.Turn(arm.Upper, Blend(pose.Position(arm.Fore) - pose.Position(arm.Upper), upper, weight));
        pose.Turn(arm.Fore, Blend(pose.Position(arm.Hand) - pose.Position(arm.Fore), fore, weight));
    }

    /// <summary>
    /// The chest's axes: leftwards (between the shoulders), up (to the neck) and forward; null for a body folded too far to tell.
    /// </summary>
    static (Vector3 Left, Vector3 Up, Vector3 Forward)? Chest(PosedSkeleton pose, Bones bones)
    {
        var left = Direction(pose.Position(bones.Left.Upper) - pose.Position(bones.Right.Upper));
        var up = Direction(pose.Position(bones.Neck) - pose.Position(bones.Spine));
        if (left is not { } l || up is not { } u || Direction(Vector3.Cross(l, u)) is not { } forward) return null;

        return (l, Vector3.Cross(forward, l), forward);
    }

    /// <summary>
    /// The held-clear arm's upper arm and forearm lines in the chest's axes.
    /// </summary>
    static (Vector3 Upper, Vector3 Fore) OffArmLines((Vector3 Left, Vector3 Up, Vector3 Forward) chest, FrameShape shape)
    {
        float outward = float.DegreesToRadians(shape.OffArmOut), back = float.DegreesToRadians(shape.OffArmBack);
        float elbow = float.DegreesToRadians(shape.OffArmElbow);
        var hanging = -chest.Up * MathF.Cos(outward) + chest.Left * MathF.Sin(outward);
        var upper = Vector3.Normalize(hanging * MathF.Cos(back) - chest.Forward * MathF.Sin(back));
        var ahead = Direction(chest.Forward - Vector3.Dot(chest.Forward, upper) * upper) ?? chest.Forward;

        return (upper, Vector3.Normalize(upper * MathF.Cos(elbow) + ahead * MathF.Sin(elbow)));
    }

    #endregion

    #region Maths

    /// <summary>
    /// Turns the chain <paramref name="top"/>, <paramref name="middle"/>, <paramref name="end"/> so that <paramref name="end"/> reaches
    /// <paramref name="target"/> (as near as the chain's lengths allow), its middle joint bending on the side it bends now.
    /// </summary>
    static void Reach(PosedSkeleton pose, int top, int middle, int end, Vector3 target)
    {
        var root = pose.Position(top);
        var joint = pose.Position(middle);
        float upper = Vector3.Distance(root, joint), lower = Vector3.Distance(joint, pose.Position(end));
        if (upper < 1e-3f || lower < 1e-3f || Direction(target - root) is not { } aim) return;

        float distance = Math.Clamp(Vector3.Distance(root, target), MathF.Abs(upper - lower) + 1e-3f, upper + lower - 1e-3f);
        var side = Direction(joint - root - Vector3.Dot(joint - root, aim) * aim) ?? Perpendicular(aim);
        float cos = Math.Clamp((upper * upper + distance * distance - lower * lower) / (2 * upper * distance), -1, 1);
        var bent = root + aim * (upper * cos) + side * (upper * MathF.Sqrt(1 - cos * cos));
        pose.Turn(top, Between(joint - root, bent - root));

        var placed = pose.Position(middle);
        pose.Turn(middle, Between(pose.Position(end) - placed, root + aim * distance - placed));
    }

    /// <summary>
    /// The turn by <paramref name="weight"/> (0 to 1) of the way from line <paramref name="now"/> to <paramref name="wanted"/>.
    /// </summary>
    static Quaternion Blend(Vector3 now, Vector3 wanted, float weight) =>
        Quaternion.Slerp(Quaternion.Identity, Between(now, wanted), weight);

    /// <summary>
    /// The turn that brings a bone turned <paramref name="now"/> to <paramref name="wanted"/> (model space, applied after).
    /// </summary>
    static Quaternion Turn(Quaternion now, Quaternion wanted) => Quaternion.Normalize(wanted * Quaternion.Inverse(now));

    /// <summary>
    /// The shortest turn from direction <paramref name="from"/> to <paramref name="to"/>; none when either is too short to tell.
    /// </summary>
    static Quaternion Between(Vector3 from, Vector3 to)
    {
        if (Direction(from) is not { } a || Direction(to) is not { } b) return Quaternion.Identity;

        float dot = Math.Clamp(Vector3.Dot(a, b), -1, 1);
        if (dot > 1 - 1e-6f) return Quaternion.Identity;
        if (dot < -1 + 1e-6f) return Quaternion.CreateFromAxisAngle(Perpendicular(a), MathF.PI);

        return Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(a, b)), MathF.Acos(dot));
    }

    /// <summary>
    /// A unit direction square to <paramref name="line"/>.
    /// </summary>
    static Vector3 Perpendicular(Vector3 line) =>
        Vector3.Normalize(Vector3.Cross(line, MathF.Abs(line.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));

    /// <summary>
    /// <paramref name="v"/> as a unit direction; null when it is too short to have one.
    /// </summary>
    static Vector3? Direction(Vector3 v)
    {
        float length = v.Length();
        return length > 1e-5f && float.IsFinite(length) ? v / length : null;
    }

    #endregion
}
