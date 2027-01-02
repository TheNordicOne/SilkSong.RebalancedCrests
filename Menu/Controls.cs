using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// The part of a setting row that shows and changes the value. Controls only write the setting. They are
    /// redrawn when the setting changes, no matter where it was changed.
    /// </summary>
    internal abstract class Control
    {
        internal const float Width = 330f;
        protected const int FontSize = 26;

        protected Control(ConfigEntryBase entry)
        {
            Entry = entry;
        }

        protected ConfigEntryBase Entry { get; }

        /// <summary>
        /// The colour of the page, see <see cref="PageLook"/>.
        /// </summary>
        internal Color Accent { get; set; } = Look.DefaultAccent;

        /// <summary>
        /// Left and right do something.
        /// </summary>
        internal virtual bool CanStep => true;

        /// <summary>
        /// Confirm does something.
        /// </summary>
        internal virtual bool CanUse => true;

        internal abstract void Refresh();

        /// <summary>
        /// Left (-1) or right (1) on the keyboard or controller.
        /// </summary>
        internal virtual void Step(int direction)
        {
        }

        /// <summary>
        /// Confirm on the keyboard or controller.
        /// </summary>
        internal virtual void Use()
        {
        }

        /// <summary>
        /// A click on the row outside the control.
        /// </summary>
        internal virtual void RowClicked()
        {
        }

        /// <summary>
        /// The dots of a choice need more height than the other controls.
        /// </summary>
        internal static float HeightOf(ConfigEntryBase entry) => SettingValues.Options(entry) != null ? 48f : 40f;

        /// <summary>
        /// Every type that can be in a config file gets a control. Those without one of their own are typed.
        /// </summary>
        internal static Control Create(ConfigEntryBase entry, RectTransform box, KeyboardCapture capture)
        {
            if (entry is ConfigEntry<bool> toggle)
            {
                return new ToggleControl(toggle, box);
            }

            if (entry.SettingType == typeof(KeyboardShortcut) || entry.SettingType == typeof(KeyCode))
            {
                return new KeyControl(entry, box, capture);
            }

            var steps = SettingValues.Steps(entry);
            if (steps != null)
            {
                return new SliderControl(entry, box, steps);
            }

            var options = SettingValues.Options(entry);
            return options != null ? new ChoiceControl(entry, box, options) : (Control)new TextControl(entry, box, capture);
        }
    }

    /// <summary>
    /// A switch.
    /// </summary>
    internal sealed class ToggleControl : Control
    {
        private const float TrackWidth = 52f;
        private const float TrackHeight = 24f;
        private const float KnobSize = 16f;
        private const float Gap = (TrackHeight - KnobSize) / 2f;

        private readonly ConfigEntry<bool> _entry;
        private readonly Image _track;
        private readonly Image _knob;
        private readonly Text _label;

        internal ToggleControl(ConfigEntry<bool> entry, RectTransform box) : base(entry)
        {
            _entry = entry;
            var top = (box.sizeDelta.y - TrackHeight) / 2f;
            _track = Look.Box("Track", box, 0f, top, TrackWidth, TrackHeight).Fill(Look.Faint, Look.Pill);
            _knob = Look.Box("Knob", _track.transform, Gap, Gap, KnobSize, KnobSize).Fill(Look.Bright, Look.Circle);
            _label = Look.Box("Value", box, TrackWidth + 16f, 0f, 100f, box.sizeDelta.y).Label("", FontSize, Look.Bright);
        }

        internal override void Refresh()
        {
            var on = _entry.Value;
            _track.color = on ? Accent : Look.Faint;
            _knob.color = on ? Look.Bright : Look.Dim;
            _knob.rectTransform.anchoredPosition = new Vector2(on ? TrackWidth - KnobSize - Gap : Gap, -Gap);
            _label.text = SettingText.Display(on);
            _label.color = on ? Look.Bright : Look.Dim;
        }

        internal override void Step(int direction) => Set(direction > 0);

        internal override void Use() => Set(!_entry.Value);

        internal override void RowClicked() => Use();

        private void Set(bool on)
        {
            if (_entry.Value == on)
            {
                return;
            }

            _entry.Value = on;
            Sounds.Change();
        }
    }

    /// <summary>
    /// One of several options, with an arrow on each side and a dot per option below, unless there are too many.
    /// </summary>
    internal sealed class ChoiceControl : Control
    {
        private const float ArrowWidth = 48f;
        private const float ArrowSize = 30f;
        private const float DotSize = 6f;
        private const float DotGap = 8f;
        private const int MostDots = 12;

        private readonly Array _values;
        private readonly Text _label;
        private readonly Image[] _dots;

        internal ChoiceControl(ConfigEntryBase entry, RectTransform box, Array values) : base(entry)
        {
            _values = values;
            var height = box.sizeDelta.y;
            AddArrow(box, 0f, -1);
            AddArrow(box, Width - ArrowWidth, 1);
            _label = Look.Box("Value", box, ArrowWidth, -3f, Width - 2f * ArrowWidth, height)
                .Label("", FontSize, Look.Bright, TextAnchor.MiddleCenter).FitInBox();
            _dots = new Image[_values.Length <= MostDots ? _values.Length : 0];
            var left = (Width - _dots.Length * DotSize - (_dots.Length - 1) * DotGap) / 2f;
            for (var i = 0; i < _dots.Length; i++)
            {
                _dots[i] = Look.Box("Dot", box, left + i * (DotSize + DotGap), height - DotSize - 2f, DotSize, DotSize)
                    .Fill(Look.Faint, Look.Circle);
            }
        }

        private int Index => Array.IndexOf(_values, Entry.BoxedValue);

        internal override void Refresh()
        {
            _label.text = SettingText.Display(Entry.BoxedValue);
            for (var i = 0; i < _dots.Length; i++)
            {
                _dots[i].color = i == Index ? Accent : Look.Faint;
            }
        }

        internal override void Step(int direction)
        {
            Entry.BoxedValue = _values.GetValue((Index + direction + _values.Length) % _values.Length);
            Sounds.Change();
        }

        internal override void Use() => Step(1);

        private void AddArrow(RectTransform box, float x, int direction)
        {
            var area = Look.Box("Arrow", box, x, 0f, ArrowWidth, box.sizeDelta.y);
            area.CatchMouse();
            var picture = Look.Box("Picture", area, 0f, 0f, ArrowSize, ArrowSize);
            picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(0.5f, 0.5f);
            picture.anchoredPosition = Vector2.zero;
            picture.localScale = new Vector3(-direction, 1f, 1f);
            picture.Fill(Look.Bright, Look.Arrow).preserveAspect = true;
            area.gameObject.AddComponent<MouseArea>().Clicked = () => Step(direction);
        }
    }

    /// <summary>
    /// A number in a range. The small line on the bar marks the default.
    /// </summary>
    internal sealed class SliderControl : Control
    {
        private const float BarWidth = 230f;
        private const float BarHeight = 6f;
        private const float KnobSize = 20f;
        private const float MarkHeight = 18f;

        private readonly NumberSteps _steps;
        private readonly RectTransform _fill;
        private readonly Image _fillImage;
        private readonly RectTransform _knob;
        private readonly Text _label;

        internal SliderControl(ConfigEntryBase entry, RectTransform box, NumberSteps steps) : base(entry)
        {
            _steps = steps;
            var height = box.sizeDelta.y;
            var area = Look.Box("Slider", box, 0f, 0f, BarWidth, height);
            area.CatchMouse();
            var mouse = area.gameObject.AddComponent<MouseArea>();
            mouse.Pressed = mouse.Dragged = MoveTo;
            var top = (height - BarHeight) / 2f;
            Look.Box("Bar", area, 0f, top, BarWidth, BarHeight).Fill(Look.Faint, Look.Pill);
            _fill = Look.Box("Fill", area, 0f, top, BarHeight, BarHeight);
            _fillImage = _fill.Fill(Accent, Look.Pill);
            var mark = X(Convert.ToSingle(entry.DefaultValue));
            Look.Box("Default", area, mark - 1f, (height - MarkHeight) / 2f, 2f, MarkHeight).Fill(Look.Dim);
            _knob = Look.Box("Knob", area, 0f, (height - KnobSize) / 2f, KnobSize, KnobSize);
            _knob.Fill(Look.Bright, Look.Circle);
            _label = Look.Box("Value", box, BarWidth + 20f, 0f, Width - BarWidth - 20f, height).Label("", FontSize, Look.Bright);
        }

        private float Value => Convert.ToSingle(Entry.BoxedValue);

        internal override void Refresh()
        {
            var x = X(Value);
            _fillImage.color = Accent;
            _fill.sizeDelta = new Vector2(Mathf.Max(x, BarHeight), BarHeight);
            _knob.anchoredPosition = new Vector2(x - KnobSize / 2f, _knob.anchoredPosition.y);
            _label.text = SettingText.Display(Entry.BoxedValue);
        }

        internal override bool CanUse => false;

        internal override void Step(int direction) => Set(_steps.Next(Value, direction));

        private void MoveTo(float x) => Set(_steps.Nearest(Share(x)));

        private void Set(float value)
        {
            if (Mathf.Approximately(value, Value))
            {
                return;
            }

            SettingValues.SetNumber(Entry, value);
            Sounds.Change();
        }

        /// <summary>
        /// The knob stays inside the bar, so the range starts and ends half a knob in.
        /// </summary>
        private float X(float value) => KnobSize / 2f + _steps.Share(value) * (BarWidth - KnobSize);

        private static float Share(float x) => Mathf.Clamp01((x - KnobSize / 2f) / (BarWidth - KnobSize));
    }

    /// <summary>
    /// A field that is filled with the keyboard after a click or confirm.
    /// </summary>
    internal abstract class FieldControl : Control
    {
        private readonly float _width;

        protected FieldControl(ConfigEntryBase entry, RectTransform box, KeyboardCapture capture, float width) : base(entry)
        {
            _width = width;
            Capture = capture;
            var field = Look.Box("Field", box, 0f, 4f, _width, box.sizeDelta.y - 8f);
            field.Fill(Look.Highlight);
            field.CatchMouse();
            field.gameObject.AddComponent<MouseArea>().Clicked = Use;
            Label = Look.Box("Value", field, 8f, 0f, _width - 16f, field.sizeDelta.y)
                .Label("", FontSize, Look.Bright, TextAnchor.MiddleCenter).FitInBox();
        }

        internal override bool CanStep => false;

        protected KeyboardCapture Capture { get; }

        protected Text Label { get; }

        internal override void Refresh()
        {
            Label.text = SettingText.Display(Entry.BoxedValue);
            Label.color = Look.Bright;
        }
    }

    /// <summary>
    /// A key. Confirm or click it, then press the new key.
    /// </summary>
    internal sealed class KeyControl : FieldControl
    {
        internal KeyControl(ConfigEntryBase entry, RectTransform box, KeyboardCapture capture) : base(entry, box, capture, 220f)
        {
        }

        internal override void Use()
        {
            Label.text = "Press a key";
            Label.color = Accent;
            Capture.ListenForKey(shortcut =>
            {
                if (shortcut.HasValue)
                {
                    Entry.BoxedValue = Entry.SettingType == typeof(KeyCode) ? (object)shortcut.Value.MainKey : shortcut.Value;
                }

                Refresh();
            });
        }
    }

    /// <summary>
    /// Anything else, typed as in the config file. Confirm or click it, type, and confirm again.
    /// </summary>
    internal sealed class TextControl : FieldControl
    {
        private readonly Image _sample;

        internal TextControl(ConfigEntryBase entry, RectTransform box, KeyboardCapture capture)
            : base(entry, box, capture, entry.SettingType == typeof(Color) ? Width - 48f : Width)
        {
            if (entry.SettingType == typeof(Color))
            {
                _sample = Look.Box("Colour", box, Width - 32f, 4f, 32f, box.sizeDelta.y - 8f).Fill(Color.clear);
            }
        }

        internal override void Refresh()
        {
            base.Refresh();
            if (_sample)
            {
                _sample.color = (Color)Entry.BoxedValue;
            }
        }

        internal override void Use()
        {
            Label.color = Accent;
            Capture.ListenForText(SettingValues.ToText(Entry), text => Label.text = text + "|", text =>
            {
                if (text != null && SettingValues.TrySetText(Entry, text))
                {
                    Sounds.Change();
                }

                Refresh();
            });
        }
    }

    /// <summary>
    /// Passes mouse presses, clicks and drags on, with x counted from the left edge. Being the drag handler also keeps
    /// the page from scrolling along.
    /// </summary>
    internal sealed class MouseArea : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IPointerEnterHandler,
        IPointerExitHandler, IInitializePotentialDragHandler, IDragHandler
    {
        internal Action<bool> Hovered { get; set; }

        internal Action Clicked { get; set; }

        internal Action<float> Pressed { get; set; }

        internal Action<float> Dragged { get; set; }

        public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(true);

        public void OnPointerExit(PointerEventData eventData) => Hovered?.Invoke(false);

        public void OnPointerDown(PointerEventData eventData) => Call(Pressed, eventData);

        public void OnDrag(PointerEventData eventData) => Call(Dragged, eventData);

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Clicked?.Invoke();
            }
        }

        private void Call(Action<float> action, PointerEventData eventData)
        {
            if (action != null && eventData.button == PointerEventData.InputButton.Left
                && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position,
                    eventData.pressEventCamera, out var point))
            {
                action(point.x);
            }
        }
    }
}
