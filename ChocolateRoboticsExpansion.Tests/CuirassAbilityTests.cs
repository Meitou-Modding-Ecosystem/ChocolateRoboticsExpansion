using System.Numerics;
using ChocolateRoboticsExpansion;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;

namespace ChocolateRoboticsExpansion.Tests;

public sealed class CuirassAbilityTests
{
    static readonly RaceData Human = new() { StringId = "17-gamedata.base", Name = "Greenlander" };

    static CombatTechnique Cut(string name) => new()
    {
        StringId = name, Name = name, AnimName = name, Kinds = WeaponKinds.Katana | WeaponKinds.OneHanded, AttackDirection1 = 2, AttackDirection2 = 2,
        AttackDistance = 10, AttackDistanceMinVsStatic = 10, AnimSpeedMult = 1.2f, BlockedFrame1 = 0.6f, BlockedFrame2 = 0.8f, StopFrame1 = 0.62f,
        StopFrame2 = 1,
    };

    static CombatTechnique Guard(string name, bool dodge) => new()
    {
        StringId = name, Name = name, AnimName = name, Kinds = dodge ? WeaponKinds.Unarmed | WeaponKinds.Katana : WeaponKinds.All, IsBlock = !dodge,
        IsDodge = dodge, AttackDirection1 = 2, AnimSpeedMult = 1.2f, BlockedFrame1 = 0.8f, BlockedFrame2 = 0.8f, StopFrame1 = 1, StopFrame2 = 1,
        AcceptableEndTime = 0.95f,
    };

    static readonly WeaponData Katana = new()
    {
        StringId = "476-gamedata.base", Name = "Katana", SkillCategory = (int)WeaponCategory.Katanas, CutDamageMultiplier = 1, MinCutDamageMult = 1,
        Length = 21, WeightKg = 2, WeightMult = 1, CanBlock = true, HumanDamageMult = 1, BleedMult = 1,
    };

    /// <summary>
    /// A headless fight: the combat system, the abilities and the bracing.
    /// </summary>
    sealed class Fight : ICombatDefenceObserver, ITickSystem, IDisposable
    {
        public Fight()
        {
            var settings = new RoboticsSettings { PowerCores = false };
            var lengths = new AnimationLengths().Add("cut", 0.9f).Add("block", 0.7f).Add("dodge", 0.8f);
            Combat = new CombatSystem([Cut("cut"), Guard("block", false), Guard("dodge", true)], CombatConstants.BaseGame, GameConstants.Default,
                BodyOptions.Default, lengths, new CombatOptions { RecordLog = true })
            {
                StumbleChooser = (_, _, _, _, _) => (0, 0.5f),
            };
            Abilities = new CuirassAbilitySystem(settings);
            var relations = FactionRelations.Build([]);
            var senses = new Meitou.Simulation.Aggro.AggroSystem(relations, new Meitou.Simulation.Aggro.AggroSettings { AttackOnSight = false });
            World = new World(new WorldSettings { Seed = 3, Threads = 1, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 150),
                [Combat, senses, Abilities, new CuirassBracing(settings), new SetHealingSystem(settings), Flashes, this]);
        }

        public CombatSystem Combat { get; }

        public FlareSystem Flashes { get; } = new();

        public HashSet<Flare> Flared { get; } = [];

        public void SlowWorld(World world) => Flared.UnionWith(Flashes.Flares.All);

        public CuirassAbilitySystem Abilities { get; }

        public World World { get; }

        public List<CombatDefence> Defences { get; } = [];

        public void Defended(World world, in CombatDefence defence) => Defences.Add(defence);

        public void Hash(ref StateHasher hasher)
        {
        }

