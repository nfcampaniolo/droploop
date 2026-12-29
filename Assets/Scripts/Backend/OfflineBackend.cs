using System.Collections.Generic;
using System.Threading.Tasks;

namespace Catena4.Backend
{
    /// <summary>Nessuna rete: classifica con il solo record locale. Serve anche da ripiego se Firebase fallisce.</summary>
    public sealed class OfflineBackend : IBackend
    {
        readonly SaveStore _save;
        public OfflineBackend(SaveStore save) { _save = save; }

        public string UserId { get { return "offline"; } }
        public string DisplayName { get { return Catena4.Core.Loc.T("You"); } }

        public Task InitAsync() { return Task.CompletedTask; }
        public Task<string> FetchRulesJsonAsync() { return Task.FromResult<string>(null); }

        public Task SubmitScoreAsync(int score, int levelsCleared)
        {
            if (score > _save.Best) _save.Best = score;
            if (levelsCleared > _save.BestLevels) _save.BestLevels = levelsCleared;
            return Task.CompletedTask;
        }

        public Task<List<ScoreEntry>> TopScoresAsync(int count)
        {
            var list = new List<ScoreEntry>();
            if (_save.Best > 0)
                list.Add(new ScoreEntry { Name = DisplayName, Score = _save.Best, Levels = _save.BestLevels });
            return Task.FromResult(list);
        }

        public void LogEvent(string name, Dictionary<string, object> parameters) { }
    }
}
