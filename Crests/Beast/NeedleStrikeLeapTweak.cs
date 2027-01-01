using BepInEx.Configuration;
using HutongGames.PlayMaker;
using RebalancedCrests.Core;
using UnityEngine;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Beast's Needle Strike hits from the moment the button is released.
    /// In the Nail Arts FSM it runs "Warrior2 Antic" (until the "NeedleArt Dash" clip's trigger on frame 1), then
    /// "Warrior2 Leap" (sets the forward and upward leap velocity, until the trigger on frame 4), then
    /// "Warrior2 Slash" (activates the slash, until the trigger on frame 6). Vanilla hits about 0.33 s after release.
    /// An action appended to the antic ends it at once. One appended to the leap runs after its velocity is set,
    /// stops Hornet (NoLeap) or keeps the leap as a lunge during the slash (HitOnRelease), ends the state and jumps
    /// the clip to frame 4. tk2d fires only triggers after the frame it jumps to, so the slash still ends on frame 6.
    /// </summary>
    internal sealed class NeedleStrikeLeapTweak : Tweak
    {
        private const string AnticState = "Warrior2 Antic";
        private const string LeapState = "Warrior2 Leap";
        private const int StrikeFrame = 4;

        internal NeedleStrikeLeapTweak(ConfigFile config)
            : base(Crest.Beast)
        {
            Mode = config.Bind(Crest.Name, "Needle Strike - Leap", LeapMode.NoLeap,
                "How the Needle Strike starts. "
                + "Vanilla: Hornet leaps forward and hits about 0.33 seconds after release. "
                + "NoLeap: Hornet hits the moment you release, where she stands. "
                + "HitOnRelease: Hornet hits the moment you release and still lunges forward.");
        }

        internal enum LeapMode
        {
            Vanilla,
            NoLeap,
            HitOnRelease,
        }

        private ConfigEntry<LeapMode> Mode { get; }

        protected override bool IsOwnEnabled => Mode.Value != LeapMode.Vanilla;

        internal override void Apply(HeroController hero)
        {
            var fsm = hero.GetFsm("Nail Arts");
            var antic = fsm.GetState(AnticState);
            if (!antic.HasAction<SkipAction>(_ => true))
            {
                antic.AddAction(new SkipAction(this, false));
            }

            var leap = fsm.GetState(LeapState);
            if (!leap.HasAction<SkipAction>(_ => true))
            {
                leap.AddAction(new SkipAction(this, true));
            }
        }

        private sealed class SkipAction : FsmStateAction
        {
            private readonly NeedleStrikeLeapTweak _tweak;
            private readonly bool _isLeap;

            internal SkipAction(NeedleStrikeLeapTweak tweak, bool isLeap)
            {
                _tweak = tweak;
                _isLeap = isLeap;
            }

            public override void OnEnter()
            {
                if (!_tweak.IsActive)
                {
                    Finish();
                    return;
                }

                if (_isLeap)
                {
                    if (_tweak.Mode.Value == LeapMode.NoLeap)
                    {
                        Owner.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
                    }

                    var animator = Owner.GetComponent<tk2dSpriteAnimator>();
                    if (animator.CurrentClip != null && animator.CurrentFrame < StrikeFrame
                                                     && animator.CurrentClip.frames.Length > StrikeFrame)
                    {
                        animator.PlayFromFrame(StrikeFrame);
                    }

                    Core.DebugLog.Tweak(_tweak, $"Needle Strike hits on release ({_tweak.Mode.Value})");
                }

                Fsm.Event(FsmEvent.Finished);
            }
        }
    }
}
