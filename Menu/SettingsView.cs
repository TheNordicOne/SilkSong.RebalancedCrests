using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using RebalancedCrests.Core;
using RebalancedCrests.Crests;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The custom menu itself: the crests on the left, the settings of the chosen crest on the right, and the text for
    /// the highlighted setting below. Used by the page under Options (<see cref="SettingsScreen"/>) and by the panel
    /// (<see cref="SettingsPanel"/>).
    /// Keyboard and controller: up and down move, left and right change a setting. Confirm goes from a crest to its settings, back returns.
    /// </summary>
    internal sealed class SettingsView : MonoBehaviour
    {
        private const float TabWidth = 220f;
        private const float TabHeight = 52f;
        private const float IconSize = 40f;
        private const float Gap = 32f;
        private const float HintsGap = 24f;
        private const float HelpHeight = 138f;

        private readonly List<Tab> _tabs = new List<Tab>();
        private bool _mouseOnly;
        private float _pageWidth;
        private RectTransform _viewport;
        private ScrollRect _scroll;
        private RectTransform _scrollMark;
        private Text _help;
        private KeyHints _hints;
        private KeyCapture _capture;
        private ConfigFile _config;
        private Tab _current;
        private GameObject _lastSelected;
        private int _framesWithoutSelection;

        /// <summary>
        /// Back was pressed on a crest.
        /// </summary>
        internal Action Left { get; set; }

        /// <summary>
        /// Down was pressed on the last crest or the last item of a page.
        /// </summary>
        internal Selectable Below { get; set; }

        internal Selectable CurrentTab => _current.Item;

        /// <summary>
        /// True while a setting is selected, not a crest.
        /// </summary>
        internal bool IsInPage => EventSystem.current && EventSystem.current.currentSelectedGameObject
            && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(_viewport);

        private bool IsTabSelected => _tabs.Any(tab => tab.IsHighlighted);

        internal static SettingsView Create(RectTransform box, ConfigFile config, SettingResetKey resetKey, bool mouseOnly)
        {
            var view = box.gameObject.AddComponent<SettingsView>();
            view._config = config;
            view._mouseOnly = mouseOnly;
            view._capture = box.gameObject.AddComponent<KeyCapture>();
            view.Build(box, resetKey);
            config.SettingChanged += view.OnSettingChanged;
            return view;
        }

        /// <summary>
        /// Goes from the settings back to the crests.
        /// </summary>
        internal void SelectTab() => Select(_current.Item);

        private void Build(RectTransform box, SettingResetKey resetKey)
        {
            var size = box.sizeDelta;
            var pageLeft = TabWidth + Gap;
            _pageWidth = size.x - pageLeft;
            var pageHeight = size.y - HelpHeight;
            Look.Box("Line", box, TabWidth + Gap / 2f, 0f, 1f, size.y).Fill(Look.Faint);
            Look.Box("Line", box, pageLeft, pageHeight + 10f, _pageWidth, 1f).Fill(Look.Faint);
            var help = Look.Box("Help", box, pageLeft + 16f, pageHeight + 24f, _pageWidth - 40f, HelpHeight - 24f);
            _help = help.Label("", 23, Look.Bright, TextAnchor.UpperLeft);
            _help.horizontalOverflow = HorizontalWrapMode.Wrap;
            _help.resizeTextForBestFit = true;
            _help.resizeTextMinSize = 17;
            _help.resizeTextMaxSize = 23;
            _help.verticalOverflow = VerticalWrapMode.Truncate;

            _viewport = Look.Box("Viewport", box, pageLeft, 0f, _pageWidth, pageHeight);
            _viewport.CatchMouse();
            _viewport.gameObject.AddComponent<RectMask2D>();
            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = false;
            _scroll.scrollSensitivity = 50f;
            _scroll.viewport = _viewport;

            _scrollMark = Look.Box("Scroll mark", box, size.x - 4f, 0f, 4f, pageHeight);
            _scrollMark.Fill(Look.Faint);

            var sections = _config.Select(pair => pair.Value).GroupBy(entry => entry.Definition.Section).ToList();
            foreach (var section in sections)
            {
                var tab = new Tab { Name = section.Key, Crest = Crest.All.FirstOrDefault(crest => crest.Name == section.Key) };
                BuildTab(tab, box, _tabs.Count * TabHeight);
                tab.Page = new SettingsPage(Look.Box(section.Key, _viewport, 0f, 0f, _pageWidth, pageHeight), section.ToList(),
                    _mouseOnly, _capture, resetKey);
                tab.Page.Left = SelectTab;
                tab.Page.Highlighted = ShowHelp;
                tab.Page.PastEnd = () => Select(Below);
                tab.Page.Box.gameObject.SetActive(false);
                _tabs.Add(tab);
            }

            var hintsTop = _tabs.Count * TabHeight + HintsGap;
            if (!_mouseOnly)
            {
                _hints = KeyHints.Create(Look.Box("Hints", box, 16f, hintsTop, TabWidth - 16f, size.y - hintsTop));
            }

            Show(_tabs[0]);
        }

        private void BuildTab(Tab tab, RectTransform box, float y)
        {
            var row = Look.Box("Crest " + tab.Name, box, 0f, y, TabWidth, TabHeight - 4f);
            tab.Back = row.Fill(Color.clear);
            tab.Bar = Look.Box("Bar", row, 0f, 0f, 3f, row.sizeDelta.y).Fill(Color.clear);
            tab.Icon = Look.Box("Icon", row, 14f, (row.sizeDelta.y - IconSize) / 2f, IconSize, IconSize).Fill(Color.clear);
            tab.Icon.preserveAspect = true;
            tab.Label = Look.Box("Name", row, IconSize + 26f, 0f, TabWidth - IconSize - 26f, row.sizeDelta.y)
                .Label(tab.Name, 21, Look.Dim, heading: true);
            tab.Item = MenuItem.Add(row, _mouseOnly);
            tab.Item.Highlighted = on =>
            {
                tab.IsHighlighted = on;
                DrawTab(tab);
                if (on)
                {
                    ShowHelp(null);
                }
            };
            tab.Item.Moved = direction => MoveFromTab(tab, direction);
            tab.Item.Submitted = () =>
            {
                Sounds.Submit();
                EnterPage(tab);
            };
            tab.Item.Cancelled = () => Left?.Invoke();
            tab.Item.Clicked = () =>
            {
                Show(tab);
                Sounds.Submit();
            };
        }

        private void MoveFromTab(Tab tab, MoveDirection direction)
        {
            switch (direction)
            {
                case MoveDirection.Up:
                case MoveDirection.Down:
                    var index = _tabs.IndexOf(tab) + (direction == MoveDirection.Down ? 1 : -1);
                    if (index == _tabs.Count)
                    {
                        Select(Below);
                    }
                    else if (index >= 0)
                    {
                        Show(_tabs[index]);
                        Select(_tabs[index].Item);
                    }

                    break;
            }
        }

        private void EnterPage(Tab tab)
        {
            Show(tab);
            Select(tab.Page.First);
        }

        private void Show(Tab tab)
        {
            if (_current == tab)
            {
                return;
            }

            var previous = _current;
            _current = tab;
            if (previous != null)
            {
                previous.Page.Box.gameObject.SetActive(false);
                DrawTab(previous);
            }

            tab.Page.Box.gameObject.SetActive(true);
            tab.Page.Refresh(true);
            _scroll.content = tab.Page.Box;
            tab.Page.Box.anchoredPosition = Vector2.zero;
            DrawTab(tab);
            ShowHelp(null);
        }

        private void DrawTab(Tab tab)
        {
            var open = tab == _current;
            tab.Back.color = tab.IsHighlighted ? Look.Highlight : Color.clear;
            tab.Bar.color = open ? tab.Accent : Color.clear;
            tab.Label.color = open || tab.IsHighlighted ? Look.Bright : Look.Dim;
            if (tab.Icon.sprite)
            {
                tab.Icon.color = tab.Label.color;
            }
        }

        private void ShowHelp(ConfigEntryBase entry)
        {
            _help.text = entry == null ? "" : SettingHelp.For(entry);
        }

        private static void Select(Selectable item)
        {
            if (!item || !EventSystem.current)
            {
                return;
            }

            EventSystem.current.SetSelectedGameObject(item.gameObject);
        }

        private void OnEnable()
        {
            if (_current == null)
            {
                return;
            }

            FindCrests();
            _current.Page.Refresh(true);
        }

        private void Start() => FindCrests();

        /// <summary>
        /// The game only has its crests loaded once the tool menu exists, so this is tried again every time.
        /// </summary>
        private void FindCrests()
        {
            foreach (var tab in _tabs.Where(tab => tab.Crest != null && !tab.Icon.sprite))
            {
                var crest = ToolItemManager.GetCrestByName(tab.Crest.Id);
                if (crest)
                {
                    tab.Icon.sprite = crest.CrestSilhouette ? crest.CrestSilhouette : crest.CrestSprite;
                    tab.Accent = CrestColor.Of(tab.Crest);
                    tab.Page.Accent = tab.Accent;
                    tab.Page.Refresh(true);
                    DrawTab(tab);
                }
            }
        }

        private void LateUpdate()
        {
            if (!_mouseOnly)
            {
                KeepSelection();
                _hints.Show(IsTabSelected ? new KeyHints.State { Confirm = "Open" } : _current.Page.Hints);
            }

            _current.Page.Animate();
            var inView = _current.Page.InView;
            if (inView.HasValue)
            {
                ScrollTo(inView.Value.Top, inView.Value.Bottom);
            }

            DrawScrollMark();
        }

        /// <summary>
        /// The game deselects everything when the mouse moves to an empty spot, and then no key does anything. Its own
        /// buttons select themselves again one frame later (MenuSelectable.ValidateDeselect), so they get to go first.
        /// </summary>
        private void KeepSelection()
        {
            var events = EventSystem.current;
            if (!events || !events.sendNavigationEvents)
            {
                return;
            }

            var selected = events.currentSelectedGameObject;
            if (selected)
            {
                _framesWithoutSelection = 0;
                _lastSelected = selected.transform.IsChildOf(transform) ? selected : null;
            }
            else if (++_framesWithoutSelection > 2)
            {
                var isUsable = _lastSelected && _lastSelected.activeInHierarchy;
                events.SetSelectedGameObject(isUsable ? _lastSelected : _current.Item.gameObject);
            }
        }

        /// <summary>
        /// Shows which part of the page is visible. Hidden if all of it is.
        /// </summary>
        private void DrawScrollMark()
        {
            var visible = _viewport.sizeDelta.y;
            var all = _current.Page.Box.sizeDelta.y;
            _scrollMark.gameObject.SetActive(all > visible + 1f);
            _scrollMark.Place(_scrollMark.anchoredPosition.x, _current.Page.Box.anchoredPosition.y / all * visible,
                _scrollMark.sizeDelta.x, visible * visible / all);
        }

        private void ScrollTo(float top, float bottom)
        {
            const float margin = 88f;
            var page = _current.Page.Box;
            var height = _viewport.sizeDelta.y;
            var offset = page.anchoredPosition.y;
            var target = Mathf.Min(Mathf.Max(offset, bottom + margin - height), top - margin);
            target = Mathf.Clamp(target, 0f, Mathf.Max(0f, page.sizeDelta.y - height));
            page.anchoredPosition = new Vector2(0f, Mathf.Lerp(offset, target, SettingsPage.Smooth));
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs args)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            _current.Page.Refresh(false);
            if (_current.Page.HighlightedEntry != null)
            {
                ShowHelp(_current.Page.HighlightedEntry);
            }
        }

        private void OnDestroy()
        {
            _config.SettingChanged -= OnSettingChanged;
        }

        private sealed class Tab
        {
            internal string Name;
            internal Crest Crest;
            internal SettingsPage Page;
            internal MenuItem Item;
            internal Image Back;
            internal Image Bar;
            internal Image Icon;
            internal Text Label;
            internal bool IsHighlighted;
            internal Color Accent = CrestColor.Default;
        }
    }
}
