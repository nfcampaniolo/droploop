using System.Collections.Generic;
using System.Threading.Tasks;

namespace Catena4.Backend
{
    public struct ScoreEntry
    {
        public string Name;
        public int Score;
        public int Levels;
    }

    /// <summary>
    /// Tutto ciò che il gioco chiede al "mondo online". Ha due implementazioni:
    /// OfflineBackend (sempre presente) e FirebaseBackend (attivo con CATENA_FIREBASE).
    /// </summary>
    public interface IBackend
    {
        string UserId { get; }
        string DisplayName { get; }
        Task InitAsync();
        /// <summary>JSON con le regole di bilanciamento da Remote Config, oppure null/vuoto.</summary>
        Task<string> FetchRulesJsonAsync();
        Task SubmitScoreAsync(int score, int levelsCleared);
        Task<List<ScoreEntry>> TopScoresAsync(int count);
        void LogEvent(string name, Dictionary<string, object> parameters);
    }
}
