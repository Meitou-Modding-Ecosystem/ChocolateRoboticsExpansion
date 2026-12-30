using GutenStructure.Localisation;
using System.Numerics;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Carriers;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// A prosthetic someone carries that could go on a patient: who carries it, the item, and the limb slot (0 left arm, 1 right arm, 2 left leg, 3 right
/// leg) it is for.
/// </summary>
public sealed record SparePart(CharacterId Owner, string Record, int Level, string Tag, string Name, int Slot)
{
    /// <summary>
    /// Whether <paramref name="item"/> is one like it.
    /// </summary>
    public bool Is(ItemInstance item) => item.Record == Record && item.Level == Level && item.TagOf(RoboticsMod.Id) == Tag && item.Quantity == 1
        && !InventoryCommands.IsLimbSection(item.Section);
}

/// <summary>
/// The player's order: <paramref name="Surgeon"/> takes limb <paramref name="Slot"/> off the patient on table <paramref name="Site"/>, and fits
/// <paramref name="Part"/> in its place when there is one.
/// </summary>
public sealed record OperateCommand(CharacterId Surgeon, string Site, CharacterId Patient, int Slot, SparePart? Part) : SimCommand;

/// <summary>
/// A patient on a surgical table as the interface shows it: its faction, the limb slots that can come off, the prosthetics its faction has at hand,
/// and the skill of each of its faction's people who could operate.
/// </summary>
public sealed record PatientView(string Site, CharacterId Patient, IReadOnlyList<int> Limbs, IReadOnlyList<SparePart> Parts,
    IReadOnlyDictionary<CharacterId, float> Surgeons, int Faction = -1);

/// <summary>
/// The patients on the tables of every clan and the hours each recovering character has left, published with each snapshot.
/// </summary>
public sealed record SurgeryViews(IReadOnlyList<PatientView> Patients, IReadOnlyDictionary<CharacterId, double> Recovering)
{
    /// <summary>
    /// The patients of <paramref name="faction"/>, the viewer's: another clan's are not theirs to operate on.
    /// </summary>
    public IReadOnlyList<PatientView> Of(int faction) => [.. Patients.Where(p => p.Faction == faction)];
}

/// <summary>
/// Elective surgery (docs/surgery.md): an order of the surgeon's walks it to the table and has it work there until the limb is off and the
/// prosthetic on. An operation lives in its order, so another order, a fight or a knock-out calls it off with nothing done. One per world.
/// </summary>
public sealed class SurgerySystem(PopulationData data) : ISnapshotSource, IModSaveData, IOrderOwner
{
    /// <summary>
    /// The task type of the order (README "Numbers").
    /// </summary>
    public const TaskType Row = (TaskType)5500;

    /// <summary>
    /// The random stream of the skill check.
    /// </summary>
    const RngPurpose Purpose = (RngPurpose)8142;

    /// <summary>
    /// The game's clip of someone treating a patient.
    /// </summary>
    const string Clip = "medic";

    /// <summary>
    /// How near the table's middle the surgeon works, and how far above or below it, in world units.
    /// </summary>
    const float Reach = 25, FloorReach = 20;

    /// <summary>
    /// How far from the table's middle the surgeon stands, in world units.
    /// </summary>
    const float Beside = 14;

    /// <summary>
    /// How near the table people's prosthetics count as at hand, in world units.
    /// </summary>
    const float PartsReach = 300;

    /// <summary>
    /// The walks to the table before the surgeon gives up.
    /// </summary>
    const int Walks = 4;

    /// <summary>
    /// The ticks between two steps of everyone's recovery.
    /// </summary>
    const int RecoveryInterval = 60;

    /// <summary>
    /// One operation, the detail of its order.
    /// </summary>
    sealed class Operation(OperateCommand order)
    {
        /// <summary>
        /// What was ordered.
        /// </summary>
        public OperateCommand Order { get; } = order;

        /// <summary>
        /// The share done, 0 to 1.
        /// </summary>
        public double Done { get; set; }

        /// <summary>
        /// The walks to the table so far.
        /// </summary>
        public int Tries { get; set; }

        /// <summary>
        /// The patient is kept low for the cut: one that lies down as if standing is knocked out by the loss of a leg, and gets up from the table when
        /// it comes round.
        /// </summary>
        public bool KeptLow { get; set; }

        /// <summary>
        /// It is finished or given up.
        /// </summary>
        public bool Over { get; set; }
    }

    /// <summary>
    /// The operations ordered and not over.
    /// </summary>
    readonly List<Operation> _operations = [];

    /// <summary>
    /// The medic's XP rules.
    /// </summary>
    readonly XpService _xp = new(data.Bodies.Constants, data.BodyOptions);

