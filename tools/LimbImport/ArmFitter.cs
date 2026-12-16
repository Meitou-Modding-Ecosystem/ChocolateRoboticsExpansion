using System.Numerics;
using Meitou.Data.Ogre;
using StructureImport;

namespace LimbImport;

/// <summary>
/// Puts a model on the arm of one of the game's human skeletons, in the bind pose, and gives each vertex its bones.
/// </summary>
public static class ArmFitter
{
    /// <summary>
    /// The arm of <paramref name="side"/> (<c>R</c>, or <c>L</c> for the mirror image) on the skeleton file <paramref name="skeletonPath"/>, its sleeve
    /// over the shoulder of <paramref name="body"/>.
    /// </summary>
    public static (SurfaceMesh Mesh, MeshSkin Skin) Fit(SurfaceMesh model, ArmSpec spec, string side, string skeletonPath, BodySkin body)
    {
        var skeleton = OgreSkeletonReader.Read(File.ReadAllBytes(skeletonPath));
        var shoulder = Find(skeleton, $"Bip01 {side} UpperArm");
        var elbow = Find(skeleton, $"Bip01 {side} Forearm");
        var wrist = Find(skeleton, $"Bip01 {side} Hand");
        bool mirror = side == "L";
        float turn = mirror ? -1 : 1; // the model is a right arm
        Vector3[] from = [Point(spec.Shoulder), Point(spec.Elbow), Point(spec.Wrist)];
        Vector3[] to = [.. new[] { shoulder, elbow, wrist }.Select(b => Turned(b.At, turn))];
        var sleeve = spec.Sleeve;

        var output = new SurfaceMesh { Look = model.Look };
        var weights = new List<(ushort, float)[]>();
        foreach (var v in model.Vertices)
        {
            float worn = Smooth((v.Position.Y - sleeve.From + sleeve.Blend) / sleeve.Blend);
            var across = v.Position - Line(from, v.Position.Y);
            float past = MathF.Max(across.X - sleeve.SocketStart, 0) * worn;
            across.X -= past * (1 - sleeve.SocketLength);
            float y = Height(v.Position.Y, from, to, spec);
            var at = Line(to, y) with { Y = y } + across with { Y = 0 } * float.Lerp(spec.Scale, sleeve.Scale, worn)
                + new Vector3(sleeve.Inwards, 0, sleeve.Forwards) * worn;
            var normal = past > 0 ? Vector3.Normalize(v.Normal with { X = v.Normal.X / sleeve.SocketLength }) : v.Normal;
            var placed = new MeshVertex(Over(Turned(at, turn), Turned(normal, turn), worn, shoulder.At, body, sleeve), Turned(normal, turn), v.Uv);
            output.Vertices.Add(placed);

            float hand = Share(to[2].Y - y, spec.WristBlend), fore = Share(to[1].Y - y, spec.ElbowBlend);
            var bones = new Dictionary<ushort, float> { [wrist.Handle] = hand, [elbow.Handle] = fore - hand, [shoulder.Handle] = 1 - fore };
            if (worn > 0)
            {
                foreach (ushort bone in bones.Keys.ToList()) bones[bone] *= 1 - worn;
                foreach (var (bone, weight) in body.At(placed.Position)) bones[bone] = bones.GetValueOrDefault(bone) + weight * worn;
            }

            weights.Add(BodySkin.Strongest(bones));
        }

        for (int i = 0; i < model.Indices.Count; i += 3)
        {
            output.Indices.Add(model.Indices[i]);
            output.Indices.Add(model.Indices[i + (mirror ? 2 : 1)]);
            output.Indices.Add(model.Indices[i + (mirror ? 1 : 2)]);
        }

        return (output, new MeshSkin(Path.GetFileName(skeletonPath), [.. weights]));
    }

