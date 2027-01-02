using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using NUnit.Framework;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;

namespace RebalancedCrests.Tests;

/// <summary>
/// What the custom menu shows for the real settings of the mod.
/// </summary>
public class SettingTreeTests
{
    private ConfigFile _config;

    [SetUp]
    public void SetUp()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, TestContext.CurrentContext.Test.ID + ".cfg");
        File.Delete(path);
        _config = new ConfigFile(path, false) { SaveOnConfigSet = false };
        RebalancedCrests.CreateTweaks(_config);
    }

    [Test]
    public void EverySettingAppearsOnce()
    {
        foreach (var section in Sections())
        {
            var shown = SettingTree.Build(section).SelectMany(group => group.Nodes).Select(node => node.Entry);

            Assert.That(shown, Is.EquivalentTo(section), section.Key);
        }
    }

    [Test]
    public void ASettingIsDirectlyBelowTheOneItBelongsTo()
    {
        var nodes = SettingTree.Build(Section("Beast")).Single(group => group.Title == "Fury").Nodes;

        Assert.That(nodes.Select(node => new string('>', node.Depth) + SettingText.Name(node.Entry.Definition.Key)), Is.EqualTo(new[]
        {
            "Flat duration", ">Duration seconds", "Kill heals the rest", "Needle Strike heals more", ">Needle Strike masks",
            "Blink on Hornet before ending", ">Blink seconds", ">Blink speed", ">Blink sound", ">>Heartbeat quiet volume",
            ">>Heartbeat end volume",
        }));
    }

    [TestCase("Vanilla")]
    [TestCase("StrikeOnceInPlace")]
    [TestCase("SwingTwice", "After first swipe", "After second swipe")]
    [TestCase("StrikeTwice", "After first swipe", "After second swipe", "Damage per hit")]
    public void NeedleStrikeStyleDecidesWhatElseIsShown(string style, params string[] shown)
    {
        Entry("Beast", "Needle Strike - Style").SetSerializedValue(style);

        Assert.That(Used("Beast", "Needle Strike - "), Is.EqualTo(new[] { "Style" }.Concat(shown)));
    }

    [TestCase("Vanilla", 0, 0)]
    [TestCase("CriticalStrike", 3, 0)]
    [TestCase("HarpNeedleStrike", 0, 6)]
    public void WandererModeShowsOnlyItsOwnSettings(string mode, int criticalStrike, int harpNeedleStrike)
    {
        Entry("Wanderer", "Rework - Mode").SetSerializedValue(mode);

        Assert.That(Used("Wanderer", "Critical Strike - "), Has.Count.EqualTo(criticalStrike));
        Assert.That(Used("Wanderer", "Harp Needle Strike - "), Has.Count.EqualTo(harpNeedleStrike));
    }

    [Test]
    public void SettingsBelowAHiddenSettingAreHiddenToo()
    {
        Entry("Beast", "Fury - Blink on Hornet before ending").BoxedValue = false;

        Assert.That(SettingLinks.IsUsed(Entry("Beast", "Fury - Heartbeat end volume")), Is.False);
    }

    /// <summary>
    /// A number next to a switch is only used while the switch is on. Catches a new tweak without a link.
    /// </summary>
    [Test]
    public void EveryNumberBelongsToAnotherSetting()
    {
        var alone = _config.Select(pair => pair.Value)
            .Where(entry => entry.SettingType == typeof(int) || entry.SettingType == typeof(float))
            .Where(entry => SettingLinks.Parent(entry) == null);

        Assert.That(alone.Select(entry => entry.Definition.ToString()), Is.Empty);
    }

    private IEnumerable<IGrouping<string, ConfigEntryBase>> Sections()
    {
        return _config.Select(pair => pair.Value).GroupBy(entry => entry.Definition.Section);
    }

    private IGrouping<string, ConfigEntryBase> Section(string name) => Sections().Single(section => section.Key == name);

    private ConfigEntryBase Entry(string section, string key) => Section(section).Single(entry => entry.Definition.Key == key);

    private List<string> Used(string section, string prefix)
    {
        return Section(section).Where(entry => entry.Definition.Key.StartsWith(prefix) && SettingLinks.IsUsed(entry))
            .Select(entry => SettingText.Name(entry.Definition.Key)).ToList();
    }
}
