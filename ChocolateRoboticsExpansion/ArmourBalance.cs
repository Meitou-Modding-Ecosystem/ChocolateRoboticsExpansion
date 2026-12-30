namespace ChocolateRoboticsExpansion;

/// <summary>
/// A stat that goes up with quality: what it is at Prototype and at Masterwork, evenly spaced between them.
/// </summary>
public readonly record struct Graded(float Worst, float Best)
{
    /// <summary>
    /// The value at grade <paramref name="grade"/>, 0 (Prototype) to 5 (Masterwork), to the nearest whole number.
    /// </summary>
    public int AtGrade(int grade) => (int)MathF.Round(Worst + (Best - Worst) * Math.Clamp(grade, 0, 5) / 5f, MidpointRounding.AwayFromZero);

    /// <summary>
    /// The value at <paramref name="quality"/>, 0.05 (Prototype) to 0.95 (Masterwork).
    /// </summary>
    public float At(float quality) => Worst + (Best - Worst) * Math.Clamp((quality - 0.05f) / 0.9f, 0, 1);
}

/// <summary>
/// One piece's row of the balance table (docs/exoskeletons.md "Balance"): every number its armour has. Cut, blunt and harpoon resistance,
/// defence and strength go by quality; a multiplier of 1 and a bonus of 0 change nothing. Cut and blunt are shares, harpoon is points.
/// </summary>
public sealed record Balance(float Weight)
{
    public (string Part, int Percent)[] Coverage { get; init; } = [];
    public float Stun { get; init; }
    public Graded Cut { get; init; }
    public Graded Blunt { get; init; }
    public Graded Harpoon { get; init; }
    public float Price { get; init; } = 1;
    public int Attack { get; init; }

    /// <summary>A flat loss of melee defence, the game's own field.</summary>
    public int DefencePenalty { get; init; }

    /// <summary>A gain of melee defence by the piece's own quality.</summary>
    public Graded Defence { get; init; }

    public int MartialArts { get; init; }
    public float Dexterity { get; init; } = 1;
    public float Dodge { get; init; } = 1;
    public float Crossbows { get; init; } = 1;
    public int Perception { get; init; }
    public float Damage { get; init; } = 1;
    public float Assassination { get; init; } = 1;
    public float Stealth { get; init; } = 1;
    public int Athletics { get; init; }
    public float CombatSpeed { get; init; } = 1;

    /// <summary>Added to melee attack, melee defence and martial arts inside a building.</summary>
    public int Indoors { get; init; }

    /// <summary>Added to strength while a powered cuirass is worn, by that cuirass's quality.</summary>
    public Graded Strength { get; init; }

    /// <summary>Multiplies carrying capacity while a powered cuirass is worn.</summary>
    public float Carry { get; init; } = 1;
}

/// <summary>
/// The balance table's rows, by record number. The Unholy Defiler pieces share the Holy Redeemer's.
/// </summary>
public static class ArmourBalance
{
    const string Head = CrabArmour.Head, Chest = CrabArmour.Chest, Stomach = CrabArmour.Stomach, LeftArm = CrabArmour.LeftArm,
        RightArm = CrabArmour.RightArm, LeftLeg = CrabArmour.LeftLeg, RightLeg = CrabArmour.RightLeg;

    /// <summary>
    /// The rocket pack's own stats, on top of its wearer's armour.
    /// </summary>
    public static readonly Balance Pack = new(18) { DefencePenalty = -2, Athletics = 5 };

