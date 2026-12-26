using System.Numerics;
using System.Reflection;
using Meitou.Data.Characters;
using Meitou.Data.Ogre;
using Meitou.Game.Rendering.Frame;
using Meitou.Modding;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The power armour frame (<see cref="FramePose"/>, <see cref="ArmourFrame"/>) on a small person's skeleton standing in its binding pose: what
/// each part of a <see cref="FrameShape"/> moves, that it leaves the rest alone, keeps the feet on the ground and the bones their lengths.
/// </summary>
public sealed class ArmourFrameTests
{
    #region Skeleton

    /// <summary>
    /// A person's bones, by name: parent and place under it (game units; +X left, +Y up, +Z forward). Arms hang, knees bend a little forward.
    /// </summary>
    static readonly (string Name, string? Parent, Vector3 Place)[] Person =
    [
        ("Bip01", null, Vector3.Zero),
        ("Bip01 Pelvis", "Bip01", new(0, 9.5f, 0)),
        ("Bip01 L Thigh", "Bip01 Pelvis", new(0.9f, 0, 0)),
        ("Bip01 L Calf", "Bip01 L Thigh", new(0, -4.4f, 0.15f)),
        ("Bip01 L Foot", "Bip01 L Calf", new(0, -4.3f, -0.15f)),
        ("Bip01 R Thigh", "Bip01 Pelvis", new(-0.9f, 0, 0)),
        ("Bip01 R Calf", "Bip01 R Thigh", new(0, -4.4f, 0.15f)),
        ("Bip01 R Foot", "Bip01 R Calf", new(0, -4.3f, -0.15f)),
        ("Bip01 Spine", "Bip01 Pelvis", new(0, 1, 0)),
        ("Bip01 Spine2", "Bip01 Spine", new(0, 3, 0)),
        ("Bip01 Neck", "Bip01 Spine2", new(0, 2, 0)),
        ("Bip01 L UpperArm", "Bip01 Spine2", new(1.8f, 1.5f, 0)),
        ("Bip01 L Forearm", "Bip01 L UpperArm", new(0, -3, -0.1f)),
        ("Bip01 L Hand", "Bip01 L Forearm", new(0, -2.6f, 0.2f)),
        ("Bip01 R UpperArm", "Bip01 Spine2", new(-1.8f, 1.5f, 0)),
        ("Bip01 R Forearm", "Bip01 R UpperArm", new(0, -3, -0.1f)),
        ("Bip01 R Hand", "Bip01 R Forearm", new(0, -2.6f, 0.2f)),
    ];

    /// <summary>
    /// The rig of <paramref name="bones"/>.
    /// </summary>
    static SkeletonRig Rig((string Name, string? Parent, Vector3 Place)[] bones)
    {
        var skeleton = new OgreSkeleton();
        for (int i = 0; i < bones.Length; i++)
        {
            int parent = Array.FindIndex(bones, b => b.Name == bones[i].Parent);
            skeleton.Bones.Add(new OgreBone
            {
                Name = bones[i].Name,
                Handle = (ushort)i,
                Parent = parent >= 0 ? (ushort)parent : null,
                Position = bones[i].Place,
            });
        }

        return new SkeletonRig(skeleton);
    }

    /// <summary>
    /// A person in its binding pose, as the pose hook gets it.
    /// </summary>
    sealed class Body
    {
        /// <summary>
        /// The posed transforms.
        /// </summary>
        public readonly PoseScratch Scratch;

        /// <summary>
        /// The pose as the hook hands it over.
        /// </summary>
        public readonly PosedSkeleton Pose;

