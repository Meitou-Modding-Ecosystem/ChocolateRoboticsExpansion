using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChocolateRoboticsExpansion;
using Meitou.Data.Fcs;

// CatalogueImport <spec.json> [--kenshi <install>] [--workshop <content/233860>] [--repo <repo root>]
// Reads the spec's source data file, keeps the records it names (every record the file adds when it names none), and writes them to
// ChocolateRoboticsExpansion/Catalogue/<key>.json with their models and icons copied into ChocolateRoboticsExpansion/items/<key>/
// (docs/catalogue.md "Importing").
var options = Options.Parse(args);
var spec = JsonSerializer.Deserialize<Spec>(File.ReadAllText(options.Spec), CataloguePackage.Json)
    ?? throw new InvalidDataException("An empty spec.");
string source = Path.Combine(options.Workshop, spec.Mod);
string sourceFolder = Path.GetDirectoryName(source)!;
var file = FcsReader.ReadFile(source);

var vanilla = new HashSet<string>(StringComparer.Ordinal);
foreach (string core in Directory.GetFiles(Path.Combine(options.Kenshi, "data"), "*.base")
    .Concat(Directory.GetFiles(Path.Combine(options.Kenshi, "data"), "*.mod")))
{
    foreach (var record in FcsReader.ReadFile(core).Records) vanilla.Add(record.StringId);
}

