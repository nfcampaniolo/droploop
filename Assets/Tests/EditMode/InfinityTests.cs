using System;
using System.Collections.Generic;
using NUnit.Framework;
using Catena4.Core;

namespace Catena4.Tests
{
    /// <summary>Riferimento lento e indipendente che conosce gli eventi: esito -1/0/1 per chi muove. Nessuna tabella, nessun make/unmake.</summary>
    static class BruteEv
    {
        public static int Outcome(State s, int mover, int ply, GameEvent[] evs)
        {
            int best = -2; bool any = false;
            foreach (int c in s.Legal())
            {
                any = true;
                var u = s.Clone(); int r = u.Drop(c, mover); int np = ply + 1; int v;
                if (u.WinAt(c, r, mover)) v = 1;
                else
                {
                    bool done = false; v = 0;
                    foreach (var e in evs) if (e.AtPly == np)
                    {
                        if (e.Kind == EventKind.Gravity)
                        {
                            u.Flip();
                            bool m = u.HasLine(mover), o = u.HasLine(Piece.Other(mover));
                            if (m && o) { v = 0; done = true; } else if (m) { v = 1; done = true; } else if (o) { v = -1; done = true; }
                        }
                        else if (e.Kind == EventKind.Intruder)
                        {
                            int k = EventScheduler.IntruderColumn(u, e.Col);
                            if (k >= 0) u.Drop(k, Piece.Neu);
                        }
                    }
                    if (!done) v = u.Empties() == 0 ? 0 : -Outcome(u, Piece.Other(mover), np, evs);
                }
                if (v > best) best = v;
            }
            return any ? best : 0;
        }
    }

    public class SearchTests
    {
        static int Sg(int score) { return score >= SearchAi.WinThreshold ? 1 : score <= -SearchAi.WinThreshold ? -1 : 0; }

        [Test]
        public void FullDepthSearchMatchesExactSolverWithoutEvents()
        {
            var rnd = new Random(11); var solver = new Solver(); var ai = new SearchAi { StopEarly = false };
            for (int t = 0; t < 80; t++)
            {
                int mover; var s = Brute.Random(rnd, 4 + rnd.Next(7), t % 4 == 0, out mover);
                int d; var h = ai.Scores(s, mover, 0, new GameEvent[0], s.Empties(), 100000000L, out d);
                Assert.AreEqual(s.Empties(), d);
                solver.Reset(); var ex = Judge.PlainScores(solver, s, mover);
                for (int c = 0; c < 7; c++)
                {
                    if (ex[c] == Solver.Illegal) { Assert.AreEqual(Solver.Illegal, h[c]); continue; }
                    Assert.AreEqual(Judge.Sgn(ex[c]), Sg(h[c]));
                }
            }
        }

        [Test]
        public void FullDepthSearchMatchesBruteForceWithEvents()
        {
            var rnd = new Random(2025); var ai = new SearchAi { StopEarly = false };
            for (int t = 0; t < 120; t++)
            {
                int mover; int e0 = 5 + rnd.Next(6);
                var s = Brute.Random(rnd, e0, false, out mover);
                var evs = new List<GameEvent>();
                int ply = 42 - e0;
                int kind = t % 3;
                if (kind == 0 || kind == 2) evs.Add(new GameEvent { Kind = EventKind.Gravity, AtPly = ply + 1 + rnd.Next(4) });
                if (kind == 1 || kind == 2) evs.Add(new GameEvent { Kind = EventKind.Intruder, Col = rnd.Next(7), AtPly = ply + 1 + rnd.Next(5) + (kind == 2 ? 5 : 0) });
                if (kind == 2) { evs[0].AtPly = ply + 1 + rnd.Next(3); }
                if (evs.Count == 2 && evs[0].AtPly == evs[1].AtPly) evs[1].AtPly++;
                if (s.NeutralCount() > 0) continue;
                int d; var h = ai.Scores(s, mover, ply, evs, s.Empties(), 100000000L, out d);
                var arr = evs.ToArray();
                for (int c = 0; c < 7; c++)
                {
                    if (s.H[c] >= 6) { Assert.AreEqual(Solver.Illegal, h[c]); continue; }
                    // esito della sola mossa c secondo il riferimento
                    var u = s.Clone(); int r = u.Drop(c, mover); int np = ply + 1; int v;
                    if (u.WinAt(c, r, mover)) v = 1;
                    else
                    {
                        bool done = false; v = 0;
                        foreach (var e in arr) if (e.AtPly == np)
                        {
                            if (e.Kind == EventKind.Gravity) { u.Flip(); bool m = u.HasLine(mover), o = u.HasLine(3 - mover); if (m && o) { v = 0; done = true; } else if (m) { v = 1; done = true; } else if (o) { v = -1; done = true; } }
                            else { int k = EventScheduler.IntruderColumn(u, e.Col); if (k >= 0) u.Drop(k, Piece.Neu); }
                        }
                        if (!done) v = u.Empties() == 0 ? 0 : -BruteEv.Outcome(u, 3 - mover, np, arr);
                    }
                    Assert.AreEqual(v, Sg(h[c]));
                }
            }
        }

