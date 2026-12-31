using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Catena4.Backend;
using Catena4.Core;
using static Catena4.Core.Loc;
using Catena4.Notifications;

namespace Catena4.Game
{
    /// <summary>I flussi delle modalita': Infinity, Problemi (anche quello del giorno), Riscatti. Regole e premi vengono dal Core.</summary>
    public sealed class Flows
    {
        readonly App _app;
        readonly System.Random _seeds = new System.Random();
        public Flows(App app) { _app = app; }

        PlayerSave Data { get { return _app.Save.Data; } }

        // ================================================================ Infinity

        /// <summary>Un tocco e si gioca: riprende la serie in corso o ne comincia una.</summary>
        public async Task InfinityPlayAsync(CancellationToken ct)
        {
            await _app.EnsureNickAsync(ct);
            var run = _app.Save.LoadRun() ?? StartRun();
            _app.ShowMatch(_app.Home);
            float started = Time.realtimeSinceStartup;
            while (true)
            {
                var plan = Progression.Plan(run.Level);
                int level = run.Level, streak = run.Streak, seed = _seeds.Next();
                var engine = new MatchEngine(plan, seed);
                _app.Match.Setup(T("Level {0}", level), "", "", run.Score, plan.TotalSeconds);
                var record = new MatchRecord { Level = level, Seed = seed, HumanFirst = plan.HumanFirst };
                var job = new ReviewJob(_app.ReviewLane, engine.History, ct);      // la revisione si calcola gia' mentre si gioca
                var o = await _app.Match.PlayAsync(new MatchConfig
                {
                    Engine = engine, Seconds = plan.TotalSeconds, Increment = plan.Increment, ConfirmExit = true, Tools = true, OnlyBest = true,
                    RiscattoSource = "inf", Record = record, AiSeed = _seeds.Next(),
                }, ct);

                var ls = run.Finish(o.Moves, o.Result, o.SecondsLeft);
                _app.Prog.MatchFinished(o.Moves, o.Result, engine.GravityHappened);
                _app.Prog.CountFeats(engine, o.Moves, o.SecondsLeft);
                int gems = ls.Cleared ? _app.Prog.LevelCleared(level) : 0;
                if (ls.Cleared && ls.Total > Data.runRecordScore) { Data.runRecordScore = ls.Total; Data.runRecord = JsonUtility.ToJson(record); }
                Debug.Log("[Catena4] livello " + level + " " + o.Result + " · IA max " + (int)_app.AiLane.MaxMs + " ms · voti max " + (int)_app.RateLane.MaxMs + " ms");

                if (!run.IsOver)
                {
                    _app.Save.SaveRun(run); _app.Commit();
                    string next;
                    while ((next = await LevelSheetAsync(o, ls, run, level, streak, gems, engine.History.Count > 0, ct)) == "review") await ReviewAsync(engine, ct, job);
                    job.Stop();
                    if (next == "home") { _app.Home(); return; }
                    continue;
                }
                bool again = await RunEndAsync(run, o, ls, engine, job, Time.realtimeSinceStartup - started, ct); job.Stop();
                if (!again) { _app.Home(); return; }
                run = StartRun(); started = Time.realtimeSinceStartup;
            }
        }

        RunState StartRun()
        {
            Data.runRecord = ""; Data.runRecordScore = 0;
            var run = new RunState();
            _app.Save.SaveRun(run);
            return run;
        }

