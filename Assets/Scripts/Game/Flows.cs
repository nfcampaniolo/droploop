using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Catena4.Backend;
using Catena4.Core;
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

        /// <summary>Tocco su Infinity: se c'e' una serie salvata si puo' riprendere.</summary>
        public async Task InfinityEntryAsync(CancellationToken ct)
        {
            var saved = _app.Save.LoadRun();
            if (saved != null)
            {
                string r = await _app.NewSheet().Title("Serie in corso", UiKit.Fg)
                    .Row("Livello", saved.Level.ToString(), UiKit.Fg).Row("Punti", App.Num(saved.Score), UiKit.Fg).Row("Vite", saved.Lives.ToString(), UiKit.Opp)
                    .Button("resume", "Riprendi", true).Button("new", "Nuova serie", false).Button("close", "Chiudi", false).ShowAsync(ct);
                if (r == "close") return;
                if (r == "resume") { await InfinityAsync(saved, false, ct); return; }
                CloseRun(saved, 0f);
            }
            await InfinityAsync(StartRun(), false, ct);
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
                string goal = "Vinci per salire di livello";
                _app.Match.Setup("Livello " + level, goal, run.Lives, "Punti", run.Score, plan.TotalSeconds);
                _app.Match.Board.SetState(engine.S, Skin.From(_app.Prog));
                if (!skipIntro && await IntroAsync(plan, ct) == "home") { _app.Home(); return; }
                skipIntro = false;

                var record = new MatchRecord { Level = level, Seed = seed, HumanFirst = plan.HumanFirst };
                var o = await _app.Match.PlayAsync(new MatchConfig
                {
                    Engine = engine, Seconds = plan.TotalSeconds, Increment = plan.Increment, Specials = true, ConfirmExit = true,
                    RiscattoSource = "inf", Record = record, AiSeed = _seeds.Next(),
                }, ct);

                int streak = run.Streak, lives = run.Lives;
                var ls = run.Finish(o.Moves, o.Result, o.SecondsLeft);
                _app.Prog.MatchFinished(o.Moves, o.Result, engine.UsedGravity);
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
            var s = _app.NewSheet().Title("Livello " + plan.Level, UiKit.Fg)
                .Row("Orologio", plan.TotalSeconds + " s", UiKit.Fg).Row("Recupero a mossa", "+" + plan.Increment + " s", UiKit.Fg)
                .Row("Prima mossa", plan.HumanFirst ? "Tu" : "Avversario", plan.HumanFirst ? UiKit.Me : UiKit.Opp)
                .Row("L'avversario sbaglia", plan.Blunder <= 0.0 ? "Mai" : "1 mossa su " + Math.Round(1.0 / plan.Blunder), UiKit.Fg)
                .Row("Eventi a sorpresa", plan.Events == null ? "Nessuno" : "Fino a " + plan.Events.MaxEvents, UiKit.Bonus);
            return s.Button("go", "Via", true).Button("home", "Più tardi", false).ShowAsync(ct);
        }

        Task<string> LevelSheetAsync(MatchOutcome o, LevelScore ls, RunState run, int level, int streak, int lifeDelta, int gems, CancellationToken ct)
        {
            string title = o.Abandoned ? "Partita abbandonata" : o.Result == MatchResult.Win ? "Livello superato" : o.Result == MatchResult.Draw ? "Patta"
                         : o.Result == MatchResult.Timeout ? "Tempo scaduto" : "Sconfitta";
            var s = _app.NewSheet().Title(title, ls.Cleared ? UiKit.Me : ls.LifeLost ? UiKit.Red : UiKit.Bonus).Moves(o.Moves)
                .Row("Precisione", ls.Accuracy + "%", UiKit.Fg)
                .Row("Punti mossa", "+" + (ls.MovePoints - Math.Min(ls.ComboBonus, ls.MovePoints)), UiKit.Me);
            if (ls.ComboBonus > 0) s.Row("Catena (fino a " + ls.MaxChain + ")", "+" + Math.Min(ls.ComboBonus, ls.MovePoints) + " catena", UiKit.Me);
            if (ls.Cleared)
            {
                s.Row("Livello " + level, "+" + ls.Base, UiKit.Me).Row("Bonus tempo", "+" + ls.TimeBonus, UiKit.Me);
                if (ls.Multiplier > 1.0) s.Row("Serie di " + App.Plural(streak, "vittoria", "vittorie"), "×" + ls.Multiplier.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), UiKit.Bonus);
            }
            s.Counter("Totale", 0, ls.Total, "", UiKit.Fg);
            var notes = new List<string>();
            if (o.Result == MatchResult.Draw) notes.Add("Si rigioca il livello, nessuna vita persa.");
            if (lifeDelta < 0) notes.Add(run.IsOver ? "Era l'ultima vita." : "Una vita in meno: ne restano " + run.Lives + ".");
            if (lifeDelta > 0) notes.Add("Vita bonus guadagnata!");
            if (gems > 0) notes.Add("+" + gems + " gemme.");
            if (o.NewRiscatti > 0) notes.Add(o.NewRiscatti == 1 ? "1 errore salvato tra i Riscatti." : o.NewRiscatti + " errori salvati tra i Riscatti.");
            if (notes.Count > 0) s.Text(string.Join(" ", notes.ToArray()));
            if (run.IsOver) s.Button("end", "Fine della serie", true);
            else s.Button("next", ls.Cleared ? "Livello " + run.Level : "Rigioca il livello", true).Button("home", "Continua più tardi", false);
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
            var s = _app.NewSheet().Title(hint.NewRecord ? "Nuovo record!" : "Fine della serie", hint.NewRecord ? UiKit.Bonus : UiKit.Fg)
                .Counter("Punti", 0, run.Score, "", UiKit.Fg)
                .Row("Livelli superati", run.Cleared.ToString(), UiKit.Fg)
                .Row(hint.NewRecord ? "Record precedente" : "Record", App.Num(best), UiKit.Fg);
            if (Records.IsClose(hint)) s.Text(hint.Missing == 0 ? "Hai pareggiato il tuo record" : "Ti mancavano " + App.Num(hint.Missing) + " punti al record", UiKit.Bonus, 40);
            return await s.Button("again", "Ancora una", true).Button("home", "Home", false).ShowAsync(ct) == "again";
        }

        // ================================================================ Problemi

        public static string GoalOf(PuzzleEntry p) { return p.k == "w" ? "Vinci in " + p.n + " mosse" : "Tieni la patta"; }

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
                _app.Match.Setup(daily ? "Problema del giorno" : "Problema " + (index + 1), GoalOf(p) + " · livello " + p.t, -1, "Rating", _app.Prog.Rating, seconds);
                _app.Match.Board.SetState(new State(), Skin.From(_app.Prog));      // la posizione si scopre con «Via», insieme all'orologio
                if (daily) _app.Log("daily_started");
                if (!retry)
                {
                    string r = await _app.NewSheet().Title(daily ? "Problema del giorno" : "Problema " + (index + 1), UiKit.Fg)
                        .Text(GoalOf(p), UiKit.Me, 48)
                        .Text("Una sola mossa conserva il risultato. Una Imprecisione o una Svista chiude il problema.")
                        .Row("Tempo", seconds + " s", UiKit.Fg).Row("Difficoltà", PuzzleRating.OfPuzzle(p).ToString(), UiKit.Fg)
                        .Button("go", "Via", true).Button("back", "Indietro", false).ShowAsync(ct);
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
                    if (rw.Change == StreakChange.ShieldUsed) { _app.Log("shield_used"); _app.Toast("Uno scudo ha salvato la tua serie"); }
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
            var s = _app.NewSheet().Title(solved ? "Risolto" : o.Result == MatchResult.Timeout ? "Tempo scaduto" : "Non è la mossa giusta", solved ? UiKit.Me : UiKit.Red);
            if (solved) s.Stars(stars);
            s.Moves(o.Moves);
            if (o.GoodCols != null) s.Text(GoodText(o.GoodCols));
            if (rating.HasValue)
            {
                var r = rating.Value; int d = r.RatingAfter - r.RatingBefore;
                s.Counter("Rating (" + (d >= 0 ? "+" : "−") + Math.Abs(d) + ")", r.RatingBefore, r.RatingAfter, "", d >= 0 ? UiKit.Me : UiKit.Red);
                s.Row("Grado", r.RankAfter, r.RankAfter != r.RankBefore && d > 0 ? UiKit.Bonus : UiKit.Fg);
            }
            if (reward.HasValue)
                s.Row("Giorni di fila", reward.Value.Streak.ToString(), UiKit.Bonus).Row("Gemme", "+" + reward.Value.Gems, UiKit.Cyan);
            if (o.NewRiscatti > 0) s.Text("Posizione salvata tra i Riscatti.");
            if (!solved) s.Button("retry", "Riprova", true);
            else if (daily && Data.dailyShareDay == _app.Today) s.Button("share", "Condividi", true);
            if (next >= 0) s.Button("next", daily ? "Un altro problema" : solved ? "Prossimo problema" : "Un altro problema", solved && !daily);
            return s.Button("back", daily ? "Home" : "Elenco dei problemi", false).Peek().ShowAsync(ct);
        }

        static string GoodText(List<int> cols)
        {
            var names = new List<string>(); foreach (int c in cols) names.Add((c + 1).ToString());
            return (cols.Count == 1 ? "La mossa giusta era in colonna " : "Le mosse giuste erano nelle colonne ") + string.Join(", ", names.ToArray()) + ".";
        }

        /// <summary>Promemoria: si propone una volta sola, dopo il primo problema risolto. Il permesso di sistema si chiede solo a chi dice si'.</summary>
        async Task OfferRemindersAsync(CancellationToken ct)
        {
            if (Data.remindersAsked) return;
            Data.remindersAsked = true; _app.Save.Save();
            string r = await _app.NewSheet().Title("Vuoi un promemoria?", UiKit.Fg)
                .Text("Al massimo uno al giorno, alle " + Data.reminderHour + ":00, solo se non hai ancora fatto il problema del giorno. L'ora si cambia nelle impostazioni.")
                .Button("yes", "Sì, avvisami", true).Button("no", "No, grazie", false).ShowAsync(ct);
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
                _app.Match.Setup("Riscatto", "Trova la mossa giusta · " + Data.riscatti.Count + " da fare", -1, "Riscattati", Data.risDone, RiscattoSeconds);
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
                    if (shield) _app.Toast("Hai guadagnato uno scudo per la serie giornaliera");
                    s = _app.NewSheet().Title("Riscattato", UiKit.Me)
                        .Text(life ? "+1 vita di riserva per la prossima serie Infinity." : "Questo errore esce dall'elenco.");
                }
                else
                {
                    index++; _app.Sfx.Lose();
                    s = _app.NewSheet().Title(o.Result == MatchResult.Timeout ? "Tempo scaduto" : "Non ancora", UiKit.Red);
                    if (o.GoodCols != null) s.Text(GoodText(o.GoodCols));
                    s.Text("Resta tra i tuoi Riscatti: puoi riprovarci quando vuoi.");
                }
                _app.Commit();
                if (Data.riscatti.Count > 0) s.Button("next", "Prossimo Riscatto", true);
                if (!solved) s.Peek();
                if (await s.Button("back", "Fine", Data.riscatti.Count == 0).ShowAsync(ct) != "next") break;
            }
            _app.Riscatti();
        }
    }
}
