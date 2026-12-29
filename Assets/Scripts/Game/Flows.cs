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
        const double RiscattoSeconds = 20.0;
        readonly App _app;
        readonly System.Random _seeds = new System.Random();
        public Flows(App app) { _app = app; }

        PlayerSave Data { get { return _app.Save.Data; } }

        // ================================================================ Infinity

        /// <summary>Un tocco e si gioca: riprende la serie in corso o ne comincia una.</summary>
        public Task InfinityPlayAsync(CancellationToken ct) { return InfinityAsync(_app.Save.LoadRun() ?? StartRun(), true, ct); }

        /// <summary>Chiude la serie in corso (dopo conferma) e riparte dal livello 1.</summary>
        public async Task InfinityNewAsync(CancellationToken ct)
        {
            var saved = _app.Save.LoadRun();
            if (saved != null)
            {
                string r = await _app.NewSheet().Title(T("Start over?"), UiKit.Fg)
                    .Row(T("Level"), saved.Level.ToString(), UiKit.Fg).Row(T("Score"), App.Num(saved.Score), UiKit.Fg)
                    .Button("new", T("New run"), true).Button("close", T("Cancel"), false).ShowAsync(ct);
                if (r != "new") return;
                CloseRun(saved, 0f); _app.Commit();
            }
            await InfinityAsync(StartRun(), true, ct);
        }

        RunState StartRun()
        {
            int use = Math.Min(2, Data.reserve);
            Data.reserve -= use; Data.runRecord = ""; Data.runRecordScore = 0;
            var run = RunState.Start(use);
            _app.Save.SaveRun(run);
            return run;
        }

        async Task InfinityAsync(RunState run, bool skipIntro, CancellationToken ct)
        {
            _app.ShowMatch(_app.Home);
            float started = Time.realtimeSinceStartup;
            while (true)
            {
                var plan = Progression.Plan(run.Level);
                int level = run.Level, seed = _seeds.Next();
                var engine = new MatchEngine(plan, seed);
                _app.Match.Setup(T("Level {0}", level), "", run.Lives, "", run.Score, plan.TotalSeconds);
                _app.Match.Board.SetState(engine.S, Skin.From(_app.Prog));
                if (!skipIntro && await IntroAsync(plan, ct) == "home") { _app.Home(); return; }
                skipIntro = false;

                var record = new MatchRecord { Level = level, Seed = seed, HumanFirst = plan.HumanFirst };
                var o = await _app.Match.PlayAsync(new MatchConfig
                {
                    Engine = engine, Seconds = plan.TotalSeconds, Increment = plan.Increment, ConfirmExit = true,
                    RiscattoSource = "inf", Record = record, AiSeed = _seeds.Next(),
                }, ct);

                int streak = run.Streak, lives = run.Lives;
                var ls = run.Finish(o.Moves, o.Result, o.SecondsLeft);
                _app.Prog.MatchFinished(o.Moves, o.Result, engine.GravityHappened);
                int gems = ls.Cleared ? _app.Prog.LevelCleared(level) : 0;
                if (ls.Cleared && ls.Total > Data.runRecordScore) { Data.runRecordScore = ls.Total; Data.runRecord = JsonUtility.ToJson(record); }
                _app.Save.SaveRun(run); _app.Commit();
                Debug.Log("[Catena4] livello " + level + " " + o.Result + " · IA max " + (int)_app.AiLane.MaxMs + " ms · voti max " + (int)_app.RateLane.MaxMs + " ms");

                string next = await LevelSheetAsync(o, ls, run, level, streak, run.Lives - lives, gems, ct);
                if (next == "home") { _app.Home(); return; }
                if (!run.IsOver) continue;

                if (!await RunEndAsync(run, Time.realtimeSinceStartup - started, ct)) { _app.Home(); return; }
                run = StartRun(); skipIntro = true; started = Time.realtimeSinceStartup;       // «Ancora una»: subito in partita
            }
        }

        Task<string> IntroAsync(LevelPlan plan, CancellationToken ct)
        {
            var s = _app.NewSheet().Title(T("Level {0}", plan.Level), UiKit.Fg)
                .Row(T("Time"), plan.TotalSeconds + " s  +" + plan.Increment, UiKit.Fg)
                .Row(T("First move"), plan.HumanFirst ? T("You") : T("Opponent"), plan.HumanFirst ? UiKit.Me : UiKit.Opp);
            if (plan.Events != null) s.Row(T("Events"), T("Up to {0}", plan.Events.MaxEvents), UiKit.Fg);
            return s.Button("go", T("Go"), true).Button("home", T("Home"), false).ShowAsync(ct);
        }

        Task<string> LevelSheetAsync(MatchOutcome o, LevelScore ls, RunState run, int level, int streak, int lifeDelta, int gems, CancellationToken ct)
        {
            string title = o.Abandoned ? T("Game abandoned") : o.Result == MatchResult.Win ? T("Level cleared") : o.Result == MatchResult.Draw ? T("Draw")
                         : o.Result == MatchResult.Timeout ? T("Time's up") : T("Defeat");
            var s = _app.NewSheet().Title(title, ls.Cleared ? UiKit.Me : ls.LifeLost ? UiKit.Red : UiKit.Bonus).Moves(o.Moves)
                .Row(T("Accuracy"), ls.Accuracy + "%", UiKit.Fg)
                .Row(T("Move points"), "+" + (ls.MovePoints - Math.Min(ls.ComboBonus, ls.MovePoints)), UiKit.Me);
            if (ls.ComboBonus > 0) s.Row(T("Chain ×{0}", ls.MaxChain), "+" + Math.Min(ls.ComboBonus, ls.MovePoints), UiKit.Me);
            if (ls.Cleared)
            {
                s.Row(T("Level {0}", level), "+" + ls.Base, UiKit.Me).Row(T("Time bonus"), "+" + ls.TimeBonus, UiKit.Me);
                if (ls.Multiplier > 1.0) s.Row(T("Win streak"), "×" + ls.Multiplier.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), UiKit.Bonus);
            }
            s.Counter(T("Total"), 0, ls.Total, "", UiKit.Fg);
            var notes = new List<string>();
            if (o.Result == MatchResult.Draw) notes.Add(T("Replay the level: no energy lost."));
            if (lifeDelta < 0) notes.Add(run.IsOver ? T("Out of energy.") : T("−1 energy: {0} left.", run.Lives));
            if (lifeDelta > 0) notes.Add(T("+1 energy!"));
            if (gems > 0) notes.Add(T("+{0} gems.", gems));
            if (o.NewRiscatti > 0) notes.Add(o.NewRiscatti == 1 ? T("1 mistake saved to Redemption.") : T("{0} mistakes saved to Redemption.", o.NewRiscatti));
            if (notes.Count > 0) s.Text(string.Join(" ", notes.ToArray()));
            if (run.IsOver) s.Button("end", T("End of run"), true);
            else s.Button("next", ls.Cleared ? T("Level {0}", run.Level) : T("Replay level"), true).Button("home", T("Home"), false);
            return s.Peek().ShowAsync(ct);
        }

        /// <summary>Chiude una serie: record, classifica, partita da conservare. Va chiamata una volta per serie.</summary>
        RecordHint CloseRun(RunState run, float seconds)
        {
            var hint = Records.Hint(run.Score, _app.Save.Best);
            if (hint.NewRecord)
            {
                _app.Save.Best = run.Score;
                if (!string.IsNullOrEmpty(Data.runRecord)) Data.lastRecord = Data.runRecord;
            }
            if (run.Cleared > _app.Save.BestLevels) _app.Save.BestLevels = run.Cleared;
            _app.Save.ClearRun();
            _app.SubmitScore(run.Score, run.Cleared);
            _app.Log("infinity_end", "levels", run.Cleared, "score", run.Score, "seconds", (int)seconds);
            return hint;
        }

        async Task<bool> RunEndAsync(RunState run, float seconds, CancellationToken ct)
        {
            int best = _app.Save.Best;
            var hint = CloseRun(run, seconds);
            if (hint.NewRecord) { _app.Confetti(); _app.Sfx.Brilliant(); }
            var s = _app.NewSheet().Title(hint.NewRecord ? T("New record!") : T("End of run"), hint.NewRecord ? UiKit.Bonus : UiKit.Fg)
                .Counter(T("Score"), 0, run.Score, "", UiKit.Fg)
                .Row(T("Levels cleared"), run.Cleared.ToString(), UiKit.Fg)
                .Row(hint.NewRecord ? T("Previous record") : T("Record"), App.Num(best), UiKit.Fg);
            if (Records.IsClose(hint)) s.Text(hint.Missing == 0 ? T("You matched your record") : T("{0} points short of your record", App.Num(hint.Missing)), UiKit.Bonus, 40);
            return await s.Button("again", T("One more"), true).Button("home", T("Home"), false).ShowAsync(ct) == "again";
        }

        // ================================================================ Problemi

        public static string GoalOf(PuzzleEntry p) { return p.k == "w" ? T("Win in {0} moves", p.n) : T("Hold the draw"); }

        public int DailyIndex { get { return Daily.PuzzleIndex(_app.Puzzles, _app.Today); } }

        public Task DailyAsync(CancellationToken ct) { return PuzzleAsync(DailyIndex, _app.Today, ct); }

        /// <summary>Un problema dopo l'altro. dailyDay >= 0: e' il problema di quel giorno.</summary>
        public async Task PuzzleAsync(int index, int dailyDay, CancellationToken ct)
        {
            bool retry = false;
            while (true)
            {
                bool daily = dailyDay >= 0;
                var p = _app.Puzzles[index];
                int seconds = Progression.PuzzleSeconds(p), tier = p.t;
                Action exit = daily ? (Action)_app.Home : () => _app.PuzzleList(tier);
                _app.ShowMatch(exit);
                var start = State.FromMoves(p.m);
                _app.Match.Setup(daily ? T("Today") : T("Puzzle {0}", index + 1), GoalOf(p), -1, "", -1, seconds);
                _app.Match.Board.SetState(new State(), Skin.From(_app.Prog));      // la posizione si scopre con «Via», insieme all'orologio
                if (daily) _app.Log("daily_started");
                if (!retry)
                {
                    string r = await _app.NewSheet().Title(daily ? T("Today") : T("Puzzle {0}", index + 1), UiKit.Fg)
                        .Text(GoalOf(p), UiKit.Me, 48)
                        .Row(T("Time"), seconds + " s", UiKit.Fg)
                        .Button("go", T("Go"), true).Button("back", T("Back"), false).ShowAsync(ct);
                    if (r == "back") { exit(); return; }
                }

                var o = await _app.Match.PlayAsync(new MatchConfig
                {
                    Engine = MatchEngine.FromPosition(start, _seeds.Next(), false), Seconds = seconds, StopOnError = true,
                    RiscattoSource = "puz", AiSeed = _seeds.Next(),
                }, ct);

                bool solved = o.Result == MatchResult.Win || (p.k == "d" && o.Result == MatchResult.Draw);
                int stars = !solved ? 0 : o.Moves.Contains(MoveClass.Buona) ? 2 : 3;
                bool wasSolved = _app.Save.Stars(index) > 0;
                // un problema gia' risolto si rigioca per le stelle: non muove il rating, che altrimenti salirebbe all'infinito
                PuzzleOutcome? rating = null;
                if (!wasSolved) rating = _app.Prog.PuzzleFinished(p, solved, stars);
                if (solved) _app.Save.SetStars(index, stars);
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

                int next = PuzzleRating.Suggest(_app.Puzzles, Data.puzzleStars, _app.Prog.Rating);
                string choice;
                while (true)
                {
                    choice = await PuzzleSheetAsync(o, solved, stars, rating, reward, daily, next, ct);
                    if (choice != "share") break;
                    _app.Share(Data.dailyShare);
                    rating = null;                                     // riaprendo la scheda il numero non riparte
                }
                if (solved) await OfferRemindersAsync(ct);
                if (choice == "retry") { retry = true; continue; }
                if (choice == "next") { index = next; dailyDay = -1; retry = false; continue; }
                exit(); return;
            }
        }

        Task<string> PuzzleSheetAsync(MatchOutcome o, bool solved, int stars, PuzzleOutcome? rating, DailyReward? reward, bool daily, int next, CancellationToken ct)
        {
            var s = _app.NewSheet().Title(solved ? T("Solved") : o.Result == MatchResult.Timeout ? T("Time's up") : T("Not the right move"), solved ? UiKit.Me : UiKit.Red);
            if (solved) s.Stars(stars);
            s.Moves(o.Moves);
            if (o.GoodCols != null) s.Text(GoodText(o.GoodCols));
            if (rating.HasValue)
            {
                var r = rating.Value; int d = r.RatingAfter - r.RatingBefore;
                s.Counter(T("Rating ({0})", (d >= 0 ? "+" : "−") + Math.Abs(d)), r.RatingBefore, r.RatingAfter, "", d >= 0 ? UiKit.Me : UiKit.Red);
                s.Row(T("Rank"), r.RankAfter, r.RankAfter != r.RankBefore && d > 0 ? UiKit.Bonus : UiKit.Fg);
            }
            if (reward.HasValue)
                s.Row(T("Days in a row"), reward.Value.Streak.ToString(), UiKit.Bonus).Row(T("Gems"), "+" + reward.Value.Gems, UiKit.Violet);
            if (o.NewRiscatti > 0) s.Text(T("Position saved to Redemption."));
            if (!solved) s.Button("retry", T("Try again"), true);
            else if (daily && Data.dailyShareDay == _app.Today) s.Button("share", T("Share"), true);
            if (next >= 0) s.Button("next", daily ? T("Another puzzle") : solved ? T("Next puzzle") : T("Another puzzle"), solved && !daily);
            return s.Button("back", daily ? T("Home") : T("All puzzles"), false).Peek().ShowAsync(ct);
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

        public async Task RiscattiAsync(CancellationToken ct)
        {
            _app.ShowMatch(_app.Riscatti);
            int index = 0;
            while (Data.riscatti.Count > 0)
            {
                if (index >= Data.riscatti.Count) index = 0;
                var r = Data.riscatti[index];
                _app.Match.Setup(T("Redemption"), T("Find the right move"), -1, "", -1, RiscattoSeconds);
                var o = await _app.Match.PlayAsync(new MatchConfig
                {
                    Engine = MatchEngine.FromPosition(State.FromGrid(r.g, r.gg), _seeds.Next(), false), Seconds = RiscattoSeconds, SingleMove = true,
                }, ct);

                bool solved = o.Result == MatchResult.Win;
                Sheet s;
                if (solved)
                {
                    bool shield, life = _app.Save.CompleteRiscatto(index, out shield);
                    _app.Log("riscatto_solved"); _app.Sfx.Win();
                    if (shield) _app.Toast(T("You earned a streak shield"));
                    s = _app.NewSheet().Title(T("Solved"), UiKit.Me)
                        .Text(life ? T("+1 spare energy for your next dropLoop run.") : T("This mistake is off your list."));
                }
                else
                {
                    index++; _app.Sfx.Lose();
                    s = _app.NewSheet().Title(o.Result == MatchResult.Timeout ? T("Time's up") : T("Not yet"), UiKit.Red);
                    if (o.GoodCols != null) s.Text(GoodText(o.GoodCols));
                    s.Text(T("It stays on your list: try again whenever you like."));
                }
                _app.Commit();
                if (Data.riscatti.Count > 0) s.Button("next", T("Next mistake"), true);
                if (!solved) s.Peek();
                if (await s.Button("back", T("Done"), Data.riscatti.Count == 0).ShowAsync(ct) != "next") break;
            }
            _app.Riscatti();
        }
    }
}
