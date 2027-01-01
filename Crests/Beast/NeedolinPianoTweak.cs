using System.Collections;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using RebalancedCrests.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// With the Beast crest, the Needolin plays a piano loop (needolin_piano.ogg or .wav next to the mod's DLL).
    /// The Needolin sound is started by several FSM actions, so instead of hooking one of them a watcher checks
    /// Hornet's audio sources each frame and swaps a playing Needolin clip for the piano. Songs that a place
    /// overrides (relic gramophone, memory songs) run while OverrideNeedolinLoop.IsOverridden and are left as they are.
    /// The Musician charm echo (HeroPerformanceRegion.amplifyAudioSource) plays its own copy of the melody, synced
    /// by timeSamples. A SetIsPerforming prefix gives it the piano clip while the Needolin plays it.
    /// </summary>
    [HarmonyPatch]
    internal sealed class NeedolinPianoTweak : Tweak
    {
        private static readonly string[] FileNames = { "needolin_piano.ogg", "needolin_piano.wav" };

        private static NeedolinPianoTweak _instance;

        private AudioClip _piano;
        private AudioClip _vanillaAmplify;
        private AudioClip _lastLogged;
        private HeroController _hero;
        private AudioSource[] _sources = new AudioSource[0];

        internal NeedolinPianoTweak(ConfigFile config)
            : base(config, Crest.Beast, "Needolin - Piano sound",
                "Hornet's Needolin sounds like a piano. Vanilla: the Needolin sound.")
        {
            _instance = this;
        }

        /// <summary>
        /// Loads the piano clip from <paramref name="pluginDir"/>. Without the file the Needolin keeps its sound.
        /// </summary>
        internal IEnumerator Load(string pluginDir)
        {
            foreach (var fileName in FileNames)
            {
                var path = Path.Combine(pluginDir, fileName);
                if (!File.Exists(path))
                {
                    continue;
                }

                var type = path.EndsWith(".wav") ? AudioType.WAV : AudioType.OGGVORBIS;
                using (var request = UnityWebRequestMultimedia.GetAudioClip(new System.Uri(path).AbsoluteUri, type))
                {
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Debug.LogWarning($"[RebalancedCrests] Could not load {path}: {request.error}");
                        yield break;
                    }

                    _piano = DownloadHandlerAudioClip.GetContent(request);
                    _piano.name = "needolin_piano";
                    yield break;
                }
            }

            Debug.LogWarning($"[RebalancedCrests] No Needolin piano sound found in {pluginDir}");
        }

        /// <summary>
        /// Hornet's source for the plain Needolin. The Bell Beast call (up) has its own source, "Needolin Teleport",
        /// which also starts with every Needolin and is left alone.
        /// </summary>
        private const string NeedolinSource = "Needolin";

        /// <summary>
        /// Called every frame by <see cref="NeedolinWatcher"/>. When Hornet's Needolin source plays its clip
        /// (hornet_needolin_general_02 in tests), logs it and swaps in the piano, keeping the playback position.
        /// </summary>
        internal void Watch()
        {
            var hero = HeroController.UnsafeInstance;
            if (!hero || !IsActive || OverrideNeedolinLoop.IsOverridden)
            {
                return;
            }

            if (_hero != hero)
            {
                _hero = hero;
                _sources = System.Array.FindAll(hero.GetComponentsInChildren<AudioSource>(true),
                    source => source.name == NeedolinSource);
            }

            foreach (var source in _sources)
            {
                var clip = source ? source.clip : null;
                if (!clip || !source.isPlaying || clip == _piano || clip == _lastLogged)
                {
                    continue;
                }

                if (!_piano)
                {
                    _lastLogged = clip;
                    DebugLog.Tweak(this, $"Needolin plays {clip.name} on {source.name}, no piano sound loaded");
                    continue;
                }

                DebugLog.Tweak(this, $"Needolin: piano instead of {clip.name} on {source.name}");
                var progress = source.time / clip.length;
                source.clip = _piano;
                source.time = progress * _piano.length;
                source.Play();
            }
        }

        [HarmonyPatch(typeof(HeroPerformanceRegion), "SetIsPerforming")]
        [HarmonyPrefix]
        private static void EchoPiano(HeroPerformanceRegion __instance, bool value)
        {
            if (!value || _instance == null)
            {
                return;
            }

            var echo = __instance.amplifyAudioSource;
            if (!_instance._vanillaAmplify)
            {
                _instance._vanillaAmplify = echo.clip;
            }

            var piano = _instance._piano && __instance.needolinAudioSource.clip == _instance._piano;
            echo.clip = piano ? _instance._piano : _instance._vanillaAmplify;
        }
    }

    /// <summary>
    /// Runs <see cref="NeedolinPianoTweak.Watch"/> every frame.
    /// </summary>
    internal sealed class NeedolinWatcher : MonoBehaviour
    {
        internal NeedolinPianoTweak Tweak;

        private void Update() => Tweak?.Watch();
    }
}
