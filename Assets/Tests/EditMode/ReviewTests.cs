using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Catena4.Core;

namespace Catena4.Tests
{
    static class Helper
    {
        /// <summary>Una mossa sensata del giocatore, guardando `depth` mosse avanti.</summary>
        public static int AiMoveFor(this Analyzer an, MatchEngine m, int depth)
        {
            int d; var sc = new SearchAi().Scores(m.S, Piece.Hum, m.Ply, m.Pending, depth, 50000L, out d); int at = -1;
            foreach (int c in new[] { 3, 2, 4, 1, 5, 0, 6 }) if (sc[c] != Solver.Illegal && (at < 0 || sc[c] > sc[at])) at = c;
            return at;
        }
    }

    public class ExactSearchTests
    {
        /// <summary>Minimax lento che conosce gli eventi: esito e mosse alla fine (0 patta, altrimenti ±(100 - mosse)).</summary>
        static int Brute100(State s, int mover, int ply, List<GameEvent> ev)
        {
            int best = int.MinValue;
            foreach (int c in s.Legal()) best = Math.Max(best, BruteMove(s, c, mover, ply, ev));
            return best;
        }
        static int BruteMove(State s, int c, int mover, int ply, List<GameEvent> ev)
        {
            var u = s.Clone(); int r = u.Drop(c, mover);
            if (u.WinAt(c, r, mover)) return 99;
            foreach (var e in ev)
            {
                if (e.AtPly != ply + 1 || u.Empties() == 0) continue;
                if (e.Kind == EventKind.Intruder) { int k = e.Col; while (u.H[k] >= 6) k = (k + 1) % 7; u.Drop(k, Piece.Neu); }
                if (e.Kind == EventKind.Gravity)
                {
                    u.Flip(); bool a = u.HasLine(mover), b = u.HasLine(3 - mover);
                    if (a && b) return 0; if (a) return 99; if (b) return -99;
                }
            }
            if (u.Empties() == 0) return 0;
            int v = Brute100(u, 3 - mover, ply + 1, ev);
            return v > 0 ? 1 - v : v < 0 ? -v - 1 : 0;
        }
        static int Scale(int v, int E)                    // in quale turno di chi vince: la scala dei punteggi
        {
            if (v == 0) return 0;
            int plies = 100 - Math.Abs(v);
            return v > 0 ? (E + 1) / 2 - plies / 2 : (plies + 1) / 2 - 1 - E / 2;
        }

        [Test]
        public void AnnouncedEventsAreCountedLikeBruteForce()
        {
            var search = new ExactSearch(new Solver()); var rnd = new Random(21); int flips = 0, intruders = 0;
            for (int t = 0; t < 150; t++)
            {
                int mover; var s = Brute.Random(rnd, 5 + rnd.Next(4), false, out mover); int ply = 42 - s.Empties();
                var ev = new List<GameEvent>();
                var kind = t % 3 == 0 ? EventKind.Intruder : EventKind.Gravity; if (kind == EventKind.Gravity) flips++; else intruders++;
                ev.Add(new GameEvent { Kind = kind, AtPly = ply + 1 + rnd.Next(4), Col = rnd.Next(7) });
                if (t % 5 == 0) ev.Add(new GameEvent { Kind = kind == EventKind.Gravity ? EventKind.Intruder : EventKind.Gravity, AtPly = ev[0].AtPly + 1, Col = rnd.Next(7) });
                var got = search.Scores(new Position(s, ply, ev), mover, long.MaxValue, default(System.Threading.CancellationToken));
                for (int c = 0; c < 7; c++)
                    Assert.AreEqual(s.H[c] >= 6 ? Solver.Illegal : Scale(BruteMove(s, c, mover, ply, ev), s.Empties()), got[c]);
            }
            Assert.Greater(flips, 50); Assert.Greater(intruders, 30);
        }

