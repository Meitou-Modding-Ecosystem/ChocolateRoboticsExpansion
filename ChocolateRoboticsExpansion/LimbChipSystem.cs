using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion;

/// <summary>
/// What the chips of fitted limbs do (docs/limb-chips.md), and the chips some found and sold limbs already carry. One per world. The chips are marks
/// on the limbs themselves, and <see cref="FittedChips"/> saves those of fitted limbs: what each character gets is worked out again every <see cref="Interval"/> ticks, in a serial
/// step, and only read by the combat and body hooks.
/// </summary>
public sealed class LimbChipSystem(RoboticsSettings settings, ShockGlow glow)
    : ITickSystem, ICombatHitFilter, ICombatSpeedFilter, IPartMaxFilter, IItemCreatedObserver, IModSaveData
{
    /// <summary>
    /// The key of the skill chips' modifiers.
    /// </summary>
    public const string Key = RoboticsMod.Id + ".chips";

    /// <summary>
    /// The ticks between two looks at one character.
    /// </summary>
    public const int Interval = 60;

    /// <summary>
    /// The stun each working Shock Palm adds to an unarmed blow.
    /// </summary>
    public const float ShockStun = 15;

    /// <summary>
    /// The share of attack speed each working Overclock adds.
    /// </summary>
    public const float OverclockSpeed = 0.15f;

    /// <summary>
    /// The share of its health a Reinforced Frame adds to its limb.
    /// </summary>
    public const float FrameHealth = 0.25f;

    /// <summary>
    /// The points a skill chip adds; the same skill on two limbs counts once.
    /// </summary>
    public const int SkillPoints = 20;

    /// <summary>
    /// The chance that a limb found as loot already has a chip.
    /// </summary>
    public const float LootChance = 0.08f;

    /// <summary>
    /// The chance that a limb in a shop already has a chip.
    /// </summary>
    public const float ShopChance = 0.03f;

    /// <summary>
    /// The chance that a limb with a chip has a second.
    /// </summary>
    public const float SecondChance = 0.25f;

    /// <summary>
    /// The chance that a limb's chip is a skill chip rather than one of the other three.
    /// </summary>
    public const float SkillChance = 0.25f;

    /// <summary>
    /// The random stream of found chips.
    /// </summary>
    const RngPurpose Purpose = (RngPurpose)8140;

    /// <summary>
    /// What one character's chips do now.
    /// </summary>
    sealed class Chipped
    {
        /// <summary>
        /// The arms (0 left, 1 right) whose Shock Palm works.
        /// </summary>
        public List<int> Shock { get; } = [];

        /// <summary>
        /// The working Overclocks.
        /// </summary>
        public int Overclocks { get; set; }

        /// <summary>
        /// The body parts, by index, with a Reinforced Frame.
        /// </summary>
        public List<int> Frames { get; } = [];

        /// <summary>
        /// The codes of the skill chips, each once.
        /// </summary>
        public List<string> Skills { get; } = [];

        /// <summary>
        /// Whether a chip stands still for want of a power core.
        /// </summary>
        public bool Unpowered { get; set; }
    }

    /// <summary>
    /// The characters with chipped limbs. Written in <see cref="SlowWorld"/> alone, so the hooks may read it from any thread.
    /// </summary>
    readonly Dictionary<CharacterId, Chipped> _chipped = [];

    /// <summary>
    /// The tick of the last item rolled, and how many were rolled in it before.
    /// </summary>
    (long Tick, ulong Count) _made = (-1, 0);

    /// <summary>
    /// The chips of fitted limbs, for the save.
    /// </summary>
    readonly FittedChips _fitted = new();

    /// <summary>
    /// The world, once it has run.
    /// </summary>
    World? _world;

    public void Write(Stream stream) => _fitted.Write(stream, _world);

    public void Read(Stream stream) => _fitted.Read(stream);

    public void SlowWorld(World world)
    {
        _world = world;
        var table = world.Characters;
        for (int slot = (int)(world.Tick % Interval); slot < table.HighWater; slot += Interval)
        {
            if (table.Next[slot].Alive && table.Cold(slot) is { Stats: not null, Medical: { } medical } cold) Look(world, table.IdOf(slot), cold, medical);
        }

        if (world.Tick % Interval != 0) return;

        foreach (var gone in _chipped.Keys.Where(id => !table.TryResolveNext(id, out _)).ToList()) _chipped.Remove(gone);
        _fitted.Forget(world);
        glow.Show([.. _chipped.SelectMany(c => c.Value.Shock.Select(arm => (c.Key, arm)))]);
    }

    /// <summary>
    /// Works out what one character's chips do, and takes the time since the last look from the cores its powered chips run on.
    /// </summary>
    void Look(World world, CharacterId who, CharacterCold cold, MedicalState medical)
    {
        _fitted.Look(world, who, cold, medical);
        var before = _chipped.GetValueOrDefault(who);
        var now = medical.HasProsthetics ? Fitted(world, cold, medical) : null;
        if (before is null && now is null) return;

        if (now is null) _chipped.Remove(who);
        else _chipped[who] = now;

        if (now is { Unpowered: true } && before is { Unpowered: false }) world.Post($"{cold.Name}'s limb chips are out of power");

        var modifiers = world.Modifiers.ForCharacter(who);
        var skills = now?.Skills ?? [];
        if (skills.SequenceEqual(before?.Skills ?? []) && modifiers.All.Count(m => m.Key == Key) == skills.Count) return;

        modifiers.RemoveAll(Key);
        foreach (string skill in skills) modifiers.Set(Key, LimbChips.SkillOf(skill)!.Value, ModifierOp.Add, SkillPoints);
    }

    /// <summary>
    /// What the chips on the fitted limbs do; null without any.
    /// </summary>
    Chipped? Fitted(World world, CharacterCold cold, MedicalState medical)
    {
        Chipped? all = null;
        double hours = Interval * world.TickSeconds / World.SecondsPerGameHour;
        for (int part = 0; part < medical.Parts.Count; part++)
        {
            if (medical.Parts[part] is not { Limb: LimbState.Replaced, ReplacementItem: { } limb } fitted) continue;

            foreach (string code in LimbChips.Of(limb))
            {
                all ??= new Chipped();
                if (LimbChips.NeedsPower(code) && settings.PowerCores && cold.IsPlayer
                    && !(cold.Inventory is { } bag && ExoskeletonSystem.Drain(bag, ArmourTooltip.GradeOf(limb.Level), hours)))
                {
                    all.Unpowered = true;
                    continue;
                }

                if (code == LimbChips.ShockPalm) all.Shock.Add(fitted.Template.LimbSlot);
                else if (code == LimbChips.Overclock) all.Overclocks++;
                else if (code == LimbChips.Frame) all.Frames.Add(part);
                else if (LimbChips.SkillOf(code) is not null && !all.Skills.Contains(code)) all.Skills.Add(code);
            }
        }

        return all;
    }

    public void HitLanding(World world, ref PendingHit hit)
    {
        if (hit.Source != CombatHitSource.Melee || !_chipped.TryGetValue(hit.Attacker, out var chips) || chips.Shock.Count == 0) return;
        if (!world.Characters.TryResolveNext(hit.Attacker, out int slot) || world.Characters.Cold(slot) is not { Fighter.Unarmed: true }) return;

        hit.Packet = hit.Packet with { Stun = hit.Packet.Stun + ShockStun * chips.Shock.Count };
    }

    public float Rate(World world, in CombatSpeedAsk ask) =>
        ask.Kind == CombatSpeedKind.Attack && _chipped.TryGetValue(ask.Character, out var chips) ? ask.Rate * (1 + OverclockSpeed * chips.Overclocks) : ask.Rate;

    public float Max(World world, in PartMaxAsk ask) =>
        _chipped.TryGetValue(ask.Character, out var chips) && chips.Frames.Contains(ask.Part) ? ask.Max * (1 + FrameHealth) : ask.Max;

    public void Created(World world, in ItemCreated made)
    {
        bool skillChip = made.Item.Record == ChipData.SkillChip;
        float chance = made.Kind switch { ItemCreatedKind.Loot => LootChance, ItemCreatedKind.ShopStock => ShopChance, _ => 0 };
        if (!skillChip && (chance == 0 || made.Item.Type != FcsRecordType.LimbReplacement)) return;

        _made = (made.Tick, _made.Tick == made.Tick ? _made.Count + 1 : 0);
        var random = new RandomStream(world.Seed, Rng.Mix((ulong)made.Tick) ^ _made.Count, Purpose);
        if (skillChip)
        {
            if (LimbChips.Of(made.Item).Length == 0) made.Item.SetTag(RoboticsMod.Id, LimbChips.SkillBy(random.NextRoll()));
            return;
        }

        if (random.NextFloat() >= chance) return;

        AddChip(made.Item, ref random);
        if (random.NextFloat() < SecondChance) AddChip(made.Item, ref random);
    }

    /// <summary>
    /// Puts one random chip that fits on a found limb.
    /// </summary>
    static void AddChip(ItemInstance limb, ref RandomStream random)
    {
        string[] plain = [.. ChipData.Plain.Select(c => c.Code).Where(c => LimbChips.Fits(limb, c))];
        bool skill = random.NextFloat() < SkillChance || plain.Length == 0;
        LimbChips.Install(limb, skill ? LimbChips.SkillBy(random.NextRoll()) : plain[random.NextInt(plain.Length)]);
    }
}
