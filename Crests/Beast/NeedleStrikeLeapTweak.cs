using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using GlobalSettings;
using HarmonyLib;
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
                + "StrikeTwice: Hornet swings upwards the moment you release, leaps as in vanilla and swings down at "
                + "the end of the leap. What a hit during the leap does is set by 'Needle Strike - Leap hit'. A blocked swing "
                + "always bounces her back, and a block before the second swing cancels it so you can react.");
            HitTwice = config.Bind(Crest.Name, "Needle Strike - Hit twice", true,
                "StrikeTwice only. On: both swings can hit the same enemy, each with 'Needle Strike - Damage per hit'. "
                + "Off: an enemy is hit once per Needle Strike, with full damage.");
            DamagePercent = config.Bind(Crest.Name, "Needle Strike - Damage per hit", 75,
                new ConfigDescription(
                    "StrikeTwice with 'Needle Strike - Hit twice' only. Damage of each hit in percent of a vanilla "
                    + "Needle Strike, which deals 2.5 times a normal swing.",
                    new AcceptableValueRange<int>(10, 100)));
            LeapHit = config.Bind(Crest.Name, "Needle Strike - Leap hit", LeapHitReaction.Bounce,
                "StrikeTwice only. What a hit during the leap does, so Hornet does not fly into the enemy. "
                + "Bounce: she is pushed back, see 'Needle Strike - Bounce speed' and 'Needle Strike - Bounce seconds'. "
                + "HardStop: she stops moving forward and up and drops where she is, the second swing comes as usual. "
                + "SwingAtOnce: the leap ends and the second swing comes right away, then she is pushed back.");
            BounceSpeed = config.Bind(Crest.Name, "Needle Strike - Bounce speed", 3.75f,
                new ConfigDescription("Speed of the push back after a Bounce leap hit or a blocked swing. "
                    + "3.75 = the push back after a normal swing hits.",
                    new AcceptableValueRange<float>(0.5f, 20f)));
            BounceSeconds = config.Bind(Crest.Name, "Needle Strike - Bounce seconds", 0.16f,
                new ConfigDescription("How long the push back lasts. 0.16 = the push back after a normal swing hits.",
                    new AcceptableValueRange<float>(0.02f, 0.5f)));
        }

        internal enum LeapHitReaction
        {
            Bounce,
            HardStop,
            SwingAtOnce,
        }

        internal ConfigEntry<LeapHitReaction> LeapHit { get; }

        internal ConfigEntry<float> BounceSpeed { get; }

        internal ConfigEntry<float> BounceSeconds { get; }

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
                var current = Fsm.Variables.GetFsmGameObject(CurrentSlashVariable);
                if (_step == Step.Leap)
                {
                    var leapSlash = current.Value ? current.Value.GetComponent<HeldSlash>() : null;
                    if (leapSlash && leapSlash.Holding)
                    {
                        leapSlash.LeapStarted();
                    }

                    return;
                }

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
                    held.Begin(damageShare, Tweak.LeapHit.Value);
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
    /// colliders stay on. The first swing is mirrored top to bottom (slash localScale.y negated), look and hitbox, so it
    /// swings upwards. When a damager hits an enemy (DamageEnemies.DamagedEnemyGameObject) or is blocked (Tinked,
    /// ParriedEnemy) during the leap, 'Needle Strike - Leap hit' decides:
    /// - Bounce: Hornet is pushed away from the enemy at 'Bounce speed' for 'Bounce seconds' (a normal swing's recoil is
    ///   HeroController RECOIL_HOR_VELOCITY 3.75 for RECOIL_HOR_STEPS 8 physics steps). After that she cannot move
    ///   towards it until the second swing.
    /// - HardStop: forward speed 0 and no upward speed until the second swing, so she drops where she is.
    /// - SwingAtOnce: the Nail Arts FSM is sent FINISHED, which leaves the antic or the leap. A leap that starts after
    ///   that is ended at once (see <see cref="LeapStarted"/>), the hero clip jumps to the strike frame, and the second
    ///   swing plays. Then the push back of Bounce follows.
    /// The push itself is done by <see cref="StrikeBounce"/>. The velocity is set in FixedUpdate and LateUpdate,
    /// because the leap's FSM actions set it in Update.
    /// <see cref="Release"/> (at the usual slash moment) restores the scale, restarts the blade Animators for the second
    /// swing and, for two hits, clears the damagers' hit memory (<see cref="ForgetHits"/>). The damage share scales each
    /// damager's nailDamageMultiplier until the slash is turned off. If the Nail Arts FSM leaves the leap some other way
    /// (e.g. Hornet is hit), the slash is turned off.
    /// </summary>
    internal sealed class HeldSlash : MonoBehaviour
    {
        private const int StrikeFrame = 4;

        private static readonly AccessTools.FieldRef<DamageEnemies, HashSet<Collider2D>> InsideColliders =
            AccessTools.FieldRefAccess<DamageEnemies, HashSet<Collider2D>>("enteredColliders");

        internal Fsm Fsm;
        internal bool Holding;

        private DamageEnemies[] _damageEnemies;
        private float[] _vanillaMultipliers;
        private Collider2D[] _damagers;
        private Animator[] _animators;
        private HeroController _hero;
        private Rigidbody2D _body;
        private NeedleStrikeLeapTweak.LeapHitReaction _reaction;
        private bool _scaled;
        private bool _mirrored;
        private bool _reacted;
        private bool _blockBounced;
        private bool _pushing;
        private float _awayDirection;

        /// <summary>
        /// Called from <see cref="Begin"/> instead of Awake, which does not run before the slash is first activated.
        /// </summary>
        private void Initialise()
        {
            if (_damageEnemies != null)
            {
                return;
            }

            _hero = GetComponentInParent<HeroController>(true);
            _body = _hero.GetComponent<Rigidbody2D>();
            _animators = GetComponentsInChildren<Animator>(true);
            _damageEnemies = GetComponentsInChildren<DamageEnemies>(true);
            foreach (var damager in _damageEnemies)
            {
                damager.DamagedEnemyGameObject += React;
                damager.ParriedEnemy += Blocked;
                damager.Tinked.AddListener(Blocked);
            }

            _vanillaMultipliers = _damageEnemies.Select(damager => damager.nailDamageMultiplier).ToArray();
            _damagers = _damageEnemies
                .Select(damager => damager.GetComponent<Collider2D>())
                .Where(collider => collider)
                .ToArray();
        }

        private static NeedleStrikeLeapTweak Tweak => NeedleStrikeLeapTweak.Instance;

        /// <summary>
        /// A block always bounces Hornet back, whatever 'Leap hit' says. A block of the first swing or during the leap
        /// also cancels the second swing: the slash is turned off and the Nail Arts FSM goes to "Set Finished", which
        /// gives control back (Regain Partial Control), so the player can react.
        /// </summary>
        private void Blocked()
        {
            if (Tweak == null || _blockBounced || !isActiveAndEnabled)
            {
                return;
            }

            _blockBounced = true;
            var direction = _hero.cState.facingRight ? -1f : 1f;
            StrikeBounce.Begin(_hero, direction, Tweak.BounceSpeed.Value, Tweak.BounceSeconds.Value);
            if (!Holding)
            {
                Core.DebugLog.Tweak(Tweak, "Needle Strike second swing blocked, Hornet bounces back");
                return;
            }

            _reacted = true;
            _pushing = false;
            Core.DebugLog.Tweak(Tweak, "Needle Strike blocked during the leap, Hornet bounces back, second swing cancelled");
            Fsm?.SetState("Set Finished");
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Starts holding. Call before the slash is activated.
        /// </summary>
        internal void Begin(float damageShare, NeedleStrikeLeapTweak.LeapHitReaction reaction)
        {
            Initialise();
            Holding = true;
            _reaction = reaction;
            _reacted = false;
            _blockBounced = false;
            _pushing = false;
            Mirror(true);
            _scaled = !Mathf.Approximately(damageShare, 1f);
            for (var i = 0; i < _damageEnemies.Length; i++)
            {
                _damageEnemies[i].nailDamageMultiplier = _vanillaMultipliers[i] * damageShare;
            }
        }

        private void OnDisable()
        {
            Holding = false;
            _pushing = false;
            Mirror(false);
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

        private void Mirror(bool mirrored)
        {
            if (_mirrored == mirrored)
            {
                return;
            }

            _mirrored = mirrored;
            var scale = transform.localScale;
            scale.y = -scale.y;
            transform.localScale = scale;
        }

        /// <summary>
        /// Clears whom a damager has hit. ClearLists also forgets which colliders are inside it, and an enemy that
        /// stays inside causes no new OnTriggerEnter2D, so those are put back.
        /// </summary>
        private static void ForgetHits(DamageEnemies damager)
        {
            var inside = InsideColliders(damager);
            var stillInside = inside.ToArray();
            damager.ClearLists();
            inside.UnionWith(stillInside);
        }

        /// <param name="enemy">The enemy hit.</param>
        private void React(GameObject enemy)
        {
            if (!Holding && enemy)
            {
                Core.DebugLog.Tweak(Tweak, "Needle Strike second swing hits");
            }

            if (!Holding || _reacted || !enemy)
            {
                return;
            }

            _reacted = true;
            _awayDirection = Mathf.Sign(_hero.transform.position.x - enemy.transform.position.x);
            Core.DebugLog.Tweak(Tweak, $"Needle Strike leap hit, {_reaction}");
            switch (_reaction)
            {
                case NeedleStrikeLeapTweak.LeapHitReaction.Bounce:
                    StartPush();
                    break;
                case NeedleStrikeLeapTweak.LeapHitReaction.HardStop:
                    Stop();
                    break;
                case NeedleStrikeLeapTweak.LeapHitReaction.SwingAtOnce:
                    Stop();
                    Fsm?.Event(FsmEvent.Finished);
                    break;
            }
        }

        /// <summary>
        /// Called when the leap state starts. After a SwingAtOnce reaction in the antic, the leap is ended at once.
        /// </summary>
        internal void LeapStarted()
        {
            if (!_reacted)
            {
                return;
            }

            Move();
            if (_reaction != NeedleStrikeLeapTweak.LeapHitReaction.SwingAtOnce)
            {
                return;
            }

            var animator = _hero.GetComponent<tk2dSpriteAnimator>();
            if (animator.CurrentClip != null && animator.CurrentFrame < StrikeFrame
                                             && animator.CurrentClip.frames.Length > StrikeFrame)
            {
                animator.PlayFromFrame(StrikeFrame);
            }

            Fsm?.Event(FsmEvent.Finished);
        }

        private void StartPush()
        {
            _pushing = true;
            StrikeBounce.Begin(_hero, _awayDirection, Tweak.BounceSpeed.Value, Tweak.BounceSeconds.Value);
        }

        private void Stop()
        {
            var velocity = _body.linearVelocity;
            velocity.x = 0f;
            velocity.y = Mathf.Min(velocity.y, 0f);
            StrikeBounce.SetVelocity(_body, velocity);
        }

        /// <summary>
        /// Applies the reaction to Hornet's velocity for this frame. A Bounce keeps the leap's upward speed.
        /// </summary>
        private void Move()
        {
            if (!_pushing)
            {
                Stop();
                return;
            }

            if (StrikeBounce.Continue(_hero))
            {
                return;
            }

            var velocity = _body.linearVelocity;
            if (velocity.x * _awayDirection < 0f)
            {
                velocity.x = 0f;
                StrikeBounce.SetVelocity(_body, velocity);
            }
        }

        private void FixedUpdate()
        {
            if (_reacted && Holding)
            {
                Move();
            }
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

            if (_reacted)
            {
                Move();
            }
        }

        /// <summary>
        /// Ends holding at the usual slash moment (or at once after SwingAtOnce) and swings again.
        /// </summary>
        /// <param name="hitAgain">Lets enemies hit by the first swing be hit by the second.</param>
        internal void Release(bool hitAgain)
        {
            Holding = false;
            Mirror(false);
            if (_reacted && _reaction == NeedleStrikeLeapTweak.LeapHitReaction.SwingAtOnce)
            {
                StartPush();
            }

            if (hitAgain)
            {
                foreach (var damager in _damageEnemies)
                {
                    ForgetHits(damager);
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

    /// <summary>
    /// Pushes Hornet back after a StrikeTwice Needle Strike hit or was blocked. It lives on the hero, because a
    /// blocked slash is turned off right away. The game's own recoil does not run while the Needle Strike has control,
    /// so the push is applied right after HeroController.FixedUpdate. LateUpdate repeats it, because the Nail Arts
    /// FSM's actions set velocity in Update. Once the player has control again, the rest of the push is done by
    /// HeroController.Recoil, so it behaves exactly like the recoil of a normal swing. Getting hit, dashing or leaving the room ends it.
    /// </summary>
    internal sealed class StrikeBounce : MonoBehaviour
    {
        private HeroController _hero;
        private Rigidbody2D _body;
        private float _direction;
        private float _speed;
        private int _stepsLeft;
        private float _startX;

        /// <summary>
        /// Position and speed at each physics step of the push, for the log.
        /// </summary>
        private readonly StringBuilder _trace = new StringBuilder();

        internal static void Begin(HeroController hero, float direction, float speed, float seconds)
        {
            var bounce = hero.GetComponent<StrikeBounce>() ?? hero.gameObject.AddComponent<StrikeBounce>();
            bounce._hero = hero;
            bounce._body = hero.GetComponent<Rigidbody2D>();
            bounce._direction = direction;
            bounce._speed = speed;
            bounce._stepsLeft = Mathf.Max(1, Mathf.RoundToInt(seconds / Time.fixedDeltaTime * BeltShare(hero)));
            bounce._startX = hero.transform.position.x;
            bounce._trace.Clear();
            bounce._trace.Append($"{bounce._stepsLeft} steps at {direction * speed:0.00}:");
            bounce.Push();
        }

        /// <summary>
        /// The Weighted Belt (WeightedAnkletTool) shortens the push like it shortens a normal swing's recoil.
        /// </summary>
        private static float BeltShare(HeroController hero) => Gameplay.WeightedAnkletTool.IsEquipped
            ? (float)Gameplay.WeightedAnkletRecoilSteps / hero.RECOIL_HOR_STEPS
            : 1f;

        /// <summary>
        /// Applies a running push. Returns false when there is none.
        /// </summary>
        internal static bool Continue(HeroController hero)
        {
            var bounce = hero.GetComponent<StrikeBounce>();
            return bounce && bounce.Push();
        }

        /// <summary>
        /// Sets Hornet's velocity. During the leap UmbrellaWindObject (glide movement) keeps its own horizontal speed
        /// and writes it to the body every physics step, so that one is set too.
        /// </summary>
        internal static void SetVelocity(Rigidbody2D body, Vector2 velocity)
        {
            body.linearVelocity = velocity;
            var glide = body.GetComponent<UmbrellaWindObject>();
            if (glide && glide.IsActive)
            {
                glide.SelfXSpeed = velocity.x;
            }
        }

        private bool Push()
        {
            if (_stepsLeft <= 0)
            {
                return false;
            }

            var state = _hero.cState;
            // hero_state no_input does not mean she was hit: the Needle Strike itself puts her in it.
            if (state.recoilFrozen || state.recoiling || state.hazardDeath || state.hazardRespawning
                || state.dashing || state.transitioning || state.dead)
            {
                _stepsLeft = 0;
                _trace.Append($" ended early, hit {state.recoilFrozen || state.recoiling}, dashing {state.dashing}, transitioning {state.transitioning}");
                return false;
            }

            var velocity = _body.linearVelocity;
            velocity.x = _direction * _speed;
            SetVelocity(_body, velocity);
            return true;
        }

        private void Step()
        {
            var speedBefore = _body.linearVelocity.x;
            if (Push())
            {
                _stepsLeft--;
                _trace.Append($" [x {_body.position.x - _startX:0.00}, was {speedBefore:0.00}, {_hero.hero_state}]");
                if (_stepsLeft > 0 && !_hero.controlReqlinquished)
                {
                    _trace.Append($" {_stepsLeft} steps left to the game's own recoil");
                    _hero.Recoil(_direction > 0f, _stepsLeft, _speed);
                    _stepsLeft = 0;
                }
            }
            else if (!float.IsNaN(_startX) && !_hero.cState.recoilingLeft && !_hero.cState.recoilingRight)
            {
                var distance = (_hero.transform.position.x - _startX) * _direction;
                Core.DebugLog.Tweak(NeedleStrikeLeapTweak.Instance, $"Needle Strike bounce moved Hornet back {distance:0.00}, {_trace}");
                _startX = float.NaN;
            }
        }

        private void LateUpdate() => Push();

        [HarmonyPatch(typeof(HeroController), "FixedUpdate")]
        private static class AfterHeroMovement
        {
            [HarmonyPostfix]
            private static void Postfix(HeroController __instance)
            {
                var bounce = __instance.GetComponent<StrikeBounce>();
                if (bounce)
                {
                    bounce.Step();
                }
            }
        }
    }
}
