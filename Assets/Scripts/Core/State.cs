using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    public static class Piece
    {
        public const int Hum = 1;   // il giocatore
        public const int Ai = 2;    // l'avversario
        public const int Neu = 3;   // pedina neutra (Intruso)
        public static int Other(int p) { return 3 - p; }
    }

    /// <summary>
    /// Stato logico "dal muro": colonna c contiene H[c] dischi, Cells[c*6+i] e' l'i-esimo a partire dal lato verso cui cade.
    /// G dice solo da che parte guarda la gravita' (0 = giu', 1 = su): non cambia le regole, serve a disegnare.
    /// </summary>
    public sealed class State
    {
        public const int W = 7, H6 = 6;
        public readonly int[] Cells = new int[42];
        public readonly int[] H = new int[7];
        public int G;

        public State Clone()
        {
            var s = new State();
            Array.Copy(Cells, s.Cells, 42);
            Array.Copy(H, s.H, 7);
            s.G = G;
            return s;
        }

        public int Empties() { int n = 0; for (int c = 0; c < 7; c++) n += H[c]; return 42 - n; }
        public int Get(int c, int r)
        {
            if (c < 0 || c >= 7 || r < 0 || r >= H[c]) return 0;
            return Cells[c * 6 + r];
        }
        public List<int> Legal()
        {
            var l = new List<int>(7);
            for (int c = 0; c < 7; c++) if (H[c] < 6) l.Add(c);
            return l;
        }
        /// <summary>Appoggia un disco in cima alla colonna; ritorna l'indice di riga (dal muro).</summary>
        public int Drop(int c, int v)
        {
            Cells[c * 6 + H[c]] = v;
            return H[c]++;
        }

        /// <summary>Toglie l'ultimo disco della colonna (per la ricerca con make/unmake; non usare dopo Flip nello stesso nodo).</summary>
        public void Undrop(int c) { H[c]--; Cells[c * 6 + H[c]] = 0; }

        public int NeutralCount() { int n = 0; for (int c = 0; c < 7; c++) for (int r = 0; r < H[c]; r++) if (Cells[c * 6 + r] == Piece.Neu) n++; return n; }

        /// <summary>Come WinAt ma senza allocare: serve alla ricerca.</summary>
        public bool IsWin(int c, int r, int pl)
        {
            for (int d = 0; d < 4; d++)
            {
                int n = 1;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    int cc = c + sg * Dc[d], rr = r + sg * Dr[d];
                    while (cc >= 0 && cc < 7 && rr >= 0 && rr < H[cc] && Cells[cc * 6 + rr] == pl) { n++; cc += sg * Dc[d]; rr += sg * Dr[d]; }
                }
                if (n >= 4) return true;
            }
            return false;
        }
        public bool HasLineFast(int pl)
        {
            for (int c = 0; c < 7; c++) for (int r = 0; r < H[c]; r++) if (Cells[c * 6 + r] == pl && IsWin(c, r, pl)) return true;
            return false;
        }

        static readonly int[] Dc = { 1, 0, 1, 1 };
        static readonly int[] Dr = { 0, 1, 1, -1 };

        /// <summary>Celle della linea di quattro (o piu') che passa per (c,r) per il giocatore pl; lista vuota se non c'e'.</summary>
        public List<int[]> LineCellsAt(int c, int r, int pl)
        {
            for (int d = 0; d < 4; d++)
            {
                var run = new List<int[]>();
                run.Add(new[] { c, r });
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    int cc = c + sg * Dc[d], rr = r + sg * Dr[d];
                    while (Get(cc, rr) == pl) { run.Add(new[] { cc, rr }); cc += sg * Dc[d]; rr += sg * Dr[d]; }
                }
                if (run.Count >= 4) return run;
            }
            return new List<int[]>();
        }
        public bool WinAt(int c, int r, int pl) { return LineCellsAt(c, r, pl).Count >= 4; }
        public bool HasLine(int pl)
        {
            for (int c = 0; c < 7; c++) for (int r = 0; r < H[c]; r++) if (Cells[c * 6 + r] == pl && WinAt(c, r, pl)) return true;
            return false;
        }
        public List<int[]> AllLineCells(int pl)
        {
            var res = new List<int[]>(); var seen = new HashSet<int>();
            for (int c = 0; c < 7; c++) for (int r = 0; r < H[c]; r++)
            {
                if (Cells[c * 6 + r] != pl) continue;
                foreach (var cell in LineCellsAt(c, r, pl)) if (seen.Add(cell[0] * 10 + cell[1])) res.Add(cell);
            }
            return res;
        }

        /// <summary>Gravita': ogni colonna si ribalta (i dischi cadono dall'altra parte conservando l'ordine visivo).</summary>
        public void Flip()
        {
            for (int c = 0; c < 7; c++) Array.Reverse(Cells, c * 6, H[c]);
            G ^= 1;
        }

        /// <summary>Costruisce la posizione da una sequenza di colonne ('3','3','2',...). Il giocatore e' chi ha il tratto alla fine.</summary>
        public static State FromMoves(string moves)
        {
            var s = new State();
            int n = moves.Length, hm = n % 2 == 0 ? 0 : 1;
            for (int i = 0; i < n; i++) s.Drop(moves[i] - '0', i % 2 == hm ? Piece.Hum : Piece.Ai);
            return s;
        }

        public string GridString()
        {
            var sb = new System.Text.StringBuilder(42);
            for (int c = 0; c < 7; c++) for (int r = 0; r < 6; r++) sb.Append((char)('0' + (r < H[c] ? Cells[c * 6 + r] : 0)));
            return sb.ToString();
        }
        public static State FromGrid(string grid, int g)
        {
            var s = new State();
            for (int c = 0; c < 7; c++) for (int r = 0; r < 6; r++) { int v = grid[c * 6 + r] - '0'; if (v != 0) s.Drop(c, v); }
            s.G = g;
            return s;
        }

        /// <summary>Bitboard per il solutore, dal punto di vista di `mover`.</summary>
        public void Bits(int mover, out ulong pos, out ulong mask, out ulong neu)
        {
            pos = 0UL; mask = 0UL; neu = 0UL; int nn = 0;
            for (int c = 0; c < 7; c++) for (int r = 0; r < H[c]; r++)
            {
                ulong b = 1UL << (c * 7 + r);
                mask |= b;
                int v = Cells[c * 6 + r];
                if (v == mover) pos |= b;
                else if (v == Piece.Neu) { neu |= b; nn++; }
            }
            if (nn > 1) throw new InvalidOperationException("al massimo una pedina neutra");
        }
    }
}
