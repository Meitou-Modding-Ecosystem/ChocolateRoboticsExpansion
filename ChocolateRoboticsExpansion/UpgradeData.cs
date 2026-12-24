using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Economy;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The mod's own data on top of the catalogue's records (docs/exoskeletons.md): the slots of the eye, hands and boots, and the power core with
/// where it is found and sold.
/// </summary>
public static class UpgradeData
{
    /// <summary>
    /// The power core's record number; the mod's own records are 4000 to 4999.
    /// </summary>
    public const int PowerCore = 4000;

    /// <summary>
    /// The record number of the power core's material.
    /// </summary>
    const int PowerCoreMaterial = 4001;

    /// <summary>
    /// What a full power core costs before a shop's markup, in cats.
    /// </summary>
    public const int PowerCorePrice = 8000;

    /// <summary>
    /// The charge of a full power core.
    /// </summary>
    public const float FullCharge = 100;

    /// <summary>
    /// Vanilla Robotics Expansion's data file, whose record numbers the <c>vre</c> package keeps.
    /// </summary>
    const string VreFile = "Vanilla_robotics_expansion.mod";

    /// <summary>
    /// The folder of the power core's model, as a record names it.
    /// </summary>
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\core\";

    /// <summary>
    /// The <c>vre</c> items that leave the belt, by record number, and the FCS <c>slot</c> each takes: the Robotic eye, the Exohands, the Exoboots.
    /// </summary>
    public static readonly IReadOnlyList<(int Item, int Slot)> Slots =
    [
        (25, EquipmentSlots.Neck), (15, EquipmentSlots.Hands), (24, EquipmentSlots.Hands), (13, EquipmentSlots.Boots), (16, EquipmentSlots.Boots),
    ];

    /// <summary>
    /// The vendor lists that hold power cores and the weight in each: the old tech ruins' containers, then the mechanical and robotics shops.
    /// </summary>
    public static readonly IReadOnlyList<(string List, int Weight)> Stock =
    [
        ("48675-rebirth.mod", 16),       // ancient lab
        ("51378-rebirth.mod", 16),       // ancient lab ruins
        ("49936-rebirth.mod", 2),        // library loot
        ("49375-rebirth.mod", 8),        // hi-tech junk
        ("62771-rebirth.mod", 3),        // ancient outpost
        ("48699-rebirth.mod", 5),        // abandoned house junk (hi-tech zone)
        ("49941-rebirth.mod", 10),       // lost armoury debris
        ("1502-gamedata.base", 12),      // construction goods (mechanical shops)
        ("95829-__december17.mod", 40),  // robotics limb vendor (best)
        ("95772-rebirth.mod", 75),       // robot limbs mid
    ];

    /// <summary>
    /// The string ids a <c>vre</c> item can have: the package's own, and the original mod's.
    /// </summary>
    public static string[] IdsOf(int item) => [RoboticsData.IdOf(item), $"{item}-{VreFile}"];

    /// <summary>
    /// Adds the mod's own data to <paramref name="file"/>, the catalogue's records over the loaded <paramref name="game"/>. Power cores are always
    /// a record, so saves that hold them load, but are found and sold only with <paramref name="powerCores"/>.
    /// </summary>
    public static void AddTo(FcsFile file, GameDatabase game, bool powerCores)
    {
        foreach (var (item, slot) in Slots)
            foreach (string id in IdsOf(item))
                if (Change(file, game, id) is { } record) record.Ints["slot"] = slot;

        float priceMult = PriceConstants.FromDatabase(game).TradePriceMult;
        AddPowerCore(file, priceMult);
        ChipData.AddTo(file, game, priceMult);
        SurgicalTable.AddTo(file);
        TentacleArm.AddTo(file);
        PowerArmourBench.AddTo(file, game);
        HatamotoArmour.AddTo(file, game);
        ChosenPlateArmour.AddTo(file, game);
        RedeemerArmour.AddTo(file, game);
        CrabArmour.AddTo(file, game);
        SpikeArmour.AddTo(file, game);
        RocketArmour.AddTo(file, game);
        FastDodges.AddTo(file, game);
        Placements.AddTo(file, game);
        PowerCoreFurnace.AddTo(file, powerCores);
        if (powerCores)
        {
            foreach (var (list, weight) in Stock)
            {
                if (Change(file, game, list) is not { } record) continue;
                if (!record.References.TryGetValue("items", out var items)) record.References["items"] = items = [];
                items.Add(new FcsReference(RoboticsData.IdOf(PowerCore), weight, 0, 0));
            }
        }

        for (int k = 0; k < file.Records.Count; k++) file.Records[k].Id = k + 1;
        file.NextId = file.Records.Count + 1;
    }

