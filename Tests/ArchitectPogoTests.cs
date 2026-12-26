using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;
using HutongGames.PlayMaker;
using Wait = HutongGames.PlayMaker.Actions.Wait;
using NUnit.Framework;
using RebalancedCrests.Core;
using RebalancedCrests.Crests.Architect;
using UnityEngine;

namespace RebalancedCrests.Tests;

/// <summary>
/// Issue 2. Runs the tweak in a PlayMaker FSM with the same states and clip lengths as Architect's down attack.
/// </summary>
public class ArchitectPogoTests
{
    private const float FrameSeconds = 0.001f;
    private const float ToleranceSeconds = 0.004f;
    private const float ChargeStartSeconds = 3 / 23.33333f;
    private const float ChargeClipSeconds = 8 / 23.33333f;
    private const float AnticSeconds = 2 / 24f;
    private const float TapSeconds = 0.05f;
    private const float Held = float.MaxValue;

    private Harmony _harmony;
    private ConfigFile _config;

    /// <summary>
    /// PlayMaker's events need its globals asset, which Unity loads in the game.
    /// </summary>
    [OneTimeSetUp]
    public void CreatePlayMakerGlobals()
    {
        var globals = (PlayMakerGlobals)RuntimeHelpers.GetUninitializedObject(typeof(PlayMakerGlobals));
        globals.Events = new List<string>();
        AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(globals, new IntPtr(1));
        AccessTools.Field(typeof(PlayMakerGlobals), "initialized").SetValue(globals, true);
        AccessTools.Field(typeof(PlayMakerGlobals), "instance").SetValue(null, globals);
        AccessTools.PropertySetter(typeof(PlayMakerGlobals), nameof(PlayMakerGlobals.IsPlaying)).Invoke(null, new object[] { true });
    }

