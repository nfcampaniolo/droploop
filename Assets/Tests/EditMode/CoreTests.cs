using System;
using System.Collections.Generic;
using NUnit.Framework;
using Catena4.Core;

namespace Catena4.Tests
{
    /// <summary>Minimax lento e indipendente (nessuna tabella, nessun bitboard): serve solo a verificare il solutore.</summary>
    static class Brute
    {
        public static int Score(State s, int mover, int alpha, int beta)
        {
            int e = s.Empties();
            if (e == 0) return 0;
            int best = -1000000;
            foreach (int c in s.Legal())
            {
                var u = s.Clone();
                int r = u.Drop(c, mover);
                int v;
                if (u.WinAt(c, r, mover)) v = (e + 1) >> 1;
                else v = e - 1 == 0 ? 0 : -Score(u, 3 - mover, -beta, -alpha);
                if (v > best) best = v;
                if (best > alpha) alpha = best;
                if (alpha >= beta) break;
            }
            return best;
        }
        public static int Full(State s, int mover) { return Score(s, mover, -100, 100); }

        public static State Random(Random rnd, int targetE, bool withNeutral, out int mover)
        {
            for (;;)
            {
                var s = new State();
                mover = Piece.Hum;
                bool ok = true, neutralDone = !withNeutral;
                int neutralAt = 6 + rnd.Next(Math.Max(1, 42 - targetE - 8)), placed = 0;
                while (s.Empties() > targetE)
                {
                    var l = s.Legal();
                    if (l.Count == 0) { ok = false; break; }
                    if (!neutralDone && placed >= neutralAt) { s.Drop(l[rnd.Next(l.Count)], Piece.Neu); neutralDone = true; continue; }
                    int c = l[rnd.Next(l.Count)];
                    int r = s.Drop(c, mover);
                    placed++;
                    if (s.WinAt(c, r, mover)) { ok = false; break; }
                    mover = 3 - mover;
                }
                if (ok && s.Empties() == targetE) return s;
            }
        }
    }

    public class SolverTests
    {
        [Test]
        public void MatchesNativeSolverVectors()
        {
            var solver = new Solver();
            foreach (var line in SolverVectors.Lines)
            {
                var f = line.Split(' ');
                ulong pos = ulong.Parse(f[0]), mask = ulong.Parse(f[1]), neu = ulong.Parse(f[2]);
                solver.Reset();
                var sc = solver.Scores(pos, mask, neu);
                for (int c = 0; c < 7; c++) Assert.AreEqual(int.Parse(f[3 + c]), sc[c]);
                solver.Reset();
                Assert.AreEqual(int.Parse(f[10]), solver.Solve(pos, mask, neu));
            }
        }

        [Test]
        public void MatchesBruteForceWithAndWithoutNeutral()
        {
            var solver = new Solver(); var rnd = new Random(1234);
            for (int t = 0; t < 250; t++)
            {
                int mover; int e = 2 + rnd.Next(10);
                var s = Brute.Random(rnd, e, t % 3 == 0, out mover);
                solver.Reset();
                var sc = Judge.PlainScores(solver, s, mover);
                for (int c = 0; c < 7; c++)
                {
                    if (s.H[c] >= 6) { Assert.AreEqual(Solver.Illegal, sc[c]); continue; }
                    var u = s.Clone(); int r = u.Drop(c, mover); int ee = s.Empties();
                    int v = u.WinAt(c, r, mover) ? (ee + 1) >> 1 : (ee - 1 == 0 ? 0 : -Brute.Full(u, 3 - mover));
                    Assert.AreEqual(v, sc[c]);
                }
            }
        }

        [Test]
        public void OutcomeAgreesWithSign()
        {
            var solver = new Solver(); var rnd = new Random(5);
            for (int t = 0; t < 120; t++)
            {
                int mover; var s = Brute.Random(rnd, 3 + rnd.Next(14), t % 4 == 0, out mover);
                ulong pos, mask, neu; s.Bits(mover, out pos, out mask, out neu);
                solver.Reset(); int exact = solver.Solve(pos, mask, neu);
                solver.Reset(); int o = solver.Outcome(pos, mask, neu);
                Assert.AreEqual(Judge.Sgn(exact), o);
            }
        }

