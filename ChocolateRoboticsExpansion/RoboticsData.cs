using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Turns the catalogue into the records the data phase applies (docs/catalogue.md "Conflicts"). For each package record, an equivalent
/// already loaded from another mod (<see cref="CatalogueRecord.Match"/>) is used in its place, so that mod's version is what players get and
/// nothing is added twice; the package's own copy is added only when none is loaded or the player chose the package's version for that
/// source. Where the player chose ours and the other mod is loaded too, the game's vendor lists, benches and research that name the other
/// copy are moved to ours, so no shop sells both. The other mod's records stay loaded, so saves that hold them keep working.
/// </summary>
public static class RoboticsData
{
    /// <summary>
    /// The data file the package's records count as: a record's id is <c>N-</c> and this.
    /// </summary>
    public const string FileName = "ChocolateRoboticsExpansion.mod";

    /// <summary>
    /// The record types whose references the package moves from another mod's copy to its own when the player chose ours.
    /// </summary>
    static readonly FcsRecordType[] Holders =
    [
        FcsRecordType.VendorList, FcsRecordType.BuildingFunctionality, FcsRecordType.Research, FcsRecordType.Character, FcsRecordType.SquadTemplate,
    ];

    /// <summary>
    /// A package record's string id.
    /// </summary>
    public static string IdOf(int number) => $"{number}-{FileName}";

    /// <summary>
    /// What <see cref="Build"/> decided for one package.
    /// </summary>
    /// <param name="Key">The package.</param>
    /// <param name="Added">Its records added as its own.</param>
    /// <param name="Reused">Its records whose equivalent from another mod is used instead.</param>
    /// <param name="Edits">Its changes applied to records it does not add.</param>
    public sealed record Outcome(string Key, int Added, int Reused, int Edits);

    /// <summary>
    /// The records for <paramref name="packages"/> over the loaded <paramref name="game"/>: new records, and changes (flag modified) to loaded
    /// ones. <paramref name="useOurs"/> says, per package key, whether the player chose the package's version over another mod's.
    /// </summary>
    public static (FcsFile File, List<Outcome> Outcomes) Build(GameDatabase game, IEnumerable<CataloguePackage> packages, Func<string, bool> useOurs)
    {
        var file = new FcsFile { Author = "Chocolate Robotics Expansion", Description = "Generated from the catalogue; see docs/catalogue.md." };
        var outcomes = new List<Outcome>();
        var edits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);

        foreach (var package in packages)
        {
            bool ours = useOurs(package.Key);
            var resolved = new Dictionary<int, string>();
            var swaps = new List<(string Theirs, string Ours)>();
            int added = 0, reused = 0;

            foreach (var record in package.Records)
            {
                string? theirs = record.Match.FirstOrDefault(id => game.Find(id) is not null);
                if (theirs is not null && !ours)
                {
                    resolved[record.Id] = theirs;
                    reused++;
                    continue;
                }

                resolved[record.Id] = IdOf(record.Id);
                if (theirs is not null) swaps.Add((theirs, IdOf(record.Id)));
            }


            foreach (var record in package.Records)
            {
                if (resolved[record.Id] != IdOf(record.Id)) continue;

                file.Records.Add(ToRecord(record, IdOf(record.Id), resolved, flags: 0x10));
                added++;
            }

            // An edit's link to a record taken from another mod is left out: that mod places its own records. An edit's changed values (a
            // source's new look or stats for a game record) apply only when the source is not loaded, or the player chose ours.
            bool sourceLoaded = package.SourceFile is { } source
                ? game.Files.Contains(source, StringComparer.OrdinalIgnoreCase)
                : package.Records.Any(r => r.Match.Any(id => game.Find(id) is not null));
            int applied = 0;
            foreach (var edit in package.Edits)
            {
                if (edit.Target is null || game.Find(edit.Target) is not { } target) continue;

                var own = Own(edit, resolved);
                bool values = HasValues(edit) && (!sourceLoaded || ours);
                if (own.Refs!.Count == 0 && !values) continue;

                var record = EditOf(edits, file, target);
                if (values) SetValues(record, edit);
                Merge(record, own, resolved);
                applied++;
            }

            foreach (var (theirs, mine) in swaps) Swap(game, file, edits, theirs, mine);
            outcomes.Add(new Outcome(package.Key, added, reused, applied));
        }