        [Test]
        public void AgreesWithTheJudgeWithoutEventsAndWithTheTool()
        {
            var sv = new Solver(); var search = new ExactSearch(new Solver()); var rnd = new Random(4); var none = default(System.Threading.CancellationToken);
            for (int t = 0; t < 40; t++)
            {
                int mover; var s = Brute.Random(rnd, 8 + rnd.Next(12), t % 4 == 0, out mover); int ply = 42 - s.Empties() - s.NeutralCount();
                CollectionAssert.AreEqual(Judge.PlainScores(sv, s, mover), search.Scores(new Position(s, ply, null), mover, long.MaxValue, none));
                var turbo = new[] { new GameEvent { Kind = EventKind.Turbo, AtPly = ply + 2 } };
                CollectionAssert.AreEqual(Judge.PlainScores(sv, s, mover), search.Scores(new Position(s, ply, turbo), mover, long.MaxValue, none));
                var flip = new[] { new GameEvent { Kind = EventKind.Gravity, Source = EventSource.Player, AtPly = ply + 1 } };
                CollectionAssert.AreEqual(Judge.ScoresWithFlip(sv, s, mover), search.Scores(new Position(s, ply, flip), mover, long.MaxValue, none));
                foreach (int c in s.Legal())
                {
                    int v; Assert.IsTrue(search.TryGravity(new Position(s, ply, null), mover, c, long.MaxValue, none, out v));
                    int j = Judge.ValueGrav(sv, s, c, mover);          // stesso esito; ValueGrav conta un turno in piu' se si perde per il ribaltamento
                    Assert.AreEqual(Judge.Sgn(j), Judge.Sgn(v)); if (v < 0) Assert.LessOrEqual(j - v, 1); else Assert.AreEqual(j, v);
                }
            }
        }

        [Test]
        public void TheShortcutForGradesGivesTheSameGrade()
        {
            var full = new ExactSearch(new Solver()); var quick = new ExactSearch(new Solver()); var rnd = new Random(31); var none = default(System.Threading.CancellationToken);
            var seen = new Dictionary<MoveClass, int>();
            for (int t = 0; t < 300; t++)
            {
                int mover; var s = Brute.Random(rnd, 8 + rnd.Next(16), t % 6 == 0, out mover); int ply = 42 - s.Empties() - s.NeutralCount();
                var ev = t % 4 == 1 ? new[] { new GameEvent { Kind = EventKind.Gravity, AtPly = ply + 1 + rnd.Next(3) } } : null;
                var p = new Position(s, ply, ev); var all = full.Scores(p, mover, long.MaxValue, none); int best = int.MinValue;
                foreach (int v in all) if (v != Solver.Illegal) best = Math.Max(best, v);
                Assert.AreEqual(best, all[quick.BestMove(p, mover, best, t % 2 == 0 && s.H[t % 7] < 6 ? t % 7 : -1, long.MaxValue, none)]);
                foreach (int c in s.Legal())
                {
                    var a = Judge.ClassifyPlain(all, c, s, mover); var b = Judge.ClassifyPlain(quick.ScoresForGrade(p, mover, c, long.MaxValue, none), c, s, mover);
                    Assert.AreEqual(a.Cls, b.Cls); Assert.AreEqual(a.Best, b.Best); Assert.AreEqual(a.Chosen, b.Chosen);
                    if (a.Chosen == a.Best) Assert.AreEqual(a.Keep, b.Keep);
                    int n; seen.TryGetValue(a.Cls, out n); seen[a.Cls] = n + 1;
                }
            }
            Assert.AreEqual(5, seen.Count); Assert.Greater(seen[MoveClass.Brillante], 0);
        }

        [Test]
        public void AnInterruptedSearchLeavesNoWrongValuesBehind()
        {
            var sv = new Solver(); var search = new ExactSearch(sv); var rnd = new Random(6); var none = default(System.Threading.CancellationToken); int cut = 0;
            for (int t = 0; t < 25; t++)
            {
                int mover; var s = Brute.Random(rnd, 22, false, out mover); var p = new Position(s, 20, null);
                foreach (int nodes in new[] { 10, 100, 1000 }) if (search.Scores(p, mover, nodes, none) == null) cut++;
                Assert.IsNull(search.Scores(p, mover, long.MaxValue, new System.Threading.CancellationToken(true)) != null && sv.Nodes > 1000000 ? "non si ferma" : null);
                CollectionAssert.AreEqual(Judge.PlainScores(new Solver(), s, mover), search.Scores(p, mover, long.MaxValue, none));
            }
            Assert.Greater(cut, 20);
        }
    }

    public class OpeningBookTests
    {
        const string File_ = "Assets/Resources/opening_book.bytes";
        [TearDown] public void Close() { OpeningBook.Unload(); PerfectBook.Unload(); }