        public CharacterId Spawn(float x, int faction, string? cuirass = null, float attack = 80, float defence = 80, float z = 1000, bool whole = true,
            int squad = -1)
        {
            var stats = new CharacterStats();
            stats[StatsEnumerated.MeleeAttack] = attack;
            stats[StatsEnumerated.MeleeDefence] = defence;
            stats[StatsEnumerated.Dodge] = defence;
            stats[StatsEnumerated.Katanas] = attack;
            stats[StatsEnumerated.Toughness] = 90;
            stats[StatsEnumerated.Strength] = 50;
            stats[StatsEnumerated.Dexterity] = 50;
            var inventory = new Inventory();
            if (cuirass is not null)
            {
                foreach (string piece in whole ? ArmourSets.Of(cuirass) : [cuirass])
                    inventory.Items.Add(new ItemInstance { Record = piece, Type = FcsRecordType.Armour, Level = 40, Section = piece == cuirass ? "armour" : "head" });
            }
            var cold = new CharacterCold
            {
                Name = "fighter", Faction = faction, SquadId = squad, Race = Human, Stats = stats, Inventory = inventory,
                Medical = new MedicalState([new HealthPart(new BodyPartTemplate { StringId = "chest", Type = BodyPartType.Torso, CollapsePart = 0 }, 1000, 100)
                    { Flesh = 100 }]) { Blood = 100 }, Fighter = new Fighter(WeaponInstance.Create(0.5f, Katana, null, null, CombatConstants.BaseGame)),
            };
            return World.Characters.Spawn(new CharacterHot { Position = new Vector3(x, 150, z), Health = 100 }, cold, World.Tick);
        }

        public void Order(CharacterId attacker, CharacterId target) => World.Commands.Enqueue(new AttackOrder([attacker], target) { Tick = World.Tick });

        public int Landed(CharacterId who) => Combat.StateOf(who).Landed;

        public void Dispose() => World.Dispose();
    }

    [Fact]
    public void A_block_stops_nothing_from_a_Chosen_Plate_wearer()
    {
        static (int Blocked, int Landed, int Sparks) Run(string? cuirass)
        {
            using var fight = new Fight();
            var attacker = fight.Spawn(1000, 1, cuirass);
            var defender = fight.Spawn(1014, 2);
            fight.Order(attacker, defender);
            fight.Order(defender, attacker);
            for (int k = 0; k < 900; k++) fight.World.RunTick();

            return (fight.Defences.Count(d => d.Attacker == attacker && d.Kind == CombatDefenceKind.Blocked), fight.Landed(attacker),
                fight.Flared.Count(f => f.Kind == FlareKind.BrokenBlock && f.Who == defender && f.From == attacker));
        }

        Assert.True(Run(null).Blocked > 0);
        var chosen = Run(ChosenPlateArmour.CuirassId);
        Assert.Equal(0, chosen.Blocked);
        Assert.True(chosen.Landed > 0);
        Assert.True(chosen.Sparks > 0);
        Assert.Equal(0, Run(null).Sparks);
    }

    [Fact]
    public void A_Berserker_strike_doubles_one_attack_and_is_ready_again_half_a_minute_later()
    {
        using var fight = new Fight();
        var attacker = fight.Spawn(1000, 1, SpikeArmour.CuirassId);
        var victim = fight.Spawn(1014, 2);
        float Damage(int sequence)
        {
            var hit = new PendingHit { Attacker = attacker, Victim = victim, Sequence = sequence, Packet = new DamagePacket(10, 0, 0, 0, 1, 0) };
            fight.Abilities.HitLanding(fight.World, ref hit);
            return hit.Packet.Cut;
        }
        void Wait(float seconds)
        {
            for (int k = 0; k < (int)MathF.Ceiling(seconds / fight.World.TickSeconds) + 2; k++) fight.World.RunTick();
        }

        Assert.True(fight.Abilities.StrikeReady(fight.World, attacker));
        Assert.Equal(20, Damage(1));
        Assert.Equal(20, Damage(1)); // every blow of the same attack
        Wait(1);
        Assert.Equal(10, Damage(2));
        Wait(CuirassAbilitySystem.StrikeCooldown);
        Assert.Equal(20, Damage(3));
    }