        [Test]
        public void MakeUnmakeLeavesTheRootUntouched()
        {
            var rnd = new Random(3); var ai = new SearchAi();
            int mover; var s = Brute.Random(rnd, 24, false, out mover);
            string before = s.GridString();
            int d; ai.Scores(s, mover, 18, new GameEvent[] { new GameEvent { Kind = EventKind.Gravity, AtPly = 20 } }, 5, 200000, out d);
            Assert.AreEqual(before, s.GridString());
        }

        [Test]
        public void BudgetCapsTheWork()
        {
            var ai = new SearchAi(); var s = new State(); int d;
            ai.Scores(s, Piece.Hum, 0, new GameEvent[0], 12, 20000, out d);
            Assert.IsTrue(d >= 1 && d < 12);
            Assert.IsTrue(ai.Nodes < 40000);
        }

        [Test]
        public void TakesAnImmediateWinAndBlocks()
        {
            var ai = new SearchAi(); int d;
            var t = new State();
            t.Drop(0, 1); t.Drop(1, 1); t.Drop(2, 1); t.Drop(4, 2); t.Drop(5, 2); t.Drop(6, 2); t.Drop(6, 1);
            var sc = ai.Scores(t, Piece.Ai, 7, new GameEvent[0], 3, 100000, out d);
            // l'IA non ha vittorie immediate: deve bloccare la colonna 3 (dove il giocatore chiude 0-1-2-3)
            int best = -1, bv = int.MinValue; for (int c = 0; c < 7; c++) if (sc[c] != Solver.Illegal && sc[c] > bv) { bv = sc[c]; best = c; }
            Assert.AreEqual(3, best);
        }
    }

    public class AnalyzerTests
    {
        [Test]
        public void UsesExactSolverOnlyWhenItIsExact()
        {
            var an = new Analyzer(); var rnd = new Random(5);
            int mover; var s = Brute.Random(rnd, 20, false, out mover);
            var p = new Position(s, 22, new GameEvent[0]);
            an.Scores(p, mover, 4, 50000); Assert.IsTrue(an.LastWasExact);
            var q = new Position(s, 22, new[] { new GameEvent { Kind = EventKind.Turbo, AtPly = 25 } });
            an.Scores(q, mover, 4, 50000); Assert.IsFalse(an.LastWasExact);
            var s2 = Brute.Random(rnd, 36, false, out mover);
            an.Scores(new Position(s2, 6, new GameEvent[0]), mover, 3, 20000); Assert.IsFalse(an.LastWasExact);
        }

        [Test]
        public void ExactScoresEqualTheSolver()
        {
            var an = new Analyzer(); var sv = new Solver(); var rnd = new Random(9);
            for (int t = 0; t < 20; t++)
            {
                int mover; var s = Brute.Random(rnd, 14 + rnd.Next(10), t % 3 == 0, out mover);
                var got = an.Scores(new Position(s, 42 - s.Empties(), new GameEvent[0]), mover, 3, 1000);
                sv.Reset(); var ex = Judge.PlainScores(sv, s, mover);
                for (int c = 0; c < 7; c++) Assert.AreEqual(ex[c], got[c]);
            }
        }

