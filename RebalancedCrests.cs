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
using RebalancedCrests.Diagnostics;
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
            _tweaks.Add(new SprintSlashWindupTweak(Config, Crest.Hunter, 0.1667f, -1, "Attack Antic"));
            _tweaks.Add(new NeedleStrikePushbackTweak(Config));
            _tweaks.Add(new FocusLossTweak(Config));

            _tweaks.Add(new UpSlashInFrontTweak(Config));
            _tweaks.Add(new SprintSlashWindupTweak(Config, Crest.Reaper, 0.125f, -1, "Reaper Antic"));
            _tweaks.Add(new NeedleStrikeRangeTweak(Config));
            _tweaks.Add(new DownSlashTweak(Config));
            _tweaks.Add(new FixedSilkBundlesTweak(Config));
            _tweaks.Add(new NeedleStrikeSilkBundlesTweak(Config));
            _tweaks.Add(new BindEffectDurationTweak(Config));
            _tweaks.Add(new SilkStealDurationTweak(Config));
            _tweaks.Add(new SilkStealTimerTweak(Config));
            _tweaks.Add(new HarvestBindTweak(Config));
            _tweaks.Add(new UpSkillSlotTweak(Config));

            _tweaks.Add(new SprintSlashWindupTweak(Config, Crest.Wanderer, 0.1111f, 2, "Wanderer Nml", "Wanderer Alt"));
            _tweaks.Add(new CriticalStrikeTweak(Config));
            _tweaks.Add(new SingleSwipeNeedleStrikeTweak(Config));

            _tweaks.Add(new SprintSlashWindupTweak(Config, Crest.Beast, 0.2083f, -1, "Warrior Antic", "Warrior Leap"));
            _tweaks.Add(new NeedleStrikeLeapTweak(Config));
            _tweaks.Add(new PogoAngleTweak(Config));
            _tweaks.Add(new FuryDurationTweak(Config));
            _tweaks.Add(new FuryKillHealTweak(Config));
            _tweaks.Add(new FuryNeedleStrikeHealTweak(Config));
            var furyEndWarning = new FuryEndWarningTweak(Config);
            _tweaks.Add(furyEndWarning);
            gameObject.AddComponent<FuryEndWarningPulse>().Tweak = furyEndWarning;
            _tweaks.Add(new ExtraBlueSlotTweak(Config));

            _tweaks.Add(new DrillPogoWindupTweak(Config));

            DebugLog.Init(Config, Logger);
            CrestDump.Init(Config, Logger);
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
