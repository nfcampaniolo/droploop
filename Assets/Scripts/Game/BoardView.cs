using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// La tavola 7x6. Non conosce le regole: disegna uno State e anima i passi che il MatchEngine riferisce.
    /// Righe "dal muro" come in State: con G = 1 la riga 0 sta in alto e le pedine salgono.
    /// </summary>
    public sealed class BoardView
    {
        public const float Cell = 140f, Width = Cell * 7f, Height = Cell * 6f;
        public event Action<int> ColumnClicked;
        public readonly RectTransform Root;

        readonly RectTransform _clip, _under, _discs, _over;
        readonly Image _face;
        readonly Image[] _hints = new Image[7];
        readonly Button[] _buttons = new Button[7];
        readonly List<Image>[] _cols = new List<Image>[7];
        readonly List<GameObject> _marks = new List<GameObject>();
        readonly RectTransform _arrowUp;
        GameObject _last;
        Skin _skin;
        string _faceKey;
        int _g, _intruder = -1;

        public BoardView(Transform parent)
        {
            Root = UiKit.NewRect("Board", parent);
            _clip = UiKit.NewRect("Clip", Root);
            UiKit.Place(_clip, 0, 0, 1, 1);
            _clip.gameObject.AddComponent<RectMask2D>();
            _under = Layer("Hints"); _discs = Layer("Discs");
            var back = UiKit.MakePanel(_under, "Back", UiKit.Hole, true);
            UiKit.Place(back.rectTransform, 0.005f, 0.005f, 0.995f, 0.995f);
            _face = UiKit.MakePanel(_clip, "Face", Color.white);
            UiKit.Place(_face.rectTransform, 0, 0, 1, 1);
            _over = Layer("Over");
            for (int c = 0; c < 7; c++)
            {
                _cols[c] = new List<Image>();
                _hints[c] = UiKit.MakePanel(_over, "Hint" + c, UiKit.Clear, true);
                PutColumn(_hints[c].rectTransform, c);
                int col = c;
                var area = UiKit.MakePanel(_over, "Column" + c, UiKit.Clear, false, true);
                PutColumn(area.rectTransform, c);
                var b = area.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { if (ColumnClicked != null) ColumnClicked(col); });
                _buttons[c] = b;
            }
            var tag = UiKit.MakePill(Root, "GravityUp", UiKit.Bonus);
            _arrowUp = tag.rectTransform; UiKit.FitPill(tag, 40f);
            _arrowUp.anchorMin = _arrowUp.anchorMax = new Vector2(1f, 1f);
            _arrowUp.sizeDelta = new Vector2(250f, 40f); _arrowUp.anchoredPosition = new Vector2(-130f, 26f);
            var t = UiKit.MakeLabel(tag.transform, "Text", "Gravità verso l'alto", 24, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(t.rectTransform, 0.03f, 0f, 0.97f, 1f);
        }

        RectTransform Layer(string name) { var r = UiKit.NewRect(name, _clip); UiKit.Place(r, 0, 0, 1, 1); return r; }

        static void Put(RectTransform rt, Vector2 pos, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(w, h);
        }
        static void PutColumn(RectTransform rt, int c) { Put(rt, new Vector2(Cell * (c + 0.5f), Height * 0.5f), Cell, Height); }

        static Vector2 Center(int col, int row, int g)
        {
            int r = g == 0 ? row : 5 - row;
            return new Vector2(Cell * (col + 0.5f), Cell * (r + 0.5f));
        }

        // ---- stato ----

        public void SetState(State s, Skin skin)
        {
            ClearMarks();
            _skin = skin;
            for (int c = 0; c < 7; c++)
            {
                foreach (var d in _cols[c]) UnityEngine.Object.Destroy(d.gameObject);
                _cols[c].Clear();
            }
            _last = null;
            string key = skin.BoardTop.ToString() + skin.BoardBottom;
            if (_faceKey != key) { _faceKey = key; _face.sprite = MakeFace(skin.BoardTop, skin.BoardBottom); }
            SetGravity(s.G);
            for (int c = 0; c < 7; c++) for (int r = 0; r < s.H[c]; r++) AddDisc(c, r, s.Get(c, r));
        }

        void SetGravity(int g) { _g = g; _arrowUp.gameObject.SetActive(g == 1); }

        public void SetInteractable(State s, bool on)
        {
            for (int c = 0; c < 7; c++) _buttons[c].interactable = on && s.H[c] < 6;
        }

        Image AddDisc(int col, int row, int piece)
        {
            var img = UiKit.MakePanel(_discs, "Disc", piece == Piece.Hum ? _skin.Me : piece == Piece.Ai ? _skin.Opp : _skin.Neutral);
            img.sprite = _skin.Disc;
            Put(img.rectTransform, Center(col, row, _g), Cell * 0.92f, Cell * 0.92f);
            if (piece == Piece.Neu)
            {
                var mark = UiKit.MakeIcon(img.transform, Icons.Diamond, UiKit.Hex(0x2B3248));
                UiKit.Place(mark.rectTransform, 0.3f, 0.3f, 0.7f, 0.7f);
            }
            _cols[col].Add(img);
            return img;
        }

        // ---- animazioni ----

        /// <summary>
        /// Caduta di una pedina. `slow` viene riletto a ogni fotogramma: quando diventa true (voto Brillante arrivato in tempo)
        /// il resto della caduta dura 0,3 s in piu'.
        /// </summary>
        public async Task DropAsync(int col, int row, int piece, Func<bool> slow, CancellationToken ct)
        {
            var img = AddDisc(col, row, piece);
            var rt = img.rectTransform;
            Vector2 end = Center(col, row, _g);
            var start = new Vector2(end.x, _g == 0 ? Height + Cell * 0.6f : -Cell * 0.6f);
            float dur = 0.2f + 0.055f * Mathf.Abs(end.y - start.y) / Cell, k = 0f, speed = 1f / dur;
            bool slowed = false;
            while (k < 1f)
            {
                if (!slowed && slow != null && slow())
                {
                    slowed = true;
                    speed = 1f / ((1f - k) * dur + 0.3f) * (1f - k);
                }
                rt.anchoredPosition = Vector2.LerpUnclamped(start, end, k * k);
                await Anim.Frame(ct);
                k += Anim.Dt * speed;
            }
            rt.anchoredPosition = end;
            MarkLast(img);
            if (_skin.Sparks) Burst(end, img.color, 10, 0.9f);
            float dir = _g == 0 ? 1f : -1f;
            await Anim.Run(0.1f, t => rt.anchoredPosition = end + new Vector2(0f, dir * Mathf.Sin(t * Mathf.PI) * Cell * 0.06f), ct);
        }

        void MarkLast(Image disc)
        {
            if (_last != null) UnityEngine.Object.Destroy(_last);
            var ring = UiKit.MakePanel(disc.transform, "Last", UiKit.Alpha(Color.white, 0.9f));
            ring.sprite = UiKit.Circle;
            UiKit.Place(ring.rectTransform, 0.43f, 0.43f, 0.57f, 0.57f);
            _last = ring.gameObject;
        }

        /// <summary>Gravita': ogni colonna si inverte e le pedine scivolano dall'altra parte.</summary>
        public async Task FlipAsync(CancellationToken ct)
        {
            SetGravity(_g ^ 1);
            var moves = new List<KeyValuePair<RectTransform, Vector2[]>>();
            for (int c = 0; c < 7; c++)
            {
                _cols[c].Reverse();
                for (int r = 0; r < _cols[c].Count; r++)
                {
                    var rt = _cols[c][r].rectTransform;
                    moves.Add(new KeyValuePair<RectTransform, Vector2[]>(rt, new[] { rt.anchoredPosition, Center(c, r, _g) }));
                }
            }
            await Anim.Run(0.9f, t =>
            {
                float k = Anim.Smooth(t);
                foreach (var m in moves) m.Key.anchoredPosition = Vector2.LerpUnclamped(m.Value[0], m.Value[1], k);
            }, ct);
        }

        /// <summary>Evidenzia le celle vincenti (coordinate dal muro).</summary>
        public async Task HighlightAsync(List<int[]> cells, CancellationToken ct)
        {
            var hit = new List<Image>();
            foreach (var cell in cells)
                if (cell[1] < _cols[cell[0]].Count) hit.Add(_cols[cell[0]][cell[1]]);
            foreach (var d in hit)
            {
                var ring = UiKit.MakePanel(d.transform, "Win", Color.white);
                ring.sprite = RingSprite; UiKit.Place(ring.rectTransform, 0, 0, 1, 1);
                _marks.Add(ring.gameObject);
            }
            await Anim.Run(0.9f, t =>
            {
                float s = 1f + 0.08f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f));
                foreach (var d in hit) d.transform.localScale = new Vector3(s, s, 1f);
            }, ct);
        }

        /// <summary>Festa per una mossa Brillante: onda e scintille dalla pedina.</summary>
        public void Brilliant(int col, int row)
        {
            Vector2 at = Center(col, row, _g);
            Burst(at, UiKit.Cyan, 18, 2.2f);
            Wave(at);
            if (row < _cols[col].Count) Anim.Pop(_cols[col][row].transform, 1.25f, 0.45f);
        }

        async void Wave(Vector2 at)
        {
            var img = UiKit.MakePanel(_over, "Wave", UiKit.Cyan);
            img.sprite = RingSprite; img.transform.SetAsFirstSibling();
            for (float t = 0f; t < 0.6f; t += Anim.Dt)
            {
                if (img == null) return;
                float k = t / 0.6f;
                Put(img.rectTransform, at, Cell * (0.9f + 3f * k), Cell * (0.9f + 3f * k));
                img.color = UiKit.Alpha(UiKit.Cyan, 1f - k);
                await Task.Yield();
            }
            if (img != null) UnityEngine.Object.Destroy(img.gameObject);
        }

        async void Burst(Vector2 at, Color color, int count, float reach)
        {
            var bits = new Image[count];
            for (int i = 0; i < count; i++)
            {
                bits[i] = UiKit.MakeIcon(_over, Icons.Sparkle, color);
                bits[i].transform.SetAsFirstSibling();
            }
            for (float t = 0f; t < 0.55f; t += Anim.Dt)
            {
                float k = t / 0.55f;
                for (int i = 0; i < count; i++)
                {
                    if (bits[i] == null) return;
                    float a = i * Mathf.PI * 2f / count, d = Cell * (0.3f + reach * k * (i % 2 == 0 ? 1f : 0.65f));
                    Put(bits[i].rectTransform, at + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d), 34f * (1f - k) + 6f, 34f * (1f - k) + 6f);
                    bits[i].color = UiKit.Alpha(color, 1f - k);
                }
                await Task.Yield();
            }
            foreach (var b in bits) if (b != null) UnityEngine.Object.Destroy(b.gameObject);
        }

        // ---- evidenze sulle colonne ----

        /// <summary>Colonna in cui cadra' l'Intruso annunciato (-1 = nessuna).</summary>
        public void SetIntruderColumn(int col) { _intruder = col; for (int c = 0; c < 7; c++) _hints[c].color = Hint(c, null); }

        /// <summary>Colonne giuste dopo un errore.</summary>
        public void ShowGoodColumns(List<int> cols) { for (int c = 0; c < 7; c++) _hints[c].color = Hint(c, cols); }

        Color Hint(int c, List<int> good)
        {
            if (good != null && good.Contains(c)) return UiKit.Alpha(UiKit.Me, 0.32f);
            return c == _intruder ? UiKit.Alpha(UiKit.Bonus, 0.24f) : UiKit.Clear;
        }

        public void ClearMarks()
        {
            foreach (var m in _marks) if (m != null) UnityEngine.Object.Destroy(m);
            _marks.Clear();
            SetIntruderColumn(-1);
        }

        // ---- immagini generate ----

        static Sprite _ringSprite;
        static Sprite RingSprite
        {
            get
            {
                if (_ringSprite != null) return _ringSprite;
                const int n = 128; var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f, d = n * 0.5f - Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(d) * Mathf.Clamp01(9f - d)));
                }
                return _ringSprite = UiKit.ToSprite(px, n, n, 0);
            }
        }

        /// <summary>Faccia della tavola con i 42 buchi trasparenti: le pedine cadono dietro.</summary>
        static Sprite MakeFace(Color top, Color bottom)
        {
            const int u = 100, w = 7 * u, h = 6 * u; const float corner = 20f, hole = 42f;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                Color row = Color.Lerp(bottom, top, y / (float)h);
                for (int x = 0; x < w; x++)
                {
                    float qx = Mathf.Clamp(x + 0.5f, corner, w - corner), qy = Mathf.Clamp(y + 0.5f, corner, h - corner);
                    float ex = x + 0.5f - qx, ey = y + 0.5f - qy;
                    float a = Mathf.Clamp01(corner - Mathf.Sqrt(ex * ex + ey * ey) + 0.5f);
                    float cx = x % u + 0.5f - u * 0.5f, cy = y % u + 0.5f - u * 0.5f;
                    float d = Mathf.Sqrt(cx * cx + cy * cy) - hole;            // > 0: fuori dal buco
                    a *= Mathf.Clamp01(d + 0.5f);
                    float shade = d < 4f ? 0.7f : 1f;
                    px[y * w + x] = new Color32((byte)(row.r * 255f * shade), (byte)(row.g * 255f * shade), (byte)(row.b * 255f * shade), (byte)(a * 255f));
                }
            }
            return UiKit.ToSprite(px, w, h, 0);
        }
    }
}