        [Test]
        public void LonePlayerGravityUsesTheExactFlipScores()
        {
            var an = new Analyzer(); var sv = new Solver(); var rnd = new Random(10);
            for (int t = 0; t < 20; t++)
            {
                int mover; var s = Brute.Random(rnd, 6 + rnd.Next(8), false, out mover);
                int ply = 42 - s.Empties();
                var p = new Position(s, ply, new[] { new GameEvent { Kind = EventKind.Gravity, Source = EventSource.Player, AtPly = ply + 1 } });
                var got = an.Scores(p, mover, 3, 1000); Assert.IsTrue(an.LastWasExact);
                sv.Reset(); var ex = Judge.ScoresWithFlip(sv, s, mover);
                for (int c = 0; c < 7; c++) Assert.AreEqual(ex[c], got[c]);
            }
        }

        [Test]
        public void HeuristicGradesOrderByLoss()
        {
            Assert.AreEqual(MoveClass.Migliore, Analyzer.ClassifyHeuristic(10, 10));
            Assert.AreEqual(MoveClass.Buona, Analyzer.ClassifyHeuristic(10, 6));
            Assert.AreEqual(MoveClass.Buona, Analyzer.ClassifyHeuristic(10, -4));      // senza prove non si da' un errore
            Assert.AreEqual(MoveClass.Buona, Analyzer.ClassifyHeuristic(10, -30));
            Assert.AreEqual(MoveClass.Imprecisione, Analyzer.ClassifyHeuristic(3, -SearchAi.Win));   // perde, ma non e' provato che prima si vincesse
            Assert.AreEqual(MoveClass.Imprecisione, Analyzer.ClassifyHeuristic(SearchAi.Win + 3, 4));
            Assert.AreEqual(MoveClass.Svista, Analyzer.ClassifyHeuristic(SearchAi.Win + 3, -SearchAi.Win));
        }

        [Test]
        public void RateAgreesWithJudgeWhenExact()
        {
            var an = new Analyzer(); var rnd = new Random(13);
            for (int t = 0; t < 25; t++)
            {
                int mover; var s = Brute.Random(rnd, 10 + rnd.Next(10), false, out mover);
                if (mover != Piece.Hum) continue;
                var p = new Position(s, 42 - s.Empties(), new GameEvent[0]);
                foreach (int c in s.Legal())
                {
                    var j = an.Rate(p, c, SpecialKind.None, 3, 1000); Assert.IsFalse(j.Estimated);
                    var sv = new Solver(); var sc = Judge.PlainScores(sv, s, mover);
                    Assert.AreEqual(Judge.ClassifyPlain(sc, c, s, mover).Cls, j.Cls);
                }
            }
        }

        [Test]
        public void EarlyMovesAreMarkedAsEstimated()
        {
            OpeningBook.Unload(); var an = new Analyzer(); var s = new State();
            var j = an.Rate(new Position(s, 0, new GameEvent[0]), 3, SpecialKind.None, 4, 30000);
            Assert.IsTrue(j.Estimated);
            Assert.AreEqual(MoveClass.Migliore, j.Cls);     // il centro e' la mossa migliore anche per la stima
        }
    }

    public class EngineTests
    {
        static int PickHuman(MatchEngine m, Random rnd)
        {
            var l = m.S.Legal();
            foreach (int c in l) { var u = m.S.Clone(); int r = u.Drop(c, Piece.Hum); if (u.IsWin(c, r, Piece.Hum)) return c; }
            return l[rnd.Next(l.Count)];
        }

        static void Check(MatchEngine m)
        {
            Assert.IsTrue(m.S.NeutralCount() <= 1);
            Assert.IsTrue(m.Pending.Count <= 2);
            var seen = new HashSet<int>(); foreach (var e in m.Pending) Assert.IsTrue(seen.Add(e.AtPly));
        }

