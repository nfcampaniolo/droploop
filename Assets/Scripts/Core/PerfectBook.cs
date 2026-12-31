using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>
    /// Le risposte perfette del Maestro Ignoto nell'apertura, quando il solutore impiegherebbe troppo. Comincia sempre il giocatore, quindi
    /// bastano le posizioni raggiungibili quando il Maestro ha giocato sempre la mossa del libro. Il file contiene solo le mosse
    /// (reference/tools/MakePerfect.cs): primo byte quante mosse del Maestro copre, poi una colonna per posizione; le posizioni si ricostruiscono
    /// qui nello stesso ordine. Condiviso e di sola lettura dopo Load.
    /// </summary>
    public static class PerfectBook
    {
        static volatile Dictionary<ulong, sbyte> _d;
        public static bool Loaded { get { return _d != null; } }
        public static int Count { get { var d = _d; return d == null ? 0 : d.Count; } }
        public static void Unload() { _d = null; }

        static ulong Mirror(ulong b)
        {
            ulong r = 0UL; for (int c = 0; c < 7; c++) r |= ((b >> (c * 7)) & 127UL) << ((6 - c) * 7); return r;
        }

        /// <summary>Posizioni (pos = pedine di chi muove, mask) in cui tocca al Maestro, dopo che ha risposto a quelle precedenti: una sola tra le due immagini allo specchio, ordinate.</summary>
        public static List<ulong[]> Next(List<ulong[]> before, IList<int> moves)
        {
            var found = new SortedDictionary<ulong, ulong[]>();
            int n = before == null ? 1 : before.Count;
            for (int i = 0; i < n; i++)
            {
                ulong mine = 0UL, mask = 0UL;                       // pedine del giocatore, che ora muove
                if (before != null)
                {
                    ulong b = Solver.PossibleMask(before[i][1]) & Solver.ColMask(moves[i]);
                    if ((Solver.WinCells(before[i][0], before[i][1]) & b) != 0UL) continue;       // il Maestro ha vinto
                    mine = before[i][0] ^ before[i][1]; mask = before[i][1] | b;
                }
                ulong wins = Solver.WinCells(mine, mask);
                for (int c = 0; c < 7; c++)
                {
                    ulong m = Solver.PossibleMask(mask) & Solver.ColMask(c);
                    if (m == 0UL || (wins & m) != 0UL) continue;
                    ulong mk = mask | m, ps = mine ^ mask, k = ps + mk, k2 = Mirror(ps) + Mirror(mk);
                    if (k2 < k) { ps = Mirror(ps); mk = Mirror(mk); k = k2; }
                    found[k] = new[] { ps, mk };
                }
            }
            return new List<ulong[]>(found.Values);
        }

        /// <summary>Qualche decina di ms: fuori dal thread principale. false se il file non corrisponde.</summary>
        public static bool Load(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2 || bytes[0] < 1 || bytes[0] > 8) return false;
            var d = new Dictionary<ulong, sbyte>(bytes.Length); List<ulong[]> level = null; int[] moves = null; int at = 1;
            for (int l = 0; l < bytes[0]; l++)
            {
                level = Next(level, moves); moves = new int[level.Count];
                if (at + level.Count > bytes.Length) return false;
                for (int i = 0; i < level.Count; i++)
                {
                    moves[i] = bytes[at++];
                    if (moves[i] > 6 || (Solver.PossibleMask(level[i][1]) & Solver.ColMask(moves[i])) == 0UL) return false;
                    d[level[i][0] + level[i][1]] = (sbyte)moves[i];
                }
            }
            if (at != bytes.Length) return false;
            _d = d; return true;
        }

        /// <summary>La mossa del libro per chi muove; -1 se la posizione non c'e'.</summary>
        public static int Move(ulong pos, ulong mask)
        {
            var d = _d; if (d == null) return -1;
            sbyte c; ulong k = pos + mask, k2 = Mirror(pos) + Mirror(mask);
            if (k <= k2) return d.TryGetValue(k, out c) ? c : -1;
            return d.TryGetValue(k2, out c) ? 6 - c : -1;
        }
    }
}