        /// <summary>Il Maestro Ignoto non sbaglia mai: ogni sua mossa vale quanto la migliore, controllata col libro delle aperture e col solutore.</summary>
        [Test]
        public void TheUnknownMasterNeverErrs()
        {
            const string file = "Assets/Resources/perfect_book.bytes";
            if (!File.Exists(file)) Assert.Ignore("libro non disponibile");
            Assert.IsTrue(PerfectBook.Load(File.ReadAllBytes(file))); Assert.IsTrue(OpeningBook.Load(File.ReadAllBytes(File_)));
            var an = new Analyzer(); var plan = Masters.Plan(Masters.All[Masters.All.Length - 1]); var rnd = new Random(7); var clock = System.Diagnostics.Stopwatch.StartNew(); int games = 0, checkedMoves = 0; double slow = 0;
            for (; games < 40 && clock.Elapsed.TotalSeconds < 25; games++)
            {
                var m = new MatchEngine(plan, games);
                while (!m.Over)
                {
                    var legal = m.S.Legal();
                    if (m.Turn == Piece.Hum)
                    {
                        // meta' a caso, meta' ragionate: cosi' le partite arrivano anche al finale
                        int h = legal[rnd.Next(legal.Count)]; if (games % 2 == 0) h = an.AiMoveFor(m, 6);
                        m.Play(h, SpecialKind.None); continue;
                    }
                    double t0 = clock.Elapsed.TotalMilliseconds; int col = MatchEngine.ChooseAiMove(an, m.Snapshot(), plan, rnd); slow = Math.Max(slow, clock.Elapsed.TotalMilliseconds - t0);
                    if (m.S.Empties() <= 26 || m.Ply <= 3)
                    {
                        var sc = an.ExactScores(m.Snapshot(), Piece.Ai, long.MaxValue); int best = int.MinValue; foreach (int v in sc) if (v != Solver.Illegal) best = Math.Max(best, v);
                        Assert.AreEqual(best, sc[col]); checkedMoves++;
                    }
                    m.Play(col, SpecialKind.None);
                }
            }
            Console.WriteLine("    partite " + games + ", mosse controllate " + checkedMoves + ", la piu' lenta " + slow.ToString("0") + " ms");
            Assert.Greater(checkedMoves, 50);
        }

        [Test]
        public void TheBookMatchesTheSolver()
        {
            if (!File.Exists(File_)) Assert.Ignore("libro non disponibile");
            Assert.IsTrue(OpeningBook.Load(File.ReadAllBytes(File_)));
            int v; ulong pos, mask, neu;
            new State().Bits(Piece.Hum, out pos, out mask, out neu);
            Assert.IsTrue(OpeningBook.TryGet(pos, mask, neu, out v)); Assert.AreEqual(1, v);     // chi comincia al centro vince all'ultima mossa: risultato noto
            var an = new Analyzer(); var first = an.ExactScores(new Position(new State(), 0, null), Piece.Hum, 1);
            CollectionAssert.AreEqual(new[] { -2, -1, 0, 1, 0, -1, -2 }, first);                 // valori noti in letteratura per la prima mossa
            var rnd = new Random(12); var sv = new Solver(); int n = 0;
            while (n < 3)
            {
                int mover; var s = Brute.Random(rnd, 42 - OpeningBook.Ply, false, out mover); s.Bits(mover, out pos, out mask, out neu);
                Assert.IsTrue(OpeningBook.TryGet(pos, mask, neu, out v));
                sv.Limit(20000000, default(System.Threading.CancellationToken)); int exact = sv.Solve(pos, mask, neu);
                if (!sv.Aborted) { Assert.AreEqual(exact, v); n++; }
            }
        }

        [Test]
        public void AWrongFileIsRefused()
        {
            Assert.IsFalse(OpeningBook.Load(null)); Assert.IsFalse(OpeningBook.Load(new byte[] { 3, 0, 0 })); Assert.IsFalse(OpeningBook.Loaded);
        }
    }

    public class ReviewTests
    {
        [TearDown] public void BackToEnglish() { Loc.Lang = "en"; }

