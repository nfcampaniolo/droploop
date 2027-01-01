using System;
using System.Collections.Generic;
using UnityEngine;
using Catena4.Core;

namespace Catena4.Backend
{
    /// <summary>Da rigiocare fino alla fine nella sezione Riscatto: un problema sbagliato, dall'inizio, o una partita, dalla posizione dell'errore.</summary>
    [Serializable]
    public class RiscattoEntry
    {
        public string g;    // 42 caratteri: colonne dal muro, 0 vuoto 1 tu 2 avversario 3 neutra
        public int gg;      // orientamento della gravita' (solo per disegnare)
        public string src;  // "inf" | "puz"
        public int p;       // numero del problema (da 1); 0 = posizione di una partita, o salvataggio vecchio
    }

    [Serializable]
    public class PlayerSave
    {
        public int best;            // record di Infinity
        public int bestLevels;
        public int reserve;         // dismessa: chi ne aveva la ritrova in gemme
        public int risDone;         // Riscatti risolti in totale
        public int[] puzzleStars = new int[1000];
        public List<RiscattoEntry> riscatti = new List<RiscattoEntry>();
        public string run;          // serie in corso (RunState in JSON) o vuoto
        public PlayerProgress prog = new PlayerProgress();   // rating, serie giornaliera, missioni, gemme, cosmetici
        public string lastRecord;   // MatchRecord (JSON) della partita record, per il fantasma
        public string nick;         // nome scelto dal giocatore; vuoto finche' non lo ha scelto
        public string cloudSig;     // impronta dell'ultimo documento salvato online (CloudSync)
        public int cloudRev;        // revisione dell'ultimo documento scritto o adottato; -1: account appena cambiato, da confrontare
        public string device;       // codice casuale di questa installazione: distingue i telefoni dello stesso account
        public string scoreSent;    // ultimi record arrivati in classifica
        public string lastRoom;     // codice dell'ultima sfida con un amico non chiusa
        public bool friendNoGravity, friendNoIntruder; public int friendGames = 1;    // ultime scelte per la sfida con un amico
        public bool scoreReset;     // si e' scelto di sostituire i progressi dell'account: la sua riga in classifica va rifatta
        // interfaccia
        public string runRecord;    // MatchRecord (JSON) della partita migliore della serie in corso
        public int runRecordScore;
        public int dailyShareDay = -1;   // giorno a cui si riferisce dailyShare
        public string dailyShare;   // testo da condividere del problema del giorno
        public string lang = "en";  // codice di Loc
        public bool tutorialSeen;   // «Come si gioca» gia' mostrato
        public int ratedPuzzle;     // ultimo problema (da 1) che ha gia' mosso il rating: i tentativi successivi non contano
        public bool turboSeen;      // il Turbo e' gia' stato spiegato
        public bool soundOff, hapticsOff;
        public bool reminders;      // promemoria attivi
        public bool remindersAsked; // gia' proposti (una volta sola, dopo il primo problema risolto)
        public int reminderHour = 19;
    }

    /// <summary>Salvataggi locali. Un solo blob JSON in PlayerPrefs: semplice e sufficiente per il prototipo.</summary>
    public sealed class SaveStore
    {
        const string Key = "catena4.save2";
        public const int MaxRiscatti = 60;
        PlayerSave _d;

        public PlayerSave Data
        {
            get
            {
                if (_d != null) return _d;
                try
                {
                    string json = PlayerPrefs.GetString(Key, "");
                    if (!string.IsNullOrEmpty(json)) _d = JsonUtility.FromJson<PlayerSave>(json);
                }
                catch (Exception) { _d = null; }
                if (_d == null) _d = new PlayerSave();
                if (_d.puzzleStars == null || _d.puzzleStars.Length != 1000) { var a = new int[1000]; if (_d.puzzleStars != null) Array.Copy(_d.puzzleStars, a, Math.Min(1000, _d.puzzleStars.Length)); _d.puzzleStars = a; }
                if (_d.riscatti == null) _d.riscatti = new List<RiscattoEntry>();
                if (_d.prog == null) _d.prog = new PlayerProgress();
                if (_d.prog.Tool == null || _d.prog.Tool.Length != Tools.Count) _d.prog.Tool = new[] { 1, 1 };
                if (_d.prog.MastersBeaten == null) _d.prog.MastersBeaten = new List<string>();
                if (_d.prog.Earned == null) _d.prog.Earned = new List<string>();
                if (_d.prog.Feat == null || _d.prog.Feat.Length != Feats.Count) { var f = new int[Feats.Count]; if (_d.prog.Feat != null) Array.Copy(_d.prog.Feat, f, Math.Min(f.Length, _d.prog.Feat.Length)); _d.prog.Feat = f; }
                if (_d.reserve > 0) { _d.prog.Gems += _d.reserve * Rewards.RiscattiGems; _d.reserve = 0; }
                return _d;
            }
        }