    [Fact]
    public void A_Berserker_s_swing_is_slower_only_while_its_strike_is_ready()
    {
        using var fight = new Fight();
        var berserker = fight.Spawn(1000, 1, SpikeArmour.CuirassId);
        var victim = fight.Spawn(1014, 2);
        float Rate(CharacterId who, CombatSpeedKind kind) => fight.Abilities.Rate(fight.World, new CombatSpeedAsk(fight.World.Tick, who, kind, 1));

        Assert.Equal(CuirassAbilitySystem.StrikeSpeed, Rate(berserker, CombatSpeedKind.Attack));
        Assert.Equal(1, Rate(berserker, CombatSpeedKind.Block));
        Assert.Equal(1, Rate(victim, CombatSpeedKind.Attack));

        // once the strike is spent the swings are as fast as ever
        var hit = new PendingHit { Attacker = berserker, Victim = victim, Sequence = 1, Packet = new DamagePacket(10, 0, 0, 0, 1, 0) };
        fight.Abilities.HitLanding(fight.World, ref hit);
        for (int k = 0; k < 60; k++) fight.World.RunTick();
        Assert.Equal(1, Rate(berserker, CombatSpeedKind.Attack));
    }

    [Fact]
    public void A_swing_that_would_strike_all_round_is_published_for_its_warning()
    {
        using var fight = new Fight();
        var berserker = fight.Spawn(1000, 1, SpikeArmour.CuirassId);
        var victim = fight.Spawn(1014, 2, defence: 1);
        fight.Order(berserker, victim);
        bool published = false;
        for (int k = 0; k < 3000 && !published; k++)
        {
            fight.World.RunTick();
            published = fight.Abilities.Swings.All.Any(s => s.Who == berserker);
        }

        Assert.True(published);
    }

    [Fact]
    public void A_Berserker_strike_reaches_the_enemies_next_to_the_struck_one_and_no_ally()
    {
        using var fight = new Fight();
        var attacker = fight.Spawn(1000, 1, SpikeArmour.CuirassId, attack: 90);
        var victim = fight.Spawn(1014, 2, defence: 1);
        var near = fight.Spawn(1014, 2, defence: 1, z: 1006);
        var ally = fight.Spawn(1014, 1, defence: 1, z: 994);
        var far = fight.Spawn(1014, 2, defence: 1, z: 1040);
        fight.Order(attacker, victim);
        for (int k = 0; k < 600 && fight.Combat.StateOf(victim).Taken == 0; k++) fight.World.RunTick();
        Assert.True(fight.Combat.StateOf(victim).Taken > 0);
        for (int k = 0; k < 2; k++) fight.World.RunTick();

        Assert.Equal(1, fight.Combat.StateOf(near).Taken);
        Assert.Equal(0, fight.Combat.StateOf(ally).Taken);
        Assert.Equal(0, fight.Combat.StateOf(far).Taken);
    }

    [Theory]
    [InlineData(100, 50, 50, false)] // a slower target, far off: kept
    [InlineData(100, 50, 60, true)] // a faster one: at once
    [InlineData(8, 50, 50, true)] // within a metre
    public void The_Rocket_Pack_s_boost_waits_for_a_slower_enemy_to_be_a_metre_off(float distance, float own, float theirs, bool due)
    {
        using var fight = new Fight();
        var wearer = fight.Spawn(1000, 1);
        var target = fight.Spawn(1000 + distance, 2);
        fight.Order(wearer, target);
        fight.World.RunTick();
        fight.World.Characters.Next[wearer.Slot].MaxSpeed = own;
        fight.World.Characters.Next[target.Slot].MaxSpeed = theirs;
        Assert.Equal(due, RocketPackSystem.BoostDue(fight.World, wearer));
    }

    static MedicalState Of(Fight fight, CharacterId who) => fight.World.Characters.Cold(who.Slot)!.Medical!;

    static void Knock(MedicalState medical)
    {
        typeof(MedicalState).GetProperty(nameof(MedicalState.Unconscious))!.SetValue(medical, true);
        medical.KoTimer = 1000;
    }

