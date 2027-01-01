using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Core;
using static Catena4.Core.Loc;

namespace Catena4.Game
{
    public sealed class MatchConfig
    {
        public MatchEngine Engine;
        public string Title, Goal;
        public double Seconds, Increment;   // Seconds 0 = senza orologio (Problemi e Riscatti: la difficolta' e' solo la posizione)
        public string RiscattoSource;   // "inf" | "puz"; null = non salvare gli errori
        public MatchRecord Record;      // da riempire (Infinity)
        public bool ConfirmExit;        // Infinity: uscire a partita iniziata la perde
        public int AiSeed;
        public bool Tools;              // Infinity: Annulla e Gravita' comprate nel negozio
        public bool OnlyBest;           // dropLoop: durante la partita si mostra il voto solo delle mosse migliori; il resto si scopre nella revisione
        public Master Master;           // sfida a un Maestro: ritratto e frasi sopra la tavola
        public Room Room; public int Game;   // sfida con un amico: le mosse dell'avversario arrivano dalla stanza
        public bool Review;             // Problemi e Riscatti: le mosse gia' fatte si possono rivedere anche durante
    }

    public sealed class MatchOutcome
    {
        public MatchResult Result;
        public readonly List<MoveClass> Moves = new List<MoveClass>();
        public double SecondsLeft;
        public int NewRiscatti;
        public bool Abandoned;
        public RoomCut Cut;             // sfida con un amico: chiusa per tempo, abbandono o collegamento perso
    }

    /// <summary>
    /// Schermata di gioco e ciclo della partita. Le regole stanno nel MatchEngine: qui si aspetta la scelta, si lanciano i calcoli
    /// sulle due corsie (voti e IA), si animano i passi e si mostra il voto.
    /// </summary>
    public sealed class MatchScreen
    {
        const int Timeout = -2, Abandon = -3, Undone = -4, Reviewed = -5, Closed = -6, None = -1;
        const double LateSeconds = 10.0;      // quanto si aspetta oltre lo zero dell'amico (rete lenta) prima di chiedere la vittoria per tempo
        const float ContentHeight = 1290f, YouX = 710f, YouW = 90f, FoeX = 830f, FoeW = 200f;

        public readonly RectTransform Root;
        public readonly BoardView Board;
        /// <summary>Uscita: decide il flusso (tornare alla Home, all'elenco...).</summary>
        public Action ExitRequested;

        readonly App _app;
        readonly Text _title, _clock, _score, _scoreLabel, _goal, _chainText, _you, _foe;
        readonly RectTransform _banners, _badge, _strip;
        readonly Image _chainPill, _turnLine;
        readonly Text _reviewText, _aheadText;

        // strumenti sotto la tavola, per ToolKind
        readonly Image[] _tools = new Image[Tools.Count], _toolIcons = new Image[Tools.Count];
        readonly Text[] _toolTexts = new Text[Tools.Count];
        bool _undoAsked, _armed, _reviewAsked;
        readonly Button _review, _ahead;    // indietro tra le mosse fatte; avanti si accende nella revisione, che sta allo stesso posto

        readonly RectTransform _masterBox;
        MasterView _master;
        MatchConfig _cfg;
        double _left, _foeLeft;
        readonly System.Diagnostics.Stopwatch _wall = new System.Diagnostics.Stopwatch();      // con un amico il tempo scorre anche se l'app va in secondo piano
        RoomCut _cut;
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

            var box = UiKit.NewRect("Content", Root);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f); box.sizeDelta = new Vector2(1080f, ContentHeight);
            box.anchoredPosition = new Vector2(0f, -20f);

