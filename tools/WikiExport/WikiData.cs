using ChocolateRoboticsExpansion;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace WikiExport;

/// <summary>
/// The mod's records as the Kenshi Wiki shows them: what <see cref="RoboticsMod.EditData"/> makes over the base game alone, every package as ours.
/// </summary>
public static class WikiData
{
    /// <summary>
    /// The base game's data files, in load order.
    /// </summary>
    public static readonly string[] BaseFiles = ["gamedata.base", "Newwworld.mod", "Dialogue.mod", "rebirth.mod"];

    /// <summary>
    /// The base game from the data files in <paramref name="dataFolder"/> (the game's <c>data</c> folder).
    /// </summary>
    public static GameDatabase LoadBase(string dataFolder)
    {
        var game = new GameDatabase();
        foreach (string name in BaseFiles) game.Apply(FcsReader.ReadFile(Path.Combine(dataFolder, name)), name);
        return game;
    }

    /// <summary>
    /// The records over <paramref name="game"/>. The faster copies of every dodge (<see cref="FastDodges"/>) are left out: they are disabled
    /// stand-ins nobody picks by themselves. The race part maps (<see cref="HiddenBodies"/>) are left out too: they only point at our maps.
    /// </summary>
    public static FcsFile Build(GameDatabase game)
    {
        var (file, _) = RoboticsData.Build(game, RoboticsMod.Catalogue(), _ => true);
        UpgradeData.AddTo(file, game);
        file.Records.RemoveAll(IsDodgeCopy);
        for (int k = 0; k < file.Records.Count; k++) file.Records[k].Id = k + 1;
        file.NextId = file.Records.Count + 1;
        return file;
    }

    /// <summary>
    /// Whether <paramref name="record"/> is one of <see cref="FastDodges"/>' copies.
    /// </summary>
    public static bool IsDodgeCopy(FcsRecord record) =>
        record.RecordType == FcsRecordType.CombatTechnique && record.StringId.StartsWith("cre-dodge", StringComparison.Ordinal);
}
