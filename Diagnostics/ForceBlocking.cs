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
    /// Temporary test aid: keeps enemies that can block in the block state of their own "Control" FSM. That state turns
    /// the enemy invincible and leaves on "BLOCKED HIT" to a state that plays the blocked hit. While forced, the block
    /// state has only that transition and the blocked hit state leads straight back, so blocks run the game's own code
    /// but the enemy never attacks. The directional shield is widened to all sides.
    /// </summary>
    internal sealed class ForceBlocking : MonoBehaviour
    {
        private const string BlockedHitEvent = "BLOCKED HIT";
        private const float Range = 15f;
        private const float SearchInterval = 0.25f;

        /// <summary>
        /// Lets a freshly spawned enemy finish its own setup before its state is changed.
        /// </summary>
        private const float SettleSeconds = 1f;

        /// <summary>
        /// Block states of the game's enemies. Other states with a shield are moves like a retreat or a dive.
        /// </summary>
        private static readonly string[] BlockStates = { "Block", "Blocking", "Parry Stance", "Counter Stance", "Defend" };

        private static ManualLogSource _log;
        private static ConfigEntry<bool> _enabled;

        private readonly Dictionary<HealthManager, float> _seenSince = new Dictionary<HealthManager, float>();
        private readonly Dictionary<HealthManager, ForcedEnemy> _forced = new Dictionary<HealthManager, ForcedEnemy>();
        private float _nextSearch;

        internal static void Init(ConfigFile config, ManualLogSource log, GameObject owner)
        {
            _log = log;
            _enabled = config.Bind("Debug", "Force enemies to block", false,
                "Enemies near Hornet that can block do nothing but block, from every side. For testing.");
            owner.AddComponent<ForceBlocking>();
        }

        private void LateUpdate()
        {
            if (!_enabled.Value)
            {
                Release();
                return;
            }

            if (Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + SearchInterval;
                Search();
            }

            foreach (var pair in _forced.Where(pair => pair.Key && pair.Key.isActiveAndEnabled && !pair.Key.GetIsDead()))
            {
                pair.Value.Hold(pair.Key);
            }
        }

        private void Release()
        {
            if (_forced.Count == 0 && _seenSince.Count == 0)
            {
                return;
            }

            foreach (var pair in _forced.Where(pair => pair.Key))
            {
                pair.Value.Restore(pair.Key);
            }

            _forced.Clear();
            _seenSince.Clear();
        }

        private void Search()
        {
            foreach (var gone in _seenSince.Keys.Where(enemy => !enemy).ToList())
            {
                _seenSince.Remove(gone);
                _forced.Remove(gone);
            }

            var hero = HeroController.UnsafeInstance;
            if (!hero)
            {
                return;
            }

            foreach (var enemy in HealthManager.EnumerateActiveEnemies().ToList())
            {
                if (!enemy || _forced.ContainsKey(enemy))
                {
                    continue;
                }

                if (!_seenSince.TryGetValue(enemy, out var since))
                {
                    _seenSince[enemy] = Time.time;
                    continue;
                }

                var body = enemy.GetComponent<Collider2D>();
                if (Time.time - since < SettleSeconds || !body || !body.enabled
                    || Vector2.Distance(enemy.transform.position, hero.transform.position) > Range)
                {
                    continue;
                }

                var forced = ForcedEnemy.Find(enemy);
                if (forced != null)
                {
                    _forced[enemy] = forced;
                    _log.LogInfo($"[Debug] {enemy.name} is forced to block");
                }
            }
        }

        private sealed class ForcedEnemy
        {
            private readonly Fsm _fsm;
            private readonly FsmState _block;
            private readonly FsmState _blockedHit;
            private readonly FsmTransition[] _blockTransitions;
            private readonly FsmTransition[] _blockedHitTransitions;

            private ForcedEnemy(Fsm fsm, FsmState block, FsmTransition toBlockedHit)
            {
                _fsm = fsm;
                _block = block;
                _blockedHit = fsm.GetState(toBlockedHit.ToState);
                _blockTransitions = block.Transitions;
                _blockedHitTransitions = _blockedHit.Transitions;
                block.Transitions = new[] { toBlockedHit };
                _blockedHit.Transitions = new[]
                {
                    new FsmTransition { FsmEvent = FsmEvent.Finished, ToState = block.Name, ToFsmState = block },
                };
            }

            internal static ForcedEnemy Find(HealthManager enemy)
            {
                foreach (var component in enemy.GetComponents<PlayMakerFSM>().Where(fsm => fsm.Active && fsm.Fsm.Started))
                {
                    foreach (var name in BlockStates)
                    {
                        var block = component.Fsm.GetState(name);
                        var toBlockedHit = block?.Transitions.FirstOrDefault(transition => transition.EventName == BlockedHitEvent);
                        if (toBlockedHit != null && component.Fsm.GetState(toBlockedHit.ToState) != null
                                                 && block.Actions.Any(action => action is SetInvincible || action is DirectionalInvincibility))
                        {
                            return new ForcedEnemy(component.Fsm, block, toBlockedHit);
                        }
                    }
                }

                return null;
            }

            internal void Hold(HealthManager enemy)
            {
                if (_fsm.ActiveState != _block && _fsm.ActiveState != _blockedHit)
                {
                    _fsm.SetState(_block.Name);
                    var body = enemy.GetComponent<Rigidbody2D>();
                    if (body)
                    {
                        body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                    }
                }

                enemy.IsInvincible = true;
                enemy.InvincibleFromDirection = 0;
            }

            /// <summary>
            /// Puts the transitions back and starts the block state again, so the enemy leaves it by itself.
            /// </summary>
            internal void Restore(HealthManager enemy)
            {
                _block.Transitions = _blockTransitions;
                _blockedHit.Transitions = _blockedHitTransitions;
                if (enemy.isActiveAndEnabled && !enemy.GetIsDead())
                {
                    _fsm.SetState(_block.Name);
                }
            }
        }
    }
}
