using LimbImport;
using StructureImport;

// dotnet run --project tools/LimbImport -- <spec.json> <model.glb> <output folder> (docs/limb-models.md)
if (args.Length != 3)
{
    Console.Error.WriteLine("Usage: LimbImport <spec.json> <model.glb> <output folder>");
    return 1;
}

var spec = ArmSpec.Load(args[0]);
string game = Environment.GetEnvironmentVariable("KENSHI_PATH") is { Length: > 0 } set ? set
    : @"C:\Program Files (x86)\Steam\steamapps\common\Kenshi";
var model = GlbScene.Load(args[1]).Single();
Directory.CreateDirectory(args[2]);

foreach (string side in spec.Sides)
{
    foreach (var (skeletonName, sex) in new[] { (WornItem.MaleSkeleton, "male"), (WornItem.FemaleSkeleton, "female") })
    {
        string skeleton = WornItem.FindFile(game, skeletonName) ?? throw new FileNotFoundException($"{game}: no {skeletonName}");
        var body = new BodySkin(Path.Combine(game, "data", "character", "meshes", "human", $"human_{sex}.mesh"));
        var (mesh, skin) = ArmFitter.Fit(model, spec, side, skeleton, body);
        string file = $"{spec.Name}_{side}_{sex}.mesh";
        OgreMeshWriter.Write(mesh, MeshMath.Tangents(mesh), Path.Combine(args[2], file), skin);
        var (min, max) = MeshMath.Bounds([mesh]);
        Console.WriteLine($"{file}: {mesh.Vertices.Count} vertices, {mesh.Indices.Count / 3} triangles, {min:0.00} to {max:0.00}");
    }
}

var baked = TextureBaker.Bake(model.Look, spec.TextureSize);
MarkMetal(baked);
var textures = TextureBaker.Write(baked, args[2], spec.Name);
File.Delete(Path.Combine(args[2], textures.Metal)); // a limb's material has no metalness map
return 0;

// The game takes a limb for metal where its diffuse alpha is above 0.04, fully from 0.14 (engine surfaceMetal): the alpha says where the model's is.
static void MarkMetal(BakedTextures textures)
{
    const float None = 0.02f, All = 0.16f, Least = 0.12f, Full = 0.4f;
    var metal = textures.Metal.Resized(textures.Diffuse.Width, textures.Diffuse.Height);
    for (int i = 0; i < metal.Pixels.Length; i += 4)
    {
        float share = Math.Clamp((metal.Pixels[i] / 255f - Least) / (Full - Least), 0, 1);
        textures.Diffuse.Pixels[i + 3] = (byte)MathF.Round(255 * (None + share * (All - None)));
    }
}
