using System.Collections.Generic;
using System.Threading.Tasks;

namespace Catena4.Backend
{
    /// <summary>Nessuna rete: la classifica e' vuota, la pagina mostra comunque i propri record. Serve anche da ripiego se Firebase fallisce.</summary>
    public sealed class OfflineBackend : IBackend
    {
        public bool Online { get { return false; } }
        public string UserId { get { return "offline"; } }

        public Task InitAsync() { return Task.CompletedTask; }
        public Task<string> FetchRulesJsonAsync() { return Task.FromResult<string>(null); }

        public Task SubmitScoreAsync(string nick, int bestScore, int bestLevels) { return Task.CompletedTask; }
        public Task SaveUserAsync(Dictionary<string, object> doc) { return Task.CompletedTask; }

        public Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after) { return Task.FromResult(new List<ScoreEntry>()); }
        public Task<List<ScoreEntry>> AroundMeAsync(int above, bool byLevel) { return Task.FromResult(new List<ScoreEntry>()); }
        public Task<int> RankAsync(int bestScore, int bestLevels, bool byLevel) { return Task.FromResult(0); }

        public void LogEvent(string name, Dictionary<string, object> parameters) { }
    }
}
