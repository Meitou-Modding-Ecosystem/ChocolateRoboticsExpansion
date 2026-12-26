namespace ChocolateRoboticsExpansion;

/// <summary>
/// How a power armour holds its wearer's body so that its plates clear the limbs (<see cref="ArmourFrame"/>, display only). Distances are in game
/// units (10 to a metre), angles in degrees; a zero leaves that part of the body as the animation has it.
/// </summary>
public sealed record FrameShape
{
    /// <summary>
    /// The least distance of a hanging wrist from the middle: this plus <see cref="WristPerThigh"/> times the thigh joint's distance from the
    /// middle, which grows with the body's build as the plates do (women about 37 cm, the bulkiest men about 43 cm). 0: wrists as animated.
    /// </summary>
    public float WristNarrowest { get; init; }

    /// <summary>
    /// What each unit of the thigh joint's distance from the middle adds to <see cref="WristNarrowest"/>.
    /// </summary>
    public float WristPerThigh { get; init; }

    /// <summary>
    /// How far each shoulder joint is moved out along the line between the shoulders, the whole arm with it.
    /// </summary>
    public float ShoulderOut { get; init; }

    /// <summary>
    /// How far each thigh is turned out from the hip, the shin turned back by as much so that the foot keeps its line; the pelvis comes down by
    /// what that lifts the feet, so they stay on the ground.
    /// </summary>
    public float LegSpread { get; init; }

    /// <summary>
    /// Whether the off (left) arm is held clear of the body in the combat stance, attacks and blocks: the weapon sits in the right hand alone, so
    /// the left hand on its handle is only looks.
    /// </summary>
    public bool OffArmClear { get; init; }

    /// <summary>
    /// The held-clear off arm's upper arm: its angle out from hanging at the side.
    /// </summary>
    public float OffArmOut { get; init; } = 30;

    /// <summary>
    /// The held-clear off arm's upper arm: its angle back from hanging at the side.
    /// </summary>
    public float OffArmBack { get; init; } = 10;

    /// <summary>
    /// The held-clear off arm's elbow: how far the forearm is bent forward from the upper arm's line.
    /// </summary>
    public float OffArmElbow { get; init; } = 70;

    /// <summary>
    /// The Holy Redeemer and Unholy Defiler cuirasses: hanging wrists held out past the hip plates, which otherwise enclose them.
    /// </summary>
    public static FrameShape Redeemer { get; } = new() { WristNarrowest = 2.3f, WristPerThigh = 1.6f };

    /// <summary>
    /// A chunky power armour with a domed torso (the block-out's measures): shoulders out past the dome, the legs apart and the off arm clear.
    /// </summary>
    public static FrameShape Chunky { get; } = new() { ShoulderOut = 2.5f, LegSpread = 12, OffArmClear = true };

    /// <summary>
    /// The shapes the console's <c>armourframe try</c> offers, by name.
    /// </summary>
    public static IReadOnlyDictionary<string, FrameShape> Named { get; } = new Dictionary<string, FrameShape>(StringComparer.OrdinalIgnoreCase)
    {
        ["redeemer"] = Redeemer,
        ["chunky"] = Chunky,
    };
}
