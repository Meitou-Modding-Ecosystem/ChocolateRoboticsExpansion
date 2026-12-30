using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using static ChocolateRoboticsExpansion.CrabArmour;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The Hatamoto armour (docs/armour-models.md): steel plate over quilted padding, with a bronze masked helm. The default powered armour: the
/// research that unlocks the power armour bench (Pre-Collapse Armor Patterns) also unlocks it there, with no research of its own.
/// The cuirass is an exoskeleton (<see cref="ExoskeletonSystem"/>).
/// </summary>
public static class HatamotoArmour
{
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\hatamoto\cre_hatamoto_";

    static readonly Piece[] Pieces =
    [
        new(4089, 4088, ModText.Mark("Hatamoto Cuirass"), "cuirass", 5, (4, 6), -12.6f, 2.2f,
            ModText.Mark("A grey steel breastplate with twin vents below the collar and broad plates over the shoulders, worn over a quilted brown coat"
            + " and tied at the waist with a cloth sash.")),
        new(4091, 4090, ModText.Mark("Hatamoto Helm"), "helmet", 3, (3, 3), -19.4f, 2,
            ModText.Mark("A riveted steel helm with a bronze face mask, a narrow slit to see through and two long horns swept back from the brow.")),
        new(4093, 4092, ModText.Mark("Hatamoto Greaves"), "greaves", 6, (4, 5), -7.5f, 2.35f,
            ModText.Mark("Quilted breeches under riveted steel thigh plates and shin guards, with copper springs braced across each knee."),
            Hide: HiddenBodies.Hips, HideBody: HiddenBodies.LegRegions),
        new(4095, 4094, ModText.Mark("Hatamoto Boots"), "boots", 9, (4, 2), -3, 1.6f,
            ModText.Mark("Heavy boots with steel toe caps and riveted straps at the ankle, on thick treaded soles."), Hide: 0),
    ];

    /// <summary>
    /// The record ids of the cuirass, the helm, the greaves and the boots.
    /// </summary>
    public static readonly string CuirassId = RoboticsData.IdOf(4089), HelmId = RoboticsData.IdOf(4091), GreavesId = RoboticsData.IdOf(4093),
        BootsId = RoboticsData.IdOf(4095);

    /// <summary>
    /// Adds the pieces and their materials to <paramref name="file"/>, the pieces to the power armour bench and to what its research unlocks.
    /// After <see cref="PowerArmourBench.AddTo"/>.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        foreach (var piece in Pieces) Add(file, piece, Assets);

        var ids = Pieces.Select(p => RoboticsData.IdOf(p.Number)).ToList();
        PowerArmourBench.Makes(file, "armour crafts", ids);
        var research = file.Records.First(r => r.StringId == PowerArmourBench.ResearchId);
        if (!research.References.TryGetValue("enable armour", out var armour)) research.References["enable armour"] = armour = [];
        foreach (string id in ids) armour.Add(new FcsReference(id, 0, 0, 0));
    }
}
