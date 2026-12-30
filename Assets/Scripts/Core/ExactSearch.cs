using System;
using System.Collections.Generic;
using System.Threading;

namespace Catena4.Core
{
    /// <summary>
    /// Valore esatto di ogni mossa con gli eventi gia' annunciati. Gravita' e Intruso annunciati sono deterministici (si sa quando e dove):
    /// si provano tutte le mosse fino all'ultimo evento, poi decide il Solver (o il libro delle aperture). Il Turbo non tocca la tavola.
    /// Unica cosa fuori dal calcolo: gli eventi non ancora annunciati, che nessuno puo' conoscere.
    /// </summary>
    public sealed class ExactSearch
    {
        // dentro la ricerca: ±(Full - mosse che mancano alla fine), 0 = patta. Cosi' si confrontano anche partite con un Intruso in mezzo
        const int Full = 100;
        static readonly int[] Order = { 3, 2, 4, 1, 5, 0, 6 };
        readonly Solver _sv;
        GameEvent[] _ev; int _lastEvent;

        public ExactSearch(Solver solver) { _sv = solver; }

        /// <summary>Punteggi di ogni colonna per `mover` nella scala del Solver (Illegal = piena); null se servono piu' di `nodes` nodi o se si annulla.</summary>
        public int[] Scores(Position p, int mover, long nodes, CancellationToken cancel)
        {
            Prepare(p, null);
            _sv.Limit(nodes, cancel);
            try
            {
                var s = p.S.Clone(); int E = s.Empties(); var res = new int[7];
                for (int c = 0; c < 7; c++)
                {
                    res[c] = s.H[c] >= 6 ? Solver.Illegal : ToScore(Move(s, c, mover, p.Ply, -Full, Full), E);
                    if (_sv.Aborted) return null;
                }
                return res;
            }
            finally { _sv.Limit(long.MaxValue, CancellationToken.None); }
        }

        /// <summary>
        /// Quanto basta per votare `col`: esatti il suo punteggio e quello della mossa migliore; delle altre colonne solo quello che decide il voto
        /// (se conservano l'esito e se perdono subito). Judge.ClassifyPlain da' lo stesso voto che con Scores, in una frazione del tempo.
        /// </summary>
        public int[] ScoresForGrade(Position p, int mover, int col, long nodes, CancellationToken cancel)
        {
            Prepare(p, null);
            _sv.Limit(nodes, cancel);
            try
            {
                var s = p.S.Clone(); int E = s.Empties(), ply = p.Ply; var res = new int[7];
                int chosen = Move(s, col, mover, ply, -Full, Full), best = chosen, at = col;
                foreach (int c in Order)
                {
                    res[c] = s.H[c] >= 6 ? Solver.Illegal : -(E >> 1);
                    if (c == col || s.H[c] >= 6 || _sv.Aborted) continue;
                    int v = Move(s, c, mover, ply, best, Full);
                    if (v > best) { best = v; at = c; }
                }
                if (at == col && best >= 0)
                {
                    bool only = true; int keep = best > 0 ? 1 : 0;
                    foreach (int c in Order)
                        if (c != col && s.H[c] < 6 && !_sv.Aborted && Move(s, c, mover, ply, keep - 1, keep) >= keep) { res[c] = keep; only = false; }
                    if (only && best == 0)                                 // l'unica che non perde: conta quanto in fretta perdono le altre
                        foreach (int c in Order)
                            if (c != col && s.H[c] < 6 && !_sv.Aborted && Move(s, c, mover, ply, 4 - Full, 5 - Full) > 4 - Full) res[c] = 2 - (E >> 1);
                }
                res[col] = ToScore(chosen, E); res[at] = ToScore(best, E);
                return _sv.Aborted ? null : res;
            }
            finally { _sv.Limit(long.MaxValue, CancellationToken.None); }
        }

        /// <summary>
        /// Una mossa che ottiene `score`, il valore gia' noto della posizione per chi muove; -1 se il calcolo si interrompe.
        /// A parita' preferisce la colonna `first` (la parata di una minaccia), poi il centro.
        /// </summary>
        public int BestMove(Position p, int mover, int score, int first, long nodes, CancellationToken cancel)
        {
            Prepare(p, null);
            _sv.Limit(nodes, cancel);
            try
            {
                var s = p.S.Clone(); int E = s.Empties();
                int target = score > 0 ? Full + 1 - 2 * Judge.WinN(score, E) : score < 0 ? 2 * Judge.LoseN(score, E) - 1 - Full : 0;
                for (int i = first < 0 ? 0 : -1; i < 7; i++)
                {
                    int c = i < 0 ? first : Order[i];
                    if (s.H[c] >= 6) continue;
                    int v = Move(s, c, mover, p.Ply, target - 1, target);
                    if (_sv.Aborted) return -1;
                    if (v >= target) return c;
                }
                return -1;
            }
            finally { _sv.Limit(long.MaxValue, CancellationToken.None); }
        }

