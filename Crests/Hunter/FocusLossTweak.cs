using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;

namespace RebalancedCrests.Crests.Hunter
{
    /// <summary>
    /// Hunter_v2/v3 lose a fixed amount of focus (combo meter hits) per hit taken instead of all of it.
    /// Vanilla calls ResetHunterUpgCrestState() from HeroController.OnHeroTookDamage, which TakeDamage and
    /// DoSpecialDamage share. That call is redirected. Every other reset (death, crest/tool changes, respawn, maggots) stays a full reset.
    /// </summary>
    [HarmonyPatch]
    internal sealed class FocusLossTweak : Tweak
    {
        private static FocusLossTweak _instance;

        internal FocusLossTweak(ConfigFile config)
            : base(config, Crest.Hunter, "Focus - Keep some on hit",
                "Lose only some focus when taking damage with the upgraded Hunter crest. Vanilla: all focus is lost.")
        {
            Amount = config.Bind(Crest.Name, "Focus - Lost per hit", 6,
                new ConfigDescription(
                    "Focus lost per hit taken, regardless of masks lost or double damage.",
                    new AcceptableValueRange<int>(0, 18)))
                .OnlyWith(Enabled);
            _instance = this;
        }

        internal ConfigEntry<int> Amount { get; }

        [HarmonyPatch(typeof(HeroController), "OnHeroTookDamage")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> KeepSomeOnDamage(IEnumerable<CodeInstruction> instructions)
        {
            var reset = AccessTools.Method(typeof(HeroController), "ResetHunterUpgCrestState");
            var replacement = AccessTools.Method(typeof(FocusLossTweak), nameof(OnHeroDamaged));
            var replaced = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(reset))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                    replaced++;
                }

                yield return instruction;
            }

            if (replaced != 1)
            {
                throw new InvalidOperationException($"Expected one focus reset in OnHeroTookDamage, found {replaced}");
            }
        }

        private static void OnHeroDamaged(HeroController hero)
        {
            if (_instance == null || !_instance.IsEnabled)
            {
                hero.ResetHunterUpgCrestState();
                return;
            }

            hero.hunterUpgState.CurrentMeterHits = Math.Max(0, hero.hunterUpgState.CurrentMeterHits - _instance.Amount.Value);
        }
    }
}
