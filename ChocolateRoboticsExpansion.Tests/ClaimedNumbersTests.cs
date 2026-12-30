namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// The task types the code claims are the ones the README's <c>## Numbers</c> lists, so the block registered in GutenStructure covers them and no
/// other mod's block (Apprenticeship's 5400-5499) does.
/// </summary>
public sealed class ClaimedNumbersTests
{
    [Fact]
    public void Every_claimed_task_type_is_listed_in_the_block()
    {
        int[] claimed = [(int)SurgerySystem.Row, (int)ChipWork.Row];

        Assert.All(claimed, n => Assert.Contains(n, NumbersTests.Listed()));
        Assert.Equal(claimed.Length, claimed.Distinct().Count());
    }
}
