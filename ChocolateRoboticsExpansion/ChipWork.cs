using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Carriers;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using ChocolateRoboticsExpansion.Network;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// The work of installing chips (docs/limb-chips.md "Installing"): an order that has the limb's owner kneel as if giving first aid until the chip is
/// in. The work lives in its order, so another order, a fight or a knock-out calls it off with nothing done. A finished one repairs the limb.
/// </summary>
public sealed class ChipWork : ITickSystem, IOrderOwner
{
    /// <summary>
    /// The task type of the order (README "Numbers").
    /// </summary>
    public const TaskType Row = (TaskType)5501;

    /// <summary>
    /// How long it takes, in seconds at normal game speed.
    /// </summary>
    public const double Seconds = 10;

    /// <summary>
    /// The game's clip of someone giving first aid, and the caption over the worker.
    /// </summary>
    const string Clip = "medic";

    /// <summary>
    /// The caption over the worker, in English.
    /// </summary>
    public const string Bar = "Installing chip";

    /// <summary>
    /// The ticks until a chip that changes the limb's maximum health counts for certain: two looks of <see cref="LimbChipSystem"/>.
    /// </summary>
    const int Settling = 2 * LimbChipSystem.Interval;

    /// <summary>
    /// One chip to install.
    /// </summary>
    /// <param name="Who">The limb's owner, who does the work.</param>
    /// <param name="Limb">The limb, worn or carried.</param>
    /// <param name="Chip">The loose chip.</param>
    /// <param name="Code">The chip's code.</param>
    /// <param name="Old">The chip of the limb that comes out for it; null for none.</param>
    /// <param name="Refusal">Why it cannot go on; null when it can.</param>
    /// <param name="Finish">Puts the chip in; false when it could not.</param>
    /// <param name="After">Runs when it is over, finished or not.</param>
    public sealed record Job(CharacterId Who, ItemInstance Limb, ItemInstance Chip, string Code, string? Old, Func<World, string?> Refusal,
        Func<World, bool> Finish, Action<World>? After = null);

    /// <summary>
    /// A job under way, the detail of its order.
    /// </summary>
    sealed class Work(Job job)
    {
        /// <summary>
        /// What is done.
        /// </summary>
        public Job Job { get; } = job;

        /// <summary>
        /// The seconds worked.
        /// </summary>
        public double Done { get; set; }

        /// <summary>
        /// It is finished or called off.
        /// </summary>
        public bool Over { get; set; }
    }

    /// <summary>
    /// The jobs ordered and not over, in order.
    /// </summary>
    readonly List<Work> _works = [];

    /// <summary>
    /// The worn limbs just repaired, whose maximum may still change with the new chip: the part, the maximum then, and the last tick to wait for.
    /// </summary>
    readonly List<(HealthPart Part, ItemInstance Limb, float Max, long Until)> _settling = [];

    /// <summary>
    /// Adds the system, empty for each world.
    /// </summary>
    public void Add(ModContext c) => c.AddSystem("chip-work", _ =>
    {
        _works.Clear();
        _settling.Clear();
        return this;
    }, SystemAnchor.End);

    /// <summary>
    /// The jobs waiting or under way on <paramref name="limb"/>.
    /// </summary>
    public IEnumerable<Job> On(ItemInstance limb) => _works.Where(w => !w.Over && w.Job.Limb == limb).Select(w => w.Job);

    /// <summary>
    /// Whether <paramref name="chip"/> is already being installed.
    /// </summary>
    public bool Uses(ItemInstance chip) => _works.Exists(w => !w.Over && w.Job.Chip == chip);

    /// <summary>
    /// Orders the work, after any other chip its worker has been told to install.
    /// </summary>
    public void Order(World world, Job job)
    {
        if (Uses(job.Chip) || !world.Characters.TryResolveNext(job.Who, out int slot) || world.Characters.Cold(slot) is not { } cold) return;

        if (!Able(cold))
        {
            Clans.Post(world, cold.Faction, ModText.Format("{1} cannot install a chip now", cold.Name));
            return;
        }

        bool queued = _works.Exists(w => !w.Over && w.Job.Who == job.Who);
        var work = new Work(job);
        _works.Add(work);
        PlayerOrders.Give(world, slot, new OrderEntry(Row, this) { Detail = work }, queued);
    }

