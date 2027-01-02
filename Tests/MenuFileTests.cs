using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using BepInEx.Configuration;
using NUnit.Framework;
using RebalancedCrests.Core;

namespace RebalancedCrests.Tests;

/// <summary>
/// nordicmodmenu.json names the settings of the mod, so it has to change with them.
/// </summary>
public class MenuFileTests
{
    private ConfigFile _config;
    private List<(ConfigDefinition Setting, JsonObject Fields)> _described;

    [SetUp]
    public void SetUp()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, TestContext.CurrentContext.Test.ID + ".cfg");
        File.Delete(path);
        _config = new ConfigFile(path, false) { SaveOnConfigSet = false };
        _ = new Presets(_config);
        RebalancedCrests.CreateTweaks(_config);

        var file = JsonNode.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "nordicmodmenu.json")));
        _described = file["pages"].AsObject().SelectMany(page => (page.Value["settings"]?.AsObject() ?? new JsonObject())
            .Select(setting => (new ConfigDefinition(page.Key, setting.Key), setting.Value.AsObject()))).ToList();
    }

    [Test]
    public void EverySettingInTheFileExists()
    {
        Assert.That(_described.Select(one => one.Setting), Is.SubsetOf(_config.Keys));
    }

    [Test]
    public void EveryParentExistsAndCanHaveTheValues()
    {
        foreach (var (setting, fields) in _described.Where(one => one.Fields.ContainsKey("parent")))
        {
            var parent = new ConfigDefinition(setting.Section, (string)fields["parent"]);
            Assert.That(_config.Keys, Does.Contain(parent), setting.ToString());
            var type = _config[parent].SettingType;
            var values = fields["parentValues"]?.AsArray().Select(value => (string)value).ToList();
            Assert.That(values ?? ["True"], Is.SubsetOf(type == typeof(bool) ? ["True"] : Enum.GetNames(type)), setting.ToString());
        }
    }

    /// <summary>
    /// A number next to a switch is only used while the switch is on. Catches a new tweak without a parent.
    /// </summary>
    [Test]
    public void EveryNumberBelongsToAnotherSetting()
    {
        var numbers = _config.Select(pair => pair.Value)
            .Where(entry => entry.SettingType == typeof(int) || entry.SettingType == typeof(float)).Select(entry => entry.Definition);

        Assert.That(numbers, Is.SubsetOf(_described.Where(one => one.Fields.ContainsKey("parent")).Select(one => one.Setting)));
    }
}
