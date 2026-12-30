// Genera candidati per i Problemi. Si compila insieme ad Assets/Scripts/Core (fuori da Unity): MakePuzzles.Run(seme, secondi) stampa una riga per candidato,
// poi pick_puzzles.py sceglie i 1000 e scrive catena_data.json.
//
// Un problema e' ammesso se: nasce da una partita plausibile; una sola prima mossa conserva l'esito (vittoria o patta); nessuno ha un quattro subito, e non
// c'e' una parata obbligata; la prima mossa non e' gia' quella che sembra migliore a prima vista (profondita' 1).
// La difficolta' viene solo dalla posizione: per ogni mossa del giocatore sulla linea perfetta, quante mosse avanti bisogna guardare perche' la mossa giusta sembri tale.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Text; using Catena4.Core;
public static class MakePuzzles
{
    const int Max = 8, Unseen = 10;
    static readonly int[] Order = { 3, 2, 4, 1, 5, 0, 6 };
    static readonly SearchAi Look = new SearchAi { StopEarly = false };

    /// Da quale profondita' in poi la ricerca superficiale mette le mosse giuste davanti a tutte le altre; Unseen = non entro Max.
    static int SeenAt(State s, int me, List<int> right)
    {
        int from = Unseen;
        for (int d = Max; d >= 1; d--)
        {
            int done; var v = Look.Scores(s, me, 0, null, d, long.MaxValue, out done); int good = int.MinValue, bad = int.MinValue;
            foreach (int c in s.Legal()) if (right.Contains(c)) good = Math.Max(good, v[c]); else bad = Math.Max(bad, v[c]);
            if (good <= bad) break;
            from = d;
        }
        return from;
    }
    /// La mossa giusta e' gia' da sola la piu' bella a prima vista (una mossa avanti).
    static bool Obvious(State s, int right)
    {
        int done; var v = Look.Scores(s, 1, 0, null, 1, long.MaxValue, out done);
        foreach (int c in s.Legal()) if (c != right && v[c] >= v[right]) return false;
        return true;
    }
    /// Rifiltra candidati gia' generati (righe su stdin).
    public static void Filter()
    {
        var sv = new Solver(); string l;
        while ((l = Console.ReadLine()) != null) { var f = l.Split(' '); if (f.Length != 9) continue; var s = State.FromMoves(f[2]); int b; if (!Obvious(s, Keep(s, Judge.PlainScores(sv, s, 1), out b)[0])) Console.WriteLine(l); }
    }
    static List<int> Keep(State s, int[] sc, out int best)
    {
        best = int.MinValue; foreach (int v in sc) if (v != Solver.Illegal) best = Math.Max(best, v);
        var l = new List<int>(); foreach (int c in s.Legal()) if (Judge.Sgn(sc[c]) == Judge.Sgn(best)) l.Add(c);
        return l;
    }
    public static void Run(int seed, double seconds)
    {
        var clock = Stopwatch.StartNew(); var r = new Random(seed); var sv = new Solver(); var ai = new SearchAi(); var seen = new HashSet<string>();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            // partita tra giocatori che guardano 2-4 mosse avanti e ogni tanto sbagliano
            var g = new State(); var moves = new StringBuilder(); int len = 14 + r.Next(15), mover = len % 2 == 0 ? 1 : 2; bool over = false; double slip = 0.1 + 0.25 * r.NextDouble(); int depth = 2 + r.Next(3);
            for (int i = 0; i < len && !over; i++)
            {
                int d; int c = Judge.AiPick(ai.Scores(g, mover, 0, null, depth, 20000, out d), slip, r); if (g.H[c] >= 6) { over = true; break; }
                int row = g.Drop(c, mover); moves.Append(c); over = g.WinAt(c, row, mover); mover = 3 - mover;
            }
            string m = moves.ToString(); if (over || !seen.Add(m)) continue;
            var s = State.FromMoves(m); if (s.Legal().Count < 4 || Judge.ThreatCols(s, 1).Count > 0 || Judge.ThreatCols(s, 2).Count > 0) continue;
            var sc = Judge.PlainScores(sv, s, 1); int best; var keep = Keep(s, sc, out best);
            if (best < 0 || keep.Count != 1) continue;
            if (Obvious(s, keep[0])) continue;
            int first = SeenAt(s, 1, keep);
            // linea perfetta di entrambi
            var t = s.Clone(); int who = 1, own = 0, only = 0, sum = 0, crit = 0; bool end = false;
            while (!end && t.Empties() > 0)
            {
                var q = Judge.PlainScores(sv, t, who); int b; var k = Keep(t, q, out b); int col = -1; foreach (int c in Order) if (q[c] == b) { col = c; break; }
                if (who == 1)
                {
                    own++; if (k.Count == 1) only++;
                    bool must = Judge.ThreatCols(t, 1).Count > 0 || Judge.ThreatCols(t, 2).Count > 0;       // quattro o parata: non serve pensare
                    if (!must && k.Count < t.Legal().Count) { crit++; sum += SeenAt(t, 1, k) - 1; }
                }
                int row = t.Drop(col, who); end = t.WinAt(col, row, who); who = 3 - who;
            }
            var win = best > 0; Console.WriteLine("P " + (win ? "w" : "d") + " " + m + " " + (win ? Judge.WinN(best, s.Empties()) : own) + " " + only + " " + first + " " + sum + " " + crit + " " + s.GridString());
        }
    }
}