        [Test]
        public void EventsFireExactlyFourMovesAfterTheAnnouncement()
        {
            var an = new Analyzer(); var rnd = new Random(77); int announced = 0, fired = 0;
            for (int g = 0; g < 80; g++)
            {
                int level = 2 + g % 12;
                var plan = Progression.Plan(level);
                var m = new MatchEngine(plan, 1000 + g);
                var ann = new Dictionary<GameEvent, int>();
                int guard = 0;
                while (!m.Over && guard++ < 60)
                {
                    int col = m.Turn == Piece.Hum ? PickHuman(m, rnd) : m.S.Legal()[rnd.Next(m.S.Legal().Count)];
                    var rep = m.Play(col, SpecialKind.None);
                    foreach (var st in rep.Steps)
                    {
                        if (st.Kind == StepKind.Announce && st.Event.Source == EventSource.System)
                        {
                            announced++; Assert.AreEqual(m.Ply, st.Event.AnnouncedAtPly); Assert.AreEqual(EventScheduler.LeadPlies, st.Event.AtPly - m.Ply);
                            Assert.IsTrue(m.S.Empties() - EventScheduler.LeadPlies >= plan.Events.CutoffEmpties);
                        }
                        if ((st.Kind == StepKind.Flip || st.Kind == StepKind.Turbo || (st.Kind == StepKind.Intruder && st.Event != null)) && st.Event.Source == EventSource.System)
                        { fired++; Assert.AreEqual(st.Event.AtPly, m.Ply); Assert.AreEqual(EventScheduler.LeadPlies, m.Ply - st.Event.AnnouncedAtPly); }
                    }
                    Check(m);
                    Assert.IsTrue(m.SystemEventsSoFar <= plan.Events.MaxEvents);
                }
                Assert.IsTrue(m.Over);
            }
            Assert.IsTrue(announced > 20);
            Assert.IsTrue(fired > 10);
            Console.WriteLine("    eventi annunciati " + announced + ", scattati " + fired);
        }

        [Test]
        public void LevelOneHasNoEvents()
        {
            var rnd = new Random(1);
            for (int g = 0; g < 20; g++)
            {
                var m = new MatchEngine(Progression.Plan(1), g);
                while (!m.Over) { var rep = m.Play(m.S.Legal()[rnd.Next(m.S.Legal().Count)], SpecialKind.None); foreach (var st in rep.Steps) Assert.IsTrue(st.Kind != StepKind.Announce); }
            }
        }

        [Test]
        public void GravityHappenedFollowsTheFlips()
        {
            var rnd = new Random(8); int yes = 0, no = 0;
            for (int g = 0; g < 200; g++)
            {
                var m = new MatchEngine(Progression.Plan(2 + g % 10), g); bool flipped = false;
                while (!m.Over)
                {
                    var rep = m.Play(m.S.Legal()[rnd.Next(m.S.Legal().Count)], SpecialKind.None);
                    foreach (var st in rep.Steps) if (st.Kind == StepKind.Flip) flipped = true;
                    Assert.AreEqual(flipped, m.GravityHappened);
                }
                if (flipped) yes++; else no++;
            }
            Assert.IsTrue(yes > 0 && no > 0);
        }