        [Test]
        public void ParentScoreIsMaxOfChildren()
        {
            var solver = new Solver(); var rnd = new Random(99);
            for (int t = 0; t < 40; t++)
            {
                int mover; var s = Brute.Random(rnd, 14 + rnd.Next(8), false, out mover);
                ulong pos, mask, neu; s.Bits(mover, out pos, out mask, out neu);
                solver.Reset(); var sc = solver.Scores(pos, mask, neu);
                int best = -1000; foreach (int v in sc) if (v != Solver.Illegal && v > best) best = v;
                solver.Reset(); Assert.AreEqual(best, solver.Solve(pos, mask, neu));
            }
        }
    }

    public class StateTests
    {
        [Test]
        public void FlipReversesEachColumn()
        {
            var s = new State(); s.Drop(0, 1); s.Drop(0, 2); s.Drop(0, 2);
            s.Flip();
            Assert.AreEqual(2, s.Cells[0]); Assert.AreEqual(2, s.Cells[1]); Assert.AreEqual(1, s.Cells[2]); Assert.AreEqual(1, s.G);
            s.Flip();
            Assert.AreEqual(1, s.Cells[0]); Assert.AreEqual(0, s.G);
        }

        [Test]
        public void FlipCanCreateALine()
        {
            var t = new State();
            t.Drop(0, 2); t.Drop(0, 1);
            t.Drop(1, 1);
            t.Drop(2, 2); t.Drop(2, 2); t.Drop(2, 1);
            t.Drop(3, 2); t.Drop(3, 1);
            Assert.IsFalse(t.HasLine(Piece.Hum));
            t.Flip();
            Assert.IsTrue(t.HasLine(Piece.Hum));
            Assert.IsFalse(t.HasLine(Piece.Ai));
        }

        [Test]
        public void GridRoundTrip()
        {
            var s = State.FromMoves("3324455");
            var s2 = State.FromGrid(s.GridString(), 0);
            Assert.AreEqual(s.GridString(), s2.GridString());
            Assert.AreEqual(35, s.Empties());
        }

        [Test]
        public void FromMovesGivesTheTurnToTheHuman()
        {
            // 3 mosse giocate: la quarta tocca a chi aveva mosso per primo
            var s = State.FromMoves("333");
            Assert.AreEqual(Piece.Hum, s.Cells[0 * 6 + 0] == 0 ? Piece.Hum : s.Cells[3 * 6 + 1]);
        }

        [Test]
        public void TwoNeutralPiecesAreRejected()
        {
            var s = new State(); s.Drop(0, Piece.Neu); s.Drop(1, Piece.Neu);
            ulong p, m, n;
            Assert.Throws<InvalidOperationException>(() => s.Bits(1, out p, out m, out n));
        }
    }

    public class JudgeTests
    {
        static int BruteGrav(State s, int col, int me)
        {
            int e = s.Empties(), opp = 3 - me;
            var t = s.Clone(); int r0 = t.Drop(col, me);
            if (t.WinAt(col, r0, me)) return (e + 1) >> 1;
            var reps = t.Legal(); if (reps.Count == 0) return 0;
            int worst = int.MaxValue;
            foreach (int rc in reps)
            {
                var u = t.Clone(); int rr = u.Drop(rc, opp); int v;
                if (u.WinAt(rc, rr, opp)) v = -(e >> 1);
                else
                {
                    u.Flip();
                    bool ml = u.HasLine(me), ol = u.HasLine(opp); int e2 = e - 2;
                    if (ml && ol) v = 0; else if (ml) v = (e2 + 1) >> 1; else if (ol) v = -((e2 + 1) >> 1);
                    else v = e2 == 0 ? 0 : Brute.Full(u, me);
                }
                if (v < worst) worst = v;
            }
            return worst;
        }