        for (int k = 0; k < file.Records.Count; k++) file.Records[k].Id = k + 1;
        file.NextId = file.Records.Count + 1;
        return (file, outcomes);
    }

    /// <summary>
    /// A package record as a data file's record.
    /// </summary>
    static FcsRecord ToRecord(CatalogueRecord from, string id, Dictionary<int, string> resolved, uint flags)
    {
        var record = new FcsRecord { StringId = id, Name = from.Name, Flags = flags, RecordType = Enum.Parse<FcsRecordType>(from.Type) };
        SetValues(record, from);
        if (Shown.Contains(record.RecordType)) Translate(record);
        Merge(record, new CatalogueRecord { Refs = from.Refs }, resolved);
        return record;
    }

    /// <summary>
    /// The kinds of record whose name and description a player reads: the rest (looks, vendor lists, bench workings) keep their English.
    /// </summary>
    public static readonly FcsRecordType[] Shown = [FcsRecordType.LimbReplacement, FcsRecordType.Armour, FcsRecordType.Research, FcsRecordType.Building];

    /// <summary>
    /// The record's name and description in the game's language (docs/catalogue.md "Translations").
    /// </summary>
    static void Translate(FcsRecord record)
    {
        record.Name = ModText.Get(record.Name);
        foreach (string field in (string[])["description", "Description"])
            if (record.Strings.TryGetValue(field, out string? text) && text.Length > 0) record.Strings[field] = ModText.Get(text);
    }

    /// <summary>
    /// Whether a catalogue record carries any value (not only references).
    /// </summary>
    static bool HasValues(CatalogueRecord r) =>
        r.Bools is { Count: > 0 } || r.Floats is { Count: > 0 } || r.Ints is { Count: > 0 } || r.Strings is { Count: > 0 } || r.Files is { Count: > 0 };

    /// <summary>
    /// Copies a catalogue record's values onto a data file's record.
    /// </summary>
    static void SetValues(FcsRecord record, CatalogueRecord from)
    {
        foreach (var (key, value) in from.Bools ?? []) record.Bools[key] = value;
        foreach (var (key, value) in from.Floats ?? []) record.Floats[key] = value;
        foreach (var (key, value) in from.Ints ?? []) record.Ints[key] = value;
        foreach (var (key, value) in from.Strings ?? []) record.Strings[key] = value;
        foreach (var (key, value) in from.Files ?? []) record.Filenames[key] = value;
    }

    /// <summary>
    /// Appends an edit's references to <paramref name="record"/>, each <c>@N</c> resolved to the package record or its equivalent.
    /// </summary>
    static void Merge(FcsRecord record, CatalogueRecord edit, Dictionary<int, string> resolved)
    {
        foreach (var (list, links) in edit.Refs ?? [])
        {
            if (!record.References.TryGetValue(list, out var refs)) record.References[list] = refs = [];
            foreach (var link in links) refs.Add(new FcsReference(Resolve(link.To, resolved), link.V0, link.V1, link.V2));
        }
    }

    /// <summary>
    /// An edit cut down to its links to the package's own records (and to the game's).
    /// </summary>
    static CatalogueRecord Own(CatalogueRecord edit, Dictionary<int, string> resolved)
    {
        var refs = new SortedDictionary<string, List<CatalogueLink>>(StringComparer.Ordinal);
        foreach (var (list, links) in edit.Refs ?? [])
        {
            var own = links.Where(l => !l.To.StartsWith('@') || Resolve(l.To, resolved).EndsWith("-" + FileName, StringComparison.Ordinal)).ToList();
            // The game's own entries only go with ours (the odds of a natural limb beside our limbs): another mod's limbs come with their own.
            if (own.Any(l => l.To.StartsWith('@')) || links.All(l => !l.To.StartsWith('@'))) refs[list] = own;
        }

        return new CatalogueRecord { Target = edit.Target, Refs = refs };
    }

    /// <summary>
    /// A reference's target: <c>@N</c> is the package's record N as resolved; anything else is a string id as it stands.
    /// </summary>
    static string Resolve(string to, Dictionary<int, string> resolved) =>
        to.StartsWith('@') ? resolved.TryGetValue(int.Parse(to[1..], System.Globalization.CultureInfo.InvariantCulture), out string? id)
            ? id
            : throw new InvalidDataException($"The catalogue names record {to}, which its package lacks.")
        : to;

    /// <summary>
    /// The change record of a loaded record, made once and shared by every edit of it.
    /// </summary>
    static FcsRecord EditOf(Dictionary<string, FcsRecord> edits, FcsFile file, GameRecord target)
    {
        if (edits.TryGetValue(target.StringId, out var record)) return record;

        record = new FcsRecord { StringId = target.StringId, Name = target.Name, Flags = 0x11, RecordType = target.Type };
        edits[target.StringId] = record;
        file.Records.Add(record);
        return record;
    }

    /// <summary>
    /// The player chose our copy while another mod's is loaded: every vendor list, bench, research, character or squad naming theirs names ours
    /// instead (same values), and theirs is taken out of it (a reference whose three values are all <see cref="int.MaxValue"/> removes it).
    /// The other mod's own record is left in the game: saves holding it still load.
    /// </summary>
    static void Swap(GameDatabase game, FcsFile file, Dictionary<string, FcsRecord> edits, string theirs, string mine)
    {
        foreach (var type in Holders)
        {
            foreach (var holder in game.OfType(type))
            {
                foreach (string list in holder.ReferenceLists)
                {
                    foreach (var link in holder.GetReferences(list))
                    {
                        if (link.TargetStringId != theirs) continue;

                        var record = EditOf(edits, file, holder);
                        if (!record.References.TryGetValue(list, out var refs)) record.References[list] = refs = [];
                        refs.Add(new FcsReference(mine, link.Values.Value0, link.Values.Value1, link.Values.Value2));
                        refs.Add(new FcsReference(theirs, int.MaxValue, int.MaxValue, int.MaxValue));
                    }
                }
            }
        }
    }
}
