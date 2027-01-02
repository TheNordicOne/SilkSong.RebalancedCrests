using NUnit.Framework;
using RebalancedCrests.Crests.Beast;

namespace RebalancedCrests.Tests;

/// <summary>
/// How far Hornet follows an enemy after a Needle Strike hit.
/// </summary>
public class ChaseTests
{
    [TestCase(3f, 0f, 2f, TestName = "StopsInFrontOfTheEnemy")]
    [TestCase(0.5f, 0f, 0f, TestName = "StaysWhenTheEnemyIsRightThere")]
    [TestCase(-2f, 0f, 0f, TestName = "StaysWhenSheIsInsideTheEnemy")]
    [TestCase(20f, 0f, 4f, TestName = "NeverGoesFartherThanFourUnits")]
    [TestCase(20f, 3f, 1f, TestName = "CountsWhatSheAlreadyMoved")]
    [TestCase(20f, 5f, 0f, TestName = "NeverMovesBackAfterFourUnits")]
    public void RemainingDistance(float gap, float moved, float expected)
    {
        Assert.That(Chase.Remaining(gap, moved), Is.EqualTo(expected).Within(0.001f));
    }

    [TestCase(4f, 1f, TestName = "StopKeepsTheWholeLeapSpeedWhenTheEnemyIsFarAway")]
    [TestCase(0.825f, 0.5f, TestName = "StopSlowsTheLeapWhenTheEnemyIsClose")]
    [TestCase(-1f, 0f, TestName = "StopDoesNotLeapWhenSheIsInsideTheEnemy")]
    public void StopNeverReachesTheEnemy(float gap, float expectedShare)
    {
        Assert.That(Chase.ShareWithoutContact(gap, 15f), Is.EqualTo(expectedShare).Within(0.001f));
    }
}