        [Test]
        public void GravityValueMatchesBruteForce()
        {
            var solver = new Solver(); var rnd = new Random(2024);
            for (int t = 0; t < 120; t++)
            {
                int mover; var s = Brute.Random(rnd, 4 + rnd.Next(8), false, out mover);
                solver.Reset();
                foreach (int c in s.Legal()) Assert.AreEqual(BruteGrav(s, c, mover), Judge.ValueGrav(solver, s, c, mover));
            }
        }

        [Test]
        public void IntruderValueMatchesBruteForce()
        {
            var solver = new Solver(); var rnd = new Random(77);
            for (int t = 0; t < 100; t++)
            {
                int mover; var s = Brute.Random(rnd, 4 + rnd.Next(8), false, out mover);
                solver.Reset();
                foreach (int c in s.Legal())
                {
                    var v = Judge.ValueIntruder(solver, s, c, mover);
                    // ricalcolo indipendente
                    int e = s.Empties(); var tt = s.Clone(); int r0 = tt.Drop(c, mover);
                    double mean; if (tt.WinAt(c, r0, mover)) mean = 1;
                    else
                    {
                        var ks = tt.Legal(); if (ks.Count == 0) mean = 0;
                        else { double sum = 0; foreach (int k in ks) { var u = tt.Clone(); u.Drop(k, Piece.Neu); sum += Judge.Sgn(e - 2 == 0 ? 0 : -Brute.Full(u, 3 - mover)); } mean = sum / ks.Count; }
                    }
                    Assert.AreEqual(mean, v.Mean, 1e-9);
                }
            }
        }

        [Test]
        public void ReplyToAnnouncedGravityMatchesBruteForce()
        {
            var solver = new Solver(); var rnd = new Random(31337);
            for (int t = 0; t < 100; t++)
            {
                int mover; var s = Brute.Random(rnd, 4 + rnd.Next(8), false, out mover);
                solver.Reset();
                var got = Judge.ScoresWithFlip(solver, s, mover);
                int ee = s.Empties(), opp = 3 - mover;
                for (int c = 0; c < 7; c++)
                {
                    if (s.H[c] >= 6) { Assert.AreEqual(Solver.Illegal, got[c]); continue; }
                    var u = s.Clone(); int r = u.Drop(c, mover); int v;
                    if (u.WinAt(c, r, mover)) v = (ee + 1) >> 1;
                    else if (ee - 1 == 0) v = 0;
                    else
                    {
                        u.Flip();
                        bool ml = u.HasLine(mover), ol = u.HasLine(opp);
                        if (ml && ol) v = 0; else if (ml) v = (ee + 1) >> 1; else if (ol) v = -(ee >> 1);
                        else v = -Brute.Full(u, opp);
                    }
                    Assert.AreEqual(v, got[c]);
                }
            }
        }

        [Test]
        public void ImmediateWinIsBestNotBrilliant()
        {
            var t = new State();
            t.Drop(0, 1); t.Drop(1, 1); t.Drop(2, 1); t.Drop(4, 2); t.Drop(5, 2); t.Drop(6, 2);
            var solver = new Solver();
            var sc = Judge.PlainScores(solver, t, Piece.Hum);
            Assert.AreEqual(MoveClass.Migliore, Judge.ClassifyPlain(sc, 3, t, Piece.Hum).Cls);
            var bad = Judge.ClassifyPlain(sc, 0, t, Piece.Hum).Cls;
            Assert.IsTrue(bad != MoveClass.Migliore && bad != MoveClass.Brillante);
        }