        [Test]
        public void ResultsMatchTheBoard()
        {
            var rnd = new Random(5); int w = 0, l = 0, d = 0;
            for (int g = 0; g < 400; g++)
            {
                var m = new MatchEngine(Progression.Plan(2 + g % 10), g);
                int guard = 0; MoveReport last = null;
                while (!m.Over && guard++ < 60)
                {
                    SpecialKind sp = SpecialKind.None;
                    if (m.Turn == Piece.Hum && rnd.NextDouble() < 0.15)
                    { if (m.CanArm(SpecialKind.Gravity) && rnd.NextDouble() < 0.5) sp = SpecialKind.Gravity; else if (m.CanArm(SpecialKind.Intruder)) sp = SpecialKind.Intruder; }
                    int col = m.Turn == Piece.Hum ? PickHuman(m, rnd) : m.S.Legal()[rnd.Next(m.S.Legal().Count)];
                    last = m.Play(col, sp);
                    Check(m);
                }
                Assert.IsTrue(m.Over);
                bool h = m.S.HasLine(Piece.Hum), a = m.S.HasLine(Piece.Ai);
                if (m.Result == MatchResult.Win) { Assert.IsTrue(h && !a); w++; }
                else if (m.Result == MatchResult.Loss) { Assert.IsTrue(a && !h); l++; }
                else { Assert.AreEqual(MatchResult.Draw, m.Result); Assert.IsTrue((h && a) || m.S.Empties() == 0); d++; }
                var end = last.Steps[last.Steps.Count - 1]; Assert.AreEqual(StepKind.End, end.Kind); Assert.AreEqual(m.Result, end.Result);
            }
            Console.WriteLine("    " + w + " vittorie, " + l + " sconfitte, " + d + " patte");
            Assert.IsTrue(w > 0 && l > 0);
        }

        [Test]
        public void PlayerSpecialsFollowTheRules()
        {
            var m = new MatchEngine(Progression.Plan(1), 4);
            m.Play(3, SpecialKind.None); m.Play(3, SpecialKind.None); m.Play(2, SpecialKind.None); m.Play(4, SpecialKind.None);
            Assert.IsTrue(m.CanArm(SpecialKind.Gravity));
            var rep = m.Play(3, SpecialKind.Gravity);
            Assert.AreEqual(StepKind.Announce, rep.Steps[1].Kind);
            Assert.AreEqual(m.Ply + 1, rep.Steps[1].Event.AtPly);
            Assert.IsFalse(m.CanArm(SpecialKind.Gravity));
            var rep2 = m.Play(0, SpecialKind.None);        // risposta avversaria: subito dopo si ribalta
            Assert.AreEqual(StepKind.Flip, rep2.Steps[1].Kind);
            Assert.AreEqual(1, m.S.G);
            Assert.AreEqual(Piece.Hum, m.Turn);
            Assert.IsTrue(m.CanArm(SpecialKind.Intruder));
            int before = m.S.Empties();
            var rep3 = m.Play(5, SpecialKind.Intruder);
            Assert.AreEqual(StepKind.Intruder, rep3.Steps[1].Kind);
            Assert.AreEqual(before - 2, m.S.Empties());
            Assert.AreEqual(1, m.S.NeutralCount());
            Assert.IsFalse(m.CanArm(SpecialKind.Intruder));
            Assert.Throws<InvalidOperationException>(() => m.Play(1, SpecialKind.Intruder));
        }

        [Test]
        public void SomeLevelsAreOpenedByTheAi()
        {
            var m = new MatchEngine(Progression.Plan(10), 1);
            Assert.AreEqual(Piece.Ai, m.Turn);
        }

        [Test]
        public void FullGamesAgainstTheRealAiAtEveryLevel()
        {
            var an = new Analyzer(); var rnd = new Random(42); var sw = System.Diagnostics.Stopwatch.StartNew();
            double worst = 0; int moves = 0; double total = 0;
            foreach (int level in new[] { 1, 5, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120 })
            {
                var plan = Progression.Plan(level);
                var m = new MatchEngine(plan, level);
                int guard = 0; bool exactSeen = false;
                while (!m.Over && guard++ < 60)
                {
                    int col;
                    if (m.Turn == Piece.Hum) col = PickHuman(m, rnd);
                    else
                    {
                        var t0 = sw.Elapsed.TotalMilliseconds;
                        col = MatchEngine.ChooseAiMove(an, m.Snapshot(), plan, rnd);
                        var dt = sw.Elapsed.TotalMilliseconds - t0; worst = Math.Max(worst, dt); total += dt; moves++;
                        if (an.LastWasExact) exactSeen = true;
                    }
                    Assert.IsTrue(m.S.H[col] < 6);
                    m.Play(col, SpecialKind.None);
                }
                Assert.IsTrue(m.Over);
            }
            Console.WriteLine("    mosse IA " + moves + ", media " + (total / moves).ToString("F0") + " ms, massima " + worst.ToString("F0") + " ms (mono, non ottimizzato come un telefono)");
        }