            _clock = UiKit.At(UiKit.MakeLabel(box, "Clock", "", 100, UiKit.Fg, TextAnchor.MiddleLeft), 46f, 0f, 420f, 116f);
            _scoreLabel = UiKit.At(UiKit.MakeLabel(box, "ScoreLabel", "", 28, UiKit.Muted, TextAnchor.MiddleRight), 620f, 4f, 410f, 36f);
            _score = UiKit.At(UiKit.MakeLabel(box, "Score", "", 56, UiKit.Fg, TextAnchor.MiddleRight, FontStyle.Bold), 620f, 42f, 410f, 70f);
            _goal = UiKit.At(UiKit.MakeLabel(box, "Goal", "", 34, UiKit.Muted, TextAnchor.MiddleLeft), 50f, 122f, 600f, 46f);
            _masterBox = UiKit.At(UiKit.NewRect("Master", box), 50f, -10f, 980f, 270f);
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

            for (int i = 0; i < Tools.Count; i++)
            {
                var kind = (ToolKind)i;
                _tools[i] = UiKit.At(UiKit.Card(box, "Tool" + kind, UiKit.Panel, UiKit.Line), 50f + i * 498f, 1312f, 482f, 100f);
                UiKit.Tappable(_tools[i], () => OnTool(kind));
                _toolIcons[i] = UiKit.At(UiKit.MakeIcon(_tools[i].transform, kind == ToolKind.Undo ? Icons.Undo : Icons.UpDown, UiKit.Me), 28f, 26f, 48f, 48f);
                _toolTexts[i] = UiKit.At(UiKit.MakeLabel(_tools[i].transform, "Text", "", 34, UiKit.Fg, TextAnchor.MiddleLeft, FontStyle.Bold), 98f, 0f, 366f, 100f);
            }

            Text rt;
            _review = UiKit.At(UiKit.MakeAction(box, "ReviewLive", "", false, () => { if (_waiting && !_confirming) { app.Sfx.Tap(); _reviewAsked = true; } }, out rt), 50f, 1312f, 482f, 96f);
            _review.gameObject.SetActive(false); _reviewText = rt;
            _ahead = UiKit.At(UiKit.MakeAction(box, "Ahead", "", false, () => { }, out rt), 548f, 1312f, 482f, 96f);
            _ahead.gameObject.SetActive(false); _ahead.interactable = false; _aheadText = rt;

