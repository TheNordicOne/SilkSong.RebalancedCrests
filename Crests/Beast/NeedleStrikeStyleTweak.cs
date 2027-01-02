using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using GlobalSettings;
using HarmonyLib;
using HutongGames.PlayMaker;
using RebalancedCrests.Core;
using UnityEngine;

namespace RebalancedCrests.Crests.Beast
{
    /// <summary>
    /// Complete behaviours of Beast's Needle Strike. SwingTwice styles hit each enemy once, StrikeTwice styles up to
    /// twice. The last word says what a hit does to Hornet.
    /// </summary>
    internal enum NeedleStrikeStyle
    {
        Vanilla,
        NoLeap,
        HeldBlade,
        SwingTwiceBounce,
        SwingTwiceStop,
        SwingTwiceLeap,
        StrikeTwiceBounce,
        StrikeTwiceLeap,
        StrikeTwiceLeapBounce,
    }

    /// <summary>
    /// Changes how Beast's Needle Strike plays out. In the Nail Arts FSM it runs "Warrior2 Antic" (until the
    /// "NeedleArt Dash" clip's trigger on frame 1), then "Warrior2 Leap" (sets the forward and upward leap velocity,
    /// until the trigger on frame 4), then "Warrior2 Slash" (activates the slash, until the trigger on frame 6).
    /// Vanilla hits about 0.33 s after release. The slash is "Attacks/Charge Slash Warrior" (or "... Rage" in fury).
    /// The Animators of its two blades turn their "enemy damager" colliders on for 0.133 s. Its DamageEnemies
    /// components remember whom they hit until the slash is deactivated, so each enemy is hit once per activation.
    /// Their nailDamageMultiplier is 2.5 (3 in fury), a Beast nail slash has 1.
    /// - NoLeap: an action on the antic ends it at once. One on the leap runs after its velocity is set, stops Hornet,
    ///   ends the state and jumps the clip to frame 4. tk2d fires only triggers after the frame it jumps to, so the
    ///   slash still ends on frame 6.
    /// - The other styles: an action on the antic activates the slash at once (and sets "Current Charge Slash" so the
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
        private const int StrikeFrame = 4;

        /// <summary>
        /// Nail Arts states between release and the slash. Outside them a held slash is turned off.
        /// </summary>
        internal static readonly string[] LeapStates =
            { AnticState, LeapState, "In Rage Mode?", "Set Nml", "Set Rage", SlashState };

        internal NeedleStrikeStyleTweak(ConfigFile config)
            : base(Crest.Beast)
        {
            Instance = this;
            _style = config.Bind(Crest.Name, "Needle Strike - Style", NeedleStrikeStyle.NoLeap,
                "How the Needle Strike swings, leaps and hits. "
                + "Vanilla: leap, then swing. "
                + "NoLeap: swing on release, no leap. "
                + "HeldBlade: blade held out during the leap, swing at the end. "
                + "SwingTwiceBounce: two swings, one hit, the hit pushes her back. "
                + "SwingTwiceStop: two swings, one hit, the hit stops the leap. "
                + "SwingTwiceLeap: two swings, one hit, the leap continues. "
                + "StrikeTwiceBounce: two hits, the first pushes her back. "
                + "StrikeTwiceLeap: two hits, the leap continues. "
                + "StrikeTwiceLeapBounce: two hits, the leap continues, the second pushes her back.");
            _damagePercent = config.Bind(Crest.Name, "Needle Strike - Damage per hit", 75,
                new ConfigDescription(
                    "StrikeTwice styles only. Damage of each hit in percent of a vanilla Needle Strike, "
                    + "which deals 2.5 times a normal swing.",
                    new AcceptableValueRange<int>(10, 100)));
        }

        private readonly ConfigEntry<NeedleStrikeStyle> _style;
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
                    if (Tweak._style.Value == NeedleStrikeStyle.NoLeap)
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
                        held.Begin(Fsm, Tweak._style.Value, Tweak._damagePercent.Value / 100f);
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
    /// Keeps a Needle Strike slash hitting while Hornet leaps: after the blade Animators, its damager colliders stay on.
    /// - HeldBlade freezes the blade Animators on their first frame until the swing at the end of the leap.
    /// - In the SwingTwice and StrikeTwice styles the slash swings on release and again at the end of the leap. The
    ///   first swing is mirrored top to bottom (slash localScale.y negated), look and hitbox, so it swings upwards.
    /// When a damager hits an enemy (DamageEnemies.DamagedEnemyGameObject):
    /// - Bounce styles push Hornet away from the first enemy hit (<see cref="StrikeBounce"/>). After that she cannot
    ///   move towards it until the second swing. She keeps the leap's upward speed.
    /// - The Stop style sets forward and upward speed to 0 until the second swing, so she drops where she is.
    /// - StrikeTwiceLeapBounce pushes her away from the first enemy the second swing hits.
    /// The velocity is set in FixedUpdate and LateUpdate, because the leap's FSM actions set it in Update.
    /// A block (Tinked, ParriedEnemy) is the same in all these styles, see <see cref="Blocked"/>.
    /// For two hits, <see cref="Release"/> clears the damagers' hit memory. The damage share scales each damager's
    /// nailDamageMultiplier until the slash is turned off. If the Nail Arts FSM leaves the leap some other way (e.g.
    /// Hornet is hit), the slash is turned off.
    /// </summary>
    internal sealed class HeldSlash : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<DamageEnemies, HashSet<Collider2D>> InsideColliders =
            AccessTools.FieldRefAccess<DamageEnemies, HashSet<Collider2D>>("enteredColliders");

