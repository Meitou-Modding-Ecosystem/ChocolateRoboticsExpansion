using GutenStructure.Localisation;
using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Production;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's click on a furnace: the first of <paramref name="Characters"/> that can puts a core in, or takes the one in it out.
/// </summary>
public sealed record MoveCoreCommand(IReadOnlyList<CharacterId> Characters, string Site, bool In) : SimCommand;

/// <summary>
/// A finished furnace as the interface shows it: the charge of the core in it (0 to 1, null without one), whether it burns, and the faction that owns
/// it.
/// </summary>
public sealed record FurnaceView(string Site, Vector3 Position, Quaternion Rotation, float? Charge, bool Burning, int Owner = -1);

/// <summary>
/// Every finished furnace of a world, published with each snapshot.
/// </summary>
public sealed record FurnaceViews(IReadOnlyList<FurnaceView> All);

/// <summary>
/// The power core furnace (docs/power-core-furnace.md): its records, and the system that charges the core it holds from the fuel in it. To the game
/// it is a fuel generator that gives no power, so workers fill it, and the engine burns nothing in it. The core lies in the building's own storage,
/// which the game saves. One per world.
/// </summary>
public sealed class PowerCoreFurnace : ISnapshotSource
{
    /// <summary>
    /// The record numbers of its building, part, material, research and functionality.
    /// </summary>
    const int Building = 4024, Part = 4025, Material = 4026, Research = 4027, Functionality = 4028;

    /// <summary>
    /// The record numbers of the power core as a building, which the frame draws on a furnace: the building, its part and its material.
    /// </summary>
    const int Shown = 4029, ShownPart = 4030, ShownMaterial = 4031;

    /// <summary>
    /// The game hours it takes to charge an empty core.
    /// </summary>
    public const double HoursToFull = 8;

    /// <summary>
    /// The fuel that charging an empty core burns.
    /// </summary>
    public const int FuelPerCore = 2;

    /// <summary>
    /// The fuel it holds, as much as the game's generators.
    /// </summary>
    public const int FuelCapacity = 10;

    /// <summary>
    /// The ticks between two looks at the furnaces.
    /// </summary>
    public const int Interval = 60;

    /// <summary>
    /// The folders of the two models, as a record names them.
    /// </summary>
    const string Assets = @".\mods\ChocolateRoboticsExpansion\items\furnace\cre_power_core_furnace",
        CoreAssets = @".\mods\ChocolateRoboticsExpansion\items\core\cre_core_power_core";

    /// <summary>
    /// The game's records it refers to: Fuel, and the research Fuel Generator Theory.
    /// </summary>
    const string Fuel = "1514-gamedata.base", GeneratorTheory = "42175-rebirth.mod";

    /// <summary>
    /// The building's record id.
    /// </summary>
    public static readonly string Id = RoboticsData.IdOf(Building);

    /// <summary>
    /// The record of the power core as the frame draws it.
    /// </summary>
    public static readonly string ShownCore = RoboticsData.IdOf(Shown);

    /// <summary>
    /// The power core's record.
    /// </summary>
    static readonly string Core = RoboticsData.IdOf(UpgradeData.PowerCore);

    /// <summary>
    /// What it is built of: the item and how many.
    /// </summary>
    static readonly (string Item, int Count)[] Construction =
        [("42159-gamedata.base", 6), ("42158-gamedata.base", 3), ("42164-gamedata.base", 4)]; // Iron Plates, Copper, Electrical Components