    /// <summary>
    /// A sleeve's vertex, moved out until it is over the skin: away from the line through the shoulder towards the body's middle, or on the outside
    /// of the joint away from the joint. The sleeve's lining stays just under its outside.
    /// </summary>
    static Vector3 Over(Vector3 at, Vector3 normal, float worn, Vector3 joint, BodySkin body, SleeveSpec sleeve)
    {
        if (worn <= 0) return at;

        float outside = MathF.Sign(joint.X); // the side of the body the arm is on
        var centre = joint + new Vector3(-outside * sleeve.CoreInwards, -sleeve.CoreBelow, sleeve.CoreForwards);
        if (at.X * outside < centre.X * outside) centre.X = at.X;
        var away = at - centre;
        float length = away.Length();
        if (length < 0.01f || body.Skin(centre, away / length, 1.6f) is not { } skin) return at;

        bool lining = Vector3.Dot(normal, away) < 0;
        float least = skin + (lining ? sleeve.Clearance * 0.3f : sleeve.Clearance);
        return length >= least ? at : centre + away / length * float.Lerp(length, least, worn);
    }

    /// <summary>
    /// The height in the bind pose of model height <paramref name="y"/>: the elbow and the wrist go to their bones, the sleeve to its place, and the
    /// hand is scaled.
    /// </summary>
    static float Height(float y, Vector3[] from, Vector3[] to, ArmSpec spec)
    {
        float hem = to[0].Y - spec.Sleeve.Below;
        if (y >= spec.Sleeve.From) return hem + (y - spec.Sleeve.From) * spec.Sleeve.Scale;
        if (y <= from[2].Y) return to[2].Y + (y - from[2].Y) * spec.Scale;
        return y > from[1].Y ? to[1].Y + (y - from[1].Y) / (spec.Sleeve.From - from[1].Y) * (hem - to[1].Y)
            : to[2].Y + (y - from[2].Y) / (from[1].Y - from[2].Y) * (to[1].Y - to[2].Y);
    }

    /// <summary>
    /// The arm's line at height <paramref name="y"/>: straight between the joints, and straight up and down past the ends.
    /// </summary>
    static Vector3 Line(Vector3[] joints, float y)
    {
        int k = y > joints[1].Y ? 0 : 1;
        float t = Math.Clamp((joints[k].Y - y) / (joints[k].Y - joints[k + 1].Y), 0, 1);
        return Vector3.Lerp(joints[k], joints[k + 1], t) with { Y = y };
    }

    /// <summary>
    /// The lower bone's share <paramref name="below"/> units below a joint, passing over <paramref name="blend"/> units each way.
    /// </summary>
    static float Share(float below, float blend) => Smooth((below + blend) / (2 * blend));

    /// <summary>
    /// 0 to 1 with soft ends.
    /// </summary>
    static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// The vector, or its mirror image when <paramref name="x"/> is -1.
    /// </summary>
    static Vector3 Turned(Vector3 v, float x) => v with { X = v.X * x };

    /// <summary>
    /// A point of the spec.
    /// </summary>
    static Vector3 Point(float[] at) => new(at[0], at[1], at[2]);

    /// <summary>
    /// The bone named <paramref name="name"/> and its place in the bind pose.
    /// </summary>
    static (ushort Handle, Vector3 At) Find(OgreSkeleton skeleton, string name)
    {
        var bone = skeleton.Bones.FirstOrDefault(b => b.Name == name) ?? throw new InvalidDataException($"The skeleton has no bone {name}");
        return (bone.Handle, World(skeleton, bone).Translation);
    }

    /// <summary>
    /// A bone's bind pose in the skeleton's space.
    /// </summary>
    static Matrix4x4 World(OgreSkeleton skeleton, OgreBone bone)
    {
        var local = Matrix4x4.CreateScale(bone.Scale) * Matrix4x4.CreateFromQuaternion(bone.Orientation) * Matrix4x4.CreateTranslation(bone.Position);
        return bone.Parent is { } p && skeleton.FindBone(p) is { } parent ? local * World(skeleton, parent) : local;
    }
}