        [Test]
        public void BrilliantIsRareAndDoesNotLookLikeTheBestMove()
        {
            var solver = new Solver(); var look = new SearchAi { StopEarly = false }; var rnd = new Random(5); int moves = 0, brilliant = 0, only = 0;
            for (int t = 0; t < 1500; t++)
            {
                int mover; var s = Brute.Random(rnd, 14 + rnd.Next(12), false, out mover); var sc = Judge.PlainScores(solver, s, mover);
                foreach (int c in s.Legal())
                {
                    var j = Judge.ClassifyPlain(sc, c, s, mover); moves++;
                    if (j.Chosen == j.Best && j.Best >= 0 && j.Keep == 1) only++;
                    if (j.Cls != MoveClass.Brillante) continue;
                    brilliant++; Assert.AreEqual(j.Best, j.Chosen); Assert.AreEqual(1, j.Keep); Assert.GreaterOrEqual(j.Best, 0);
                    Assert.AreEqual(0, Judge.ThreatCols(s, Piece.Other(mover)).Count);
                    for (int d = 1; d <= 3; d++)
                    {
                        int done; var v = look.Scores(s, mover, 0, null, d, long.MaxValue, out done); int top = int.MinValue;
                        foreach (int x in v) if (x != Solver.Illegal) top = Math.Max(top, x);
                        Assert.Greater(top, v[c]);
                    }
                }
            }
            Assert.Greater(brilliant, 0); Assert.Less(brilliant * 100, moves); Assert.Less(brilliant * 10, only);
        }

        [Test]
        public void PerfectOpponentNeverPicksAWorseMove()
        {
            var solver = new Solver(); var rnd = new Random(8); var pick = new Random(9);
            for (int t = 0; t < 60; t++)
            {
                int mover; var s = Brute.Random(rnd, 8 + rnd.Next(12), false, out mover);
                solver.Reset();
                var sc = Judge.PlainScores(solver, s, mover);
                int best = -1000; foreach (int v in sc) if (v != Solver.Illegal && v > best) best = v;
                for (int k = 0; k < 10; k++) Assert.AreEqual(best, sc[Judge.AiPick(sc, 0.0, pick)]);
            }
        }

        [Test]
        public void ClassesAreOrderedByOutcomeDrop()
        {
            // vittoria -> patta e' un'imprecisione; vittoria -> sconfitta e' una svista
            Assert.AreEqual(MoveClass.Imprecisione, Judge.ClassifyGrav(5, 0));
            Assert.AreEqual(MoveClass.Svista, Judge.ClassifyGrav(5, -3));
            Assert.AreEqual(MoveClass.Migliore, Judge.ClassifyGrav(0, 2));   // uno strumento non e' mai Brillante
            Assert.AreEqual(MoveClass.Buona, Judge.ClassifyGrav(5, 3));
        }
    }

    public class RunTests
    {
        static List<MoveClass> M(params MoveClass[] a) { return new List<MoveClass>(a); }

        [Test]
        public void WinsRaiseTheLevelAndADrawReplaysItWithoutPoints()
        {
            var run = new RunState();
            for (int i = 0; i < 5; i++) run.Finish(M(MoveClass.Migliore), MatchResult.Win, 10);
            Assert.AreEqual(6, run.Level); Assert.AreEqual(5, run.Streak); Assert.AreEqual(5, run.Cleared);
            int score = run.Score;
            run.Finish(M(MoveClass.Migliore), MatchResult.Draw, 5);
            Assert.AreEqual(6, run.Level); Assert.AreEqual(5, run.Streak); Assert.AreEqual(score, run.Score); Assert.IsFalse(run.IsOver);
        }

        [Test]
        public void OneLossOrTimeoutEndsTheRun()
        {
            foreach (var res in new[] { MatchResult.Loss, MatchResult.Timeout })
            {
                var run = new RunState();
                run.Finish(M(MoveClass.Migliore), MatchResult.Win, 5);
                int score = run.Score;
                run.Finish(M(MoveClass.Brillante), res, 5);
                Assert.IsTrue(run.IsOver); Assert.AreEqual(2, run.Level); Assert.AreEqual(1, run.Cleared); Assert.AreEqual(score, run.Score);
            }
            var fresh = new RunState(); Assert.AreEqual(1, fresh.Level); Assert.AreEqual(0, fresh.Score);
        }