        /// <summary>
        /// A person of <paramref name="bones"/> (the default person when null) in its binding pose.
        /// </summary>
        public Body((string Name, string? Parent, Vector3 Place)[]? bones = null)
        {
            var rig = Rig(bones ?? Person);
            Scratch = new PoseScratch(rig);
            Scratch.PoseDerived(null, []);
            var made = typeof(PosedSkeleton).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(SkeletonRig), typeof(PoseScratch)]);
            Pose = (PosedSkeleton)made!.Invoke([rig, Scratch]);
        }

        /// <summary>
        /// Where bone <paramref name="name"/>'s joint is.
        /// </summary>
        public Vector3 At(string name) => Pose.Position(Pose.Bone(name)!.Value);

        /// <summary>
        /// How bone <paramref name="name"/> is turned.
        /// </summary>
        public Quaternion Turned(string name) => Pose.Rotation(Pose.Bone(name)!.Value);

        /// <summary>
        /// Every joint, by name.
        /// </summary>
        public Dictionary<string, Vector3> Joints() => Person.ToDictionary(b => b.Name, b => At(b.Name));

        /// <summary>
        /// The distance between two joints.
        /// </summary>
        public float Length(string from, string to) => Vector3.Distance(At(from), At(to));

        /// <summary>
        /// The direction from one joint to another.
        /// </summary>
        public Vector3 Line(string from, string to) => Vector3.Normalize(At(to) - At(from));
    }

    /// <summary>
    /// The angle between two directions, in degrees.
    /// </summary>
    static float Degrees(Vector3 a, Vector3 b) => float.RadiansToDegrees(MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)));

    /// <summary>
    /// The angle between two turns, in degrees.
    /// </summary>
    static float Degrees(Quaternion a, Quaternion b) =>
        float.RadiansToDegrees(2 * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(a), Quaternion.Normalize(b))), 0, 1)));

    /// <summary>
    /// The limb lengths that a frame must never change.
    /// </summary>
    static readonly (string From, string To)[] Limbs =
    [
        ("Bip01 L Thigh", "Bip01 L Calf"), ("Bip01 L Calf", "Bip01 L Foot"), ("Bip01 R Thigh", "Bip01 R Calf"), ("Bip01 R Calf", "Bip01 R Foot"),
        ("Bip01 L UpperArm", "Bip01 L Forearm"), ("Bip01 L Forearm", "Bip01 L Hand"), ("Bip01 R UpperArm", "Bip01 R Forearm"),
        ("Bip01 R Forearm", "Bip01 R Hand"),
    ];

    #endregion

    #region Shoulders and legs

    [Fact]
    public void ShouldersMoveOutAlongTheirLineWithTheirArms()
    {
        var body = new Body();
        var before = body.Joints();

        FramePose.Apply(body.Pose, new FrameShape { ShoulderOut = 2.5f }, 1, 0);

        Assert.Equal(before["Bip01 L UpperArm"].X + 2.5f, body.At("Bip01 L UpperArm").X, 3);
        Assert.Equal(before["Bip01 R UpperArm"].X - 2.5f, body.At("Bip01 R UpperArm").X, 3);
        Assert.Equal(before["Bip01 L Hand"] + new Vector3(2.5f, 0, 0), body.At("Bip01 L Hand"));
        Assert.Equal(before["Bip01 Neck"], body.At("Bip01 Neck"));
        Assert.Equal(before["Bip01 L Foot"], body.At("Bip01 L Foot"));
    }

    [Fact]
    public void SpreadLegsPutTheKneesOutAndKeepTheFeetOnTheGroundTurnedAsTheyWere()
    {
        var body = new Body();
        var before = body.Joints();
        var feet = (Left: body.Turned("Bip01 L Foot"), Right: body.Turned("Bip01 R Foot"));

        FramePose.Apply(body.Pose, new FrameShape { LegSpread = 12 }, 1, 0);

        float knee = 4.4f * MathF.Sin(float.DegreesToRadians(12));
        Assert.InRange(body.At("Bip01 L Calf").X - before["Bip01 L Calf"].X, knee * 0.8f, knee * 1.2f);
        Assert.InRange(before["Bip01 R Calf"].X - body.At("Bip01 R Calf").X, knee * 0.8f, knee * 1.2f);
        Assert.InRange(body.At("Bip01 L Foot").X - before["Bip01 L Foot"].X, knee * 0.6f, knee * 1.2f);
        Assert.Equal(before["Bip01 L Foot"].Y, body.At("Bip01 L Foot").Y, 3);
        Assert.Equal(before["Bip01 R Foot"].Y, body.At("Bip01 R Foot").Y, 3);
        Assert.True(body.At("Bip01 Pelvis").Y < before["Bip01 Pelvis"].Y, "the pelvis comes down by what the spread lifts the feet");
        Assert.InRange(Degrees(feet.Left, body.Turned("Bip01 L Foot")), 0, 0.05f);
        Assert.InRange(Degrees(feet.Right, body.Turned("Bip01 R Foot")), 0, 0.05f);
    }

    [Fact]
    public void ALegMidStrideKeepsItsFootsHeightToo()
    {
        var body = new Body();
        body.Pose.Turn(body.Pose.Bone("Bip01 R Thigh")!.Value, Quaternion.CreateFromAxisAngle(Vector3.UnitX, float.DegreesToRadians(-35)));
        body.Pose.Turn(body.Pose.Bone("Bip01 R Calf")!.Value, Quaternion.CreateFromAxisAngle(Vector3.UnitX, float.DegreesToRadians(50)));
        var before = body.Joints();

        FramePose.Apply(body.Pose, new FrameShape { LegSpread = 12 }, 1, 0);

        Assert.Equal(before["Bip01 L Foot"].Y, body.At("Bip01 L Foot").Y, 3);
        Assert.Equal(before["Bip01 R Foot"].Y, body.At("Bip01 R Foot").Y, 3);
    }

    [Fact]
    public void TheWholeChunkyFrameKeepsEveryLimbItsLength()
    {
        var body = new Body();
        var lengths = Limbs.Select(l => body.Length(l.From, l.To)).ToArray();

        FramePose.Apply(body.Pose, FrameShape.Chunky, 1, 1);

        for (int i = 0; i < Limbs.Length; i++) Assert.Equal(lengths[i], body.Length(Limbs[i].From, Limbs[i].To), 3);
        Assert.All(body.Joints().Values, p => Assert.True(float.IsFinite(p.X + p.Y + p.Z)));
    }

    #endregion

    #region Wrists

    [Fact]
    public void RedeemerWristsHangOutPastTheHipPlates()
    {
        var body = new Body();

        FramePose.Apply(body.Pose, FrameShape.Redeemer, 1, 0);

        float least = 2.3f + 1.6f * 0.9f;
        Assert.True(body.At("Bip01 L Hand").X >= least - 0.01f, $"left wrist at {body.At("Bip01 L Hand").X}, wanted {least}");
        Assert.True(body.At("Bip01 R Hand").X <= -least + 0.01f, $"right wrist at {body.At("Bip01 R Hand").X}, wanted {-least}");
    }

    [Fact]
    public void ARaisedArmIsNotLeantOut()
    {
        var body = new Body();
        var upper = body.Pose.Bone("Bip01 L UpperArm")!.Value;
        body.Pose.Turn(upper, Quaternion.CreateFromAxisAngle(Vector3.UnitX, float.DegreesToRadians(-100)));
        var raised = body.At("Bip01 L Hand");

        FramePose.Apply(body.Pose, FrameShape.Redeemer, 1, 0);

        Assert.Equal(raised, body.At("Bip01 L Hand"));
    }

    #endregion

    #region Off arm

    [Fact]
    public void TheOffArmIsHeldClearAsTheShapeSays()
    {
        var body = new Body();
        var right = body.At("Bip01 R Hand");
        var shape = new FrameShape { OffArmClear = true };

        FramePose.Apply(body.Pose, shape, 1, 1);

        var upper = body.Line("Bip01 L UpperArm", "Bip01 L Forearm");
        var fore = body.Line("Bip01 L Forearm", "Bip01 L Hand");
        Assert.InRange(Degrees(upper, -Vector3.UnitY), 30, 33);
        Assert.True(upper.X > 0.45f && upper.Z < -0.15f, $"upper arm out and back: {upper}");
        Assert.InRange(Degrees(upper, fore), 69, 71);
        Assert.True(body.At("Bip01 L Hand").Z > body.At("Bip01 L Forearm").Z, "the fist is ahead of the elbow");
        Assert.Equal(right, body.At("Bip01 R Hand"));
    }

    [Fact]
    public void TheOffArmFollowsTheChest()
    {
        var straight = new Body();
        var turned = new Body();
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(40));
        turned.Pose.Turn(turned.Pose.Bone("Bip01 Spine2")!.Value, yaw);
        var shape = new FrameShape { OffArmClear = true };

        FramePose.Apply(straight.Pose, shape, 1, 1);
        FramePose.Apply(turned.Pose, shape, 1, 1);

        var expected = Vector3.Transform(straight.Line("Bip01 L Forearm", "Bip01 L Hand"), yaw);
        Assert.InRange(Degrees(expected, turned.Line("Bip01 L Forearm", "Bip01 L Hand")), 0, 0.5f);
    }

    [Fact]
    public void TheOffArmIsLeftAloneOutsideWeaponMovesAndHalfWayAtHalfWeight()
    {
        var shape = new FrameShape { OffArmClear = true };
        var still = new Body();
        var half = new Body();
        var full = new Body();
        var hanging = still.Line("Bip01 L UpperArm", "Bip01 L Forearm");

        FramePose.Apply(still.Pose, shape, 1, 0);
        FramePose.Apply(half.Pose, shape, 1, 0.5f);
        FramePose.Apply(full.Pose, shape, 1, 1);

        Assert.Equal(hanging, still.Line("Bip01 L UpperArm", "Bip01 L Forearm"));
        float all = Degrees(hanging, full.Line("Bip01 L UpperArm", "Bip01 L Forearm"));
        Assert.InRange(Degrees(hanging, half.Line("Bip01 L UpperArm", "Bip01 L Forearm")), all * 0.4f, all * 0.6f);
    }

    [Fact]
    public void TheWeaponMovesShareIsTheirBlendWeight()
    {
        Assert.Equal(0, ArmourFrame.OffArmShare(null, true));
        Assert.Equal(0, ArmourFrame.OffArmShare([new CharacterPose("idle", 0, 1), new CharacterPose("walk lower", 0, 1)], true));
        Assert.Equal(0.25f, ArmourFrame.OffArmShare([new CharacterPose("stance1", 0, 0.25f), new CharacterPose("walk lower", 0, 1)], true));
        Assert.Equal(1, ArmourFrame.OffArmShare([new CharacterPose("heavy swing", 0, 0.8f), new CharacterPose("blk right", 0, 0.7f)], false));
    }

    [Fact]
    public void APrisonerOnAPoleIsNoPolearmStand()
    {
        Assert.Equal(0, ArmourFrame.OffArmShare([new CharacterPose("stand pole", 0, 1)], weaponDrawn: false));
        Assert.Equal(1, ArmourFrame.OffArmShare([new CharacterPose("stand pole", 0, 1)], weaponDrawn: true));
    }

    #endregion

    #region Who and when

    [Fact]
    public void TheRedeemerAndDefilerCuirassesHoldTheRedeemerFrame()
    {
        Assert.Same(FrameShape.Redeemer, ArmourFrame.ShapeOf(["boots", RedeemerArmour.RedeemerCuirassId]));
        Assert.Same(FrameShape.Redeemer, ArmourFrame.ShapeOf([RedeemerArmour.DefilerCuirassId]));
        Assert.Null(ArmourFrame.ShapeOf([RedeemerArmour.RedeemerHelmId, "some other cuirass"]));
    }

    [Fact]
    public void NothingMovesAtNoSizeOrOnARigWithoutAPersonsLimbs()
    {
        var body = new Body();
        var before = body.Joints();
        FramePose.Apply(body.Pose, FrameShape.Chunky, 0, 1);
        Assert.Equal(before, body.Joints());

        var beast = new Body([("Bip01", null, Vector3.Zero), ("Bip01 Pelvis", "Bip01", new(0, 9, 0))]);
        FramePose.Apply(beast.Pose, FrameShape.Chunky, 1, 1);
        Assert.Equal(new Vector3(0, 9, 0), beast.At("Bip01 Pelvis"));
    }

    [Fact]
    public void ABodyFoldedOntoItselfThrowsNothing()
    {
        var folded = Person.Select(b => b.Name.Contains("UpperArm", StringComparison.Ordinal) ? b with { Place = new(0, 0, 0) } : b).ToArray();
        var body = new Body(folded);

        FramePose.Apply(body.Pose, FrameShape.Chunky with { WristNarrowest = 2.3f, WristPerThigh = 1.6f }, 1, 1);

        Assert.All(Person.Select(b => body.At(b.Name)), p => Assert.True(float.IsFinite(p.X + p.Y + p.Z)));
    }

    #endregion
}
