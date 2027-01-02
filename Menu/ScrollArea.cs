using UnityEngine;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// A window onto something taller. A line at its right edge shows which part is visible.
    /// </summary>
    internal sealed class ScrollArea
    {
        private readonly ScrollRect _scroll;
        private readonly RectTransform _mark;

        internal ScrollArea(string name, RectTransform parent, float x, float y, float width, float height)
        {
            Viewport = Look.Box(name, parent, x, y, width, height);
            Viewport.CatchMouse();
            Viewport.gameObject.AddComponent<RectMask2D>();
            _scroll = Viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.inertia = false;
            _scroll.scrollSensitivity = 50f;
            _scroll.viewport = Viewport;
            _mark = Look.Box(name + " mark", parent, x + width - 4f, y, 4f, height);
            _mark.Fill(Look.Faint);
        }

        internal RectTransform Viewport { get; }

        internal RectTransform Content
        {
            get => _scroll.content;
            set
            {
                _scroll.content = value;
                value.anchoredPosition = Vector2.zero;
            }
        }

        /// <summary>
        /// Share of the remaining way that moving things cover this frame. The game may be paused.
        /// </summary>
        internal static float Smooth => 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);

        /// <summary>
        /// Scrolls a bit closer to a position where everything from top to bottom is visible. Top wins.
        /// </summary>
        internal void KeepInView(float top, float bottom, float margin)
        {
            var height = Viewport.sizeDelta.y;
            var offset = Content.anchoredPosition.y;
            var target = Mathf.Min(Mathf.Max(offset, bottom + margin - height), top - margin);
            target = Mathf.Clamp(target, 0f, Mathf.Max(0f, Content.sizeDelta.y - height));
            Content.anchoredPosition = new Vector2(0f, Mathf.Lerp(offset, target, Smooth));
        }

        internal void DrawMark()
        {
            var visible = Viewport.sizeDelta.y;
            var all = Content.sizeDelta.y;
            _mark.gameObject.SetActive(all > visible + 1f);
            _mark.anchoredPosition = new Vector2(_mark.anchoredPosition.x,
                Viewport.anchoredPosition.y - Content.anchoredPosition.y / all * visible);
            _mark.sizeDelta = new Vector2(_mark.sizeDelta.x, visible * visible / all);
        }
    }
}
