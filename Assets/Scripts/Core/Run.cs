using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>
    /// La serie di Infinity in corso. Parte sempre dal livello 1 con 0 punti; la prima sconfitta (o il tempo scaduto) la chiude, la patta fa rigiocare
    /// il livello. Restano solo i record: livello massimo e punteggio massimo. Serializzabile con JsonUtility.
    /// </summary>
    [Serializable]
    public class RunState
    {
        public int Level = 1;
        public int Score;
        public int Streak;
        public int Cleared;
        public bool Over;

        public bool IsOver { get { return Over; } }

        /// <summary>Chiude una partita: aggiorna punteggio, serie e livello. Ritorna il dettaglio del punteggio.</summary>
        public LevelScore Finish(IList<MoveClass> moves, MatchResult result, double secondsLeft)
        {
            var ls = Scoring.ForLevel(moves, result, Level, Streak, secondsLeft);
            Score += ls.Total;
            if (ls.Cleared)
            {
                Cleared++; Streak++;
                Level++;
            }
            else if (ls.Lost) { Over = true; Streak = 0; }
            return ls;
        }
    }
}
