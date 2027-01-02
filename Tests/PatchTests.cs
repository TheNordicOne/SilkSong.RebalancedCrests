using System.Linq;
using HarmonyLib;
using NUnit.Framework;

namespace RebalancedCrests.Tests;

public class PatchTests
{
    private Harmony _harmony;

    [SetUp]
    public void SetUp() => _harmony = new Harmony("tests");

    [TearDown]
    public void TearDown() => _harmony.UnpatchSelf();

    [Test]
    public void EveryPatchAppliesToTheInstalledGame()
    {
        Assert.DoesNotThrow(() => _harmony.PatchAll(typeof(RebalancedCrests).Assembly));
    }

    /// <summary>
    /// Issue 3: a patch that failed stopped this hook from being installed, so tweaks were not applied on load.
    /// </summary>
    [Test]
    public void TweaksAreAppliedWhenTheHeroStarts()
    {
        _harmony.PatchAll(typeof(RebalancedCrests).Assembly);

        var patches = Harmony.GetPatchInfo(AccessTools.Method(typeof(HeroController), "Start"));

        Assert.That(patches?.Postfixes.Select(patch => patch.owner), Does.Contain("tests"));
    }

    /// <summary>
    /// The second swing of the StrikeTwice styles reads this private field to hit enemies that stayed inside the blade.
    /// </summary>
    [Test]
    public void DamageEnemiesTracksTheCollidersInside()
    {
        var field = AccessTools.Field(typeof(DamageEnemies), "enteredColliders");

        Assert.That(field?.FieldType, Is.EqualTo(typeof(System.Collections.Generic.HashSet<UnityEngine.Collider2D>)));
    }
}
