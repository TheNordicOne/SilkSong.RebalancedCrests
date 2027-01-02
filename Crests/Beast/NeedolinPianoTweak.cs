using System;
using System.Collections;
using System.IO;
using BepInEx.Configuration;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;
using UnityEngine;
using UnityEngine.Networking;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Easter egg: with the Beast crest, the plain Needolin sounds like a piano ("Sadness" by Kistol, CC0).
    /// It is kept out of the README, and its setting only hints at what it does.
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

        private const string FileName = "sadness.ogg";

        private AudioClip _piano;
        private HeroController _hero;
        private AudioSource _needolin;
        private AudioClip _vanillaNeedolin;
        private AudioSource _echo;
        private AudioClip _vanillaEcho;

        internal NeedolinPianoTweak(ConfigFile config)
            : base(config, Crest.Beast, "Easter egg - Tamed beast",
                "Even a beast has a gentle side.", tags: SettingTags.HideDefault)
        {
        }

        internal IEnumerator Load(string pluginDir)
        {
            var uri = new Uri(Path.Combine(pluginDir, FileName)).AbsoluteUri;
            using (var request = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[RebalancedCrests] Could not load {FileName}: {request.error}");
                    yield break;
                }

                _piano = DownloadHandlerAudioClip.GetContent(request);
            }
        }

        /// <summary>
        /// Called at the end of every frame by <see cref="NeedolinWatcher"/>. Sources count as stopped while the
        /// game is paused, so nothing is touched then.
        /// </summary>
        internal void Watch()
        {
            var hero = HeroController.UnsafeInstance;
            if (!hero || !_piano || Time.timeScale <= 0f)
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
            var isPiano = _needolin.clip == _piano;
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

            if (isPiano || !_needolin.clip || !IsActive || OverrideNeedolinLoop.IsOverridden)
            {
                return;
            }

            _vanillaNeedolin = _needolin.clip;
            _needolin.clip = _piano;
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

            if (_needolin.isPlaying && echo.clip != _piano && _needolin.clip == _piano)
            {
                echo.clip = _piano;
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