        /// <summary>Dal livello 3 e con i Maestri un quattro gia' pronto viene parato quasi sempre; nei primi due livelli no.</summary>
        [Test]
        public void OpponentBlocksAReadyFour()
        {
            Assert.AreEqual(1.0, Progression.Plan(2).Miss); Assert.AreEqual(0.0, Progression.Plan(150).Miss, 1e-9);
            for (int l = 3; l < 150; l++) Assert.IsTrue(Progression.Plan(l).Miss <= 0.1 && Progression.Plan(l + 1).Miss <= Progression.Plan(l).Miss);
            var an = new Analyzer(16); var plans = new System.Collections.Generic.List<LevelPlan> { Progression.Plan(1), Progression.Plan(3), Progression.Plan(5), Progression.Plan(12) };
            for (int i = 0; i < 12; i += 5) { Assert.IsTrue(Masters.Plan(Masters.All[i]).Miss <= 0.1); plans.Add(Masters.Plan(Masters.All[i])); plans[plans.Count - 1].ExactEmpties = 0; }
            foreach (var plan in plans)
            {
                var rnd = new Random(7); int seen = 0, missed = 0;
                for (int g = 0; g < 4000 && seen < 300; g++)
                {
                    var m = new MatchEngine(plan, g);
                    while (!m.Over)
                    {
                        var p = m.Snapshot(); int d; int col;
                        if (m.Turn == Piece.Ai && Analyzer.Threatened(p))
                        {
                            var reply = new SearchAi().Scores(p.S, Piece.Ai, p.Ply, p.Events, 2, long.MaxValue, out d);
                            col = MatchEngine.ChooseAiMove(an, p, plan, rnd); Assert.IsTrue(p.S.H[col] < 6);
                            bool can = false; foreach (int v in reply) if (v != Solver.Illegal && v > -SearchAi.WinThreshold) can = true;
                            if (can) { seen++; if (reply[col] <= -SearchAi.WinThreshold) missed++; }
                        }
                        else do col = rnd.Next(7); while (m.S.H[col] >= 6);
                        m.Play(col, SpecialKind.None);
                    }
                }
                Assert.GreaterOrEqual(seen, 300); double share = missed / (double)seen;
                if (plan.Level == 1) Assert.Greater(share, 0.5); else Assert.Less(share, 0.14, "livello " + plan.Level + " errori " + plan.Blunder);
            }
        }

        static int BestCol(Analyzer an, MatchEngine m)
        {
            var sc = an.Scores(m.Snapshot(), Piece.Hum, 4, 1000); Assert.IsTrue(an.LastWasExact);
            int best = -1, bv = int.MinValue; for (int c = 0; c < 7; c++) if (sc[c] != Solver.Illegal && sc[c] > bv) { bv = sc[c]; best = c; }
            return best;
        }

        [Test]
        public void PuzzlesAreSolvedByTheBestMovesAndAPerfectOpponent()
        {
            string[] wins = { "310551504344556563422:2", "3233241256632254554332114:2", "2355143341324244312113554:6", "44122511540330123443513326021:6", "456135645123233111315355444:7", "622221014115332:10" };
            var an = new Analyzer(); var rnd = new Random(1);
            foreach (var w in wins)
            {
                var f = w.Split(':'); int n = int.Parse(f[1]);
                var m = MatchEngine.FromPosition(State.FromMoves(f[0]), 5, false);
                Assert.AreEqual(42 - f[0].Length - 0, m.S.Empties() + 0);
                Assert.AreEqual(f[0].Length, m.Ply);
                int mine = 0;
                while (!m.Over)
                {
                    int col = m.Turn == Piece.Hum ? BestCol(an, m) : MatchEngine.ChooseAiMove(an, m.Snapshot(), m.Plan, rnd);
                    if (m.Turn == Piece.Hum) mine++;
                    m.Play(col, SpecialKind.None);
                }
                Assert.AreEqual(MatchResult.Win, m.Result);
                Assert.AreEqual(n, mine);          // vince esattamente in n mosse proprie
            }
        }

