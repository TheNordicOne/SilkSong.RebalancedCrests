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
    /// Their nailDamageMultiplier is 2.5 (3 in fury), a Beast nail slash has 1.
    /// - NoLeap: an action on the antic ends it at once. One on the leap runs after its velocity is set, stops Hornet,
    ///   ends the state and jumps the clip to frame 4. tk2d fires only triggers after the frame it jumps to, so the
    ///   slash still ends on frame 6.
    /// - StrikeTwice: the leap stays as in vanilla. An action on the antic activates the slash at once, which swings
    ///   it (and sets "Current Charge Slash" so the FSM's own cleanup turns it off). <see cref="HeldSlash"/> keeps its
    ///   damager colliders on while Hornet leaps. An action on "Warrior2 Slash" (whose own activation then does
    ///   nothing, the slash is already active) swings it again. With 'Needle Strike - Hit twice' the damagers forget
    ///   whom they hit before the second swing and each hit deals 'Needle Strike - Damage per hit' percent.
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
                + "StrikeTwice: Hornet swings the moment you release, leaps as in vanilla and swings again at the "
                + "end of the leap. A hit during the leap stops her forward, so she does not fly into the enemy.");
            HitTwice = config.Bind(Crest.Name, "Needle Strike - Hit twice", true,
                "StrikeTwice only. On: both swings can hit the same enemy, each with 'Needle Strike - Damage per hit'. "
                + "Off: an enemy is hit once per Needle Strike, with full damage.");
            DamagePercent = config.Bind(Crest.Name, "Needle Strike - Damage per hit", 75,
                new ConfigDescription(
                    "StrikeTwice with 'Needle Strike - Hit twice' only. Damage of each hit in percent of a vanilla "
                    + "Needle Strike, which deals 2.5 times a normal swing.",
                    new AcceptableValueRange<int>(10, 100)));
        }

        internal enum LeapMode
        {
            Vanilla,
            NoLeap,
            StrikeTwice,
        }

        internal static NeedleStrikeLeapTweak Instance { get; private set; }

        private ConfigEntry<LeapMode> Mode { get; }

        internal ConfigEntry<bool> HitTwice { get; }

        internal ConfigEntry<int> DamagePercent { get; }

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
                else if (Tweak.Is(LeapMode.StrikeTwice))
                {
                    StrikeTwice();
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

            private void StrikeTwice()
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
                    var damageShare = Tweak.HitTwice.Value ? Tweak.DamagePercent.Value / 100f : 1f;
                    held.Begin(damageShare);
                    slash.gameObject.SetActive(true);
                    Core.DebugLog.Tweak(Tweak, $"Needle Strike swings on release, {damageShare:P0} damage per hit");
                    return;
                }

                var heldSlash = current.Value ? current.Value.GetComponent<HeldSlash>() : null;
                if (!heldSlash || !heldSlash.Holding)
                {
                    Core.DebugLog.Tweak(Tweak, $"Needle Strike slash not held at the slash ({(current.Value ? current.Value.name : "no slash")})");
                    return;
                }

                heldSlash.Release(Tweak.HitTwice.Value);
                Core.DebugLog.Tweak(Tweak, $"Needle Strike swings again{(Tweak.HitTwice.Value ? ", enemies can be hit again" : "")}");
            }
        }
    }

    /// <summary>
    /// Keeps a StrikeTwice Needle Strike slash hitting while Hornet leaps: after the blade Animators, its damager
    /// colliders stay on. When a damager hits an enemy (DamageEnemies.DamagedEnemy) during the leap, Hornet's forward
    /// speed is held at 0 until the second swing, so she does not fly into the enemy, like the brake of Beast's unused
    /// older Needle Strike ("Warrior DmgBrake"). <see cref="Release"/> (at the usual slash moment) restarts the blade
    /// Animators for the second swing and, for two hits, clears the damagers' hit memory (DamageEnemies.ClearLists).
    /// The damage share scales each damager's nailDamageMultiplier until the slash is turned off. If the Nail Arts FSM
    /// leaves the leap some other way (e.g. Hornet is hit), the slash is turned off.
    /// </summary>
    internal sealed class HeldSlash : MonoBehaviour
    {
        internal Fsm Fsm;
        internal bool Holding;

        private DamageEnemies[] _damageEnemies;
        private float[] _vanillaMultipliers;
        private Collider2D[] _damagers;
        private Animator[] _animators;
        private Rigidbody2D _body;
        private bool _braked;
        private bool _scaled;

        private void Awake()
        {
            _damageEnemies = GetComponentsInChildren<DamageEnemies>(true);
            foreach (var damager in _damageEnemies)
            {
                damager.DamagedEnemy += Brake;
            }

            _vanillaMultipliers = _damageEnemies.Select(damager => damager.nailDamageMultiplier).ToArray();
            _damagers = _damageEnemies
                .Select(damager => damager.GetComponent<Collider2D>())
                .Where(collider => collider)
                .ToArray();
            _animators = GetComponentsInChildren<Animator>(true);
            _body = GetComponentInParent<HeroController>().GetComponent<Rigidbody2D>();
        }

        /// <summary>
        /// Starts holding. Call before the slash is activated.
        /// </summary>
        internal void Begin(float damageShare)
        {
            Holding = true;
            _braked = false;
            _scaled = !Mathf.Approximately(damageShare, 1f);
            for (var i = 0; i < _damageEnemies.Length; i++)
            {
                _damageEnemies[i].nailDamageMultiplier = _vanillaMultipliers[i] * damageShare;
            }
        }

        private void OnDisable()
        {
            Holding = false;
            if (!_scaled)
            {
                return;
            }

            _scaled = false;
            for (var i = 0; i < _damageEnemies.Length; i++)
            {
                _damageEnemies[i].nailDamageMultiplier = _vanillaMultipliers[i];
            }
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
        /// Ends holding at the usual slash moment and swings again.
        /// </summary>
        /// <param name="hitAgain">Lets enemies hit by the first swing be hit by the second.</param>
        internal void Release(bool hitAgain)
        {
            Holding = false;
            if (hitAgain)
            {
                foreach (var damager in _damageEnemies)
                {
                    damager.ClearLists();
                }
            }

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
