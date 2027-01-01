using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using RebalancedCrests.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Easter egg: with the Beast crest, the plain Needolin sounds like a piano. It has no setting on purpose.
    /// Each performance plays the next of <see cref="FileNames"/>, found next to the mod's DLL.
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

        private static readonly string[] FileNames = { "sadness.ogg", "esther.ogg", "piano_blues.ogg", "rokzroom.ogg" };

        private readonly List<AudioClip> _pianos = new List<AudioClip>();
        private int _next;
        private HeroController _hero;
        private AudioSource _needolin;
        private AudioClip _vanillaNeedolin;
        private AudioSource _echo;
        private AudioClip _vanillaEcho;

        internal NeedolinPianoTweak()
            : base(Crest.Beast)
        {
        }

        protected override bool IsOwnEnabled => true;

        internal IEnumerator Load(string pluginDir)
        {
            foreach (var fileName in FileNames)
            {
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
                    _pianos.Add(clip);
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

        private void WatchNeedolin()
        {
            var isPiano = _pianos.Contains(_needolin.clip);
            if (!_needolin.isPlaying)
            {
                if (isPiano)
                {
                    _needolin.clip = _vanillaNeedolin;
                }

                return;
            }

            if (isPiano || !_needolin.clip || !IsActive || OverrideNeedolinLoop.IsOverridden)
            {
                return;
            }

            _vanillaNeedolin = _needolin.clip;
            var piano = _pianos[_next];
            _next = (_next + 1) % _pianos.Count;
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

            if (_needolin.isPlaying && echo.clip != _needolin.clip && _pianos.Contains(_needolin.clip))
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
