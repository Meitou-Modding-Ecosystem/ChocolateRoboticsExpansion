using System.Globalization;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's order to take a chip out of a limb of <paramref name="Characters"/> at workbench <paramref name="Site"/>.
/// </summary>
public sealed record TakeChipsCommand(IReadOnlyList<CharacterId> Characters, string Site) : SimCommand;

/// <summary>
/// A chip in a limb: whose inventory the limb is fitted or carried beside, the limb, the chip's code and the line that names it.
/// </summary>
public sealed record InstalledChip(CharacterId Owner, ItemInstance Limb, string Code, string Line);

/// <summary>
/// The limb workbench (docs/limb-workbench.md): its records, its right-click row, and the system that asks which chip comes out and rolls whether it
/// survives.
/// </summary>
public sealed class LimbWorkbench(LimbChoice choice, ItemFactory items) : ITickSystem
{
    /// <summary>
    /// The record number of its research.
    /// </summary>
    const int Research = 4033;

    /// <summary>
    /// The random stream of the skill check.
    /// </summary>
    const RngPurpose Purpose = (RngPurpose)8143;

    /// <summary>
    /// The building's record id.
    /// </summary>
    public static readonly string Id = RoboticsData.IdOf(4032);

    /// <summary>
    /// What it is built of: the item and how many.
    /// </summary>
    static readonly (string Item, int Count)[] Construction =
        [("42159-gamedata.base", 6), ("42164-gamedata.base", 3), ("580-gamedata.base", 2)]; // Iron Plates, Electrical Components, Building Material

    /// <summary>
    /// Adds the bench and the research that unlocks it to <paramref name="file"/>. It looks like the game's limb bench; without that one in
    /// <paramref name="game"/> there is nothing to add.
    /// </summary>
    internal static void AddTo(FcsFile file, GameDatabase game)
    {
        var model = game.OfType(FcsRecordType.Building).Where(b => b.GetReferences("functionality").Any(f => f.TargetStringId == ChipData.Benches[0]))
            .OrderBy(b => b.StringId, StringComparer.Ordinal).FirstOrDefault();
        if (model?.GetReferences("parts") is not { Count: > 0 } parts) return;

        var bench = BuildingData.New(Id, "Limb Workbench", "", Construction);
        bench.References["parts"] = [.. parts.Select(p => new FcsReference(p.TargetStringId, p.Values.Value0, p.Values.Value1, p.Values.Value2))];
        bench.Strings["building category"] = "INTERIOR";
        bench.Strings["Description"] = "Takes upgrade chips out of robotic limbs, fitted or carried. The better the Robotics skill, the less often a chip"
            + " breaks. Select someone and right-click it.";
        bench.Bools["is interior furniture"] = bench.Bools["is exterior furniture"] = true;
        file.Records.Add(bench);

        file.Records.Add(BuildingData.NewResearch(Research, "Limb Workbench", "Crafting", "A bench for taking upgrade chips out of robotic limbs.",
            level: 4, time: 10, books: 3, after: ChipData.SkeletonArms, unlocks: Id));
    }

    /// <summary>
    /// Adds the right-click row.
    /// </summary>
    public static void AddRow(ModContext c) => c.AddUi(new Rows());

