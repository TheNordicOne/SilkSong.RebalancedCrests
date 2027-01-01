using System.Linq;
using BepInEx.Configuration;
using HutongGames.PlayMaker;
using RebalancedCrests.Core;
using UnityEngine;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Changes how Beast's Needle Strike starts. In the Nail Arts FSM it runs "Warrior2 Antic" (until the
    /// "NeedleArt Dash" clip's trigger on frame 1), then "Warrior2 Leap" (sets the forward and upward leap velocity,
    /// until the trigger on frame 4), then "Warrior2 Slash" (activates the slash, until the trigger on frame 6).
    /// Vanilla hits about 0.33 s after release. The slash is "Attacks/Charge Slash Warrior" (or "... Rage" in fury).
    /// The Animators of its two blades turn their "enemy damager" colliders on for 0.133 s. Its DamageEnemies
    /// components remember whom they hit until the slash is deactivated, so each enemy is hit once per activation.
    /// - NoLeap: an action on the antic ends it at once. One on the leap runs after its velocity is set, stops Hornet,
    ///   ends the state and jumps the clip to frame 4. tk2d fires only triggers after the frame it jumps to, so the
    ///   slash still ends on frame 6.
    /// - HitOnRelease: the leap stays as in vanilla. An action on the antic activates the slash at once (and sets
    ///   "Current Charge Slash" so the FSM's own cleanup turns it off). <see cref="HeldSlash"/> keeps its damager
    ///   colliders on while Hornet leaps and shows the leap as 'Needle Strike - Leap visual' says. An action on
    ///   "Warrior2 Slash" (whose own activation then does nothing, the slash is already active) ends the hold. Enemies
    ///   hit during the leap are not hit again.
    /// </summary>
    internal sealed class NeedleStrikeLeapTweak : Tweak
    {
        private const string AnticState = "Warrior2 Antic";
        private const string LeapState = "Warrior2 Leap";
        private const string SlashState = "Warrior2 Slash";
        private const string CurrentSlashVariable = "Current Charge Slash";
        private const string SlashPath = "Attacks/Charge Slash Warrior";
        private const string RageSlashPath = "Attacks/Charge Slash Warrior Rage";
        private const int StrikeFrame = 4;

        /// <summary>
        /// Nail Arts states between release and the slash. Outside them a held slash is turned off.
        /// </summary>
        internal static readonly string[] LeapStates =
            { AnticState, LeapState, "In Rage Mode?", "Set Nml", "Set Rage", SlashState };

        internal NeedleStrikeLeapTweak(ConfigFile config)
            : base(Crest.Beast)
        {
            Instance = this;
            Mode = config.Bind(Crest.Name, "Needle Strike - Leap", LeapMode.NoLeap,
                "How the Needle Strike starts. "
                + "Vanilla: Hornet leaps forward and hits about 0.33 seconds after release. "
                + "NoLeap: Hornet hits the moment you release, where she stands. "
                + "HitOnRelease: Hornet leaps as in vanilla and hits enemies from the moment you release. "
                + "A hit during the leap stops her forward, so she does not fly into the enemy.");
            Visual = config.Bind(Crest.Name, "Needle Strike - Leap visual", LeapVisual.HeldBlade,
                "How HitOnRelease shows that the leap hits. "
                + "HeldBlade: the blade is held in front of Hornet during the leap, then swings as usual. "
                + "SwingTwice: the swing plays when you release and again at the end of the leap.");
        }

        internal enum LeapMode
        {
            Vanilla,
            NoLeap,
            HitOnRelease,
        }

        internal static NeedleStrikeLeapTweak Instance { get; private set; }

        private ConfigEntry<LeapMode> Mode { get; }

        private ConfigEntry<LeapVisual> Visual { get; }

        protected override bool IsOwnEnabled => Mode.Value != LeapMode.Vanilla;

        private bool Is(LeapMode mode) => IsActive && Mode.Value == mode;

        internal override void Apply(HeroController hero)
        {
            var fsm = hero.GetFsm("Nail Arts");
            foreach (var (stateName, step) in new[] { (AnticState, Step.Antic), (LeapState, Step.Leap), (SlashState, Step.Slash) })
            {
                var state = fsm.GetState(stateName);
                if (!state.HasAction<StepAction>(action => action.Tweak == this))
                {
                    state.AddAction(new StepAction(this, step));
                }
            }
        }

        private enum Step
        {
            Antic,
            Leap,
            Slash,
        }

        private sealed class StepAction : FsmStateAction
        {
            private readonly Step _step;

            internal StepAction(NeedleStrikeLeapTweak tweak, Step step)
            {
                Tweak = tweak;
                _step = step;
            }

            internal NeedleStrikeLeapTweak Tweak { get; }

            public override void OnEnter()
            {
                if (Tweak.Is(LeapMode.NoLeap))
                {
                    SkipLeap();
                }
                else if (Tweak.Is(LeapMode.HitOnRelease))
                {
                    HoldSlash();
                }

                Finish();
            }

            private void SkipLeap()
            {
                if (_step == Step.Slash)
                {
                    return;
                }

                if (_step == Step.Leap)
                {
                    Owner.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
                    var animator = Owner.GetComponent<tk2dSpriteAnimator>();
                    if (animator.CurrentClip != null && animator.CurrentFrame < StrikeFrame
                                                     && animator.CurrentClip.frames.Length > StrikeFrame)
                    {
                        animator.PlayFromFrame(StrikeFrame);
                    }

                    Core.DebugLog.Tweak(Tweak, "Needle Strike hits on release without the leap");
                }

                Fsm.Event(FsmEvent.Finished);
            }

            private void HoldSlash()
            {
                if (_step == Step.Leap)
                {
                    return;
                }

                var current = Fsm.Variables.GetFsmGameObject(CurrentSlashVariable);
                if (_step == Step.Antic)
                {
                    var hero = Owner.GetComponent<HeroController>();
                    var slash = Owner.transform.Find(hero.warriorState.IsInRageMode ? RageSlashPath : SlashPath);
                    if (!slash)
                    {
                        return;
                    }

                    current.Value = slash.gameObject;
                    var held = slash.GetComponent<HeldSlash>() ?? slash.gameObject.AddComponent<HeldSlash>();
                    held.Fsm = Fsm;
                    slash.gameObject.SetActive(true);
                    held.Begin(Tweak.Visual.Value);
                    Core.DebugLog.Tweak(Tweak, $"Needle Strike hits from release, during the leap ({Tweak.Visual.Value})");
                    return;
                }

                var heldSlash = current.Value ? current.Value.GetComponent<HeldSlash>() : null;
                if (!heldSlash || !heldSlash.Holding)
                {
                    Core.DebugLog.Tweak(Tweak, $"Needle Strike slash not held at the slash ({(current.Value ? current.Value.name : "no slash")})");
                    return;
                }

                heldSlash.Release();
                Core.DebugLog.Tweak(Tweak, "Needle Strike leap ends, slash as usual");
            }
        }
    }

    /// <summary>
    /// How a HitOnRelease Needle Strike shows that its leap hits.
    /// </summary>
    internal enum LeapVisual
    {
        /// <summary>The slash's first frame stays in front of Hornet during the leap, the swing plays at the usual moment.</summary>
        HeldBlade,

        /// <summary>The swing plays at release and again at the usual moment.</summary>
        SwingTwice,
    }

    /// <summary>
    /// Keeps a Needle Strike slash hitting while Hornet leaps: after the blade Animators, its damager colliders stay on.
    /// The activation at release plays the swing. HeldBlade freezes the blade Animators on their first frame instead.
    /// <see cref="Release"/> (at the usual slash moment) restarts the Animators. When a damager hits an enemy
    /// (DamageEnemies.DamagedEnemy) during the leap, Hornet's forward speed is held at 0 until the slash, so she does not
    /// fly into the enemy, like the brake of Beast's unused older Needle Strike ("Warrior DmgBrake"). If the Nail Arts
    /// FSM leaves the leap some other way (e.g. Hornet is hit), the slash is turned off.
    /// </summary>
    internal sealed class HeldSlash : MonoBehaviour
    {
        internal Fsm Fsm;
        internal bool Holding;

        private Collider2D[] _damagers;
        private Animator[] _animators;
        private bool _frozen;
        private bool _braked;
        private Rigidbody2D _body;

        private void Awake()
        {
            var damageEnemies = GetComponentsInChildren<DamageEnemies>(true);
            foreach (var damager in damageEnemies)
            {
                damager.DamagedEnemy += Brake;
            }

            _damagers = damageEnemies
                .Select(damager => damager.GetComponent<Collider2D>())
                .Where(collider => collider)
                .ToArray();
            _animators = GetComponentsInChildren<Animator>(true);
            _body = GetComponentInParent<HeroController>().GetComponent<Rigidbody2D>();
        }

        private void Brake()
        {
            if (!Holding || _braked)
            {
                return;
            }

            _braked = true;
            HoldStill();
            Core.DebugLog.Tweak(NeedleStrikeLeapTweak.Instance, "Needle Strike leap hit, Hornet brakes");
        }

        private void HoldStill()
        {
            var velocity = _body.linearVelocity;
            velocity.x = 0f;
            _body.linearVelocity = velocity;
        }

        /// <summary>
        /// Starts holding. Call after the slash is activated.
        /// </summary>
        internal void Begin(LeapVisual visual)
        {
            Holding = true;
            _braked = false;
            if (visual == LeapVisual.HeldBlade)
            {
                // Just activated, the Animators start their clip at 0 s. Speed 0 keeps them on the first frame.
                foreach (var animator in _animators)
                {
                    animator.speed = 0f;
                }

                _frozen = true;
            }
        }

        private void OnDisable()
        {
            Holding = false;
            Unfreeze();
        }

        private void LateUpdate()
        {
            if (!Holding)
            {
                return;
            }

            if (Fsm == null || !NeedleStrikeLeapTweak.LeapStates.Contains(Fsm.ActiveStateName))
            {
                gameObject.SetActive(false);
                return;
            }

            foreach (var damager in _damagers)
            {
                damager.enabled = true;
            }

            if (_braked)
            {
                HoldStill();
            }
        }

        /// <summary>
        /// Ends holding at the usual slash moment and plays the swing there if the visual has one.
        /// </summary>
        internal void Release()
        {
            Holding = false;
            Unfreeze();
            Restart();
        }

        private void Unfreeze()
        {
            if (!_frozen)
            {
                return;
            }

            _frozen = false;
            foreach (var animator in _animators)
            {
                animator.speed = 1f;
            }
        }

        private void Restart()
        {
            foreach (var animator in _animators)
            {
                if (animator.isActiveAndEnabled)
                {
                    animator.Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, 0f);
                }
            }
        }
    }
}