        /// <summary>Livello superato o patta: la serie continua.</summary>
        Task<string> LevelSheetAsync(MatchOutcome o, LevelScore ls, RunState run, int level, int streak, int gems, bool review, CancellationToken ct)
        {
            var s = _app.NewSheet().Title(ls.Cleared ? T("Level cleared") : T("Draw"), ls.Cleared ? UiKit.Me : UiKit.Bonus).Moves(o.Moves)
                .Row(T("Accuracy"), ls.Accuracy + "%", UiKit.Fg);
            var notes = new List<string>();
            if (ls.Cleared)
            {
                s.Row(T("Move points"), "+" + (ls.MovePoints - Math.Min(ls.ComboBonus, ls.MovePoints)), UiKit.Me);
                if (ls.ComboBonus > 0) s.Row(T("Chain ×{0}", ls.MaxChain), "+" + Math.Min(ls.ComboBonus, ls.MovePoints), UiKit.Me);
                s.Row(T("Level {0}", level), "+" + ls.Base, UiKit.Me).Row(T("Time bonus"), "+" + ls.TimeBonus, UiKit.Me);
                if (ls.Multiplier > 1.0) s.Row(T("Win streak"), "×" + ls.Multiplier.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), UiKit.Bonus);
                s.Counter(T("Total"), 0, ls.Total, "", UiKit.Fg);
            }
            else notes.Add(T("A draw: play the level again."));
            if (gems > 0) notes.Add(T("+{0} gems.", gems));
            AddSaved(notes, o);
            if (notes.Count > 0) s.Text(string.Join(" ", notes.ToArray()));
            s.Button("next", ls.Cleared ? T("Level {0}", run.Level) : T("Replay level"), true);
            if (review) s.Button("review", T("Review"), false);
            return s.Button("home", T("Home"), false).Peek().ShowAsync(ct);
        }

        /// <summary>Com'e' andata e come poteva andare, mossa per mossa. Poi si torna alla scheda del risultato.</summary>
        Task ReviewAsync(MatchEngine engine, CancellationToken ct, ReviewJob job = null)
        {
            _app.Log("review_open");
            return ReviewScreen.ShowAsync(_app, engine.History, false, ct, job);
        }

        static void AddSaved(List<string> notes, MatchOutcome o)
        {
            if (o.NewRiscatti > 0) notes.Add(o.NewRiscatti == 1 ? T("1 mistake saved to Redemption.") : T("{0} mistakes saved to Redemption.", o.NewRiscatti));
        }

        /// <summary>Sconfitta: la serie e' finita. I record si salvano subito, prima di mostrare la scheda. Ritorna true per ricominciare.</summary>
        async Task<bool> RunEndAsync(RunState run, MatchOutcome o, LevelScore ls, MatchEngine engine, ReviewJob job, float seconds, CancellationToken ct)
        {
            var hint = Records.Hint(run.Score, _app.Save.Best);
            bool level = run.Cleared > _app.Save.BestLevels, record = hint.NewRecord || level;
            if (hint.NewRecord)
            {
                _app.Save.Best = run.Score;
                if (!string.IsNullOrEmpty(Data.runRecord)) Data.lastRecord = Data.runRecord;
            }
            if (level) _app.Save.BestLevels = run.Cleared;
            _app.Save.ClearRun(); _app.Commit();
            if (record) _app.SubmitScore();
            _app.Log("infinity_end", "levels", run.Cleared, "score", run.Score, "seconds", (int)seconds);

            if (record) { _app.Confetti(); _app.Sfx.Brilliant(); }
            string title = record ? T("New record!") : o.Abandoned ? T("Game abandoned") : o.Result == MatchResult.Timeout ? T("Time's up") : T("Defeat");
            while (true)
            {
                var s = _app.NewSheet().Title(title, record ? UiKit.Bonus : UiKit.Red).Moves(o.Moves)
                    .Row(T("Level reached"), run.Level.ToString(), level ? UiKit.Bonus : UiKit.Fg)
                    .Counter(T("Score"), 0, run.Score, "", hint.NewRecord ? UiKit.Bonus : UiKit.Fg)
                    .Row(T("Highest level"), _app.Save.TopLevel.ToString(), UiKit.Fg)
                    .Row(T("Highest score"), App.Num(_app.Save.Best), UiKit.Fg);
                if (!record && Records.IsClose(hint)) s.Text(hint.Missing == 0 ? T("You matched your record") : T("{0} points short of your record", App.Num(hint.Missing)), UiKit.Bonus, 40);
                var notes = new List<string>(); AddSaved(notes, o);
                if (notes.Count > 0) s.Text(notes[0]);
                s.Button("again", T("One more"), true);
                if (engine.History.Count > 0) s.Button("review", T("Review"), false);
                string choice = await s.Button("home", T("Home"), false).Peek().ShowAsync(ct);
                if (choice != "review") return choice == "again";
                await ReviewAsync(engine, ct, job);
            }
        }

