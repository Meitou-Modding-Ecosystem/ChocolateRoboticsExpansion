using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// One source mod's content as the package carries it (docs/catalogue.md): the records it adds, each with the string ids of the same record in
/// the source mod and its copies elsewhere (<see cref="CatalogueRecord.Match"/>), and its changes to records the game or another mod has
/// (<see cref="Edits"/>). Written by tools/CatalogueImport from the source mod's own data file; read by the mod from its embedded
/// <c>Catalogue/*.json</c>.
/// </summary>
public sealed class CataloguePackage
{
    /// <summary>
    /// The short key: the folder of its meshes under <c>items/</c>, its setting's name and the prefix of its files.
    /// </summary>
    public string Key { get; set; } = "";

    /// <summary>
    /// The source mod's name as players know it.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The source mod's Steam Workshop item id.
    /// </summary>
    public string Workshop { get; set; } = "";

    /// <summary>
    /// The source's data file name (such as <c>Universal Wasteland Expansion.mod</c>): while it is loaded, the package's changes to the game's
    /// own values (its new looks or stats for a game record) are left to it.
    /// </summary>
    public string? SourceFile { get; set; }

    /// <summary>
    /// The first of this package's record numbers (each package has a block of them, so ids never move when another package is added).
    /// </summary>
    public int FirstId { get; set; }

    /// <summary>
    /// The records the package adds.
    /// </summary>
    public List<CatalogueRecord> Records { get; set; } = [];

    /// <summary>
    /// Its changes to records it does not add: references appended to a vendor list, a crafting bench or a research.
    /// </summary>
    public List<CatalogueRecord> Edits { get; set; } = [];

    /// <summary>
    /// The JSON layout of a catalogue file.
    /// </summary>
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Reads a catalogue file's text.
    /// </summary>
    public static CataloguePackage Parse(string json) =>
        JsonSerializer.Deserialize<CataloguePackage>(json, Json) ?? throw new InvalidDataException("An empty catalogue file.");

    /// <summary>
    /// The catalogue file's text.
    /// </summary>
    public string ToJson() => JsonSerializer.Serialize(this, Json);
}

/// <summary>
/// A record of the catalogue: one the package adds (<see cref="Id"/>) or a change to one it does not (<see cref="Target"/>). A reference's
/// target written <c>@N</c> is the package's record N: the package's own, or the source mod's copy when that is used instead.
/// </summary>
public sealed class CatalogueRecord
{
    /// <summary>
    /// The record's number: its string id is <c>N-ChocolateRoboticsExpansion.mod</c>. 0 for an edit.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// An edit's record: the string id of the game's or another mod's record it changes.
    /// </summary>
    public string? Target { get; set; }

    /// <summary>
    /// The string ids of the same record in other mods, the source mod's first: when one is loaded the package uses it instead of its own,
    /// unless the player chose the package's version.
    /// </summary>
    public List<string> Match { get; set; } = [];

    /// <summary>
    /// The record's type, by its <see cref="Meitou.Data.Fcs.FcsRecordType"/> name.
    /// </summary>
    public string Type { get; set; } = "";

    /// <summary>
    /// The record's name.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The record's values, as a data file holds them.
    /// </summary>
    public SortedDictionary<string, bool>? Bools { get; set; }

    /// <inheritdoc cref="Bools"/>
    public SortedDictionary<string, float>? Floats { get; set; }

    /// <inheritdoc cref="Bools"/>
    public SortedDictionary<string, int>? Ints { get; set; }

    /// <inheritdoc cref="Bools"/>
    public SortedDictionary<string, string>? Strings { get; set; }

    /// <summary>
    /// The record's file paths; a model or icon the package ships is <c>.\mods\ChocolateRoboticsExpansion\items\&lt;key&gt;\...</c>.
    /// </summary>
    public SortedDictionary<string, string>? Files { get; set; }

    /// <summary>
    /// The record's references by list.
    /// </summary>
    public SortedDictionary<string, List<CatalogueLink>>? Refs { get; set; }
}

/// <summary>
/// One reference: its target (a string id, or <c>@N</c> for the package's record N) and its three values.
/// </summary>
public sealed record CatalogueLink(string To, int V0 = 0, int V1 = 0, int V2 = 0);