        /// <summary>I problemi pubblicati: una sola prima mossa giusta, mai ovvia, e con l'avversario perfetto l'esito e' quello promesso, in quante mosse promesse.</summary>
        static void CheckPuzzles(int part, int of)
        {
            var text = System.IO.File.ReadAllText("Assets/Resources/catena_data.json"); var an = new Analyzer(); var look = new SearchAi { StopEarly = false }; var rnd = new Random(part); int i = -1;
            foreach (System.Text.RegularExpressions.Match x in System.Text.RegularExpressions.Regex.Matches(text, "\\{\"m\":\"(\\d+)\",\"k\":\"(.)\",\"n\":(\\d+),\"o\":(\\d+),\"t\":(\\d+)\\}"))
            {
                i++; int n = int.Parse(x.Groups[3].Value), tier = int.Parse(x.Groups[5].Value); bool win = x.Groups[2].Value == "w";
                Assert.AreEqual(1 + i / 100, tier); if (i % of != part) continue;
                var s = State.FromMoves(x.Groups[1].Value); var sc = Judge.PlainScores(an.Exact, s, Piece.Hum); int best = int.MinValue, right = -1, keep = 0, done;
                foreach (int c in s.Legal()) if (sc[c] > best) { best = sc[c]; right = c; }
                foreach (int c in s.Legal()) if (Judge.Sgn(sc[c]) == Judge.Sgn(best)) keep++;
                Assert.AreEqual(win ? 1 : 0, Judge.Sgn(best)); Assert.AreEqual(1, keep, "problema " + (i + 1));
                Assert.AreEqual(0, Judge.ThreatCols(s, Piece.Hum).Count + Judge.ThreatCols(s, Piece.Ai).Count);
                var v = look.Scores(s, Piece.Hum, 0, null, 1, long.MaxValue, out done); bool other = false; foreach (int c in s.Legal()) if (c != right && v[c] >= v[right]) other = true;
                Assert.IsTrue(other, "ovvio " + (i + 1));
                var m = MatchEngine.FromPosition(s, 5, false); int mine = 0;
                while (!m.Over)
                {
                    int col = m.Turn == Piece.Hum ? BestCol(an, m) : -1;
                    if (col >= 0) mine++;
                    else
                    {
                        var a = an.Scores(m.Snapshot(), Piece.Ai, 4, 1000); Assert.IsTrue(an.LastWasExact); int top = int.MinValue; foreach (int q in a) if (q != Solver.Illegal) top = Math.Max(top, q);
                        col = MatchEngine.ChooseAiMove(an, m.Snapshot(), m.Plan, rnd); Assert.AreEqual(top, a[col]);      // l'avversario gioca sempre una mossa ottima
                    }
                    m.Play(col, SpecialKind.None);
                }
                Assert.AreEqual(win ? MatchResult.Win : MatchResult.Draw, m.Result); if (win) Assert.AreEqual(n, mine, "mosse " + (i + 1));
            }
            Assert.AreEqual(999, i);
        }
        [Test] public void EveryPuzzleIsSoundA() { CheckPuzzles(0, 4); }
        [Test] public void EveryPuzzleIsSoundB() { CheckPuzzles(1, 4); }
        [Test] public void EveryPuzzleIsSoundC() { CheckPuzzles(2, 4); }
        [Test] public void EveryPuzzleIsSoundD() { CheckPuzzles(3, 4); }

        static string Dump(MatchEngine m)
        {
            string s = m.S.GridString() + "|" + m.S.G + "|" + m.Ply + "|" + m.Turn + "|" + m.Over + "|" + m.SystemEventsSoFar + "|" + m.TurboUntilPly + "|" + m.UsedGravity + "|" + m.GravityHappened;
            foreach (var e in m.Pending) s += "|" + e.Kind + e.AtPly + e.Col;
            return s;
        }