    [SetUp]
    public void SetUp()
    {
        _harmony = new Harmony("tests");
        _harmony.Patch(AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime)),
            prefix: new HarmonyMethod(typeof(ArchitectPogoTests), nameof(FixedFrame)));
        // True in the game while Hornet's object is active
        _harmony.Patch(AccessTools.PropertyGetter(typeof(Fsm), nameof(Fsm.Active)),
            prefix: new HarmonyMethod(typeof(ArchitectPogoTests), nameof(AlwaysActive)));
        _config = new ConfigFile(Path.Combine(TestContext.CurrentContext.WorkDirectory, Path.GetRandomFileName()), false)
        {
            SaveOnConfigSet = false,
        };
        Tweak.BindGeneral(_config);
        Equip("Toolmaster");
    }

    [TearDown]
    public void TearDown()
    {
        _harmony.UnpatchSelf();
        PlayerData.instance = null;
    }

    [Test]
    public void IsOffByDefault()
    {
        Assert.That(new DrillPogoWindupTweak(_config).IsEnabled, Is.False);
    }

    [Test]
    public void TapHitsLikeVanillaWhenOff()
    {
        AssertAttack(Attack(enabled: false, windup: 0f, TapSeconds), "Uncharged", ChargeStartSeconds + AnticSeconds);
    }

    [Test]
    public void TapHitsOnReleaseWithoutWindup()
    {
        AssertAttack(Attack(enabled: true, windup: 0f, TapSeconds), "Uncharged", TapSeconds);
    }

    [Test]
    public void TapHitsAfterTheConfiguredWindup()
    {
        AssertAttack(Attack(enabled: true, windup: 0.1f, TapSeconds), "Uncharged", 0.1f);
    }

    [Test]
    public void HoldingStillChargesWithoutWindup()
    {
        AssertAttack(Attack(enabled: true, windup: 0f, Held), "Charged", ChargeClipSeconds);
    }

    [Test]
    public void HighestWindupIsVanilla()
    {
        AssertAttack(Attack(enabled: true, windup: 1f, TapSeconds), "Uncharged", ChargeStartSeconds + AnticSeconds);
        AssertAttack(Attack(enabled: true, windup: 1f, Held), "Charged", ChargeClipSeconds + AnticSeconds);
    }

    [Test]
    public void OtherCrestsAreNotChanged()
    {
        Equip("Witch");

        AssertAttack(Attack(enabled: true, windup: 0f, TapSeconds), "Uncharged", ChargeStartSeconds + AnticSeconds);
    }

    private static void AssertAttack((string Attack, float Seconds) actual, string attack, float seconds)
    {
        Assert.That(actual.Attack, Is.EqualTo(attack));
        Assert.That(actual.Seconds, Is.EqualTo(seconds).Within(ToleranceSeconds));
    }

    /// <summary>
    /// Presses attack, releases it after <paramref name="releasedAfter"/> and returns the attack that came out and
    /// the time from the press to the hit.
    /// </summary>
    private (string Attack, float Seconds) Attack(bool enabled, float windup, float releasedAfter)
    {
        var tweak = new DrillPogoWindupTweak(_config);
        tweak.Enabled.Value = enabled;
        _config.TryGetEntry<float>("Architect", "Down-slash - Windup seconds", out var windupSeconds);
        windupSeconds.Value = windup;

        var fsm = new Fsm();
        var chargeStart = State(fsm, "ToolM ChargeStart");
        var chargeCancelable = State(fsm, "ToolM ChargeCancelable");
        var antic = State(fsm, "ToolM Antic");
        var drill = State(fsm, "ToolM Start Drill");
        Connect(chargeStart, "FINISHED", chargeCancelable);
        Connect(chargeCancelable, "UNCHARGED", antic);
        Connect(chargeCancelable, "CHARGED", antic);
        Connect(antic, "FINISHED", drill);
        fsm.States = new[] { chargeStart, chargeCancelable, antic, drill };
        tweak.AddWindups(fsm);

        var time = 0f;
        var anticStart = 0f;
        var attack = "";
        AccessTools.PropertySetter(typeof(Fsm), nameof(Fsm.Started)).Invoke(fsm, new object[] { true });
        fsm.SwitchState(chargeStart);
        fsm.UpdateStateChanges();
        while (fsm.ActiveState != drill && time < 2f)
        {
            time += FrameSeconds;
            fsm.ActiveState.OnUpdate();
            fsm.UpdateStateChanges();

            // What the game's own actions do when a clip ends or attack is released
            if (fsm.ActiveState == chargeStart && time >= ChargeStartSeconds)
            {
                Send(fsm, "FINISHED");
            }
            else if (fsm.ActiveState == chargeCancelable && (time >= releasedAfter || time >= ChargeClipSeconds))
            {
                anticStart = time;
                attack = time >= releasedAfter ? "Uncharged" : "Charged";
                Send(fsm, attack.ToUpperInvariant());
            }
            else if (fsm.ActiveState == antic && time >= anticStart + AnticSeconds)
            {
                Send(fsm, "FINISHED");
            }
        }

        Assert.That(fsm.ActiveState == drill, "the attack never came out");
        return (attack, time);
    }

    private static void Send(Fsm fsm, string eventName)
    {
        fsm.Event(FsmEvent.GetFsmEvent(eventName));
        fsm.UpdateStateChanges();
    }

    /// <summary>
    /// The state gets an action that keeps running, like the game's action that watches the animation. PlayMaker
    /// ends a state on its own once all its actions have finished.
    /// </summary>
    private static FsmState State(Fsm fsm, string name)
    {
        return new FsmState(fsm)
        {
            Name = name,
            Actions = new FsmStateAction[] { new Wait { time = 100f, realTime = false } },
            Transitions = new FsmTransition[0],
        };
    }

    private static void Connect(FsmState from, string eventName, FsmState to)
    {
        from.Transitions = from.Transitions.AddToArray(new FsmTransition
        {
            FsmEvent = FsmEvent.GetFsmEvent(eventName),
            ToState = to.Name,
            ToFsmState = to,
        });
    }

    private static void Equip(string crestId)
    {
        var playerData = (PlayerData)RuntimeHelpers.GetUninitializedObject(typeof(PlayerData));
        playerData.CurrentCrestID = crestId;
        PlayerData.instance = playerData;
    }

    private static bool AlwaysActive(ref bool __result)
    {
        __result = true;
        return false;
    }

    private static bool FixedFrame(ref float __result)
    {
        __result = FrameSeconds;
        return false;
    }
}
