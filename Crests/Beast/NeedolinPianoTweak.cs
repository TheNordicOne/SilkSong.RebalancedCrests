using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using RebalancedCrests.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Easter egg: with the Beast crest, the plain Needolin sounds like a piano. The sounds are found next to
    /// the mod's DLL. The setting that picks one is temporary, until one sound is chosen.
    /// The on/off setting does not say what the Easter egg is.
    /// Several FSM actions start the Needolin sound, so instead of hooking one of them, Hornet's audio source is
    /// checked every frame. Her own clip is put back as soon as the source stops, so the swap never outlives a
    /// performance. Songs that a place overrides (relic gramophone, memory songs) are left alone.
    /// The Musician charm echo plays its own copy of the melody and follows the piano.
    /// </summary>
    internal sealed class NeedolinPianoTweak : Tweak
    {
        /// <summary>
        /// Hornet's source for the plain Needolin. The Bell Beast call (up) uses "Needolin Teleport".
        /// </summary>
        private const string NeedolinSource = "Needolin";

        private static readonly Dictionary<Sound, string> FileNames = new Dictionary<Sound, string>
        {
            { Sound.Sadness, "sadness.ogg" },
            { Sound.Esther, "esther.ogg" },
            { Sound.PianoBlues, "piano_blues.ogg" },
            { Sound.RokZRooM, "rokzroom.ogg" },
        };

        private readonly Dictionary<Sound, AudioClip> _pianos = new Dictionary<Sound, AudioClip>();
        private readonly ConfigEntry<bool> _easterEgg;
        private readonly ConfigEntry<Sound> _sound;
        private HeroController _hero;
        private AudioSource _needolin;
        private AudioClip _vanillaNeedolin;
        private AudioSource _echo;
        private AudioClip _vanillaEcho;

        internal NeedolinPianoTweak(ConfigFile config)
            : base(Crest.Beast)
        {
            _easterEgg = config.Bind("General", "Mod - Easter egg", true, "Turn the Easter egg on or off.");
            _sound = config.Bind("General", "Mod - Easter egg sound", Sound.Sadness, "Which sound to try.");
        }

        internal enum Sound
        {
            Sadness,
            Esther,
            PianoBlues,
            RokZRooM,
        }

        protected override bool IsOwnEnabled => _easterEgg.Value;

        internal IEnumerator Load(string pluginDir)
        {
            foreach (var sound in FileNames.Keys)
            {
                var fileName = FileNames[sound];
                var uri = new Uri(Path.Combine(pluginDir, fileName)).AbsoluteUri;
                using (var request = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
                {
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"[RebalancedCrests] Could not load {fileName}: {request.error}");
                        continue;
                    }

                    var clip = DownloadHandlerAudioClip.GetContent(request);
                    clip.name = Path.GetFileNameWithoutExtension(fileName);
                    _pianos[sound] = clip;
                }
            }
        }

        /// <summary>
        /// Called at the end of every frame by <see cref="NeedolinWatcher"/>. Sources count as stopped while the
        /// game is paused, so nothing is touched then.
        /// </summary>
        internal void Watch()
        {
            var hero = HeroController.UnsafeInstance;
            if (!hero || _pianos.Count == 0 || Time.timeScale <= 0f)
            {
                return;
            }

            if (_hero != hero)
            {
                _hero = hero;
                _needolin = Array.Find(hero.GetComponentsInChildren<AudioSource>(true),
                    source => source.name == NeedolinSource);
            }

            if (!_needolin)
            {
                return;
            }

            WatchNeedolin();
            WatchEcho();
        }

        private bool IsPiano(AudioClip clip) => clip && _pianos.Values.Contains(clip);

        private void WatchNeedolin()
        {
            var isPiano = IsPiano(_needolin.clip);
            if (!_needolin.isPlaying)
            {
                if (isPiano)
                {
                    _needolin.clip = _vanillaNeedolin;
                }

                return;
            }

            if (isPiano && !IsActive)
            {
                _needolin.clip = _vanillaNeedolin;
                _needolin.Play();
                return;
            }

            if (!_needolin.clip || !IsActive || OverrideNeedolinLoop.IsOverridden
                || !_pianos.TryGetValue(_sound.Value, out var piano) || _needolin.clip == piano)
            {
                return;
            }

            if (!isPiano)
            {
                _vanillaNeedolin = _needolin.clip;
            }

            DebugLog.Tweak(this, $"{piano.name} instead of {_vanillaNeedolin.name}");
            _needolin.clip = piano;
            _needolin.loop = true;
            _needolin.Play();
        }

        private void WatchEcho()
        {
            var region = HeroPerformanceRegion._instance;
            var echo = region ? region.amplifyAudioSource : null;
            if (!echo)
            {
                return;
            }

            if (_echo != echo)
            {
                _echo = echo;
                _vanillaEcho = echo.clip;
            }

            if (!echo.isPlaying)
            {
                if (echo.clip != _vanillaEcho)
                {
                    echo.clip = _vanillaEcho;
                }

                return;
            }

            if (_needolin.isPlaying && echo.clip != _needolin.clip && IsPiano(_needolin.clip))
            {
                echo.clip = _needolin.clip;
                echo.Play();
                echo.timeSamples = _needolin.timeSamples;
            }
        }
    }

    /// <summary>
    /// Runs <see cref="NeedolinPianoTweak.Watch"/> after everything else in a frame, so a swap happens in the
    /// frame the game starts the sound.
    /// </summary>
    internal sealed class NeedolinWatcher : MonoBehaviour
    {
        internal NeedolinPianoTweak Tweak;

        private void LateUpdate() => Tweak?.Watch();
    }
}
