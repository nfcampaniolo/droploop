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
    /// La revisione a tutto schermo, a partita finita (o tra una mossa e l'altra di un problema): una mossa alla volta, col voto esatto,
    /// il perche', com'e' andata e come poteva andare. Toccando una delle due righe la continuazione si gioca sulla tavola.
    /// I calcoli girano fuori dal thread principale, prima la mossa guardata, poi dall'ultima alla prima (il finale aiuta a calcolare l'inizio):
    /// un giro breve per tutte, poi quello lungo per le poche rimaste stimate. Aprire una mossa ancora da calcolare la fa passare davanti.
    /// </summary>
    public sealed class ReviewScreen
    {
        const float H = 1524f, Chip = 40f, Step = 46.6f;

        readonly App _app;
        readonly List<PlayedMove> _h;
        readonly bool _live;                 // problema ancora in corso: niente continuazioni, svelerebbero la soluzione
        readonly RectTransform _root, _grade, _strip;
        readonly BoardView _board;
        readonly Text _count, _why, _nextText, _prevText;
        readonly Text[] _cols = new Text[7];  // sotto la tavola: come finisce ogni colonna
        readonly Image[] _rows = new Image[2]; readonly Text[] _labels = new Text[2], _values = new Text[2]; readonly Image[] _icons = new Image[2];
        readonly Image _cursor;
        readonly Button _prev, _next;
        readonly CancellationToken _ct;
        CancellationTokenSource _show = new CancellationTokenSource();
        Transform _disc;
        int _i, _at = -1;                    // mossa guardata, mossa in calcolo
        bool _long;                          // in calcolo c'e' il giro lungo
        CancellationTokenSource _job;
        bool _closed;

        public static async Task ShowAsync(App app, List<PlayedMove> history, bool live, CancellationToken ct)
        {
            if (history.Count == 0) return;
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                var r = new ReviewScreen(app, new List<PlayedMove>(history), live, stop.Token);
                Action back = () => r._closed = true, before = app.SwapBack(back);
                try
                {
                    r.Analyze();
                    while (!r._closed) await Anim.Frame(ct);
                }
                finally
                {
                    stop.Cancel(); r._show.Cancel(); app.RestoreBack(back, before);
                    if (r._root != null) UnityEngine.Object.Destroy(r._root.gameObject);
                }
            }
        }

        ReviewScreen(App app, List<PlayedMove> history, bool live, CancellationToken ct)
        {
            _app = app; _h = history; _live = live; _ct = ct;
            _root = UiKit.NewRect("Review", app.Overlay); UiKit.Place(_root, 0, 0, 1, 1);
            var bg = UiKit.MakePanel(_root, "Bg", UiKit.Bg, false, true); UiKit.Place(bg.rectTransform, 0, 0, 1, 1);
            bg.rectTransform.offsetMin = new Vector2(-600f, -600f); bg.rectTransform.offsetMax = new Vector2(600f, 600f);

            var bar = UiKit.NewRect("Bar", _root);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f); bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(1080f, 120f); bar.anchoredPosition = Vector2.zero;
            app.MakeBack(bar, () => _closed = true);
            UiKit.At(UiKit.MakeLabel(bar, "Title", T("Review"), 42, UiKit.Fg, TextAnchor.MiddleLeft, FontStyle.Bold), 166f, 24f, 600f, 88f);
            _count = UiKit.At(UiKit.MakeLabel(bar, "Count", "", 36, UiKit.Muted, TextAnchor.MiddleRight), 780f, 24f, 250f, 88f);

            var box = UiKit.NewRect("Content", _root);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f); box.sizeDelta = new Vector2(1080f, H); box.anchoredPosition = new Vector2(0f, -50f);
            _grade = UiKit.At(UiKit.NewRect("Grade", box), 50f, -34f, 980f, 68f);   // sotto resta posto per «Gravita' verso l'alto»
            _board = new BoardView(box);
            UiKit.At(_board.Root, 50f, 84f, BoardView.Width, BoardView.Height);
            _board.Landed += (row, piece) => app.Sfx.Drop(row, piece);
            _why = UiKit.At(UiKit.Paragraph(UiKit.MakeLabel(box, "Why", "", 32, UiKit.Fg, TextAnchor.UpperLeft)), 50f, 984f, 980f, 194f);
            for (int c = 0; c < 7; c++) _cols[c] = UiKit.At(UiKit.MakeLabel(box, "Outcome" + c, "", 32, UiKit.Muted, TextAnchor.MiddleCenter), 50f + c * BoardView.Cell, 928f, BoardView.Cell, 46f);
            for (int k = 0; k < 2; k++)
            {
                bool best = k == 1;
                _rows[k] = UiKit.At(UiKit.Card(box, best ? "ReviewBest" : "ReviewPlayed", UiKit.Panel, UiKit.Line), 50f, 1186f + k * 86f, 980f, 76f);
                UiKit.Tappable(_rows[k], () => { app.Sfx.Tap(); PlayLine(best); });
                _icons[k] = UiKit.At(UiKit.MakeIcon(_rows[k].transform, Icons.Next, UiKit.Me), 18f, 18f, 40f, 40f);
                _labels[k] = UiKit.At(UiKit.MakeLabel(_rows[k].transform, "Label", "", 32, UiKit.Fg, TextAnchor.MiddleLeft), 74f, 0f, 480f, 76f);
                _values[k] = UiKit.At(UiKit.MakeLabel(_rows[k].transform, "Value", "", 32, UiKit.Fg, TextAnchor.MiddleRight, FontStyle.Bold), 560f, 0f, 394f, 76f);
            }
            _strip = UiKit.At(UiKit.NewRect("Strip", box), 50f, 1364f, 980f, 50f);
            _cursor = UiKit.At(UiKit.MakePanel(box, "Cursor", UiKit.Me), 50f, 1412f, Chip, 4f);
            Text t;
            _prev = UiKit.At(UiKit.MakeAction(box, "ReviewPrev", T("Previous"), false, () => Go(_i - 1), out t), 50f, 1428f, 482f, 96f); _prevText = t;
            _next = UiKit.At(UiKit.MakeAction(box, "ReviewNext", T("Next"), true, () => Go(_i + 1), out t), 548f, 1428f, 482f, 96f); _nextText = t;
            Anim.Appear(_root, box, 0f, 0.2f);
            RefreshStrip();
            Open(live ? _h.FindLastIndex(m => m.Mover == Piece.Hum) : 0);
        }

        void Go(int i) { if (_live && i == _h.Count) { _app.Sfx.Tap(); _closed = true; return; } if (i < 0 || i >= _h.Count) return; _app.Sfx.Tap(); Open(i); }

        // ---- calcolo ----

        async void Analyze()
        {
            try
            {
                // per una partita intera una corsia propria, che sparisce alla chiusura; per i problemi basta quella dei voti
                var lane = _h[0].Before.S.Empties() > 28 ? new Lane(Reviewer.TableLog) : _app.RateLane;
                while (true)
                {
                    int at = _h[_i].Review == null ? _i : _h.FindLastIndex(m => m.Review == null);
                    bool full = at < 0;
                    if (full) at = _h[_i].Review.Provisional ? _i : _h.FindLastIndex(m => m.Review.Provisional);
                    if (at < 0) return;
                    _at = at; _long = full; _job = CancellationTokenSource.CreateLinkedTokenSource(_ct);
                    var move = _h[at]; var stop = _job.Token;
                    var r = await Anim.Await(lane.Run(an =>
                    {
                        an.Cancel = stop;
                        try { return stop.IsCancellationRequested ? null : full ? Reviewer.Analyze(an, move) : Reviewer.Quick(an, move); }
                        finally { an.Cancel = CancellationToken.None; }
                    }), _ct);
                    if (r == null) continue;                                   // interrotto: un'altra mossa e' passata davanti
                    move.Review = r; RefreshStrip();
                    if (at == _i) ShowReview();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ---- schermata ----

        /// <summary>I voti delle mosse del giocatore: si toccano per andare a quella mossa.</summary>
        void RefreshStrip()
        {
            App.Clear(_strip); int n = 0;
            for (int k = 0; k < _h.Count; k++)
            {
                if (_h[k].Mover != Piece.Hum) continue;
                int at = k; var r = _h[k].Review;
                var hit = UiKit.At(UiKit.MakePanel(_strip, "ReviewMove" + n, UiKit.Clear), n * Step, 0f, Step, 50f);
                UiKit.Tappable(hit, () => Go(at));
                UiKit.At(r != null ? RatingUi.Chip(hit.transform, r.J.Cls, r.J.Estimated) : UiKit.MakeIcon(hit.transform, UiKit.Circle, UiKit.Line), 0f, 2f, Chip, Chip);
                n++;
            }
        }

        CancellationToken Restart()
        {
            _show.Cancel(); _show = CancellationTokenSource.CreateLinkedTokenSource(_ct);
            _board.SetState(_h[_i].Before.S, Skin.From(_app.Prog)); _disc = null;
            foreach (var e in _h[_i].Before.Events) if (e.Kind == EventKind.Intruder) _board.SetIntruderColumn(EventScheduler.IntruderColumn(_h[_i].Before.S, e.Col));
            return _show.Token;
        }

        async void Open(int i)
        {
            _i = i; var m = _h[i];
            if (_job != null && _at != i && (m.Review == null || (_long && m.Review.Provisional))) _job.Cancel();
            bool mine = m.Mover == Piece.Hum;
            _count.text = i + 1 + " / " + _h.Count;
            _prev.interactable = i > 0; _prevText.color = i > 0 ? UiKit.Fg : UiKit.Neutral; _next.interactable = _live || i < _h.Count - 1;
            _nextText.text = _live && i == _h.Count - 1 ? T("Play") : T("Next");      // problema in corso: oltre l'ultima mossa si torna a giocare
            _cursor.gameObject.SetActive(mine);
            if (mine) UiKit.At(_cursor, 50f + _h.FindAll(x => x.Mover == Piece.Hum).IndexOf(m) * Step, 1412f, Chip, 4f);
            var ct = Restart();
            ShowReview();
            try
            {
                await AnimateAsync(m.Steps, true, ct);
                MarkBest();
            }
            catch (OperationCanceledException) { }
        }

        void ShowReview()
        {
            var m = _h[_i]; var r = m.Review;
            App.Clear(_grade);
            string who = T(m.Mover == Piece.Hum ? "You" : "Opponent") + " · " + T("Column {0}", m.Col + 1);
            UiKit.At(UiKit.MakeLabel(_grade, "Who", who, 32, UiKit.Muted, TextAnchor.MiddleRight), 480f, 0f, 500f, 68f);
            _rows[0].gameObject.SetActive(r != null && !r.J.Estimated);
            _rows[1].gameObject.SetActive(r != null && !r.J.Estimated && !r.IsBest);
            ShowColumns(r);
            _why.text = r == null ? T("Analysing…") : r.Why();
            _why.color = r == null ? UiKit.Muted : UiKit.Fg;
            if (r == null) return;
            UiKit.At(RatingUi.Chip(_grade, r.J.Cls, r.J.Estimated), 0f, 0f, 68f, 68f);
            UiKit.At(UiKit.MakeLabel(_grade, "Name", RatingUi.Name(r.J.Cls), 38, RatingUi.ColorOf(r.J.Cls), TextAnchor.MiddleLeft, FontStyle.Bold), 88f, 0f, 390f, 68f);
            Row(0, T(r.IsBest ? "Best: column {0}" : "Played: column {0}", m.Col + 1), r.PlayedOutcome, r.SideOf(r.J.Chosen), r.Played);
            Row(1, T("Best: column {0}", r.BestCol + 1), r.BestOutcome, r.SideOf(r.J.Best), r.Best);
            Stamp(); MarkBest();
        }

        /// <summary>L'esito esatto di ogni colonna, dal punto di vista del giocatore: +4 vince in 4 mosse, = patta, −3 perde in 3. In grassetto quella giocata.</summary>
        void ShowColumns(MoveReview r)
        {
            for (int c = 0; c < 7; c++)
            {
                int v = r == null || r.Cols == null ? Solver.Illegal : r.Cols[c], side = v == Solver.Illegal ? 0 : r.SideOf(v);
                _cols[c].text = v == Solver.Illegal ? "" : v == 0 ? "=" : (side > 0 ? "+" : "−") + (v > 0 ? Judge.WinN(v, r.J.E) : Judge.LoseN(v, r.J.E));
                _cols[c].color = side > 0 ? UiKit.Me : side < 0 ? UiKit.Red : UiKit.Bonus;
                _cols[c].fontStyle = c == _h[_i].Col ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        void Row(int k, string label, string value, int side, ReviewLine line)
        {
            bool playable = !_live && line.Cols.Count > 1;
            _rows[k].GetComponent<Button>().enabled = playable; _icons[k].gameObject.SetActive(playable);
            _labels[k].text = label; _values[k].text = value;
            _values[k].color = side > 0 ? UiKit.Me : side < 0 ? UiKit.Red : UiKit.Bonus;
        }

        void Stamp()
        {
            var r = _h[_i].Review;
            if (r == null || _disc == null || _disc.Find("Chip") != null) return;
            var chip = RatingUi.Chip(_disc, r.J.Cls, false);
            UiKit.Place(chip.rectTransform, 0.2f, 0.2f, 0.8f, 0.8f);
        }

        /// <summary>La colonna migliore si accende quando la mossa e' caduta.</summary>
        void MarkBest()
        {
            var r = _h[_i].Review;
            if (r != null && _disc != null && !r.IsBest && !r.J.Estimated) _board.ShowGoodColumns(new List<int> { r.BestCol });
        }

        async Task AnimateAsync(List<Step> steps, bool stamp, CancellationToken ct)
        {
            foreach (var s in steps)
                switch (s.Kind)
                {
                    case StepKind.Drop:
                        await _board.DropAsync(s.Col, s.Row, s.Piece, null, ct);
                        if (stamp) { _disc = _board.DiscAt(s.Col, s.Row); Stamp(); }
                        break;
                    case StepKind.Intruder: await _board.DropAsync(s.Col, s.Row, s.Piece, null, ct); break;
                    case StepKind.Flip: _app.Sfx.Flip(); await _board.FlipAsync(ct); break;
                    case StepKind.End: if (s.Cells != null) await _board.HighlightAsync(s.Cells, ct); break;
                }
        }

        /// <summary>Gioca la continuazione con le mosse migliori di entrambi, dalla posizione prima della mossa.</summary>
        async void PlayLine(bool best)
        {
            var m = _h[_i]; if (m.Review == null) return;
            var line = best ? m.Review.Best : m.Review.Played;
            var ct = Restart();
            try
            {
                var g = MatchEngine.FromSnapshot(m.Before, m.Mover);
                for (int k = 0; k < line.Cols.Count; k++)
                {
                    var rep = g.Play(line.Cols[k], k == 0 && !best ? m.Special : SpecialKind.None);
                    await AnimateAsync(rep.Steps, false, ct);
                    await Anim.Wait(0.3f, ct);
                }
            }
            catch (OperationCanceledException) { }
        }
    }
}
