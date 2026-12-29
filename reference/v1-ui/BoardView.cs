using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>La tavola 7x6 disegnata con uGUI. Non conosce le regole: mostra solo quello che gli si dice.</summary>
    public sealed class BoardView
    {
        public event Action<int> ColumnClicked;
        public RectTransform Root { get; private set; }

        readonly MonoBehaviour _host;
        readonly RectTransform _clip;
        readonly float _cell;
        readonly Image[] _hints = new Image[Board.Cols];
        readonly Button[] _buttons = new Button[Board.Cols];
        readonly Dictionary<int, Image> _discs = new Dictionary<int, Image>();
        readonly Dictionary<int, Color> _discColors = new Dictionary<int, Color>();

        public BoardView(MonoBehaviour host, Transform parent, float cell)
        {
            _host = host;
            _cell = cell;
            float pad = cell * 0.14f;

            Root = UiKit.NewRect("Board", parent);
            Root.sizeDelta = new Vector2(cell * Board.Cols + pad * 2f, cell * Board.Rows + pad * 2f);
            var frame = Root.gameObject.AddComponent<Image>();
            frame.sprite = UiKit.Rounded;
            frame.type = Image.Type.Sliced;
            frame.color = UiKit.BoardColor;
            frame.raycastTarget = false;

            // Il clip taglia i dischi che arrivano dall'alto: entrano dal bordo della tavola
            _clip = UiKit.NewRect("Clip", Root);
            _clip.sizeDelta = new Vector2(cell * Board.Cols, cell * Board.Rows);
            _clip.anchoredPosition = Vector2.zero;
            _clip.gameObject.AddComponent<RectMask2D>();

            for (int c = 0; c < Board.Cols; c++)
            {
                var h = UiKit.MakePanel(_clip, "Hint" + c, new Color(0, 0, 0, 0));
                SetBottomLeft(h.rectTransform, new Vector2(cell * (c + 0.5f), cell * Board.Rows * 0.5f), new Vector2(cell, cell * Board.Rows));
                _hints[c] = h;
            }
            for (int c = 0; c < Board.Cols; c++)
            {
                for (int r = 0; r < Board.Rows; r++)
                {
                    var hole = UiKit.MakePanel(_clip, "Hole", UiKit.Hole);
                    hole.sprite = UiKit.Circle;
                    SetBottomLeft(hole.rectTransform, CellCenter(c, r), new Vector2(cell * 0.82f, cell * 0.82f));
                }
            }
            for (int c = 0; c < Board.Cols; c++)
            {
                int col = c;
                var area = UiKit.MakePanel(_clip, "Column" + c, new Color(0, 0, 0, 0), false, true);
                SetBottomLeft(area.rectTransform, new Vector2(cell * (c + 0.5f), cell * Board.Rows * 0.5f), new Vector2(cell, cell * Board.Rows));
                var b = area.gameObject.AddComponent<Button>();
                b.targetGraphic = area;
                b.onClick.AddListener(() => { if (ColumnClicked != null) ColumnClicked(col); });
                _buttons[c] = b;
            }
        }

        static void SetBottomLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        Vector2 CellCenter(int col, int row)
        {
            return new Vector2(_cell * (col + 0.5f), _cell * (row + 0.5f));
        }

        public void SetInteractable(bool on)
        {
            for (int i = 0; i < _buttons.Length; i++) _buttons[i].interactable = on;
        }

        public void Clear()
        {
            foreach (var kv in _discs) if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value.gameObject);
            _discs.Clear();
            _discColors.Clear();
            ClearHint();
        }

        public void ShowHint(int col)
        {
            ClearHint();
            var c = UiKit.Bonus; c.a = 0.28f;
            _hints[col].color = c;
        }

        public void ClearHint()
        {
            for (int i = 0; i < _hints.Length; i++) _hints[i].color = new Color(0, 0, 0, 0);
        }

        Image MakeDisc(int col, int row, Side side)
        {
            Color color = side == Side.Human ? UiKit.Me : UiKit.Opp;
            var img = UiKit.MakePanel(_clip, "Disc", color);
            img.sprite = UiKit.Circle;
            SetBottomLeft(img.rectTransform, new Vector2(CellCenter(col, row).x, _cell * (Board.Rows + 0.6f)),
                          new Vector2(_cell * 0.82f, _cell * 0.82f));
            var dent = UiKit.MakePanel(img.transform, "Dent", new Color(0, 0, 0, 0.17f));
            dent.sprite = UiKit.Circle;
            UiKit.Place(dent.rectTransform, 0.2f, 0.2f, 0.8f, 0.8f);
            // i dischi stanno sopra le buche ma sotto le aree dei tasti: riordina
            img.transform.SetSiblingIndex(Board.Cols + Board.Cols * Board.Rows + _discs.Count);
            int key = Board.Index(col, row);
            _discs[key] = img;
            _discColors[key] = color;
            return img;
        }

        /// <summary>Anima la caduta; il Task termina quando il disco ha toccato il fondo.</summary>
        public Task DropAsync(int col, int row, Side side)
        {
            var tcs = new TaskCompletionSource<bool>();
            var img = MakeDisc(col, row, side);
            _host.StartCoroutine(DropRoutine(img.rectTransform, col, row, tcs));
            return tcs.Task;
        }

        IEnumerator DropRoutine(RectTransform rt, int col, int row, TaskCompletionSource<bool> tcs)
        {
            Vector2 end = CellCenter(col, row);
            Vector2 start = new Vector2(end.x, _cell * (Board.Rows + 0.6f));
            float dur = 0.26f + 0.05f * (Board.Rows - 1 - row);
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                rt.anchoredPosition = Vector2.LerpUnclamped(start, end, k * k);
                yield return null;
            }
            float up = _cell * 0.07f, bounce = 0.12f;
            for (float t = 0f; t < bounce; t += Time.unscaledDeltaTime)
            {
                rt.anchoredPosition = end + new Vector2(0f, Mathf.Sin(t / bounce * Mathf.PI) * up);
                yield return null;
            }
            rt.anchoredPosition = end;
            tcs.TrySetResult(true);
        }

        public void Highlight(List<Cell> cells)
        {
            _host.StartCoroutine(Flash(cells));
        }

        IEnumerator Flash(List<Cell> cells)
        {
            for (int i = 0; i < 8; i++)
            {
                bool bright = i % 2 == 0;
                foreach (var c in cells)
                {
                    int key = Board.Index(c.Col, c.Row);
                    Image img;
                    if (_discs.TryGetValue(key, out img) && img != null) img.color = bright ? Color.white : _discColors[key];
                }
                yield return new WaitForSecondsRealtime(0.12f);
            }
        }
    }
}
