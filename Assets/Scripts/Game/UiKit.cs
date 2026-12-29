using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Catena4.Game
{
    /// <summary>Piccoli costruttori di uGUI da codice: nessun prefab, nessuna scena da montare a mano.</summary>
    public static class UiKit
    {
        // Carta, inchiostro e due soli colori forti: indaco (ai) per il giocatore, vermiglio (shu) per l'avversario.
        // I voti usano tinte tradizionali scure, leggibili sul fondo chiaro.
        public static readonly Color Bg = Hex(0xF5F5F1);
        public static readonly Color Panel = Hex(0xFFFFFF);
        public static readonly Color Hole = Hex(0xE6E7E3);
        public static readonly Color Line = Hex(0xDADBD6);
        public static readonly Color Me = Hex(0x26437A);
        public static readonly Color Opp = Hex(0xCF4429);
        public static readonly Color Bonus = Hex(0x8F5D0B);
        public static readonly Color OnFill = Hex(0xFFFFFF);     // testo sopra un colore pieno
        public static readonly Color Fg = Hex(0x1B2130);
        public static readonly Color Muted = Hex(0x646A76);
        public static readonly Color Neutral = Hex(0x969B9D);
        public static readonly Color Violet = Hex(0x6A4A94);
        public static readonly Color Best = Hex(0x2D6A50);
        public static readonly Color Good = Hex(0x5F7D2C);
        public static readonly Color Red = Hex(0xA3213A);
        public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        static Sprite _rounded;
        static Sprite _circle;
        static Font _font, _bold;

        /// <summary>Rettangolo ad angoli tondi, 9-slice (usare Image.Type.Sliced).</summary>
        public static Sprite Rounded { get { if (_rounded == null) _rounded = MakeRounded(48, 12); return _rounded; } }
        /// <summary>Cerchio pieno.</summary>
        public static Sprite Circle { get { if (_circle == null) _circle = MakeRounded(128, 64); return _circle; } }

        /// <summary>Zen Kaku Gothic New (Resources/Fonts, licenza OFL), ridotto ai caratteri usati (Assets/Art/make_fonts.py).</summary>
        public static Font FontOf(bool bold)
        {
            if (_font == null)
            {
                _font = Resources.Load<Font>("Fonts/ZenKaku-Regular");
                _bold = Resources.Load<Font>("Fonts/ZenKaku-Bold");
            }
            return bold ? _bold : _font;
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
                                 SpriteMeshType.FullRect, Vector4Border(Mathf.Min(radius, size / 2 - 2)));   // resta un centro da stirare
        }

        static Vector4 Vector4Border(int b) { return new Vector4(b, b, b, b); }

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
            t.font = FontOf(style == FontStyle.Bold);
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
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
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            b.colors = colors;
            labelText = MakeLabel(img.transform, "Label", label, 40, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(labelText.rectTransform, 0.03f, 0f, 0.97f, 1f);
            return b;
        }

        // ---- aggiunte per le schermate: coordinate dall'alto, in unita' del canvas (colonna larga 1080) ----

        static Sprite _ring;
        /// <summary>Solo il bordo del rettangolo arrotondato (9-slice).</summary>
        public static Sprite Ring { get { if (_ring == null) _ring = MakeRing(48, 12, 2f); return _ring; } }

        static Sprite MakeRing(int size, int radius, float width)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = radius - Mathf.Sqrt(dx * dx + dy * dy);          // distanza dal bordo esterno
                    float a = Mathf.Clamp01(d + 0.5f) * Mathf.Clamp01(width - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            return ToSprite(px, size, size, radius);
        }

        public static Sprite ToSprite(Color32[] px, int w, int h, int border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                 new Vector4(border, border, border, border));
        }

        /// <summary>Posiziona con l'origine in alto a sinistra del genitore: y cresce verso il basso.</summary>
        public static T At<T>(T c, float x, float y, float w, float h) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * 0.5f, -y - h * 0.5f);
            var img = c as Image;
            if (img != null && img.sprite == Circle && img.type == Image.Type.Sliced) FitPill(img, Mathf.Min(w, h));
            return c;
        }

        public static Image Card(Transform parent, string name, Color fill, Color border)
        {
            var img = MakePanel(parent, name, fill, true);
            var ring = MakePanel(img.transform, "Border", border);
            ring.sprite = Ring; ring.type = Image.Type.Sliced;
            Place(ring.rectTransform, 0, 0, 1, 1);
            return img;
        }

        /// <summary>Pulsante principale (pieno, indaco) o secondario (bianco con filo).</summary>
        public static Button MakeAction(Transform parent, string name, string label, bool primary, UnityAction onClick, out Text labelText)
        {
            var b = MakeButton(parent, name, label, primary ? Me : Panel, primary ? OnFill : Fg, onClick, out labelText);
            if (primary) return b;
            var ring = MakePanel(b.transform, "Border", Line);
            ring.sprite = Ring; ring.type = Image.Type.Sliced; Place(ring.rectTransform, 0, 0, 1, 1);
            return b;
        }

        /// <summary>Rende toccabile un pannello intero (schede della Home).</summary>
        public static Button Tappable(Image img, UnityAction onClick)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            b.colors = colors;
            b.onClick.AddListener(onClick);
            return b;
        }

        public static Image MakeIcon(Transform parent, Sprite sprite, Color color)
        {
            var img = MakePanel(parent, "Icon", color);
            img.sprite = sprite; img.preserveAspect = true;
            return img;
        }

        public static Image MakePill(Transform parent, string name, Color color)
        {
            var img = MakePanel(parent, name, color);
            img.sprite = Circle; img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Riduce gli angoli alla meta' dell'altezza: altrimenti uGUI li schiaccia su un asse solo e la pillola diventa un'ellisse.</summary>
        public static void FitPill(Image img, float height) { img.pixelsPerUnitMultiplier = Circle.border.x * 2f / height; }

        public static Color Alpha(Color c, float a) { c.a = a; return c; }

        /// <summary>Testo su piu' righe a corpo fisso: con l'adattamento automatico Unity rimpicciolisce il giapponese invece di andare a capo.</summary>
        public static Text Paragraph(Text t) { t.resizeTextForBestFit = false; t.verticalOverflow = VerticalWrapMode.Overflow; return t; }
        public const float LineHeight = 1.45f;     // interlinea naturale di Zen Kaku

        /// <summary>Stima delle righe che un testo occupa: basta per impilare pannelli senza dipendere dal layout di uGUI.</summary>
        public static int EstimateLines(string text, int size, float width)
        {
            int lines = 0;
            foreach (var part in text.Split('\n'))
            {
                float em = 0f; foreach (char ch in part) em += ch >= 0x3000 ? 1f : 0.5f;                  // i caratteri giapponesi sono larghi il doppio
                lines += Mathf.Max(1, Mathf.CeilToInt(em * size / width));
            }
            return lines;
        }

        /// <summary>Area che scorre in verticale; ritorna il contenuto, alto `height`.</summary>
        public static RectTransform MakeScroll(Transform parent, float height)
        {
            var view = MakePanel(parent, "Scroll", Clear, false, true);
            Place(view.rectTransform, 0, 0, 1, 1);
            view.gameObject.AddComponent<RectMask2D>();
            var content = NewRect("Content", view.transform);
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, height); content.anchoredPosition = Vector2.zero;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = view.rectTransform;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return content;
        }
    }
}