        private Fsm _fsm;
        private DamageEnemies[] _damageEnemies;
        private float[] _vanillaMultipliers;
        private Collider2D[] _damagers;
        private Animator[] _animators;
        private HeroController _hero;
        private Rigidbody2D _body;
        private NeedleStrikeStyle _style;

        /// <summary>
        /// True from release until the slash is turned off. The component stays on the slash, so hits and blocks of
        /// other styles have to be ignored.
        /// </summary>
        private bool _striking;
        private bool _frozen;
        private bool _mirrored;
        private bool _reacted;
        private bool _bounced;
        private bool _blocked;
        private float _awayDirection;

        /// <summary>
        /// True from release until the swing at the end of the leap.
        /// </summary>
        internal bool Holding { get; private set; }

        private static NeedleStrikeStyleTweak Tweak => NeedleStrikeStyleTweak.Instance;

        private bool HitsTwice => _style == NeedleStrikeStyle.StrikeTwiceBounce
                                  || _style == NeedleStrikeStyle.StrikeTwiceLeap
                                  || _style == NeedleStrikeStyle.StrikeTwiceLeapBounce;

        private bool FirstHitBounces => _style == NeedleStrikeStyle.SwingTwiceBounce
                                        || _style == NeedleStrikeStyle.StrikeTwiceBounce;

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
        internal void Begin(Fsm fsm, NeedleStrikeStyle style, float damagePerHit)
        {
            Initialise();
            _fsm = fsm;
            _style = style;
            _striking = true;
            Holding = true;
            _reacted = false;
            _bounced = false;
            _blocked = false;
            var damageShare = HitsTwice ? damagePerHit : 1f;
            for (var i = 0; i < _damageEnemies.Length; i++)
            {
                _damageEnemies[i].nailDamageMultiplier = _vanillaMultipliers[i] * damageShare;
            }

            Mirror(style != NeedleStrikeStyle.HeldBlade);
            gameObject.SetActive(true);
            if (style == NeedleStrikeStyle.HeldBlade)
            {
                // Just activated, the Animators start their clip at 0 s. Speed 0 keeps them on the first frame.
                Freeze(true);
            }

            Core.DebugLog.Tweak(Tweak, $"Needle Strike {style} released, {damageShare:P0} damage per hit");
        }

        private void OnDisable()
        {
            if (!_striking)
            {
                return;
            }

            _striking = false;
            Holding = false;
            Mirror(false);
            Freeze(false);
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

        private void Freeze(bool frozen)
        {
            if (_frozen == frozen)
            {
                return;
            }

            _frozen = frozen;
            foreach (var animator in _animators)
            {
                animator.speed = frozen ? 0f : 1f;
            }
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
            if (!_striking || !enemy)
            {
                return;
            }

            Core.DebugLog.Tweak(Tweak, $"Needle Strike {_style} hits {(Holding ? "before" : "with")} the last swing");
            if (_bounced || _reacted || _blocked)
            {
                return;
            }

            _awayDirection = Mathf.Sign(_hero.transform.position.x - enemy.transform.position.x);
            if (FirstHitBounces || (!Holding && _style == NeedleStrikeStyle.StrikeTwiceLeapBounce))
            {
                _bounced = true;
                StrikeBounce.Begin(_hero, _awayDirection);
            }
            else if (Holding && _style == NeedleStrikeStyle.SwingTwiceStop)
            {
                _reacted = true;
                Stop();
            }
        }

        /// <summary>
        /// Called when the leap state has set the leap's velocity, which a hit during the antic has to change.
        /// </summary>
        internal void LeapStarted() => Move();

        private void Stop()
        {
            var velocity = _body.linearVelocity;
            velocity.x = 0f;
            velocity.y = Mathf.Min(velocity.y, 0f);
            StrikeBounce.SetVelocity(_body, velocity);
        }

        /// <summary>
        /// Applies the reaction to a hit to Hornet's velocity for this frame.
        /// </summary>
        private void Move()
        {
            if (_reacted)
            {
                Stop();
                return;
            }

            if (!_bounced || StrikeBounce.Continue(_hero))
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
            if (Holding)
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

            if (!NeedleStrikeStyleTweak.LeapStates.Contains(_fsm.ActiveStateName))
            {
                gameObject.SetActive(false);
                return;
            }

            foreach (var damager in _damagers)
            {
                damager.enabled = true;
            }

            Move();
        }

        /// <summary>
        /// Swings at the usual slash moment.
        /// </summary>
        internal void Release()
        {
            Holding = false;
            Mirror(false);
            Freeze(false);
            if (HitsTwice)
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