        // ================================================================ Maestri

        /// <summary>Sfida a un Maestro: comincia il giocatore, senza orologio, eventi o strumenti. Battendolo si apre il successivo.</summary>
        public async Task MasterAsync(int index, CancellationToken ct)
        {
            await _app.EnsureNickAsync(ct);
            _app.ShowMatch(_app.Masters);
            while (true)
            {
                var m = Masters.All[index];
                var engine = new MatchEngine(Masters.Plan(m), _seeds.Next());
                _app.Match.Setup(T(m.Name), "", "", -1, 0);
                var job = new ReviewJob(_app.ReviewLane, engine.History, ct);
                var o = await _app.Match.PlayAsync(new MatchConfig { Engine = engine, Master = m, ConfirmExit = true, OnlyBest = true, RiscattoSource = "mas", AiSeed = _seeds.Next() }, ct);
                if (o.Abandoned) { job.Stop(); _app.Masters(); return; }

                bool won = o.Result == MatchResult.Win, first = won && !_app.Prog.MastersBeaten.Contains(m.Id); int gems = won ? _app.Prog.MasterBeaten(m) : 0;
                _app.Commit(); _app.Log("master_end", "id", m.Id, "won", won ? 1 : 0);
                if (first) { _app.Confetti(); _app.Sfx.Brilliant(); }
                bool last = index == Masters.All.Length - 1, open = !last && Masters.Open(_app.Prog, index + 1);
                string choice;
                while (true)
                {
                    var s = _app.NewSheet().Space(200f, (box, w) => UiKit.At(UiKit.MakeIcon(box, MasterView.Portrait(m.Id), Color.white), 0f, 0f, 200f, 200f))
                        .Title(won ? T("You beat {0}", T(m.Name)) : o.Result == MatchResult.Draw ? T("Draw") : T("{0} wins", T(m.Name)), won ? UiKit.Me : o.Result == MatchResult.Draw ? UiKit.Bonus : UiKit.Red);
                    if (gems > 0) s.Row(T("Reward"), T("+{0} gems", gems), UiKit.Violet);
                    if (first) { if (last) s.Text(T("You have beaten all the Masters."), UiKit.Fg, 36); else s.Row(T("Next Master"), T(Masters.All[index + 1].Name), UiKit.Fg); }
                    var notes = new List<string>(); AddSaved(notes, o); if (notes.Count > 0) s.Text(notes[0]);
                    if (won && open) s.Button("next", T("Challenge {0}", T(Masters.All[index + 1].Name)), true);
                    s.Button("again", T("Rematch"), !(won && open)).Button("review", T("Review"), false);
                    choice = await s.Button("back", T("Masters"), false).Peek().ShowAsync(ct);
                    if (choice != "review") break;
                    await ReviewAsync(engine, ct, job);
                }
                job.Stop();
                if (choice == "back") { _app.Masters(); return; }
                if (choice == "next") index++;
            }
        }

        // ================================================================ Problemi

        public static string GoalOf(PuzzleEntry p) { return p.k == "w" ? T("Win in {0} moves", p.n) : T("Hold the draw"); }

        public int DailyIndex { get { return Daily.PuzzleIndex(_app.Puzzles, _app.Today); } }

        public Task DailyAsync(CancellationToken ct) { return PuzzleAsync(DailyIndex, _app.Today, ct); }

