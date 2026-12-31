// Attivo solo dopo aver importato l'SDK Firebase e definito CATENA_FIREBASE in Assets/csc.rsp (vedi README).
#if CATENA_FIREBASE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Analytics;
using Firebase.Auth;
using Firebase.Firestore;
using Firebase.RemoteConfig;

namespace Catena4.Backend
{
    public sealed class FirebaseBackend : IBackend
    {
        public const string RulesKey = "rules_json";   // chiave in Remote Config
        public const string ScoresCollection = "scores"; // pubblica, un documento per giocatore: scores/{uid}
        public const string UsersCollection = "users";   // privata, la legge solo il proprietario: users/{uid}

        const int ReplyMs = 8000;   // senza rete Firestore non risponde e non da' errore: oltre questo tempo si rinuncia

        FirebaseAuth _auth;
        FirebaseFirestore _db;
        FirebaseRemoteConfig _rc;

        public bool Online { get { return true; } }
        public string UserId { get; private set; }

        public async Task InitAsync()
        {
            DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();
            if (status != DependencyStatus.Available)
                throw new Exception("Firebase non disponibile: " + status);

            // Account anonimo: nessun login, ma ogni installazione ha un uid stabile per classifica e salvataggi
            _auth = FirebaseAuth.DefaultInstance;
            if (_auth.CurrentUser == null) await _auth.SignInAnonymouslyAsync();
            UserId = _auth.CurrentUser.UserId;

            _db = FirebaseFirestore.DefaultInstance;
            _rc = FirebaseRemoteConfig.DefaultInstance;
        }

        public async Task<string> FetchRulesJsonAsync()
        {
            await _rc.SetDefaultsAsync(new Dictionary<string, object> { { RulesKey, "" } });
            // Intervallo di cache 1 ora: il tetto dei fetch in produzione è limitato. In sviluppo usa TimeSpan.Zero.
            await _rc.FetchAsync(TimeSpan.FromHours(1));
            await _rc.ActivateAsync();
            return _rc.GetValue(RulesKey).StringValue;
        }

        public async Task SubmitScoreAsync(string nick, int bestScore, int bestLevels)
        {
            if (string.IsNullOrEmpty(nick) || (bestScore <= 0 && bestLevels <= 0)) return;   // senza nome o senza record non si entra in classifica
            var data = new Dictionary<string, object>
            {
                { "score", bestScore },
                { "levels", bestLevels },
                { "name", nick },
                { "updatedAt", FieldValue.ServerTimestamp },
            };
            await InTime(_db.Collection(ScoresCollection).Document(UserId).SetAsync(data));
        }

        public async Task SaveUserAsync(Dictionary<string, object> doc)
        {
            // la data di creazione dell'account non cambia mai: si puo' riscrivere tutto senza prima rileggere
            DateTime born = _auth.CurrentUser.Metadata.CreationTimestamp;
            doc["createdAt"] = Timestamp.FromDateTime(born.Kind == DateTimeKind.Local ? born.ToUniversalTime() : DateTime.SpecifyKind(born, DateTimeKind.Utc));
            doc["updatedAt"] = FieldValue.ServerTimestamp;
            await InTime(_db.Collection(UsersCollection).Document(UserId).SetAsync(doc));
        }

        public async Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after)
        {
            // le due coppie di campi hanno un indice in firebase/firestore.indexes.json
            Query q = _db.Collection(ScoresCollection).OrderByDescending(byLevel ? "levels" : "score").OrderByDescending(byLevel ? "score" : "levels").Limit(count);
            var last = after as DocumentSnapshot;
            if (last != null) q = q.StartAfter(last);
            Task<QuerySnapshot> query = q.GetSnapshotAsync(Source.Server);   // mai dalla cache: senza rete si deve sapere
            await InTime(query);
            var list = new List<ScoreEntry>();
            foreach (DocumentSnapshot doc in query.Result.Documents) list.Add(Entry(doc));
            return list;
        }

        public async Task<List<ScoreEntry>> AroundMeAsync(int above, bool byLevel)
        {
            var list = new List<ScoreEntry>();
            Task<DocumentSnapshot> mine = _db.Collection(ScoresCollection).Document(UserId).GetSnapshotAsync(Source.Server);
            await InTime(mine);
            if (!mine.Result.Exists) return list;
            Task<QuerySnapshot> query = _db.Collection(ScoresCollection).OrderBy(byLevel ? "levels" : "score").OrderBy(byLevel ? "score" : "levels")
                .StartAfter(mine.Result).Limit(above).GetSnapshotAsync(Source.Server);          // al contrario: da chi mi sta appena sopra in su
            await InTime(query);
            foreach (DocumentSnapshot doc in query.Result.Documents) list.Insert(0, Entry(doc));
            list.Add(Entry(mine.Result));
            return list;
        }

        ScoreEntry Entry(DocumentSnapshot doc)
        {
            Dictionary<string, object> d = doc.ToDictionary();
            return new ScoreEntry
            {
                Name = d.ContainsKey("name") ? Convert.ToString(d["name"]) : "?",
                Tag = Catena4.Core.Nickname.Tag(doc.Id),
                Score = d.ContainsKey("score") ? Convert.ToInt32(d["score"]) : 0,
                Levels = d.ContainsKey("levels") ? Convert.ToInt32(d["levels"]) : 0,
                Me = doc.Id == UserId, Cursor = doc,
            };
        }

        public async Task<int> RankAsync(int bestScore, int bestLevels, bool byLevel)
        {
            if (bestScore <= 0 && bestLevels <= 0) return 0;
            string main = byLevel ? "levels" : "score", other = byLevel ? "score" : "levels";
            int a = byLevel ? bestLevels : bestScore, b = byLevel ? bestScore : bestLevels;
            CollectionReference all = _db.Collection(ScoresCollection);      // li conta il server: non si scaricano
            Task<AggregateQuerySnapshot> above = all.WhereGreaterThan(main, a).Count.GetSnapshotAsync(AggregateSource.Server);
            Task<AggregateQuerySnapshot> tied = all.WhereEqualTo(main, a).WhereGreaterThan(other, b).Count.GetSnapshotAsync(AggregateSource.Server);
            await InTime(Task.WhenAll(above, tied));
            return (int)(above.Result.Count + tied.Result.Count) + 1;
        }

        static async Task InTime(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(ReplyMs)) != task) throw new TimeoutException("Firestore non risponde");
            await task;
        }

        public void LogEvent(string name, Dictionary<string, object> parameters)
        {
            try
            {
                if (parameters == null || parameters.Count == 0) { FirebaseAnalytics.LogEvent(name); return; }
                var list = new List<Parameter>();
                foreach (var kv in parameters)
                {
                    if (kv.Value is int) list.Add(new Parameter(kv.Key, (long)(int)kv.Value));
                    else if (kv.Value is long) list.Add(new Parameter(kv.Key, (long)kv.Value));
                    else if (kv.Value is float) list.Add(new Parameter(kv.Key, (double)(float)kv.Value));
                    else if (kv.Value is double) list.Add(new Parameter(kv.Key, (double)kv.Value));
                    else list.Add(new Parameter(kv.Key, Convert.ToString(kv.Value)));
                }
                FirebaseAnalytics.LogEvent(name, list.ToArray());
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Analytics: " + e.Message); }
        }
    }
}
#endif
