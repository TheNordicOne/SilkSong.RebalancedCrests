using BepInEx.Configuration;
using HarmonyLib;
using RebalancedCrests.Core;
using UnityEngine;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Fury mode (Beast's bind) lasts a flat time. Vanilla: HeroController.BindCompleted sets
    /// warriorState.RageEffectTimeLeft = Gameplay.WarriorRageDuration (5 s) and RageHealTimeLeft = that + the grace
    /// time (0.5 s). OnHeroTookDamage takes 2.5 s off both, and NailHitEnemy adds 1 / 0.5 / 0.25 s for the first
    /// healing hits. A BindCompleted postfix sets the configured time, and prefix/postfix pairs on the other two put
    /// both timers back to what they were before the call.
    /// </summary>
    [HarmonyPatch]
    internal sealed class FuryDurationTweak : Tweak
    {
        private static FuryDurationTweak _instance;

        internal FuryDurationTweak(ConfigFile config)
            : base(config, Crest.Beast, "Fury - Flat duration",
                "Fury lasts 'Fury - Duration seconds'. Taking damage does not shorten it and hits do not extend it. "
                + "Vanilla: 5 seconds, minus 2.5 per hit taken, plus 1, 0.5 and 0.25 for the first healing hits.")
        {
            Seconds = config.Bind(Crest.Name, "Fury - Duration seconds", 6f,
                new ConfigDescription("How long fury lasts. Vanilla: 5 seconds before hits and damage change it.",
                    new AcceptableValueRange<float>(1f, 20f)));
            _instance = this;
        }

        private ConfigEntry<float> Seconds { get; }

        private static bool Applies(HeroController hero) => _instance.IsActive && hero.warriorState.IsInRageMode;

        [HarmonyPatch(typeof(HeroController), nameof(HeroController.BindCompleted))]
        [HarmonyPostfix]
        private static void SetDuration(HeroController __instance)
        {
            if (!Applies(__instance))
            {
                return;
            }

            __instance.warriorState.RageEffectTimeLeft = _instance.Seconds.Value;
            __instance.warriorState.RageHealTimeLeft = _instance.Seconds.Value + GlobalSettings.Gameplay.WarriorRageGraceTime;
            DebugLog.Tweak(_instance, $"Fury lasts {_instance.Seconds.Value} s");
        }

        [HarmonyPatch(typeof(HeroController), "OnHeroTookDamage")]
        [HarmonyPrefix]
        private static void KeepOnDamage(HeroController __instance, out Vector2 __state) => __state = Timers(__instance);

        [HarmonyPatch(typeof(HeroController), "OnHeroTookDamage")]
        [HarmonyPostfix]
        private static void RestoreOnDamage(HeroController __instance, Vector2 __state) => Restore(__instance, __state, "damage");

        [HarmonyPatch(typeof(HeroController), nameof(HeroController.NailHitEnemy))]
        [HarmonyPrefix]
        private static void KeepOnHit(HeroController __instance, out Vector2 __state) => __state = Timers(__instance);

        [HarmonyPatch(typeof(HeroController), nameof(HeroController.NailHitEnemy))]
        [HarmonyPostfix]
        private static void RestoreOnHit(HeroController __instance, Vector2 __state) => Restore(__instance, __state, "hit");

        private static Vector2 Timers(HeroController hero) =>
            new Vector2(hero.warriorState.RageEffectTimeLeft, hero.warriorState.RageHealTimeLeft);

        private static void Restore(HeroController hero, Vector2 before, string cause)
        {
            if (!Applies(hero) || Timers(hero) == before)
            {
                return;
            }

            hero.warriorState.RageEffectTimeLeft = before.x;
            hero.warriorState.RageHealTimeLeft = before.y;
            DebugLog.Tweak(_instance, $"Fury time kept at {before.x:0.00} s after {cause}");
        }
    }

    /// <summary>
    /// Killing an enemy with a fury hit heals every mask fury still allows. Fury heals come from
    /// HeroController.NailHitEnemy, which HealthManager.TakeDamage calls before it applies the damage, so the killing
    /// hit has already healed its one mask. A TakeDamage postfix sees the enemy die and heals up to
    /// GetRageModeHealCap() (3, 4 with Multibinder, fewer in Lifeblood), never above max health. Enemies that give no
    /// fury heal (IgnoreFlags.RageHeal) give none here either.
    /// </summary>
    [HarmonyPatch]
    internal sealed class FuryKillHealTweak : Tweak
    {
        private static FuryKillHealTweak _instance;

        internal FuryKillHealTweak(ConfigFile config)
            : base(config, Crest.Beast, "Fury - Kill heals the rest",
                "Killing an enemy during fury heals all masks fury still allows, never more than its limit of 3. "
                + "Vanilla: 1 mask per hit.")
        {
            _instance = this;
        }

        [HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
        [HarmonyPrefix]
        private static void WasAlive(HealthManager __instance, out bool __state) => __state = !__instance.isDead;

        [HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
        [HarmonyPostfix]
        private static void HealRest(HealthManager __instance, HitInstance hitInstance, bool __state)
        {
            var hero = HeroController.instance;
            if (!__state || !__instance.isDead || !hitInstance.RageHit || !_instance.IsActive || !hero
                || !hero.warriorState.IsInRageMode || __instance.ShouldIgnore(HealthManager.IgnoreFlags.RageHeal))
            {
                return;
            }

            var healed = FuryHeal.Heal(hero, int.MaxValue);
            if (healed > 0)
            {
                DebugLog.Tweak(_instance, $"Kill in fury healed {healed} more mask(s)");
            }
        }
    }

    /// <summary>
    /// A Needle Strike hit that heals during fury heals more masks. HeroController.NailHitEnemy heals one mask per
    /// attack (warriorState.RageModeHealCount++ and AddHealth(1)). A postfix sees the count go up for a hit from the
    /// Needle Strike ("Attacks/Charge Slash Warrior" or "Charge Slash Warrior Rage") and heals the extra masks,
    /// still within the fury limit and max health.
    /// </summary>
    [HarmonyPatch]
    internal sealed class FuryNeedleStrikeHealTweak : Tweak
    {
        private static readonly string[] NeedleStrikePaths =
            { "Attacks/Charge Slash Warrior", "Attacks/Charge Slash Warrior Rage" };

        private static FuryNeedleStrikeHealTweak _instance;

        internal FuryNeedleStrikeHealTweak(ConfigFile config)
            : base(config, Crest.Beast, "Fury - Needle Strike heals more",
                "A Needle Strike hit during fury heals 'Fury - Needle Strike masks' masks. Vanilla: 1 mask.")
        {
            Masks = config.Bind(Crest.Name, "Fury - Needle Strike masks", 2,
                new ConfigDescription("Masks one Needle Strike hit heals during fury, within fury's limit of 3. Vanilla: 1.",
                    new AcceptableValueRange<int>(1, 4)));
            _instance = this;
        }

        private ConfigEntry<int> Masks { get; }

        [HarmonyPatch(typeof(HeroController), nameof(HeroController.NailHitEnemy))]
        [HarmonyPrefix]
        private static void CountBefore(HeroController __instance, out int __state) =>
            __state = __instance.warriorState.RageModeHealCount;

        [HarmonyPatch(typeof(HeroController), nameof(HeroController.NailHitEnemy))]
        [HarmonyPostfix]
        private static void HealMore(HeroController __instance, HitInstance hitInstance, int __state)
        {
            if (!_instance.IsActive || __instance.warriorState.RageModeHealCount <= __state
                || !IsNeedleStrike(__instance, hitInstance.Source))
            {
                return;
            }

            var healed = FuryHeal.Heal(__instance, _instance.Masks.Value - 1);
            DebugLog.Tweak(_instance, $"Needle Strike in fury healed {healed + 1} mask(s)");
        }

        private static bool IsNeedleStrike(HeroController hero, GameObject source)
        {
            if (!source)
            {
                return false;
            }

            foreach (var path in NeedleStrikePaths)
            {
                var slash = hero.transform.Find(path);
                if (slash && source.transform.IsChildOf(slash))
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal static class FuryHeal
    {
        /// <summary>
        /// Heals up to <paramref name="masks"/> masks, as fury's own heal does, within its limit and max health.
        /// Returns how many were healed.
        /// </summary>
        internal static int Heal(HeroController hero, int masks)
        {
            var data = PlayerData.instance;
            var healed = Mathf.Min(masks, hero.GetRageModeHealCap() - hero.warriorState.RageModeHealCount,
                data.CurrentMaxHealth - data.health);
            if (healed <= 0)
            {
                return 0;
            }

            hero.warriorState.RageModeHealCount += healed;
            hero.AddHealth(healed);
            return healed;
        }
    }

    /// <summary>
    /// The fury glow around Hornet (HeroController.rageModeEffect, "crest_warrior_effects") pulses in the last seconds
    /// of fury, so its end can be seen coming. Each frame, while warriorState.RageEffectTimeLeft is within the warning
    /// time, the glow's NestedFadeGroup alpha follows a sine between low and full. Outside that window it is put back
    /// to the alpha it had. Run by <see cref="FuryEndWarningPulse"/>.
    /// </summary>
    internal sealed class FuryEndWarningTweak : Tweak
    {
        private const float PulsesPerSecond = 3f;
        private const float LowAlpha = 0.15f;

        private float? _alphaBefore;

        internal FuryEndWarningTweak(ConfigFile config)
            : base(config, Crest.Beast, "Fury - End warning",
                "The glow around Hornet fades in and out in the last seconds of fury. Vanilla: no warning.")
        {
            Seconds = config.Bind(Crest.Name, "Fury - End warning seconds", 1.5f,
                new ConfigDescription("How long before fury ends the glow starts to pulse.",
                    new AcceptableValueRange<float>(0.5f, 5f)));
        }

        private ConfigEntry<float> Seconds { get; }

        internal void Pulse()
        {
            var hero = HeroController.UnsafeInstance;
            var glow = hero ? hero.rageModeEffect : null;
            var fade = glow ? glow.fade : null;
            if (!fade)
            {
                return;
            }

            var timeLeft = hero.warriorState.RageEffectTimeLeft;
            var warn = IsActive && hero.warriorState.IsInRageMode && timeLeft > 0f && timeLeft <= Seconds.Value;
            if (!warn)
            {
                if (_alphaBefore.HasValue)
                {
                    if (hero.warriorState.IsInRageMode)
                    {
                        fade.AlphaSelf = _alphaBefore.Value;
                    }

                    _alphaBefore = null;
                }

                return;
            }

            if (!_alphaBefore.HasValue)
            {
                _alphaBefore = fade.AlphaSelf;
                DebugLog.Tweak(this, $"Fury ends in {timeLeft:0.00} s, glow pulses");
            }

            var wave = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * PulsesPerSecond * (Seconds.Value - timeLeft));
            fade.AlphaSelf = Mathf.Lerp(LowAlpha, _alphaBefore.Value, wave);
        }
    }

    /// <summary>
    /// Runs <see cref="FuryEndWarningTweak.Pulse"/> every frame.
    /// </summary>
    internal sealed class FuryEndWarningPulse : MonoBehaviour
    {
        internal FuryEndWarningTweak Tweak;

        private void Update() => Tweak?.Pulse();
    }
}
