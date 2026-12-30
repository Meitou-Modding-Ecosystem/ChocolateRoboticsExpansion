using GutenStructure.Localisation;
using System.Collections.Frozen;
using System.Globalization;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The player's order to customize the limbs of <paramref name="Characters"/> at limb bench <paramref name="Site"/>.
/// </summary>
public sealed record CustomizeLimbsCommand(IReadOnlyList<CharacterId> Characters, string Site) : SimCommand;

/// <summary>
/// Limb customization at the game's limb benches (docs/limb-bench.md): the right-click row, what the window lists, and the chips that go in, come
/// out or change places. A chip that comes out may break.
/// </summary>
public sealed class LimbBench(LimbConsole console, LimbChoice choice, ChipWork work, ItemFactory items) : ITickSystem
{
    /// <summary>
    /// The random stream of the skill check.
    /// </summary>
    const RngPurpose Purpose = (RngPurpose)8143;

    /// <summary>
    /// The last line of a slot's choices.
    /// </summary>
    const string Back = "Back";

    /// <summary>
    /// The building records that are limb benches, whichever mod they are from.
    /// </summary>
    static FrozenSet<string> s_benches = [];

    /// <summary>
    /// Someone at the bench.
    /// </summary>
    readonly record struct Person(CharacterId Id, CharacterCold Cold);

    /// <summary>
    /// A chip at hand: who carries it, the item and its code.
    /// </summary>
    readonly record struct AtHand(Person Carrier, ItemInstance Item, string Code);

    /// <summary>
    /// A slot of a limb at the bench: the order, whose limb, the limb and the chip in the slot, null for an empty one.
    /// </summary>
    readonly record struct Slot(CustomizeLimbsCommand Order, CharacterId Owner, ItemInstance Limb, string? Chip);

    /// <summary>
    /// Learns the limb benches of the loaded <paramref name="game"/>; once, before the first world.
    /// </summary>
    public static void Learn(GameDatabase game) => s_benches = game.OfType(FcsRecordType.Building)
        .Where(b => b.GetReferences("functionality").Any(f => ChipData.Benches.Contains(f.TargetStringId))).Select(b => b.StringId).ToFrozenSet();

    /// <summary>
    /// Whether building <paramref name="record"/> is a limb bench.
    /// </summary>
    public static bool IsBench(string? record) => record is not null && s_benches.Contains(record);

    /// <summary>
    /// Adds the right-click row.
    /// </summary>
    public static void AddRow(ModContext c)
    {
        Learn(c.Data);
        c.AddUi(new Rows());
    }

