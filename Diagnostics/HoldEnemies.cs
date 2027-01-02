using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace RebalancedCrests.Diagnostics
{
    /// <summary>
    /// Temporary test aid: holds enemies near Hornet in one state of their own AI FSM, by taking away the transitions
    /// that leave it. Hits, recoil and death run the game's own code.
    /// - Block: the state turns the enemy invincible and leaves on "BLOCKED HIT" to a state that plays the blocked hit,
    ///   which then leads straight back. The directional shield is widened to all sides.
    /// - Idle: the idle state. Enemies without one stay in the state they are in. They do not move by themselves.
    /// With both settings on, enemies that can block block and the others are idle.
    /// </summary>
    internal sealed class HoldEnemies : MonoBehaviour
    {
        private const string BlockedHitEvent = "BLOCKED HIT";
        private const float Range = 15f;
        private const float SearchInterval = 0.25f;

        /// <summary>
        /// Lets a freshly spawned enemy finish its own setup before its state is changed.
        /// </summary>
        private const float SettleSeconds = 1f;

        /// <summary>
        /// Names of the FSM that runs an enemy's behaviour.
        /// </summary>
        private static readonly string[] AiFsms = { "Control", "Behaviour", "Attack" };

        /// <summary>
        /// Block states of the game's enemies. Other states with a shield are moves like a retreat or a dive.
        /// </summary>
        private static readonly string[] BlockStates = { "Block", "Blocking", "Parry Stance", "Counter Stance", "Defend" };

        private static readonly string[] IdleStates =
            { "Idle", "Battle Idle", "Ground Idle", "Idle Fly", "Fly Idle", "New Idle", "Crawl Idle", "Start Idle" };

        private static ManualLogSource _log;
        private static ConfigEntry<bool> _block;
        private static ConfigEntry<bool> _idle;

        private readonly Dictionary<HealthManager, float> _seenSince = new Dictionary<HealthManager, float>();
        private readonly Dictionary<HealthManager, HeldEnemy> _held = new Dictionary<HealthManager, HeldEnemy>();
        private float _nextSearch;

        internal static void Init(ConfigFile config, ManualLogSource log, GameObject owner)
        {
            _log = log;
            _block = config.Bind("Debug", "Force enemies to block", false,
                "Enemies near Hornet that can block do nothing but block, from every side. For testing.");
            _idle = config.Bind("Debug", "Keep enemies idle", false,
                "Enemies near Hornet stand still and do not attack, but can be hit. "
                + "With 'Force enemies to block' also on, those that can block still block. For testing.");
            var holder = owner.AddComponent<HoldEnemies>();
            _block.SettingChanged += (_, _) => holder.Release();
            _idle.SettingChanged += (_, _) => holder.Release();
        }

        private void FixedUpdate() => Hold();

        private void LateUpdate()
        {
            if (!_block.Value && !_idle.Value)
            {
                return;
            }

            if (Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + SearchInterval;
                Search();
            }

            Hold();
        }

        private void Hold()
        {
            foreach (var pair in _held)
            {
                if (IsAlive(pair.Key))
                {
                    pair.Value.Hold(pair.Key);
                }
            }
        }

        private static bool IsAlive(HealthManager enemy) =>
            enemy && enemy.isActiveAndEnabled && enemy.hp > 0 && !enemy.GetIsDead();

        private void Release()
        {
            foreach (var pair in _held.Where(pair => pair.Key))
            {
                pair.Value.Restore(IsAlive(pair.Key));
            }

            _held.Clear();
        }

        private void Search()
        {
            foreach (var gone in _seenSince.Keys.Where(enemy => !enemy).ToList())
            {
                _seenSince.Remove(gone);
                _held.Remove(gone);
            }

            var hero = HeroController.UnsafeInstance;
            if (!hero)
            {
                return;
            }

            foreach (var enemy in HealthManager.EnumerateActiveEnemies().ToList())
            {
                if (!enemy || _held.ContainsKey(enemy))
                {
                    continue;
                }

                if (!_seenSince.TryGetValue(enemy, out var since))
                {
                    _seenSince[enemy] = Time.time;
                    continue;
                }

                var body = enemy.GetComponent<Collider2D>();
                if (Time.time - since < SettleSeconds || !IsAlive(enemy) || !body || !body.enabled
                    || Vector2.Distance(enemy.transform.position, hero.transform.position) > Range)
                {
                    continue;
                }

                var held = (_block.Value ? HeldEnemy.Blocking(enemy) : null) ?? (_idle.Value ? HeldEnemy.Idle(enemy) : null);
                if (held != null)
                {
                    _held[enemy] = held;
                    _log.LogInfo($"[Debug] {enemy.name} is held: {held}");
                }
            }
        }

        private sealed class HeldEnemy
        {
            private readonly Fsm _fsm;
            private readonly FsmState _state;
            private readonly FsmState _blockedHit;
            private readonly FsmTransition[] _stateTransitions;
            private readonly FsmTransition[] _blockedHitTransitions;
            private readonly FsmTransition[] _globalTransitions;

            /// <param name="fsm">The AI, or null for enemies that have none.</param>
            /// <param name="state">The state to hold.</param>
            /// <param name="toBlockedHit">The block state's reaction to a hit, or null when idle.</param>
            private HeldEnemy(Fsm fsm, FsmState state, FsmTransition toBlockedHit)
            {
                _fsm = fsm;
                _state = state;
                if (fsm == null)
                {
                    return;
                }

                _stateTransitions = state.Transitions;
                _globalTransitions = fsm.GlobalTransitions;
                // bosses die through this event
                fsm.GlobalTransitions = _globalTransitions.Where(transition => transition.EventName == "ZERO HP").ToArray();
                if (toBlockedHit == null)
                {
                    state.Transitions = new FsmTransition[0];
                    return;
                }

                state.Transitions = new[] { toBlockedHit };
                _blockedHit = fsm.GetState(toBlockedHit.ToState);
                _blockedHitTransitions = _blockedHit.Transitions;
                _blockedHit.Transitions = new[]
                {
                    new FsmTransition { FsmEvent = FsmEvent.Finished, ToState = state.Name, ToFsmState = state },
                };
            }

            private static IEnumerable<Fsm> Ai(HealthManager enemy) => enemy.GetComponents<PlayMakerFSM>()
                .Where(fsm => AiFsms.Contains(fsm.FsmName) && fsm.Active && fsm.Fsm.Started)
                .Select(fsm => fsm.Fsm);

            internal static HeldEnemy Blocking(HealthManager enemy)
            {
                foreach (var fsm in Ai(enemy))
                {
                    foreach (var name in BlockStates)
                    {
                        var state = fsm.GetState(name);
                        var toBlockedHit = state?.Transitions.FirstOrDefault(transition => transition.EventName == BlockedHitEvent);
                        if (toBlockedHit != null && fsm.GetState(toBlockedHit.ToState) != null
                                                 && state.Actions.Any(action => action is SetInvincible || action is DirectionalInvincibility))
                        {
                            return new HeldEnemy(fsm, state, toBlockedHit);
                        }
                    }
                }

                return null;
            }

            internal static HeldEnemy Idle(HealthManager enemy)
            {
                var fsm = Ai(enemy).FirstOrDefault();
                var state = fsm == null
                    ? null
                    : IdleStates.Select(fsm.GetState).FirstOrDefault(idle => idle != null) ?? fsm.ActiveState;
                return new HeldEnemy(fsm, state, null);
            }

            internal void Hold(HealthManager enemy)
            {
                if (_fsm != null && _fsm.ActiveState != _state && (_blockedHit == null || _fsm.ActiveState != _blockedHit))
                {
                    _fsm.SetState(_state.Name);
                    StandStill(enemy);
                }

                if (_blockedHit == null)
                {
                    StandStill(enemy);
                    return;
                }

                enemy.IsInvincible = true;
                enemy.InvincibleFromDirection = 0;
            }

            /// <summary>
            /// Flying enemies have no gravity, so they also stop vertically. The recoil of a hit moves the position and
            /// not the velocity (Recoil), so it still shows.
            /// </summary>
            private static void StandStill(HealthManager enemy)
            {
                var body = enemy.GetComponent<Rigidbody2D>();
                if (body && body.bodyType != RigidbodyType2D.Static)
                {
                    body.linearVelocity = new Vector2(0f, body.gravityScale > 0f ? body.linearVelocity.y : 0f);
                }
            }

            /// <summary>
            /// Puts the transitions back and starts the held state again, so the enemy leaves it by itself.
            /// </summary>
            internal void Restore(bool alive)
            {
                if (_fsm == null)
                {
                    return;
                }

                _state.Transitions = _stateTransitions;
                _fsm.GlobalTransitions = _globalTransitions;
                if (_blockedHit != null)
                {
                    _blockedHit.Transitions = _blockedHitTransitions;
                }

                if (alive)
                {
                    _fsm.SetState(_state.Name);
                }
            }

            public override string ToString() => _fsm == null ? "no AI, stopped" : $"{_fsm.Name}, {_state.Name}";
        }
    }
}
