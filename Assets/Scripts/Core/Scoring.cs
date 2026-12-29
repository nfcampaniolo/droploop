using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    public enum MatchResult { Win, Draw, Loss, Timeout, Fail }

    public sealed class LevelScore
    {
        public int MovePoints;
        public int Accuracy;          // 0..100
        public int Base;
        public int TimeBonus;
        public double Multiplier = 1.0;
        public int Total;
        public bool Cleared;          // livello superato
        public bool LifeLost;
        public bool Replay;           // stesso livello da rigiocare
        public int[] Counts = new int[5];  // per MoveClass
        public int ComboBonus;        // punti in piu' dovuti alla catena di mosse migliori
        public int MaxChain;
    }

    /// <summary>Punteggio di Infinity. Come nel prototipo web: i punti vengono soprattutto dalla precisione delle mosse.</summary>
    public static class Scoring
    {
        // punti per mossa, pesi di precisione
        public static int MovePoints(MoveClass c)
        {
            switch (c) { case MoveClass.Brillante: return 40; case MoveClass.Migliore: return 20; case MoveClass.Buona: return 10; case MoveClass.Imprecisione: return 0; default: return -25; }
        }
        public static int AccuracyWeight(MoveClass c)
        {
            switch (c) { case MoveClass.Brillante: return 100; case MoveClass.Migliore: return 100; case MoveClass.Buona: return 80; case MoveClass.Imprecisione: return 45; default: return 0; }
        }

        public static LevelScore ForLevel(IList<MoveClass> moves, MatchResult result, int level, int streakBefore, double secondsLeft)
        {
            var s = new LevelScore();
            int pts = 0, acc = 0;
            int chain = 0, plain = 0;
            foreach (var m in moves)
            {
                s.Counts[(int)m]++;
                int p = MovePoints(m); plain += p;
                pts += p > 0 ? (int)Math.Round(p * Combo.Multiplier(chain)) : p;
                chain = Combo.Next(chain, m);
                if (chain > s.MaxChain) s.MaxChain = chain;
                acc += AccuracyWeight(m);
            }
            s.ComboBonus = Math.Max(0, pts - plain);
            s.MovePoints = Math.Max(0, pts);
            s.Accuracy = moves.Count > 0 ? (int)Math.Round(acc / (double)moves.Count) : 0;
            s.Cleared = result == MatchResult.Win;
            s.LifeLost = result == MatchResult.Loss || result == MatchResult.Timeout;
            s.Replay = !s.Cleared;
            int total = s.MovePoints;
            if (s.Cleared)
            {
                s.Base = 100 * level;
                s.TimeBonus = (int)Math.Round(secondsLeft);
                s.Multiplier = Math.Min(3.0, 1.0 + 0.25 * streakBefore);
                total = (int)Math.Round((total + s.Base + s.TimeBonus) * s.Multiplier);
            }
            s.Total = total;
            return s;
        }

        /// <summary>Vita bonus: +1 ogni 5 livelli superati (massimo 5 vite).</summary>
        public static bool LifeBonus(int levelJustCleared) { return levelJustCleared % 5 == 0; }

        /// <summary>Tetto di plausibilita' per la classifica con `levels` livelli superati (non e' anti-cheat).</summary>
        public static double PlausibleMax(int levels)
        {
            // per livello n: (21 mosse * 40 * 2 di catena + 100*n + 150 di tempo) * moltiplicatore massimo 3
            return 1.1 * 3.0 * (1830.0 * levels + 50.0 * levels * (levels + 1));
        }
    }
}
