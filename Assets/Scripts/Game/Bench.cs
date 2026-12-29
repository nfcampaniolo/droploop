#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// Misura sul telefono i tempi di mossa dell'IA e dei voti, con le stesse chiamate della partita. Solo nelle build di sviluppo:
    /// adb shell am start -S -n com.nfcampaniolo.droploop/com.unity3d.player.UnityPlayerGameActivity --ez catena_bench true
    /// </summary>
    public static class Bench
    {
        public static bool Requested
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (var player = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<UnityEngine.AndroidJavaObject>("getIntent"))
                    return intent.Call<bool>("getBooleanExtra", "catena_bench", false);
#else
                return false;
#endif
            }
        }

        public static async Task RunAsync(Action<string> report)
        {
            foreach (int level in new[] { 1, 25, 50, 75, 100, 120 })
                report(await Task.Run(() => Level(level, 5)));
            report("fine");
        }

        static string Level(int level, int games)
        {
            Analyzer ai = new Analyzer(), rate = new Analyzer();
            var plan = Progression.Plan(level);
            var aiMs = new List<double>(); var rateMs = new List<double>();
            for (int g = 0; g < games; g++)
            {
                var m = new MatchEngine(plan, level * 100 + g); var rnd = new Random(level * 1000 + g);
                while (!m.Over)
                {
                    var p = m.Snapshot(); int col; var w = Stopwatch.StartNew();
                    if (m.Turn == Piece.Ai) { col = MatchEngine.ChooseAiMove(ai, p, plan, rnd); aiMs.Add(w.Elapsed.TotalMilliseconds); }
                    else
                    {
                        // il "giocatore" sceglie tra le colonne centrali: partite varie e abbastanza lunghe
                        var legal = m.S.Legal(); legal.Sort((a, b) => Math.Abs(a - 3).CompareTo(Math.Abs(b - 3)));
                        col = legal[rnd.Next(Math.Min(3, legal.Count))];
                        w.Restart(); rate.Rate(p, col, SpecialKind.None, Progression.RateDepth, Progression.RateNodeBudget); rateMs.Add(w.Elapsed.TotalMilliseconds);
                    }
                    m.Play(col, SpecialKind.None);
                }
            }
            return "livello " + level + " | IA " + Sum(aiMs) + " | voti " + Sum(rateMs);
        }

        static string Sum(List<double> v)
        {
            if (v.Count == 0) return "-";
            v.Sort(); double tot = 0; foreach (double x in v) tot += x;
            return "n " + v.Count + " media " + (int)(tot / v.Count) + " p95 " + (int)v[(int)(v.Count * 0.95)] + " max " + (int)v[v.Count - 1] + " ms";
        }
    }
}
#endif
