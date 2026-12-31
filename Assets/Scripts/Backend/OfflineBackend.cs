using System.Collections.Generic;
using System.Threading.Tasks;

namespace Catena4.Backend
{
    /// <summary>Nessuna rete: classifica con il solo record locale. Serve anche da ripiego se Firebase fallisce.</summary>
    public sealed class OfflineBackend : IBackend
    {
        readonly SaveStore _save;
        public OfflineBackend(SaveStore save) { _save = save; }

        public bool Online { get { return false; } }
        public string UserId { get { return "offline"; } }

        public Task InitAsync() { return Task.CompletedTask; }
        public Task<string> FetchRulesJsonAsync() { return Task.FromResult<string>(null); }

        public Task SubmitScoreAsync(string nick, int bestScore, int bestLevels) { return Task.CompletedTask; }
        public Task SaveUserAsync(Dictionary<string, object> doc) { return Task.CompletedTask; }

        public Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after)
        {
            var list = new List<ScoreEntry>();
            if (_save.TopScore > 0 || _save.TopLevels > 0)
                list.Add(new ScoreEntry { Name = _save.Data.nick, Score = _save.TopScore, Levels = _save.TopLevels, Me = true });
            return Task.FromResult(list);
        }

        public Task<List<ScoreEntry>> AroundMeAsync(int above, bool byLevel) { return Task.FromResult(new List<ScoreEntry>()); }
        public Task<int> RankAsync(int bestScore, int bestLevels, bool byLevel) { return Task.FromResult(0); }

        public void LogEvent(string name, Dictionary<string, object> parameters) { }
    }
}
