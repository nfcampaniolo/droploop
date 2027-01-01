using System.Collections.Generic;
using System.Threading.Tasks;
using Catena4.Core;

namespace Catena4.Backend
{
    /// <summary>Nessuna rete: la classifica e' vuota, la pagina mostra comunque i propri record. Serve anche da ripiego se Firebase fallisce.</summary>
    public sealed class OfflineBackend : IBackend
    {
        public bool Online { get { return false; } }
        public string UserId { get { return ""; } }
        public bool CanSignIn { get { return false; } }
        public bool SignedIn { get { return false; } }
        public string Email { get { return ""; } }

        public Task InitAsync() { return Task.CompletedTask; }
        public Task<string> FetchRulesJsonAsync() { return Task.FromResult<string>(null); }

        public Task SubmitScoreAsync(string nick, int bestScore, int bestLevels) { return Task.CompletedTask; }
        public Task DeleteScoreAsync() { return Task.CompletedTask; }
        public Task<SaveReply> SaveUserAsync(Dictionary<string, object> doc, string device, int rev) { return Task.FromResult(new SaveReply { Rev = rev }); }
        public Task<Dictionary<string, object>> LoadUserAsync() { return Task.FromResult<Dictionary<string, object>>(null); }

        public Task<SignInResult> SignInAsync() { return Task.FromResult(SignInResult.Cancelled); }
        public Task SignOutAsync() { return Task.CompletedTask; }
        public Task<bool> DeleteAccountAsync() { return Task.FromResult(false); }

        public Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after) { return Task.FromResult(new List<ScoreEntry>()); }
        public Task<List<ScoreEntry>> AroundMeAsync(int above, bool byLevel) { return Task.FromResult(new List<ScoreEntry>()); }
        public Task<int> RankAsync(int bestScore, int bestLevels, bool byLevel) { return Task.FromResult(0); }

        public Task<Room> CreateRoomAsync(RoomRules rules, string nick) { throw new RoomException(RoomError.Network); }
        public Task<Room> JoinRoomAsync(string code, string nick) { throw new RoomException(RoomError.Network); }
        public Task DropRoomAsync(string code) { return Task.CompletedTask; }

        public void LogEvent(string name, Dictionary<string, object> parameters) { }
    }
}
