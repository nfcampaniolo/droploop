using System;
using System.Collections.Generic;
using System.Threading;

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
        public readonly Solver Exact;
        readonly SearchAi _ai = new SearchAi();
        readonly ExactSearch _exactSearch;
        /// <summary>Annulla il calcolo esatto in corso (la revisione, quando si chiude).</summary>
        public CancellationToken Cancel;
        public Analyzer() : this(Solver.DefaultLog) { }
        public Analyzer(int tableLog) { Exact = new Solver(tableLog); _exactSearch = new ExactSearch(Exact); }
        public int ExactMaxEmpties = 28;
        public bool LastWasExact;
        public int LastDepth;
        /// <summary>I punteggi usati dall'ultimo voto: esatti quello giocato e il migliore (vedi ExactSearch.ScoresForGrade).</summary>
        public int[] LastScores;

        /// <summary>Finale senza eventi che toccano la tavola: il solutore da solo basta sempre, ed e' una posizione che si puo' rigiocare (Riscatti).</summary>
        public static bool IsPlainEndgame(Position p)
        {
            if (p.S.Empties() > 28 || p.S.NeutralCount() > 1) return false;
            foreach (var e in p.Events) if (e.Kind != EventKind.Turbo) return false;
            return true;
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

        /// <summary>Il giocatore ha un quattro pronto: se toccasse a lui chiuderebbe subito.</summary>
        public static bool Threatened(Position p)
        {
            var s = p.S.Clone();
            for (int c = 0; c < 7; c++)
            {
                if (s.H[c] >= 6) continue;
                int r = s.Drop(c, Piece.Hum); bool win = s.IsWin(c, r, Piece.Hum); s.Undrop(c);
                if (win) return true;
            }
            return false;
        }

        /// <summary>Come AiMove, ma solo tra le mosse che non lasciano chiudere subito il giocatore (se ce ne sono). Conta anche gli eventi in arrivo.</summary>
        public int Parry(Position p, double blunder, int maxDepth, long nodeBudget, int exactEmpties, Random rnd)
        {
            int d; var reply = _ai.Scores(p.S, Piece.Ai, p.Ply, p.Events, 2, long.MaxValue, out d);
            int keep = ExactMaxEmpties; ExactMaxEmpties = Math.Min(keep, exactEmpties);
            try
            {
                var sc = Scores(p, Piece.Ai, maxDepth, nodeBudget); bool any = false;
                for (int c = 0; c < 7; c++) if (reply[c] != Solver.Illegal && reply[c] > -SearchAi.WinThreshold) any = true;
                if (any) for (int c = 0; c < 7; c++) if (reply[c] <= -SearchAi.WinThreshold) sc[c] = Solver.Illegal;
                return Judge.AiPick(sc, blunder, rnd);
            }
            finally { ExactMaxEmpties = keep; }
        }

        /// <summary>
        /// La mossa migliore in assoluto, senza eventi: la vittoria piu' rapida o la sconfitta piu' lontana. Nell'apertura viene dal PerfectBook,
        /// poi dal solutore fino in fondo. A parita' preferisce il centro.
        /// </summary>
        public int PerfectMove(State s, int mover)
        {
            ulong pos, mask, neu; s.Bits(mover, out pos, out mask, out neu);
            int col = neu == 0UL ? PerfectBook.Move(pos, mask) : -1; if (col >= 0) return col;
            int best = 0, E = s.Empties(); ulong poss = Solver.PossibleMask(mask), wins = Solver.WinCells(pos, mask) & poss;
            foreach (int c in new[] { 3, 2, 4, 1, 5, 0, 6 })
            {
                ulong m = poss & Solver.ColMask(c); if (m == 0UL) continue;
                if ((wins & m) != 0UL) return c;
                int v = -Exact.Solve((pos ^ mask) & ~neu, mask | m, neu, -21, col < 0 ? 21 : -best);      // interessa solo se batte la migliore
                if (col < 0 || v > best) { best = v; col = c; }
            }
            return col;
        }

        // ---- voto delle mosse -------------------------------------------------------------

        /// <summary>
        /// Voto stimato. Una differenza di valutazione non basta per dare un errore: confrontata col solutore, sbagliava una volta su due.
        /// Imprecisione e Svista solo se la ricerca ha trovato la vittoria mancata o la sconfitta. Svista solo se sono provate entrambe. Brillante mai: va dimostrata.
        /// </summary>
        public static MoveClass ClassifyHeuristic(int best, double chosen)
        {
            bool bestWin = best >= SearchAi.WinThreshold, bestLoss = best <= -SearchAi.WinThreshold;
            bool chWin = chosen >= SearchAi.WinThreshold, chLoss = chosen <= -SearchAi.WinThreshold;
            if (bestWin) { if (chWin) return chosen >= best ? MoveClass.Migliore : MoveClass.Buona; return chLoss ? MoveClass.Svista : MoveClass.Imprecisione; }
            if (bestLoss) return chosen >= best ? MoveClass.Migliore : MoveClass.Buona;   // tutte perdono: si premia chi resiste di piu'
            if (chLoss) return MoveClass.Imprecisione;   // perde, ma non si sa se prima si vinceva: Svista sarebbe giusta una volta su quattro
            return best - chosen <= 0.0001 ? MoveClass.Migliore : MoveClass.Buona;
        }

        /// <summary>Punteggi esatti di ogni colonna, eventi annunciati compresi; null se non bastano `nodes` nodi.</summary>
        public int[] ExactScores(Position p, int mover, long nodes) { return _exactSearch.Scores(p, mover, nodes, Cancel); }

        /// <summary>Una mossa che ottiene il valore gia' noto della posizione; -1 se non si e' trovata nei nodi dati.</summary>
        public int BestMove(Position p, int mover, int score, int first, long nodes) { return _exactSearch.BestMove(p, mover, score, first, nodes, Cancel); }

        /// <summary>Voto di una mossa del giocatore (col, con eventuale mossa speciale annunciata) nella posizione `before`.</summary>
        public Judgement Rate(Position before, int col, SpecialKind special, int maxDepth, long nodeBudget)
        {
            return Rate(before, Piece.Hum, col, special, IsPlainEndgame(before) ? long.MaxValue : Progression.RateExactNodes, maxDepth, nodeBudget);
        }

        /// <summary>Voto esatto se bastano `exactNodes` nodi, altrimenti stimato con la ricerca limitata (Judgement.Estimated).</summary>
        public Judgement Rate(Position before, int me, int col, SpecialKind special, long exactNodes, int maxDepth, long nodeBudget)
        {
            var exact = _exactSearch.ScoresForGrade(before, me, col, exactNodes, Cancel);
            return exact != null ? RateWith(exact, true, before, me, col, special, exactNodes, maxDepth, nodeBudget)
                                 : RateWith(HeuristicScores(before, me, maxDepth, nodeBudget), false, before, me, col, special, exactNodes, maxDepth, nodeBudget);
        }

        int[] HeuristicScores(Position p, int mover, int maxDepth, long nodeBudget)
        {
            int d; var sc = _ai.Scores(p.S, mover, p.Ply, p.Events, maxDepth, nodeBudget, out d);
            LastWasExact = false; LastDepth = d;
            return sc;
        }

        Judgement RateWith(int[] sc, bool exact, Position before, int me, int col, SpecialKind special, long exactNodes, int maxDepth, long nodeBudget)
        {
            LastScores = sc;
            int best = Max(sc), E = before.S.Empties();
            if (special == SpecialKind.None)
                return exact ? Judge.ClassifyPlain(sc, col, before.S, me)
                             : new Judgement { Cls = ClassifyHeuristic(best, sc[col]), Best = best, Chosen = sc[col], Estimated = true, E = E };
            if (special == SpecialKind.Gravity)
            {
                int val;
                if (exact && _exactSearch.TryGravity(before, me, col, exactNodes, Cancel, out val))
                    return new Judgement { Cls = Judge.ClassifyGrav(best, val), Best = best, Chosen = val, E = E };
                if (exact) best = Max(HeuristicScores(before, me, maxDepth, nodeBudget));      // le due scale non si confrontano
                var evs = new List<GameEvent>(before.Events);
                evs.Add(new GameEvent { Kind = EventKind.Gravity, Source = EventSource.Player, AnnouncedAtPly = before.Ply, AtPly = before.Ply + 2 });
                int d; var sc2 = _ai.Scores(before.S, me, before.Ply, evs, maxDepth, nodeBudget, out d);
                return new Judgement { Cls = ClassifyHeuristic(best, sc2[col]), Best = best, Chosen = sc2[col], Estimated = true, E = E };
            }
            // Intruso
            if (exact && IsPlainEndgame(before))
            {
                var iv = Judge.ValueIntruder(Exact, before.S, col, me);
                return new Judgement { Cls = Judge.ClassifyIntruder(best, iv), Best = best, Chosen = iv.Mean, E = E };
            }
            {
                if (exact) best = Max(HeuristicScores(before, me, maxDepth, nodeBudget));
                var t = before.S.Clone(); int r0 = t.Drop(col, me);
                if (t.IsWin(col, r0, me)) return new Judgement { Cls = MoveClass.Migliore, Best = best, Chosen = best, Estimated = true, E = E };
                var ks = t.Legal(); double sum = 0;
                foreach (int k in ks)
                {
                    var u = t.Clone(); u.Drop(k, Piece.Neu);
                    int dd; var evs = new List<GameEvent>(before.Events);
                    var sc3 = _ai.Scores(u, Piece.Other(me), before.Ply + 1, evs, Math.Max(1, maxDepth - 1), nodeBudget / 4 + 1, out dd);
                    double v = u.Empties() == 0 ? 0 : -Max(sc3);
                    if (v > SearchAi.Win) v = SearchAi.Win; if (v < -SearchAi.Win) v = -SearchAi.Win;
                    sum += v;
                }
                double mean = ks.Count > 0 ? sum / ks.Count : 0;
                return new Judgement { Cls = ClassifyHeuristic(best, mean), Best = best, Chosen = mean, Estimated = true, E = E };
            }
        }
    }
}