    /// <summary>
    /// The chance that a chip breaks on its way out: 60% without skill, 1% less for each point, never under 2%.
    /// </summary>
    public static float BreakChance(float skill) => Math.Clamp(60 - skill, 2, 60) / 100;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
            if (command is CustomizeLimbsCommand order) Show(world, order, order.Characters.Count > 0 ? order.Characters[0] : default);
    }

    /// <summary>
    /// Opens the window on the limbs of <paramref name="whose"/>, or of the first one at the bench who has any, on the screen of the seat that gave
    /// the order.
    /// </summary>
    void Show(World world, CustomizeLimbsCommand order, CharacterId whose)
    {
        if (world.Buildings.Find(order.Site) is not null && !Clans.Owns(world, order, order.Site))
        {
            world.Post(order, ModText.Get("That limb bench is not yours"));
            return;
        }

        var near = Near(world, order);
        if (near.Count == 0)
        {
            world.Post(order, ModText.Get("Too far from the limb bench"));
            return;
        }

        var withLimbs = near.FindAll(p => LimbsOf(p).Count > 0);
        if (withLimbs.Count == 0)
        {
            world.Post(order, ModText.Get("Nobody selected wears or carries a robotic limb"));
            return;
        }

        int at = Math.Max(withLimbs.FindIndex(p => p.Id == whose), 0);
        var person = withLimbs[at];
        var limbs = LimbsOf(person);
        var next = withLimbs[(at + 1) % withLimbs.Count].Id;
        _views[order.Seat] = console.Show(order.Seat,
            ModText.Format("Customize Limbs: {1}", person.Cold.Name),
            ModText.Format("Click a slot to put a chip in, take it out or swap it. A chip that comes out has a {1}% risk of breaking.", Risk(near)),
            [.. limbs.Select(l => new LimbConsole.Row(ModText.Format("{1}: {2}", ModText.Get(l.Where), l.Limb.ShownName()),
                [.. Slots(l.Limb).Select(s => s.Busy ? ModText.Get("Installing...") : LimbChips.NameOf(s.Chip!))]))],
            withLimbs.Count > 1,
            (w, row, slot) =>
            {
                var (chip, busy) = Slots(limbs[row].Limb).ElementAtOrDefault(slot);
                if (busy) Show(w, order, person.Id);
                else Choose(w, new Slot(order, person.Id, limbs[row].Limb, chip));
            },
            w => Show(w, order, next));
    }

    /// <summary>
    /// The number of the last view of this window on each seat.
    /// </summary>
    readonly Dictionary<int, long> _views = [];

    /// <summary>
    /// The filled slots of a limb: its chips, then those being installed. Busy: a chip is being installed there.
    /// </summary>
    List<(string? Chip, bool Busy)> Slots(ItemInstance limb)
    {
        var jobs = work.On(limb).ToList();
        return
        [
            .. LimbChips.Of(limb).Select(chip => ((string?)chip, jobs.Exists(j => j.Old == chip))),
            .. jobs.Where(j => j.Old is null).Select(_ => ((string?)null, true)),
        ];
    }

    /// <summary>
    /// Asks what to do with a slot: take its chip out, or which of the chips at hand goes in.
    /// </summary>
    void Choose(World world, Slot slot)
    {
        var near = Near(world, slot.Order);
        if (!Holds(near, slot, out var owner))
        {
            Show(world, slot.Order, slot.Owner);
            return;
        }

        var limbs = LimbsOf(owner);
        var fitting = Chips(near).Where(c => !work.Uses(c.Item) && ChipInstall.Takes(limbs, slot.Limb, c.Code, slot.Chip)).DistinctBy(c => c.Code)
            .OrderByDescending(c => ChipGrades.Of(c.Code)).ToList();
        if (fitting.Count == 0 && slot.Chip is null)
        {
            world.Post(slot.Order, ModText.Get("No chip at hand fits that limb"));
            Show(world, slot.Order, slot.Owner);
            return;
        }

        var lines = new List<string>();
        var deeds = new List<Action<World>>();
        if (slot.Chip is not null)
        {
            lines.Add(ModText.Get("Take it out"));
            deeds.Add(w => Change(w, slot, null));
        }

        foreach (var chip in fitting.Take(LimbChoice.MostRows - 1 - lines.Count))
        {
            lines.Add(slot.Chip is null ? LimbChips.NameOf(chip.Code) : ModText.Format("Swap for {1}", LimbChips.NameOf(chip.Code)));
            deeds.Add(w => Change(w, slot, chip));
        }

        lines.Add(Back);
        deeds.Add(_ => { });
        string title = slot.Chip is null ? ModText.Get("Which chip goes in?") : ModText.Format("{1} ({2}% risk of breaking it)", LimbChips.NameOf(slot.Chip), Risk(near));
        choice.Ask(slot.Order.Seat, Clans.Of(world, slot.Order), title, lines, (w, row) =>
        {
            deeds[row](w);
            Show(w, slot.Order, slot.Owner);
        });
    }

    /// <summary>
    /// Takes the slot's chip out, whole or broken, or has the limb's owner put <paramref name="chip"/> in its place. The limb is never harmed. Nothing
    /// happens when a limb, chip or person has gone, or when the owner has no room for the chip that comes out.
    /// </summary>
    void Change(World world, Slot slot, AtHand? chip)
    {
        string? Refusal(World w) => Holds(Near(w, slot.Order), slot, out var owner) && (chip is not { } wanted
            || (Chips(Near(w, slot.Order)).Exists(c => c.Item == wanted.Item) && ChipInstall.Takes(LimbsOf(owner), slot.Limb, wanted.Code, slot.Chip)))
                ? null : ModText.Get("That chip or limb is no longer at the bench");

        bool Finish(World w)
        {
            var near = Near(w, slot.Order);
            return Holds(near, slot, out var owner) && (slot.Chip is not { } old || TakeOut(w, owner, slot.Limb, old, BreakChance(Skill(near))))
                && (chip is not { } next || ChipInstall.Install(w, next.Carrier.Id, next.Carrier.Cold.Inventory!, next.Item, slot.Limb, next.Code));
        }

        if (chip is { } wanted)
            work.Order(world, new ChipWork.Job(slot.Owner, slot.Limb, wanted.Item, wanted.Code, slot.Chip, Refusal, Finish, Refresh));
        else if (Refusal(world) is { } why)
            world.Post(slot.Order, why);
        else
            Finish(world);

        void Refresh(World w)
        {
            int seat = slot.Order.Seat;
            if (_views.TryGetValue(seat, out long view) && console.OpenFor(seat)?.Number == view) Show(w, slot.Order, slot.Owner);
        }
    }

    /// <summary>
    /// Takes a chip out of a limb, into its owner's inventory or broken; false, with the chip still in, when there is no room for it.
    /// </summary>
    bool TakeOut(World world, Person owner, ItemInstance limb, string code, float risk)
    {
        string name = LimbChips.NameOf(code);
        ulong roll = Rng.Hash(world.Seed, Rng.Key(owner.Id), Purpose, (ulong)world.Tick);
        if (MakeChip(code, roll) is not { } loose)
        {
            Clans.Post(world, owner.Cold.Faction, ModText.Format("The {1} chip cannot be taken out", name));
            return false;
        }

        bool broken = Rng.Float(roll) < risk;
        if (!broken && !owner.Cold.Inventory!.Add(loose))
        {
            Clans.Post(world, owner.Cold.Faction, ModText.Format("{1} has no room for the {2} chip", owner.Cold.Name, name));
            return false;
        }

        LimbChips.Remove(limb, code);
        Clans.Post(world, owner.Cold.Faction, broken
            ? ModText.Format("The {1} chip broke", name)
            : ModText.Format("{1} chip taken out of {2}", name, limb.ShownName()));
        return true;
    }

    /// <summary>
    /// Whether the slot's limb is still with its owner at the bench, the chip still in it or a slot still empty.
    /// </summary>
    static bool Holds(List<Person> near, Slot slot, out Person owner)
    {
        owner = near.Find(p => p.Id == slot.Owner);
        if (owner.Cold is null || !LimbsOf(owner).Exists(l => l.Limb == slot.Limb)) return false;

        string[] chips = LimbChips.Of(slot.Limb);
        return slot.Chip is { } chip ? chips.Contains(chip) : chips.Length < LimbChips.PerLimb;
    }

    /// <summary>
    /// The chip as an item again, with its grade, a Skill Chip with its skill.
    /// </summary>
    ItemInstance? MakeChip(string code, ulong serial)
    {
        var chip = items.Create(ChipData.RecordOf(code));
        if (chip is not null) LimbChips.Become(chip, code, serial);
        return chip;
    }

    /// <summary>
    /// Those of the ordered characters that may work at the bench: the owner's, as near as the furnace needs them. None at a bench of another
    /// faction than the sender's.
    /// </summary>
    static List<Person> Near(World world, CustomizeLimbsCommand order)
    {
        var near = new List<Person>();
        if (world.Buildings.Find(order.Site) is not { Complete: true, Destroyed: false } site || !IsBench(site.Record)
            || !Clans.Owns(world, order, order.Site))
            return near;

        foreach (var who in order.Characters)
        {
            if (world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { IsPlayer: true, Inventory: not null } cold
                && cold.Faction == site.Owner && PowerCoreFurnace.InReach(world.Characters.Next[slot].Position, site.Position))
                near.Add(new Person(who, cold));
        }

        return near;
    }

    /// <summary>
    /// The risk in percent, as the windows show it.
    /// </summary>
    static string Risk(List<Person> near) => (BreakChance(Skill(near)) * 100).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>
    /// The best Robotics skill among them, after injuries and hunger.
    /// </summary>
    static float Skill(List<Person> people) => people.Max(p =>
        p.Cold is { Stats: { } stats, Medical: { } body } ? stats[StatsEnumerated.Robotics] * body.StatMultiplier(StatsEnumerated.Robotics) : 0);

    /// <summary>
    /// The robotic limbs someone wears, then those carried, as many as the window lists.
    /// </summary>
    static List<(ItemInstance Limb, string Where)> LimbsOf(Person person) =>
        [.. ChipInstall.Limbs(person.Cold.Medical, person.Cold.Inventory!).Where(l => LimbChips.IsLimb(l.Limb)).Take(LimbConsole.MostRows)];

    /// <summary>
    /// The chips they carry.
    /// </summary>
    static List<AtHand> Chips(List<Person> people) =>
    [
        .. from person in people
           from item in person.Cold.Inventory!.All()
           let code = LimbChips.CodeOf(item)
           where code is not null
           select new AtHand(person, item, code),
    ];

    /// <summary>
    /// The right-click row on the benches.
    /// </summary>
    sealed class Rows : IUiExtension
    {
        public string Id => RoboticsMod.Id + ".limb-bench";

        public void Register(UiRegistration registration) => registration.AddMenuVerbs(menu =>
            menu.Target is { Kind: UiMenuTargetKind.Building or UiMenuTargetKind.Furniture, Id: { } site } && IsBench(menu.Target.Record)
                ? [new UiMenuVerb(ModText.Get("Customize Limbs"), () => menu.Enqueue(new CustomizeLimbsCommand(menu.Selected, site) { Tick = menu.Tick }))]
                : []);
    }
}
