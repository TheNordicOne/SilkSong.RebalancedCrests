using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The custom menu itself: the pages on the left, the settings of the open page on the right, and the text for the
    /// highlighted setting below. Used by the page under Options (<see cref="SettingsScreen"/>) and by the panel
    /// (<see cref="SettingsPanel"/>).
    /// Keyboard and controller: up and down move, left and right change a setting. Confirm goes from the list of pages to the settings, back returns.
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
        private ScrollArea _tabArea;
        private ScrollArea _pageArea;
        private Text _help;
        private KeyHints _hints;
        private KeyboardCapture _capture;
        private MenuOptions _options;
        private Tab _current;
        private GameObject _lastSelected;
        private int _framesWithoutSelection;

        /// <summary>
        /// Back was pressed in the list of pages.
        /// </summary>
        internal Action Left { get; set; }

        /// <summary>
        /// Down was pressed on the last page or the last item of a page.
        /// </summary>
        internal Selectable Below { get; set; }

        internal Selectable CurrentTab => _current.Item;

        /// <summary>
        /// True while a setting is selected, not a page.
        /// </summary>
        internal bool IsInPage => EventSystem.current && EventSystem.current.currentSelectedGameObject
            && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(_pageArea.Viewport);

        private bool IsTabSelected => _tabs.Any(tab => tab.IsHighlighted);

        internal static SettingsView Create(RectTransform box, MenuOptions options, SettingResetKey resetKey, bool mouseOnly)
        {
            var view = box.gameObject.AddComponent<SettingsView>();
            view._options = options;
            view._mouseOnly = mouseOnly;
            view._capture = box.gameObject.AddComponent<KeyboardCapture>();
            view.Build(box, resetKey);
            options.Config.SettingChanged += view.OnSettingChanged;
            return view;
        }

        /// <summary>
        /// Goes from the settings back to the list of pages.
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

            _pageArea = new ScrollArea("Settings", box, pageLeft, 0f, _pageWidth, pageHeight);

            var sections = _options.Config.Select(pair => pair.Value).GroupBy(entry => entry.Definition.Section).ToList();
            var tabsHeight = sections.Count * TabHeight;
            var tabsVisible = Mathf.Min(tabsHeight, size.y - (_mouseOnly ? 0f : HintsGap + KeyHints.Height));
            _tabArea = new ScrollArea("Pages", box, 0f, 0f, TabWidth, tabsVisible);
            var tabs = Look.Box("List", _tabArea.Viewport, 0f, 0f, TabWidth, tabsHeight);
            _tabArea.Content = tabs;
            foreach (var section in sections)
            {
                var tab = new Tab { Name = section.Key };
                BuildTab(tab, tabs, _tabs.Count * TabHeight);
                tab.Page = new SettingsPage(Look.Box(section.Key, _pageArea.Viewport, 0f, 0f, _pageWidth, pageHeight), section.ToList(),
                    _mouseOnly, _capture, resetKey);
                tab.Page.Left = SelectTab;
                tab.Page.Highlighted = ShowHelp;
                tab.Page.PastEnd = () => Select(Below);
                tab.Page.Box.gameObject.SetActive(false);
                _tabs.Add(tab);
            }

            if (!_mouseOnly)
            {
                _hints = KeyHints.Create(Look.Box("Hints", box, 16f, tabsVisible + HintsGap, TabWidth - 16f, KeyHints.Height));
            }

            Show(_tabs[0]);
        }

        private void BuildTab(Tab tab, RectTransform box, float y)
        {
            var row = Look.Box("Page " + tab.Name, box, 0f, y, TabWidth, TabHeight - 4f);
            tab.Back = row.Fill(Color.clear);
            tab.Bar = Look.Box("Bar", row, 0f, 0f, 3f, row.sizeDelta.y).Fill(Color.clear);
            tab.Icon = Look.Box("Icon", row, 14f, (row.sizeDelta.y - IconSize) / 2f, IconSize, IconSize).Fill(Color.clear);
            tab.Icon.preserveAspect = true;
            tab.Label = Look.Box("Name", row, IconSize + 26f, 0f, TabWidth - IconSize - 34f, row.sizeDelta.y)
                .Label(tab.Name, 21, Look.Dim, heading: true).FitInBox();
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
            _pageArea.Content = tab.Page.Box;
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

            FindLooks();
            _current.Page.Refresh(true);
        }

        private void Start() => FindLooks();

        /// <summary>
        /// See <see cref="MenuOptions.LookOf"/> for why this is tried again every time.
        /// </summary>
        private void FindLooks()
        {
            foreach (var tab in _tabs.Where(tab => !tab.Icon.sprite))
            {
                var look = _options.LookOf(tab.Name);
                tab.Icon.sprite = look.Icon;
                tab.Accent = look.Accent ?? Look.DefaultAccent;
                tab.Page.Accent = tab.Accent;
                tab.Page.Refresh(true);
                DrawTab(tab);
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
                _pageArea.KeepInView(inView.Value.Top, inView.Value.Bottom, 88f);
            }

            if (!_mouseOnly && !Cursor.visible)
            {
                var top = _tabs.IndexOf(_current) * TabHeight;
                _tabArea.KeepInView(top, top + TabHeight, TabHeight);
            }

            _pageArea.DrawMark();
            _tabArea.DrawMark();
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
            _options.Config.SettingChanged -= OnSettingChanged;
        }

        private sealed class Tab
        {
            internal string Name;
            internal SettingsPage Page;
            internal MenuItem Item;
            internal Image Back;
            internal Image Bar;
            internal Image Icon;
            internal Text Label;
            internal bool IsHighlighted;
            internal Color Accent = Look.DefaultAccent;
        }
    }
}