        /// <summary>Un problema dopo l'altro. dailyDay >= 0: e' il problema di quel giorno.</summary>
        public async Task PuzzleAsync(int index, int dailyDay, CancellationToken ct)
        {
            await _app.EnsureNickAsync(ct);
            while (true)
            {
                bool daily = dailyDay >= 0;
                var p = _app.Puzzles[index];
                Action exit = daily ? (Action)_app.Home : () => _app.PuzzleList(PuzzlePath.League(p));
                _app.ShowMatch(exit);
                var start = State.FromMoves(p.m);
                _app.Match.Setup(daily ? T("Today") : T("Puzzle {0}", index + 1), GoalOf(p), "", -1, 0);
                if (daily) _app.Log("daily_started");
                var engine = MatchEngine.FromPosition(start, _seeds.Next(), false);
                var o = await _app.Match.PlayAsync(new MatchConfig
                {
                    Engine = engine, Review = true, AiSeed = _seeds.Next(),            // si gioca fino alla fine: un errore non chiude, si fallisce solo perdendo
                }, ct);

                int stars = PuzzleRating.StarsOf(o.Moves, p.k == "w", o.Result); bool solved = stars > 0;
                if (!solved && !o.Abandoned && _app.Save.AddRiscatto(start, "puz", index + 1)) o.NewRiscatti++;
                bool wasSolved = daily ? _app.Prog.DailyDone(dailyDay) : _app.Save.Stars(index) > 0;
                // un problema gia' risolto si rigioca per le stelle: non muove il rating, che altrimenti salirebbe all'infinito
                PuzzleOutcome? rating = null;
                if (!wasSolved)
                {
                    bool rated = Data.ratedPuzzle != index + 1;          // conta il primo tentativo: riprovare non costa
                    var outcome = _app.Prog.PuzzleFinished(p, solved, stars, rated);
                    if (rated) rating = outcome;
                    Data.ratedPuzzle = index + 1;
                }
                // il problema del giorno e' a parte: non apre ne' segna niente sul percorso, che va in ordine
                if (solved && !daily) _app.Save.SetStars(index, stars);
                bool step = solved && !wasSolved && !daily; int pathGems = step ? _app.Prog.PathAdvanced(index + 1) : 0;
                _app.Log("puzzle_end", "tier", p.t, "solved", solved ? 1 : 0, "stars", stars);

                DailyReward? reward = null;
                if (daily && solved && !_app.Prog.DailyDone(dailyDay))
                {
                    var rw = _app.Prog.DailySolved(dailyDay, stars);
                    reward = rw;
                    Data.dailyShareDay = dailyDay;
                    Data.dailyShare = Daily.ShareText(dailyDay, o.Moves, true, stars, rw.Streak);
                    _app.Log("daily_solved", "stars", stars, "streak", rw.Streak);
                    if (rw.Change == StreakChange.ShieldUsed) { _app.Log("shield_used"); _app.Toast(T("A shield saved your streak")); }
                }
                _app.Commit();
                if (solved) _app.Sfx.Win(); else _app.Sfx.Lose();
                string why = stars > 1 ? null : await WhyAsync(engine, o, ct);

                int next = PuzzlePath.Next(Data.puzzleStars);
                if (next == index) next = -1;                          // non superato: si riprova questo
                if (step) { await Anim.Wait(0.5f, ct); await PathView.ShowAsync(_app.Overlay, index, PuzzlePath.League(p), pathGems, Skin.From(_app.Prog), _app.Sfx, ct); }
                int opened = step && next >= 0 && PuzzlePath.League(_app.Puzzles[next]) != PuzzlePath.League(p) ? PuzzlePath.League(_app.Puzzles[next]) : 0;
                string choice;
                while (true)
                {
                    choice = await PuzzleSheetAsync(o, why, solved, stars, rating, reward, daily, next, opened, pathGems, engine.History.Count > 0, ct);
                    if (choice != "share" && choice != "review") break;
                    if (choice == "share") _app.Share(Data.dailyShare); else await ReviewAsync(engine, ct);
                    rating = null;                                     // riaprendo la scheda il numero non riparte
                }
                if (solved) await OfferRemindersAsync(ct);
                if (choice == "retry") continue;
                if (choice == "next") { index = next; dailyDay = -1; continue; }
                exit(); return;
            }
        }

