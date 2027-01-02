using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using RebalancedCrests.Core;
using RebalancedCrests.Crests;
using RebalancedCrests.Crests.Architect;
using RebalancedCrests.Crests.Beast;
using RebalancedCrests.Crests.Hunter;
using RebalancedCrests.Crests.Reaper;
using RebalancedCrests.Crests.Wanderer;
using RebalancedCrests.Crests.Shared;
#if DEBUG
using RebalancedCrests.Diagnostics;
#endif
using Silksong.ModMenu;
using Silksong.ModMenu.Plugin;
using Silksong.ModMenu.Screens;

namespace RebalancedCrests
{
    [BepInPlugin("com.thenordicone.rebalancedcrests", "Rebalanced Crests", "2.1.0")]
    [BepInDependency(ModMenuPlugin.Id)]
    public class RebalancedCrests : BaseUnityPlugin, IModMenuCustomMenu
    {
        private readonly List<Tweak> _tweaks = new List<Tweak>();

        private void Awake()
        {
            Tweak.BindGeneral(Config);
            var presets = new Presets(Config);
            foreach (var crest in Crest.All)
            {
                _tweaks.Add(new MovementAfterAttackTweak(Config, crest));
            }

            _tweaks.Add(new PogoWindupTweak(Config));
            _tweaks.Add(FsmWindupTweak.RunSlash(Config, Crest.Hunter, 0.1667f, -1, false, "Attack Antic"));
            _tweaks.Add(new NeedleStrikePushbackTweak(Config));
            _tweaks.Add(new FocusLossTweak(Config));

            _tweaks.Add(new UpSlashInFrontTweak(Config));
            _tweaks.Add(FsmWindupTweak.RunSlash(Config, Crest.Reaper, 0.125f, -1, false, "Reaper Antic"));
            _tweaks.Add(new NeedleStrikeRangeTweak(Config));
            _tweaks.Add(new DownSlashTweak(Config));
            _tweaks.Add(new FixedSilkBundlesTweak(Config));
            _tweaks.Add(new NeedleStrikeSilkBundlesTweak(Config));
            _tweaks.Add(new BindEffectDurationTweak(Config));
            _tweaks.Add(new SilkStealDurationTweak(Config));
            _tweaks.Add(GlowBlinkTweak.SilkSteal(Config));
            _tweaks.Add(new HarvestBindTweak(Config));
            _tweaks.Add(new UpSkillSlotTweak(Config));

            _tweaks.Add(FsmWindupTweak.RunSlash(Config, Crest.Wanderer, 0.1111f, 2, false, "Wanderer Nml", "Wanderer Alt"));
            _tweaks.Add(new CriticalStrikeTweak(Config));
            _tweaks.Add(new SingleSwipeNeedleStrikeTweak(Config));

            _tweaks.Add(FsmWindupTweak.RunSlash(Config, Crest.Beast, 0.2083f, -1, true, "Warrior Antic", "Warrior Leap"));
            _tweaks.Add(FsmWindupTweak.DownSlash(Config, Crest.Beast, 0.1583f, "SpinBall Antic", "Spinball Launch Start"));
            _tweaks.Add(new NeedleStrikeStyleTweak(Config));
            _tweaks.Add(new PogoAngleTweak(Config));
            _tweaks.Add(new FuryDurationTweak(Config));
            _tweaks.Add(new FuryKillHealTweak(Config));
            _tweaks.Add(new FuryNeedleStrikeHealTweak(Config));
            _tweaks.Add(GlowBlinkTweak.Fury(Config));
            _tweaks.Add(new ExtraBlueSlotTweak(Config));
            var needolinPiano = new NeedolinPianoTweak(Config);
            _tweaks.Add(needolinPiano);
            StartCoroutine(needolinPiano.Load(System.IO.Path.GetDirectoryName(Info.Location)));
            gameObject.AddComponent<NeedolinWatcher>().Tweak = needolinPiano;

            _tweaks.Add(new DrillPogoWindupTweak(Config));

            DebugLog.Init(Config, Logger);
#if DEBUG
            CrestDump.Init(Config, Logger);
            HoldEnemies.Init(Config, Logger, gameObject);
#endif
            presets.Start();
            HeroEvents.HeroStarted += ApplyTweaks;
            Config.SettingChanged += (_, _) => ApplyTweaks(HeroController.UnsafeInstance);
            var harmony = new Harmony(Info.Metadata.GUID);
            harmony.PatchAll(typeof(RebalancedCrests).Assembly);
            foreach (var method in harmony.GetPatchedMethods())
            {
                Logger.LogInfo($"Patched {method.DeclaringType?.Name}.{method.Name}");
            }
            Logger.LogInfo("loaded");
        }

        public AbstractMenuScreen BuildCustomMenu()
        {
            var resetKey = GetComponent<SettingResetKey>() ?? gameObject.AddComponent<SettingResetKey>();
            return new ModMenuConfigFactory(resetKey).BuildMenu(Info.Metadata.Name, Config);
        }

        private void ApplyTweaks(HeroController hero)
        {
            if (hero == null)
            {
                return;
            }

            foreach (var tweak in _tweaks)
            {
                tweak.Apply(hero);
            }
        }
    }
}