    /// <summary>
    /// Who is still weak from an operation.
    /// </summary>
    public SurgeryRecovery Recovery { get; } = new();

    /// <summary>
    /// The world, once it has run.
    /// </summary>
    World? _world;

    public void Write(Stream stream) => Recovery.Write(stream, _world);

    public void Read(Stream stream) => Recovery.Read(stream);

    #region Order

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        _world = world;
        foreach (var command in commands)
        {
            if (command is not OperateCommand order || !world.Characters.TryResolveNext(order.Surgeon, out int slot)
                || world.Characters.Cold(slot) is not { IsPlayer: true } || !Commands.AllowsOperate(world, order) || Refusal(world, order) is not null)
                continue;

            var operation = new Operation(order);
            _operations.Add(operation);
            PlayerOrders.Give(world, slot, new OrderEntry(Row, this) { Site = order.Site, Target = order.Patient, Detail = operation }, queued: false);
        }
    }

    /// <summary>
    /// Why the operation cannot go on; null when it can. The patient and the prosthetic's carrier are of the surgeon's faction.
    /// </summary>
    static string? Refusal(World world, OperateCommand order)
    {
        int faction = Clans.FactionOf(world, order.Surgeon);
        if (PatientOn(world, order.Site) is not ({ } patient, { } cold) || patient != order.Patient || cold.Faction != faction)
            return ModText.Get("The patient is no longer on the table");
        if (order.Surgeon == order.Patient) return ModText.Get("Nobody can operate on themselves");
        if (cold.Medical?.LimbPart(order.Slot)?.Limb is not (LimbState.Original or LimbState.Crushed)) return ModText.Get("That limb is already gone");
        if (order.Part is { } part && (Find(world, part) is null || Clans.FactionOf(world, part.Owner) != faction))
            return ModText.Format("The {1} is no longer at hand", part.Name);
        return null;
    }

    OrderCheck IOrderOwner.CanRun(World world, int slot, OrderEntry order)
    {
        if (order.Detail is not Operation { Over: false } operation || Refusal(world, operation.Order) is not null) return OrderCheck.Gone;

        return world.Characters.Cold(slot) is { Medical: { Incapacitated: false, Crawling: false } body } cold && cold.Carrying.IsNone
            && (body.ArmWorks(left: true) || body.ArmWorks(left: false))
                ? OrderCheck.Run
                : OrderCheck.Blocked();
    }

    /// <summary>
    /// Stands the surgeon at the table, or walks it there.
    /// </summary>
    void IOrderOwner.Start(World world, int slot, OrderEntry order)
    {
        if (order.Detail is not Operation operation || world.Fixtures.Find(operation.Order.Site) is not { } table) return;

        var place = PlaceAt(table, world.Characters.Next[slot].Position);
        if (operation.Tries > 0 ? AtTable(world, slot, table) : Vector3.Distance(world.Characters.Next[slot].Position, place) < 5)
        {
            TaskStart.Become(world, slot, CharacterTask.Idle, Row, TaskSource.Order);
            return;
        }

        if (++operation.Tries > Walks)
        {
            operation.Over = true;
            var surgeon = world.Characters.Cold(slot)!;
            Clans.Post(world, surgeon.Faction, ModText.Format("{1} cannot get to the surgical table", surgeon.Name));
            return;
        }

        TaskStart.Walk(world, slot, place, SpeedMode.Run, Row, TaskSource.Order);
    }

    /// <summary>
    /// The walk's end is not the order's: it goes on until the operation is over.
    /// </summary>
    bool IOrderOwner.Repeats(World world, int slot, OrderEntry order) => order.Detail is Operation { Over: false };

    /// <summary>
    /// An operation under way is not saved: nothing has been done to the patient yet.
    /// </summary>
    int IOrderOwner.SaveKind(OrderEntry order) => -1;

    /// <summary>
    /// Where the surgeon stands: beside the bed, on the side nearer to <paramref name="from"/>.
    /// </summary>
    static Vector3 PlaceAt(Fixture table, Vector3 from)
    {
        var across = Vector3.Transform(new Vector3(0, 0, Beside), table.Rotation ?? Quaternion.CreateFromAxisAngle(Vector3.UnitY, table.Yaw));
        return Vector3.DistanceSquared(from, table.Position + across) < Vector3.DistanceSquared(from, table.Position - across)
            ? table.Position + across : table.Position - across;
    }

    /// <summary>
    /// Whether the character stands near enough to the table to work.
    /// </summary>
    static bool AtTable(World world, int slot, Fixture table)
    {
        var d = world.Characters.Next[slot].Position - table.Position;
        return new Vector2(d.X, d.Z).Length() <= Reach && MathF.Abs(d.Y) <= FloorReach;
    }

    #endregion

    #region Operating

    public void SlowWorld(World world)
    {
        _world = world;
        double hours = world.TickSeconds / World.SecondsPerGameHour;
        for (int k = _operations.Count - 1; k >= 0; k--)
        {
            if (Step(world, _operations[k], hours)) continue;

            End(world, _operations[k]);
            _operations.RemoveAt(k);
        }

        if (world.Tick % RecoveryInterval == 0) Recovery.Pass(world, hours * RecoveryInterval);
    }

    /// <summary>
    /// One tick of an operation; false once it is over or called off.
    /// </summary>
    bool Step(World world, Operation operation, double hours)
    {
        var order = operation.Order;
        var table = world.Characters;
        if (operation.Over || !table.TryResolveNext(order.Surgeon, out int slot) || table.Cold(slot) is not { } surgeon
            || !surgeon.OrderQueue.Any(e => e.Detail == operation))
            return false;

        if (Refusal(world, order) is { } why)
        {
            Clans.Post(world, surgeon.Faction, why);
            return false;
        }

        // Walking still, or kept from it by a fight.
        if (surgeon.OrderQueue.Front is not { Started: true } front || front.Detail != operation || table.Next[slot].Task != (byte)CharacterTask.Idle
            || world.Fixtures.Find(order.Site) is not { } bed || !AtTable(world, slot, bed)
            || !table.TryResolveNext(order.Patient, out int p) || table.Cold(p) is not { Race: { } race } patient)
        {
            Show(surgeon, null);
            return true;
        }

        float skill = SkillOf(surgeon, race);
        operation.Done += hours / SurgeryNumbers.Hours(skill);
        Show(surgeon, operation, world.Tick);
        var to = bed.Position - table.Next[slot].Position;
        table.Next[slot].Yaw = MathF.Atan2(to.X, to.Z);
        if (surgeon.Stats is { } stats && surgeon.Race is { } own) _xp.Medic(stats, race, own, (float)world.TickSeconds);
        if (operation.Done < 1) return true;

        if (!operation.KeptLow && patient.Medical is { StayingLow: false } body)
        {
            operation.KeptLow = body.StayingLow = true; // the cut follows on the next tick, when the body has noticed
            return true;
        }

        Finish(world, order, surgeon, patient, skill);
        return false;
    }

    /// <summary>
    /// Stops the surgeon's work and drops the order.
    /// </summary>
    static void End(World world, Operation operation)
    {
        operation.Over = true;
        if (operation.KeptLow && world.Characters.TryResolveNext(operation.Order.Patient, out int p)
            && world.Characters.Cold(p)?.Medical is { } body)
            body.StayingLow = false;
        if (!world.Characters.TryResolveNext(operation.Order.Surgeon, out int slot) || world.Characters.Cold(slot) is not { } surgeon) return;

        Show(surgeon, null);
        if (surgeon.Running?.Row == Row) TaskStart.End(world, slot, TaskEnd.Done);
    }

    /// <summary>
    /// The surgeon's clip and bar while at work; null takes them off.
    /// </summary>
    static void Show(CharacterCold surgeon, Operation? operation, long tick = 0)
    {
        if (operation is not null)
        {
            surgeon.ModClip = new ModClip(Clip, tick + 1);
            surgeon.ModTaskBar = new TaskBar(ModText.Get(Bar), (float)Math.Min(operation.Done, 1));
        }
        else if (surgeon.ModTaskBar is { } bar && bar.Text == ModText.Get(Bar))
        {
            surgeon.ModTaskBar = null;
            surgeon.ModClip = null;
        }
    }

    /// <summary>
    /// The caption over a surgeon at work.
    /// </summary>
    public const string Bar = "Operating";

    /// <summary>
    /// The skill check and what comes of it.
    /// </summary>
    void Finish(World world, OperateCommand order, CharacterCold surgeon, CharacterCold patient, float skill)
    {
        bool botched = Rng.Float(Rng.Hash(world.Seed, Rng.Key(order.Patient), Purpose, (ulong)world.Tick)) < SurgeryNumbers.BotchChance(skill);
        bool cut = LimbSurgery.Amputate(world, data, order.Patient, order.Slot, new LimbAmputation
        {
            By = order.Surgeon,
            BloodLoss = patient.Race!.IsRobot ? 0 : SurgeryNumbers.BloodLoss(skill, botched),
            Bleeding = botched ? 1 : 0,
            TreatedStump = !botched,
        });
        if (!cut) return;

        bool fitted = !botched && order.Part is { } part && Fit(world, order.Patient, part);
        Recovery.Start(world, order.Patient, SurgeryNumbers.RecoveryHours(skill, botched));

        string limb = ModText.Get(NameOf(order.Slot));
        Clans.Post(world, surgeon.Faction, botched ? ModText.Format("{1} botched the surgery on {2}'s {3}", surgeon.Name, patient.Name, limb)
            : fitted ? ModText.Format("{1} fitted {2} with {3}", surgeon.Name, patient.Name, order.Part!.Name)
            : ModText.Format("{1} amputated {2}'s {3}", surgeon.Name, patient.Name, limb));
    }

    /// <summary>
    /// Moves the prosthetic from its owner's inventory onto the stump.
    /// </summary>
    bool Fit(World world, CharacterId patient, SparePart part)
    {
        if (Find(world, part) is not var (bag, item) || !bag.Remove(item)) return false;
        if (LimbSurgery.Fit(world, data, patient, item)) return true;

        bag.Add(item);
        return false;
    }

    /// <summary>
    /// The item a <see cref="SparePart"/> names, with the inventory it is in; null once its owner no longer has it.
    /// </summary>
    static (Inventory Bag, ItemInstance Item)? Find(World world, SparePart part) =>
        world.Characters.TryResolveNext(part.Owner, out int slot) && world.Characters.Cold(slot)?.Inventory is { } bag
        && bag.All().FirstOrDefault(part.Is) is { } item ? (bag, item) : null;

    /// <summary>
    /// The skill that counts on a patient of <paramref name="race"/>, its game's heal stat (Medic, Robotics for a robot), as the surgeon's state
    /// leaves it.
    /// </summary>
    static float SkillOf(CharacterCold surgeon, RaceData race) =>
        surgeon is { Stats: { } stats, Medical: { } body } ? stats[race.HealStat] * body.StatMultiplier(race.HealStat) : 0;

    /// <summary>
    /// The name of a limb slot.
    /// </summary>
    public static string NameOf(int slot) => slot switch
    {
        0 => ModText.Mark("left arm"), 1 => ModText.Mark("right arm"), 2 => ModText.Mark("left leg"), _ => ModText.Mark("right leg"),
    };

    #endregion

    #region View

    /// <summary>
    /// The played character (of any clan) lying on the table <paramref name="site"/>; null for an empty one, an animal or a character nobody plays.
    /// </summary>
    static (CharacterId Id, CharacterCold Cold)? PatientOn(World world, string site)
    {
        if (world.Fixtures.Find(site) is not { } table || table.RecordId != SurgicalTable.Id) return null;

        foreach (var id in table.Occupants)
        {
            if (FixtureRegistry.Holds(world.Characters, table, id) && world.Characters.TryResolveNext(id, out int slot)
                && world.Characters.Cold(slot) is { IsPlayer: true, Medical.Dead: false } cold && !SquadRegistry.IsAnimal(cold))
                return (id, cold);
        }

        return null;
    }

    public object? Publish(World world)
    {
        List<PatientView>? patients = null;
        Dictionary<CharacterId, double>? recovering = null;
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true } cold) continue;

            if (Recovery.HoursLeft(cold) is > 0 and var left) (recovering ??= [])[table.IdOf(slot)] = left;
            if (cold is { InSomething: HeldState.Bed, InWhat: { } site } && PatientOn(world, site) is ({ } id, _) && id == table.IdOf(slot))
                (patients ??= []).Add(View(world, site, id, cold, table.Next[slot].Position));
        }

        return patients is null && recovering is null ? null
            : new SurgeryViews(patients ?? [], recovering ?? new Dictionary<CharacterId, double>());
    }

    /// <summary>
    /// What the menu needs to know of one patient.
    /// </summary>
    PatientView View(World world, string site, CharacterId patient, CharacterCold cold, Vector3 at)
    {
        var limbs = Enumerable.Range(0, 4).Where(s => cold.Medical!.LimbPart(s)?.Limb is LimbState.Original or LimbState.Crushed).ToList();
        var parts = new List<SparePart>();
        var surgeons = new Dictionary<CharacterId, float>();
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { IsPlayer: true } who || who.Faction != cold.Faction
                || SquadRegistry.IsAnimal(who))
                continue;

            var id = table.IdOf(slot);
            if (id != patient && cold.Race is { } race) surgeons[id] = SkillOf(who, race);
            if (who.Inventory is not { } bag || Vector3.Distance(at, table.Next[slot].Position) > PartsReach) continue;

            foreach (var item in bag.All())
            {
                if (item.Quantity != 1 || InventoryCommands.IsLimbSection(item.Section) || data.Items.Limb(item.Record) is not { } limb
                    || !limbs.Contains(limb.LimbSlot))
                    continue;

                var part = new SparePart(id, item.Record, item.Level, item.TagOf(RoboticsMod.Id), item.ShownName(), limb.LimbSlot);
                if (!parts.Contains(part)) parts.Add(part);
            }
        }

        return new PatientView(site, patient, limbs, parts, surgeons, cold.Faction);
    }

    #endregion
}
