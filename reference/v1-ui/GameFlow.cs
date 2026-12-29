using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>Schermate e flusso della catena: Home, pre-partita, partita, risultato, fine catena.</summary>
    public sealed class GameFlow
    {
        readonly MonoBehaviour _host;
        readonly IBackend _backend;
        readonly SaveStore _save;
        readonly GameRules _rules;

        RunState _run;
        Match _match;
        Ai _ai;
        bool _risk;
        bool _inputLocked;
        bool _hintShown;
        int _best;
        Action _modalAction;

        RectTransform _home, _runRoot, _pre, _play, _over, _modal;
        Text _homeBest, _homeBoard, _continueText;
        Text _lives, _level, _score, _streak;
        Text _chain, _preEyebrow, _preName, _preNote, _riskText;
        Text _status, _hintText;
        Text _mTitle, _mLeft, _mRight, _mTotal, _mNote, _mBtnText;
        Text _overScore, _overInfo, _overBoard;
        Button _continueBtn, _hintBtn, _riskBtn;
        BoardView _board;

        public GameFlow(MonoBehaviour host, IBackend backend, SaveStore save, GameRules rules)
        {
            _host = host; _backend = backend; _save = save; _rules = rules;
        }

        // ------------------------------------------------------------------ costruzione UI

        public void Build(Transform root)
        {
            var safe = UiKit.NewRect("SafeArea", root);
            Rect r = Screen.safeArea;
            safe.anchorMin = new Vector2(r.xMin / Screen.width, r.yMin / Screen.height);
            safe.anchorMax = new Vector2(r.xMax / Screen.width, r.yMax / Screen.height);
            safe.offsetMin = Vector2.zero; safe.offsetMax = Vector2.zero;

            BuildHome(safe);
            BuildRun(safe);
            BuildOver(safe);
            BuildModal(safe);
        }

        RectTransform NewScreen(Transform parent, string name)
        {
            var rt = UiKit.NewRect(name, parent);
            UiKit.Place(rt, 0, 0, 1, 1);
            return rt;
        }

        void BuildHome(Transform parent)
        {
            _home = NewScreen(parent, "Home");
            var title = UiKit.MakeLabel(_home, "Title", "Catena <color=#3EE6B4>4</color>", 150, UiKit.Fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(title.rectTransform, 0.05f, 0.70f, 0.95f, 0.84f);
            var tag = UiKit.MakeLabel(_home, "Tagline", "Una partita dopo l'altra.\nOgni avversario gioca meglio del precedente.", 40, UiKit.Muted, TextAnchor.UpperCenter);
            UiKit.Place(tag.rectTransform, 0.08f, 0.60f, 0.92f, 0.70f);

            Text t;
            var start = UiKit.MakeButton(_home, "Start", "Inizia la catena", UiKit.Me, UiKit.Ink, BeginRun, out t);
            UiKit.Place((RectTransform)start.transform, 0.08f, 0.46f, 0.92f, 0.55f);

            _continueBtn = UiKit.MakeButton(_home, "Continue", "Continua la catena", UiKit.Panel, UiKit.Fg, ContinueRun, out _continueText);
            UiKit.Place((RectTransform)_continueBtn.transform, 0.08f, 0.35f, 0.92f, 0.44f);

            _homeBest = UiKit.MakeLabel(_home, "Best", "Record: 0", 44, UiKit.Bonus, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(_homeBest.rectTransform, 0.08f, 0.27f, 0.92f, 0.33f);

            _homeBoard = UiKit.MakeLabel(_home, "Leaderboard", "", 36, UiKit.Muted, TextAnchor.UpperLeft);
            UiKit.Place(_homeBoard.rectTransform, 0.12f, 0.04f, 0.88f, 0.26f);
        }

        void BuildRun(Transform parent)
        {
            _runRoot = NewScreen(parent, "Run");

            var hud = UiKit.MakePanel(_runRoot, "Hud", UiKit.Panel, true);
            UiKit.Place(hud.rectTransform, 0.03f, 0.915f, 0.97f, 0.995f);
            _lives = UiKit.MakeLabel(hud.transform, "Lives", "Vite: 3", 40, UiKit.Me, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.Place(_lives.rectTransform, 0.04f, 0.1f, 0.30f, 0.9f);
            _level = UiKit.MakeLabel(hud.transform, "Level", "Livello 1", 40, UiKit.Fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(_level.rectTransform, 0.30f, 0.1f, 0.70f, 0.9f);
            _score = UiKit.MakeLabel(hud.transform, "Score", "0", 44, UiKit.Fg, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.Place(_score.rectTransform, 0.68f, 0.1f, 0.96f, 0.9f);

            _streak = UiKit.MakeLabel(_runRoot, "Streak", "", 34, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.Place(_streak.rectTransform, 0.05f, 0.875f, 0.95f, 0.915f);

            // --- pre-partita
            _pre = UiKit.NewRect("Pre", _runRoot);
            UiKit.Place(_pre, 0, 0, 1, 0.87f);
            _chain = UiKit.MakeLabel(_pre, "Chain", "", 52, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Place(_chain.rectTransform, 0.04f, 0.82f, 0.96f, 0.92f);
            var card = UiKit.MakePanel(_pre, "Opponent", UiKit.Panel, true);
            UiKit.Place(card.rectTransform, 0.06f, 0.45f, 0.94f, 0.78f);
            _preEyebrow = UiKit.MakeLabel(card.transform, "Eyebrow", "", 30, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.Place(_preEyebrow.rectTransform, 0.06f, 0.74f, 0.94f, 0.94f);
            _preName = UiKit.MakeLabel(card.transform, "Name", "", 84, UiKit.Fg, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.Place(_preName.rectTransform, 0.06f, 0.42f, 0.94f, 0.74f);
            _preNote = UiKit.MakeLabel(card.transform, "Note", "", 36, UiKit.Muted, TextAnchor.UpperLeft);
            UiKit.Place(_preNote.rectTransform, 0.06f, 0.08f, 0.94f, 0.40f);

            _riskBtn = UiKit.MakeButton(_pre, "Risk", "", UiKit.Panel, UiKit.Fg, ToggleRisk, out _riskText);
            UiKit.Place((RectTransform)_riskBtn.transform, 0.06f, 0.28f, 0.94f, 0.39f);
            Text t;
            var go = UiKit.MakeButton(_pre, "Go", "Gioca", UiKit.Me, UiKit.Ink, StartMatch, out t);
            UiKit.Place((RectTransform)go.transform, 0.06f, 0.12f, 0.94f, 0.23f);

            // --- partita
            _play = UiKit.NewRect("Play", _runRoot);
            UiKit.Place(_play, 0, 0, 1, 0.87f);
            _board = new BoardView(_host, _play, 138f);
            _board.Root.anchorMin = new Vector2(0.5f, 0.60f);
            _board.Root.anchorMax = new Vector2(0.5f, 0.60f);
            _board.Root.anchoredPosition = Vector2.zero;
            _board.ColumnClicked += OnColumn;
            _status = UiKit.MakeLabel(_play, "Status", "", 38, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Place(_status.rectTransform, 0.06f, 0.20f, 0.94f, 0.26f);
            _hintBtn = UiKit.MakeButton(_play, "Hint", "", UiKit.Panel, UiKit.Fg, OnHint, out _hintText);
            _hintText.text = "Suggerimento  −" + _rules.hintCost;
            UiKit.Place((RectTransform)_hintBtn.transform, 0.06f, 0.06f, 0.94f, 0.15f);
        }

        void BuildOver(Transform parent)
        {
            _over = NewScreen(parent, "Over");
            var title = UiKit.MakeLabel(_over, "Title", "Catena spezzata", 100, UiKit.Fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(title.rectTransform, 0.05f, 0.76f, 0.95f, 0.86f);
            var eyebrow = UiKit.MakeLabel(_over, "Eyebrow", "PUNTEGGIO FINALE", 34, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Place(eyebrow.rectTransform, 0.05f, 0.69f, 0.95f, 0.75f);
            _overScore = UiKit.MakeLabel(_over, "Score", "0", 170, UiKit.Bonus, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(_overScore.rectTransform, 0.05f, 0.54f, 0.95f, 0.69f);
            _overInfo = UiKit.MakeLabel(_over, "Info", "", 40, UiKit.Fg, TextAnchor.UpperCenter);
            UiKit.Place(_overInfo.rectTransform, 0.08f, 0.44f, 0.92f, 0.54f);
            _overBoard = UiKit.MakeLabel(_over, "Leaderboard", "", 36, UiKit.Muted, TextAnchor.UpperLeft);
            UiKit.Place(_overBoard.rectTransform, 0.12f, 0.20f, 0.88f, 0.43f);
            Text t;
            var again = UiKit.MakeButton(_over, "Again", "Nuova catena", UiKit.Me, UiKit.Ink, BeginRun, out t);
            UiKit.Place((RectTransform)again.transform, 0.08f, 0.07f, 0.92f, 0.17f);
        }

        void BuildModal(Transform parent)
        {
            var dim = UiKit.MakePanel(parent, "Modal", new Color(0.02f, 0.02f, 0.06f, 0.78f), false, true);
            _modal = dim.rectTransform;
            UiKit.Place(_modal, 0, 0, 1, 1);
            var sheet = UiKit.MakePanel(_modal, "Sheet", UiKit.Panel, true, true);
            UiKit.Place(sheet.rectTransform, 0.05f, 0.18f, 0.95f, 0.82f);
            _mTitle = UiKit.MakeLabel(sheet.transform, "Title", "", 66, UiKit.Me, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.Place(_mTitle.rectTransform, 0.06f, 0.86f, 0.94f, 0.97f);
            _mLeft = UiKit.MakeLabel(sheet.transform, "Rows", "", 38, UiKit.Fg, TextAnchor.UpperLeft);
            _mLeft.lineSpacing = 1.35f;
            UiKit.Place(_mLeft.rectTransform, 0.06f, 0.46f, 0.66f, 0.85f);
            _mRight = UiKit.MakeLabel(sheet.transform, "Values", "", 38, UiKit.Fg, TextAnchor.UpperRight, FontStyle.Bold);
            _mRight.lineSpacing = 1.35f;
            UiKit.Place(_mRight.rectTransform, 0.60f, 0.46f, 0.94f, 0.85f);
            _mTotal = UiKit.MakeLabel(sheet.transform, "Total", "", 90, UiKit.Bonus, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.Place(_mTotal.rectTransform, 0.06f, 0.33f, 0.94f, 0.45f);
            _mNote = UiKit.MakeLabel(sheet.transform, "Note", "", 36, UiKit.Muted, TextAnchor.UpperLeft);
            UiKit.Place(_mNote.rectTransform, 0.06f, 0.19f, 0.94f, 0.32f);
            var btn = UiKit.MakeButton(sheet.transform, "Ok", "", UiKit.Me, UiKit.Ink, OnModalButton, out _mBtnText);
            UiKit.Place((RectTransform)btn.transform, 0.06f, 0.04f, 0.94f, 0.17f);
            _modal.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ navigazione

        void ShowOnly(RectTransform screen)
        {
            _home.gameObject.SetActive(screen == _home);
            _runRoot.gameObject.SetActive(screen == _runRoot);
            _over.gameObject.SetActive(screen == _over);
            _modal.gameObject.SetActive(false);
        }

        public void ShowHome()
        {
            _best = _save.Best;
            _run = null; _match = null;
            ShowOnly(_home);
            _homeBest.text = "Record: " + Fmt(_best);
            RunState saved = _save.LoadRun();
            _continueBtn.gameObject.SetActive(saved != null);
            if (saved != null) _continueText.text = "Continua: livello " + saved.level + " · " + Fmt(saved.score) + " punti";
            LoadLeaderboard(_homeBoard);
        }

        void BeginRun()
        {
            _best = _save.Best;
            _run = RunState.New(_rules, _best);
            _save.SaveRun(_run);
            _backend.LogEvent("run_start", null);
            ShowPre();
        }

        void ContinueRun()
        {
            RunState saved = _save.LoadRun();
            if (saved == null) { BeginRun(); return; }
            _best = _save.Best;
            _run = saved;
            _run.startBest = _best;
            ShowPre();
        }

        void ShowPre()
        {
            _risk = false; _match = null; _inputLocked = false; _hintShown = false;
            ShowOnly(_runRoot);
            _pre.gameObject.SetActive(true);
            _play.gameObject.SetActive(false);
            LevelConfig lv = _rules.GetLevel(_run.level);
            _preEyebrow.text = "AVVERSARIO DEL LIVELLO " + _run.level;
            _preName.text = lv.name;
            _preNote.text = Describe(lv);
            UpdateRiskButton();
            RefreshChain();
            RefreshHud();
        }

        void ToggleRisk() { _risk = !_risk; UpdateRiskButton(); }

        void UpdateRiskButton()
        {
            _riskText.text = (_risk ? "Rischio: ATTIVO" : "Rischio: spento") + "\n" + "muove prima l'avversario · punti ×" + FmtNum(_rules.riskMultiplier);
            _riskText.fontSize = 36;
            _riskBtn.targetGraphic.color = _risk ? UiKit.Opp : UiKit.Panel;
        }

        static string Describe(LevelConfig l)
        {
            if (l.rnd >= 0.2f) return "Sbaglia spesso: approfittane.";
            if (l.rnd > 0f) return "Sbaglia ogni tanto, ma vede le minacce vicine.";
            if (l.depth < 9) return "Non sbaglia e calcola molte mosse avanti.";
            return "Calcola quasi tutta la partita. Serve un colpo che non vede.";
        }

        void RefreshChain()
        {
            int lo = Math.Max(1, _run.level - 2);
            var sb = new StringBuilder();
            for (int n = lo; n < lo + 6; n++)
            {
                if (n > lo) sb.Append("  —  ");
                if (n < _run.level) sb.Append("<color=#3EE6B4>").Append(n).Append("</color>");
                else if (n == _run.level) sb.Append("<color=#FF5B8D><b>").Append(n).Append("</b></color>");
                else sb.Append("<color=#A0A5D6>").Append(n).Append("</color>");
            }
            _chain.text = sb.ToString();
        }

        void RefreshHud()
        {
            LevelConfig lv = _rules.GetLevel(_run.level);
            _lives.text = "Vite: " + _run.lives;
            _level.text = "Livello " + _run.level + "\n" + lv.name;
            _score.text = Fmt(_run.score) + "\nPUNTI";
            string risk = _match != null && !_match.IsOver && _match.Risk ? "  ·  Rischio ×" + FmtNum(_rules.riskMultiplier) : "";
            _streak.text = "Serie " + _run.streak + "  ·  prossima vittoria ×" + FmtNum((float)Scoring.StreakMultiplier(_rules, _run.streak)) + risk;
            _hintBtn.interactable = _match != null && !_match.IsOver && _run.score >= _rules.hintCost;
        }

        void SetStatus(string text) { _status.text = text; }

        // ------------------------------------------------------------------ partita

        async void StartMatch()
        {
            try
            {
                int seed = Environment.TickCount ^ (_run.level * 7919);
                _match = new Match(_run.level, _risk, seed);
                _ai = new Ai(seed);
                _board.Clear();
                _pre.gameObject.SetActive(false);
                _play.gameObject.SetActive(true);
                _hintShown = false;
                RefreshHud();
                _backend.LogEvent("level_start", P("level", _run.level, "risk", _risk ? 1 : 0));
                if (_match.Turn == Side.Ai)
                {
                    _inputLocked = true; _board.SetInteractable(false);
                    await AiTurnAsync();
                }
                else Unlock("Tocca una colonna per far cadere il disco.");
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void Unlock(string status)
        {
            _inputLocked = false;
            _board.SetInteractable(true);
            SetStatus(status);
        }

        async void OnColumn(int col)
        {
            if (_match == null || _match.IsOver || _inputLocked || _match.Turn != Side.Human) return;
            try
            {
                MoveOutcome o = _match.PlayHuman(col);
                if (!o.Valid) return;
                _inputLocked = true;
                _board.SetInteractable(false);
                _board.ClearHint();
                _hintShown = false;
                await _board.DropAsync(o.Col, o.Row, Side.Human);
                if (_match.IsOver) { await FinishAsync(); return; }
                await AiTurnAsync();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        async Task AiTurnAsync()
        {
            SetStatus("L'avversario pensa…");
            float t0 = Time.realtimeSinceStartup;
            Board snapshot = _match.Board.Clone();
            AiSettings settings = _rules.AiFor(_match.Level);
            Ai ai = _ai;
            // La ricerca gira su un thread in background: nessun scatto nell'interfaccia
            int col = await Task.Run(() => ai.ChooseMove(snapshot, Side.Ai, settings));
            float wait = 0.55f - (Time.realtimeSinceStartup - t0);
            if (wait > 0f) await Task.Delay((int)(wait * 1000f));

            MoveOutcome o = _match.PlayAi(col);
            await _board.DropAsync(o.Col, o.Row, Side.Ai);
            if (_match.IsOver) { await FinishAsync(); return; }
            Unlock("Tocca una colonna.");
        }

        async void OnHint()
        {
            if (_match == null || _match.IsOver || _inputLocked || _hintShown || _match.Turn != Side.Human) return;
            if (!_run.TrySpendHint(_rules)) { SetStatus("Servono almeno " + _rules.hintCost + " punti."); return; }
            try
            {
                _inputLocked = true;
                _board.SetInteractable(false);
                SetStatus("Calcolo la mossa migliore…");
                RefreshHud();
                Board snapshot = _match.Board.Clone();
                var ai = new Ai(_match.Seed ^ 0x5EED);
                AiSettings settings = _rules.HintSettings();
                int col = await Task.Run(() => ai.ChooseMove(snapshot, Side.Human, settings));
                _match.HintsUsed++;
                _hintShown = true;
                _board.ShowHint(col);
                _save.SaveRun(_run);
                Unlock("Suggerimento: colonna " + (col + 1) + ".");
                RefreshHud();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ------------------------------------------------------------------ fine partita

        async Task FinishAsync()
        {
            _inputLocked = true;
            _board.SetInteractable(false);
            SetStatus("");
            bool decisive = _match.WinningCells != null;
            if (decisive) _board.Highlight(_match.WinningCells);
            await Task.Delay(decisive ? 1000 : 500);
            switch (_match.Result)
            {
                case MatchResult.Win: OnWin(); break;
                case MatchResult.Lose: OnLose(); break;
                default: OnDraw(); break;
            }
        }

        void OnWin()
        {
            int lvl = _run.level;
            int streakBefore = _run.streak;
            ScoreBreakdown b = Scoring.ForWin(_rules, lvl, _match.HumanMoves, _match.Blocks, _match.DoubleLine, _match.Risk, streakBefore);
            bool life = _run.ApplyWin(_rules, b);
            if (_run.score > _best) { _best = _run.score; _save.Best = _best; }
            _save.SaveRun(_run);
            _backend.LogEvent("level_end", P("level", lvl, "success", 1, "score", _run.score, "moves", _match.HumanMoves, "hints", _match.HintsUsed));
            SubmitScore();

            var left = new List<string>();
            var right = new List<string>();
            left.Add("Vittoria (100 × livello " + lvl + ")"); right.Add("+" + Fmt(b.Base));
            left.Add("Rapidità (" + _match.HumanMoves + " mosse)"); right.Add("+" + Fmt(b.Speed));
            if (b.BlockBonus > 0) { left.Add("Blocchi (" + _match.Blocks + ")"); right.Add("+" + Fmt(b.BlockBonus)); }
            if (b.DoubleLineBonus > 0) { left.Add("Doppia linea"); right.Add("+" + Fmt(b.DoubleLineBonus)); }
            if (_match.Risk) { left.Add("Rischio"); right.Add("×" + FmtNum((float)b.RiskMultiplier)); }
            if (b.StreakMultiplier > 1.0) { left.Add("Serie: " + streakBefore + " di fila"); right.Add("×" + FmtNum((float)b.StreakMultiplier)); }

            string note = (life ? "Hai guadagnato una vita. " : "") + "Prossimo: " + _rules.GetLevel(_run.level).name + ".";
            ShowModal("Livello " + lvl + " superato", UiKit.Me, left, right, "+" + Fmt(b.Total), note, "Livello " + _run.level, ShowPre);
        }

        void OnLose()
        {
            _run.ApplyLoss();
            _backend.LogEvent("level_end", P("level", _run.level, "success", 0, "score", _run.score, "moves", _match.HumanMoves, "hints", _match.HintsUsed));
            if (_run.IsOver)
                ShowModal("Partita persa", UiKit.Opp, null, null, "", "Era l'ultima vita.", "Vedi il risultato", ShowOver);
            else
            {
                _save.SaveRun(_run);
                ShowModal("Partita persa", UiKit.Opp, null, null, "", "Perdi una vita e la serie riparte da zero. Riprovi lo stesso livello.", "Riprova il livello", ShowPre);
            }
        }

        void OnDraw()
        {
            _run.ApplyDraw();
            _save.SaveRun(_run);
            ShowModal("Pareggio", UiKit.Fg, null, null, "", "Nessun punto e serie azzerata, ma non perdi vite. Si rigioca il livello.", "Rigioca", ShowPre);
        }

        void ShowModal(string title, Color titleColor, List<string> left, List<string> right, string total, string note, string button, Action action)
        {
            _mTitle.text = title; _mTitle.color = titleColor;
            _mLeft.text = left == null ? "" : string.Join("\n", left.ToArray());
            _mRight.text = right == null ? "" : string.Join("\n", right.ToArray());
            _mTotal.text = total;
            _mNote.text = note;
            _mBtnText.text = button;
            _modalAction = action;
            _modal.gameObject.SetActive(true);
            RefreshHud();
        }

        void OnModalButton()
        {
            _modal.gameObject.SetActive(false);
            Action a = _modalAction;
            _modalAction = null;
            if (a != null) a();
        }

        void ShowOver()
        {
            _save.ClearRun();
            ShowOnly(_over);
            bool record = _run.score > _run.startBest && _run.score > 0;
            _overScore.text = Fmt(_run.score);
            _overInfo.text = "Livelli superati: " + _run.cleared + "   ·   Record: " + Fmt(_best) + (record ? "\nNuovo record!" : "");
            _backend.LogEvent("run_end", P("score", _run.score, "levels", _run.cleared));
            SubmitScore();
            LoadLeaderboard(_overBoard);
        }

        // ------------------------------------------------------------------ rete

        async void SubmitScore()
        {
            if (_run == null || _run.score <= 0) return;
            try { await _backend.SubmitScoreAsync(_run.score, _run.cleared); }
            catch (Exception e) { Debug.LogWarning("Punteggio non inviato: " + e.Message); }
        }

        async void LoadLeaderboard(Text target)
        {
            target.text = "";
            try
            {
                List<ScoreEntry> list = await _backend.TopScoresAsync(5);
                if (target == null) return;
                var sb = new StringBuilder("CLASSIFICA\n");
                for (int i = 0; i < list.Count; i++)
                    sb.Append(i + 1).Append(".  ").Append(list[i].Name).Append("   ").Append(Fmt(list[i].Score)).Append("  (liv. ").Append(list[i].Levels).Append(")\n");
                if (list.Count == 0) sb.Append("Ancora nessun punteggio.");
                target.text = sb.ToString();
            }
            catch (Exception e) { Debug.LogWarning("Classifica non disponibile: " + e.Message); }
        }

        // ------------------------------------------------------------------ utilità

        static Dictionary<string, object> P(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static string Fmt(int n)
        {
            string s = Math.Abs(n).ToString(CultureInfo.InvariantCulture);
            for (int i = s.Length - 3; i > 0; i -= 3) s = s.Insert(i, ".");
            return n < 0 ? "-" + s : s;
        }

        static string FmtNum(float m)
        {
            return m.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
        }
    }
}