            Root.gameObject.SetActive(false);
        }

        // ---- barra e pannelli ----

        /// <summary>Prepara la schermata; score < 0 lo nasconde.</summary>
        public void Setup(string title, string goal, string scoreLabel, int score, double seconds)
        {
            _title.text = title; _goal.text = goal; _scoreLabel.text = scoreLabel; _score.text = score < 0 ? "" : App.Num(score); _score.color = UiKit.Fg;
            _you.text = T("You"); _foe.text = T("Opponent"); Board.Relabel();
            App.Clear(_banners); App.Clear(_badge); App.Clear(_strip); App.Clear(_masterBox); _master = null; _stripCount = 0;
            SetChain(0, false); ShowTurn(0);
            _left = seconds; _playing = false; ShowClock(1.0);
            // senza orologio l'obiettivo prende il suo posto
            bool timed = seconds > 0; _clock.gameObject.SetActive(timed);
            _goal.fontSize = _goal.resizeTextMaxSize = timed ? 34 : 54; _goal.color = timed ? UiKit.Muted : UiKit.Fg; UiKit.At(_goal, 50f, timed ? 122f : 98f, 640f, timed ? 46f : 74f);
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
            _clock.text = ClockText(t);
            _clock.color = t < 10.0 ? UiKit.Red : speed > 1.0 ? UiKit.Bonus : UiKit.Fg;
        }

        static string ClockText(double t)
        {
            return t < 10.0 ? (Math.Floor(t * 10.0) / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                   : (int)t / 60 + ":" + ((int)t % 60).ToString("00");
        }

        /// <summary>L'orologio dell'amico, in alto a destra al posto del punteggio. Tra una sua mossa e l'altra e' una stima.</summary>
        void ShowFoeClock(bool running)
        {
            double t = Math.Max(0.0, _foeLeft);
            _score.text = ClockText(t); _score.color = t < 10.0 ? UiKit.Red : running ? UiKit.Fg : UiKit.Muted;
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

        // ---- strumenti ----

        bool ToolReady(ToolKind k) { return k == ToolKind.Undo ? _cfg.Engine.CanUndo : _cfg.Engine.CanArm(SpecialKind.Gravity); }

        void RefreshTools()
        {
            bool show = _cfg != null && _cfg.Tools;
            bool steps = _cfg != null && _cfg.Review;
            _review.gameObject.SetActive(steps); _ahead.gameObject.SetActive(steps); _reviewText.text = T("Previous"); _aheadText.text = T("Next");
            _review.interactable = _waiting && _stripCount > 0;
            _reviewText.color = _stripCount > 0 ? UiKit.Fg : UiKit.Neutral; _aheadText.color = UiKit.Neutral;
            for (int i = 0; i < Tools.Count; i++)
            {
                _tools[i].gameObject.SetActive(show);
                if (!show) continue;
                var k = (ToolKind)i; int n = _app.Prog.ToolCount(k);
                bool on = k == ToolKind.Gravity && _armed, lit = on || (_waiting && n > 0 && ToolReady(k));
                _tools[i].color = on ? UiKit.Me : UiKit.Panel;
                _toolIcons[i].color = on ? UiKit.OnFill : lit ? UiKit.Me : UiKit.Neutral;
                _toolTexts[i].color = on ? UiKit.OnFill : lit ? UiKit.Fg : UiKit.Muted;
                _toolTexts[i].text = Tools.Name(k) + "  ×" + n;
            }
        }

        void OnTool(ToolKind k)
        {
            if (!_waiting || _confirming) return;
            _app.Sfx.Tap();
            if (_app.Prog.ToolCount(k) <= 0) { _app.Toast(T("None left: get more in the shop")); return; }
            if (!ToolReady(k)) { _app.Toast(T("Not available right now")); return; }
            if (k == ToolKind.Undo) { _undoAsked = true; return; }
            _armed = !_armed;
            if (_armed) _app.Toast(T("Drop a disc: the board flips after the reply"));
            RefreshTools();
        }

        /// <summary>Toglie l'ultima mossa del giocatore e la risposta, col loro voto. Il tempo passato non torna; una Gravita' appena usata si'.</summary>
        void ApplyUndo(MatchOutcome o)
        {
            var e = _cfg.Engine; bool gravity = e.UsedGravity;
            e.Undo();
            _app.Prog.UseTool(ToolKind.Undo);
            if (gravity && !e.UsedGravity) _app.Prog.ReturnTool(ToolKind.Gravity);
            if (_cfg.Record != null) _cfg.Record.AddUndo();
            _app.Save.Save(); _app.Log("tool_used", "id", "Undo");
            o.Moves.RemoveAt(o.Moves.Count - 1);
            _stripCount--; UnityEngine.Object.Destroy(_strip.GetChild(_strip.childCount - 1).gameObject);
            App.Clear(_badge); SetChain(Combo.Chain(o.Moves), false);
            Board.SetState(e.S, Skin.From(_app.Prog));
            RefreshEvents(); ShowClock(e.ClockSpeed);
        }

        /// <summary>Sconfitta sulla tavola con un Annulla disponibile: si puo' riprendere la mossa.</summary>
        async Task<bool> OfferUndoAsync(CancellationToken ct)
        {
            if (!_cfg.Tools || !_cfg.Engine.CanUndo || _app.Prog.ToolCount(ToolKind.Undo) <= 0) return false;
            _confirming = true;
            try
            {
                await Anim.Wait(0.6f, ct);
                return await _app.NewSheet().Title(T("Take it back?"), UiKit.Fg).Text(T("Take back your last move."))
                    .Button("undo", T("Undo") + "  ×" + _app.Prog.ToolCount(ToolKind.Undo), true).Button("decline", T("Accept defeat"), false).Peek().ShowAsync(ct) == "undo";
            }
            finally { _confirming = false; }
        }

        // ---- uscita ----

        public async void OnBack()
        {
            if (_confirming) return;
            if (!_playing || !_cfg.ConfirmExit || _stripCount == 0 && _cfg.Room == null) { ExitRequested(); return; }
            _confirming = true;
            try
            {
                // l'orologio continua a scorrere: la conferma non e' una pausa
                string r = await _app.NewSheet().Title(T("Leave the game?"), UiKit.Fg)
                    .Text(_cfg.Room != null ? T("If you leave now you lose the challenge.") : _cfg.Master != null ? T("If you leave now you lose this game.") : T("If you leave now you lose: back to level 1."))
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
            _chosen = None; _waiting = true; _lastTick = 6; _wall.Restart();
            _undoAsked = _armed = _reviewAsked = false; RefreshTools();
            Board.SetInteractable(e.S, true);
            try
            {
                while (true)
                {
                    if (_abandon) return Abandon;
                    if (_undoAsked) return Undone;
                    if (_reviewAsked) return Reviewed;
                    if (_chosen >= 0 && e.S.H[_chosen] < 6) return _chosen;
                    if (RoomClosed()) return Closed;
                    await Anim.Frame(ct);
                    if (_cfg.Seconds <= 0) continue;
                    _left -= Passed() * e.ClockSpeed;
                    ShowClock(e.ClockSpeed);
                    if (_left <= 0.0) { _left = 0.0; return Timeout; }
                    int s = (int)Math.Ceiling(_left);
                    if (s < _lastTick) { _lastTick = s; _app.Sfx.Tick(); }
                }
            }
            finally { _waiting = false; Board.SetInteractable(e.S, false); RefreshTools(); }
        }

        double Passed()
        {
            if (_cfg.Room == null) return Anim.Dt;
            double t = _wall.Elapsed.TotalSeconds; _wall.Restart(); return t;
        }

        /// <summary>La sfida si e' chiusa da fuori? Intanto si avvisa se manca il collegamento, mio o dell'amico.</summary>
        bool RoomClosed()
        {
            var room = _cfg.Room; if (room == null) return false;
            room.Watch(); _cut = room.Cut(_cfg.Game);
            _scoreLabel.text = !room.Connected ? T("You are offline…") : !room.FoeHere ? T("Opponent offline…") : "";
            return _cut != RoomCut.None;
        }

        /// <summary>Aspetta la mossa dell'amico. Se il suo tempo finisce e non arriva niente, si chiede al server la vittoria per tempo.</summary>
        async Task<int> WaitFoeAsync(CancellationToken ct)
        {
            var e = _cfg.Engine; var room = _cfg.Room; int col; double left;
            _wall.Restart();
            while (true)
            {
                if (_abandon) return Abandon;
                if (room.FoeMove(_cfg.Game, e.Ply, out col, out left))
                {
                    if (col > 6 || e.S.H[col] >= 6) { _cut = RoomCut.Lost; return Closed; }       // non e' la stessa partita
                    _foeLeft = left; ShowFoeClock(false); return col;
                }
                if (RoomClosed()) return Closed;
                await Anim.Frame(ct);
                _foeLeft -= Passed(); ShowFoeClock(true);
                if (_foeLeft < -LateSeconds) room.ClaimTime(_cfg.Game, e.Ply);
            }
        }

        Task<int> StartAi(int ply)
        {
            var snap = _cfg.Engine.Snapshot(); var plan = _cfg.Engine.Plan;      // copia presa qui, sul thread principale
            var rnd = new System.Random(_cfg.AiSeed + ply * 7919);
            return _app.AiLane.Run(an => MatchEngine.ChooseAiMove(an, snap, plan, rnd));
        }

        public async Task<MatchOutcome> PlayAsync(MatchConfig cfg, CancellationToken ct)
        {
            _cfg = cfg; _ct = ct; _abandon = false; _left = _foeLeft = cfg.Seconds; _playing = true; _cut = RoomCut.None;
            var e = cfg.Engine; var o = new MatchOutcome();
            Board.SetState(e.S, Skin.From(_app.Save.Data.prog));
            Task<int> ai = null;
            try
            {
                if (cfg.Master != null) { _master = new MasterView(_masterBox, cfg.Master, new System.Random(cfg.AiSeed)); _foe.text = T(cfg.Master.Name); }
                if (cfg.Room != null) { if (cfg.Room.FoeName != "") _foe.text = cfg.Room.FoeName; ShowFoeClock(false); }
                _armed = _undoAsked = false; RefreshTools();
                RefreshEvents(); ShowClock(e.ClockSpeed);
                while (true)
                {
                    if (e.Turn == Piece.Hum)
                    {
                        ShowTurn(Piece.Hum);
                        int col = await WaitHumanAsync(ct);
                        if (col == Timeout) { o.Result = MatchResult.Timeout; if (cfg.Room != null) { cfg.Room.TimeUp(cfg.Game, e.Ply); o.Cut = RoomCut.MeTime; } break; }
                        if (col == Closed) { CloseRoom(o); break; }
                        if (col == Abandon) { o.Result = MatchResult.Loss; o.Abandoned = true; break; }

                        if (col == Undone) { ApplyUndo(o); continue; }
                        if (col == Reviewed) { await ReviewScreen.ShowAsync(_app, e.History, true, ct); continue; }

                        var before = e.Snapshot();
                        var special = _armed && _app.Prog.UseTool(ToolKind.Gravity) ? SpecialKind.Gravity : SpecialKind.None;
                        if (special != SpecialKind.None) { _app.Save.Save(); _app.Log("tool_used", "id", "Gravity"); }
                        _armed = false; RefreshTools();
                        var rep = e.Play(col, special);
                        if (special != SpecialKind.None && e.Over) { _app.Prog.ReturnTool(ToolKind.Gravity); _app.Save.Save(); }   // partita finita prima del ribaltamento
                        if (cfg.Record != null) cfg.Record.Add(col, special);
                        _left += cfg.Increment;
                        if (cfg.Room != null) cfg.Room.Move(cfg.Game, e.Ply - 1, col, _left);
                        ShowClock(e.ClockSpeed); App.Clear(_badge);
                        var rate = _app.RateLane.Run(an => an.Rate(before, col, special, Progression.RateDepth, Progression.RateNodeBudget));
                        ai = e.Over || cfg.Room != null ? null : StartAi(e.Ply);

                        await AnimateAsync(rep, 0, 1, () => rate.Status == TaskStatus.RanToCompletion && rate.Result.Cls == MoveClass.Brillante, ct);
                        var j = await Anim.Await(rate, ct);
                        ShowRating(j, o, rep.Steps[0]);
                        bool error = RatingUi.IsError(j.Cls);
                        if (error && !j.Estimated && Analyzer.IsPlainEndgame(before) && special == SpecialKind.None && cfg.RiscattoSource != null
                            && _app.Save.AddRiscatto(before.S, cfg.RiscattoSource)) o.NewRiscatti++;

                        await AnimateAsync(rep, 1, rep.Steps.Count, null, ct);
                    }
                    else
                    {
                        ShowTurn(Piece.Ai);
                        int col;
                        if (cfg.Room != null)
                        {
                            col = await WaitFoeAsync(ct);
                            if (col == Abandon) { o.Result = MatchResult.Loss; o.Abandoned = true; break; }
                            if (col == Closed) { CloseRoom(o); break; }
                        }
                        else
                        {
                            if (ai == null) ai = StartAi(e.Ply);
                            float from = Time.unscaledTime;
                            col = await Anim.Await(ai, ct);
                            ai = null;
                            await Anim.Wait(0.6f - (Time.unscaledTime - from), ct);
                        }
                        var was = e.Snapshot();
                        var rep = e.Play(col, SpecialKind.None);
                        if (cfg.Record != null) cfg.Record.Add(col, SpecialKind.None);
                        await AnimateAsync(rep, 0, rep.Steps.Count, null, ct);
                        if (_master != null) JudgeMaster(was, col, e.Ply / 2, ct);
                    }
                    if (e.Over && e.Result == MatchResult.Loss && await OfferUndoAsync(ct)) { ApplyUndo(o); continue; }
                    if (e.Over) { o.Result = e.Result; break; }
                    RefreshEvents(); ShowClock(e.ClockSpeed);
                }
                o.SecondsLeft = _left;
                _playing = false;
                App.Clear(_banners); ShowTurn(0);
                await Anim.Wait(0.6f, ct);
                return o;
            }
            finally { _playing = false; _waiting = false; ShowTurn(0); }
        }

        void CloseRoom(MatchOutcome o)
        {
            o.Cut = _cut; bool won = _cut == RoomCut.FoeLeft || _cut == RoomCut.FoeTime;
            o.Result = won ? MatchResult.Win : _cut == RoomCut.MeTime ? MatchResult.Timeout : MatchResult.Loss;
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
                        if (s.Kind == StepKind.Announce && s.Event.Kind == EventKind.Turbo) await ExplainTurboAsync(ct);
                        break;
                    case StepKind.End:
                        if (s.Result == MatchResult.Win) _app.Sfx.Win(); else if (s.Result == MatchResult.Loss) _app.Sfx.Lose();
                        if (s.Cells != null) await Board.HighlightAsync(s.Cells, ct);
                        break;
                }
            }
        }

        /// <summary>Il primo Turbo si spiega quando viene annunciato. L'orologio e' fermo: scorre solo mentre si aspetta la mossa del giocatore.</summary>
        async Task ExplainTurboAsync(CancellationToken ct)
        {
            if (_app.Save.Data.turboSeen) return;
            _confirming = true;
            try
            {
                await Anim.Wait(0.5f, ct);
                await _app.NewSheet().Title("Turbo", UiKit.Bonus)
                    .Text(T("It starts in {0} moves. Then, for 6 moves, your clock runs twice as fast. Think ahead now.", EventScheduler.LeadPlies))
                    .Button("gotit", T("Got it"), true).ShowAsync(ct);
                _app.Save.Data.turboSeen = true; _app.Save.Save();
            }
            finally { _confirming = false; }
        }

        /// <summary>Vota la mossa del Maestro in sottofondo, solo quando potrebbe parlare: la frase accompagna davvero una mossa tra le migliori.</summary>
        async void JudgeMaster(Position before, int col, int move, CancellationToken ct)
        {
            var master = _master; if (!master.Ready(move)) return;
            try
            {
                var j = await Anim.Await(_app.RateLane.Run(an => an.Rate(before, Piece.Ai, col, SpecialKind.None, Progression.RateExactNodes, Progression.RateDepth, Progression.RateNodeBudget)), ct);
                if (_master == master) master.Judged(move, j.Cls);
            }
            catch (OperationCanceledException) { }
        }

        void ShowRating(Judgement j, MatchOutcome o, Step drop)
        {
            int before = Combo.Chain(o.Moves);
            o.Moves.Add(j.Cls);
            int chain = Combo.Chain(o.Moves);
            var color = RatingUi.ColorOf(j.Cls);

            App.Clear(_badge);
            bool show = !_cfg.OnlyBest || j.Cls == MoveClass.Migliore || j.Cls == MoveClass.Brillante;      // i suoni invece restano per tutti
            if (show)
            {
                var seal = UiKit.At(RatingUi.Chip(_badge, j.Cls, j.Estimated), 0f, 0f, 68f, 68f);
                Anim.Stamp(seal.transform, 0.16f);
                UiKit.At(UiKit.MakeLabel(_badge, "Name", RatingUi.Name(j.Cls), 38, color, TextAnchor.MiddleLeft, FontStyle.Bold),
                         88f, 0f, 380f, 68f);
            }

            const float step = 46.6f;                                     // 21 voti, il massimo per partita, stanno in una riga
            UiKit.At(show ? RatingUi.Chip(_strip, j.Cls, j.Estimated) : UiKit.MakeIcon(_strip, UiKit.Circle, UiKit.Line), _stripCount * step, 2f, 40f, 40f);
            _stripCount++;

            SetChain(chain, chain > before);
            if (j.Cls == MoveClass.Brillante) { _app.Sfx.Brilliant(); Board.Brilliant(drop.Col, drop.Row); }
            else if (chain > before) _app.Sfx.Chain(chain);
            else if (RatingUi.IsError(j.Cls)) _app.Sfx.Break();
        }
    }
}
