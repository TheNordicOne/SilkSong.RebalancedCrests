using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;
using UnityEngine;

namespace RebalancedCrests.Crests.Shared
{
    /// <summary>
    /// Warns that a crest's bind mode is about to end: during its last seconds the glow around Hornet pulses, fading out
    /// and in once per 2 × 'Blink speed' seconds of the mode's time left. The glow's sprites are SpriteRenderers. Their
    /// alpha is scaled in LateUpdate, after the effect's Animator, and restored when the pulse ends. Particles are not
    /// faded. With a sound setting (fury), the AudioSources under the glow (the fury heartbeat "hornet_beast_mode_loop" on
    /// "Audio Loop") play at 'Heartbeat quiet volume' percent while the mode runs, and rise linearly to 'Heartbeat end
    /// volume' percent over the blink seconds. While blinking, all playing AudioSources under Hornet are logged once.
    /// - Reaper: Silk Steal, glow HeroController.reaperModeEffect ("crest_reaper_effects(Clone)", sprites "glow",
    ///   "reaper_halo_loop", "reaper_halo_burst"), time reaperState.ReaperModeDurationLeft.
    /// - Beast: fury, glow HeroController.rageModeEffect ("crest_warrior_effects(Clone)"), time
    ///   warriorState.RageEffectTimeLeft.
    /// </summary>
    internal sealed class GlowBlinkTweak : Tweak
    {
        internal const float MinAlpha = 0.1f;

        private readonly Func<HeroController, Component> _glow;
        private readonly Func<HeroController, float?> _timeLeft;

        /// <param name="timeLeft">Seconds until the mode ends, or null while it is not running.</param>
        private GlowBlinkTweak(ConfigFile config, Crest crest, string mode, Func<HeroController, Component> glow,
            Func<HeroController, float?> timeLeft, bool withSound = false)
            : base(config, crest, $"{mode} - Blink on Hornet before ending",
                $"The glow around Hornet fades in and out during the last seconds of {mode}. "
                + $"Vanilla: the glow stays until {mode} ends.")
        {
            _glow = glow;
            _timeLeft = timeLeft;
            BlinkSeconds = config.Bind(crest.Name, $"{mode} - Blink seconds", 3f,
                new ConfigDescription($"How many seconds before {mode} ends the glow starts blinking.",
                    new AcceptableValueRange<float>(0.5f, 10f)))
                .OnlyWith(Enabled);
            BlinkInterval = config.Bind(crest.Name, $"{mode} - Blink speed", 0.15f,
                new ConfigDescription("Seconds the glow takes to fade out, and then in, per blink. Lower is faster.",
                    new AcceptableValueRange<float>(0.05f, 1f)))
                .OnlyWith(Enabled);
            if (withSound)
            {
                BlinkSound = config.Bind(crest.Name, $"{mode} - Blink sound", true,
                    $"The {mode} heartbeat is quiet at first and grows louder while the glow blinks, "
                    + $"as if Hornet calms down and hears her heart again. Vanilla: it plays at full volume the whole {mode}.")
                    .OnlyWith(Enabled);
                QuietVolume = config.Bind(crest.Name, $"{mode} - Heartbeat quiet volume", 10,
                    new ConfigDescription("Heartbeat volume before the blinking starts, in percent of vanilla.",
                        new AcceptableValueRange<int>(0, 100)))
                    .OnlyWith(BlinkSound);
                EndVolume = config.Bind(crest.Name, $"{mode} - Heartbeat end volume", 100,
                    new ConfigDescription($"Heartbeat volume when {mode} ends, in percent of vanilla.",
                        new AcceptableValueRange<int>(0, 100)))
                    .OnlyWith(BlinkSound);
            }
        }

        internal static GlowBlinkTweak SilkSteal(ConfigFile config) =>
            new GlowBlinkTweak(config, Crest.Reaper, "Silk Steal", hero => hero.reaperModeEffect,
                hero => hero.reaperState.IsInReaperMode ? hero.reaperState.ReaperModeDurationLeft : (float?)null);

        internal static GlowBlinkTweak Fury(ConfigFile config) =>
            new GlowBlinkTweak(config, Crest.Beast, "Fury", hero => hero.rageModeEffect,
                hero => hero.warriorState.IsInRageMode ? hero.warriorState.RageEffectTimeLeft : (float?)null, true);

        internal ConfigEntry<float> BlinkSeconds { get; }

        internal ConfigEntry<float> BlinkInterval { get; }

