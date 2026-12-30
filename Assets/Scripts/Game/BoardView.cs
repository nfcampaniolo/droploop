using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;
using static Catena4.Core.Loc;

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
        /// <summary>Una pedina ha toccato il fondo (riga dal muro, pezzo): e' il momento del suono.</summary>
        public event Action<int, int> Landed;
        public readonly RectTransform Root;

        readonly RectTransform _clip, _under, _discs, _over;
        readonly Image _face, _back;
        readonly Image[] _hints = new Image[7];
        readonly Button[] _buttons = new Button[7];
        readonly List<Image>[] _cols = new List<Image>[7];
        readonly List<GameObject> _marks = new List<GameObject>();
        readonly RectTransform _arrowUp;
        readonly Text _upText;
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
            _back = UiKit.MakePanel(_under, "Back", UiKit.Hole, true);
            UiKit.Place(_back.rectTransform, 0.005f, 0.005f, 0.995f, 0.995f);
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
            var tag = UiKit.MakePill(Root, "GravityUp", UiKit.Fg);
            _arrowUp = tag.rectTransform; UiKit.FitPill(tag, 40f);
            _arrowUp.anchorMin = _arrowUp.anchorMax = new Vector2(1f, 1f);
            _arrowUp.sizeDelta = new Vector2(250f, 40f); _arrowUp.anchoredPosition = new Vector2(-130f, 26f);
            var t = _upText = UiKit.MakeLabel(tag.transform, "Text", T("Gravity upwards"), 24, UiKit.OnFill, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(t.rectTransform, 0.03f, 0f, 0.97f, 1f);
        }

        /// <summary>La schermata di gioco resta viva quando cambia la lingua.</summary>
        public void Relabel() { _upText.text = T("Gravity upwards"); }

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
            string key = skin.Board.ToString() + skin.Edge;
            if (_faceKey != key) { _faceKey = key; _face.sprite = FaceOf(key, skin); _back.color = skin.Hole; }
            SetGravity(s.G);
            for (int c = 0; c < 7; c++) for (int r = 0; r < s.H[c]; r++) AddDisc(c, r, s.Get(c, r));
            SetInteractable(s, false);                                    // si tocca solo quando qualcuno aspetta la mossa
        }

        void SetGravity(int g) { _g = g; _arrowUp.gameObject.SetActive(g == 1); }

        public void SetInteractable(State s, bool on)
        {
            for (int c = 0; c < 7; c++) _buttons[c].interactable = on && s.H[c] < 6;
        }

        Image AddDisc(int col, int row, int piece)
        {
            var img = UiKit.MakePanel(_discs, "Disc", piece == Piece.Hum ? _skin.Me : piece == Piece.Ai ? _skin.Opp : _skin.Neutral);
            img.sprite = piece == Piece.Ai ? _skin.OppDisc : _skin.MeDisc;
            Put(img.rectTransform, Center(col, row, _g), Cell * 0.92f, Cell * 0.92f);
            if (piece == Piece.Neu)
            {
                var mark = UiKit.MakeIcon(img.transform, Icons.Diamond, UiKit.OnFill);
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
            if (Landed != null) Landed(row, piece);
            Ripple(end, img.color, 1.75f, 0.4f, 0.55f);                   // il cerchio nell'acqua, dal colore di chi ha mosso
            if (_skin.Petals) Petals(end);
            float dir = _g == 0 ? 1f : -1f;
            await Anim.Run(0.1f, t => rt.anchoredPosition = end + new Vector2(0f, dir * Mathf.Sin(t * Mathf.PI) * Cell * 0.035f), ct);
        }

        /// <summary>La pedina in quella casella (riga dal muro).</summary>
        public Transform DiscAt(int col, int row) { return _cols[col][row].transform; }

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
            var moves = new List<KeyValuePair<RectTransform, Vector2[]>>(); var delay = new List<float>();
            for (int c = 0; c < 7; c++)
            {
                _cols[c].Reverse();
                for (int r = 0; r < _cols[c].Count; r++)
                {
                    var rt = _cols[c][r].rectTransform;
                    moves.Add(new KeyValuePair<RectTransform, Vector2[]>(rt, new[] { rt.anchoredPosition, Center(c, r, _g) }));
                    delay.Add(c * 0.045f);                                // da sinistra a destra, come un ventaglio che si apre
                }
            }
            await Anim.Run(0.9f, t =>
            {
                for (int i = 0; i < moves.Count; i++)
                    moves[i].Key.anchoredPosition = Vector2.LerpUnclamped(moves[i].Value[0], moves[i].Value[1], Anim.Smooth(Mathf.Clamp01((t - delay[i]) / 0.73f)));
            }, ct);
        }

        /// <summary>Evidenzia le celle vincenti (coordinate dal muro).</summary>
        public async Task HighlightAsync(List<int[]> cells, CancellationToken ct)
        {
            var hit = new List<Image>();
            foreach (var cell in cells)
                if (cell[1] < _cols[cell[0]].Count) hit.Add(_cols[cell[0]][cell[1]]);
            // il resto della tavola si ritira, la linea si accende un disco alla volta
            var others = new List<Image>();
            foreach (var col in _cols) foreach (var d in col) if (!hit.Contains(d)) others.Add(d);
            await Anim.Run(0.25f, t => { foreach (var d in others) d.color = UiKit.Alpha(d.color, 1f - 0.72f * t); }, ct);
            foreach (var d in hit)
            {
                var ring = UiKit.MakePanel(d.transform, "Win", UiKit.Alpha(Color.white, 0.95f));
                ring.sprite = ThinRing; UiKit.Place(ring.rectTransform, 0.14f, 0.14f, 0.86f, 0.86f);
                _marks.Add(ring.gameObject);
                Anim.Pop(d.transform, 1.09f, 0.28f);
                await Anim.Wait(0.11f, ct);
            }
            await Anim.Wait(0.35f, ct);
        }

        /// <summary>Mossa Brillante: due cerchi larghi e lenti, uno dopo l'altro.</summary>
        public void Brilliant(int col, int row)
        {
            Vector2 at = Center(col, row, _g);
            Ripple(at, UiKit.Violet, 3.6f, 0.9f, 0.9f);
            Ripple(at, UiKit.Violet, 2.5f, 0.7f, 1.25f);
            if (row < _cols[col].Count) Anim.Pop(_cols[col][row].transform, 1.14f, 0.5f);
        }

        /// <summary>Un cerchio sottile che si allarga e svanisce.</summary>
        async void Ripple(Vector2 at, Color color, float reach, float alpha, float seconds)
        {
            var img = UiKit.MakePanel(_over, "Ripple", UiKit.Clear);
            img.sprite = ThinRing; img.transform.SetAsFirstSibling();
            for (float t = 0f; t < seconds; t += Anim.Dt)
            {
                if (img == null) return;
                float k = t / seconds, size = Cell * Mathf.Lerp(0.86f, reach, Anim.EaseOut(k));
                Put(img.rectTransform, at, size, size);
                img.color = UiKit.Alpha(color, alpha * (1f - k));
                await Task.Yield();
            }
            if (img != null) UnityEngine.Object.Destroy(img.gameObject);
        }

        /// <summary>Effetto "Petali": pochi, leggeri, cadono di lato.</summary>
        async void Petals(Vector2 at)
        {
            var bits = new Image[5];
            for (int i = 0; i < bits.Length; i++)
            {
                bits[i] = UiKit.MakeIcon(_over, Icons.Petal, UiKit.Clear);
                bits[i].transform.SetAsFirstSibling();
            }
            for (float t = 0f; t < 0.9f; t += Anim.Dt)
            {
                float k = t / 0.9f;
                for (int i = 0; i < bits.Length; i++)
                {
                    if (bits[i] == null) return;
                    float side = (i - 2) * 0.42f;
                    var pos = at + new Vector2(side * Anim.EaseOut(k) + 0.1f * Mathf.Sin(k * 6f + i), 0.55f * Mathf.Sin(k * 2.2f) - 0.7f * k * k) * Cell;
                    Put(bits[i].rectTransform, pos, 26f, 26f);
                    bits[i].transform.localEulerAngles = new Vector3(0f, 0f, i * 70f + 160f * k);
                    bits[i].color = UiKit.Alpha(UiKit.Hex(0xE59A8C), 1f - k * k);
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
            if (good != null && good.Contains(c)) return UiKit.Alpha(UiKit.Best, 0.2f);
            return c == _intruder ? UiKit.Alpha(UiKit.Bonus, 0.16f) : UiKit.Clear;
        }

        public void ClearMarks()
        {
            foreach (var m in _marks) if (m != null) UnityEngine.Object.Destroy(m);
            _marks.Clear();
            SetIntruderColumn(-1);
        }

        // ---- immagini generate ----

        static Sprite _thinRing;
        static Sprite ThinRing
        {
            get
            {
                if (_thinRing != null) return _thinRing;
                const int n = 256; var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f, d = n * 0.5f - Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(d) * Mathf.Clamp01(8f - d)));
                }
                return _thinRing = UiKit.ToSprite(px, n, n, 0);
            }
        }

        static readonly Dictionary<string, Sprite> Faces = new Dictionary<string, Sprite>();
        static Sprite FaceOf(string key, Skin skin)
        {
            Sprite f;
            if (!Faces.TryGetValue(key, out f) || f == null) Faces[key] = f = MakeFace(skin.Board, skin.Edge);
            return f;
        }

        /// <summary>Faccia piatta con i 42 buchi trasparenti e un filo lungo i bordi: le pedine cadono dietro.</summary>
        static Sprite MakeFace(Color face, Color edge)
        {
            const int u = 140, w = 7 * u, h = 6 * u; const float corner = 14f, hole = 58f;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float qx = Mathf.Clamp(x + 0.5f, corner, w - corner), qy = Mathf.Clamp(y + 0.5f, corner, h - corner);
                    float ex = x + 0.5f - qx, ey = y + 0.5f - qy;
                    float inside = corner - Mathf.Sqrt(ex * ex + ey * ey);          // distanza dal bordo esterno
                    if (qx == x + 0.5f && qy == y + 0.5f) inside = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)) + 0.5f;
                    float cx = x % u + 0.5f - u * 0.5f, cy = y % u + 0.5f - u * 0.5f;
                    float d = Mathf.Sqrt(cx * cx + cy * cy) - hole;                 // > 0: fuori dal buco
                    Color c = Color.Lerp(edge, face, Mathf.Clamp01(Mathf.Min(d, inside) - 1.5f));
                    float a = Mathf.Clamp01(inside + 0.5f) * Mathf.Clamp01(d + 0.5f);
                    px[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(a * 255f));
                }
            return UiKit.ToSprite(px, w, h, 0);
        }
    }
}
