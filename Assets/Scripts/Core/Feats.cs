using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>Vittorie particolari in dropLoop: servono a sbloccare i cosmetici. L'ordine e' quello del salvataggio: aggiungere solo in fondo.</summary>
    public enum FeatKind { Diagonal, Quick, Long, Turbo, Intruder, Double, LastSeconds, AllBest }

    public static class Feats
    {
        public const int Count = 8;
        public const int QuickMoves = 7, LongMoves = 16, AllBestMoves = 5, Seconds = 15;

        /// <summary>Le imprese di una partita finita; nessuna se non e' una vittoria. secondsLeft: l'orologio alla fine, compresi i secondi dell'ultima mossa.</summary>
        public static List<FeatKind> Of(MatchEngine e, IList<MoveClass> moves, double secondsLeft)
        {
            var res = new List<FeatKind>();
            if (!e.Over || e.Result != MatchResult.Win) return res;
            bool diagonal; int lines = Lines(e.S, out diagonal), own = 0;
            foreach (var m in e.History) if (m.Mover == Piece.Hum) own++;
            if (diagonal) res.Add(FeatKind.Diagonal);
            if (own <= QuickMoves) res.Add(FeatKind.Quick);
            if (own >= LongMoves) res.Add(FeatKind.Long);
            if (e.History[e.History.Count - 1].Before.Ply < e.TurboUntilPly) res.Add(FeatKind.Turbo);
            if (e.S.NeutralCount() > 0) res.Add(FeatKind.Intruder);
            if (lines >= 2) res.Add(FeatKind.Double);
            if (secondsLeft < Seconds) res.Add(FeatKind.LastSeconds);
            bool best = moves.Count >= AllBestMoves;
            foreach (var m in moves) if (m != MoveClass.Migliore && m != MoveClass.Brillante) best = false;
            if (best) res.Add(FeatKind.AllBest);
            return res;
        }

        /// <summary>Quante file di almeno quattro pedine ha il giocatore (una fila di cinque conta una volta) e se una e' in diagonale.</summary>
        static int Lines(State s, out bool diagonal)
        {
            int n = 0; diagonal = false;
            int[] dc = { 1, 0, 1, 1 }, dr = { 0, 1, 1, -1 };
            for (int d = 0; d < 4; d++)
                for (int c = 0; c < 7; c++)
                    for (int r = 0; r < 6; r++)
                    {
                        if (!Mine(s, c, r) || Mine(s, c - dc[d], r - dr[d])) continue;
                        int len = 1; while (Mine(s, c + dc[d] * len, r + dr[d] * len)) len++;
                        if (len >= 4) { n++; diagonal |= d >= 2; }
                    }
            return n;
        }
        static bool Mine(State s, int c, int r) { return c >= 0 && c < 7 && r >= 0 && r < s.H[c] && s.Cells[c * 6 + r] == Piece.Hum; }
    }
}