    static readonly Dictionary<int, Balance> Rows = new()
    {
        [4054] = new(34) // Crazaku Storm Raider Cuirass
        {
            Coverage = [(Chest, 90), (Stomach, 90), (LeftArm, 85), (RightArm, 85)], Stun = 0.1f, Cut = new(0.2f, 0.9f),
            Blunt = new(0.08f, 0.66f), Harpoon = new(5, 103), Price = 4, Attack = -4, Defence = new(6, 25), MartialArts = -10, Dexterity = 0.9f,
            Crossbows = 0.8f, Assassination = 0.1f, Stealth = 0.25f, Strength = new(2, 8), Carry = 1.2f
        },
        [4056] = new(9) // Crazaku Storm Raider Helmet
        {
            Coverage = [(Head, 100)], Stun = 0.15f, Cut = new(0.25f, 0.85f), Blunt = new(0.11f, 0.7f), Harpoon = new(9, 90), Price = 5,
            Attack = -1, Defence = new(2, 10), MartialArts = -10, Dexterity = 0.9f, Crossbows = 0.2f
        },
        [4058] = new(25) // Crazaku Storm Raider Greaves
        {
            Coverage = [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], Stun = 0.1f, Cut = new(0.18f, 0.77f), Blunt = new(0.1f, 0.54f),
            Harpoon = new(0, 81), Price = 5, Attack = -1, Defence = new(5, 12), MartialArts = -10, Dexterity = 0.9f, Assassination = 0.1f,
            Stealth = 0.25f, Strength = new(1, 5), Carry = 1.1f
        },
        [4081] = new(8) // Crazaku Storm Raider Boots
        {
            Coverage = [(LeftLeg, 25), (RightLeg, 25)], Stun = 0.1f, Cut = new(0.12f, 0.74f), Blunt = new(0.1f, 0.51f), Harpoon = new(-4, 76),
            Price = 2.5f, Attack = -1, Defence = new(2, 10), MartialArts = -10, Dexterity = 0.9f, Assassination = 0.1f, Stealth = 0.2f
        },
        [4061] = new(26) // Berserker Cuirass
        {
            Coverage = [(Chest, 90), (Stomach, 80), (LeftArm, 75), (RightArm, 75)], Stun = 0.1f, Cut = new(0.14f, 0.9f),
            Blunt = new(0.04f, 0.66f), Harpoon = new(5, 103), Price = 4, Attack = 2, Defence = new(2, 10), MartialArts = -10, Dexterity = 0.95f,
            Dodge = 0.95f, Crossbows = 0.8f, Perception = -2, Damage = 1.2f, Assassination = 0.1f, Stealth = 0.1f, Athletics = -10,
            CombatSpeed = 1.05f, Indoors = -2, Strength = new(6, 25), Carry = 2
        },
        [4063] = new(15) // Berserker Helm
        {
            Coverage = [(Head, 100)], Stun = 0.15f, Cut = new(0.18f, 0.85f), Blunt = new(0.07f, 0.7f), Harpoon = new(9, 90), Price = 5,
            Attack = 2, Defence = new(1, 6), MartialArts = -10, Dexterity = 0.95f, Dodge = 0.95f, Crossbows = 0.2f, Perception = -2,
            Damage = 1.05f, Stealth = 0.5f, Indoors = -2, Strength = new(1, 6)
        },
        [4065] = new(14) // Berserker Greaves
        {
            Coverage = [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], Stun = 0.1f, Cut = new(0.1f, 0.77f), Blunt = new(0.08f, 0.54f),
            Harpoon = new(0, 81), Price = 4, Attack = 2, Defence = new(1, 6), MartialArts = -10, Dexterity = 0.95f, Dodge = 0.95f,
            Perception = -2, Damage = 1.1f, Assassination = 0.1f, Stealth = 0.25f, CombatSpeed = 1.05f, Indoors = -2, Strength = new(2, 10),
            Carry = 1.2f
        },
        [4067] = new(4) // Berserker Boots
        {
            Coverage = [(LeftLeg, 20), (RightLeg, 20)], Cut = new(0.14f, 0.81f), Blunt = new(0.03f, 0.57f), Harpoon = new(4, 86), Attack = 2,
            Defence = new(1, 6), MartialArts = -10, Dexterity = 0.95f, Dodge = 0.95f, Perception = -2, Damage = 1.05f, Assassination = 0.1f,
            Stealth = 0.5f, Indoors = -2, Strength = new(1, 10)
        },
        [4070] = new(18) // Rocket Plate Cuirass
        {
            Coverage = [(Chest, 90), (Stomach, 80), (LeftArm, 75), (RightArm, 75)], Stun = 0.1f, Cut = new(0.14f, 0.5f),
            Blunt = new(0.1f, 0.66f), Harpoon = new(5, 103), Price = 4, Attack = 1, DefencePenalty = -1, MartialArts = -2, Dexterity = 1.05f,
            Dodge = 1.1f, Crossbows = 0.9f, Assassination = 0.8f, Stealth = 0.5f, Athletics = 10, CombatSpeed = 1.1f, Indoors = 2,
            Strength = new(2, 8), Carry = 1.2f
        },
        [4072] = new(7) // Rocket Plate Helm
        {
            Coverage = [(Head, 100)], Stun = 0.15f, Cut = new(0.18f, 0.55f), Blunt = new(0.12f, 0.7f), Harpoon = new(9, 90), Price = 5,
            Attack = 1, DefencePenalty = -1, MartialArts = -2, Dexterity = 1.05f, Crossbows = 0.75f, Assassination = 0.9f, Indoors = 2
        },
        [4074] = new(10) // Rocket Plate Greaves
        {
            Coverage = [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], Stun = 0.1f, Cut = new(0.1f, 0.57f), Blunt = new(0.1f, 0.54f),
            Harpoon = new(0, 81), Price = 4, Attack = 1, DefencePenalty = -1, MartialArts = -2, Dexterity = 1.05f, Dodge = 1.3f,
            Assassination = 0.4f, Stealth = 0.25f, Athletics = 10, CombatSpeed = 1.1f, Indoors = 2, Strength = new(1, 5), Carry = 1.1f
        },
        [4076] = new(4) // Rocket Plate Boots
        {
            Coverage = [(LeftLeg, 20), (RightLeg, 20)], Cut = new(0.14f, 0.61f), Blunt = new(0.12f, 0.57f), Harpoon = new(4, 86), Attack = 1,
            DefencePenalty = -1, MartialArts = -2, Dexterity = 1.05f, Dodge = 1.1f, Assassination = 0.8f, Stealth = 0.5f, CombatSpeed = 1.05f,
            Indoors = 2
        },
        [4089] = new(20) // Hatamoto Cuirass
        {
            Coverage = [(Chest, 100), (Stomach, 85), (LeftArm, 85), (RightArm, 85)], Stun = 0.1f, Cut = new(0.14f, 0.81f),
            Blunt = new(0.03f, 0.62f), Harpoon = new(4, 86), Attack = -4, Defence = new(2, 10), MartialArts = -10, Dexterity = 0.95f,
            Damage = 0.85f, Assassination = 0.5f, Stealth = 0.1f, Strength = new(2, 12), Carry = 1.2f
        },
        [4091] = new(9) // Hatamoto Helm
        {
            Coverage = [(Head, 100)], Stun = 0.3f, Cut = new(0.23f, 0.9f), Blunt = new(0.09f, 0.63f), Harpoon = new(14, 94), Defence = new(1, 6),
            Dexterity = 0.95f, Crossbows = 0.9f, Perception = 2
        },
        [4093] = new(20) // Hatamoto Greaves
        {
            Coverage = [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], Stun = 0.1f, Cut = new(0.14f, 0.81f), Blunt = new(0.03f, 0.62f),
            Harpoon = new(4, 86), Defence = new(1, 6), MartialArts = -10, Dexterity = 0.95f, Dodge = 0.9f, Carry = 1.1f
        },
        [4095] = new(5) // Hatamoto Boots
        {
            Coverage = [(LeftLeg, 40), (RightLeg, 40)], Cut = new(0.14f, 0.81f), Blunt = new(0.03f, 0.62f), Harpoon = new(4, 86),
            Defence = new(1, 6), MartialArts = -5, Dexterity = 0.95f
        },
        [4097] = new(10) // Chosen Plate Cuirass
        {
            Coverage = [(Chest, 90), (Stomach, 70), (LeftArm, 75), (RightArm, 75)], Stun = 0.2f, Cut = new(0.14f, 0.5f),
            Blunt = new(0.03f, 0.62f), Harpoon = new(4, 86), Attack = 4, DefencePenalty = -3, MartialArts = 6, Dexterity = 0.95f, Dodge = 0.95f,
            Crossbows = 0.8f, Assassination = 0.5f, Stealth = 0.1f, CombatSpeed = 1.05f, Strength = new(2, 12), Carry = 1.2f
        },
        [4099] = new(6) // Chosen Plate Helm
        {
            Coverage = [(Head, 90)], Stun = 0.5f, Cut = new(0.18f, 0.55f), Blunt = new(0.09f, 0.63f), Harpoon = new(14, 94), Attack = 4,
            DefencePenalty = -3, MartialArts = 1, Dexterity = 0.95f, Crossbows = 0.9f, Perception = 2
        },
        [4101] = new(10) // Chosen Plate Greaves
        {
            Coverage = [(LeftLeg, 90), (RightLeg, 90), (Stomach, 40)], Stun = 0.15f, Cut = new(0.1f, 0.57f), Blunt = new(0.03f, 0.62f),
            Harpoon = new(4, 86), Attack = 4, DefencePenalty = -3, MartialArts = 4, Dexterity = 0.95f, Dodge = 0.9f, Crossbows = 0.8f,
            CombatSpeed = 1.1f, Strength = new(1, 7), Carry = 1.1f
        },
        [4103] = new(4) // Chosen Plate Boots
        {
            Coverage = [(LeftLeg, 20), (RightLeg, 20)], Stun = 0.05f, Cut = new(0.14f, 0.61f), Blunt = new(0.03f, 0.62f), Harpoon = new(4, 86),
            Attack = 4, DefencePenalty = -3, MartialArts = 1, Dexterity = 0.95f, Dodge = 0.95f
        },
        [4105] = new(20) // Holy Redeemer Cuirass
        {
            Coverage = [(Chest, 100), (Stomach, 85), (LeftArm, 85), (RightArm, 85)], Stun = 0.1f, Cut = new(0.14f, 0.81f),
            Blunt = new(0.03f, 0.62f), Harpoon = new(4, 86), Attack = -4, Defence = new(2, 10), MartialArts = -10, Dexterity = 0.95f,
            Assassination = 0.5f, Stealth = 0.1f, Strength = new(2, 12)
        },
        [4107] = new(9) // Holy Redeemer Helm
        {
            Coverage = [(Head, 100)], Stun = 0.3f, Cut = new(0.23f, 0.9f), Blunt = new(0.09f, 0.63f), Harpoon = new(14, 94), Defence = new(1, 6),
            Dexterity = 0.95f, Crossbows = 0.9f, Perception = 2
        },
        [4109] = new(20) // Holy Redeemer Greaves
        {
            Coverage = [(LeftLeg, 100), (RightLeg, 100), (Stomach, 50)], Stun = 0.1f, Cut = new(0.14f, 0.81f), Blunt = new(0.03f, 0.62f),
            Harpoon = new(4, 86), Defence = new(1, 6), MartialArts = -10, Dexterity = 0.95f, Dodge = 0.9f
        },
        [4111] = new(5) // Holy Redeemer Boots
        {
            Coverage = [(LeftLeg, 40), (RightLeg, 40)], Cut = new(0.14f, 0.81f), Blunt = new(0.03f, 0.62f), Harpoon = new(4, 86),
            Defence = new(1, 6), MartialArts = -5, Dexterity = 0.95f
        },
    };

    static readonly Dictionary<string, Balance> ById = Rows
        .Concat(Enumerable.Range(0, 4).Select(i => KeyValuePair.Create(4113 + 2 * i, Rows[4105 + 2 * i])))
        .ToDictionary(p => RoboticsData.IdOf(p.Key), p => p.Value);

    /// <summary>
    /// The row of the piece numbered <paramref name="number"/>.
    /// </summary>
    public static Balance Of(int number) => ById[RoboticsData.IdOf(number)];

    /// <summary>
    /// The row of the armour piece <paramref name="record"/>, null for any other item.
    /// </summary>
    public static Balance? Find(string record) => ById.GetValueOrDefault(record);
}
