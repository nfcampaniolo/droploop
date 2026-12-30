using System;

namespace Catena4.Core
{
    /// <summary>
    /// Libro delle aperture: il punteggio esatto (scala del Solver) di ogni posizione con poche pedine, dove il solutore impiegherebbe
    /// secondi. Il file contiene solo i valori delle posizioni con `Ply` pedine, calcolati una volta per tutte (reference/tools/make_book.c):
    /// le posizioni si ricostruiscono qui, nello stesso ordine, e quelle con meno pedine si ricavano dalle successive.
    /// Condiviso e di sola lettura: si puo' interrogare da qualsiasi thread. Senza libro tutto funziona, ma l'apertura resta stimata.
    /// </summary>
    public static class OpeningBook
    {
        sealed class Data { public int Ply; public ulong[][] Keys; public sbyte[][] Values; }
        static volatile Data _d;

        public static bool Loaded { get { return _d != null; } }
        /// <summary>Numero massimo di pedine coperto; -1 senza libro.</summary>
        public static int Ply { get { var d = _d; return d == null ? -1 : d.Ply; } }
        public static void Unload() { _d = null; }

        static ulong Mirror(ulong b)
        {
            ulong r = 0UL;
            for (int c = 0; c < 7; c++) r |= ((b >> (c * 7)) & 127UL) << ((6 - c) * 7);
            return r;
        }
        /// <summary>La posizione e la sua immagine allo specchio valgono uguale: si tiene la chiave piu' piccola.</summary>
        static ulong Key(ulong pos, ulong mask) { return Math.Min(pos + mask, Mirror(pos) + Mirror(mask)); }

        /// <summary>Costa qualche centinaio di ms: fuori dal thread principale. bytes = numero di pedine, poi un valore per posizione. Ritorna false se il file non corrisponde.</summary>
        public static bool Load(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2 || bytes[0] < 1 || bytes[0] > 12) return false;
            int ply = bytes[0];
            var d = new Data { Ply = ply, Keys = new ulong[ply + 1][], Values = new sbyte[ply + 1][] };
            // posizioni: (pos, mask) per ogni numero di pedine, ordinate per chiave
            var pos = new ulong[ply + 1][]; var mask = new ulong[ply + 1][];
            d.Keys[0] = new[] { 0UL }; pos[0] = new[] { 0UL }; mask[0] = new[] { 0UL };
            for (int p = 0; p < ply; p++)
            {
                int n = d.Keys[p].Length, m = 0;
                var k = new ulong[n * 7]; var ix = new int[n * 7];
                for (int i = 0; i < n; i++)
                {
                    ulong poss = Solver.PossibleMask(mask[p][i]), wins = Solver.WinCells(pos[p][i], mask[p][i]);
                    for (int c = 0; c < 7; c++)
                    {
                        ulong b = poss & Solver.ColMask(c);
                        if (b == 0UL || (wins & b) != 0UL) continue;             // colonna piena o partita finita
                        k[m] = Key(pos[p][i] ^ mask[p][i], mask[p][i] | b); ix[m++] = i * 7 + c;
                    }
                }
                Array.Sort(k, ix, 0, m);
                int u = 0; for (int i = 0; i < m; i++) if (i == 0 || k[i] != k[i - 1]) u++;
                d.Keys[p + 1] = new ulong[u]; pos[p + 1] = new ulong[u]; mask[p + 1] = new ulong[u];
                for (int i = 0, j = 0; i < m; i++)
                {
                    if (i > 0 && k[i] == k[i - 1]) continue;
                    int from = ix[i] / 7;
                    ulong mk = mask[p][from] | (Solver.PossibleMask(mask[p][from]) & Solver.ColMask(ix[i] % 7));
                    d.Keys[p + 1][j] = k[i]; pos[p + 1][j] = pos[p][from] ^ mask[p][from]; mask[p + 1][j++] = mk;
                }
            }
            if (bytes.Length != d.Keys[ply].Length + 1) return false;
            d.Values[ply] = new sbyte[bytes.Length - 1];
            Buffer.BlockCopy(bytes, 1, d.Values[ply], 0, bytes.Length - 1);
            for (int p = ply - 1; p >= 0; p--)
            {
                d.Values[p] = new sbyte[d.Keys[p].Length];
                for (int i = 0; i < d.Values[p].Length; i++)
                {
                    ulong poss = Solver.PossibleMask(mask[p][i]), wins = Solver.WinCells(pos[p][i], mask[p][i]);
                    int best = int.MinValue;
                    if ((poss & wins) != 0UL) best = (42 - p + 1) / 2;
                    else
                        for (int c = 0; c < 7; c++)
                        {
                            ulong b = poss & Solver.ColMask(c); if (b == 0UL) continue;
                            int j = Array.BinarySearch(d.Keys[p + 1], Key(pos[p][i] ^ mask[p][i], mask[p][i] | b));
                            best = Math.Max(best, -d.Values[p + 1][j]);
                        }
                    d.Values[p][i] = (sbyte)best;
                }
            }
            _d = d; return true;
        }

        /// <summary>Punteggio esatto per chi muove, se la posizione e' nel libro (dopo un ribaltamento puo' non esserci).</summary>
        public static bool TryGet(ulong pos, ulong mask, ulong neu, out int score)
        {
            score = 0; var d = _d;
            if (d == null || neu != 0UL) return false;
            int n = Solver.Pop(mask); if (n > d.Ply) return false;
            int i = Array.BinarySearch(d.Keys[n], Key(pos, mask));
            if (i < 0) return false;
            score = d.Values[n][i]; return true;
        }
    }
}
