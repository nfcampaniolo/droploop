using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;
using static Catena4.Core.Loc;

namespace Catena4.Game
{
    /// <summary>Scheda sopra la schermata: si riempie dall'alto in basso, poi ShowAsync aspetta il tocco su un pulsante.</summary>
    public sealed class Sheet
    {
        const float W = 960f, Pad = 48f, Inner = W - Pad * 2f;
        readonly RectTransform _root, _content;
        readonly Image _panel, _dim;
        static readonly Color Shade = new Color(0.106f, 0.129f, 0.188f, 0.42f);
        readonly Sfx _sfx;
        float _y = Pad;
        string _result;
        System.Func<string, bool> _guard;
        float _anchor = 0.5f;
        GameObject _peekBar;

        public Sheet(Transform parent, Sfx sfx)
        {
            _sfx = sfx;
            _root = UiKit.NewRect("Sheet", parent);
            UiKit.Place(_root, 0, 0, 1, 1);
            _dim = UiKit.MakePanel(_root, "Dim", Shade, false, true);
            UiKit.Place(_dim.rectTransform, 0, 0, 1, 1);
            _dim.rectTransform.offsetMin = new Vector2(-600f, -600f);     // copre anche le zone fuori dalla safe area
            _dim.rectTransform.offsetMax = new Vector2(600f, 600f);
            _panel = UiKit.Card(_root, "Panel", UiKit.Panel, UiKit.Line);
            _panel.raycastTarget = true;
            _content = _panel.rectTransform;
        }

        public Sheet Title(string text, Color color)
        {
            UiKit.At(UiKit.MakeLabel(_content, "Title", text, 54, color, TextAnchor.MiddleLeft, FontStyle.Bold), Pad, _y, Inner, 74f);
            _y += 86f; return this;
        }

        public Sheet Text(string text) { return Text(text, UiKit.Muted, 34); }
        public Sheet Text(string text, Color color, int size)
        {
            float h = UiKit.EstimateLines(text, size, Inner) * size * UiKit.LineHeight;
            UiKit.At(UiKit.Paragraph(UiKit.MakeLabel(_content, "Text", text, size, color, TextAnchor.UpperLeft)), Pad, _y, Inner, h);
            _y += h + 16f; return this;
        }

        public Sheet Row(string label, string value, Color color, bool strong = false)
        {
            int size = strong ? 44 : 34; float h = strong ? 74f : 58f;
            UiKit.At(UiKit.MakeLabel(_content, "Label", label, size, strong ? UiKit.Fg : UiKit.Muted, TextAnchor.MiddleLeft, strong ? FontStyle.Bold : FontStyle.Normal), Pad, _y, Inner * 0.7f, h);
            UiKit.At(UiKit.MakeLabel(_content, "Value", value, size, color, TextAnchor.MiddleRight, FontStyle.Bold), Pad + Inner * 0.7f, _y, Inner * 0.3f, h);
            if (!strong) UiKit.At(UiKit.MakePanel(_content, "Line", UiKit.Line), Pad, _y + h, Inner, 2f);
            _y += h + 4f; return this;
        }

        /// <summary>Riga con un numero che scorre da `from` a `to` (rating, punti).</summary>
        public Sheet Counter(string label, int from, int to, string suffix, Color color)
        {
            Row(label, App.Num(from) + suffix, color, true);
            var value = _content.GetChild(_content.childCount - 1).GetComponent<Text>();
            Anim.Count(value, from, to, 0.9f, v => App.Num(v) + suffix);
            return this;
        }

        public Sheet Stars(int stars)
        {
            for (int i = 0; i < 3; i++)
            {
                var star = UiKit.At(UiKit.MakeIcon(_content, Icons.Star, i < stars ? UiKit.Bonus : UiKit.Line), Pad + i * 96f, _y, 84f, 84f);
                if (i < stars) Anim.Pop(star.transform, 1.35f, 0.3f + 0.15f * i);
            }
            _y += 100f; return this;
        }

        /// <summary>Uno spazio alto h da riempire a piacere (l'anteprima del negozio).</summary>
        public Sheet Space(float h, System.Action<Transform, float> fill)
        {
            var box = UiKit.At(UiKit.NewRect("Space", _content), Pad, _y, Inner, h);
            fill(box, Inner); _y += h + 24f; return this;
        }

        /// <summary>I voti della partita, in fila.</summary>
        public Sheet Moves(IList<MoveClass> moves)
        {
            const float size = 50f, step = 60f; int perRow = (int)(Inner / step);
            for (int i = 0; i < moves.Count; i++)
                UiKit.At(RatingUi.Chip(_content, moves[i], false), Pad + i % perRow * step, _y + i / perRow * step, size, size);
            _y += ((moves.Count + perRow - 1) / perRow) * step + 12f; return this;
        }

