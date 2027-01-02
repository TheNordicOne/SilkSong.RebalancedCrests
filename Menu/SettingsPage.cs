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
        private const float RowHeight = 46f;
        private const float TitleHeight = 52f;
        private const float Indent = 34f;
        private const float LinkWidth = 1.5f;
        private const float ResetWidth = 80f;
        private const float RightMargin = 20f;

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
            }
        }

        private void AddTitle(string title)
        {
            var row = AddRow("Move " + title, TitleHeight);
            var label = Look.Box("Title", row.Box, 0f, 10f, 10f, TitleHeight - 14f).Label(title, 20, Look.Dim, heading: true);
            var textWidth = label.preferredWidth + 16f;
            Look.Box("Line", row.Box, textWidth, TitleHeight / 2f + 3f, Box.sizeDelta.x - textWidth - RightMargin, 1f).Fill(Look.Faint);
        }

        private void AddSetting(SettingTree.Node node, KeyCapture capture, SettingResetKey resetKey)
        {
            var row = AddRow(node.Entry.Definition.Key, RowHeight);
            var controlBox = Look.Box("Control", row.Box, Box.sizeDelta.x - Control.Width - ResetWidth - RightMargin, 0f, Control.Width, RowHeight);
            row.Entry = node.Entry;
            row.Depth = node.Depth;
            row.Control = Control.Create(node.Entry, controlBox, capture);
            row.Back = row.Box.Fill(Color.clear);
            var x = 14f + node.Depth * Indent;
            if (node.Depth > 0)
            {
                Look.Box("Link", row.Box, x - 20f, 0f, LinkWidth, RowHeight / 2f).Fill(Look.Dim);
                Look.Box("Link", row.Box, x - 20f, RowHeight / 2f, 13f, LinkWidth).Fill(Look.Dim);
            }

            row.Label = Look.Box("Name", row.Box, x, 0f, 10f, RowHeight).Label(SettingText.Change(node.Entry.Definition.Key), 26, Look.Bright);
            AddItem(row);
            row.Item.Submitted = () => row.Control?.Use();
            row.Item.Clicked = () => row.Control?.RowClicked();

            var reset = Look.Box("Reset", row.Box, Box.sizeDelta.x - ResetWidth - RightMargin, 0f, ResetWidth, RowHeight);
            reset.CatchMouse();
            reset.gameObject.AddComponent<MouseArea>().Clicked = () =>
            {
                node.Entry.BoxedValue = node.Entry.DefaultValue;
                Sounds.Change();
            };
            Look.Box("Text", reset, 0f, 0f, ResetWidth, RowHeight).Label("Reset", 22, Look.Accent, TextAnchor.MiddleRight);
            row.Reset = reset.gameObject;
            if (!_mouseOnly)
            {
                resetKey.Register(row.Box.gameObject, node.Entry);
            }
        }

        private void AddResetButton()
        {
            var row = AddRow("Reset page", RowHeight + 20f);
            var button = Look.Box("Button", row.Box, 0f, 20f, 240f, RowHeight);
            row.Back = button.Fill(Color.clear);
            row.Label = Look.Box("Text", button, 14f, 0f, 226f, RowHeight).Label(ModMenuConfigFactory.ResetLabel, 26, Look.Bright);
            AddItem(row);
            row.Item.Submitted = row.Item.Clicked = () =>
            {
                SettingReset.All(_entries);
                Sounds.Change();
            };
        }

        private Row AddRow(string name, float height)
        {
            var box = Look.Box(name, Box, 0f, 0f, Box.sizeDelta.x, height);
            var row = new Row { Box = box, Group = box.gameObject.AddComponent<CanvasGroup>() };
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
                    if (row.Control != null)
                    {
                        row.Control.Step(direction == MoveDirection.Right ? 1 : -1);
                    }
                    else if (direction == MoveDirection.Left)
                    {
                        Left?.Invoke();
                    }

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
                        Sounds.Select();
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
            if (row.Reset)
            {
                row.Reset.SetActive(!Equals(row.Entry.BoxedValue, row.Entry.DefaultValue));
            }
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
            internal bool IsShown;
            internal bool ByKeys;
            internal float Y;
        }
    }
}