        static List<PlayedMove> Game(int seed, int from)
        {
            var rnd = new Random(seed); var m = new MatchEngine(Progression.Plan(71), seed);
            while (!m.Over)
            {
                var l = m.S.Legal(); int col = l[rnd.Next(l.Count)];
                if (rnd.Next(10) > 0)
                {
                    var block = Judge.ThreatCols(m.S, Piece.Other(m.Turn)); var win = Judge.ThreatCols(m.S, m.Turn);
                    if (win.Count > 0) col = win[0]; else if (block.Count > 0) col = block[0];
                }
                m.Play(col, m.CanArm(SpecialKind.Gravity) && m.Ply > from && rnd.Next(6) == 0 ? SpecialKind.Gravity : SpecialKind.None);
            }
            return m.History.FindAll(h => h.Before.Ply >= from);
        }

        /// <summary>Le linee mostrate finiscono davvero come dice il voto, nel numero di mosse dichiarato, e i fatti sono veri sulla tavola.</summary>
        static void Check(int firstSeed, int games)
        {
            var an = new Analyzer(); int moves = 0, lines = 0, facts = 0; var classes = new HashSet<MoveClass>(); var ends = new HashSet<LineEnd>();
            for (int g = firstSeed; g < firstSeed + games; g++)
                foreach (var h in Game(g, 20))
                {
                    var r = Reviewer.Analyze(an, h); moves++; classes.Add(r.J.Cls);
                    Assert.IsFalse(r.J.Estimated);
                    Assert.AreEqual(h.Col, r.Played.Cols[0]); Assert.AreEqual(r.BestCol, r.Best.Cols[0]);
                    foreach (var pair in new[] { new KeyValuePair<ReviewLine, int>(r.Played, (int)r.J.Chosen), new KeyValuePair<ReviewLine, int>(r.Best, r.IsBest ? (int)r.J.Chosen : r.J.Best) })
                    {
                        if (!pair.Key.Complete) continue; lines++;
                        var m = MatchEngine.FromSnapshot(h.Before, h.Mover); bool first = true;
                        foreach (int c in pair.Key.Cols) { m.Play(c, first && pair.Key == r.Played ? h.Special : SpecialKind.None); first = false; }
                        Assert.IsTrue(m.Over);
                        if (pair.Key.End == LineEnd.DoubleThreat || pair.Key.End == LineEnd.BlockOpensAbove || pair.Key.End == LineEnd.NoSafeCell)
                        {
                            // «si puo' fermare una sola minaccia», «ogni mossa concede il quattro»: qualunque risposta perde davvero subito
                            ends.Add(pair.Key.End); var last = m.History[m.History.Count - 2];
                            foreach (int c in last.Before.S.Legal())
                            { var u = last.Before.S.Clone(); u.Drop(c, last.Mover); Assert.IsNotEmpty(Judge.ThreatCols(u, Piece.Other(last.Mover))); }
                        }
                        int sign = m.Result == MatchResult.Draw ? 0 : (m.Result == MatchResult.Win) == (h.Mover == Piece.Hum) ? 1 : -1, sc = pair.Value;
                        Assert.AreEqual(Judge.Sgn(sc), sign);
                        if (sc > 0) Assert.AreEqual(Judge.WinN(sc, r.J.E), pair.Key.Cols.Count / 2 + 1);
                        if (sc < 0) Assert.AreEqual(Judge.LoseN(sc, r.J.E), (pair.Key.Cols.Count + 1) / 2);
                    }
                    var after = MatchEngine.FromSnapshot(h.Before, h.Mover); after.Play(h.Col, h.Special);
                    if (r.LeftOpen >= 0 || r.OpenedFor >= 0)
                    {
                        facts++; after.Play(r.LeftOpen >= 0 ? r.LeftOpen : r.OpenedFor, SpecialKind.None);
                        Assert.IsTrue(after.Over); Assert.AreEqual(h.Mover == Piece.Hum ? MatchResult.Loss : MatchResult.Win, after.Result);
                        Assert.Less(r.J.Chosen, 0.0);
                    }
                    if (r.Cols != null)
                    {
                        var all = an.ExactScores(h.Before, h.Mover, long.MaxValue); CollectionAssert.AreEqual(all, r.Cols);
                        if (h.Special == SpecialKind.None) Assert.AreEqual(r.J.Chosen, (double)r.Cols[h.Col]); Assert.AreEqual(r.J.Best, r.Cols[r.IsBest && h.Special == SpecialKind.None ? h.Col : Array.IndexOf(r.Cols, r.J.Best)]);
                    }
                    else Assert.Greater(h.Before.S.Empties(), Reviewer.AllColumns);
                    if (r.Tempting >= 0) { Assert.AreNotEqual(h.Col, r.Tempting); if (r.Cols != null) Assert.Less(Judge.Sgn(r.Cols[r.Tempting]), Judge.Sgn(r.J.Best)); }
                    if (r.MissedWin >= 0) { facts++; Assert.AreEqual(1, Judge.WinN(r.J.Best, r.J.E)); }
                    if (r.TwoThreats) Assert.AreEqual(2, Judge.WinN((int)r.J.Chosen, r.J.E));
                    if (r.OnlyMove && r.J.Best > 0) Assert.AreEqual(1, r.J.Keep);
                    foreach (var code in Loc.Codes)
                    {
                        Loc.Lang = code; string why = r.Why();
                        Assert.IsNotEmpty(why); Assert.IsFalse(why.Contains("{"), why); Assert.IsNotEmpty(r.PlayedOutcome + r.BestOutcome);
                    }
                }
            Assert.Greater(moves, games); Assert.Greater(lines, games); Assert.Greater(facts, 0); Assert.Greater(classes.Count, 2); Assert.Greater(ends.Count, 1);
        }
        [Test] public void LinesAndFactsAreTrueA() { Check(100, 20); }
        [Test] public void LinesAndFactsAreTrueB() { Check(200, 20); }
        [Test] public void LinesAndFactsAreTrueC() { Check(300, 20); }

