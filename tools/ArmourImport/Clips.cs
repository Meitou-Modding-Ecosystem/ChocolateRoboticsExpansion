using System.Numerics;
using System.Text.Json;
using Meitou.Data.Ogre;

/// <summary>
/// <c>ArmourImport clips</c>: the game's movement clips as every bone's place frame by frame, for <c>blender/rig.py</c> to play on the kit's
/// man (docs/armour-models.md, "Painting the weights").
/// </summary>
static class Clips
{
    /// <summary>
    /// The bones a clip's upper half moves (<c>jog upper</c> and the like); the lower half moves the rest.
    /// </summary>
    static readonly string[] UpperBones = ["Spine", "Clavicle", "Arm", "Hand", "Finger", "Neck", "Head", "Prop", "Jaw"];

    /// <summary>
    /// Writes <c>{ bind, clips }</c>: each bone's world transform (the game's units and axes; position, then a quaternion x y z w) in the bind
    /// pose and at each frame of each clip. A clip named <c>lower+upper</c> takes the trunk and arms from the second.
    /// </summary>
    public static int Run(string[] args)
    {
        if (args.Length < 4)
        {
            Console.Error.WriteLine("Usage: ArmourImport clips <skeleton> <out.json> <frames a second> <clip>[+<upper clip>] [...]");
            return 1;
        }

        var skeleton = OgreSkeletonReader.Read(File.ReadAllBytes(args[0]));
        float fps = float.Parse(args[2]);
        var clips = new Dictionary<string, object>();
        foreach (string spec in args.Skip(3))
            clips[spec] = new { fps, frames = Frames(skeleton, spec, fps) };

        var bind = Pose(skeleton, (_, b) => (b.Orientation, b.Position));
        File.WriteAllText(args[1], JsonSerializer.Serialize(new { bind, clips }));
        Console.WriteLine($"{args[1]}: {clips.Count} clips");
        return 0;
    }

    /// <summary>
    /// The clip's frames: every bone's world transform at each step of 1 / <paramref name="fps"/> seconds.
    /// </summary>
    static List<Dictionary<string, float[]>> Frames(OgreSkeleton skeleton, string spec, float fps)
    {
        var halves = spec.Split('+').Select(n => skeleton.Animations.FirstOrDefault(a => a.Name == n)
            ?? throw new ArgumentException($"no clip '{n}' in the skeleton")).ToList();
        int count = Math.Max(1, (int)MathF.Round(halves.Max(h => h.Length) * fps));
        var frames = new List<Dictionary<string, float[]>>();
        for (int f = 0; f < count; f++)
        {
            float time = f / fps;
            frames.Add(Pose(skeleton, (name, bone) =>
            {
                var clip = halves.Count > 1 && UpperBones.Any(name.Contains) ? halves[1] : halves[0];
                var track = clip.Tracks.FirstOrDefault(t => t.Bone == bone.Handle);
                if (track is not { KeyFrames.Count: > 0 }) return (bone.Orientation, bone.Position);
                var (turn, shift) = Sample(track, time % clip.Length);
                return (Quaternion.Normalize(bone.Orientation * turn), bone.Position + shift);
            }));
        }

        return frames;
    }

    /// <summary>
    /// Every bone's world transform, each bone's own place in its parent given by <paramref name="local"/> (Ogre: a key frame turns the bone
    /// from its bind orientation and moves it from its bind position).
    /// </summary>
    static Dictionary<string, float[]> Pose(OgreSkeleton skeleton, Func<string, OgreBone, (Quaternion Turn, Vector3 At)> local)
    {
        var world = new Dictionary<ushort, Matrix4x4>();
        var pose = new Dictionary<string, float[]>();
        foreach (var bone in skeleton.Bones) Of(bone);
        return pose;

        Matrix4x4 Of(OgreBone bone)
        {
            if (world.TryGetValue(bone.Handle, out var known)) return known;
            var (turn, at) = local(bone.Name, bone);
            var own = Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(at);
            var matrix = bone.Parent is { } parent ? own * Of(skeleton.FindBone(parent)!) : own;
            world[bone.Handle] = matrix;
            Matrix4x4.Decompose(matrix, out _, out var q, out var t);
            pose[bone.Name] = [t.X, t.Y, t.Z, q.X, q.Y, q.Z, q.W];
            return matrix;
        }
    }

    /// <summary>
    /// A track at <paramref name="time"/>: the key frames either side blended (turn by slerp, move linearly).
    /// </summary>
    static (Quaternion Turn, Vector3 Shift) Sample(OgreAnimationTrack track, float time)
    {
        var keys = track.KeyFrames;
        if (time <= keys[0].Time) return (keys[0].Rotation, keys[0].Translation);
        for (int i = 1; i < keys.Count; i++)
        {
            if (time > keys[i].Time) continue;
            float u = (time - keys[i - 1].Time) / Math.Max(1e-6f, keys[i].Time - keys[i - 1].Time);
            return (Quaternion.Slerp(keys[i - 1].Rotation, keys[i].Rotation, u), Vector3.Lerp(keys[i - 1].Translation, keys[i].Translation, u));
        }

        return (keys[^1].Rotation, keys[^1].Translation);
    }
}
