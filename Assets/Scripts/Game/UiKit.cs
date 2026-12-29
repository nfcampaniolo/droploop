using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Catena4.Game
{
    /// <summary>Piccoli costruttori di uGUI da codice: nessun prefab, nessuna scena da montare a mano.</summary>
    public static class UiKit
    {
        public static readonly Color Bg = Hex(0x0E0F1F);
        public static readonly Color Panel = Hex(0x171935);
        public static readonly Color BoardColor = Hex(0x2B2E7A);
        public static readonly Color Hole = Hex(0x080915);
        public static readonly Color Line = Hex(0x2D3060);
        public static readonly Color Me = Hex(0x3EE6B4);
        public static readonly Color Opp = Hex(0xFF5B8D);
        public static readonly Color Bonus = Hex(0xFFC65A);
        public static readonly Color Ink = Hex(0x03231A);
        public static readonly Color Fg = Hex(0xEEF0FF);
        public static readonly Color Muted = Hex(0xA0A5D6);

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        static Sprite _rounded;
        static Sprite _circle;
        static Font _font;

        /// <summary>Rettangolo ad angoli tondi, 9-slice (usare Image.Type.Sliced).</summary>
        public static Sprite Rounded { get { if (_rounded == null) _rounded = MakeRounded(64, 22); return _rounded; } }
        /// <summary>Cerchio pieno.</summary>
        public static Sprite Circle { get { if (_circle == null) _circle = MakeRounded(128, 64); return _circle; } }

        public static Font DefaultFont
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica" }, 16);
                return _font;
            }
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                 SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Ancora il rettangolo con coordinate normalizzate (0..1) e margini a zero.</summary>
        public static void Place(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static Image MakePanel(Transform parent, string name, Color color, bool rounded = false, bool blocksTouches = false)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded) { img.sprite = Rounded; img.type = Image.Type.Sliced; }
            img.raycastTarget = blocksTouches;
            return img;
        }

        public static Text MakeLabel(Transform parent, string name, string text, int size, Color color,
                                     TextAnchor anchor, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        public static Button MakeButton(Transform parent, string name, string label, Color bg, Color fg,
                                        UnityAction onClick, out Text labelText)
        {
            var img = MakePanel(parent, name, bg, true, true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            var colors = b.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            b.colors = colors;
            labelText = MakeLabel(img.transform, "Label", label, 46, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(labelText.rectTransform, 0.03f, 0f, 0.97f, 1f);
            return b;
        }
    }
}
