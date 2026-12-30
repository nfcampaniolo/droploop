using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    // ---- dati dei problemi (JSON in Assets/Resources/catena_data.json, letto con JsonUtility nel layer Game) ----
    [Serializable]
    public class PuzzleEntry
    {
        public string m;  // sequenza di colonne che porta alla posizione; chi ha il tratto alla fine e' il giocatore
        public string k;  // "w" = vinci in n mosse, "d" = tieni la patta
        public int n;     // mosse proprie della soluzione ottima
        public int o;     // turni con una sola mossa che conserva l'esito
        public int t;     // livello di difficolta' 1..10
    }

    [Serializable]
    public class CatenaData
    {
        public PuzzleEntry[] puzzles;
    }

    /// <summary>Parametri di una partita di Infinity (scacchiera vuota, IA e orologio, eventi).</summary>
    public sealed class LevelPlan
    {
        public int Level;
        public bool HumanFirst;       // chi muove per primo (il primo ha un vantaggio vero)
        public double Blunder;        // probabilita' che l'avversario giochi una mossa non ottima
        public int Depth;             // profondita' massima della ricerca euristica
        public double Deeper;         // probabilita' di guardare una mossa piu' avanti di Depth: rende la crescita continua
        public long NodeBudget;       // nodi massimi per mossa (tetto di tempo, indipendente dal telefono)
        public int ExactEmpties = 28; // l'avversario usa il solutore perfetto solo quando restano al massimo queste caselle (0 = mai)
        public int TotalSeconds;      // orologio di partenza
        public double Increment;      // secondi recuperati a ogni mossa
        public EventRules Events;     // null = nessun evento
    }

    /// <summary>
    /// Curva di difficolta' di Infinity. Una sconfitta chiude la serie, quindi contano le vittorie di fila: la crescita e' logaritmica:
    /// al 5 ci arrivano quasi tutti, per il 12 serve un po' d'impegno, il 50 e' per pochi, il 100 per un giocatore praticamente perfetto. Tarata simulando giocatori di forza diversa.
    /// Tutti i numeri sono qui.
    /// </summary>
    public static class Progression
    {
        // livello, mosse che l'avversario guarda avanti, probabilita' di sbagliare; in mezzo si interpola sul logaritmo del livello
        static readonly double[,] Curve =
        {
            { 1, 1.0, 0.72 }, { 5, 1.0, 0.52 }, { 12, 2.0, 0.24 }, { 25, 2.7, 0.18 }, { 50, 3.4, 0.13 }, { 100, 4.6, 0.07 }, { 150, 8.0, 0.0 },
        };
        /// <summary>I voti alle mosse sono uguali a ogni livello: non dipendono dalla forza dell'avversario.</summary>
        public const int RateDepth = 8;
        public const long RateNodeBudget = 400000L;
        /// <summary>Durante la partita il voto e' esatto se il calcolo sta in questi nodi (qualche decimo di secondo), altrimenti stimato.</summary>
        public const long RateExactNodes = 1500000L;
        /// <summary>Nella revisione non c'e' fretta: il voto resta stimato solo in rare posizioni d'apertura (mosse 6-8).</summary>
        public const long ReviewNodes = 400000000L;
        /// <summary>Primo giro della revisione: basta quasi sempre; le mosse che non ci stanno mostrano una stima mentre si rifa' il calcolo con ReviewNodes.</summary>
        public const long ReviewQuickNodes = 10000000L;

        static double At(int level, int column)
        {
            int last = Curve.GetLength(0) - 1;
            if (level >= Curve[last, 0]) return Curve[last, column];
            int i = 0; while (level >= Curve[i + 1, 0]) i++;
            double f = Math.Log(level / Curve[i, 0]) / Math.Log(Curve[i + 1, 0] / Curve[i, 0]);
            return Curve[i, column] * (1.0 - f) + Curve[i + 1, column] * f;
        }

        public static LevelPlan Plan(int level)
        {
            if (level < 1) level = 1;
            double depth = At(level, 1);
            var plan = new LevelPlan
            {
                Level = level,
                // chi muove per primo ha un vantaggio vero: l'avversario comincia ogni 5 livelli, poi ogni 4, poi ogni 3
                HumanFirst = level < 10 || level % (level <= 50 ? 5 : level <= 80 ? 4 : 3) != 0,
                Blunder = At(level, 2),
                Depth = (int)depth, Deeper = depth - (int)depth,
                NodeBudget = Math.Min(400000L, 30000L + 4000L * level),
                // il solutore perfetto entra solo nel finale dei livelli altissimi
                ExactEmpties = level <= 100 ? 0 : Math.Min(28, (level - 100) / 2),
                TotalSeconds = Math.Max(60, 180 - 6 * (level - 1) / 5),
                Increment = level <= 25 ? 5.0 : level <= 50 ? 4.0 : level <= 75 ? 3.0 : 2.0,
            };
            if (level >= 2)
                plan.Events = new EventRules
                {
                    ChancePerPly = Math.Min(0.18, 0.08 + 0.001 * level),
                    MaxEvents = level < 30 ? 1 : level < 70 ? 2 : 3,
                };
            return plan;
        }

        /// <summary>Un errore di dropLoop da rigiocare fino alla fine: tempo secondo le mosse che restano, come per i problemi «tieni la patta».</summary>
        public static int RiscattoSeconds(State start) { return 18 + 3 * (start.Empties() >> 1); }

        // ---- problemi ----
        public static int PuzzleSeconds(PuzzleEntry p)
        {
            return p.k == "w" ? 14 + 7 * p.n : 18 + 3 * ((42 - p.m.Length) >> 1);
        }
    }
}