        [Test]
        public void TheMostCommonReasonsAreRecognised()
        {
            var an = new Analyzer(); Loc.Lang = "en";
            Func<string, int, MoveReview> at = (moves, col) =>
            {
                var s = State.FromMoves(moves); var m = MatchEngine.FromSnapshot(new Position(s, moves.Length, null), Piece.Hum); m.Play(col, SpecialKind.None);
                return Reviewer.Analyze(an, m.History[0], 3000000);
            };
            // tu 0,1,2 in basso; l'avversario sopra
            var win = at("00112244556655", 3); Assert.IsTrue(win.Over); Assert.AreEqual(MoveClass.Migliore, win.J.Cls); StringAssert.Contains("Four in a row", win.Why());
            var miss = at("00112244556655", 6); Assert.AreEqual(3, miss.MissedWin); Assert.AreEqual(3, miss.BestCol); StringAssert.Contains("column 4", miss.Why());
            // l'avversario ha 0,1,2 in basso: la colonna 4 si para o si lascia. I fatti valgono anche se il voto e' stimato
            var stop = at("06162", 3); Assert.AreEqual(3, stop.Stopped); Assert.AreEqual(-1, stop.LeftOpen); StringAssert.Contains("It stops the four in column 4", stop.Why());
            var open = at("06162", 5); Assert.AreEqual(3, open.LeftOpen); Assert.IsTrue(open.J.Estimated); Assert.AreEqual(MoveClass.Imprecisione, open.J.Cls); StringAssert.Contains("the four in column 4", open.Why());
        }

        [Test]
        public void AReviewThatDoesNotFitSaysItIsAnEstimate()
        {
            var an = new Analyzer(); var m = new MatchEngine(Progression.Plan(1), 3); Loc.Lang = "en";
            foreach (int c in new[] { 3, 3, 2, 4, 3, 3 }) m.Play(c, SpecialKind.None);
            var r = Reviewer.Analyze(an, m.History[m.History.Count - 1], 1000); Assert.IsTrue(r.J.Estimated); StringAssert.Contains("takes too long", r.Why());
        }

        [Test]
        public void HistoryFollowsPlayAndUndo()
        {
            var m = new MatchEngine(Progression.Plan(1), 3);
            m.Play(3, SpecialKind.None); m.Play(3, SpecialKind.None); m.Play(2, SpecialKind.None); m.Play(4, SpecialKind.None);
            Assert.AreEqual(4, m.History.Count); m.Undo(); Assert.AreEqual(2, m.History.Count);
            m.Play(1, SpecialKind.None);
            Assert.AreEqual(1, m.History[2].Col); Assert.AreEqual(2, m.History[2].Before.Ply); Assert.AreEqual(Piece.Hum, m.History[2].Mover);
        }
    }
}
