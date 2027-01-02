using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The custom menu as a window over the running game, opened and closed with a key. The game goes on, and keyboard
    /// and controller still steer Hornet, so the window only uses the mouse. It can be moved by its title.
    /// While it is open, the cursor stays visible and the game's mouse input stays on. The game sets both every frame
    /// (InputHandler.Update calls SetCursorVisible), so the patch overrides it there.
    /// A click next to the window makes it see-through, a click on it brings it back.
    /// </summary>
    [HarmonyPatch]
    internal sealed class SettingsPanel : MonoBehaviour
    {
        private const float Scale = 0.8f;
        private const float Width = 1130f;
        private const float Height = 1200f;
        private const float Padding = 24f;
        private const float TitleHeight = 56f;
        private const float FadedAlpha = 0.3f;

        private static readonly List<SettingsPanel> All = new List<SettingsPanel>();

        private MenuOptions _options;
        private SettingResetKey _resetKey;
        private GameObject _canvas;
        private RectTransform _window;
        private CanvasGroup _group;
        private bool _isFaded;

        private bool IsOpen => _canvas && _canvas.activeSelf;

        internal static void Create(GameObject owner, MenuOptions options, SettingResetKey resetKey)
        {
            var panel = owner.AddComponent<SettingsPanel>();
            panel._options = options;
            panel._resetKey = resetKey;
            All.Add(panel);
        }

        private void Update()
        {
            if (!_options.Enabled.Value)
            {
                SetOpen(false);
            }
            else if (KeyPressed())
            {
                SetOpen(!IsOpen);
            }

            if (IsOpen)
            {
                Fade();
            }
        }

        private void Fade()
        {
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
            {
                _isFaded = !RectTransformUtility.RectangleContainsScreenPoint(_window, Input.mousePosition);
            }

            // The click that brings the window back does not also change a setting, so it has to be released first
            if (_isFaded)
            {
                _group.blocksRaycasts = false;
            }
            else if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButtonUp(0) && !Input.GetMouseButtonUp(1))
            {
                _group.blocksRaycasts = true;
            }

            _group.alpha = Mathf.MoveTowards(_group.alpha, _isFaded ? FadedAlpha : 1f, Time.unscaledDeltaTime * 5f);
        }

        private void LateUpdate()
        {
            // The game selects what the mouse hovers over. See MenuItem for why nothing here may stay selected.
            var selected = IsOpen && EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (selected && selected.transform.IsChildOf(_canvas.transform))
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        /// <summary>
        /// KeyboardShortcut.IsDown is false while any other key is held, e.g. while running.
        /// </summary>
        private bool KeyPressed()
        {
            var key = _options.PanelKey.Value;
            if (key.MainKey == KeyCode.None || GameInput.IsBlocked || !Input.GetKeyDown(key.MainKey))
            {
                return false;
            }

            foreach (var modifier in key.Modifiers)
            {
                if (!Input.GetKey(modifier))
                {
                    return false;
                }
            }

            return true;
        }

        private void SetOpen(bool open)
        {
            if (open == IsOpen)
            {
                return;
            }

            if (!_canvas)
            {
                Build();
            }

            _isFaded = false;
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _canvas.SetActive(open);
        }

        private void Build()
        {
            _canvas = new GameObject(_options.Title + " panel", typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            DontDestroyOnLoad(_canvas);
            var canvas = _canvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = _canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            _canvas.AddComponent<GraphicRaycaster>();

            var window = Look.Box("Window", _canvas.transform, 0f, 0f, Width, Height);
            window.anchorMin = window.anchorMax = window.pivot = Vector2.one;
            window.anchoredPosition = new Vector2(-32f, -60f);
            window.localScale = Vector3.one * Scale;
            window.Fill(Look.Backdrop);
            window.CatchMouse();
            _window = window;
            _group = window.gameObject.AddComponent<CanvasGroup>();
            var title = Look.Box("Title", window, 0f, 0f, Width, TitleHeight);
            title.CatchMouse();
            title.gameObject.AddComponent<DragHandle>().Window = window;
            Look.Box("Text", title, Padding, 4f, Width, TitleHeight).Label(_options.Title, 26, Look.Bright, heading: true);
            Look.Box("Line", window, Padding, TitleHeight + 4f, Width - 2f * Padding, 1f).Fill(Look.Faint);
            var close = Look.Box("Close", window, Width - 100f - Padding, 4f, 100f, TitleHeight);
            close.CatchMouse();
            close.gameObject.AddComponent<MouseArea>().Clicked = () => SetOpen(false);
            Look.Box("Text", close, 0f, 0f, 100f, TitleHeight).Label("Close", 24, Look.Dim, TextAnchor.MiddleRight);

            var top = TitleHeight + 20f;
            SettingsView.Create(Look.Box("Settings", window, Padding, top, Width - 2f * Padding, Height - top - 8f), _options, _resetKey, true);
        }

        [HarmonyPatch(typeof(InputHandler), "SetCursorVisible")]
        [HarmonyPrefix]
        private static void KeepCursor(ref bool value)
        {
            if (!All.Any(panel => panel && panel.IsOpen))
            {
                return;
            }

            value = true;
            if (UIManager.instance && UIManager.instance.inputModule)
            {
                UIManager.instance.inputModule.allowMouseInput = true;
            }
        }

        private sealed class DragHandle : MonoBehaviour, IDragHandler
        {
            internal RectTransform Window { get; set; }

            public void OnDrag(PointerEventData eventData)
            {
                // The canvas is scaled with the screen, the window is scaled once more. Its title stays on the screen.
                var canvas = (RectTransform)Window.parent;
                var position = Window.anchoredPosition + eventData.delta / canvas.lossyScale.x;
                position.x = Mathf.Clamp(position.x, 0.25f * Width - canvas.rect.width, Width * Scale - 0.25f * Width);
                position.y = Mathf.Clamp(position.y, TitleHeight - canvas.rect.height, 0f);
                Window.anchoredPosition = position;
            }
        }
    }
}
