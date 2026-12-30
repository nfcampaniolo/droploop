using System;
using System.Threading;

namespace Catena4.Core
{
    /// <summary>
    /// Solutore esatto di Forza 4 (7x6) a bitboard, con una pedina neutra opzionale (l'Intruso).
    /// Porting da C del solutore verificato (vedi reference/tools/solver.c).
    ///
    /// Layout dei bit: colonna c = bit c*7 .. c*7+5, il bit c*7+6 e' una sentinella sempre a zero; riga 0 = fondo.
    ///   pos  = pedine di chi deve muovere
    ///   mask = tutte le caselle occupate (neutra compresa)
    ///   neu  = pedina neutra (al massimo una)
    /// Punteggio per chi muove: > 0 vince, 0 patta, &lt; 0 perde. Una vittoria con E caselle vuote prima della mossa
    /// vincente vale (E+1)/2: piu' e' presto, piu' vale. Simmetrico per le sconfitte.
    ///
    /// NON e' thread-safe (la tabella e' dell'istanza): usa un'istanza per thread, oppure serializza le chiamate.
    /// Una chiamata costa da pochi ms a qualche centinaio di ms a seconda della posizione: mai sul thread principale.
    /// </summary>
    public sealed class Solver
    {
        public const int Illegal = -99;

        /// <summary>Voci della tabella (2^n, 10 byte l'una): 18 MB di norma, di piu' per i calcoli lunghi della revisione.</summary>
        public const int DefaultLog = 21;
        readonly int _shift;
        const ulong Bottom = 1UL | (1UL << 7) | (1UL << 14) | (1UL << 21) | (1UL << 28) | (1UL << 35) | (1UL << 42);
        const ulong BoardMask = Bottom * 63UL;
        static readonly int[] Order = { 3, 2, 4, 1, 5, 0, 6 };

        readonly ulong[] _ttKey;
        readonly sbyte[] _ttLo, _ttHi;
        readonly ulong[] _mv = new ulong[44 * 7];
        readonly int[] _sc = new int[44 * 7];

        public Solver() : this(DefaultLog) { }
        public Solver(int tableLog)
        {
            _shift = 64 - tableLog;
            _ttKey = new ulong[1 << tableLog]; _ttLo = new sbyte[1 << tableLog]; _ttHi = new sbyte[1 << tableLog];
        }

        public long Nodes;

        // tetto di lavoro: oltre `_stop` nodi, o se il token viene annullato, il calcolo si interrompe e i risultati non valgono
        long _stop = long.MaxValue; CancellationToken _cancel;
        /// <summary>L'ultimo calcolo e' stato interrotto: quello che ha restituito va scartato.</summary>
        public bool Aborted { get; private set; }
        /// <summary>Da qui in poi al massimo `nodes` nodi (in tutto, su piu' chiamate). long.MaxValue = nessun limite.</summary>
        public void Limit(long nodes, CancellationToken cancel) { _stop = nodes == long.MaxValue ? nodes : Nodes + nodes; _cancel = cancel; Aborted = false; }

        public void Reset() { Array.Clear(_ttKey, 0, _ttKey.Length); }