var byId = file.Records.GroupBy(r => r.StringId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
var kept = (spec.Include.Count > 0 ? spec.Include : [.. file.Records.Where(r => !vanilla.Contains(r.StringId)).Select(r => r.StringId)])
    .Where(id => !spec.Skip.Contains(id))
    .Distinct(StringComparer.Ordinal)
    .ToList();

var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
for (int k = 0; k < kept.Count; k++)
{
    if (!byId.ContainsKey(kept[k])) throw new InvalidDataException($"{spec.Mod} has no record {kept[k]}.");

    numbers[kept[k]] = spec.KeepNumbers ? spec.FirstId + Number(kept[k]) : spec.FirstId + k;
}

// Other copies of a kept record (spec match) stand for it: the source's references to a copy become references to the kept record.
foreach (var (id, copies) in spec.Match)
{
    if (!numbers.TryGetValue(id, out int n)) continue;

    foreach (string copy in copies) numbers.TryAdd(copy, n);
}

string modFolder = Path.Combine(options.Repo, "ChocolateRoboticsExpansion");
string itemsFolder = Path.Combine(modFolder, "items", spec.Key);
if (Directory.Exists(itemsFolder)) Directory.Delete(itemsFolder, recursive: true);

var package = new CataloguePackage { Key = spec.Key, Name = spec.Name, Workshop = spec.Workshop, SourceFile = Path.GetFileName(spec.Mod), FirstId = spec.FirstId };
foreach (string id in kept)
{
    var from = byId[id];
    var record = Convert(from, numbers[id]);
    record.Match = [id, .. spec.Match.GetValueOrDefault(id) ?? []];
    package.Records.Add(record);
}

// The file's changes to records it does not add, cut down to references to the records kept; for the game's records the spec lists in
// fieldEdits, its changed values too.
foreach (var from in file.Records.Where(r => !kept.Contains(r.StringId) && vanilla.Contains(r.StringId)))
{
    var refs = Links(from, onlyKept: true);
    bool fields = spec.FieldEdits.Contains(from.StringId);
    if (refs.Count == 0 && !fields) continue;

    var edit = fields ? Convert(from, 0) : new CatalogueRecord();
    edit.Id = 0;
    edit.Target = from.StringId;
    edit.Type = from.RecordType.ToString();
    edit.Name = from.Name;
    edit.Refs = refs.Count > 0 ? refs : null;
    package.Edits.Add(edit);
}

// The spec's own placements, which the source does not make (a shop for items only the source's own towns sell).
foreach (var add in spec.AddEdits)
{
    bool ownRecord = add.Target is not null && kept.Contains(add.Target);
    if (add.Target is null || (!ownRecord && !vanilla.Contains(add.Target)))
        throw new InvalidDataException($"addEdits: {add.Target} is neither one of the game's records nor kept.");

    foreach (var links in add.Refs!.Values)
    {
        for (int k = 0; k < links.Count; k++)
        {
            if (!numbers.TryGetValue(links[k].To, out int n)) throw new InvalidDataException($"addEdits: {links[k].To} is not kept.");

            links[k] = links[k] with { To = "@" + n };
        }
    }

    if (!ownRecord)
    {
        package.Edits.Add(add);
        continue;
    }

    var refs = package.Records.First(r => r.Id == numbers[add.Target]).Refs ??= new(StringComparer.Ordinal);
    foreach (var (list, links) in add.Refs)
    {
        if (!refs.TryGetValue(list, out var all)) refs[list] = all = [];
        all.AddRange(links.Where(l => all.All(x => x.To != l.To)));
    }
}

string output = Path.Combine(modFolder, "Catalogue", spec.Key + ".json");
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
File.WriteAllText(output, package.ToJson() + "\n");
Console.WriteLine($"{output}: {package.Records.Count} records, {package.Edits.Count} edits");
return 0;

// A record's leading number: 12 of "12-Mod.mod".
static int Number(string id) => int.Parse(id[..id.IndexOf('-', StringComparison.Ordinal)], CultureInfo.InvariantCulture);

CatalogueRecord Convert(FcsRecord from, int number) => new()
{
    Id = number,
    Type = from.RecordType.ToString(),
    Name = from.Name.Trim(),
    Bools = from.Bools.Count > 0 ? new(from.Bools.ToDictionary(), StringComparer.Ordinal) : null,
    Floats = from.Floats.Count > 0 ? new(from.Floats.ToDictionary(), StringComparer.Ordinal) : null,
    Ints = from.Ints.Count > 0 ? new(from.Ints.ToDictionary(), StringComparer.Ordinal) : null,
    Strings = from.Strings.Count > 0 ? new(from.Strings.ToDictionary(), StringComparer.Ordinal) : null,
    Files = Files(from),
    Refs = Links(from, onlyKept: false) is { Count: > 0 } refs ? refs : null,
};

// The record's references: a kept record's as @N; another of the source's own records (neither kept nor the game's) is dropped with a note.
SortedDictionary<string, List<CatalogueLink>> Links(FcsRecord from, bool onlyKept)
{
    var lists = new SortedDictionary<string, List<CatalogueLink>>(StringComparer.Ordinal);
    foreach (var (list, refs) in from.References)
    {
        var links = new List<CatalogueLink>();
        foreach (var r in refs)
        {
            if (numbers.TryGetValue(r.TargetStringId, out int n))
            {
                if (!links.Any(l => l.To == "@" + n)) links.Add(new CatalogueLink("@" + n, r.Value0, r.Value1, r.Value2));
            }
            else if (onlyKept && !(list == "robot limbs" && r.Value0 < 0 && vanilla.Contains(r.TargetStringId))) continue;
            else if (vanilla.Contains(r.TargetStringId)) links.Add(new CatalogueLink(r.TargetStringId, r.Value0, r.Value1, r.Value2));
            else Console.WriteLine($"  dropped {from.StringId} {list} -> {r.TargetStringId} (not kept, not the game's)");
        }

        // A CHARACTER's robot limbs keep the odds of a natural limb (v0 < 0) beside a kept limb's, not alone.
        if (links.Count > 0 && (!onlyKept || links.Any(l => l.To.StartsWith('@')))) lists[list] = links;
    }

    return lists;
}

// The record's paths: a file the source mod ships is copied (cre_<key>_<name>, spaces as _) and named by its path in this mod; the game's
// own and empty paths are kept as they are.
SortedDictionary<string, string>? Files(FcsRecord from)
{
    if (from.Filenames.Count == 0) return null;

    var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var (key, path) in from.Filenames)
    {
        files[key] = path;
        if (path.Length == 0) continue;

        string? shipped = Find(path);
        if (shipped is null)
        {
            if (!InGame(path)) Console.WriteLine($"  {from.StringId} {key}: {path} is neither the source mod's nor the game's");
            continue;
        }

        string name = $"cre_{spec.Key}_{Path.GetFileName(shipped).Replace(' ', '_')}";
        // The game looks for a mod's icons in items/icons only.
        string folder = key == "icon" ? "icons" : spec.Key;
        Directory.CreateDirectory(Path.Combine(modFolder, "items", folder));
        File.Copy(shipped, Path.Combine(modFolder, "items", folder, name), overwrite: true);
        files[key] = $@".\mods\ChocolateRoboticsExpansion\items\{folder}\{name}";
    }

    return files;
}