    static void Run(Fight fight, float seconds)
    {
        for (int k = 0; k < (int)MathF.Ceiling(seconds / fight.World.TickSeconds); k++) fight.World.RunTick();
    }

    [Fact]
    public void A_Hatamoto_blow_sometimes_staggers_the_enemies_within_two_metres_of_the_wearer()
    {
        using var fight = new Fight();
        var wearer = fight.Spawn(1000, 1, HatamotoArmour.CuirassId);
        var victim = fight.Spawn(1014, 2);
        var ally = fight.Spawn(1000, 1, z: 1015);
        var far = fight.Spawn(1000, 2, z: 1030);
        var staggered = new HashSet<CharacterId>();
        for (int sequence = 1; sequence <= 100; sequence++)
        {
            var hit = new PendingHit { Attacker = wearer, Victim = victim, Sequence = sequence, Packet = new DamagePacket(10, 0, 0, 0, 1, 0) };
            fight.Abilities.HitLanding(fight.World, ref hit);
            fight.World.RunTick();
            foreach (var who in (CharacterId[])[wearer, victim, ally, far])
            {
                if (fight.Combat.StateOf(who).StunUntil > fight.World.Tick) staggered.Add(who);
            }
        }

        Assert.True(staggered.SetEquals([victim]));
    }

    [Fact]
    public void A_Redeemer_brings_a_downed_squadmate_up_to_ten_over_twenty_seconds()
    {
        using var fight = new Fight();
        fight.Spawn(1000, 1, RedeemerArmour.RedeemerCuirassId, squad: 4);
        var mate = fight.Spawn(1050, 1, squad: 4);
        var stranger = fight.Spawn(1050, 2, squad: 5, z: 1010);
        foreach (var who in (CharacterId[])[mate, stranger])
        {
            Of(fight, who).Parts[0].Flesh = -30;
            Knock(Of(fight, who));
        }

        Run(fight, 11);
        Assert.InRange(Of(fight, mate).Parts[0].Flesh, -15, -5);
        Run(fight, 12);
        Assert.Equal(10, Of(fight, mate).Parts[0].Flesh, 0.2f); // the body step takes a little back
        Assert.True(Of(fight, stranger).Parts[0].Flesh < -25);
        Assert.Equal(FlareKind.Redeem, Assert.Single(fight.Flared).Kind);
    }

    [Theory]
    [InlineData(true, 17, 40, 50)] // out cold from stun with no part's flesh under 10
    [InlineData(false, -5, 0, 100)] // still up, with a crippled part
    public void A_Redeemer_heals_what_the_health_panel_shows(bool down, float flesh, float stun, float blood)
    {
        using var fight = new Fight();
        fight.Spawn(1000, 1, RedeemerArmour.RedeemerCuirassId);
        var ally = fight.Spawn(1050, 1, squad: 9);
        var body = Of(fight, ally);
        body.Parts[0].Flesh = flesh;
        body.Parts[0].Stun = stun;
        body.Blood = blood;
        if (down) Knock(body);

        Run(fight, 23);
        Assert.InRange(body.Parts[0].Flesh - body.Parts[0].Stun, 8, 20);
        Assert.False(body.Unconscious);
    }

    [Fact]
    public void A_Defiler_is_mended_when_an_enemy_nearby_is_knocked_out_every_thirty_seconds()
    {
        using var fight = new Fight();
        var wearer = fight.Spawn(1000, 1, RedeemerArmour.DefilerCuirassId);
        var first = fight.Spawn(1050, 2);
        var second = fight.Spawn(1050, 2, z: 1010);
        fight.Order(wearer, first);
        fight.Order(wearer, second);
        Of(fight, wearer).Parts[0].Flesh = 40;
        Run(fight, 1.5f);
        Knock(Of(fight, first));
        Run(fight, 1);
        Assert.Equal(50, Of(fight, wearer).Parts[0].Flesh, 3f);
        float after = Of(fight, wearer).Parts[0].Flesh;
        Knock(Of(fight, second));
        Run(fight, 1);
        Assert.Equal(after, Of(fight, wearer).Parts[0].Flesh, 3f);
        Assert.Equal(FlareKind.Defile, Assert.Single(fight.Flared).Kind);

        var third = fight.Spawn(1050, 2, z: 990);
        fight.Order(wearer, third);
        Run(fight, 30);
        float before = Of(fight, wearer).Parts[0].Flesh;
        Knock(Of(fight, third));
        Run(fight, 1);
        Assert.Equal(before + 10, Of(fight, wearer).Parts[0].Flesh, 3f);
    }

