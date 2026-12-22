using Meitou.Data;
using Meitou.Data.Fcs;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// Where the packages' items turn up beyond what their sources say (docs/catalogue.md "Placements"): shops for items no shop sold, and a small
/// chance of a metal limb on hive soldiers, Tech Hunters and mercenaries. Another installed mod's copy of an item is placed like ours.
/// </summary>
public static class Placements
{
    /// <summary>
    /// The robotics shops' vendor lists: the best ones' and the middling ones'.
    /// </summary>
    public const string BestShops = "95829-__december17.mod", MidShops = "95772-rebirth.mod";

    /// <summary>
    /// What the shops sell more: the package item, the vendor list, the list in it, the weight. The Thief's Arm and Steady Arm weigh what the
    /// game's own for the other side do there.
    /// </summary>
    public static readonly IReadOnlyList<(int Item, string Shop, string List, int Weight)> Stock =
    [
        (2008, BestShops, "robotics", 100), (2009, BestShops, "robotics", 100), (2008, MidShops, "robotics", 50), (2009, MidShops, "robotics", 50),
        (24, BestShops, "clothing", 100), (25, BestShops, "clothing", 100),
    ];

    /// <summary>
    /// The game's stumps, by limb: the left arm, the right arm, the left leg, the right leg. With a level below 0 one stands for the natural limb.
    /// </summary>
    public static readonly IReadOnlyList<string> Natural = ["95510-Newwworld.mod", "95513-Newwworld.mod", "95515-Newwworld.mod", "95514-Newwworld.mod"];

    /// <summary>
    /// A group of people who may have metal limbs: their CHARACTER records, the percent of each limb, the limbs' quality, and the limbs by place
    /// (as <see cref="Natural"/>), each as likely as the others.
    /// </summary>
    public sealed record Group(string[] People, int Percent, int Level, string[][] Limbs);

    /// <summary>
    /// The groups. The hive limbs are shaped for hivers, so only squads of hivers get them.
    /// </summary>
    public static readonly IReadOnlyList<Group> Groups =
    [
        new([
                "42196-rebirth.mod", // Soldier Drone
                "96333-Dialogue.mod", // Royal Soldier Drone
                "62190-rebirth.mod", // Droneguard
                "62764-rebirth.mod", // Elite Droneguard
                "62784-rebirth.mod", // Armoury Droneguard
            ], 3, 40, [Ours(1001, 1002, 1008, 1010, 1014), Ours(1000, 1003, 1009, 1011, 1015), Ours(1004, 1006, 1012, 1016, 21), Ours(1005, 1007, 1013, 1017, 22)]),
        new([
                "50387-rebirth.mod", // Tech Hunter
                "98560-rebirth.mod", // Tech Hunter Guard
                "1534421-rebirth.mod", // Tech Hunter Gate Guard
                "55227-Dialogue.mod", // Tech Hunter Ruins
                "1227-gamedata.base", // Mercenary
                "1292-gamedata.base", // Mercenary Heavy
                "1289-gamedata.base", // Mercenary Captain
                "46995-rebirth.mod", // Human Mercenary
                "50926-rebirth.mod", // Empire Mercenary
            ], 2, 50,
            [
                ["96186-Newwworld.mod", "96022-Newwworld.mod", .. Ours(18)], ["96187-Newwworld.mod", "96024-Newwworld.mod", .. Ours(17)],
                ["96188-Newwworld.mod", .. Ours(12)], ["96189-Newwworld.mod", .. Ours(11)],
            ]),
    ];

    /// <summary>
    /// The package records' ids.
    /// </summary>
    static string[] Ours(params int[] numbers) => [.. numbers.Select(RoboticsData.IdOf)];

    /// <summary>
    /// Adds the placements to <paramref name="file"/>, which holds the catalogue's records over the loaded <paramref name="game"/>. A shop that
    /// sells the item already is left alone, and so is a character another mod gave limbs of its own.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        var copies = RoboticsMod.Catalogue().SelectMany(p => p.Records).ToDictionary(r => RoboticsData.IdOf(r.Id), r => r.Match, StringComparer.Ordinal);
        var added = file.Records.Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);

        // The record a placement names: itself, or the copy the catalogue took from another mod.
        string? Present(string id) => added.Contains(id) || game.Find(id) is not null ? id
            : copies.TryGetValue(id, out var match) ? match.Find(m => game.Find(m) is not null) : null;

        foreach (var (item, shop, list, weight) in Stock)
        {
            if (Present(RoboticsData.IdOf(item)) is not { } id || References(file, game, shop, list) is not { } sold || Holds(game, shop, list, id)
                || sold.Exists(r => r.TargetStringId == id))
                continue;

            sold.Add(new FcsReference(id, weight, 0, 0));
        }

        foreach (var group in Groups)
        {
            foreach (string person in group.People)
            {
                if (game.Find(person) is not { } record || record.ReferenceCount("robot limbs") > 0
                    || References(file, game, person, "robot limbs") is not { Count: 0 } limbs)
                    continue;

                for (int place = 0; place < Natural.Count; place++)
                {
                    string[] metal = [.. group.Limbs[place].Select(Present).OfType<string>()];
                    if (metal.Length == 0 || game.Find(Natural[place]) is null) continue; // without the natural limb everyone would have metal

                    limbs.Add(new FcsReference(Natural[place], -1, (100 - group.Percent) * metal.Length, 0));
                    foreach (string limb in metal) limbs.Add(new FcsReference(limb, group.Level, group.Percent, 0));
                }
            }
        }
    }

    /// <summary>
    /// The references <paramref name="file"/> adds to <paramref name="list"/> of the record <paramref name="id"/>; null without such a record.
    /// </summary>
    static List<FcsReference>? References(FcsFile file, GameDatabase game, string id, string list)
    {
        if (UpgradeData.Change(file, game, id) is not { } record) return null;
        if (!record.References.TryGetValue(list, out var refs)) record.References[list] = refs = [];
        return refs;
    }

    /// <summary>
    /// Whether the loaded record <paramref name="holder"/> names <paramref name="id"/> in <paramref name="list"/>.
    /// </summary>
    static bool Holds(GameDatabase game, string holder, string list, string id) =>
        game.Find(holder) is { } record && record.GetReferences(list).Any(r => r.TargetStringId == id);
}