    /// <summary>
    /// Whether the character can work at all.
    /// </summary>
    static bool Able(CharacterCold cold) => cold is { Medical: { Dead: false, Incapacitated: false }, Carrying.IsNone: true };

    OrderCheck IOrderOwner.CanRun(World world, int slot, OrderEntry order) =>
        order.Detail is not Work { Over: false } work || work.Job.Refusal(world) is not null ? OrderCheck.Gone
            : world.Characters.Cold(slot) is { } cold && Able(cold) ? OrderCheck.Run : OrderCheck.Blocked();

    void IOrderOwner.Start(World world, int slot, OrderEntry order) => TaskStart.Become(world, slot, CharacterTask.Idle, Row, TaskSource.Order);

    bool IOrderOwner.Repeats(World world, int slot, OrderEntry order) => order.Detail is Work { Over: false };

    /// <summary>
    /// Work under way is not saved: the chip is still in the inventory.
    /// </summary>
    int IOrderOwner.SaveKind(OrderEntry order) => -1;

    public void SlowWorld(World world)
    {
        for (int k = 0; k < _works.Count; k++)
        {
            if (Step(world, _works[k])) continue;

            var work = _works[k];
            _works.RemoveAt(k--);
            End(world, work);
        }

        for (int k = _settling.Count - 1; k >= 0; k--)
        {
            var (part, limb, max, until) = _settling[k];
            if (part.ReplacementItem == limb && part.MaxHp == max && world.Tick < until) continue;

            if (part.ReplacementItem == limb) part.Flesh = MathF.Min(part.Flesh + part.MaxHp - max, part.MaxHp);
            _settling.RemoveAt(k);
        }
    }

    /// <summary>
    /// One tick of a job; false once it is finished or called off.
    /// </summary>
    bool Step(World world, Work work)
    {
        var job = work.Job;
        var table = world.Characters;
        if (!table.TryResolveNext(job.Who, out int slot) || table.Cold(slot) is not { } cold) return false;

        if (job.Refusal(world) is { } why)
        {
            Clans.Post(world, cold.Faction, why);
            return false;
        }

        bool ordered = cold.OrderQueue.Any(e => e.Detail == work);
        bool working = ordered && Able(cold) && cold.OrderQueue.Front is { Started: true } front && front.Detail == work
            && table.Next[slot].Task == (byte)CharacterTask.Idle;
        if (!working)
        {
            if (ordered && work.Done == 0) return true; // its turn has not come

            string text = ModText.Format("{1} was interrupted: the {2} chip is not installed", cold.Name, LimbChips.NameOf(job.Code));
            Clans.Post(world, cold.Faction, text);
            return false;
        }

        work.Done += world.TickSeconds;
        cold.ModClip = new ModClip(Clip, world.Tick + 1);
        cold.ModTaskBar = new TaskBar(ModText.Get(Bar), (float)Math.Min(work.Done / Seconds, 1));
        if (work.Done < Seconds) return true;

        if (job.Finish(world)) Repair(world, cold, job.Limb);
        return false;
    }

    /// <summary>
    /// Stops the work and drops its order.
    /// </summary>
    static void End(World world, Work work)
    {
        work.Over = true;
        if (world.Characters.TryResolveNext(work.Job.Who, out int slot) && world.Characters.Cold(slot) is { } cold && work.Done > 0)
        {
            cold.ModTaskBar = null;
            cold.ModClip = null;
            if (cold.Running?.Row == Row) TaskStart.End(world, slot, TaskEnd.Done);
        }

        work.Job.After?.Invoke(world);
    }

    /// <summary>
    /// Makes a worn or carried limb as good as new, its wear too.
    /// </summary>
    void Repair(World world, CharacterCold owner, ItemInstance limb)
    {
        limb.LimbDamage = limb.LimbWear = limb.LimbStun = 0;
        if (owner.Medical?.Parts.FirstOrDefault(p => p.Limb == LimbState.Replaced && p.ReplacementItem == limb) is not { } part) return;

        part.Wear = part.Stun = part.Bandage = part.Rig = 0;
        part.Flesh = part.MaxHp;
        _settling.Add((part, limb, part.MaxHp, world.Tick + Settling));
    }
}
