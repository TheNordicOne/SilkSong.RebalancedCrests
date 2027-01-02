using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using GlobalEnums;
using GlobalSettings;
using HarmonyLib;
using HutongGames.PlayMaker;
using RebalancedCrests.Core;
using UnityEngine;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// How often Beast's Needle Strike swings and hits. SwingTwice hits each enemy once, StrikeTwice up to twice.
    /// </summary>
    internal enum NeedleStrikeStyle
    {
        Vanilla,
        StrikeOnceInPlace,
        SwingTwice,
        StrikeTwice,
    }

    /// <summary>
    /// What a hit of SwingTwice or StrikeTwice does to Hornet, see <see cref="HeldSlash"/>.
    /// </summary>
    internal enum NeedleStrikeHitReaction
    {
        Bounce,
        Stop,
        Chase,
    }

    /// <summary>
    /// Changes how Beast's Needle Strike plays out. In the Nail Arts FSM it runs "Warrior2 Antic" (until the
    /// "NeedleArt Dash" clip's trigger on frame 1), then "Warrior2 Leap" (sets the forward and upward leap velocity,
    /// until the trigger on frame 4), then "Warrior2 Slash" (activates the slash, until the trigger on frame 6).
    /// Vanilla hits about 0.33 s after release. The slash is "Attacks/Charge Slash Warrior" (or "... Rage" in fury).
    /// The Animators of its two blades turn their "enemy damager" colliders on for 0.133 s. Its DamageEnemies
    /// components remember whom they hit until the slash is deactivated, so each enemy is hit once per activation.
    /// Their nailDamageMultiplier is 2.5 (3 in fury), a Beast nail slash has 1.
    /// - StrikeOnceInPlace: an action on the antic ends it at once. One on the leap runs after its velocity is set, stops Hornet,
    ///   ends the state and jumps the clip to frame 4. tk2d fires only triggers after the frame it jumps to, so the
    ///   slash still ends on frame 6.
    /// - SwingTwice and StrikeTwice: an action on the antic activates the slash at once (and sets "Current Charge Slash" so the
    ///   FSM's own cleanup turns it off). <see cref="HeldSlash"/> keeps its damager colliders on while Hornet leaps. An
    ///   action on "Warrior2 Slash" (whose own activation then does nothing, the slash is already active) swings it.
    /// </summary>
    internal sealed class NeedleStrikeStyleTweak : Tweak
    {
        private const string AnticState = "Warrior2 Antic";
        private const string LeapState = "Warrior2 Leap";
        private const string SlashState = "Warrior2 Slash";
        private const string CurrentSlashVariable = "Current Charge Slash";
        private const string SlashPath = "Attacks/Charge Slash Warrior";
        private const string RageSlashPath = "Attacks/Charge Slash Warrior Rage";
        internal const int StrikeFrame = 4;

        /// <summary>
        /// Nail Arts states between release and the slash. Outside them a held slash is turned off.
        /// </summary>
        internal static readonly string[] LeapStates =
            { AnticState, LeapState, "In Rage Mode?", "Set Nml", "Set Rage", SlashState };

        internal NeedleStrikeStyleTweak(ConfigFile config)
            : base(Crest.Beast)
        {
            Instance = this;
            _style = config.Bind(Crest.Name, "Needle Strike - Style", NeedleStrikeStyle.StrikeOnceInPlace,
                "How often the Needle Strike swings and hits. "
                + "Vanilla: leap, then one swing. "
                + "StrikeOnceInPlace: one swing on release, no leap. "
                + "SwingTwice: an upward swing on release and a downward swing at the end of the leap, each enemy is hit once. "
                + "StrikeTwice: the same two swings, each enemy can be hit by both.");
            _afterFirstSwipe = config.Bind(Crest.Name, "Needle Strike - After first swipe", NeedleStrikeHitReaction.Chase,
                "SwingTwice and StrikeTwice only. What Hornet does when the first swipe hits an enemy. "
                + "Bounce: she is pushed back. "
                + "Stop: she brakes. "
                + "Chase: she follows the enemy and stops in front of it, at most 4 units away. "
                + "If it misses she does the full leap.");
            _afterSecondSwipe = config.Bind(Crest.Name, "Needle Strike - After second swipe", NeedleStrikeHitReaction.Bounce,
                "SwingTwice and StrikeTwice only. What Hornet does when the second swipe hits an enemy. "
                + "Bounce: she is pushed back. "
                + "Stop: she brakes. "
                + "Chase: she follows the enemy and stops in front of it, at most 4 units away.");
            _damagePercent = config.Bind(Crest.Name, "Needle Strike - Damage per hit", 75,
                new ConfigDescription(
                    "StrikeTwice only. Damage of each hit in percent of a vanilla Needle Strike, "
                    + "which deals 2.5 times a normal swing.",
                    new AcceptableValueRange<int>(10, 100)));
        }

        private readonly ConfigEntry<NeedleStrikeStyle> _style;
        private readonly ConfigEntry<NeedleStrikeHitReaction> _afterFirstSwipe;
        private readonly ConfigEntry<NeedleStrikeHitReaction> _afterSecondSwipe;
        private readonly ConfigEntry<int> _damagePercent;

        internal static NeedleStrikeStyleTweak Instance { get; private set; }

        protected override bool IsOwnEnabled => _style.Value != NeedleStrikeStyle.Vanilla;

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

            internal StepAction(NeedleStrikeStyleTweak tweak, Step step)
            {
                Tweak = tweak;
                _step = step;
            }

            internal NeedleStrikeStyleTweak Tweak { get; }

            public override void OnEnter()
            {
                if (Tweak.IsActive)
                {
                    if (Tweak._style.Value == NeedleStrikeStyle.StrikeOnceInPlace)
                    {
                        SkipLeap();
                    }
                    else
                    {
                        HoldSlash();
                    }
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
                var current = Fsm.Variables.GetFsmGameObject(CurrentSlashVariable);
                if (_step == Step.Antic)
                {
                    var hero = Owner.GetComponent<HeroController>();
                    var slash = Owner.transform.Find(hero.warriorState.IsInRageMode ? RageSlashPath : SlashPath);
                    if (slash)
                    {
                        current.Value = slash.gameObject;
                        var held = slash.GetComponent<HeldSlash>() ?? slash.gameObject.AddComponent<HeldSlash>();
                        held.Begin(Fsm, Tweak._style.Value == NeedleStrikeStyle.StrikeTwice, Tweak._damagePercent.Value / 100f,
                            Tweak._afterFirstSwipe.Value, Tweak._afterSecondSwipe.Value);
                    }

                    return;
                }

                var heldSlash = current.Value ? current.Value.GetComponent<HeldSlash>() : null;
                if (!heldSlash || !heldSlash.Holding)
                {
                    return;
                }

                if (_step == Step.Leap)
                {
                    heldSlash.LeapStarted();
                }
                else
                {
                    heldSlash.Release();
                }
            }
        }
    }

    /// <summary>
    /// Keeps a SwingTwice or StrikeTwice slash hitting while Hornet leaps: after the blade Animators, its damager
    /// colliders stay on. The slash swings on release and again at the end of the leap. The first swing is mirrored top
    /// to bottom (slash localScale.y negated), look and hitbox, so it swings upwards.
    /// Each swing has its own reaction. It starts with the first enemy that swing hits
    /// (DamageEnemies.DamagedEnemyGameObject), and the first swing's reaction ends with the last swing. With SwingTwice
    /// the last swing does not damage an enemy again, so there it is enough that an enemy is inside the blade
    /// (<see cref="ReactToEnemyInside"/>).
    /// - Bounce pushes Hornet away from the enemy (<see cref="StrikeBounce"/>). After that she cannot move towards it
    ///   until the last swing. She keeps the leap's upward speed.
    /// - Stop works like Wanderer's Needle Strike: she flies on at the leap's forward speed, stays at her height and
    ///   stops at once when an enemy is in front of her, see <see cref="EnemyReached"/>.
    /// - Chase moves her up to the enemy, see <see cref="Chase"/>. She stays at her height.
    /// The velocity is set in FixedUpdate and repeated in LateUpdate, because the leap's FSM actions set it in Update.
    /// A block (Tinked, ParriedEnemy) is the same for all reactions, see <see cref="Blocked"/>.
    /// For two hits, <see cref="Release"/> clears the damagers' hit memory. The damage share scales each damager's
    /// nailDamageMultiplier until the slash is turned off. If the Nail Arts FSM leaves the leap some other way (e.g.
    /// Hornet is hit), the slash is turned off.
    /// </summary>
    internal sealed class HeldSlash : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<DamageEnemies, HashSet<Collider2D>> InsideColliders =
            AccessTools.FieldRefAccess<DamageEnemies, HashSet<Collider2D>>("enteredColliders");

        /// <summary>
        /// Zone in front of Hornet's centre in which an enemy stops her. It is the outline of the trigger that stops
        /// Wanderer's Needle Strike ("Charge Slash Wanderer/Lunge Stopper").
        /// </summary>
        private static readonly Vector2 StopZoneCentre = new Vector2(1.42f, -0.19f);
        private static readonly Vector2 StopZoneSize = new Vector2(2.72f, 1.78f);

        /// <summary>
        /// Physics steps a Stop or Chase after the last swing lasts at most.
        /// </summary>
        private const int StepsAfterLastSwing = 8;

        private Fsm _fsm;
        private DamageEnemies[] _damageEnemies;
        private float[] _vanillaMultipliers;
        private Collider2D[] _damagers;
        private Animator[] _animators;
        private HeroController _hero;
        private Rigidbody2D _body;
        private bool _hitsTwice;
        private NeedleStrikeHitReaction _afterFirstSwing;
        private NeedleStrikeHitReaction _afterSecondSwing;

        /// <summary>
        /// True from release until the slash is turned off. The component stays on the slash, so hits and blocks of
        /// other styles have to be ignored.
        /// </summary>
        private bool _striking;
        private bool _mirrored;
        private bool _blocked;
        private bool _firstSwingHit;
        private bool _secondSwingHit;
        private int _stepsSinceLastSwing;
        private NeedleStrikeHitReaction? _reaction;
        private int _stepsLeft;
        private float _speed;
        private float _awayDirection;
        private Chase _chase;
        private bool _leaping;
        private bool _stopped;

        /// <summary>
        /// True from release until the swing at the end of the leap.
        /// </summary>
        internal bool Holding { get; private set; }

        private static NeedleStrikeStyleTweak Tweak => NeedleStrikeStyleTweak.Instance;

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

        /// <summary>
        /// Activates the slash on release.
        /// </summary>
        internal void Begin(Fsm fsm, bool hitsTwice, float damagePerHit, NeedleStrikeHitReaction afterFirstSwing,
            NeedleStrikeHitReaction afterSecondSwing)
        {
            Initialise();
            _fsm = fsm;
            _hitsTwice = hitsTwice;
            _afterFirstSwing = afterFirstSwing;
            _afterSecondSwing = afterSecondSwing;
            _striking = true;
            Holding = true;
            _blocked = false;
            _leaping = false;
            _firstSwingHit = false;
            _secondSwingHit = false;
            _reaction = null;
            var damageShare = hitsTwice ? damagePerHit : 1f;
            for (var i = 0; i < _damageEnemies.Length; i++)
            {
                _damageEnemies[i].nailDamageMultiplier = _vanillaMultipliers[i] * damageShare;
            }

            Mirror(true);
            gameObject.SetActive(true);
            Core.DebugLog.Tweak(Tweak, $"Needle Strike {(hitsTwice ? "StrikeTwice" : "SwingTwice")} released, {damageShare:P0} damage per hit");
        }

        private void OnDisable()
        {
            if (!_striking)
            {
                return;
            }

            _striking = false;
            Holding = false;
            _reaction = null;
            Mirror(false);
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
        /// A block bounces Hornet back like a blocked normal swing. A block before the swing at the end of the leap also
        /// cancels that swing: the slash is turned off and the Nail Arts FSM goes to "Set Finished", which gives control
        /// back (Regain Partial Control), so the player can react.
        /// </summary>
        private void Blocked()
        {
            if (!_striking || _blocked || !isActiveAndEnabled)
            {
                return;
            }

            _blocked = true;
            _reaction = null;
            StrikeBounce.Begin(_hero, _hero.cState.facingRight ? -1f : 1f);
            if (!Holding)
            {
                Core.DebugLog.Tweak(Tweak, "Needle Strike last swing blocked, Hornet bounces back");
                return;
            }

            Core.DebugLog.Tweak(Tweak, "Needle Strike blocked before the last swing, Hornet bounces back, swing cancelled");
            _fsm.SetState("Set Finished");
            gameObject.SetActive(false);
        }

        /// <param name="enemy">The enemy hit.</param>
        private void React(GameObject enemy)
        {
            if (!_striking || _blocked || !enemy)
            {
                return;
            }

            if (Holding && !_firstSwingHit)
            {
                _firstSwingHit = true;
                StartReaction(_afterFirstSwing, enemy);
            }
            else if (!Holding && !_secondSwingHit)
            {
                _secondSwingHit = true;
                StartReaction(_afterSecondSwing, enemy);
            }
        }

        /// <summary>
        /// Lets the last swing react to an enemy the first swing has already hit. The colliders inside the blade are
        /// those of the last physics step, so the first step still shows the mirrored first swing.
        /// </summary>
        private void ReactToEnemyInside()
        {
            if (_hitsTwice || _secondSwingHit || ++_stepsSinceLastSwing < 2)
            {
                return;
            }

            var enemy = _damageEnemies
                .Where(damager => damager.isActiveAndEnabled)
                .SelectMany(damager => InsideColliders(damager))
                .Where(inside => inside && inside.isActiveAndEnabled)
                .Select(inside => inside.GetComponentInParent<HealthManager>())
                .FirstOrDefault(inside => inside && !inside.GetIsDead());
            if (enemy)
            {
                React(enemy.gameObject);
            }
        }

        private void StartReaction(NeedleStrikeHitReaction reaction, GameObject enemy)
        {
            Core.DebugLog.Tweak(Tweak,
                $"Needle Strike {(Holding ? "first" : "second")} swing hits, {reaction}");
            _reaction = reaction;
            _stopped = false;
            _stepsLeft = StepsAfterLastSwing;
            _speed = _body.linearVelocity.x;
            StrikeBounce.End(_hero);
            if (reaction == NeedleStrikeHitReaction.Bounce)
            {
                _awayDirection = Mathf.Sign(_hero.transform.position.x - enemy.transform.position.x);
                StrikeBounce.Begin(_hero, _awayDirection);
            }
            else if (reaction == NeedleStrikeHitReaction.Chase)
            {
                _chase = new Chase(_hero, enemy);
            }
        }

        /// <summary>
        /// Called when the leap state has set the leap's velocity, which a hit before the leap has to change.
        /// </summary>
        internal void LeapStarted()
        {
            _leaping = true;
            switch (_reaction)
            {
                case NeedleStrikeHitReaction.Bounce:
                    KeepAway();
                    break;
                case NeedleStrikeHitReaction.Stop:
                    _speed = _stopped ? 0f : _body.linearVelocity.x;
                    StrikeBounce.SetVelocity(_body, new Vector2(_speed, 0f));
                    break;
                case NeedleStrikeHitReaction.Chase:
                    StrikeBounce.SetVelocity(_body, new Vector2(_speed, 0f));
                    break;
            }
        }

        private void KeepAway()
        {
            var velocity = _body.linearVelocity;
            if (!StrikeBounce.Continue(_hero) && velocity.x * _awayDirection < 0f)
            {
                velocity.x = 0f;
                StrikeBounce.SetVelocity(_body, velocity);
            }
        }

        private void FixedUpdate()
        {
            if (_striking && !Holding)
            {
                ReactToEnemyInside();
            }

            if (_reaction == null)
            {
                return;
            }

            if (!Holding && (--_stepsLeft < 0 || !_hero.controlReqlinquished))
            {
                _reaction = null;
                return;
            }

            var height = _body.linearVelocity.y;
            switch (_reaction)
            {
                case NeedleStrikeHitReaction.Bounce:
                    if (Holding)
                    {
                        KeepAway();
                    }

                    return;
                case NeedleStrikeHitReaction.Stop:
                    if (!_stopped && EnemyReached())
                    {
                        _stopped = true;
                        _speed = 0f;
                        Core.DebugLog.Tweak(Tweak, "Needle Strike stops in front of an enemy");
                    }

                    if (!SetsSpeed)
                    {
                        return;
                    }

                    height = height > 0f ? height / 2f : 0f;
                    break;
                case NeedleStrikeHitReaction.Chase:
                    _speed = _chase.NextSpeed(_speed, Holding ? SecondsToLastSwing() : _stepsLeft * Time.fixedDeltaTime);
                    height = height > 0f ? height / 2f : 0f;
                    break;
            }

            StrikeBounce.SetVelocity(_body, new Vector2(_speed, height));
        }

        /// <summary>
        /// True while Chase or Stop decides Hornet's forward speed. Until Stop reaches an enemy, the game slows her down
        /// by itself before the leap and after the last swing.
        /// </summary>
        private bool SetsSpeed => _reaction == NeedleStrikeHitReaction.Chase
                                  || (_reaction == NeedleStrikeHitReaction.Stop && (_stopped || (Holding && _leaping)));

        private bool EnemyReached()
        {
            var centre = StopZoneCentre;
            centre.x *= _hero.cState.facingRight ? 1f : -1f;
            return Physics2D
                .OverlapBoxAll((Vector2)_hero.transform.position + centre, StopZoneSize, 0f, 1 << (int)PhysLayers.ENEMIES)
                .Select(inside => inside.GetComponentInParent<HealthManager>())
                .Any(enemy => enemy && !enemy.GetIsDead());
        }

        private float SecondsToLastSwing()
        {
            var animator = _hero.GetComponent<tk2dSpriteAnimator>();
            return animator.CurrentClip == null
                ? 0f
                : Mathf.Max(0f, NeedleStrikeStyleTweak.StrikeFrame / animator.CurrentClip.fps - animator.ClipTimeSeconds);
        }

        private void LateUpdate()
        {
            if (Holding)
            {
                if (!NeedleStrikeStyleTweak.LeapStates.Contains(_fsm.ActiveStateName))
                {
                    gameObject.SetActive(false);
                    return;
                }

                foreach (var damager in _damagers)
                {
                    damager.enabled = true;
                }
            }

            if (_reaction == NeedleStrikeHitReaction.Bounce)
            {
                if (Holding)
                {
                    KeepAway();
                }
            }
            else if (SetsSpeed && (Holding || _hero.controlReqlinquished))
            {
                StrikeBounce.SetVelocity(_body, new Vector2(_speed, _body.linearVelocity.y));
            }
        }

        /// <summary>
        /// Swings at the usual slash moment. The first reaction ends here, the FSM brakes her from now on.
        /// </summary>
        internal void Release()
        {
            if (_reaction == NeedleStrikeHitReaction.Chase)
            {
                Core.DebugLog.Tweak(Tweak, $"Needle Strike chase: {_chase}");
            }

            Holding = false;
            _stepsSinceLastSwing = 0;
            _reaction = null;
            Mirror(false);
            if (_hitsTwice)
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
    }

    /// <summary>
    /// Moves Hornet up to the enemy she hit: min(4 units, distance to the enemy), stopping a bit in front of it. The
    /// distance follows the enemy while the hit knocks it back (Recoil.IsRecoiling) and is fixed after that, so an enemy
    /// that moves by itself can still get away.
    /// </summary>
    internal sealed class Chase
    {
        internal const float MaxDistance = 4f;

        /// <summary>
        /// Space left between Hornet's and the enemy's colliders. Her swings reach about 4 units.
        /// </summary>
        internal const float Space = 1f;

        /// <summary>
        /// The leap's forward speed.
        /// </summary>
        private const float MaxSpeed = 15f;

        /// <summary>
        /// The slash state keeps 85 % of her speed per physics step of 0.02 s, so she slides on for speed * 0.11.
        /// </summary>
        private const float SlideSeconds = 0.11f;

        private readonly HeroController _hero;
        private readonly Collider2D _heroCollider;
        private readonly Collider2D _enemy;
        private readonly Recoil _recoil;
        private readonly float _side;
        private readonly float _startX;
        private float _enemyEdge;
        private bool _fixed;

        internal Chase(HeroController hero, GameObject target)
        {
            var enemy = target.GetComponentInParent<HealthManager>();
            _hero = hero;
            _heroCollider = hero.GetComponent<Collider2D>();
            _enemy = enemy ? enemy.GetComponent<Collider2D>() : target.GetComponent<Collider2D>();
            _recoil = enemy ? enemy.GetComponent<Recoil>() : null;
            _side = hero.cState.facingRight ? 1f : -1f;
            _startX = hero.transform.position.x;
            _enemyEdge = target.transform.position.x;
            FollowKnockback();
        }

        private float Gap
        {
            get
            {
                var bounds = _heroCollider.bounds;
                return (_enemyEdge - (_side > 0f ? bounds.max.x : bounds.min.x)) * _side;
            }
        }

        private float Moved => (_hero.transform.position.x - _startX) * _side;

        /// <summary>
        /// Distance still to go.
        /// </summary>
        internal static float Remaining(float gap, float moved) => Mathf.Max(0f, Mathf.Min(gap - Space, MaxDistance - moved));

        /// <param name="speed">Current horizontal speed.</param>
        /// <param name="seconds">Time until she should arrive.</param>
        internal float NextSpeed(float speed, float seconds)
        {
            FollowKnockback();
            var wanted = Mathf.Min(MaxSpeed, Remaining(Gap, Moved) / (seconds + SlideSeconds));
            return Mathf.Lerp(speed, wanted * _side, 0.5f);
        }

        private void FollowKnockback()
        {
            if (_fixed)
            {
                return;
            }

            if (_enemy && _enemy.isActiveAndEnabled)
            {
                var bounds = _enemy.bounds;
                _enemyEdge = _side > 0f ? bounds.min.x : bounds.max.x;
            }

            _fixed = !_recoil || !_recoil.IsRecoiling;
        }

        public override string ToString() => $"moved {Moved:0.00}, {Gap:0.00} in front of the enemy";
    }

    /// <summary>
    /// Pushes Hornet back as far as the recoil of a normal swing (HeroController RECOIL_HOR_VELOCITY 3.75 for
    /// RECOIL_HOR_STEPS 8 physics steps, fewer with the Weighted Belt). It lives on the hero, because a blocked slash is
    /// turned off right away. The game's own recoil does not run while the Needle Strike has control, so the push is
    /// applied right after HeroController.FixedUpdate. LateUpdate repeats it, because the Nail Arts FSM's actions set
    /// velocity in Update. Once the player has control again, the rest of the push is done by HeroController.Recoil, so
    /// it behaves exactly like the recoil of a normal swing. Getting hit, dashing or leaving the room ends it.
    /// </summary>
    internal sealed class StrikeBounce : MonoBehaviour
    {
        private HeroController _hero;
        private Rigidbody2D _body;
        private float _direction;
        private int _stepsLeft;
        private bool _logPending;
        private float _startX;

        /// <param name="hero">Hornet.</param>
        /// <param name="direction">1 pushes her right, -1 left.</param>
        internal static void Begin(HeroController hero, float direction)
        {
            var bounce = hero.GetComponent<StrikeBounce>() ?? hero.gameObject.AddComponent<StrikeBounce>();
            bounce._hero = hero;
            bounce._body = hero.GetComponent<Rigidbody2D>();
            bounce._direction = direction;
            bounce._stepsLeft = Gameplay.WeightedAnkletTool.IsEquipped
                ? Gameplay.WeightedAnkletRecoilSteps
                : hero.RECOIL_HOR_STEPS;
            bounce._startX = hero.transform.position.x;
            bounce._logPending = true;
            bounce.Push();
        }

        /// <summary>
        /// Ends a push of the first swing, so the last swing's reaction does not have to fight it.
        /// </summary>
        internal static void End(HeroController hero)
        {
            var bounce = hero.GetComponent<StrikeBounce>();
            if (bounce)
            {
                bounce._stepsLeft = 0;
            }
        }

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

            // hero_state no_input does not mean she was hit: the Needle Strike itself puts her in it.
            var state = _hero.cState;
            if (state.recoilFrozen || state.recoiling || state.hazardDeath || state.hazardRespawning
                || state.dashing || state.transitioning || state.dead)
            {
                _stepsLeft = 0;
                return false;
            }

            var velocity = _body.linearVelocity;
            velocity.x = _direction * _hero.RECOIL_HOR_VELOCITY;
            SetVelocity(_body, velocity);
            return true;
        }

        private void Step()
        {
            if (Push())
            {
                _stepsLeft--;
                if (_stepsLeft > 0 && !_hero.controlReqlinquished)
                {
                    _hero.Recoil(_direction > 0f, _stepsLeft, _hero.RECOIL_HOR_VELOCITY);
                    _stepsLeft = 0;
                }
            }
            else if (_logPending && !_hero.cState.recoilingLeft && !_hero.cState.recoilingRight)
            {
                _logPending = false;
                Core.DebugLog.Tweak(NeedleStrikeStyleTweak.Instance,
                    $"Needle Strike bounce moved Hornet back {(_hero.transform.position.x - _startX) * _direction:0.00}");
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