    /// <summary>
    /// The power core and its material. The game prices a plain item at its <c>value</c> x <paramref name="priceMult"/> (0.6 in the base game), so
    /// the value is set for the price to come out at <see cref="PowerCorePrice"/>.
    /// </summary>
    static void AddPowerCore(FcsFile file, float priceMult)
    {
        var material = New(PowerCoreMaterial, FcsRecordType.MaterialSpecsClothing, "Exosuit Power Core");
        material.Filenames["texture map"] = Assets + "cre_core_power_core.dds";
        material.Filenames["normal map"] = Assets + "cre_core_power_core_N.dds";
        material.Floats["specular mult"] = 1;
        material.Ints["material type"] = 0;
        file.Records.Add(material);

        var core = New(PowerCore, FcsRecordType.Item, ModText.Get("Exosuit Power Core"));
        core.Strings["description"] = ModText.Get("An old-world power cell that still holds a charge. Worn exoskeletons and some limb chips draw on the cores their"
            + " wearer carries. Once it is empty it is dead weight until a Power Core Furnace charges it.");
        core.Filenames["mesh"] = core.Filenames["ground mesh"] = Assets + "cre_core_power_core.mesh";
        core.Filenames["physics file"] = @".\data\items\meshes\Item_Generic.xml";
        core.Filenames["icon"] = @".\mods\ChocolateRoboticsExpansion\items\icons\cre_core_power_core.png";
        core.Bools["auto icon image"] = false;
        core.Bools["artifact"] = false;
        core.Bools["food crop"] = false;
        core.Bools["has collision"] = true;
        core.Bools["trade item"] = false;
        core.Floats["charges"] = FullCharge;
        core.Floats["quality"] = 1;
        core.Floats["weight kg"] = 4;
        core.Ints["inventory footprint width"] = 2;
        core.Ints["inventory footprint height"] = 3;
        core.Ints["inventory sound"] = 14;
        core.Ints["item function"] = 0;
        core.Ints["slot"] = 7; // none
        core.Ints["stackable"] = 1;
        core.Ints["value"] = ValueFor(PowerCorePrice, priceMult);
        core.References["material"] = [new FcsReference(RoboticsData.IdOf(PowerCoreMaterial), 0, 0, 0)];
        file.Records.Add(core);
    }

    /// <summary>
    /// The <c>value</c> that makes a plain item cost <paramref name="price"/> under the game's factor <paramref name="priceMult"/>.
    /// </summary>
    internal static int ValueFor(int price, float priceMult) => (int)MathF.Ceiling(price / (priceMult > 0 ? priceMult : 1));

    /// <summary>
    /// A new record of the mod.
    /// </summary>
    internal static FcsRecord New(int number, FcsRecordType type, string name) =>
        new() { StringId = RoboticsData.IdOf(number), Flags = 0x10, RecordType = type, Name = name };

    /// <summary>
    /// The record of <paramref name="file"/> that adds or changes <paramref name="id"/>, made for a loaded record the file does not touch yet;
    /// null when there is no such record.
    /// </summary>
    internal static FcsRecord? Change(FcsFile file, GameDatabase game, string id)
    {
        if (file.Records.Find(r => r.StringId == id) is { } present) return present;
        if (game.Find(id) is not { } loaded) return null;

        var record = new FcsRecord { StringId = id, Name = loaded.Name, Flags = 0x11, RecordType = loaded.Type };
        file.Records.Add(record);
        return record;
    }
}
