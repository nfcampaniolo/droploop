using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>La serie di Infinity in corso: livello, energia (Lives: nome rimasto per i salvataggi), punteggio, serie di vittorie. Serializzabile con JsonUtility.</summary>
    [Serializable]
    public class RunState
    {
        public const int MaxLives = 5;
        public int Level = 1;
        public int Lives = 3;
        public int Score;
        public int Streak;
        public int Cleared;

        public bool IsOver { get { return Lives <= 0; } }

        /// <summary>reserveUsed = energia di riserva (guadagnate coi Riscatti) portate nella serie, al massimo 2.</summary>
        public static RunState Start(int reserveUsed)
        {
            return new RunState { Lives = 3 + Math.Max(0, Math.Min(2, reserveUsed)) };
        }

        /// <summary>Chiude una partita: aggiorna punteggio, energia, serie e livello. Ritorna il dettaglio del punteggio.</summary>
        public LevelScore Finish(IList<MoveClass> moves, MatchResult result, double secondsLeft)
        {
            var ls = Scoring.ForLevel(moves, result, Level, Streak, secondsLeft);
            Score += ls.Total;
            if (ls.Cleared)
            {
                Cleared++; Streak++;
                if (Scoring.LifeBonus(Level) && Lives < MaxLives) Lives++;
                Level++;
            }
            else if (ls.LifeLost) { Lives--; Streak = 0; }
            return ls;
        }
    }
}
