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
    /// «Come si gioca»: cinque passi, una frase ciascuno, si impara toccando la tavola. Compare da solo al primo avvio.
    /// Le posizioni sono preparate; linee e ribaltamento li calcola sempre State.
    /// </summary>
    public sealed class Tutorial
    {
        const int Steps = 5;
        readonly App _app;
        readonly BoardView _board;
        readonly RectTransform _votes;
        readonly Text _title, _note, _nextLabel;
        readonly Button _next;
        readonly Image[] _dots = new Image[Steps];
        int _tapped = -1;
        bool _go;

        public Tutorial(App app, Transform page)
        {
            _app = app;
            var bar = UiKit.NewRect("Bar", page);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f); bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(1080f, 140f); bar.anchoredPosition = Vector2.zero;
            for (int i = 0; i < Steps; i++) _dots[i] = UiKit.At(UiKit.MakeIcon(bar, UiKit.Circle, UiKit.Line), 50f + i * 40f, 58f, 22f, 22f);
            var skip = UiKit.At(UiKit.MakePanel(bar, "Skip", UiKit.Bg), 790f, 22f, 240f, 96f);
            UiKit.At(UiKit.MakeLabel(skip.transform, "Text", T("Skip"), 36, UiKit.Muted, TextAnchor.MiddleRight), 0f, 0f, 240f, 96f);
            UiKit.Tappable(skip, () => { app.Sfx.Tap(); app.EndTutorial(); });

            var box = UiKit.NewRect("Content", page);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f); box.sizeDelta = new Vector2(1080f, 1440f);
            box.anchoredPosition = new Vector2(0f, -40f);
            _title = UiKit.At(UiKit.MakeLabel(box, "Title", "", 64, UiKit.Fg, TextAnchor.MiddleLeft, FontStyle.Bold), 50f, 0f, 980f, 90f);
            _note = UiKit.At(UiKit.MakeLabel(box, "Note", "", 38, UiKit.Muted, TextAnchor.MiddleLeft), 50f, 96f, 980f, 60f);
            _board = new BoardView(box);
            UiKit.At(_board.Root, 50f, 240f, BoardView.Width, BoardView.Height);
            _board.ColumnClicked += c => _tapped = c;
            _board.Landed += (row, piece) => app.Sfx.Drop(row, piece);
            _votes = UiKit.At(UiKit.NewRect("Votes", box), 50f, 260f, 980f, 800f);
            for (int i = 0; i < 5; i++)
            {
                var cls = (MoveClass)i; float y = i * 160f;
                UiKit.At(RatingUi.Chip(_votes, cls, false), 0f, y, 112f, 112f);
                UiKit.At(UiKit.MakeLabel(_votes, "Name", RatingUi.Name(cls), 50, RatingUi.ColorOf(cls), TextAnchor.MiddleLeft, FontStyle.Bold), 156f, y, 800f, 112f);
            }
            _next = UiKit.At(UiKit.MakeAction(box, "TutorialNext", "", true, () => { app.Sfx.Tap(); _go = true; }, out _nextLabel), 50f, 1190f, 980f, 130f);
        }

        public async Task PlayAsync(CancellationToken ct)
        {
            Show(0, T("Four in a row"), T("Tap the green column."), null);
            await DropStepAsync(Position("2", "12", "12", "1", "", "", ""), 4, ct);
            _title.text = T("You win"); _note.text = T("Across, down or diagonal.");
            await NextAsync(T("Next"), ct);

            Show(1, T("Block"), T("Your opponent is about to make four."), null);
            await DropStepAsync(Position("", "1", "1", "222", "1", "", ""), 3, ct);
            _title.text = T("Blocked"); _note.text = "";
            await NextAsync(T("Next"), ct);

            Show(2, T("Every move gets a grade"), T("From best to worst."), null);
            _board.Root.gameObject.SetActive(false); _votes.gameObject.SetActive(true);
            for (int i = 0; i < _votes.childCount; i += 2) Anim.Stamp(_votes.GetChild(i), 0.25f + i * 0.05f);
            await NextAsync(T("Next"), ct);

            var n = Position("", "", "1", "12", "21", "2", "");
            Show(3, T("Intruder"), T("Sometimes a neutral disc drops in."), n);
            await Anim.Wait(0.7f, ct);
            _app.Sfx.Event(); await _board.DropAsync(3, n.Drop(3, Piece.Neu), Piece.Neu, null, ct);
            await NextAsync(T("Next"), ct);

            var s = Position("", "21", "121", "1", "221", "", "");
            Show(4, T("Gravity"), T("Sometimes the board flips."), s);
            await NextAsync(T("Flip"), ct);
            s.Flip(); _app.Sfx.Flip();
            await _board.FlipAsync(ct);
            var line = s.AllLineCells(Piece.Hum);
            _app.Sfx.Win(); await _board.HighlightAsync(line, ct);
            _title.text = T("Four in a row"); _note.text = T("Now it's your turn.");
            await NextAsync(T("Play"), ct);
            _app.TutorialSeen();
            _app.Run(_app.Flows.InfinityPlayAsync);
        }

        void Show(int step, string title, string note, State s)
        {
            for (int i = 0; i < Steps; i++) _dots[i].color = i == step ? UiKit.Me : UiKit.Line;
            _title.text = title; _note.text = note;
            _next.gameObject.SetActive(false); _votes.gameObject.SetActive(false); _board.Root.gameObject.SetActive(true);
            if (s != null) _board.SetState(s, Skin.From(_app.Prog));
        }

        /// <summary>Aspetta la mossa giusta (le altre colonne non rispondono) e accende la linea, se c'e'.</summary>
        async Task DropStepAsync(State s, int col, CancellationToken ct)
        {
            _board.SetState(s, Skin.From(_app.Prog));
            _board.ShowGoodColumns(new List<int> { col });
            _board.SetInteractable(s, true); _tapped = -1;
            while (_tapped != col) await Anim.Frame(ct);
            _board.SetInteractable(s, false); _board.ClearMarks();
            int row = s.Drop(col, Piece.Hum);
            await _board.DropAsync(col, row, Piece.Hum, null, ct);
            var line = s.LineCellsAt(col, row, Piece.Hum);
            if (line.Count >= 4) { _app.Sfx.Win(); await _board.HighlightAsync(line, ct); }
        }

        async Task NextAsync(string label, CancellationToken ct)
        {
            _nextLabel.text = label; _next.gameObject.SetActive(true); _go = false;
            while (!_go) await Anim.Frame(ct);
            _next.gameObject.SetActive(false);
        }

        /// <summary>Una stringa per colonna, dal muro: 1 tu, 2 avversario.</summary>
        static State Position(params string[] cols)
        {
            var s = new State();
            for (int c = 0; c < cols.Length; c++) foreach (char p in cols[c]) s.Drop(c, p - '0');
            return s;
        }
    }
}
