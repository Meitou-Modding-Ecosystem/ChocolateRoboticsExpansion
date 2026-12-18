using System.Numerics;
using Meitou.Data.Ogre;

namespace StructureImport;

/// <summary>
/// The bones that move a game body's skin, so that what lies on the skin can move with it.
/// </summary>
public sealed class BodySkin
{
    /// <summary>
    /// How many of the nearest vertices a point takes its bones from, and how many bones a vertex may have.
    /// </summary>
    const int Near = 8, Most = 4;

    /// <summary>
    /// The body's vertices in the bind pose, each with its bones.
    /// </summary>
    readonly List<(Vector3 At, List<(ushort Bone, float Weight)> Bones)> _vertices = [];

    /// <summary>
    /// The corners of the body's triangles, three each.
    /// </summary>
    readonly Vector3[] _corners;

    /// <summary>
    /// Reads the body mesh at <paramref name="path"/>.
    /// </summary>
    public BodySkin(string path)
    {
        var mesh = OgreMeshReader.ReadFile(path);
        _corners = mesh.TriangleCorners();
        foreach (var part in mesh.SubMeshes)
        {
            var at = (part.UseSharedVertices ? mesh.SharedVertexData : part.VertexData)?.ReadPositions() ?? [];
            var bones = (part.UseSharedVertices ? mesh.BoneAssignments : part.BoneAssignments).ToLookup(b => b.VertexIndex);
            for (int i = 0; i < at.Length; i++) _vertices.Add((at[i], [.. bones[(uint)i].Select(b => (b.BoneIndex, b.Weight))]));
        }
    }

    /// <summary>
    /// The bones of the skin nearest <paramref name="point"/>, their weights summing to 1.
    /// </summary>
    public IEnumerable<(ushort Bone, float Weight)> At(Vector3 point)
    {
        var sum = new Dictionary<ushort, float>();
        foreach (var (at, bones) in _vertices.OrderBy(v => Vector3.DistanceSquared(v.At, point)).Take(Near))
        {
            float share = 1 / (Vector3.Distance(at, point) + 0.05f);
            foreach (var (bone, weight) in bones) sum[bone] = sum.GetValueOrDefault(bone) + weight * share;
        }

        return Strongest(sum);
    }

    /// <summary>
    /// How far the skin is from <paramref name="from"/>, a point inside the body, along <paramref name="towards"/> (of length 1); null for none
    /// within <paramref name="most"/>.
    /// </summary>
    public float? Skin(Vector3 from, Vector3 towards, float most)
    {
        float? nearest = null;
        for (int i = 0; i < _corners.Length; i += 3)
        {
            Vector3 one = _corners[i + 1] - _corners[i], two = _corners[i + 2] - _corners[i], across = Vector3.Cross(towards, two);
            float size = Vector3.Dot(one, across);
            if (MathF.Abs(size) < 1e-9f) continue;

            var start = from - _corners[i];
            float u = Vector3.Dot(start, across) / size;
            var turned = Vector3.Cross(start, one);
            float v = Vector3.Dot(towards, turned) / size, far = Vector3.Dot(two, turned) / size;
            if (u >= 0 && v >= 0 && u + v <= 1 && far > 0 && far < (nearest ?? most)) nearest = far;
        }

        return nearest;
    }

    /// <summary>
    /// The strongest of <paramref name="bones"/>, as many as a vertex may have, their weights made to sum to 1.
    /// </summary>
    public static (ushort Bone, float Weight)[] Strongest(Dictionary<ushort, float> bones)
    {
        var kept = bones.Where(b => b.Value > 0.001f).OrderByDescending(b => b.Value).Take(Most).ToList();
        float sum = kept.Sum(b => b.Value);
        return [.. kept.Select(b => (b.Key, b.Value / sum))];
    }
}
