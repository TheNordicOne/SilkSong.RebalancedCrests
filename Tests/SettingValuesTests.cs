using System;
using System.IO;
using BepInEx.Configuration;
using NUnit.Framework;
using RebalancedCrests.Menu;
using UnityEngine;

namespace RebalancedCrests.Tests;

/// <summary>
/// The menu has to cope with every type of setting a mod can have.
/// </summary>
public class SettingValuesTests
{
    [Flags]
    private enum Several
    {
        One = 1,
        Two = 2,
    }

    private enum Single
    {
        First,
        Second,
    }

    private ConfigFile _config;

    [SetUp]
    public void SetUp()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, TestContext.CurrentContext.Test.ID + ".cfg");
        _config = new ConfigFile(path, false) { SaveOnConfigSet = false };
    }

    [Test]
    public void EnumsAndListsAreChoices()
    {
        Assert.That(SettingValues.Options(Bind(Single.First)), Is.EqualTo(new[] { Single.First, Single.Second }));
        Assert.That(SettingValues.Options(Bind("b", new AcceptableValueList<string>("a", "b"))), Is.EqualTo(new[] { "a", "b" }));
        Assert.That(SettingValues.Options(Bind(2, new AcceptableValueList<int>(2, 4))), Is.EqualTo(new[] { 2, 4 }));
    }

    [Test]
    public void FlagsKeysAndFreeValuesAreNoChoices()
    {
        Assert.That(SettingValues.Options(Bind(Several.One)), Is.Null);
        Assert.That(SettingValues.Options(Bind(KeyCode.A)), Is.Null);
        Assert.That(SettingValues.Options(Bind("text")), Is.Null);
    }

    [Test]
    public void EveryRangedNumberHasSteps()
    {
        Assert.That(SettingValues.Steps(Bind(1, new AcceptableValueRange<int>(0, 5))).Next(1f, 1), Is.EqualTo(2f));
        Assert.That(SettingValues.Steps(Bind(1L, new AcceptableValueRange<long>(0, 5))).Next(1f, 1), Is.EqualTo(2f));
        Assert.That(SettingValues.Steps(Bind(1.0, new AcceptableValueRange<double>(0, 15))).Next(1f, 1), Is.EqualTo(1.5f));
        Assert.That(SettingValues.Steps(Bind(1)), Is.Null);
    }

    [Test]
    public void NumbersKeepTheirType()
    {
        var whole = Bind((byte)1, new AcceptableValueRange<byte>(0, 5));
        var fraction = Bind(1.0, new AcceptableValueRange<double>(0, 15));

        SettingValues.SetNumber(whole, 3f);
        SettingValues.SetNumber(fraction, 0.1f);

        Assert.That(whole.BoxedValue, Is.EqualTo((byte)3));
        Assert.That(fraction.BoxedValue, Is.EqualTo(0.1));
    }

    [TestCase("12", true, 12)]
    [TestCase(" 12 ", true, 12)]
    [TestCase("twelve", false, 1)]
    [TestCase("", false, 1)]
    public void TypedNumbersAreOnlyTakenIfValid(string text, bool isValid, int expected)
    {
        var entry = Bind(1);

        Assert.That(SettingValues.TrySetText(entry, text), Is.EqualTo(isValid));
        Assert.That(entry.BoxedValue, Is.EqualTo(expected));
    }

    [Test]
    public void TextsAreTypedWithoutEscaping()
    {
        var entry = Bind("old");

        SettingValues.TrySetText(entry, @"C:\new ""folder""");

        Assert.That(entry.BoxedValue, Is.EqualTo(@"C:\new ""folder"""));
        Assert.That(SettingValues.ToText(entry), Is.EqualTo(@"C:\new ""folder"""));
    }

    [Test]
    public void AColourRoundedBySavingIsStillTheDefault()
    {
        var entry = Bind(new Color(0.2f, 0.7f, 0.4f, 1f));

        entry.SetSerializedValue(entry.GetSerializedValue());
        Assert.That(SettingValues.IsDefault(entry), Is.True);

        entry.BoxedValue = Color.red;
        Assert.That(SettingValues.IsDefault(entry), Is.False);
    }

    private ConfigEntryBase Bind<T>(T value, AcceptableValueBase accepted = null)
    {
        return _config.Bind("Section", "Key " + Guid.NewGuid(), value, new ConfigDescription("", accepted));
    }
}
