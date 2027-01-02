using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace RebalancedCrests.Menu
{
    /// <summary>
    /// Colours, fonts and building blocks of the custom menu. The fonts are the game's own: TrajanPro-Bold for
    /// headings and Perpetua for everything else, as in its option pages. All sizes are in pixels at 1080p.
    /// </summary>
    internal static class Look
    {
        internal static readonly Color Bright = new Color(0.96f, 0.95f, 0.92f);
        internal static readonly Color Dim = new Color(0.66f, 0.66f, 0.66f);
        internal static readonly Color Faint = new Color(1f, 1f, 1f, 0.22f);
        internal static readonly Color Highlight = new Color(1f, 1f, 1f, 0.09f);
        internal static readonly Color Backdrop = new Color(0.02f, 0.025f, 0.035f, 0.93f);

        private const int CircleSize = 64;
        private const int SmallestFont = 15;

        private static Sprite _arrow;
        private static Font _heading;
        private static Font _body;
        private static Sprite _circle;
        private static Sprite _pill;

        private static Font Heading => _heading ? _heading : _heading = Find("TrajanPro-Bold");

        private static Font Body => _body ? _body : _body = Find("Perpetua");

        /// <summary>
        /// The game's colour for red tools.
        /// </summary>
        internal static Color DefaultAccent => GlobalSettings.UI.GetToolTypeColor(ToolItemType.Red);

        internal static Sprite Circle => _circle ? _circle : _circle = CreateCircle(Vector4.zero);

        /// <summary>
        /// The ornament left of the selected entry in the game's menus. It points to the left.
        /// </summary>
        internal static Sprite Arrow => _arrow ? _arrow
            : _arrow = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(sprite => sprite.name == "main_menu_pointer");

        /// <summary>
        /// A circle that stretches in the middle, for rounded bars.
        /// </summary>
        internal static Sprite Pill => _pill ? _pill : _pill = CreateCircle(Vector4.one * (CircleSize / 2f - 1f));

        /// <summary>
        /// A box anchored to the top left of its parent, with y counting downwards.
        /// </summary>
        internal static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
        {
            var box = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            box.gameObject.layer = parent.gameObject.layer;
            box.SetParent(parent, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0f, 1f);
            box.Place(x, y, width, height);
            return box;
        }

        internal static void Place(this RectTransform box, float x, float y, float width, float height)
        {
            box.anchoredPosition = new Vector2(x, -y);
            box.sizeDelta = new Vector2(width, height);
        }

        internal static Image Fill(this RectTransform box, Color color, Sprite sprite = null)
        {
            var image = box.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            if (sprite == _pill && sprite)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = CircleSize / box.sizeDelta.y;
            }

            return image;
        }

        /// <summary>
        /// Lets the mouse hit the whole box, not only the texts and images in it.
        /// </summary>
        internal static void CatchMouse(this RectTransform box)
        {
            var image = box.GetComponent<Image>();
            if (!image)
            {
                image = box.Fill(Color.clear);
            }

            image.raycastTarget = true;
        }

        internal static Text Label(this RectTransform box, string text, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft, bool heading = false)
        {
            var label = box.gameObject.AddComponent<Text>();
            label.font = heading ? Heading : Body;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        /// <summary>
        /// Long texts get smaller, and wrap if that is not enough. For texts that are not known in advance.
        /// </summary>
        internal static Text FitInBox(this Text label)
        {
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = SmallestFont;
            label.resizeTextMaxSize = label.fontSize;
            return label;
        }

        private static Font Find(string name)
        {
            var fonts = Resources.FindObjectsOfTypeAll<Font>();
            return fonts.FirstOrDefault(font => font.name == name) ?? fonts.FirstOrDefault();
        }

        private static Sprite CreateCircle(Vector4 border)
        {
            var texture = new Texture2D(CircleSize, CircleSize, TextureFormat.RGBA32, false)
            {
                name = "Custom menu circle",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
            };
            const float radius = CircleSize / 2f;
            for (var y = 0; y < CircleSize; y++)
            {
                for (var x = 0; x < CircleSize; x++)
                {
                    var distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance)));
                }
            }

            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, CircleSize, CircleSize), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
