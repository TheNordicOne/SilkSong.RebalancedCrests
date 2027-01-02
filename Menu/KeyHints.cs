using System;
using System.Collections.Generic;
using GlobalEnums;
using InControl;
using UnityEngine;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Shows which buttons do what right now, with the game's own button pictures (UIButtonSkins) for whatever was used
    /// last: mouse, controller or keyboard.
    /// </summary>
    internal sealed class KeyHints : MonoBehaviour
    {
        private const float RowHeight = 40f;
        private const float KeySize = 30f;
        private const float WideKeyWidth = 52f;
        private const float KeyGap = 4f;
        private const float TextGap = 12f;
        private const float DisabledAlpha = 0.35f;

        private readonly List<Hint> _hints = new List<Hint>();
        private bool _mouseOnly;
        private Hint _open;
        private Hint _change;
        private Hint _reset;
        private Hint _back;
        private (BindingSourceType, GamepadType, bool, State) _shown;

        /// <summary>
        /// What is selected, which decides what the buttons do.
        /// </summary>
        internal struct State
        {
            /// <summary>
            /// Left and right change it.
            /// </summary>
            internal bool CanStep;

            /// <summary>
            /// The name of what confirm does, or null if the other hints already say it.
            /// </summary>
            internal string Confirm;

            internal bool IsSetting;
            internal bool CanReset;
        }

        private static UIButtonSkins Skins => UIManager.instance ? UIManager.instance.uiButtonSkins : null;

        internal static KeyHints Create(RectTransform box, bool mouseOnly)
        {
            var hints = box.gameObject.AddComponent<KeyHints>();
            hints._mouseOnly = mouseOnly;
            hints._open = hints.Add("Open");
            hints._change = hints.Add("Change");
            hints._reset = hints.Add("Reset");
            hints._back = hints.Add("Back");
            return hints;
        }

        internal void Show(State state)
        {
            var input = InputHandler.UnsafeInstance;
            if (!input || input.inputActions == null || !Skins)
            {
                return;
            }

            var mouse = _mouseOnly || Cursor.visible;
            var paused = GameManager.instance && GameManager.instance.isPaused;
            var source = mouse ? BindingSourceType.MouseBindingSource : input.lastActiveController;
            var shown = (source, input.activeGamepadType, paused, state);
            if (shown.Equals(_shown))
            {
                return;
            }

            _shown = shown;
            foreach (var hint in _hints)
            {
                hint.Clear();
            }

            if (mouse)
            {
                _change.AddMouse(true);
                _reset.AddMouse(false);
            }
            else if (source == BindingSourceType.DeviceBindingSource)
            {
                ShowKeys(state, input, action => Skins.GetControllerButtonSkinFor(action), false);
                _reset.Add(Skins.GetControllerButtonSkinFor(input.inputActions.MenuExtra).sprite);
            }
            else
            {
                ShowKeys(state, input, action => Skins.GetKeyboardSkinFor(action), paused);
                _reset.Add(Skins.squareKey, "R");
            }

            _open.Text.text = state.Confirm;
            var y = 0f;
            foreach (var hint in _hints)
            {
                var visible = hint == _reset ? state.IsSetting || mouse
                    : hint == _change ? state.CanStep || mouse
                    : !mouse && (hint == _back || state.Confirm != null);
                hint.Box.gameObject.SetActive(visible);
                if (visible)
                {
                    hint.Layout(y);
                    y += RowHeight;
                }
            }

            _reset.Group.alpha = state.CanReset ? 1f : DisabledAlpha;
            _change.Group.alpha = state.IsSetting || !mouse ? 1f : DisabledAlpha;
        }

        /// <summary>
        /// Attack also goes back in the game's menus. While the game is paused, Escape resumes it instead, so attack is
        /// shown there.
        /// </summary>
        private void ShowKeys(State state, InputHandler input, Func<PlayerAction, ButtonSkin> skin, bool escapeResumes)
        {
            var actions = input.inputActions;
            _open.Add(skin(actions.MenuSubmit));
            _change.Add(skin(actions.Left));
            _change.Add(skin(actions.Right));
            _back.Add(skin(escapeResumes ? actions.Attack : actions.MenuCancel));
        }

        private Hint Add(string text)
        {
            var box = Look.Box(text, transform, 0f, 0f, ((RectTransform)transform).sizeDelta.x, RowHeight);
            var hint = new Hint
            {
                Box = box,
                Group = box.gameObject.AddComponent<CanvasGroup>(),
                Text = Look.Box("Text", box, 0f, 0f, 10f, RowHeight).Label(text, 23, Look.Dim),
            };
            _hints.Add(hint);
            return hint;
        }

        private sealed class Hint
        {
            private readonly List<GameObject> _keys = new List<GameObject>();
            private float _width;

            internal RectTransform Box;
            internal CanvasGroup Group;
            internal Text Text;

            internal void Clear()
            {
                _keys.ForEach(Destroy);
                _keys.Clear();
                _width = 0f;
            }

            internal void Add(ButtonSkin skin)
            {
                if (skin != null)
                {
                    Add(skin.sprite, skin.symbol, skin.skinType == ButtonSkinType.WIDE);
                }
            }

            internal void Add(Sprite sprite, string symbol = null, bool wide = false)
            {
                var width = wide ? WideKeyWidth : KeySize;
                var key = Look.Box("Key", Box, _width, (RowHeight - KeySize) / 2f, width, KeySize);
                var image = key.Fill(Look.Bright, sprite);
                image.preserveAspect = !wide;
                image.enabled = sprite;
                if (!string.IsNullOrEmpty(symbol))
                {
                    Look.Box("Symbol", key, 0f, 0f, width, KeySize).Label(symbol, 17, Look.Bright, TextAnchor.MiddleCenter);
                }

                _keys.Add(key.gameObject);
                _width += width + KeyGap;
            }

            /// <summary>
            /// The game has a picture for each mouse button, each about half as wide as its square and in the middle of
            /// it. Moved together they look like a mouse.
            /// </summary>
            internal void AddMouse(bool left)
            {
                const float empty = KeySize * 0.21f;
                const float buttonWidth = KeySize * 0.55f;
                var top = (RowHeight - KeySize) / 2f;
                var leftButton = Look.Box("Left button", Box, -empty, top, KeySize, KeySize);
                leftButton.Fill(left ? Look.Bright : Look.Faint, Skins.leftMouseButton);
                var rightButton = Look.Box("Right button", Box, buttonWidth - empty, top, KeySize, KeySize);
                rightButton.Fill(left ? Look.Faint : Look.Bright, Skins.rightMouseButton);
                _keys.Add(leftButton.gameObject);
                _keys.Add(rightButton.gameObject);
                _width += 2f * buttonWidth + KeyGap;
            }

            internal void Layout(float y)
            {
                Box.anchoredPosition = new Vector2(0f, -y);
                Text.rectTransform.anchoredPosition = new Vector2(_width - KeyGap + TextGap, 0f);
            }
        }
    }
}