    [Fact]
    public void No_ability_harms_the_wearer_s_own_side()
    {
        using var fight = new Fight();
        var berserker = fight.Spawn(1000, 1, SpikeArmour.CuirassId);
        var chosen = fight.Spawn(1000, 1, ChosenPlateArmour.CuirassId, z: 1010);
        var mate = fight.Spawn(1014, 1);
        var hit = new PendingHit { Attacker = berserker, Victim = mate, Sequence = 1, Packet = new DamagePacket(10, 0, 0, 0, 1, 0) };
        fight.Abilities.HitLanding(fight.World, ref hit);
        Assert.Equal(10, hit.Packet.Cut);
        Assert.False(fight.Abilities.Unblockable(fight.World, chosen, mate));
        Assert.True(fight.Abilities.Unblockable(fight.World, chosen, fight.Spawn(1014, 2)));
    }

    [Fact]
    public void A_cuirass_without_its_greaves_has_no_ability()
    {
        using var fight = new Fight();
        var attacker = fight.Spawn(1000, 1, SpikeArmour.CuirassId, whole: false);
        var victim = fight.Spawn(1014, 2);
        var hit = new PendingHit { Attacker = attacker, Victim = victim, Sequence = 1, Packet = new DamagePacket(10, 0, 0, 0, 1, 0) };
        fight.Abilities.HitLanding(fight.World, ref hit);
        Assert.Equal(10, hit.Packet.Cut);
        Assert.False(fight.Abilities.Unblockable(fight.World, fight.Spawn(1030, 1, ChosenPlateArmour.CuirassId, whole: false), victim));
    }

    [Fact]
    public void A_blocked_attacker_of_a_Storm_Raider_is_sometimes_staggered()
    {
        static (int Staggers, int Numbers) Staggers(string? cuirass)
        {
            using var fight = new Fight();
            var attacker = fight.Spawn(1000, 1, attack: 40);
            var defender = fight.Spawn(1014, 2, cuirass, attack: 1, defence: 95);
            fight.Order(attacker, defender);
            fight.Order(defender, attacker);
            fight.World.Floaters = new();
            int count = 0;
            bool was = false;
            for (int k = 0; k < 6000; k++)
            {
                fight.World.RunTick();
                var state = fight.Combat.StateOf(attacker);
                bool stumbling = state.StumbleClip >= 0 && fight.World.Tick < state.StunUntil;
                if (stumbling && !was) count++;
                was = stumbling;
            }

            // the counter's own number: a point of blunt and nothing else, over the attacker
            int numbers = fight.World.Floaters.Count(f => f.Target == attacker && f.Damage == new HitDamage(0, CuirassAbilitySystem.CounterDamage, 0));
            return (fight.Defences.Count(d => d.Kind == CombatDefenceKind.Blocked) == 0 ? -1 : count, numbers);
        }

        // ordinary hits stumble the attacker too, so the counter is told by its own damage number
        var bare = Staggers(null);
        Assert.True(bare.Staggers >= 0); // there were blocks to counter
        Assert.Equal(0, bare.Numbers);
        var countered = Staggers(CrabArmour.ChestId);
        Assert.True(countered.Numbers > 0);
        Assert.Equal(0, Staggers(RocketArmour.CuirassId).Numbers);
    }
}
