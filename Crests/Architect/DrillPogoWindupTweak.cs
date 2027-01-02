using BepInEx.Configuration;
using HutongGames.PlayMaker;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;
using UnityEngine;

namespace RebalancedCrests.Crests.Architect
{
    /// <summary>
    /// Shortens the windup of Architect's down attack. It runs in the Crest Attacks FSM:
    /// - ToolM ChargeStart: 0.1286 s until the "DownSpike Charge" clip triggers. Releasing attack has no effect yet.
    /// - ToolM ChargeCancelable: waits until attack is released (uncharged) or the clip ends (charged).
    /// - ToolM Antic: 0.0833 s "DownSpike Antic" clip, then the drill starts and its hitbox is active at once.
    /// An action appended to the first and last state leaves them early, each after its share of the configured
    /// windup. The charge clip keeps playing through ToolM ChargeCancelable, so the time to hold for the charged
    /// attack is unchanged.
    /// </summary>
    internal sealed class DrillPogoWindupTweak : Tweak
    {
        private const float ChargeStartSeconds = 0.1286f;
        private const float AnticSeconds = 0.0833f;
        private const float VanillaSeconds = ChargeStartSeconds + AnticSeconds;

        internal DrillPogoWindupTweak(ConfigFile config)
            : base(config, Crest.Architect, "Down-slash - Shorter windup",
                "Change the windup of the Down-slash (pogo) before it can hit. "
                + $"Holding attack still charges it. Vanilla: {VanillaSeconds:0.####} seconds.", false)
        {
            WindupSeconds = config.Bind(Crest.Name, "Down-slash - Windup seconds", 0f,
                new ConfigDescription(
                    "Windup of the Down-slash in seconds. 0 = it hits the moment you release attack. "
                    + $"{VanillaSeconds:0.####} behaves like vanilla.",
                    new AcceptableValueRange<float>(0f, VanillaSeconds)))
                .OnlyWith(Enabled);
        }

        private ConfigEntry<float> WindupSeconds { get; }

        internal override void Apply(HeroController hero)
        {
            AddWindups(hero.GetFsm("Crest Attacks").Fsm);
        }

        internal void AddWindups(Fsm fsm)
        {
            AddWindup(fsm.FindState("ToolM ChargeStart"), ChargeStartSeconds);
            AddWindup(fsm.FindState("ToolM Antic"), AnticSeconds);
        }

        private void AddWindup(FsmState state, float vanillaSeconds)
        {
            if (!state.HasAction<WindupAction>(action => action.Tweak == this))
            {
                state.AddAction(new WindupAction(this, vanillaSeconds / VanillaSeconds));
            }
        }

        /// <summary>
        /// Runs after the state's own actions and leaves the state once its share of the windup has passed.
        /// </summary>
        private sealed class WindupAction : FsmStateAction
        {
            private readonly float _share;
            private float _elapsed;

            internal WindupAction(DrillPogoWindupTweak tweak, float share)
            {
                Tweak = tweak;
                _share = share;
            }

            internal DrillPogoWindupTweak Tweak { get; }

            public override void OnEnter()
            {
                // At the full vanilla windup the animation clips end the states, as in vanilla
                if (!Tweak.IsActive || Tweak.WindupSeconds.Value >= VanillaSeconds)
                {
                    Finish();
                    return;
                }

                _elapsed = 0f;
                CheckWindup();
            }

            public override void OnUpdate()
            {
                _elapsed += Time.deltaTime;
                CheckWindup();
            }

            private void CheckWindup()
            {
                if (_elapsed < Tweak.WindupSeconds.Value * _share)
                {
                    return;
                }

                Core.DebugLog.Tweak(Tweak, $"Pogo windup ended after {_elapsed:0.000}s in state '{State.Name}'");
                Fsm.Event(FsmEvent.Finished);
            }
        }
    }
}
