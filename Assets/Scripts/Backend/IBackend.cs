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
        Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel);
        void LogEvent(string name, Dictionary<string, object> parameters);
    }
}