    /// <summary>
    /// Adds the furnace to <paramref name="file"/>, and the research that unlocks it unless power cores are off.
    /// </summary>
    internal static void AddTo(FcsFile file, bool powerCores)
    {
        var burns = UpgradeData.New(Functionality, FcsRecordType.BuildingFunctionality, "Power Core Furnace");
        burns.Ints["function"] = 5; // a generator; without a power output it only keeps fuel
        burns.Ints["max operators"] = 0;
        burns.Floats["production mult"] = burns.Floats["hunger rate"] = 1;
        burns.Floats["use range"] = 20;
        burns.References["consumes"] = [new FcsReference(Fuel, FuelCapacity, 100, 0)];
        file.Records.Add(burns);

        string part = BuildingData.AddPart(file, "Power Core Furnace", Part, Material, Assets);
        var furnace = BuildingData.New(Id, ModText.Get("Power Core Furnace"), part, Construction);
        furnace.Strings["building category"] = "POWER";
        furnace.Strings["Description"] = ModText.Get("Burns fuel to charge a power core. An empty core takes 8 hours and 2 fuel, a partly drained one less. Right-click it to"
            + " put a core in or take it out.");
        furnace.Ints["build materials"] = 13;
        furnace.Ints["select sound"] = 4;
        furnace.Floats["building height"] = 16;
        furnace.Bools["is interior furniture"] = furnace.Bools["is exterior furniture"] = true;
        furnace.Bools["has inventory"] = true;
        furnace.Ints["storage size width"] = 2; // one power core
        furnace.Ints["storage size height"] = 3;
        furnace.References["functionality"] = [new FcsReference(burns.StringId, 0, 0, 0)];
        file.Records.Add(furnace);

        string corePart = BuildingData.AddPart(file, "Power core on a furnace", ShownPart, ShownMaterial, CoreAssets);
        var look = file.Records[^2];
        look.Filenames["texture map"] = CoreAssets + ".dds";
        look.Filenames["normal map"] = CoreAssets + "_N.dds";
        look.Filenames.Remove("metalness map");
        file.Records[^1].Filenames.Remove("xml collision");
        file.Records.Add(BuildingData.New(ShownCore, "Power core on a furnace", corePart, []));

        if (powerCores)
        {
            file.Records.Add(BuildingData.NewResearch(Research, ModText.Get("Power Core Furnace"), "Electrics",
                ModText.Get("A furnace that burns fuel to charge empty power cores."), level: 3, time: 8, books: 2, after: GeneratorTheory, unlocks: Id));
        }
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
            if (command is MoveCoreCommand move) Move(world, move);
    }

    public void SlowWorld(World world)
    {
        if (world.Tick % Interval != 0) return;

        double hours = Interval * world.TickSeconds / World.SecondsPerGameHour;
        foreach (var (machine, site) in Furnaces(world))
        {
            if (CoreIn(machine) is not { Charges: < UpgradeData.FullCharge } core) continue;

            int fuel = machine.Inputs[0].Count;
            if (!Charge(machine, core, hours)) continue;
            if (core.Charges >= UpgradeData.FullCharge) Clans.Post(world, site.Owner, ModText.Get("A power core is fully charged"));
            if (machine.Inputs[0].Count != fuel) world.Machines.Touch();
        }
    }

    public object? Publish(World world)
    {
        List<FurnaceView>? views = null;
        foreach (var (machine, site) in Furnaces(world))
        {
            var core = CoreIn(machine);
            (views ??= []).Add(new FurnaceView(site.Id, site.Position, site.Rotation, core is null ? null : core.Charges / UpgradeData.FullCharge,
                core is { Charges: < UpgradeData.FullCharge } && FuelIn(machine) > 0, site.Owner));
        }

        return views is null ? null : new FurnaceViews(views);
    }

    /// <summary>
    /// The finished furnaces with their sites.
    /// </summary>
    static IEnumerable<(Machine Machine, Meitou.Simulation.Construction.BuildSite Site)> Furnaces(World world)
    {
        foreach (var machine in world.Machines.All)
        {
            if (machine.Data.Id == Id && machine.Inputs.Length > 0 && world.Buildings.Find(machine.Site) is { Complete: true, Destroyed: false } site)
                yield return (machine, site);
        }
    }

    /// <summary>
    /// The core in a furnace; null without one.
    /// </summary>
    public static ItemInstance? CoreIn(Machine furnace) => furnace.Storage?.Items.Find(i => i.Record == Core);

    /// <summary>
    /// The fuel in a furnace, the unit it is burning included.
    /// </summary>
    static float FuelIn(Machine furnace) => furnace.Inputs[0].Level + furnace.Inputs[0].Count;