        [Test]
        public void UndoRestoresEverythingOncePerGame()
        {
            int undone = 0, afterLoss = 0, withGravity = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var rnd = new Random(seed); var rec = new MatchRecord { Level = 71, Seed = seed, HumanFirst = Progression.Plan(71).HumanFirst };
                var m = new MatchEngine(Progression.Plan(71), seed); string before = null; bool gravity = false;
                Assert.IsFalse(m.CanUndo);
                int at = 6 + seed % 20;
                while (true)
                {
                    if (m.CanUndo && (m.Over || m.Ply >= at))
                    {
                        if (m.Over) afterLoss++; if (gravity) withGravity++;
                        m.Undo(); rec.AddUndo(); undone++;
                        Assert.AreEqual(before, Dump(m)); Assert.AreEqual(Piece.Hum, m.Turn); Assert.IsFalse(m.CanUndo);
                    }
                    if (m.Over) break;
                    int c = rnd.Next(7); if (m.S.H[c] >= 6) continue;
                    var sp = SpecialKind.None;
                    if (m.Turn == Piece.Hum) { before = Dump(m); if (m.CanArm(SpecialKind.Gravity) && rnd.Next(4) == 0) sp = SpecialKind.Gravity; gravity = sp == SpecialKind.Gravity; }
                    m.Play(c, sp); rec.Add(c, sp);
                }
                Assert.IsFalse(m.UsedUndo && m.CanUndo);
                Assert.AreEqual(Dump(m), Dump(rec.Replay(null)));       // la registrazione con l'annullo si rigioca identica
            }
            Assert.Greater(undone, 200); Assert.Greater(afterLoss, 5); Assert.Greater(withGravity, 5);
        }

        [Test]
        public void ARiscattoPlayedToTheEndKeepsItsOutcome()
        {
            var an = new Analyzer(); var rnd = new Random(5); int wins = 0, draws = 0;
            for (int t = 0; t < 400 && (wins < 4 || draws < 4); t++)
            {
                var g = new MatchEngine(new LevelPlan { HumanFirst = true }, t);
                while (!g.Over && g.Ply < 18) { int c = rnd.Next(7); if (g.S.H[c] < 6) g.Play(c, SpecialKind.None); }
                if (g.Over) continue;
                var m = MatchEngine.FromPosition(State.FromGrid(g.S.GridString(), 0), t, false);
                int best = int.MinValue;
                foreach (int v in an.Scores(m.Snapshot(), Piece.Hum, Progression.RateDepth, Progression.RateNodeBudget)) if (v != Solver.Illegal) best = Math.Max(best, v);
                if (best < 0 || (best > 0 ? wins : draws) >= 4) continue;
                while (!m.Over) m.Play(m.Turn == Piece.Hum ? BestCol(an, m) : MatchEngine.ChooseAiMove(an, m.Snapshot(), m.Plan, rnd), SpecialKind.None);
                Assert.AreEqual(best > 0 ? MatchResult.Win : MatchResult.Draw, m.Result);
                if (best > 0) wins++; else draws++;
            }
            Assert.AreEqual(4, wins); Assert.AreEqual(4, draws);
        }

        [Test]
        public void ARiscattoPositionWithAnIntruderCanBeLoaded()
        {
            var s = State.FromMoves("3324455"); s.Drop(1, Piece.Neu);
            var m = MatchEngine.FromPosition(State.FromGrid(s.GridString(), 1), 1, false);
            Assert.AreEqual(1, m.S.G); Assert.AreEqual(1, m.S.NeutralCount());
            Assert.AreEqual(7, m.Ply);       // la pedina neutra non conta come mossa
            Assert.IsFalse(m.CanArm(SpecialKind.Gravity)); Assert.IsFalse(m.CanArm(SpecialKind.Intruder));
            Assert.AreEqual(Piece.Hum, m.Turn);
        }
    }
}
