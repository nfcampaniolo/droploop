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
    public sealed class MatchConfig
    {
        public MatchEngine Engine;
        public string Title, Goal;
        public double Seconds, Increment;
        public bool StopOnError;        // Problemi: Imprecisione o Svista chiudono la partita
        public bool SingleMove;         // Riscatti: una mossa e basta
        public string RiscattoSource;   // "inf" | "puz"; null = non salvare gli errori
        public MatchRecord Record;      // da riempire (Infinity)
        public bool ConfirmExit;        // Infinity: uscire a partita iniziata la perde
        public int AiSeed;
    }

    public sealed class MatchOutcome
    {
        public MatchResult Result;
        public readonly List<MoveClass> Moves = new List<MoveClass>();
        public double SecondsLeft;
        public int NewRiscatti;
        public List<int> GoodCols;      // colonne giuste, dopo un errore che chiude la partita
        public bool Abandoned;
    }

    /// <summary>
    /// Schermata di gioco e ciclo della partita. Le regole stanno nel MatchEngine: qui si aspetta la scelta, si lanciano i calcoli
    /// sulle due corsie (voti e IA), si animano i passi e si mostra il voto.
    /// </summary>
    public sealed class MatchScreen
    {
        const int Timeout = -2, Abandon = -3, None = -1;
        const float ContentHeight = 1290f, YouX = 710f, YouW = 90f, FoeX = 830f, FoeW = 200f;

        public readonly RectTransform Root;
        public readonly BoardView Board;
        /// <summary>Uscita: decide il flusso (tornare alla Home, all'elenco...).</summary>
        public Action ExitRequested;

        readonly App _app;
        readonly Text _title, _clock, _score, _scoreLabel, _goal, _chainText, _you, _foe;
        readonly RectTransform _energy, _banners, _badge, _strip;
        readonly Image _chainPill, _turnLine;

        MatchConfig _cfg;
        double _left;
        int _chosen = None, _lastTick, _stripCount;
        bool _waiting, _abandon, _confirming, _playing;
        int _turnShown;                 // chi indica la linea del turno; 0 = nessuno
        CancellationToken _ct;

        public MatchScreen(App app, Transform parent)
        {
            _app = app;
            Root = UiKit.NewRect("Match", parent); UiKit.Place(Root, 0, 0, 1, 1);

            // barra alta, larga 1080 e centrata
            var bar = UiKit.NewRect("Bar", Root);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f); bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(1080f, 120f); bar.anchoredPosition = Vector2.zero;
            app.MakeBack(bar, OnBack);
            _title = UiKit.At(UiKit.MakeLabel(bar, "Title", "", 42, UiKit.Fg, TextAnchor.MiddleLeft, FontStyle.Bold), 166f, 24f, 520f, 88f);
            _energy = UiKit.At(UiKit.NewRect("Energy", bar), 720f, 40f, 312f, 56f);

            var box = UiKit.NewRect("Content", Root);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f); box.sizeDelta = new Vector2(1080f, ContentHeight);
            box.anchoredPosition = new Vector2(0f, -20f);

            _clock = UiKit.At(UiKit.MakeLabel(box, "Clock", "", 100, UiKit.Fg, TextAnchor.MiddleLeft), 46f, 0f, 420f, 116f);
            _scoreLabel = UiKit.At(UiKit.MakeLabel(box, "ScoreLabel", "", 28, UiKit.Muted, TextAnchor.MiddleRight), 620f, 4f, 410f, 36f);
            _score = UiKit.At(UiKit.MakeLabel(box, "Score", "", 56, UiKit.Fg, TextAnchor.MiddleRight, FontStyle.Bold), 620f, 42f, 410f, 70f);
            _goal = UiKit.At(UiKit.MakeLabel(box, "Goal", "", 34, UiKit.Muted, TextAnchor.MiddleLeft), 50f, 122f, 600f, 46f);
            _banners = UiKit.At(UiKit.NewRect("Banners", box), 50f, 188f, 980f, 68f);

            Board = new BoardView(box);
            UiKit.At(Board.Root, 50f, 292f, BoardView.Width, BoardView.Height);
            Board.ColumnClicked += c => { if (_waiting) _chosen = c; };
            Board.Landed += (row, piece) => app.Sfx.Drop(row, piece);

            _badge = UiKit.At(UiKit.NewRect("Badge", box), 50f, 1150f, 470f, 68f);
            _you = UiKit.At(UiKit.MakeLabel(box, "You", "", 32, UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Bold), YouX, 118f, YouW, 46f);
            _foe = UiKit.At(UiKit.MakeLabel(box, "Foe", "", 32, UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Bold), FoeX, 118f, FoeW, 46f);
            _turnLine = UiKit.At(UiKit.MakePanel(box, "TurnLine", UiKit.Me), YouX, 166f, YouW, 4f);
            _chainPill = UiKit.At(UiKit.MakePill(box, "Chain", UiKit.Alpha(UiKit.Best, 0.12f)), 760f, 1152f, 270f, 64f);
            _chainText = UiKit.MakeLabel(_chainPill.transform, "Text", "", 32, UiKit.Best, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(_chainText.rectTransform, 0.04f, 0f, 0.96f, 1f);
            _strip = UiKit.At(UiKit.NewRect("Strip", box), 50f, 1234f, 980f, 50f);

            Root.gameObject.SetActive(false);
        }

        // ---- barra e pannelli ----

        /// <summary>Prepara la schermata; energy < 0 la nasconde.</summary>
        public void Setup(string title, string goal, int energy, string scoreLabel, int score, double seconds)
        {
            _title.text = title; _goal.text = goal; _scoreLabel.text = scoreLabel; _score.text = score < 0 ? "" : App.Num(score);
            App.Clear(_energy);
            int slots = energy < 0 ? 0 : Math.Max(3, energy);               // l'energia spesa resta visibile, spenta
            for (int i = 0; i < slots; i++)
                UiKit.At(UiKit.MakeIcon(_energy, Icons.Bolt, i < energy ? UiKit.Opp : UiKit.Line), 312f - (slots - i) * 58f, 0f, 52f, 52f);
            _you.text = T("You"); _foe.text = T("Opponent"); Board.Relabel();
            App.Clear(_banners); App.Clear(_badge); App.Clear(_strip); _stripCount = 0;
            SetChain(0, false); ShowTurn(0);
            _left = seconds; _playing = false; ShowClock(1.0);
        }

        /// <summary>
        /// La linea del turno: scivola sotto chi deve muovere e, mentre l'avversario pensa, respira piano.
        /// Ogni chiamata sostituisce l'animazione precedente.
        /// </summary>
        async void ShowTurn(int piece)
        {
            if (_turnShown == piece && piece != 0) return;
            _turnShown = piece;
            bool foe = piece == Piece.Ai;
            _you.color = piece == Piece.Hum ? UiKit.Fg : UiKit.Muted;
            _foe.color = foe ? UiKit.Fg : UiKit.Muted;
            _turnLine.gameObject.SetActive(piece != 0);
            if (piece == 0) return;
            var rt = _turnLine.rectTransform;
            Vector2 p0 = rt.anchoredPosition, s0 = rt.sizeDelta; Color c0 = _turnLine.color;
            float x = foe ? FoeX : YouX, w = foe ? FoeW : YouW;
            Vector2 p1 = new Vector2(x + w * 0.5f, p0.y), s1 = new Vector2(w, s0.y); Color c1 = foe ? UiKit.Opp : UiKit.Me;
            for (float t = 0f; _turnShown == piece && rt != null; t += Anim.Dt)
            {
                float k = Anim.EaseOut(Mathf.Clamp01(t / 0.32f));
                rt.anchoredPosition = Vector2.LerpUnclamped(p0, p1, k);
                rt.sizeDelta = Vector2.LerpUnclamped(s0, s1, k);
                _turnLine.color = UiKit.Alpha(Color.Lerp(c0, c1, k), foe && t > 0.32f ? 0.675f + 0.325f * Mathf.Cos((t - 0.32f) * 4f) : 1f);
                if (!foe && t >= 0.32f) return;
                await Task.Yield();
            }
        }

        void ShowClock(double speed)
        {
            double t = Math.Max(0.0, _left);
            _clock.text = t < 10.0 ? (Math.Floor(t * 10.0) / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                   : (int)t / 60 + ":" + ((int)t % 60).ToString("00");
            _clock.color = t < 10.0 ? UiKit.Red : speed > 1.0 ? UiKit.Bonus : UiKit.Fg;
        }

        void SetChain(int chain, bool pop)
        {
            _chainPill.gameObject.SetActive(chain >= 2);
            _chainText.text = T("Chain ×{0}", chain);
            if (pop && chain >= 2) Anim.Pop(_chainPill.transform, 1.2f, 0.25f);
        }

        /// <summary>Banner degli eventi: conto alla rovescia, Turbo in corso.</summary>
        void RefreshEvents()
        {
            var e = _cfg.Engine;
            App.Clear(_banners);
            var lines = new List<KeyValuePair<Sprite, string>>();
            int intruder = -1;
            foreach (var ev in e.Pending)
            {
                string when = Moves(Math.Max(1, ev.Remaining(e.Ply)));
                if (ev.Kind == EventKind.Gravity) lines.Add(Line(Icons.UpDown, T("Gravity in {0}", when)));
                else if (ev.Kind == EventKind.Turbo) lines.Add(Line(Icons.Fast, T("Turbo in {0}", when)));
                else
                {
                    intruder = EventScheduler.IntruderColumn(e.S, ev.Col);
                    lines.Add(Line(Icons.Diamond, T("Intruder in {0}", when)));
                }
            }
            if (e.ClockSpeed > 1.0) lines.Add(Line(Icons.Fast, T("Turbo · {0}", Moves(e.TurboUntilPly - e.Ply))));
            Board.SetIntruderColumn(intruder);
            int n = Math.Min(lines.Count, 2);
            float w = n == 0 ? 0f : (980f - (n - 1) * 16f) / n;
            for (int i = 0; i < n; i++)
            {
                var p = UiKit.At(UiKit.Card(_banners, "Banner", UiKit.Hex(0xF7F0E1), UiKit.Hex(0xE2CFA6)), i * (w + 16f), 0f, w, 68f);
                UiKit.At(UiKit.MakeIcon(p.transform, lines[i].Key, UiKit.Bonus), 20f, 16f, 36f, 36f);
                UiKit.At(UiKit.MakeLabel(p.transform, "Text", lines[i].Value, 30, UiKit.Bonus, TextAnchor.MiddleLeft, FontStyle.Bold), 72f, 2f, w - 88f, 64f);
            }
        }
        static KeyValuePair<Sprite, string> Line(Sprite s, string t) { return new KeyValuePair<Sprite, string>(s, t); }
        static string Moves(int n) { return n == 1 ? T("1 move") : T("{0} moves", n); }

        // ---- uscita ----

        public async void OnBack()
        {
            if (_confirming) return;
            if (!_playing || !_cfg.ConfirmExit || _stripCount == 0) { ExitRequested(); return; }
            _confirming = true;
            try
            {
                // l'orologio continua a scorrere: la conferma non e' una pausa
                string r = await _app.NewSheet().Title(T("Leave the game?"), UiKit.Fg)
                    .Text(T("A game in progress counts as a loss: you spend 1 energy. Your run stays saved."))
                    .Button("stay", T("Keep playing"), true).Button("leave", T("Leave"), false)
                    .ShowUntilAsync(() => !_playing, _ct);
                if (r == "leave") _abandon = true;
            }
            catch (OperationCanceledException) { }
            finally { _confirming = false; }
        }

        // ---- ciclo della partita ----

        async Task<int> WaitHumanAsync(CancellationToken ct)
        {
            var e = _cfg.Engine;
            _chosen = None; _waiting = true; _lastTick = 6;
            Board.SetInteractable(e.S, true);
            try
            {
                while (true)
                {
                    if (_abandon) return Abandon;
                    if (_chosen >= 0 && e.S.H[_chosen] < 6) return _chosen;
                    await Anim.Frame(ct);
                    _left -= Anim.Dt * e.ClockSpeed;
                    ShowClock(e.ClockSpeed);
                    if (_left <= 0.0) { _left = 0.0; return Timeout; }
                    int s = (int)Math.Ceiling(_left);
                    if (s < _lastTick) { _lastTick = s; _app.Sfx.Tick(); }
                }
            }
            finally { _waiting = false; Board.SetInteractable(e.S, false); }
        }

        Task<int> StartAi(int ply)
        {
            var snap = _cfg.Engine.Snapshot(); var plan = _cfg.Engine.Plan;      // copia presa qui, sul thread principale
            var rnd = new System.Random(_cfg.AiSeed + ply * 7919);
            return _app.AiLane.Run(an => MatchEngine.ChooseAiMove(an, snap, plan, rnd));
        }

        public async Task<MatchOutcome> PlayAsync(MatchConfig cfg, CancellationToken ct)
        {
            _cfg = cfg; _ct = ct; _abandon = false; _left = cfg.Seconds; _playing = true;
            var e = cfg.Engine; var o = new MatchOutcome();
            Board.SetState(e.S, Skin.From(_app.Save.Data.prog));
            Task<int> ai = null;
            try
            {
                RefreshEvents(); ShowClock(e.ClockSpeed);
                while (true)
                {
                    if (e.Turn == Piece.Hum)
                    {
                        ShowTurn(Piece.Hum);
                        int col = await WaitHumanAsync(ct);
                        if (col == Timeout) 
                        {
                            o.Result = MatchResult.Timeout;
                            if (cfg.SingleMove) await ShowGoodAsync(e.Snapshot(), o, ct);
                            break;
                        }
                        if (col == Abandon) { o.Result = MatchResult.Loss; o.Abandoned = true; break; }

                        var before = e.Snapshot();
                        var rep = e.Play(col, SpecialKind.None);
                        if (cfg.Record != null) cfg.Record.Add(col, SpecialKind.None);
                        _left += cfg.Increment;
                        ShowClock(e.ClockSpeed); App.Clear(_badge);
                        var rate = _app.RateLane.Run(an => an.Rate(before, col, SpecialKind.None, e.Plan.Depth, e.Plan.NodeBudget));
                        ai = e.Over || cfg.SingleMove ? null : StartAi(e.Ply);

                        await AnimateAsync(rep, 0, 1, () => rate.Status == TaskStatus.RanToCompletion && rate.Result.Cls == MoveClass.Brillante, ct);
                        var j = await Anim.Await(rate, ct);
                        ShowRating(j, o, rep.Steps[0]);
                        bool error = RatingUi.IsError(j.Cls);
                        if (error && !j.Estimated && cfg.RiscattoSource != null
                            && _app.Save.AddRiscatto(before.S, cfg.RiscattoSource)) o.NewRiscatti++;

                        if (error && (cfg.StopOnError || cfg.SingleMove))
                        {
                            await ShowGoodAsync(before, o, ct);
                            o.Result = MatchResult.Fail;
                            break;
                        }
                        if (cfg.SingleMove) { o.Result = MatchResult.Win; break; }
                        await AnimateAsync(rep, 1, rep.Steps.Count, null, ct);
                    }
                    else
                    {
                        ShowTurn(Piece.Ai);
                        if (ai == null) ai = StartAi(e.Ply);
                        float from = Time.unscaledTime;
                        int col = await Anim.Await(ai, ct);
                        ai = null;
                        await Anim.Wait(0.6f - (Time.unscaledTime - from), ct);
                        var rep = e.Play(col, SpecialKind.None);
                        if (cfg.Record != null) cfg.Record.Add(col, SpecialKind.None);
                        await AnimateAsync(rep, 0, rep.Steps.Count, null, ct);
                    }
                    if (e.Over) { o.Result = e.Result; break; }
                    RefreshEvents(); ShowClock(e.ClockSpeed);
                }
                o.SecondsLeft = _left;
                _playing = false;
                App.Clear(_banners); ShowTurn(0);
                await Anim.Wait(o.Result == MatchResult.Fail ? 1.1f : 0.6f, ct);
                return o;
            }
            finally { _playing = false; _waiting = false; ShowTurn(0); }
        }

        /// <summary>Evidenzia le colonne che conservavano l'esito migliore.</summary>
        async Task ShowGoodAsync(Position pos, MatchOutcome o, CancellationToken ct)
        {
            var plan = _cfg.Engine.Plan;
            var sc = await Anim.Await(_app.RateLane.Run(an => an.Scores(pos, Piece.Hum, plan.Depth, plan.NodeBudget)), ct);
            int best = int.MinValue;
            for (int c = 0; c < 7; c++) if (sc[c] != Solver.Illegal) best = Math.Max(best, sc[c]);
            o.GoodCols = new List<int>();
            for (int c = 0; c < 7; c++)
                if (sc[c] != Solver.Illegal && Judge.Sgn(sc[c]) == Judge.Sgn(best)) o.GoodCols.Add(c);
            Board.ShowGoodColumns(o.GoodCols);
        }

        async Task AnimateAsync(MoveReport rep, int from, int to, Func<bool> slow, CancellationToken ct)
        {
            for (int i = from; i < to; i++)
            {
                var s = rep.Steps[i];
                switch (s.Kind)
                {
                    case StepKind.Drop:
                        await Board.DropAsync(s.Col, s.Row, s.Piece, slow, ct);
                        break;
                    case StepKind.Intruder:
                        RefreshEvents();
                        _app.Sfx.Event();
                        await Board.DropAsync(s.Col, s.Row, s.Piece, null, ct);
                        break;
                    case StepKind.Flip:
                        _app.Sfx.Flip();
                        await Board.FlipAsync(ct);
                        break;
                    case StepKind.Announce:
                    case StepKind.Turbo:
                        _app.Sfx.Event();
                        RefreshEvents();
                        Anim.Pop(_banners, 1.06f, 0.35f);
                        break;
                    case StepKind.End:
                        if (s.Result == MatchResult.Win) _app.Sfx.Win(); else if (s.Result == MatchResult.Loss) _app.Sfx.Lose();
                        if (s.Cells != null) await Board.HighlightAsync(s.Cells, ct);
                        break;
                }
            }
        }

        void ShowRating(Judgement j, MatchOutcome o, Step drop)
        {
            int before = Combo.Chain(o.Moves);
            o.Moves.Add(j.Cls);
            int chain = Combo.Chain(o.Moves);
            var color = RatingUi.ColorOf(j.Cls);

            App.Clear(_badge);
            var seal = UiKit.At(RatingUi.Chip(_badge, j.Cls, j.Estimated), 0f, 0f, 68f, 68f);
            Anim.Stamp(seal.transform, 0.16f);
            UiKit.At(UiKit.MakeLabel(_badge, "Name", RatingUi.Name(j.Cls), 38, color, TextAnchor.MiddleLeft, FontStyle.Bold),
                     88f, 0f, 380f, 68f);

            const float step = 46.6f;                                     // 21 voti, il massimo per partita, stanno in una riga
            UiKit.At(RatingUi.Chip(_strip, j.Cls, j.Estimated), _stripCount * step, 2f, 40f, 40f);
            _stripCount++;

            SetChain(chain, chain > before);
            if (j.Cls == MoveClass.Brillante) { _app.Sfx.Brilliant(); Board.Brilliant(drop.Col, drop.Row); }
            else if (chain > before) _app.Sfx.Chain(chain);
            else if (RatingUi.IsError(j.Cls)) _app.Sfx.Break();
        }
    }
}
