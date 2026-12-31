using System.Collections.Generic;
using System.Threading.Tasks;

namespace Catena4.Backend
{
    public struct ScoreEntry
    {
        public string Name;
        public string Tag;     // distingue due nomi uguali (Nickname.Tag)
        public int Score;
        public int Levels;     // livelli superati: quello raggiunto e' uno in piu'
        public bool Me;
        public object Cursor;  // da qui riparte la pagina dopo (solo il backend sa cos'e')
    }

    /// <summary>
    /// Tutto ciò che il gioco chiede al "mondo online". Ha due implementazioni:
    /// OfflineBackend (sempre presente) e FirebaseBackend (attivo con CATENA_FIREBASE).
    /// </summary>
    public interface IBackend
    {
        /// <summary>C'e' una classifica mondiale?</summary>
        bool Online { get; }
        string UserId { get; }
        Task InitAsync();
        /// <summary>JSON con le regole di bilanciamento da Remote Config, oppure null/vuoto.</summary>
        Task<string> FetchRulesJsonAsync();
        /// <summary>I due record del giocatore, indipendenti tra loro (possono venire da serie diverse).</summary>
        Task SubmitScoreAsync(string nick, int bestScore, int bestLevels);
        /// <summary>Riscrive per intero il documento privato del giocatore (UserDoc).</summary>
        Task SaveUserAsync(Dictionary<string, object> doc);
        /// <summary>Una pagina della classifica, dal primo oppure da dopo `after` (Cursor dell'ultima riga). A pari dato principale conta l'altro.</summary>
        Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after);
        /// <summary>Il giocatore e fino a `above` righe subito sopra di lui, in ordine: l'ultima e' la sua. Vuota se non e' in classifica.</summary>
        Task<List<ScoreEntry>> AroundMeAsync(int above, bool byLevel);
        /// <summary>La posizione di chi ha questi record (da 1); 0 se non si sa.</summary>
        Task<int> RankAsync(int bestScore, int bestLevels, bool byLevel);
        void LogEvent(string name, Dictionary<string, object> parameters);
    }
}
