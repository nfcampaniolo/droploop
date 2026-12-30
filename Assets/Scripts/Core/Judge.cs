using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>Buona per il giocatore si chiama «Neutra»: il risultato non cambia.</summary>
    public enum MoveClass { Brillante, Migliore, Buona, Imprecisione, Svista }

    public struct Judgement
    {
        public MoveClass Cls;
        public int Best;      // punteggio della mossa ottima
        public double Chosen; // punteggio della mossa giocata (per l'Intruso: esito medio)
        public int Keep;      // quante mosse conservano l'esito migliore (vale solo se la mossa giocata e' la migliore)
        public int E;         // caselle vuote prima della mossa
        public bool Estimated; // true = voto dalla ricerca euristica (apertura / eventi pendenti), non dal solutore esatto
    }

    public struct IntruderValue
    {
        public int[] Vals;
        public double Mean;
        public int Min;
    }

    /// <summary>
    /// Voto delle mosse, valore delle mosse speciali e scelta dell'avversario. Tutto sul solutore esatto.
    /// Porting 1:1 di engine2.js (reference/web-prototype), verificato con gli stessi test.
    /// </summary>
    public static class Judge
    {
        public static int Sgn(int x) { return x > 0 ? 1 : x < 0 ? -1 : 0; }
        /// <summary>Mosse proprie per vincere (score &gt; 0) con E caselle vuote.</summary>
        public static int WinN(int score, int E) { return ((E + 1) >> 1) - score + 1; }
        /// <summary>Mosse avversarie per vincere (score &lt; 0).</summary>
        public static int LoseN(int score, int E) { return (E >> 1) + 1 + score; }

        static int[] PlainScoresImpl(Solver solver, State s, int mover)
        {
            ulong pos, mask, neu;
            s.Bits(mover, out pos, out mask, out neu);
            return solver.Scores(pos, mask, neu);
        }
        public static int[] PlainScores(Solver solver, State s, int mover) { return PlainScoresImpl(solver, s, mover); }

        static int SolveFor(Solver solver, State s, int mover)
        {
            ulong pos, mask, neu;
            s.Bits(mover, out pos, out mask, out neu);
            return solver.Solve(pos, mask, neu);
        }

        public static List<int> ThreatCols(State s, int pl)
        {
            var t = new List<int>();
            foreach (int c in s.Legal())
            {
                var u = s.Clone();
                int r = u.Drop(c, pl);
                if (u.WinAt(c, r, pl)) t.Add(c);
            }
            return t;
        }

        static int MaxLegal(int[] sc)
        {
            int best = int.MinValue;
            for (int i = 0; i < 7; i++) if (sc[i] != Solver.Illegal && sc[i] > best) best = sc[i];
            return best;
        }

        /// <summary>Giudizio di una mossa normale. Brillante e' rara: l'unica che conserva l'esito, lontana dalla fine e che non sembra la migliore (Hidden). sc = punteggi esatti di tutte le colonne prima della mossa.</summary>
        public static Judgement ClassifyPlain(int[] sc, int col, State s, int mover)
        {
            int E = s.Empties();
            int best = MaxLegal(sc);
            int ch = sc[col];
            int bs = Sgn(best), cs = Sgn(ch);
            int keep = 0, nleg = 0;
            for (int i = 0; i < 7; i++) if (sc[i] != Solver.Illegal) { nleg++; if (Sgn(sc[i]) == bs) keep++; }
            var j = new Judgement { Best = best, Chosen = ch, Keep = keep, E = E };
            if (ch == best)
            {
                j.Cls = MoveClass.Migliore;
                var u = s.Clone();
                int r = u.Drop(col, mover);
                bool immediate = u.WinAt(col, r, mover);
                bool forced = ThreatCols(s, Piece.Other(mover)).Count > 0;
                if (bs >= 0 && keep == 1 && !immediate && !forced && nleg > 1)
                {
                    bool deep;
                    if (bs > 0) deep = WinN(best, E) >= 4;
                    else
                    {
                        int minL = 99;
                        for (int i = 0; i < 7; i++) if (sc[i] != Solver.Illegal && sc[i] < 0) minL = Math.Min(minL, LoseN(sc[i], E));
                        deep = minL >= 3;
                    }
                    if (deep && Hidden(s, col, mover)) j.Cls = MoveClass.Brillante;
                }
                return j;
            }
            if (cs == bs) { j.Cls = MoveClass.Buona; return j; }
            j.Cls = bs - cs == 1 ? MoveClass.Imprecisione : MoveClass.Svista;
            return j;
        }

        /// <summary>Quante mosse in avanti si guarda "a prima vista".</summary>
        public const int SightDepth = 3;

        /// <summary>La mossa non si vede: guardando avanti 1, 2 e 3 mosse (senza eventi) c'e' sempre un'altra colonna che sembra migliore.</summary>
        public static bool Hidden(State s, int col, int mover)
        {
            var sight = new SearchAi { StopEarly = false };
            for (int d = 1; d <= SightDepth; d++)
            {
                int done; bool better = false; var look = sight.Scores(s, mover, 0, null, d, long.MaxValue, out done);
                foreach (int v in look) if (v != Solver.Illegal && v > look[col]) better = true;
                if (!better) return false;
            }
            return true;
        }

        /// <summary>La colonna che a prima vista sembra la migliore.</summary>
        public static int Tempting(State s, int mover)
        {
            int done, best = -1; var look = new SearchAi { StopEarly = false }.Scores(s, mover, 0, null, SightDepth, long.MaxValue, out done);
            foreach (int c in new[] { 3, 2, 4, 1, 5, 0, 6 }) if (look[c] != Solver.Illegal && (best < 0 || look[c] > look[best])) best = c;
            return best;
        }

        // ---- Mosse speciali --------------------------------------------------------------

        /// <summary>
        /// Valore (dal punto di vista di chi muove, stessa scala dei punteggi normali) di
        /// "gioco la colonna col e annuncio la Gravita'": dopo la risposta avversaria ogni colonna si ribalta.
        /// Se il ribaltamento crea linee per entrambi e' patta.
        /// </summary>
        public static int ValueGrav(Solver solver, State s, int col, int me)
        {
            int E = s.Empties(), opp = Piece.Other(me);
            var t = s.Clone();
            int r0 = t.Drop(col, me);
            if (t.WinAt(col, r0, me)) return (E + 1) >> 1;
            var replies = t.Legal();
            if (replies.Count == 0) return 0;
            int worst = int.MaxValue;
            foreach (int rc in replies)
            {
                var u = t.Clone();
                int rr = u.Drop(rc, opp);
                int v;
                if (u.WinAt(rc, rr, opp)) v = -(E >> 1);
                else
                {
                    u.Flip();
                    bool ml = u.HasLine(me), ol = u.HasLine(opp);
                    int E2 = E - 2;
                    if (ml && ol) v = 0;
                    else if (ml) v = (E2 + 1) >> 1;
                    else if (ol) v = -((E2 + 1) >> 1);
                    else if (E2 == 0) v = 0;
                    else v = SolveFor(solver, u, me);
                }
                if (v < worst) worst = v;
            }
            return worst;
        }

        /// <summary>"Gioco la colonna col e cade un Intruso (pedina neutra) in una colonna a caso": esiti per ogni colonna d'arrivo.</summary>
        public static IntruderValue ValueIntruder(Solver solver, State s, int col, int me)
        {
            int E = s.Empties(), opp = Piece.Other(me);
            var t = s.Clone();
            int r0 = t.Drop(col, me);
            if (t.WinAt(col, r0, me)) return new IntruderValue { Vals = new[] { (E + 1) >> 1 }, Mean = 1, Min = 1 };
            var ks = t.Legal();
            if (ks.Count == 0) return new IntruderValue { Vals = new[] { 0 }, Mean = 0, Min = 0 };
            var vals = new int[ks.Count];
            double sum = 0; int min = 1;
            for (int i = 0; i < ks.Count; i++)
            {
                var u = t.Clone();
                u.Drop(ks[i], Piece.Neu);
                vals[i] = E - 2 == 0 ? 0 : -SolveFor(solver, u, opp);
                int sg = Sgn(vals[i]);
                sum += sg; if (sg < min) min = sg;
            }
            return new IntruderValue { Vals = vals, Mean = sum / ks.Count, Min = min };
        }

        /// <summary>
        /// Punteggi per chi RISPONDE a una Gravita' annunciata: dopo la sua mossa la scacchiera si ribalta.
        /// s = posizione dopo la mossa di chi ha armato. Colonne piene: Illegal.
        /// </summary>
        public static int[] ScoresWithFlip(Solver solver, State s, int mover)
        {
            int E = s.Empties(), opp = Piece.Other(mover);
            var res = new int[7];
            for (int c = 0; c < 7; c++) res[c] = Solver.Illegal;
            foreach (int c in s.Legal())
            {
                var u = s.Clone();
                int r = u.Drop(c, mover);
                int v;
                if (u.WinAt(c, r, mover)) v = (E + 1) >> 1;
                else if (E - 1 == 0) v = 0;
                else
                {
                    u.Flip();
                    bool ml = u.HasLine(mover), ol = u.HasLine(opp);
                    if (ml && ol) v = 0;
                    else if (ml) v = (E + 1) >> 1;
                    else if (ol) v = -(E >> 1);
                    else v = -SolveFor(solver, u, opp);
                }
                res[c] = v;
            }
            return res;
        }

        /// <summary>Uno strumento non e' mai Brillante: il merito e' suo, non della mossa trovata.</summary>
        public static MoveClass ClassifyGrav(int best, int val)
        {
            int bs = Sgn(best), cs = Sgn(val);
            if (val >= best) return MoveClass.Migliore;
            if (cs == bs) return MoveClass.Buona;
            return bs - cs == 1 ? MoveClass.Imprecisione : MoveClass.Svista;
        }

        public static MoveClass ClassifyIntruder(int best, IntruderValue v)
        {
            int bs = Sgn(best);
            double x = v.Mean;
            if (x > bs + 0.05) return MoveClass.Migliore;
            if (x >= bs - 0.05) return MoveClass.Buona;
            return bs - x < 0.75 ? MoveClass.Imprecisione : MoveClass.Svista;
        }

        /// <summary>Scelta dell'avversario: la mossa migliore; con probabilita' `blunder` una peggiore.</summary>
        public static int AiPick(int[] sc, double blunder, Random rnd)
        {
            int best = MaxLegal(sc);
            var bestCols = new List<int>(); var worse = new List<int>();
            int[] pref = { 3, 2, 4, 1, 5, 0, 6 };
            foreach (int c in pref)
            {
                if (sc[c] == Solver.Illegal) continue;
                if (sc[c] == best) bestCols.Add(c); else worse.Add(c);
            }
            if (worse.Count > 0 && rnd.NextDouble() < blunder) return worse[(int)(rnd.NextDouble() * worse.Count)];
            return rnd.NextDouble() < 0.7 ? bestCols[0] : bestCols[(int)(rnd.NextDouble() * bestCols.Count)];
        }
    }
}
