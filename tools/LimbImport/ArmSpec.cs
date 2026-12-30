using System.Text.Json;
using System.Text.Json.Serialization;

namespace LimbImport;

/// <summary>
/// How a model becomes an arm (docs/limb-models.md): a right arm hanging down, Y up, its front to +Z, its socket opening towards +X (the body).
/// Points and lengths are in the model's units unless they say otherwise.
/// </summary>
public sealed record ArmSpec
{
    /// <summary>
    /// The start of the output files' names.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The joints in the model (x, y, z), which go to the skeleton's upper arm, forearm and hand bones.
    /// </summary>
    public required float[] Shoulder { get; init; }

    /// <inheritdoc cref="Shoulder"/>
    public required float[] Elbow { get; init; }

    /// <inheritdoc cref="Shoulder"/>
    public required float[] Wrist { get; init; }

    /// <summary>
    /// The game units (a tenth of a metre) a model unit becomes across the arm and below the wrist; between the joints the length follows the
    /// skeleton.
    /// </summary>
    public required float Scale { get; init; }

    /// <summary>
    /// The sleeve: the part over the stump and the shoulder.
    /// </summary>
    public required SleeveSpec Sleeve { get; init; }

    /// <summary>
    /// Half the stretch over which the weight passes from one bone to the next at the elbow and the wrist, in game units.
    /// </summary>
    public float ElbowBlend { get; init; } = 0.35f;

    /// <inheritdoc cref="ElbowBlend"/>
    public float WristBlend { get; init; } = 0.25f;

    /// <summary>
    /// The largest side of the textures, in pixels.
    /// </summary>
    public int TextureSize { get; init; } = 1024;

    /// <summary>
    /// The arms to write: <c>R</c>, and <c>L</c> for its mirror image.
    /// </summary>
    public string[] Sides { get; init; } = ["R"];

    /// <summary>
    /// Reads a spec file; an unknown field is an error.
    /// </summary>
    public static ArmSpec Load(string path) => JsonSerializer.Deserialize<ArmSpec>(File.ReadAllText(path), new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
    }) ?? throw new InvalidDataException($"{path}: empty");
}

/// <summary>
/// The sleeve over the shoulder: it has a size of its own, to go round the flesh, and moves with the body's skin under it.
/// </summary>
public sealed record SleeveSpec
{
    /// <summary>
    /// The model height at which the sleeve begins, and the stretch below it over which the arm passes into it.
    /// </summary>
    public required float From { get; init; }

    /// <inheritdoc cref="From"/>
    public float Blend { get; init; } = 0.12f;

    /// <summary>
    /// Where that height goes, in game units below the upper arm bone.
    /// </summary>
    public required float Below { get; init; }

    /// <summary>
    /// The sleeve's <see cref="ArmSpec.Scale"/>.
    /// </summary>
    public required float Scale { get; init; }

    /// <summary>
    /// How far the sleeve is moved towards the body and forwards, in game units.
    /// </summary>
    public float Inwards { get; init; }

    /// <inheritdoc cref="Inwards"/>
    public float Forwards { get; init; }

    /// <summary>
    /// How far over the skin the sleeve lies at least, in game units.
    /// </summary>
    public float Clearance { get; init; } = 0.15f;

    /// <summary>
    /// The middle of the shoulder's flesh, which the sleeve is moved away from: how far it is from the upper arm bone towards the body, down and
    /// forwards, in game units.
    /// </summary>
    public float CoreInwards { get; init; } = 0.2f;

    /// <inheritdoc cref="CoreInwards"/>
    public float CoreBelow { get; init; } = 0.4f;

    /// <inheritdoc cref="CoreInwards"/>
    public float CoreForwards { get; init; } = 0.1f;

    /// <summary>
    /// Where the socket begins, from the arm's line towards the body in model units, and the share of its length that stays beyond that: a long
    /// socket would reach into the chest.
    /// </summary>
    public float SocketStart { get; init; }

    /// <inheritdoc cref="SocketStart"/>
    public float SocketLength { get; init; } = 1;
}
