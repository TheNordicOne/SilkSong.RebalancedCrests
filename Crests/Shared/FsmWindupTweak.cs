using BepInEx.Configuration;
using HutongGames.PlayMaker;
using RebalancedCrests.Core;
using RebalancedCrests.Menu;
using UnityEngine;

namespace RebalancedCrests.Crests.Shared
{
    /// <summary>
    /// Shortens the windup of a crest attack that an FSM runs: the Run-slash (Sprint FSM) or Beast's Down-slash
    /// (Crest Attacks FSM). The FSM has antic states that wait for an animation clip (complete or trigger frame) before
    /// the hitbox is enabled. An action appended to those states leaves them early. Some states are shared between
    /// crests (e.g. "Attack Antic" for Hunter, Witch and Cloakless), so the action only acts while this tweak's crest
    /// is equipped.
    /// The antic states are either alternatives (Wanderer's "Wanderer Nml" or "Wanderer Alt") or a chain that runs in
    /// order (Beast's Run-slash "Warrior Antic" then "Warrior Leap"). For a chain the time counts from entering its
    /// first state, so the setting is the whole windup.
    /// </summary>
    internal sealed class FsmWindupTweak : Tweak
    {
        private readonly string _fsmName;
        private readonly string[] _anticStates;
        private readonly bool _chained;
        private readonly int _strikeFrame;
        private float _windupStart;

        /// <param name="vanillaSeconds">Vanilla windup, used for the description and the upper limit.</param>
        /// <param name="strikeFrame">
        /// For crests whose following states keep playing the antic clip: the clip frame where the strike starts. The
        /// hero animation jumps there when the windup is skipped, so the animation matches the hit. -1 if the following
        /// states play their own clip.
        /// </param>
        /// <param name="chained">True if the antic states run one after another, false if they are alternatives.</param>
        /// <param name="anticStates">FSM states that hold the windup.</param>
        private FsmWindupTweak(ConfigFile config, Crest crest, string fsmName, string move, float vanillaSeconds,
            int strikeFrame, bool chained, string[] anticStates)
            : base(config, crest, $"{move} - Shorter windup",
                $"Change the windup of the {move} before it can hit. Vanilla: {vanillaSeconds:0.####} seconds.")
        {
            _fsmName = fsmName;
            _anticStates = anticStates;
            _chained = chained;
            _strikeFrame = strikeFrame;
            WindupSeconds = config.Bind(crest.Name, $"{move} - Windup seconds", 0f,
                new ConfigDescription(
                    $"Windup of the {move} in seconds. 0 = it hits the moment you press attack. "
                    + $"Values of {vanillaSeconds:0.####} or more behave like vanilla.",
                    new AcceptableValueRange<float>(0f, vanillaSeconds)))
                .OnlyWith(Enabled);
        }

        /// <summary>
        /// The Run-slash windup, in the Sprint FSM.
        /// </summary>
        internal static FsmWindupTweak RunSlash(ConfigFile config, Crest crest, float vanillaSeconds, int strikeFrame,
            bool chained, params string[] anticStates) =>
            new FsmWindupTweak(config, crest, "Sprint", "Run-slash", vanillaSeconds, strikeFrame, chained, anticStates);

        /// <summary>
        /// A Down-slash windup that runs in the Crest Attacks FSM.
        /// </summary>
        internal static FsmWindupTweak DownSlash(ConfigFile config, Crest crest, float vanillaSeconds, params string[] anticStates) =>
            new FsmWindupTweak(config, crest, "Crest Attacks", "Down-slash", vanillaSeconds, -1, true, anticStates);

        private ConfigEntry<float> WindupSeconds { get; }

        internal override void Apply(HeroController hero)
        {
            foreach (var stateName in _anticStates)
            {
                var state = hero.GetFsm(_fsmName).GetState(stateName);
                if (!state.HasAction<WindupAction>(action => action.Tweak == this))
                {
                    state.AddAction(new WindupAction(this));
                }
            }
        }

        /// <summary>
        /// Runs after the state's own actions (antic clip, attack speed, deceleration) and leaves the state early.
        /// </summary>
        private sealed class WindupAction : FsmStateAction
        {
            private float Elapsed => Time.time - Tweak._windupStart;

            internal WindupAction(FsmWindupTweak tweak)
            {
                Tweak = tweak;
            }

            internal FsmWindupTweak Tweak { get; }

            public override void OnEnter()
            {
                if (!Tweak.IsActive)
                {
                    Finish();
                    return;
                }

                if (!Tweak._chained || State.Name == Tweak._anticStates[0])
                {
                    Tweak._windupStart = Time.time;
                }

                CheckWindup();
            }

            public override void OnUpdate() => CheckWindup();

            private void CheckWindup()
            {
                if (Elapsed < Tweak.WindupSeconds.Value)
                {
                    return;
                }

                var state = State.Name;
                Fsm.Event(FsmEvent.Finished);
                if (Tweak._strikeFrame >= 0)
                {
                    var animator = Owner.GetComponent<tk2dSpriteAnimator>();
                    if (animator.CurrentClip != null && animator.CurrentClip.frames.Length > Tweak._strikeFrame
                                                     && animator.CurrentFrame < Tweak._strikeFrame)
                    {
                        animator.PlayFromFrame(Tweak._strikeFrame);
                    }
                }

                Core.DebugLog.Tweak(Tweak, $"Windup ended after {Elapsed:0.000}s in state '{state}'");
            }
        }
    }
}
