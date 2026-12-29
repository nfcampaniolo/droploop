using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>
    /// Ricerca a profondita' limitata (negamax + alfa-beta, approfondimento iterativo con budget di nodi) che conosce gli eventi
    /// in coda. Serve nell'apertura, dove il solutore esatto e' troppo lento, e ogni volta che c'e' un evento pendente.
    /// Punteggi: +-(Win+profondita') per matto visto, altrimenti valutazione euristica (finestre da quattro).
    /// </summary>
    public sealed class SearchAi
    {
        public const int Win = 100000;
        public const int WinThreshold = 90000;
        const int Inf = 1000000000;
        static readonly int[] Order = { 3, 2, 4, 1, 5, 0, 6 };
        static readonly int[][] Windows = BuildWindows();

        public long Nodes;
        /// <summary>Si ferma appena trova una vittoria forzata (o tutte sconfitte). Disattivato solo nei test, che vogliono l'esito di ogni colonna.</summary>
        public bool StopEarly = true;
        long _budget; bool _aborted; bool _checkBudget;
        GameEvent[] _ev = new GameEvent[0];

        static int[][] BuildWindows()
        {
            var list = new List<int[]>();
            int[][] dirs = { new[] { 1, 0 }, new[] { 0, 1 }, new[] { 1, 1 }, new[] { 1, -1 } };
            foreach (var d in dirs)
                for (int c = 0; c < 7; c++) for (int r = 0; r < 6; r++)
                {
                    int ec = c + 3 * d[0], er = r + 3 * d[1];
                    if (ec < 0 || ec >= 7 || er < 0 || er >= 6) continue;
                    var w = new int[4];
                    for (int k = 0; k < 4; k++) w[k] = (c + d[0] * k) * 6 + (r + d[1] * k);
                    list.Add(w);
                }
            return list.ToArray();
        }

        static int Eval(State s, int me)
        {
            int opp = 3 - me, v = 0;
            for (int i = 0; i < Windows.Length; i++)
            {
                var w = Windows[i]; int a = 0, b = 0; bool dead = false;
                for (int k = 0; k < 4; k++)
                {
                    int x = s.Cells[w[k]];
                    // le celle sopra l'altezza della colonna sono vuote
                    if (x == 0) continue;
                    if (x == me) a++; else if (x == opp) b++; else { dead = true; break; }
                }
                if (dead || (a > 0 && b > 0)) continue;
                if (a == 3) v += 5; else if (a == 2) v += 2; else if (b == 3) v -= 5; else if (b == 2) v -= 2;
            }
            for (int r = 0; r < s.H[3]; r++) { int x = s.Cells[3 * 6 + r]; if (x == me) v += 3; else if (x == opp) v -= 3; }
            return v;
        }

        GameEvent EventAt(int ply)
        {
            for (int i = 0; i < _ev.Length; i++) if (_ev[i].AtPly == ply) return _ev[i];
            return null;
        }

        /// <summary>Valore (per chi ha mosso) dopo una mossa che ha completato o no la partita; null = continua.</summary>
        int Search(State s, int mover, int ply, int depth, int alpha, int beta)
        {
            Nodes++;
            if (_checkBudget && Nodes > _budget) { _aborted = true; return 0; }
            if (depth == 0) return Eval(s, mover);
            int opp = 3 - mover, best = -Inf; bool any = false;
            for (int i = 0; i < 7; i++)
            {
                int c = Order[i];
                if (s.H[c] >= 6) continue;
                any = true;
                int r = s.Drop(c, mover); int np = ply + 1; int v;
                if (s.IsWin(c, r, mover)) v = Win + depth;
                else
                {
                    var e = EventAt(np);
                    if (e == null) v = s.Empties() == 0 ? 0 : -Search(s, opp, np, depth - 1, -beta, -alpha);
                    else
                    {
                        var t = s.Clone(); int ec, er;
                        var lo = EventFx.Apply(t, e, out ec, out er);
                        bool mine = mover == Piece.Hum ? lo == LineOutcome.HumOnly : lo == LineOutcome.AiOnly;
                        bool theirs = mover == Piece.Hum ? lo == LineOutcome.AiOnly : lo == LineOutcome.HumOnly;
                        if (lo == LineOutcome.Both) v = 0;
                        else if (mine) v = Win + depth;
                        else if (theirs) v = -(Win + depth);
                        else v = t.Empties() == 0 ? 0 : -Search(t, opp, np, depth - 1, -beta, -alpha);
                    }
                }
                s.Undrop(c);
                if (_aborted) return 0;
                if (v > best) best = v;
                if (best > alpha) alpha = best;
                if (alpha >= beta) break;
            }
            return any ? best : 0;
        }

        int[] RootScores(State root, int mover, int ply, int depth)
        {
            var res = new int[7];
            for (int c = 0; c < 7; c++) res[c] = Solver.Illegal;
            var s = root.Clone();
            int opp = 3 - mover;
            for (int c = 0; c < 7; c++)
            {
                if (s.H[c] >= 6) continue;
                int r = s.Drop(c, mover); int np = ply + 1; int v;
                if (s.IsWin(c, r, mover)) v = Win + depth;
                else
                {
                    var e = EventAt(np);
                    State t = s; int dummyC, dummyR; LineOutcome lo = LineOutcome.None;
                    if (e != null) { t = s.Clone(); lo = EventFx.Apply(t, e, out dummyC, out dummyR); }
                    bool mine = mover == Piece.Hum ? lo == LineOutcome.HumOnly : lo == LineOutcome.AiOnly;
                    bool theirs = mover == Piece.Hum ? lo == LineOutcome.AiOnly : lo == LineOutcome.HumOnly;
                    if (lo == LineOutcome.Both) v = 0;
                    else if (mine) v = Win + depth;
                    else if (theirs) v = -(Win + depth);
                    else v = t.Empties() == 0 ? 0 : -Search(t, opp, np, depth - 1, -Inf, Inf);
                }
                s.Undrop(c);
                if (_aborted) return null;
                res[c] = v;
            }
            return res;
        }

        /// <summary>
        /// Punteggi di ogni colonna per `mover` (Solver.Illegal se piena). Approfondisce fino a maxDepth o finche' il budget di nodi lo permette;
        /// la profondita' 1 e' sempre completata. Si ferma prima se tutte le mosse sono decise (vittoria o sconfitta forzata).
        /// </summary>
        public int[] Scores(State root, int mover, int ply, IList<GameEvent> events, int maxDepth, long nodeBudget, out int depthDone)
        {
            _ev = new GameEvent[events == null ? 0 : events.Count];
            for (int i = 0; i < _ev.Length; i++) _ev[i] = events[i];
            Nodes = 0; _budget = nodeBudget; _aborted = false;
            int[] last = null; depthDone = 0;
            for (int d = 1; d <= maxDepth; d++)
            {
                _checkBudget = d > 1; _aborted = false;
                var sc = RootScores(root, mover, ply, d);
                if (sc == null) break;
                last = sc; depthDone = d;
                int best = -Inf; for (int c = 0; c < 7; c++) if (sc[c] != Solver.Illegal && sc[c] > best) best = sc[c];
                if (!StopEarly) continue;
                if (best >= WinThreshold) break;                 // vittoria forzata trovata
                bool allLost = true; for (int c = 0; c < 7; c++) if (sc[c] != Solver.Illegal && sc[c] > -WinThreshold) allLost = false;
                if (allLost) break;
            }
            return last;
        }
    }
}