        /// <summary>Una riga da scrivere. La scheda sale nella meta' alta: sotto c'e' la tastiera.</summary>
        public Sheet Field(string name, string value, int max, out InputField field)
        {
            var box = UiKit.At(UiKit.Card(_content, name, UiKit.Bg, UiKit.Line), Pad, _y, Inner, 116f); box.raycastTarget = true;
            var t = UiKit.MakeLabel(box.transform, "Text", "", 46, UiKit.Fg, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.resizeTextForBestFit = false; t.supportRichText = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Place(t.rectTransform, 0.035f, 0f, 0.965f, 1f);
            field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = box; field.textComponent = t; field.lineType = InputField.LineType.SingleLine; field.characterLimit = max;
            field.customCaretColor = true; field.caretColor = UiKit.Me; field.caretWidth = 3; field.selectionColor = UiKit.Alpha(UiKit.Me, 0.25f);
            field.shouldHideMobileInput = true; field.text = value ?? "";
            _y += 116f + 16f; _anchor = 0.72f; return this;
        }

        /// <summary>Una riga di aiuto alta due, che puo' diventare un avviso.</summary>
        public Sheet Hint(string text, out Text label)
        {
            const int size = 32; float h = 2f * size * UiKit.LineHeight;
            label = UiKit.At(UiKit.Paragraph(UiKit.MakeLabel(_content, "Hint", text, size, UiKit.Muted, TextAnchor.UpperLeft)), Pad, _y, Inner, h);
            _y += h + 8f; return this;
        }

        /// <summary>Decide se un pulsante puo' chiudere la scheda.</summary>
        public Sheet Guard(System.Func<string, bool> ok) { _guard = ok; return this; }

        public Sheet Button(string id, string label, bool primary)
        {
            Text t;
            var b = UiKit.MakeAction(_content, id, label, primary,
                                     () => { _sfx.Tap(); if (_guard == null || _guard(id)) _result = id; }, out t);
            _y += 8f;
            UiKit.At(b, Pad, _y, Inner, primary ? 116f : 100f);
            _y += (primary ? 116f : 100f) + 8f; return this;
        }

        /// <summary>Permette di nascondere la scheda per rivedere la tavola.</summary>
        public Sheet Peek()
        {
            Text t;
            var back = UiKit.MakeAction(_root, "PeekBack", T("Back to result"), true, () => SetPeek(false), out t);
            var rt = (RectTransform)back.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.sizeDelta = new Vector2(W, 110f); rt.anchoredPosition = new Vector2(0f, 90f);
            _peekBar = back.gameObject; _peekBar.SetActive(false);
            var b = UiKit.MakeAction(_content, "Peek", T("Board"), false, () => SetPeek(true), out t);
            _y += 8f; UiKit.At(b, Pad, _y, Inner, 100f); _y += 108f;
            return this;
        }

        void SetPeek(bool on)
        {
            _panel.gameObject.SetActive(!on); _peekBar.SetActive(on);
            _dim.color = on ? UiKit.Clear : Shade;
        }

        public async Task<string> ShowAsync(CancellationToken ct)
        {
            Layout();
            try
            {
                while (_result == null) await Anim.Frame(ct);
                return _result;
            }
            finally { Close(); }
        }

        /// <summary>Come ShowAsync, ma si chiude da sola (con null) quando `until` diventa vero.</summary>
        public async Task<string> ShowUntilAsync(System.Func<bool> until, CancellationToken ct)
        {
            Layout();
            try
            {
                while (_result == null && !until()) await Anim.Frame(ct);
                return _result;
            }
            finally { Close(); }
        }

        void Layout()
        {
            _content.anchorMin = _content.anchorMax = new Vector2(0.5f, _anchor);
            _content.pivot = new Vector2(0.5f, 0.5f);
            _content.sizeDelta = new Vector2(W, _y + Pad - 16f);
            _content.anchoredPosition = Vector2.zero;
            Anim.Appear(_root, _content, 40f, 0.24f);
        }

        void Close() { if (_root != null) Object.Destroy(_root.gameObject); }
    }

    /// <summary>Nome, colore e aspetto dei voti.</summary>
    public static class RatingUi
    {
        static readonly string[] Names = { "Brilliant", "Best", "Neutral", "Inaccuracy", "Blunder" };
        public static string Name(MoveClass c) { return T(Names[(int)c]); }

        public static Color ColorOf(MoveClass c)
        {
            switch (c)
            {
                case MoveClass.Brillante: return UiKit.Violet;
                case MoveClass.Migliore: return UiKit.Best;
                case MoveClass.Buona: return UiKit.Muted;
                case MoveClass.Imprecisione: return UiKit.Bonus;
                default: return UiKit.Red;
            }
        }

        public static bool IsError(MoveClass c) { return c == MoveClass.Imprecisione || c == MoveClass.Svista; }

        /// <summary>Simbolo del voto (icona o "?!" / "??") che riempie il genitore.</summary>
        public static void Symbol(Transform parent, MoveClass c, Color color, int size)
        {
            var icon = Icons.Of(c);
            if (icon != null) { UiKit.Place(UiKit.MakeIcon(parent, icon, color).rectTransform, 0.22f, 0.22f, 0.78f, 0.78f); return; }
            var t = UiKit.MakeLabel(parent, "Symbol", c == MoveClass.Svista ? "??" : "?!", size, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(t.rectTransform, 0.08f, 0.08f, 0.92f, 0.92f);
        }

        /// <summary>Il voto come timbro (hanko): pieno se esatto, solo contorno se e' una stima.</summary>
        public static Image Chip(Transform parent, MoveClass c, bool estimated)
        {
            var col = ColorOf(c);
            var img = UiKit.MakePanel(parent, "Chip", estimated ? UiKit.Alpha(col, 0.55f) : col);
            img.sprite = estimated ? Icons.Ring : UiKit.Circle;
            Symbol(img.transform, c, estimated ? col : UiKit.OnFill, 34);
            return img;
        }
    }
}
