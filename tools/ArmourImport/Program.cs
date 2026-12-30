using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Meitou.Data.Ogre;
using StructureImport;

// dotnet run --project tools/ArmourImport -- <name> <output folder> <texture size> <fit.json> <model.glb> [<fit.json> <model.glb>...]
// (docs/armour-models.md). Each fit is a piece Blender put in the man's bind pose and weighted (tools/ArmourImport/blender); the pieces share one
// texture, side by side.
// dotnet run --project tools/ArmourImport -- clips <skeleton> <out.json> <fps> <clip>[+<upper clip>]...: the game's clips for blender/rig.py.
if (args is ["clips", ..]) return Clips.Run(args[1..]);
// dotnet run --project tools/ArmourImport -- partmaps <out folder> <game part map .png> <body .mesh>...: part maps for armour over a hidden body.
if (args is ["partmaps", ..]) return PartMaps.Run(args[1..]);
if (args.Length < 5 || (args.Length - 3) % 2 != 0)
{
    Console.Error.WriteLine("Usage: ArmourImport <name> <output folder> <texture size> <fit.json> <model.glb> [<fit.json> <model.glb>...]");
    return 1;
}

string name = args[0], folder = args[1];
int size = int.Parse(args[2]);
string game = Environment.GetEnvironmentVariable("KENSHI_PATH") is { Length: > 0 } set ? set
    : @"C:\Program Files (x86)\Steam\steamapps\common\Kenshi";
// Pieces fitted from one model (its several objects share its texture) share a place in the atlas.
var pieces = new List<(Corner[][] Triangles, int Slot, bool SpansLegs)>();
var models = new List<string>();
var looks = new List<SurfaceLook>();
for (int i = 3; i < args.Length; i += 2)
{
    string model = Path.GetFullPath(args[i + 1]);
    if (!models.Contains(model)) { models.Add(model); looks.Add(GlbScene.Load(model).First().Look); }
    var fit = JsonSerializer.Deserialize<Fit>(File.ReadAllText(args[i]), Fit.Options)!;
    pieces.Add((fit.Tris, models.IndexOf(model), fit.SpansLegs));
    // The regions the piece hides, as the Kenshi tab's region buttons set them: what its item's `hide body` should name.
    if (fit.HideBody is { Length: > 0 } hides) Console.WriteLine($"{Path.GetFileName(args[i])}: hide body \"{hides}\"");
}

Directory.CreateDirectory(folder);
var male = Skeleton.Load(game, WornItem.MaleSkeleton);
var female = Skeleton.Load(game, WornItem.FemaleSkeleton);
var bodies = new[] { "male", "female" }.ToDictionary(sex => sex,
    sex => new BodySkin(Path.Combine(game, "data", "character", "meshes", "human", $"human_{sex}.mesh")));
foreach (var (skeleton, sex) in new[] { (male, "male"), (female, "female") })
{
    var mesh = new SurfaceMesh { Look = looks[0] };
    var weights = new List<(ushort, float)[]>();
    var known = new Dictionary<string, int>();
    for (int p = 0; p < pieces.Count; p++)
        foreach (var triangle in pieces[p].Triangles)
            foreach (var corner in triangle)
            {
                var move = skeleton == male ? Matrix4x4.Identity : Retarget([.. corner.Bones.Select(w => (male.Handle(w.Bone), w.Weight))]);
                var normal = Vector3.Normalize(Vector3.TransformNormal(corner.Normal, move));
                var uv = new Vector2((pieces[p].Slot + corner.Uv[0]) / looks.Count, corner.Uv[1]);
                var at = Vector3.Transform(corner.Position, move);
                var clear = Clearance(corner.Position, at, sex, corner.Bones);
                // A piece hanging in front of both legs (a tabard) moves out only forward: pushed out across the body too, its top grew wider
                // than LEAF swings as a strip (docs/armour-models.md).
                at += pieces[p].SpansLegs ? clear with { X = 0 } : clear;
                var vertex = new MeshVertex(at, normal, uv);
                string key = $"{vertex}";
                if (!known.TryGetValue(key, out int index))
                {
                    known[key] = index = mesh.Vertices.Count;
                    mesh.Vertices.Add(vertex);
                    weights.Add([.. corner.Bones.Select(w => (skeleton.Handle(w.Bone), w.Weight))]);
                }

                mesh.Indices.Add(index);
            }

    string file = $"{name}_{sex}.mesh";
    OgreMeshWriter.Write(mesh, MeshMath.Tangents(mesh), Path.Combine(folder, file), new MeshSkin(skeleton.File, [.. weights]));
    var (min, max) = MeshMath.Bounds([mesh]);
    Console.WriteLine($"{file}: {mesh.Vertices.Count} vertices, {mesh.Indices.Count / 3} triangles, {min:0.00} to {max:0.00}");
}

var baked = looks.Select(l => TextureBaker.Bake(l, size)).ToList();
var atlas = new BakedTextures(Atlas([.. baked.Select(b => MetalAlpha(b))]), Atlas([.. baked.Select(b => b.Normal)]),
    Atlas([.. baked.Select(b => b.Metal)]), false);
var textures = TextureBaker.Write(atlas, folder, name);
File.Delete(Path.Combine(folder, textures.Metal)); // worn armour has no metalness map
return 0;

