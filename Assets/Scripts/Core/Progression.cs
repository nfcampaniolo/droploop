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
        public long NodeBudget;       // nodi massimi per mossa (tetto di tempo, indipendente dal telefono)
        public int TotalSeconds;      // orologio di partenza
        public double Increment;      // secondi recuperati a ogni mossa
        public EventRules Events;     // null = nessun evento
    }

    /// <summary>Curva di difficolta' di Infinity. Tutti i numeri sono bilanciamento: ritoccali qui (o da Remote Config).</summary>
    public static class Progression
    {
        static readonly double[] Blunders = { 0.30, 0.24, 0.18, 0.14, 0.10, 0.07, 0.05, 0.03, 0.02, 0.01 };
        static readonly int[] Depths = { 2, 3, 4, 4, 5, 5, 6, 6, 7, 7 };

        public static LevelPlan Plan(int level)
        {
            if (level < 1) level = 1;
            var plan = new LevelPlan
            {
                Level = level,
                // dal livello 6 ogni terza partita la apre l'IA (e il secondo giocatore, contro un'IA forte, deve difendersi)
                HumanFirst = level <= 5 || level % 3 != 0,
                Blunder = level <= 10 ? Blunders[level - 1] : 0.0,
                Depth = level <= 10 ? Depths[level - 1] : 8,
                NodeBudget = Math.Min(400000L, 30000L + 30000L * level),
                TotalSeconds = Math.Max(45, 110 - 5 * (level - 1)),
                Increment = level <= 4 ? 4.0 : level <= 8 ? 3.0 : 2.0,
            };
            if (level >= 2)
                plan.Events = new EventRules
                {
                    ChancePerPly = level <= 3 ? 0.12 : level <= 6 ? 0.14 : level <= 9 ? 0.16 : 0.18,
                    MaxEvents = level <= 3 ? 1 : level <= 6 ? 2 : 3,
                };
            return plan;
        }

        // ---- problemi ----
        public static int PuzzleSeconds(PuzzleEntry p)
        {
            return p.k == "w" ? 14 + 7 * p.n : 18 + 3 * ((42 - p.m.Length) >> 1);
        }
    }
}