        public void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data)); PlayerPrefs.Save(); }

        /// <summary>Si ricomincia da capo (uscita o eliminazione dell'account). Restano le preferenze del telefono.</summary>
        public void Reset()
        {
            PlayerSave o = Data;
            _d = new PlayerSave
            {
                lang = o.lang, soundOff = o.soundOff, hapticsOff = o.hapticsOff, reminders = o.reminders, remindersAsked = o.remindersAsked,
                reminderHour = o.reminderHour, tutorialSeen = o.tutorialSeen, turboSeen = o.turboSeen,
            };
            Save();
        }

        public int Best { get { return Data.best; } set { Data.best = value; Save(); } }
        public int BestLevels { get { return Data.bestLevels; } set { Data.bestLevels = value; Save(); } }
        // I record da mostrare e da mandare in classifica contano anche la serie in corso; Best e BestLevels si aggiornano a fine serie.
        public int TopLevels { get { var r = LoadRun(); return r == null ? BestLevels : Math.Max(BestLevels, r.Cleared); } }
        public int TopScore { get { var r = LoadRun(); return r == null ? Best : Math.Max(Best, r.Score); } }
        /// <summary>Livello massimo raggiunto: quello dopo l'ultimo superato.</summary>
        public int TopLevel { get { return TopLevels + 1; } }

        // ---- problemi ----
        public int PuzzlesSolved { get { int n = 0; foreach (int v in Data.puzzleStars) if (v > 0) n++; return n; } }
        public int PuzzlesPerfect { get { int n = 0; foreach (int v in Data.puzzleStars) if (v >= 3) n++; return n; } }
        public BadgeInput BadgeInput { get { return new BadgeInput { TopLevel = TopLevel, PuzzlesSolved = PuzzlesSolved, PuzzlesPerfect = PuzzlesPerfect }; } }
        public int Stars(int puzzle) { return Data.puzzleStars[puzzle]; }
        public void SetStars(int puzzle, int stars) { if (stars > Data.puzzleStars[puzzle]) { Data.puzzleStars[puzzle] = stars; Save(); } }

        // ---- Riscatti ----
        /// <summary>Aggiunge una posizione da riscattare (senza duplicati). Ritorna true se e' nuova.</summary>
        public bool AddRiscatto(State before, string src, int puzzle = 0)
        {
            string g = before.GridString();
            foreach (var r in Data.riscatti) if (r.g == g && r.gg == before.G) return false;
            Data.riscatti.Add(new RiscattoEntry { g = g, gg = before.G, src = src, p = puzzle });
            if (Data.riscatti.Count > MaxRiscatti) Data.riscatti.RemoveAt(0);
            Save();
            return true;
        }

        /// <summary>Un Riscatto risolto esce dall'elenco. Ritorna le gemme guadagnate (ogni 3); `shield`: e' scattato uno scudo (ogni 4).</summary>
        public int CompleteRiscatto(int index, out bool shield)
        {
            Data.riscatti.RemoveAt(index);
            Data.risDone++;
            int gems; shield = Data.prog.RiscattoSolved(out gems);
            Save();
            return gems;
        }

        // ---- serie in corso ----
        public void SaveRun(RunState run) { Data.run = JsonUtility.ToJson(run); Save(); }
        public RunState LoadRun()
        {
            if (string.IsNullOrEmpty(Data.run)) return null;
            try { var r = JsonUtility.FromJson<RunState>(Data.run); return r != null && !r.IsOver ? r : null; }
            catch (Exception) { return null; }
        }
        public void ClearRun() { Data.run = ""; Save(); }
    }
}