// The source mod's own copy of a record's path: below ./data/ or ./mods/<name>/ the rest of the path in the mod's folder, else the file of
// that name anywhere in it; null when the mod ships none.
string? Find(string path)
{
    string rel = Regex.Replace(path.Replace('\\', '/'), @"^\.?/?(data/|mods/[^/]+/)?", "", RegexOptions.IgnoreCase);
    string direct = Path.Combine(sourceFolder, rel);
    if (File.Exists(direct)) return direct;

    return Directory.EnumerateFiles(sourceFolder, Path.GetFileName(rel), SearchOption.AllDirectories)
        .Where(f => !f.Contains("Экзоскелеты", StringComparison.Ordinal))
        .FirstOrDefault();
}

bool InGame(string path)
{
    string rel = Regex.Replace(path.Replace('\\', '/'), @"^\.?/?(data/)?", "", RegexOptions.IgnoreCase);
    return File.Exists(Path.Combine(options.Kenshi, "data", rel));
}

/// <summary>
/// An import spec (tools/CatalogueImport/specs/&lt;key&gt;.json).
/// </summary>
sealed class Spec
{
    /// <summary>The package's key.</summary>
    public string Key { get; set; } = "";

    /// <summary>The source mod's name.</summary>
    public string Name { get; set; } = "";

    /// <summary>The source mod's Workshop item id.</summary>
    public string Workshop { get; set; } = "";

    /// <summary>The source data file, below the Workshop content folder: <c>&lt;item&gt;/&lt;file&gt;.mod</c>.</summary>
    public string Mod { get; set; } = "";

    /// <summary>The package's first record number.</summary>
    public int FirstId { get; set; }

    /// <summary>Number each record <see cref="FirstId"/> plus its own number in the source, not by its place in <see cref="Include"/>.</summary>
    public bool KeepNumbers { get; set; }

    /// <summary>The source records to keep, in order; empty for every record the file adds.</summary>
    public List<string> Include { get; set; } = [];

    /// <summary>Source records left out.</summary>
    public List<string> Skip { get; set; } = [];

    /// <summary>The game's records whose changed values the package carries too (not only their references).</summary>
    public List<string> FieldEdits { get; set; } = [];

    /// <summary>References to add to the game's records, or to a kept record, beyond the source's own, naming kept records by their source string ids.</summary>
    public List<CatalogueRecord> AddEdits { get; set; } = [];

    /// <summary>Other mods' copies of a kept record, by its source string id.</summary>
    public Dictionary<string, List<string>> Match { get; set; } = [];
}

/// <summary>
/// The command line.
/// </summary>
sealed record Options(string Spec, string Kenshi, string Workshop, string Repo)
{
    public static Options Parse(string[] args)
    {
        if (args.Length == 0) throw new ArgumentException("Usage: CatalogueImport <spec.json> [--kenshi <dir>] [--workshop <dir>] [--repo <dir>]");

        string steam = @"C:\Program Files (x86)\Steam\steamapps";
        string kenshi = Path.Combine(steam, "common", "Kenshi"), workshop = Path.Combine(steam, "workshop", "content", "233860");
        string repo = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "..", "..", ".."));
        for (int i = 1; i + 1 < args.Length; i += 2)
        {
            switch (args[i])
            {
                case "--kenshi": kenshi = args[i + 1]; break;
                case "--workshop": workshop = args[i + 1]; break;
                case "--repo": repo = args[i + 1]; break;
                default: throw new ArgumentException($"Unknown option {args[i]}");
            }
        }

        return new Options(args[0], kenshi, workshop, repo);
    }
}