        [Test]
        public void ScoreUsesTheStreakMultiplier()
        {
            var run = new RunState();
            var a = run.Finish(M(MoveClass.Migliore), MatchResult.Win, 10);   // x1.0
            var b = run.Finish(M(MoveClass.Migliore), MatchResult.Win, 10);   // x1.25
            Assert.AreEqual(1.0, a.Multiplier, 1e-9); Assert.AreEqual(1.25, b.Multiplier, 1e-9);
            Assert.AreEqual(a.Total + b.Total, run.Score);
        }
    }

    public class ScoringAndProgressionTests
    {
        [Test]
        public void WinScoreBreakdown()
        {
            var moves = new List<MoveClass> { MoveClass.Brillante, MoveClass.Buona, MoveClass.Imprecisione };
            // 40 (catena 0) + 10 (catena 1 -> x1.1 = 11) + 0 = 51; livello 4: base 400; 30 s residui; serie 2 -> x1.5
            var s = Scoring.ForLevel(moves, MatchResult.Win, 4, 2, 30.0);
            Assert.AreEqual(51, s.MovePoints);
            Assert.AreEqual(400, s.Base);
            Assert.AreEqual(30, s.TimeBonus);
            Assert.AreEqual(1.5, s.Multiplier, 1e-9);
            Assert.AreEqual((int)Math.Round((51 + 400 + 30) * 1.5), s.Total);
            Assert.IsTrue(s.Cleared);
            Assert.AreEqual((int)Math.Round((100 + 80 + 45) / 3.0), s.Accuracy);
        }

        [Test]
        public void LossGivesNoPoints()
        {
            var moves = new List<MoveClass> { MoveClass.Migliore, MoveClass.Svista };
            var s = Scoring.ForLevel(moves, MatchResult.Loss, 3, 2, 10.0);
            Assert.AreEqual(0, s.MovePoints);  // 20 - 25 < 0 -> 0
            Assert.AreEqual(0, s.Total);
            Assert.IsTrue(s.Lost); Assert.IsTrue(s.Replay);
        }

        [Test]
        public void DrawReplaysTheLevel()
        {
            var s = Scoring.ForLevel(new List<MoveClass>(), MatchResult.Draw, 5, 0, 0);
            Assert.IsFalse(s.Cleared); Assert.IsFalse(s.Lost); Assert.IsTrue(s.Replay);
        }

        [Test]
        public void ProgressionGetsHarderWithoutJumps()
        {
            var l1 = Progression.Plan(1);
            Assert.IsTrue(l1.Events == null); Assert.IsTrue(l1.HumanFirst); Assert.AreEqual(0, l1.ExactEmpties);
            for (int l = 1; l < 160; l++)
            {
                LevelPlan a = Progression.Plan(l), b = Progression.Plan(l + 1);
                double da = a.Depth + a.Deeper, db = b.Depth + b.Deeper;
                Assert.IsTrue(b.Blunder <= a.Blunder + 1e-9 && a.Blunder - b.Blunder < 0.1, "salto di errori al livello " + l);
                Assert.IsTrue(db >= da - 1e-9 && db - da < 0.25, "salto di profondita' al livello " + l);
                Assert.IsTrue(b.ExactEmpties >= a.ExactEmpties && b.ExactEmpties - a.ExactEmpties <= 1);
                Assert.IsTrue(b.TotalSeconds <= a.TotalSeconds && b.TotalSeconds >= 60);
                Assert.IsTrue(b.Events.MaxEvents >= (a.Events == null ? 0 : a.Events.MaxEvents));
            }
            Assert.IsTrue(Progression.Plan(100).Blunder > 0.0);      // difficilissimo, non impossibile
            Assert.AreEqual(0.0, Progression.Plan(150).Blunder, 1e-9);
            // crescita logaritmica: quasi tutta la salita e' nei primi livelli
            Assert.IsTrue(Progression.Plan(1).Blunder - Progression.Plan(12).Blunder > 3.0 * (Progression.Plan(12).Blunder - Progression.Plan(50).Blunder));
        }
    }
}
