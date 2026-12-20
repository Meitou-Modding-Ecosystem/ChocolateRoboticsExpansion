using Meitou.Data.Ogre;
using Meitou.Data.Textures;

/// <summary>
/// <c>ArmourImport partmaps</c>: a race's part map (the image whose colours mark the body regions a worn item's <c>hide parts</c> hide) with two
/// regions added for armour worn over a hidden body (docs/armour-models.md, "Hidden bodies"): <see cref="Upper"/> on the trunk and arms to the
/// wrists, <see cref="Lower"/> on the shins and feet. The head, neck, hands and thighs stay unmarked, and a texel the game's map marks keeps
/// its colour.
/// </summary>
static class PartMaps
{
    /// <summary>
    /// The part bits the maps add (the engine's colour table: 0x8000FF and 0x008080). No other installed mod's item hides them.
    /// </summary>
    public const int Upper = 0x100, Lower = 0x200;

    static readonly Dictionary<int, (byte R, byte G, byte B)> Colours = new()
    {
        [0x1] = (255, 255, 255), [0x2] = (255, 0, 0), [0x4] = (0, 255, 0), [0x8] = (0, 0, 255), [0x10] = (255, 255, 0), [0x20] = (255, 0, 255),
        [0x40] = (0, 255, 255), [0x80] = (255, 128, 0), [Upper] = (128, 0, 255), [Lower] = (0, 128, 128),
    };

    /// <summary>
    /// Writes <c>&lt;mesh&gt;_&lt;map&gt;.png</c> into the out folder for each body mesh: the game's map scaled up until each of the mesh's
    /// vertices has a texel of its own region (but those that share a spot of the texture with another region's).
    /// </summary>
    public static int Run(string[] args)
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Usage: ArmourImport partmaps <out folder> <game part map .png> <body .mesh> [...]");
            return 1;
        }

        var map = TextureLoader.LoadImage(File.ReadAllBytes(args[1]));
        Directory.CreateDirectory(args[0]);
        foreach (string meshPath in args.Skip(2))
        {
            var vertices = Vertices(meshPath);
            string name = $"{Path.GetFileNameWithoutExtension(meshPath)}_{Path.GetFileNameWithoutExtension(args[1])}.png".ToLowerInvariant();
            // The smallest size from 256 to 1024 within a vertex in 500 of the clashes at 4096 (those are vertices on the same spot of the texture,
            // which no size parts); the game reads the whole image into memory per race, so no bigger.
            int least = Draw(map, vertices, 4096).Clashes, size = 256, clashes;
            byte[] rgba;
            while (true)
            {
                (rgba, clashes) = Draw(map, vertices, size);
                if (clashes <= least + vertices.Count / 500 || size == 1024) break;
                size *= 2;
            }

            PngWriter.Write(Path.Combine(args[0], name), size, size, rgba);
            Console.WriteLine($"{name}: {size} pixels, {vertices.Count} vertices, {clashes} sharing a texel with another region");
        }

        return 0;
    }

    /// <summary>
    /// The map at <paramref name="size"/> pixels a side, and how many vertices found their texel taken by another region.
    /// </summary>
    static (byte[] Rgba, int Clashes) Draw(RgbaImage map, List<(float U, float V, string Bone)> vertices, int size)
    {
        var rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var (r, g, b, a) = map[x * map.Width / size, y * map.Height / size];
                int i = (y * size + x) * 4;
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (r, g, b, a);
            }
        }

        var claimed = new Dictionary<int, int>();
        int clashes = 0;
        foreach (var (u, v, bone) in vertices)
        {
            int bit = GameBit(map, u, v) is var old and not 0 ? old : Region(bone);
            int texel = Math.Clamp((int)(size * v), 0, size - 1) * size + Math.Clamp((int)(size * u), 0, size - 1);
            if (claimed.TryGetValue(texel, out int other))
            {
                if (other != bit) clashes++;
                continue;
            }

            claimed[texel] = bit;
            if (bit is Upper or Lower)
            {
                var (r, g, b) = Colours[bit];
                (rgba[texel * 4], rgba[texel * 4 + 1], rgba[texel * 4 + 2], rgba[texel * 4 + 3]) = (r, g, b, 255);
            }
        }

        return (rgba, clashes);
    }

    /// <summary>
    /// The game map's bit under a texture coordinate, as the game reads it (texel floor(size × uv), clamped; none where its alpha is 0).
    /// </summary>
    static int GameBit(RgbaImage map, float u, float v)
    {
        var (r, g, b, a) = map[Math.Clamp((int)(map.Width * u), 0, map.Width - 1), Math.Clamp((int)(map.Height * v), 0, map.Height - 1)];
        return a == 0 ? 0 : Colours.FirstOrDefault(c => c.Value == (r, g, b)).Key;
    }

    /// <summary>
    /// The region of a vertex by its heaviest bone: none for the head, neck, hands and thighs (the gaps between thigh plates would show through
    /// the leg), <see cref="Lower"/> for the shins and feet, else <see cref="Upper"/>, the forearms included: every cuirass that hides it covers
    /// the arms to the wrists, and skin showed between its bracers and plates.
    /// </summary>
    static int Region(string bone) =>
        bone.Contains("Head") || bone.Contains("Neck") || bone.Contains("Jaw") || bone.Contains("Hand") || bone.Contains("Finger")
            || bone.Contains("Thigh") ? 0
        : bone.Contains("Calf") || bone.Contains("Foot") || bone.Contains("Toe") ? Lower
        : Upper;

    /// <summary>
    /// Each vertex's texture coordinate and heaviest bone; the skeleton is the one the mesh names, found under the game's data folder.
    /// </summary>
    static List<(float U, float V, string Bone)> Vertices(string meshPath)
    {
        var mesh = OgreMeshReader.Read(File.ReadAllBytes(meshPath));
        string data = meshPath[..(meshPath.Replace('\\', '/').LastIndexOf("/data/", StringComparison.OrdinalIgnoreCase) + 5)];
        string skeletonPath = Directory.EnumerateFiles(data, Path.GetFileName(mesh.SkeletonName!), SearchOption.AllDirectories).First();
        var names = OgreSkeletonReader.Read(File.ReadAllBytes(skeletonPath)).Bones.ToDictionary(b => b.Handle, b => b.Name);
        var found = new List<(float, float, string)>();
        void Add(OgreVertexData data, List<OgreBoneAssignment> assignments)
        {
            var uv = data.ReadFloats(data.Find(OgreVertexSemantic.TextureCoordinates)!);
            var heaviest = new Dictionary<uint, OgreBoneAssignment>();
            foreach (var a in assignments)
            {
                if (!heaviest.TryGetValue(a.VertexIndex, out var b) || a.Weight > b.Weight) heaviest[a.VertexIndex] = a;
            }

            for (uint i = 0; i < data.VertexCount; i++)
                found.Add((uv[i * 2], uv[i * 2 + 1], heaviest.TryGetValue(i, out var a) ? names[a.BoneIndex] : ""));
        }

        if (mesh.SharedVertexData is { } shared) Add(shared, mesh.BoneAssignments);
        foreach (var sub in mesh.SubMeshes)
        {
            if (sub.VertexData is { } own) Add(own, sub.BoneAssignments);
        }

        return found;
    }
}
