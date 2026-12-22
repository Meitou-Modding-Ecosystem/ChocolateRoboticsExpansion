namespace ChocolateRoboticsExpansion;

/// <summary>
/// What the surgeon's skill (0 to 100: Medic, Robotics on a robot) makes of an operation (docs/surgery.md "Numbers").
/// </summary>
public static class SurgeryNumbers
{
    /// <summary>
    /// The chance that an operation goes wrong: 60% without skill, one point less for each point of it, never under 2%.
    /// </summary>
    public static float BotchChance(float skill) => Math.Clamp(60 - skill, 2, 60) / 100;

    /// <summary>
    /// The game hours an operation takes: 1.5 without skill, 0.5 at 100.
    /// </summary>
    public static double Hours(float skill) => Lerp(1.5f, 0.5f, skill);

    /// <summary>
    /// The blood lost: 30 without skill, 5 at 100; twice that when it went wrong.
    /// </summary>
    public static float BloodLoss(float skill, bool botched) => Lerp(30, 5, skill) * (botched ? 2 : 1);

    /// <summary>
    /// The game hours the patient is weak afterwards: 48 without skill, 12 at 100; twice that when it went wrong.
    /// </summary>
    public static float RecoveryHours(float skill, bool botched) => Lerp(48, 12, skill) * (botched ? 2 : 1);

    static float Lerp(float none, float full, float skill) => none + (full - none) * Math.Clamp(skill / 100, 0, 1);
}
