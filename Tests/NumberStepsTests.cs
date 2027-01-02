using NUnit.Framework;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;

namespace RebalancedCrests.Tests;

public class NumberStepsTests
{
    [TestCase(1f, 1, 1.5f)]
    [TestCase(1f, -1, 1f)]
    [TestCase(20f, 1, 20f)]
    [TestCase(1.2f, 1, 1.5f)]
    [TestCase(1.2f, -1, 1f)]
    public void NextStaysOnTheGridAndInTheRange(float value, int direction, float expected)
    {
        Assert.That(new NumberSteps(1f, 20f, 0.5f).Next(value, direction), Is.EqualTo(expected).Within(0.0001f));
    }

    /// <summary>
    /// The vanilla windup of 0.1583 seconds is not a multiple of a round step, but the end of the range.
    /// </summary>
    [Test]
    public void TheEndOfTheRangeCanBeReached()
    {
        var steps = new NumberSteps(0f, 0.1583f);

        Assert.That(steps.Next(0.15f, 1), Is.EqualTo(0.1583f).Within(0.0001f));
        Assert.That(steps.Nearest(1f), Is.EqualTo(0.1583f).Within(0.0001f));
    }

    [Test]
    public void AShareOfTheRangeSnapsToTheGrid()
    {
        Assert.That(new NumberSteps(10, 100, 1f).Nearest(0.7201f), Is.EqualTo(75f));
    }
}