    /// <summary>
    /// Charges <paramref name="core"/> for <paramref name="hours"/> game hours, or until it is full or the fuel is out, and burns the fuel for it;
    /// false when there is none.
    /// </summary>
    public static bool Charge(Machine furnace, ItemInstance core, double hours)
    {
        var fuel = furnace.Inputs[0];
        float share = MathF.Min((float)(hours / HoursToFull), 1 - core.Charges / UpgradeData.FullCharge);
        share = MathF.Min(share, FuelIn(furnace) / FuelPerCore);
        if (share <= 0) return false;

        float burnt = share * FuelPerCore;
        while (fuel.Level < burnt && fuel.Count > 0)
        {
            fuel.Count--;
            fuel.Level += 1;
        }

        fuel.Level = MathF.Max(fuel.Level - burnt, 0);
        core.Charges = MathF.Min(core.Charges + share * UpgradeData.FullCharge, UpgradeData.FullCharge);
        return true;
    }

    /// <summary>
    /// Puts a core in or takes it out, from as far as the game lets the player move items between its own buildings and characters. Only the
    /// sender's faction's furnace, by its own people.
    /// </summary>
    static void Move(World world, MoveCoreCommand move)
    {
        if (world.Machines.Find(move.Site) is not { Storage: { } storage } furnace || furnace.Data.Id != Id
            || world.Buildings.Find(move.Site) is not { Complete: true, Destroyed: false } site)
            return;

        if (!Clans.Owns(world, move, move.Site))
        {
            world.Post(move, ModText.Get("That furnace is not yours"));
            return;
        }

        var near = new List<CharacterCold>();
        foreach (var who in move.Characters)
        {
            if (world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { IsPlayer: true, Inventory: not null } cold
                && cold.Faction == site.Owner && InReach(world.Characters.Next[slot].Position, site.Position))
                near.Add(cold);
        }

        if (near.Count == 0)
        {
            world.Post(move, ModText.Get("Too far from the furnace"));
            return;
        }

        string? refusal = move.In ? PutIn(storage, near) : TakeOut(storage, near);
        if (refusal is not null) world.Post(move, refusal);
        world.Machines.Touch();
    }

    /// <summary>
    /// Whether the game lets the player move an item over this distance: 1000 units along the ground (ItemMoveReach).
    /// </summary>
    internal static bool InReach(Vector3 from, Vector3 to) => Vector2.Distance(new(from.X, from.Z), new(to.X, to.Z)) <= 1000;

    /// <summary>
    /// Puts the emptiest core that <paramref name="carriers"/> carry in the furnace's <paramref name="storage"/>; why not, or null when it went in.
    /// </summary>
    public static string? PutIn(Inventory storage, IReadOnlyList<CharacterCold> carriers)
    {
        if (storage.Items.Count > 0) return ModText.Get("The furnace already holds a power core");

        var (from, core) = carriers.SelectMany(c => c.Inventory!.All().Select(item => (Owner: c.Inventory!, Item: item)))
            .Where(c => c.Item.Record == Core && c.Item.Charges < UpgradeData.FullCharge)
            .OrderBy(c => c.Item.Charges).FirstOrDefault();
        if (core is null) return ModText.Get("Nobody selected carries a power core that needs charging");
        if (!from.Remove(core)) return null;
        if (storage.Add(core)) return null;

        from.Add(core);
        return null;
    }

    /// <summary>
    /// Gives the core in the furnace's <paramref name="storage"/> to the first of <paramref name="takers"/> with room for it; why not, or null when
    /// it was taken.
    /// </summary>
    public static string? TakeOut(Inventory storage, IReadOnlyList<CharacterCold> takers)
    {
        if (storage.Items.Find(i => i.Record == Core) is not { } core || !storage.Remove(core)) return ModText.Get("The furnace holds no power core");
        if (takers.Any(t => t.Inventory!.Add(core))) return null;

        storage.Add(core);
        return ModText.Get("Nobody selected has room for the power core");
    }
}
