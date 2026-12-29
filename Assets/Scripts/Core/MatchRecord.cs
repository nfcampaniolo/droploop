using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>
    /// Registrazione di una partita: bastano il livello, il seme e le mosse (colonna e mossa speciale) di entrambi.
    /// Le regole sono deterministiche, quindi la partita si rigioca identica: serve alla sfida asincrona ("batti la mia partita"),
    /// al fantasma del tuo record e all'analisi a fine partita.
    /// </summary>
    [Serializable]
    public class MatchRecord
    {
        public int Level;
        public int Seed;
        public bool HumanFirst;
        public List<int> Cols = new List<int>();
        public List<int> Specials = new List<int>();   // SpecialKind per mossa

        public void Add(int col, SpecialKind special) { Cols.Add(col); Specials.Add((int)special); }

        /// <summary>Il giocatore ha annullato l'ultima mossa: si registra come colonna -1.</summary>
        public void AddUndo() { Cols.Add(-1); Specials.Add(0); }

        /// <summary>Rigioca la partita (usa lo stesso piano di livello della registrazione). Se onStep non e' null viene chiamato dopo ogni mossa.</summary>
        public MatchEngine Replay(Action<int, MoveReport> onStep)
        {
            var plan = Progression.Plan(Level);
            plan.HumanFirst = HumanFirst;
            var m = new MatchEngine(plan, Seed);
            for (int i = 0; i < Cols.Count && (!m.Over || Cols[i] < 0); i++)
            {
                if (Cols[i] < 0) { m.Undo(); continue; }
                var rep = m.Play(Cols[i], (SpecialKind)Specials[i]);
                if (onStep != null) onStep(i, rep);
            }
            return m;
        }
    }
}
