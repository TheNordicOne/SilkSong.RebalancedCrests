using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Waits for the next key and hands it over, together with held Ctrl, Shift and Alt. Escape keeps the old key.
    /// While waiting, the game does not react to menu keys.
    /// </summary>
    internal sealed class KeyCapture : MonoBehaviour
    {
        private static readonly KeyCode[] Modifiers =
        {
            KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftAlt, KeyCode.RightAlt,
        };

        private readonly GameInput _gameInput = new GameInput();
        private Action<KeyboardShortcut?> _done;
        private int _startFrame;

        /// <summary>
        /// The last frame in which a key was waited for. Nothing else should react to keys in it.
        /// </summary>
        internal static int LastFrame { get; private set; } = -1;

        internal void Listen(Action<KeyboardShortcut?> done)
        {
            _done?.Invoke(null);
            _done = done;
            _startFrame = Time.frameCount;
            _gameInput.Block();
        }

        private void Update()
        {
            if (_done == null)
            {
                // One frame later, so the captured key does not reach the menu
                _gameInput.Allow();
                return;
            }

            LastFrame = Time.frameCount;
            if (Time.frameCount == _startFrame)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Finish(null);
                return;
            }

            var key = UnityInput.Current.SupportedKeyCodes.FirstOrDefault(code => code != KeyCode.None && code < KeyCode.Mouse0
                && !Modifiers.Contains(code) && Input.GetKeyDown(code));
            if (key != KeyCode.None)
            {
                Finish(new KeyboardShortcut(key, Modifiers.Where(Input.GetKey).ToArray()));
            }
        }

        private void OnDisable()
        {
            if (_done != null)
            {
                Finish(null);
            }

            _gameInput.Allow();
        }

        private void Finish(KeyboardShortcut? shortcut)
        {
            var done = _done;
            _done = null;
            done(shortcut);
        }
    }
}