        /// <summary>Null for modes without a sound setting.</summary>
        internal ConfigEntry<bool> BlinkSound { get; }

        internal ConfigEntry<int> QuietVolume { get; }

        internal ConfigEntry<int> EndVolume { get; }

        internal Component Glow(HeroController hero) => _glow(hero);

        internal float? TimeLeft(HeroController hero) => _timeLeft(hero);

        internal override void Apply(HeroController hero)
        {
            foreach (var display in hero.GetComponents<GlowBlinkDisplay>())
            {
                if (display.Tweak == this)
                {
                    return;
                }
            }

            hero.gameObject.AddComponent<GlowBlinkDisplay>().Tweak = this;
        }
    }

    internal sealed class GlowBlinkDisplay : MonoBehaviour
    {
        private readonly Dictionary<SpriteRenderer, float> _baseAlpha = new Dictionary<SpriteRenderer, float>();
        private readonly Dictionary<AudioSource, float> _baseVolume = new Dictionary<AudioSource, float>();
        private HeroController _hero;

        internal GlowBlinkTweak Tweak;

        private void Awake()
        {
            _hero = GetComponent<HeroController>();
        }

        private void LateUpdate()
        {
            var glow = Tweak?.Glow(_hero);
            var timeLeft = Tweak?.TimeLeft(_hero);
            if (Tweak == null || !Tweak.IsActive || !glow || !timeLeft.HasValue)
            {
                Restore();
                return;
            }

            UpdateVolume(glow, timeLeft.Value);
            if (timeLeft.Value > Tweak.BlinkSeconds.Value)
            {
                RestoreAlpha();
                return;
            }

            if (_baseAlpha.Count == 0)
            {
                DebugLog.Tweak(Tweak, $"Glow blinks, {timeLeft.Value:0.00} s left");
                LogPlayingSounds(glow);
            }

            // 1 at the start of each blink, MinAlpha halfway through it
            var phase = timeLeft.Value / Tweak.BlinkInterval.Value * Mathf.PI;
            var factor = Mathf.Lerp(GlowBlinkTweak.MinAlpha, 1f, 0.5f + 0.5f * Mathf.Cos(phase));
            foreach (var sprite in glow.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!_baseAlpha.TryGetValue(sprite, out var baseAlpha))
                {
                    baseAlpha = sprite.color.a;
                    _baseAlpha[sprite] = baseAlpha;
                }

                var color = sprite.color;
                color.a = baseAlpha * factor;
                sprite.color = color;
            }
        }

        private void UpdateVolume(Component glow, float timeLeft)
        {
            if (Tweak.BlinkSound == null || !Tweak.BlinkSound.Value)
            {
                RestoreVolume();
                return;
            }

            // 0 until the blinking starts, 1 when the mode ends
            var progress = 1f - Mathf.Clamp01(timeLeft / Tweak.BlinkSeconds.Value);
            var share = Mathf.Lerp(Tweak.QuietVolume.Value, Tweak.EndVolume.Value, progress) / 100f;
            foreach (var source in glow.GetComponentsInChildren<AudioSource>())
            {
                if (!_baseVolume.TryGetValue(source, out var baseVolume))
                {
                    baseVolume = source.volume;
                    _baseVolume[source] = baseVolume;
                }

                source.volume = baseVolume * share;
            }
        }

        private void LogPlayingSounds(Component glow)
        {
            if (Tweak.BlinkSound == null)
            {
                return;
            }

            foreach (var source in _hero.GetComponentsInChildren<AudioSource>())
            {
                if (source.isPlaying && source.clip)
                {
                    var underGlow = source.transform.IsChildOf(glow.transform) ? " (heartbeat)" : "";
                    DebugLog.Tweak(Tweak, $"Playing sound {source.clip.name} on {source.name}, loop {source.loop}{underGlow}");
                }
            }
        }

        private void RestoreVolume()
        {
            foreach (var entry in _baseVolume)
            {
                if (entry.Key)
                {
                    entry.Key.volume = entry.Value;
                }
            }

            _baseVolume.Clear();
        }

        private void Restore()
        {
            RestoreVolume();
            RestoreAlpha();
        }

        private void RestoreAlpha()
        {
            if (_baseAlpha.Count == 0)
            {
                return;
            }

            foreach (var entry in _baseAlpha)
            {
                if (entry.Key)
                {
                    var color = entry.Key.color;
                    color.a = entry.Value;
                    entry.Key.color = color;
                }
            }

            _baseAlpha.Clear();
        }
    }
}
