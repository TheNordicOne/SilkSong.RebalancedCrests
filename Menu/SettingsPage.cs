using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using RebalancedCrests.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The settings of one crest. A setting that belongs to another one is indented below it, with a line leading to it.
    /// It slides in when it starts to matter and out when it does nothing (<see cref="SettingLinks"/>).
    /// </summary>
    internal sealed class SettingsPage
    {
        // Everything is a multiple of 8. The space around a group is always larger than the space inside it: nothing
        // between a setting and those that belong to it, then a little to the next one, and a lot to the next move.
        private const float RowHeight = 40f;
        private const float ChoiceHeight = 48f;
        private const float SettingGap = 8f;
        private const float TitleHeight = 32f;
        private const float TitleGap = 8f;
        private const float MoveGap = 48f;
        private const float Padding = 16f;
        private const float Indent = 32f;
        private const float LinkWidth = 1.5f;
        private const float RightMargin = 24f;
        private const float ResetWidth = 80f;

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<ConfigEntryBase> _entries;
        private readonly bool _mouseOnly;
        private Row _highlighted;

        internal SettingsPage(RectTransform box, List<ConfigEntryBase> entries, bool mouseOnly, KeyCapture capture,
            SettingResetKey resetKey)
        {
            Box = box;
            _entries = entries;
            _mouseOnly = mouseOnly;
            foreach (var group in SettingTree.Build(entries))
            {
                if (group.Title != null)
                {
                    AddTitle(group.Title);
                }

                foreach (var node in group.Nodes)
                {
                    AddSetting(node, capture, resetKey);
                }
            }

            AddResetButton();
        }

        internal RectTransform Box { get; }

        internal Action Left { get; set; }

        internal Action PastEnd { get; set; }

        internal Action<ConfigEntryBase> Highlighted { get; set; }

        internal ConfigEntryBase HighlightedEntry => _highlighted?.Entry;

        internal Color Accent
        {
            set => _rows.ForEach(row =>
            {
                if (row.Control != null)
                {
                    row.Control.Accent = value;
                }
            });
        }

        internal KeyHints.State Hints => new KeyHints.State
        {
            CanStep = _highlighted?.Control?.CanStep ?? false,
            CanUse = _highlighted?.Control?.CanUse ?? false,
            Confirm = _highlighted != null && _highlighted.Control == null ? "Reset page" : null,
            CanReset = _highlighted != null && _highlighted.IsChanged,
        };

        /// <summary>
        /// The part of the page to keep in view: the highlighted row and the settings that belong to it. Null while the
        /// mouse is used, so the page does not move away under it.
        /// </summary>
        internal (float Top, float Bottom)? InView
        {
            get
            {
                if (_highlighted == null || !_highlighted.ByKeys)
                {
                    return null;
                }

                var children = _rows.Skip(_rows.IndexOf(_highlighted) + 1)
                    .TakeWhile(row => row.Entry != null && row.Depth > _highlighted.Depth).Where(row => row.IsShown);
                var last = children.LastOrDefault() ?? _highlighted;
                return (_highlighted.Y, last.Y + last.Box.sizeDelta.y);
            }
        }

        internal MenuItem First => _rows.First(row => row.Item && row.IsShown).Item;

        /// <summary>
        /// Share of the remaining way that sliding rows move this frame. The game may be paused.
        /// </summary>
        internal static float Smooth => 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);

        internal void Refresh(bool instantly)
        {
            var y = 0f;
            foreach (var row in _rows)
            {
                row.IsShown = row.Entry == null || SettingLinks.IsUsed(row.Entry);
                if (row.IsShown && y > 0f)
                {
                    y += row.GapAbove;
                }

                row.Y = y;
                if (row.IsShown)
                {
                    y += row.Box.sizeDelta.y;
                }

                row.Group.blocksRaycasts = row.IsShown;
                row.Control?.Refresh();
                DrawRow(row);
                if (instantly)
                {
                    row.Group.alpha = row.IsShown ? 1f : 0f;
                    row.Box.anchoredPosition = new Vector2(0f, -row.Y);
                }
            }

            Box.sizeDelta = new Vector2(Box.sizeDelta.x, y);
        }

        internal void Animate()
        {
            foreach (var row in _rows)
            {
                row.Group.alpha = Mathf.MoveTowards(row.Group.alpha, row.IsShown ? 1f : 0f, Time.unscaledDeltaTime * (row.IsShown ? 7f : 12f));
                row.Box.anchoredPosition = new Vector2(0f, Mathf.Lerp(row.Box.anchoredPosition.y, -row.Y, Smooth));
                if (row.Reset)
                {
                    row.Reset.SetActive(row.IsChanged && (_mouseOnly || Cursor.visible));
                }
            }
        }

        private void AddTitle(string title)
        {
            var row = AddRow("Move " + title, TitleHeight, MoveGap);
            var label = Look.Box("Title", row.Box, Padding, 0f, 10f, TitleHeight).Label(title, 20, Look.Dim, heading: true);
            var lineLeft = Padding + label.preferredWidth + Padding;
            Look.Box("Line", row.Box, lineLeft, TitleHeight / 2f, Box.sizeDelta.x - lineLeft - RightMargin, 1f).Fill(Look.Faint);
        }

        private void AddSetting(SettingTree.Node node, KeyCapture capture, SettingResetKey resetKey)
        {
            var height = node.Entry.SettingType.IsEnum ? ChoiceHeight : RowHeight;
            var isFirst = _rows.Count > 0 && _rows[_rows.Count - 1].Item == null;
            var row = AddRow(node.Entry.Definition.Key, height, node.Depth > 0 ? 0f : isFirst ? TitleGap : SettingGap);
            var controlBox = Look.Box("Control", row.Box, Box.sizeDelta.x - Control.Width - ResetWidth - RightMargin, 0f, Control.Width, height);
            row.Entry = node.Entry;
            row.Depth = node.Depth;
            row.Control = Control.Create(node.Entry, controlBox, capture);
            row.Back = row.Box.Fill(Color.clear);
            var x = Padding + node.Depth * Indent;
            if (node.Depth > 0)
            {
                Look.Box("Link", row.Box, x - 20f, 0f, LinkWidth, height / 2f).Fill(Look.Dim);
                Look.Box("Link", row.Box, x - 20f, height / 2f, 13f, LinkWidth).Fill(Look.Dim);
            }

            row.Label = Look.Box("Name", row.Box, x, 0f, 10f, height).Label(SettingText.Change(node.Entry.Definition.Key), 26, Look.Bright);
            AddItem(row);
            row.Item.Submitted = () => row.Control?.Use();
            row.Item.Clicked = () => row.Control?.RowClicked();

            AddReset(row, height);
            if (!_mouseOnly)
            {
                resetKey.Register(row.Box.gameObject, node.Entry);
            }
        }

        /// <summary>
        /// Only for the mouse. Keyboard and controller have a button for it, see <see cref="KeyHints"/>.
        /// </summary>
        private void AddReset(Row row, float height)
        {
            var box = Look.Box("Reset", row.Box, Box.sizeDelta.x - ResetWidth - RightMargin, 0f, ResetWidth, height);
            box.CatchMouse();
            var label = Look.Box("Text", box, 0f, 0f, ResetWidth, height).Label("Reset", 17, Look.Dim, TextAnchor.MiddleRight, true);
            var area = box.gameObject.AddComponent<MouseArea>();
            area.Hovered = on => label.color = on ? Look.Bright : Look.Dim;
            area.Clicked = () =>
            {
                row.Entry.BoxedValue = row.Entry.DefaultValue;
                label.color = Look.Dim;
                Sounds.Change();
            };
            row.Reset = box.gameObject;
        }

        private void AddResetButton()
        {
            var row = AddRow("Reset page", RowHeight, MoveGap);
            var button = Look.Box("Button", row.Box, 0f, 0f, 240f, RowHeight);
            row.Back = button.Fill(Color.clear);
            row.Label = Look.Box("Text", button, Padding, 0f, 240f - Padding, RowHeight).Label(ModMenuConfigFactory.ResetLabel, 26, Look.Bright);
            AddItem(row);
            row.Item.Submitted = row.Item.Clicked = () =>
            {
                SettingReset.All(_entries);
                Sounds.Submit();
            };
        }

        private Row AddRow(string name, float height, float gapAbove)
        {
            var box = Look.Box(name, Box, 0f, 0f, Box.sizeDelta.x, height);
            var row = new Row { Box = box, GapAbove = gapAbove, Group = box.gameObject.AddComponent<CanvasGroup>() };
            _rows.Add(row);
            return row;
        }

        private void AddItem(Row row)
        {
            row.Item = MenuItem.Add(row.Box, _mouseOnly);
            row.Item.Cancelled = () =>
            {
                Sounds.Cancel();
                Left?.Invoke();
            };
            row.Item.Moved = direction => Move(row, direction);
            row.Item.Highlighted = on =>
            {
                if (on)
                {
                    row.ByKeys = !_mouseOnly && !Cursor.visible || row.ByKeys;
                    _highlighted = row;
                    Highlighted?.Invoke(row.Entry);
                }
                else
                {
                    row.ByKeys = false;
                    if (_highlighted == row)
                    {
                        _highlighted = null;
                    }
                }

                DrawRow(row);
            };
        }

        private void Move(Row row, MoveDirection direction)
        {
            switch (direction)
            {
                case MoveDirection.Left:
                case MoveDirection.Right:
                    row.Control?.Step(direction == MoveDirection.Right ? 1 : -1);
                    break;
                case MoveDirection.Up:
                case MoveDirection.Down:
                    var items = _rows.Where(other => other.Item && other.IsShown).ToList();
                    var index = items.IndexOf(row) + (direction == MoveDirection.Down ? 1 : -1);
                    if (index == items.Count)
                    {
                        PastEnd?.Invoke();
                    }
                    else if (index >= 0)
                    {
                        items[index].ByKeys = true;
                        EventSystem.current.SetSelectedGameObject(items[index].Item.gameObject);
                    }

                    break;
            }
        }

        private void DrawRow(Row row)
        {
            if (!row.Item)
            {
                return;
            }

            row.Back.color = row == _highlighted ? Look.Highlight : Color.clear;
        }

        private sealed class Row
        {
            internal RectTransform Box;
            internal CanvasGroup Group;
            internal ConfigEntryBase Entry;
            internal int Depth;
            internal Control Control;
            internal MenuItem Item;
            internal Image Back;
            internal Text Label;
            internal GameObject Reset;
            internal float GapAbove;
            internal bool IsShown;
            internal bool ByKeys;
            internal float Y;

            internal bool IsChanged => Entry != null && !Equals(Entry.BoxedValue, Entry.DefaultValue);
        }
    }
}