        Task<string> PuzzleSheetAsync(MatchOutcome o, string why, bool solved, int stars, PuzzleOutcome? rating, DailyReward? reward, bool daily, int next, int opened, int pathGems, bool review, CancellationToken ct)
        {
            var s = _app.NewSheet().Title(!solved ? T("Defeat") : o.Result == MatchResult.Draw && stars == 1 ? T("Draw") : T("Solved"), solved ? UiKit.Me : UiKit.Red);
            if (solved) s.Stars(stars);
            s.Moves(o.Moves);
            if (opened > 0) s.Text(T("Unlocked: {0}", PuzzlePath.LeagueName(opened)), PathView.ColorOf(opened), 44);
            if (pathGems > 0) s.Row(T("Stage complete"), T("+{0} gems", pathGems), UiKit.Violet);
            if (why != null) s.Text(why, UiKit.Fg, 34);
            if (rating.HasValue)
            {
                var r = rating.Value; int d = r.RatingAfter - r.RatingBefore;
                s.Counter(T("Rating ({0})", (d >= 0 ? "+" : "−") + Math.Abs(d)), r.RatingBefore, r.RatingAfter, "", d >= 0 ? UiKit.Me : UiKit.Red);
                if (r.RankAfter != r.RankBefore) s.Row(T("Rank"), r.RankAfter, d > 0 ? UiKit.Bonus : UiKit.Fg);
            }
            if (reward.HasValue)
                s.Row(T("Days in a row"), reward.Value.Streak.ToString(), UiKit.Bonus).Row(T("Gems"), "+" + reward.Value.Gems, UiKit.Violet);
            if (o.NewRiscatti > 0) s.Text(T("Puzzle saved to Redemption."));
            if (!solved) s.Button("retry", T("Try again"), true);
            else if (daily && Data.dailyShareDay == _app.Today) s.Button("share", T("Share"), true);
            if (next >= 0) s.Button("next", daily ? T("Another puzzle") : T("Next puzzle"), solved && !daily);
            if (solved && stars < 3 && !daily) s.Button("retry", T("Try again"), false);       // per le stelle che mancano
            if (review) s.Button("review", T("Review"), false);
            return s.Button("back", daily ? T("Home") : T("All puzzles"), false).Peek().ShowAsync(ct);
        }

        /// <summary>Perche' la mossa che ha rovinato l'esito e' sbagliata: la stessa spiegazione, esatta, della revisione. Con piu' errori, l'ultimo.</summary>
        async Task<string> WhyAsync(MatchEngine engine, MatchOutcome o, CancellationToken ct)
        {
            int wrong = o.Moves.FindLastIndex(RatingUi.IsError);
            if (wrong < 0) return null;
            var move = engine.History.FindAll(m => m.Mover == Piece.Hum)[wrong];
            if (move.Review == null) move.Review = await Anim.Await(_app.RateLane.Run(an => Reviewer.Analyze(an, move)), ct);
            return move.Review == null || move.Review.J.Estimated ? o.GoodCols == null ? null : GoodText(o.GoodCols) : move.Review.Why();
        }

        static string GoodText(List<int> cols)
        {
            var names = new List<string>(); foreach (int c in cols) names.Add((c + 1).ToString());
            return T(cols.Count == 1 ? "The right move was column {0}." : "The right moves were columns {0}.", string.Join(", ", names.ToArray()));
        }

        /// <summary>Promemoria: si propone una volta sola, dopo il primo problema risolto. Il permesso di sistema si chiede solo a chi dice si'.</summary>
        async Task OfferRemindersAsync(CancellationToken ct)
        {
            if (Data.remindersAsked) return;
            Data.remindersAsked = true; _app.Save.Save();
            string r = await _app.NewSheet().Title(T("Want a reminder?"), UiKit.Fg)
                .Text(T("At most one a day, at {0}:00, and only if today's puzzle is still waiting. You can change the time in settings.", Data.reminderHour))
                .Button("yes", T("Yes, remind me"), true).Button("no", T("No, thanks"), false).ShowAsync(ct);
            if (r != "yes") return;
            Data.reminders = true;
            Reminders.RequestPermission();
            _app.Commit();
        }