        /// <summary>Come Scores ma per una sola mossa, giocata annunciando la Gravita' (scatta dopo la risposta). false = calcolo interrotto.</summary>
        public bool TryGravity(Position p, int mover, int col, long nodes, CancellationToken cancel, out int score)
        {
            Prepare(p, new GameEvent { Kind = EventKind.Gravity, Source = EventSource.Player, AnnouncedAtPly = p.Ply + 1, AtPly = p.Ply + 2 });
            _sv.Limit(nodes, cancel);
            score = ToScore(Move(p.S.Clone(), col, mover, p.Ply, -Full, Full), p.S.Empties());
            bool ok = !_sv.Aborted;
            _sv.Limit(long.MaxValue, CancellationToken.None);
            return ok;
        }

        void Prepare(Position p, GameEvent extra)
        {
            var l = new List<GameEvent>();
            foreach (var e in p.Events) if (e.Kind != EventKind.Turbo && e.AtPly > p.Ply) l.Add(e);
            if (extra != null) l.Add(extra);
            _ev = l.ToArray(); _lastEvent = -1;
            foreach (var e in _ev) _lastEvent = Math.Max(_lastEvent, e.AtPly);
        }

        static int Farther(int v) { return v > 0 ? v - 1 : v < 0 ? v + 1 : 0; }

        /// <summary>Valore della mossa per chi la fa. Lascia s com'era.</summary>
        int Move(State s, int c, int mover, int ply, int alpha, int beta)
        {
            int r = s.Drop(c, mover), v, np = ply + 1;
            if (s.IsWin(c, r, mover)) v = Full - 1;
            else if (s.Empties() == 0) v = 0;
            else
            {
                var t = s; var lo = LineOutcome.None;
                foreach (var e in _ev)
                    if (e.AtPly == np) { int ec, er; if (t == s) t = s.Clone(); lo = EventFx.Apply(t, e, out ec, out er); }
                if (lo == LineOutcome.Both) v = 0;
                else if (lo != LineOutcome.None) v = (lo == LineOutcome.HumOnly) == (mover == Piece.Hum) ? Full - 1 : 1 - Full;
                else if (t.Empties() == 0) v = 0;
                else v = -Farther(Best(t, Piece.Other(mover), np, -beta - 1, -alpha + 1));      // un passo piu' lontano: finestra allargata di uno
            }
            s.Undrop(c);
            return v;
        }

        int Best(State s, int mover, int ply, int alpha, int beta)
        {
            if (ply >= _lastEvent) return Leaf(s, mover, alpha, beta);
            int best = -Full;
            foreach (int c in Order)
            {
                if (s.H[c] >= 6) continue;
                int v = Move(s, c, mover, ply, alpha, beta);
                if (_sv.Aborted) return 0;
                if (v > best) best = v;
                if (best > alpha) alpha = best;
                if (alpha >= beta) break;
            }
            return best;
        }

        int Leaf(State s, int mover, int alpha, int beta)
        {
            ulong pos, mask, neu; s.Bits(mover, out pos, out mask, out neu);
            int E = s.Empties(), sc;
            if (!OpeningBook.TryGet(pos, mask, neu, out sc))
            {
                int lo = -(E >> 1), hi = (E + 1) >> 1;
                while (lo < hi && FromScore(lo + 1, E) <= alpha) lo++;
                while (hi > lo && FromScore(hi - 1, E) >= beta) hi--;
                sc = _sv.Solve(pos, mask, neu, lo, hi);
            }
            return FromScore(sc, E);
        }

        static int FromScore(int sc, int E) { return sc > 0 ? Full + 1 - 2 * Judge.WinN(sc, E) : sc < 0 ? 2 * Judge.LoseN(sc, E) - Full : 0; }

        /// <summary>Inverso di FromScore; un ribaltamento puo' chiudere la partita anche sulla mossa dell'altro, e conta nel turno in cui avviene.</summary>
        static int ToScore(int v, int E)
        {
            if (v == 0) return 0;
            int plies = Full - Math.Abs(v);
            return v > 0 ? ((E + 1) >> 1) - plies / 2 : (plies + 1) / 2 - 1 - (E >> 1);
        }
    }
}
