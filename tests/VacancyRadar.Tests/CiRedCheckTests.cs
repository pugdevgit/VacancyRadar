namespace VacancyRadar.Tests;

// Temporary: proves that a failing test turns CI red. Never merge this branch.
public class CiRedCheckTests
{
    [Fact]
    public void Deliberate_failure_to_check_that_ci_turns_red()
    {
        Assert.Fail("Deliberate failure: CI must turn red on this branch.");
    }
}
