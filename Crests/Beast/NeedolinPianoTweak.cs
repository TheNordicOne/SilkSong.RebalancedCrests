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
    /// Every Needolin loop starts through OverrideNeedolinLoop.StartSyncedAudio(source, defaultClip). A prefix
    /// replaces defaultClip when the source belongs to the hero. Songs that a place overrides (relic gramophone,
    /// memory songs) come from OverrideNeedolinLoop itself and are left as they are.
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

        [HarmonyPatch(typeof(OverrideNeedolinLoop), nameof(OverrideNeedolinLoop.StartSyncedAudio))]
        [HarmonyPrefix]
        private static void UsePiano(AudioSource targetSource, ref AudioClip defaultClip)
        {
            var hero = HeroController.UnsafeInstance;
            if (_instance == null || !_instance.IsActive || !hero || !targetSource.transform.IsChildOf(hero.transform))
            {
                return;
            }

            var clip = defaultClip ? defaultClip.name : "no clip";
            if (!_instance._piano)
            {
                DebugLog.Tweak(_instance, $"Needolin plays {clip} on {targetSource.name}, no piano sound loaded");
                return;
            }

            DebugLog.Tweak(_instance, $"Needolin: piano instead of {clip} on {targetSource.name}");
            defaultClip = _instance._piano;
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
}
