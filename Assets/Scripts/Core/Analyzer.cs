using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>Fotografia della partita prima di una mossa.</summary>
    public sealed class Position
    {
        public State S;
        public int Ply;                 // mosse gia' giocate (di entrambi)
        public GameEvent[] Events;      // eventi in coda (di sistema e armati dal giocatore)
        public Position(State s, int ply, IList<GameEvent> events)
        {
            S = s.Clone(); Ply = ply;
            Events = new GameEvent[events == null ? 0 : events.Count];
            for (int i = 0; i < Events.Length; i++) Events[i] = events[i].Copy();
        }
    }

    /// <summary>
    /// Sceglie tra solutore esatto e ricerca euristica. Esatto solo quando e' davvero esatto: pochi dischi mancanti, nessun evento pendente
    /// (o la sola Gravita' armata dal giocatore, che sappiamo risolvere) e al massimo una pedina neutra.
    /// Da usare fuori dal thread principale: nell'apertura/centro partita puo' impiegare centinaia di millisecondi.
    /// </summary>
    public sealed class Analyzer
    {
        public readonly Solver Exact = new Solver();
        readonly SearchAi _ai = new SearchAi();
        public int ExactMaxEmpties = 28;
        public bool LastWasExact;
        public int LastDepth;

        public bool CanUseExact(Position p)
        {
            if (p.S.Empties() > ExactMaxEmpties) return false;
            if (p.S.NeutralCount() > 1) return false;
            if (p.Events.Length == 0) return true;
            return false;
        }

        static bool IsLonePlayerFlip(Position p)
        {
            return p.Events.Length == 1 && p.Events[0].Kind == EventKind.Gravity && p.Events[0].Source == EventSource.Player && p.Events[0].AtPly == p.Ply + 1;
        }

        /// <summary>Punteggi di ogni colonna per `mover`. Solver.Illegal = colonna piena.</summary>
        public int[] Scores(Position p, int mover, int maxDepth, long nodeBudget)
        {
            if (p.S.Empties() <= ExactMaxEmpties && p.S.NeutralCount() <= 1)
            {
                if (p.Events.Length == 0) { LastWasExact = true; LastDepth = 99; return Judge.PlainScores(Exact, p.S, mover); }
                if (IsLonePlayerFlip(p)) { LastWasExact = true; LastDepth = 99; return Judge.ScoresWithFlip(Exact, p.S, mover); }
            }
            int d; var sc = _ai.Scores(p.S, mover, p.Ply, p.Events, maxDepth, nodeBudget, out d);
            LastWasExact = false; LastDepth = d;
            return sc;
        }

        static int Max(int[] sc) { int b = int.MinValue; foreach (int v in sc) if (v != Solver.Illegal && v > b) b = v; return b; }

        /// <summary>Scelta dell'avversario. La mossa e' l'ottima, tranne con probabilita' `blunder` (una peggiore a caso).</summary>
        public int AiMove(Position p, double blunder, int maxDepth, long nodeBudget, Random rnd) { return AiMove(p, blunder, maxDepth, nodeBudget, 28, rnd); }

        /// <summary>exactEmpties: sopra questo numero di caselle libere l'avversario ragiona solo fino a maxDepth, senza solutore perfetto.</summary>
        public int AiMove(Position p, double blunder, int maxDepth, long nodeBudget, int exactEmpties, Random rnd)
        {
            int keep = ExactMaxEmpties; ExactMaxEmpties = Math.Min(keep, exactEmpties);
            try { return Judge.AiPick(Scores(p, Piece.Ai, maxDepth, nodeBudget), blunder, rnd); }
            finally { ExactMaxEmpties = keep; }
        }

        // ---- voto delle mosse -------------------------------------------------------------

        /// <summary>Soglie del voto stimato, in unita' della valutazione euristica (una "doppietta" vale 2, un "tris" 5).</summary>
        public static MoveClass ClassifyHeuristic(int best, double chosen)
        {
            bool bestWin = best >= SearchAi.WinThreshold, bestLoss = best <= -SearchAi.WinThreshold;
            bool chWin = chosen >= SearchAi.WinThreshold, chLoss = chosen <= -SearchAi.WinThreshold;
            if (bestWin) { if (chWin) return chosen >= best ? MoveClass.Migliore : MoveClass.Buona; return chLoss ? MoveClass.Svista : MoveClass.Imprecisione; }
            if (bestLoss) return chosen >= best ? MoveClass.Migliore : MoveClass.Buona;   // tutte perdono: si premia chi resiste di piu'
            if (chLoss) return MoveClass.Svista;
            if (chWin) return MoveClass.Brillante;
            double d = best - chosen;
            if (d <= 0.0001) return MoveClass.Migliore;
            if (d <= 6) return MoveClass.Buona;
            if (d <= 20) return MoveClass.Imprecisione;
            return MoveClass.Svista;
        }

        /// <summary>Voto di una mossa del giocatore (col, con eventuale mossa speciale annunciata) nella posizione `before`.</summary>
        public Judgement Rate(Position before, int col, SpecialKind special, int maxDepth, long nodeBudget)
        {
            int me = Piece.Hum;
            bool exactOk = CanUseExact(before);
            var sc = Scores(before, me, maxDepth, nodeBudget);
            bool plainExact = LastWasExact;
            int best = Max(sc);
            if (special == SpecialKind.None)
            {
                if (plainExact) { var j = Judge.ClassifyPlain(sc, col, before.S, me); return j; }
                return new Judgement { Cls = ClassifyHeuristic(best, sc[col]), Best = best, Chosen = sc[col], Estimated = true, E = before.S.Empties() };
            }
            if (special == SpecialKind.Gravity)
            {
                if (exactOk && plainExact)
                {
                    int val = Judge.ValueGrav(Exact, before.S, col, me);
                    return new Judgement { Cls = Judge.ClassifyGrav(best, val), Best = best, Chosen = val, E = before.S.Empties() };
                }
                var evs = new List<GameEvent>(before.Events);
                evs.Add(new GameEvent { Kind = EventKind.Gravity, Source = EventSource.Player, AnnouncedAtPly = before.Ply, AtPly = before.Ply + 2 });
                int d; var sc2 = _ai.Scores(before.S, me, before.Ply, evs, maxDepth, nodeBudget, out d);
                return new Judgement { Cls = ClassifyHeuristic(best, sc2[col]), Best = best, Chosen = sc2[col], Estimated = true, E = before.S.Empties() };
            }
            // Intruso
            if (exactOk && plainExact)
            {
                var iv = Judge.ValueIntruder(Exact, before.S, col, me);
                return new Judgement { Cls = Judge.ClassifyIntruder(best, iv), Best = best, Chosen = iv.Mean, E = before.S.Empties() };
            }
            {
                var t = before.S.Clone(); int r0 = t.Drop(col, me);
                if (t.IsWin(col, r0, me)) return new Judgement { Cls = MoveClass.Migliore, Best = best, Chosen = best, Estimated = true, E = before.S.Empties() };
                var ks = t.Legal(); double sum = 0;
                foreach (int k in ks)
                {
                    var u = t.Clone(); u.Drop(k, Piece.Neu);
                    int dd; var evs = new List<GameEvent>(before.Events);
                    var sc3 = _ai.Scores(u, Piece.Ai, before.Ply + 1, evs, Math.Max(1, maxDepth - 1), nodeBudget / 4 + 1, out dd);
                    double v = u.Empties() == 0 ? 0 : -Max(sc3);
                    if (v > SearchAi.Win) v = SearchAi.Win; if (v < -SearchAi.Win) v = -SearchAi.Win;
                    sum += v;
                }
                double mean = ks.Count > 0 ? sum / ks.Count : 0;
                return new Judgement { Cls = ClassifyHeuristic(best, mean), Best = best, Chosen = mean, Estimated = true, E = before.S.Empties() };
            }
        }
    }
}
