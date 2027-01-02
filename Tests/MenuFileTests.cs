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
    private List<(ConfigDefinition Setting, bool IsInside)> _written;
    private List<string> _unknown;

    [SetUp]
    public void SetUp()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, TestContext.CurrentContext.Test.ID + ".cfg");
        File.Delete(path);
        _config = new ConfigFile(path, false) { SaveOnConfigSet = false };
        Tweak.BindGeneral(_config);
        _ = new Presets(_config);
        RebalancedCrests.CreateTweaks(_config);

        _written = [];
        _unknown = [];
        var file = JsonNode.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "nordicmodmenu.json")));
        foreach (var (page, heading, entry) in file.AsObject().SelectMany(page => Inside(page.Value).Select(heading => (page.Key, heading.Key, heading.Value))))
        {
            Assert.That(_config.Keys.Any(key => key.Section == page && key.Key.StartsWith(heading + " - ")), $"{page} has no heading {heading}");
            Read(page, entry, null);
        }
    }

    [Test]
    public void EveryNameInTheFileIsASettingOrAnOption()
    {
        Assert.That(_unknown, Is.Empty);
    }

    [Test]
    public void EverySettingIsInTheFile()
    {
        Assert.That(_config.Keys, Is.EquivalentTo(_written.Select(one => one.Setting).Distinct()));
    }

    /// <summary>
    /// A number next to a switch is only used while the switch is on.
    /// </summary>
    [Test]
    public void EveryNumberIsInsideAnotherSetting()
    {
        var numbers = _written.Where(one => _config[one.Setting].SettingType == typeof(int) || _config[one.Setting].SettingType == typeof(float));

        Assert.That(numbers.Where(one => !one.IsInside), Is.Empty);
    }

    private void Read(string page, JsonNode entry, ConfigEntryBase parent)
    {
        foreach (var (name, inside) in Inside(entry))
        {
            var key = new ConfigDefinition(page, name);
            if (_config.ContainsKey(key))
            {
                _written.Add((key, parent != null));
                Read(page, inside, _config[key]);
            }
            else if (parent != null && parent.SettingType.IsEnum && Enum.GetNames(parent.SettingType).Contains(name))
            {
                Read(page, inside, parent);
            }
            else
            {
                _unknown.Add($"{page}: {name}");
            }
        }
    }

    /// <summary>
    /// Everything in { }. Other values are properties like the colour.
    /// </summary>
    private static IEnumerable<KeyValuePair<string, JsonNode>> Inside(JsonNode entry) => entry.AsObject().Where(one => one.Value is JsonObject);
}
