using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using RebalancedCrests.Core;
using RebalancedCrests.Crests;
using RebalancedCrests.Crests.Architect;
using RebalancedCrests.Crests.Beast;
using RebalancedCrests.Crests.Hunter;
using RebalancedCrests.Crests.Reaper;
using RebalancedCrests.Crests.Wanderer;
using RebalancedCrests.Crests.Shared;
using RebalancedCrests.Menu;
#if DEBUG
using RebalancedCrests.Diagnostics;
#endif
using Silksong.ModMenu;
using Silksong.ModMenu.Elements;
using Silksong.ModMenu.Plugin;
using Silksong.ModMenu.Screens;

namespace RebalancedCrests
{
    [BepInPlugin("com.thenordicone.rebalancedcrests", "Rebalanced Crests", "2.1.0")]
    [BepInDependency(ModMenuPlugin.Id)]
    public class RebalancedCrests : BaseUnityPlugin, IModMenuCustomElement
    {
        private List<Tweak> _tweaks = new List<Tweak>();
        private SettingResetKey _resetKey;
        private CustomMenu _customMenu;

        private void Awake()
        {
            _resetKey = gameObject.AddComponent<SettingResetKey>();
            Tweak.BindGeneral(Config);
            var presets = new Presets(Config);
            var menuOptions = CrestMenu.Bind(Config, Info.Metadata.Name);
            _tweaks = CreateTweaks(Config);
            var needolinPiano = _tweaks.OfType<NeedolinPianoTweak>().Single();
            StartCoroutine(needolinPiano.Load(System.IO.Path.GetDirectoryName(Info.Location)));
            gameObject.AddComponent<NeedolinWatcher>().Tweak = needolinPiano;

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
            _customMenu = new CustomMenu(gameObject, menuOptions);
            Logger.LogInfo("loaded");
        }

        internal static List<Tweak> CreateTweaks(ConfigFile config)
        {
            var tweaks = new List<Tweak>();
            foreach (var crest in Crest.All)
            {
                tweaks.Add(new MovementAfterAttackTweak(config, crest));
            }

            tweaks.Add(new PogoWindupTweak(config));
            tweaks.Add(FsmWindupTweak.RunSlash(config, Crest.Hunter, 0.1667f, -1, false, "Attack Antic"));
            tweaks.Add(new NeedleStrikePushbackTweak(config));
            tweaks.Add(new FocusLossTweak(config));

            tweaks.Add(new UpSlashInFrontTweak(config));
            tweaks.Add(FsmWindupTweak.RunSlash(config, Crest.Reaper, 0.125f, -1, false, "Reaper Antic"));
            tweaks.Add(new NeedleStrikeRangeTweak(config));
            tweaks.Add(new DownSlashTweak(config));
            tweaks.Add(new FixedSilkBundlesTweak(config));
            tweaks.Add(new NeedleStrikeSilkBundlesTweak(config));
            tweaks.Add(new BindEffectDurationTweak(config));
            tweaks.Add(new SilkStealDurationTweak(config));
            tweaks.Add(GlowBlinkTweak.SilkSteal(config));
            tweaks.Add(new HarvestBindTweak(config));
            tweaks.Add(new UpSkillSlotTweak(config));

            tweaks.Add(FsmWindupTweak.RunSlash(config, Crest.Wanderer, 0.1111f, 2, false, "Wanderer Nml", "Wanderer Alt"));
            tweaks.Add(new CriticalStrikeTweak(config));
            tweaks.Add(new SingleSwipeNeedleStrikeTweak(config));

            tweaks.Add(FsmWindupTweak.RunSlash(config, Crest.Beast, 0.2083f, -1, true, "Warrior Antic", "Warrior Leap"));
            tweaks.Add(FsmWindupTweak.DownSlash(config, Crest.Beast, 0.1583f, "SpinBall Antic", "Spinball Launch Start"));
            tweaks.Add(new NeedleStrikeStyleTweak(config));
            tweaks.Add(new PogoAngleTweak(config));
            tweaks.Add(new FuryDurationTweak(config));
            tweaks.Add(new FuryKillHealTweak(config));
            tweaks.Add(new FuryNeedleStrikeHealTweak(config));
            tweaks.Add(GlowBlinkTweak.Fury(config));
            tweaks.Add(new ExtraBlueSlotTweak(config));
            tweaks.Add(new NeedolinPianoTweak(config));

            tweaks.Add(new DrillPogoWindupTweak(config));
            return tweaks;
        }

        public SelectableElement BuildCustomElement()
        {
            var name = Info.Metadata.Name;
            var menu = new ModMenuConfigFactory(_resetKey).BuildMenu(name, Config);
            var entry = new TextButton(name) { OnSubmit = () => MenuScreenNavigation.Show(menu) };
            _customMenu.SetModsEntry(entry);
            return entry;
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
