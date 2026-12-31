// Genera Assets/Resources/perfect_book.bytes: le risposte perfette alle prime mosse, comunque giochi l'altro (vedi Core/PerfectBook.cs).
// Si compila con i file di Assets/Scripts/Core. Uso: MakePerfect <best_moves> <cartella di lavoro> <opening_book.bytes> <uscita> <mosse> <thread>
// Le prime due mosse vengono dal libro delle aperture (gia' esatto), le altre da best_moves. Si puo' interrompere e riprendere.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using Catena4.Core;
static class MakePerfect
{
    static void Main(string[] a)
    {
        if (!OpeningBook.Load(File.ReadAllBytes(a[2]))) throw new Exception("libro");
        List<ulong[]> level = null; int[] moves = null; var all = new List<byte>(); int levels = int.Parse(a[4]); int[] order = { 3, 2, 4, 1, 5, 0, 6 };
        for (int l = 0; l < levels; l++)
        {
            level = PerfectBook.Next(level, moves); moves = new int[level.Count]; var sw = Stopwatch.StartNew();
            if (l < 2)
                for (int i = 0; i < level.Count; i++)
                {
                    int best = int.MinValue; ulong pos = level[i][0], mask = level[i][1];
                    foreach (int c in order) { ulong m = (mask + 0x40810204081UL) & (63UL << (c * 7)); if (m == 0) continue; int v; if (!OpeningBook.TryGet(pos ^ mask, mask | m, 0, out v)) throw new Exception("manca"); if (-v > best) { best = -v; moves[i] = c; } }
                }
            else
            {
                string f = Path.Combine(a[1], "pos" + l + ".txt"), g = Path.Combine(a[1], "best" + l + ".txt");
                using (var w = new StreamWriter(f)) foreach (var p in level) w.WriteLine(p[0] + " " + p[1]);
                Process.Start(new ProcessStartInfo(a[0], "\"" + f + "\" \"" + g + "\" " + a[5]) { UseShellExecute = false }).WaitForExit();
                int n = 0; foreach (var line in File.ReadLines(g)) { var t = line.Split(' '); moves[int.Parse(t[0])] = int.Parse(t[1]); n++; }
                if (n != level.Count) throw new Exception("incompleto " + n);
            }
            foreach (int m in moves) all.Add((byte)m);
            Console.WriteLine("mossa " + (l + 1) + ": " + level.Count + " posizioni, " + sw.Elapsed.TotalSeconds.ToString("0") + " s");
            all.Insert(0, (byte)(l + 1)); File.WriteAllBytes(a[3], all.ToArray()); all.RemoveAt(0);
        }
    }
}