        internal static int Pop(ulong x)
        {
            unchecked
            {
                x = x - ((x >> 1) & 0x5555555555555555UL);
                x = (x & 0x3333333333333333UL) + ((x >> 2) & 0x3333333333333333UL);
                x = (x + (x >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
                return (int)((x * 0x0101010101010101UL) >> 56);
            }
        }

        internal static ulong PossibleMask(ulong mask) { return (mask + Bottom) & BoardMask; }
        internal static ulong ColMask(int c) { return 63UL << (c * 7); }

        // Caselle vuote che completerebbero un quattro per il giocatore con le pedine p.
        internal static ulong WinCells(ulong p, ulong mask)
        {
            ulong r = (p << 1) & (p << 2) & (p << 3);
            ulong q = (p << 7) & (p << 14);
            r |= q & (p << 21);
            r |= q & (p >> 7);
            q = (p >> 7) & (p >> 14);
            r |= q & (p << 7);
            r |= q & (p >> 21);
            q = (p << 6) & (p << 12);
            r |= q & (p << 18);
            r |= q & (p >> 6);
            q = (p >> 6) & (p >> 12);
            r |= q & (p << 6);
            r |= q & (p >> 18);
            q = (p << 8) & (p << 16);
            r |= q & (p << 24);
            r |= q & (p >> 8);
            q = (p >> 8) & (p >> 16);
            r |= q & (p << 8);
            r |= q & (p >> 24);
            return r & (BoardMask ^ mask);
        }

        static ulong MakeKey(ulong pos, ulong mask, ulong neu)
        {
            ulong k = pos + mask;
            if (neu != 0UL)
            {
                ulong low = neu & (~neu + 1UL);
                k |= (ulong)(Pop(low - 1UL) + 1) << 49;
            }
            return k | (1UL << 63);
        }

        int IndexOf(ulong key)
        {
            unchecked { return (int)((key * 0x9E3779B97F4A7C15UL) >> _shift); }
        }

        int Negamax(ulong pos, ulong mask, ulong neu, int alpha, int beta)
        {
            if (Aborted) return 0;
            if (++Nodes > _stop || ((Nodes & 4095) == 0 && _cancel.IsCancellationRequested)) { Aborted = true; return 0; }
            int nb = Pop(mask), E = 42 - nb;
            ulong poss = PossibleMask(mask);
            ulong opp = (pos ^ mask) & ~neu;
            ulong ow = WinCells(opp, mask);
            ulong forced = poss & ow;
            if (forced != 0UL)
            {
                if ((forced & (forced - 1UL)) != 0UL) return -(E / 2);
                poss = forced;
            }
            ulong next = poss & ~(ow >> 1);
            if (next == 0UL) return -(E / 2);
            if (nb >= 40) return 0;

            int lo = -((E - 2) / 2), hi = (E - 1) / 2;
            ulong key = MakeKey(pos, mask, neu);
            int ix = IndexOf(key);
            if (_ttKey[ix] == key)
            {
                if (_ttLo[ix] > lo) lo = _ttLo[ix];
                if (_ttHi[ix] < hi) hi = _ttHi[ix];
            }
            if (lo >= hi) return lo;
            if (lo >= beta) return lo;
            if (hi <= alpha) return hi;
            if (alpha < lo) alpha = lo;
            if (beta > hi) beta = hi;

            int bi = nb * 7, n = 0;
            for (int i = 0; i < 7; i++)
            {
                ulong m = next & ColMask(Order[i]);
                if (m == 0UL) continue;
                int s = Pop(WinCells(pos | m, mask | m));
                int j = n++;
                while (j > 0 && _sc[bi + j - 1] < s)
                {
                    _sc[bi + j] = _sc[bi + j - 1];
                    _mv[bi + j] = _mv[bi + j - 1];
                    j--;
                }
                _sc[bi + j] = s;
                _mv[bi + j] = m;
            }

            ulong npos = (pos ^ mask) & ~neu;
            int a0 = alpha, best = -1000;
            for (int i = 0; i < n; i++)
            {
                int s = -Negamax(npos, mask | _mv[bi + i], neu, -beta, -alpha);
                if (Aborted) return 0;
                if (s > best) best = s;
                if (best > alpha) alpha = best;
                if (alpha >= beta) break;
            }

            if (best <= a0) { if (best < hi) hi = best; }
            else if (best >= beta) { if (best > lo) lo = best; }
            else { lo = hi = best; }
            _ttKey[ix] = key;
            _ttLo[ix] = (sbyte)lo;
            _ttHi[ix] = (sbyte)hi;
            return best;
        }

        /// <summary>Punteggio esatto per chi muove (pos = sue pedine).</summary>
        public int Solve(ulong pos, ulong mask, ulong neu) { return Solve(pos, mask, neu, -21, 21); }

        /// <summary>Come Solve, ma serve solo sapere dove cade tra alpha e beta: un punteggio fuori viene riportato al bordo. Molto piu' veloce.</summary>
        public int Solve(ulong pos, ulong mask, ulong neu, int alpha, int beta)
        {
            int nb = Pop(mask), E = 42 - nb;
            if ((WinCells(pos, mask) & PossibleMask(mask)) != 0UL) return (E + 1) / 2;
            int mn = Math.Max(-(E / 2), alpha), mx = Math.Min((E + 1) / 2, beta);
            while (mn < mx && !Aborted)
            {
                int med = mn + (mx - mn) / 2;
                if (med <= 0 && mn / 2 < med) med = mn / 2;
                else if (med >= 0 && mx / 2 > med) med = mx / 2;
                int r = Negamax(pos, mask, neu, med, med + 1);
                if (r <= med) mx = r; else mn = r;
            }
            return mn;
        }

        /// <summary>Solo l'esito: -1 perde, 0 patta, 1 vince (molto piu' veloce).</summary>
        public int Outcome(ulong pos, ulong mask, ulong neu)
        {
            int nb = Pop(mask), E = 42 - nb;
            if ((WinCells(pos, mask) & PossibleMask(mask)) != 0UL) return 1;
            if (E <= 0) return 0;
            int r = Negamax(pos, mask, neu, -1, 1);
            return r >= 1 ? 1 : (r <= -1 ? -1 : 0);
        }

        /// <summary>Punteggio esatto di ogni colonna per chi muove; Illegal se la colonna e' piena.</summary>
        public int[] Scores(ulong pos, ulong mask, ulong neu)
        {
            var res = new int[7];
            int E = 42 - Pop(mask);
            ulong poss = PossibleMask(mask);
            ulong wc = WinCells(pos, mask) & poss;
            for (int c = 0; c < 7; c++)
            {
                ulong m = poss & ColMask(c);
                if (m == 0UL) res[c] = Illegal;
                else if ((wc & m) != 0UL) res[c] = (E + 1) / 2;
                else res[c] = -Solve((pos ^ mask) & ~neu, mask | m, neu);
            }
            return res;
        }
    }
}
