using System.Collections.Frozen;
using System.Globalization;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Movement;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Faster dodges for Overclock chips in legs (docs/limb-chips.md "Dodges"). The game asks nobody about a dodge's speed, so every dodge technique gets
/// copies that differ in speed alone. They are disabled, so nobody picks one by itself; the defence filter swaps a picked dodge for its copy.
/// </summary>
public sealed class FastDodges
{
    /// <summary>
    /// The least and the most percent two legs' chips add, and the step between two copies.
    /// </summary>
    const int Least = 10, Most = 60, Step = 5;

    /// <summary>
    /// The end of the part of a dodge's clip in which it evades blows (the game's <c>HitOutcomes.DodgeTo</c>).
    /// </summary>
    const float EvadesTo = 0.98f;

    /// <summary>
    /// The ticks a dodge must go on evading after the blow's own tick: a far attacker's blow lands a little later.
    /// </summary>
    const int Margin = 3;

    /// <summary>
    /// The copies of each dodge by the index of the dodge among the combat system's techniques, the fastest first.
    /// </summary>
    readonly FrozenDictionary<int, (int Percent, int Copy)[]> _copies;

    /// <summary>
    /// The fights.
    /// </summary>
    readonly CombatSystem _combat;

    /// <summary>
    /// Finds the copies among the techniques of <paramref name="combat"/>.
    /// </summary>
    public FastDodges(CombatSystem combat)
    {
        _combat = combat;
        var index = combat.Techniques.Select((t, k) => (t.StringId, k)).ToDictionary(t => t.StringId, t => t.k, StringComparer.Ordinal);
        _copies = index.Select(t => (t.Value, Copies: Percents().Reverse().Where(p => index.ContainsKey(IdOf(t.Key, p))).Select(p => (p, index[IdOf(t.Key, p)]))
            .ToArray())).Where(t => t.Copies.Length > 0).ToFrozenDictionary(t => t.Value, t => t.Copies);
    }

    /// <summary>
    /// Adds the copies of every dodge of the loaded <paramref name="game"/>, whichever mod it is from, to <paramref name="file"/>.
    /// </summary>
    public static void AddTo(FcsFile file, GameDatabase game)
    {
        foreach (var dodge in game.OfType(FcsRecordType.CombatTechnique).Where(t => t.GetBool("is dodge") && !t.GetBool("disabled")).ToList())
        {
            foreach (int percent in Percents())
            {
                var copy = new FcsRecord
                {
                    StringId = IdOf(dodge.StringId, percent), Flags = 0x10, RecordType = dodge.Type,
                    Name = string.Create(CultureInfo.InvariantCulture, $"{dodge.Name} +{percent}%"),
                };
                foreach (var (key, value) in dodge.Bools) copy.Bools[key] = value;
                foreach (var (key, value) in dodge.Ints) copy.Ints[key] = value;
                foreach (var (key, value) in dodge.Floats) copy.Floats[key] = value;
                foreach (var (key, value) in dodge.Strings) copy.Strings[key] = value;
                foreach (var (key, value) in dodge.Filenames) copy.Filenames[key] = value;
                foreach (string list in dodge.ReferenceLists)
                    copy.References[list] = [.. dodge.GetReferences(list).Select(r =>
                        new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2))];
                copy.Bools["disabled"] = true;
                copy.Floats["anim speed mult"] = dodge.GetFloat("anim speed mult", 1) * (1 + percent / 100f);
                file.Records.Add(copy);
            }
        }
    }

    /// <summary>
    /// The defence to use for a defender whose dodges are <paramref name="speed"/> (a share) faster: the fastest copy up to that which still evades
    /// the blow it answers, or the technique as it came, also for a block. A pure read, any thread.
    /// </summary>
    public int Faster(World world, in DefenceChoiceAsk ask, float speed)
    {
        if (ask.Technique < 0 || !_copies.TryGetValue(ask.Technique, out var copies)) return ask.Technique;

        float left = TicksToBlow(world, ask);
        float ticks = ClipSeconds(world, ask) / world.TickSeconds is var t && t > 0 ? (float)t : 0;
        int percent = (int)MathF.Round(speed * 100);
        foreach (var (share, copy) in copies)
            if (share <= percent && Evades(ticks / MathF.Max(_combat.Techniques[copy].AnimSpeedMult, 0.1f), left)) return copy;

        return ask.Technique;
    }

    /// <summary>
    /// Whether a dodge of <paramref name="ticks"/> begun now still evades a blow that lands in <paramref name="left"/> ticks.
    /// </summary>
    public static bool Evades(float ticks, float left) => EvadesTo * ticks >= left + Margin;

    /// <summary>
    /// The ticks until the blow lands.
    /// </summary>
    float TicksToBlow(World world, in DefenceChoiceAsk ask)
    {
        var swing = _combat.StateOf(ask.Attacker);
        return swing.AttackTech < 0 ? 0
            : swing.AttackStart + _combat.Techniques[swing.AttackTech].StrikeProgress(ask.Blow) * swing.AttackTicks - world.Tick;
    }

    /// <summary>
    /// The length of the dodge's clip on the defender's body at speed 1; the game takes a second for one it does not know.
    /// </summary>
    static float ClipSeconds(World world, in DefenceChoiceAsk ask)
    {
        if (world.SystemOf<AnimationSystem>() is not { } animations || world.SystemOf<CombatSystem>() is not { } combat
            || !world.Characters.TryResolveNext(ask.Defender, out int slot) || world.Characters.Cold(slot) is not { } cold)
            return 1;

        return animations.Lengths.ForPerson(cold.Appearance).Of(combat.Techniques[ask.Technique].AnimName) is > 0 and var seconds ? seconds : 1;
    }

    /// <summary>
    /// The percents there are copies for.
    /// </summary>
    static IEnumerable<int> Percents() => Enumerable.Range(0, (Most - Least) / Step + 1).Select(k => Least + k * Step);

    /// <summary>
    /// The id of a dodge's copy.
    /// </summary>
    public static string IdOf(string dodge, int percent) => string.Create(CultureInfo.InvariantCulture, $"cre-dodge{percent}-{dodge}");
}