// A woman's place for a man's vertex: each bone's move from the man's bind pose to the woman's, blended by the vertex's weights.
Matrix4x4 Retarget((ushort Bone, float Weight)[] bones)
{
    var sum = new Matrix4x4();
    foreach (var (bone, weight) in bones)
    {
        string bone_ = male.Names[bone];
        Matrix4x4.Invert(male.World[bone], out var undo);
        sum += undo * female.World[female.Handle(bone_)] * weight;
    }

    return sum;
}

// How far a torso vertex must move out so that skin will not show through: as far off the wearer's skin as it is off the man's (the fit made in
// Blender), and at least Least, the room a heavier build's body takes (its poses reach 0.18), across the body from the spine; by as much as the
// vertex follows the torso.
Vector3 Clearance(Vector3 onMan, Vector3 at, string sex, IEnumerable<(string Bone, float Weight)> bones)
{
    const float Least = 0.25f;
    float torso = bones.Where(b => !b.Bone.Contains("Arm") && !b.Bone.Contains("Forearm") && !b.Bone.Contains("Hand") && !b.Bone.Contains("Thigh") && !b.Bone.Contains("Head")).Sum(b => b.Weight);
    if (torso <= 0 || onMan.Y < 9 || onMan.Y > 16) return Vector3.Zero;

    float Off(BodySkin body, Vector3 point, out Vector3 across)
    {
        var axis = new Vector3(0, point.Y, -0.4f);
        across = new Vector3(point.X, 0, point.Z - axis.Z);
        float out_ = across.Length();
        if (out_ < 1e-3f) return float.MaxValue;
        across /= out_;
        return body.Skin(axis, across, 6) is { } skin ? out_ - skin : float.MaxValue;
    }

    float man = Off(bodies["male"], onMan, out _), now = Off(bodies[sex], at, out var dir);
    if (man == float.MaxValue || now == float.MaxValue || man < -0.5f) return Vector3.Zero; // inside the body: a strap or a lining, left be
    float want = MathF.Max(man, Least);
    return now >= want ? Vector3.Zero : dir * ((want - now) * torso);
}

// The game takes a worn plate item for metal where its diffuse alpha is above 0.1, fully from 0.5 (engine docs/character-renderer.md "Metal"):
// the alpha says where the model's metal map does.
static Rgba MetalAlpha(BakedTextures textures)
{
    const float None = 0.06f, All = 0.5f;
    var metal = textures.Metal.Resized(textures.Diffuse.Width, textures.Diffuse.Height);
    for (int i = 0; i < metal.Pixels.Length; i += 4)
        textures.Diffuse.Pixels[i + 3] = (byte)MathF.Round(255 * (None + metal.Pixels[i] / 255f * (All - None)));
    return textures.Diffuse;
}

// The images side by side, each first made the size of the first.
static Rgba Atlas(Rgba[] images)
{
    int w = images[0].Width, h = images[0].Height;
    var atlas = new Rgba(w * images.Length, h);
    for (int i = 0; i < images.Length; i++)
    {
        var image = images[i].Resized(w, h);
        for (int y = 0; y < h; y++) Array.Copy(image.Pixels, y * w * 4, atlas.Pixels, (y * atlas.Width + i * w) * 4, w * 4);
    }

    return atlas;
}

/// <summary>
/// A fitted piece as Blender writes it: triangles of corners, in the game's units and the man's bind pose; whether it hangs in front of both
/// legs, and the body regions it hides (its item's <c>hide body</c>, from the Kenshi tab's region buttons).
/// </summary>
sealed record Fit(Corner[][] Tris, [property: JsonPropertyName("spans legs")] bool SpansLegs = false,
    [property: JsonPropertyName("hide body")] string? HideBody = null)
{
    public static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
}

/// <summary>
/// A triangle's corner: position, normal, texture coordinate (0 to 1, V down) and bones by name with their weights.
/// </summary>
sealed record Corner(float[] P, float[] N, float[] Uv, JsonElement[][] W)
{
    public Vector3 Position => new(P[0], P[1], P[2]);
    public Vector3 Normal => new(N[0], N[1], N[2]);
    public IEnumerable<(string Bone, float Weight)> Bones => W.Select(w => (w[0].GetString()!, w[1].GetSingle()));
}

/// <summary>
/// A skeleton file's bones: names, handles and bind poses.
/// </summary>
sealed class Skeleton
{
    public required string File { get; init; }
    public required Dictionary<ushort, string> Names { get; init; }
    public required Dictionary<ushort, Matrix4x4> World { get; init; }

    public ushort Handle(string bone) => Names.First(n => n.Value == bone).Key;

    public static Skeleton Load(string game, string name) =>
        Read(WornItem.FindFile(game, name) ?? throw new FileNotFoundException($"{game}: no {name}"));

    public static Skeleton Read(string path)
    {
        var skeleton = OgreSkeletonReader.Read(System.IO.File.ReadAllBytes(path));
        var world = new Dictionary<ushort, Matrix4x4>();
        foreach (var bone in skeleton.Bones) Of(bone);
        return new Skeleton { File = Path.GetFileName(path), Names = skeleton.Bones.ToDictionary(b => b.Handle, b => b.Name), World = world };

        Matrix4x4 Of(OgreBone bone)
        {
            if (world.TryGetValue(bone.Handle, out var known)) return known;
            var local = Matrix4x4.CreateScale(bone.Scale) * Matrix4x4.CreateFromQuaternion(bone.Orientation) * Matrix4x4.CreateTranslation(bone.Position);
            var parent = bone.Parent is { } p ? skeleton.FindBone(p) : null;
            return world[bone.Handle] = parent is null ? local : local * Of(parent);
        }
    }
}