    /// <summary>
    /// The chance that a chip breaks: 60% without skill, 1% less for each point, never under 2%.
    /// </summary>
    public static float BreakChance(float skill) => Math.Clamp(60 - skill, 2, 60) / 100;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
            if (command is TakeChipsCommand take) Ask(world, take);
    }

    /// <summary>
    /// Opens the window with the chips of the selected characters at the bench, or says why there is none.
    /// </summary>
    void Ask(World world, TakeChipsCommand take)
    {
        var near = Near(world, take);
        if (near.Count == 0)
        {
            world.Post("Too far from the workbench");
            return;
        }

        var chips = Installed(near);
        if (chips.Count == 0)
        {
            world.Post("Nobody selected has a limb with a chip in it");
            return;
        }

        string risk = (BreakChance(Skill(near)) * 100).ToString("0", CultureInfo.InvariantCulture);
        choice.Ask($"Take out which chip? ({risk}% risk of breaking it)", [.. chips.Select(c => c.Line)], (w, row) => TakeOut(w, take, chips[row]));
    }

    /// <summary>
    /// Takes the chosen chip out, whole or broken, and asks again while there are more.
    /// </summary>
    void TakeOut(World world, TakeChipsCommand take, InstalledChip chip)
    {
        // Limb, chip or people may be gone since the window opened.
        var near = Near(world, take);
        string name = LimbChips.NameOf(chip.Code);
        if (near.Find(n => n.Id == chip.Owner).Cold is not { } owner || !Installed(near).Exists(c => c.Limb == chip.Limb && c.Code == chip.Code)
            || MakeChip(chip.Code) is not { } loose)
        {
            world.Post($"The {name} chip can no longer be taken out");
            return;
        }

        bool broken = Rng.Float(Rng.Hash(world.Seed, Rng.Key(chip.Owner), Purpose, (ulong)world.Tick)) < BreakChance(Skill(near));
        if (!broken && !owner.Inventory!.Add(loose))
        {
            world.Post($"{owner.Name} has no room for the {name} chip");
            return;
        }

        LimbChips.Remove(chip.Limb, chip.Code);
        world.Post(broken ? $"The {name} chip broke" : $"{name} chip taken out of {chip.Limb.ShownName()}");
        if (Installed(near).Count > 0) Ask(world, take);
    }

    /// <summary>
    /// The chip as an item again, a Skill Chip with its skill.
    /// </summary>
    ItemInstance? MakeChip(string code)
    {
        string? record = LimbChips.IsSkill(code) ? ChipData.SkillChip
            : ChipData.Plain.Where(c => c.Code == code).Select(c => RoboticsData.IdOf(c.Number)).FirstOrDefault();
        var chip = items.Create(record);
        if (chip is not null && LimbChips.IsSkill(code)) chip.SetTag(RoboticsMod.Id, code);
        return chip;
    }

    /// <summary>
    /// Those of the ordered characters that may work at the bench: the owner's, as near as the furnace needs them.
    /// </summary>
    static List<(CharacterId Id, CharacterCold Cold)> Near(World world, TakeChipsCommand take)
    {
        var near = new List<(CharacterId, CharacterCold)>();
        if (world.Buildings.Find(take.Site) is not { Complete: true, Destroyed: false } site) return near;

        foreach (var who in take.Characters)
        {
            if (world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { IsPlayer: true, Inventory: not null } cold
                && cold.Faction == site.Owner && PowerCoreFurnace.InReach(world.Characters.Next[slot].Position, site.Position))
                near.Add((who, cold));
        }

        return near;
    }

    /// <summary>
    /// The best Robotics skill among them, after injuries and hunger.
    /// </summary>
    static float Skill(List<(CharacterId Id, CharacterCold Cold)> people) => people.Max(p =>
        p.Cold is { Stats: { } stats, Medical: { } body } ? stats[StatsEnumerated.Robotics] * body.StatMultiplier(StatsEnumerated.Robotics) : 0);

    /// <summary>
    /// The chips in the limbs these people wear and carry, as many as the window lists.
    /// </summary>
    static List<InstalledChip> Installed(List<(CharacterId Id, CharacterCold Cold)> people) =>
    [
        .. (from person in people
            from limb in ChipInstall.Limbs(person.Cold.Medical, person.Cold.Inventory!)
            where LimbChips.IsLimb(limb.Limb)
            from code in LimbChips.Of(limb.Limb)
            let whose = people.Count > 1 ? person.Cold.Name + ", " : ""
            select new InstalledChip(person.Id, limb.Limb, code, $"{LimbChips.NameOf(code)}: {whose}{limb.Where}, {limb.Limb.ShownName()}"))
            .Take(LimbChoice.MostRows),
    ];

    /// <summary>
    /// The right-click row on the bench.
    /// </summary>
    sealed class Rows : IUiExtension
    {
        public string Id => RoboticsMod.Id + ".workbench";

        public void Register(UiRegistration registration) => registration.AddMenuVerbs(menu =>
            menu.Target is { Kind: UiMenuTargetKind.Building or UiMenuTargetKind.Furniture, Id: { } site } && menu.Target.Record == LimbWorkbench.Id
                ? [new UiMenuVerb("Take Chips Out", () => menu.Enqueue(new TakeChipsCommand(menu.Selected, site) { Tick = menu.Tick }))]
                : []);
    }
}
