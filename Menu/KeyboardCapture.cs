using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Takes the keyboard for a moment, either for one key or for a text. The game does not react to keys until then.
    /// Escape keeps the old value.
    /// </summary>
    internal sealed class KeyboardCapture : MonoBehaviour
    {
        private static readonly KeyCode[] Modifiers =
        {
            KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftAlt, KeyCode.RightAlt,
        };

        private Action _read;
        private Action _cancel;
        private bool _blocks;
        private int _startFrame;

        /// <summary>
        /// Hands over the next key together with held Ctrl, Shift and Alt, or null.
        /// </summary>
        internal void ListenForKey(Action<KeyboardShortcut?> done)
        {
            Begin(() =>
            {
                var key = UnityInput.Current.SupportedKeyCodes.FirstOrDefault(code => code != KeyCode.None && code < KeyCode.Mouse0
                    && !Modifiers.Contains(code) && Input.GetKeyDown(code));
                if (key != KeyCode.None)
                {
                    End();
                    done(new KeyboardShortcut(key, Modifiers.Where(Input.GetKey).ToArray()));
                }
            }, () => done(null));
        }

        /// <summary>
        /// Calls <paramref name="typed"/> after every change. Enter or a click hands over the text, Escape null.
        /// </summary>
        internal void ListenForText(string text, Action<string> typed, Action<string> done)
        {
            Begin(() =>
            {
                var before = text;
                var control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (control && Input.GetKeyDown(KeyCode.V))
                {
                    text += GUIUtility.systemCopyBuffer;
                }

                var isDone = Input.GetMouseButtonDown(0);
                foreach (var letter in Input.inputString)
                {
                    if (letter == '\b')
                    {
                        text = text.Length > 0 ? text.Substring(0, text.Length - 1) : text;
                    }
                    else if (letter == '\n' || letter == '\r')
                    {
                        isDone = true;
                    }
                    else if (!char.IsControl(letter))
                    {
                        text += letter;
                    }
                }

                if (isDone)
                {
                    End();
                    done(text);
                }
                else if (text != before)
                {
                    typed(text);
                }
            }, () => done(null));
            typed(text);
        }

        private void Begin(Action read, Action cancel)
        {
            Cancel();
            _read = read;
            _cancel = cancel;
            _startFrame = Time.frameCount;
            _blocks = true;
            GameInput.Block();
        }

        private void Update()
        {
            if (_read == null)
            {
                // Only after the last key is released, so the game does not see it as pressed
                if (_blocks && !Input.anyKey)
                {
                    Release();
                }
            }
            else if (Time.frameCount == _startFrame)
            {
                // The key that started it
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cancel();
            }
            else
            {
                _read();
            }
        }

        private void OnDisable()
        {
            Cancel();
            if (_blocks)
            {
                Release();
            }
        }

        private void Cancel()
        {
            var cancel = _cancel;
            End();
            cancel?.Invoke();
        }

        private void End()
        {
            _read = null;
            _cancel = null;
        }

        private void Release()
        {
            _blocks = false;
            GameInput.Allow();
        }
    }
}