        // ================================================================ Riscatti

        /// <summary>Le posizioni salvate hanno un voto esatto: l'obiettivo e' il miglior esito ancora possibile (vittoria o patta).</summary>
        async Task<bool> CanWinAsync(Position pos, CancellationToken ct)
        {
            var sc = await Anim.Await(_app.RateLane.Run(an => an.Scores(pos, Piece.Hum, Progression.RateDepth, Progression.RateNodeBudget)), ct);
            foreach (int v in sc) if (v != Solver.Illegal && Judge.Sgn(v) > 0) return true;
            return false;
        }

        /// <summary>Ogni errore si rigioca fino alla fine, ma qui una mossa che peggiora l'esito chiude il tentativo: serve a rifare bene proprio quella.</summary>
        public async Task RiscattiAsync(CancellationToken ct)
        {
            await _app.EnsureNickAsync(ct);
            _app.ShowMatch(_app.Riscatti);
            int index = 0;
            while (Data.riscatti.Count > 0)
            {
                if (index >= Data.riscatti.Count) index = 0;
                var r = Data.riscatti[index];
                var start = State.FromGrid(r.g, r.gg);
                var engine = MatchEngine.FromPosition(start, _seeds.Next(), false);
                var puzzle = r.p > 0 && r.p <= _app.Puzzles.Length ? _app.Puzzles[r.p - 1] : null;
                if (puzzle != null && State.FromMoves(puzzle.m).GridString() != r.g) puzzle = null;      // salvato da un elenco di problemi precedente
                bool win = puzzle != null ? puzzle.k == "w" : await CanWinAsync(engine.Snapshot(), ct);
                _app.Match.Setup(T("Redemption"), puzzle != null ? GoalOf(puzzle) : win ? T("Win from here") : T("Hold the draw"), "", -1, 0);
                var o = await _app.Match.PlayAsync(new MatchConfig { Engine = engine, StopOnError = true, Review = true, AiSeed = _seeds.Next() }, ct);

                bool solved = o.Result == MatchResult.Win || (!win && o.Result == MatchResult.Draw), shield = false; int gems = 0;
                if (solved)
                {
                    gems = _app.Save.CompleteRiscatto(index, out shield);
                    _app.Log("riscatto_solved"); _app.Sfx.Win();
                    if (shield) _app.Toast(T("You earned a streak shield"));
                }
                else _app.Sfx.Lose();
                _app.Commit();
                string why = solved ? null : await WhyAsync(engine, o, ct), choice;
                while (true)
                {
                    var s = _app.NewSheet();
                    if (solved) s.Title(T("Solved"), UiKit.Me).Text(T("This mistake is off your list.") + (gems > 0 ? " " + T("+{0} gems.", gems) : ""));
                    else
                    {
                        s.Title(T("Not yet"), UiKit.Red);
                        if (why != null) s.Text(why, UiKit.Fg, 34);
                        s.Text(T("It stays on your list: try again whenever you like."));
                        s.Button("retry", T("Try again"), true);
                    }
                    if (Data.riscatti.Count > (solved ? 0 : 1)) s.Button("next", T("Next mistake"), solved);
                    if (engine.History.Count > 0) s.Button("review", T("Review"), false);
                    s.Button("back", T("Done"), Data.riscatti.Count == 0);
                    if (!solved) s.Peek();
                    choice = await s.ShowAsync(ct);
                    if (choice != "review") break;
                    await ReviewAsync(engine, ct);
                }
                if (choice == "next" && !solved) index++;
                if (choice == "back") break;
            }
            _app.Riscatti();
        }
    }
}
