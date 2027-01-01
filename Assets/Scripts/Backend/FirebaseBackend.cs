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
        Task _connecting;
        bool _silent;               // il telefono dice di avere rete ma il server non ha risposto (aereo, wifi senza internet)

        bool Ready { get { return _auth != null && _auth.CurrentUser != null; } }
        public bool Online { get { return Ready && !_silent && UnityEngine.Application.internetReachability != UnityEngine.NetworkReachability.NotReachable; } }
        public string UserId { get { return Ready ? _auth.CurrentUser.UserId : ""; } }

        public Task InitAsync()
        {
            if (_connecting == null || _connecting.IsCompleted) _connecting = ConnectAsync();
            return _connecting;
        }

        async Task ConnectAsync()
        {
            if (_auth == null)
            {
                DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (status != DependencyStatus.Available) throw new Exception("Firebase non disponibile: " + status);
                _db = FirebaseFirestore.DefaultInstance;
                _rc = FirebaseRemoteConfig.DefaultInstance;
                _auth = FirebaseAuth.DefaultInstance;
            }
            // Account anonimo: nessun login, ma ogni installazione ha un uid stabile per classifica e salvataggi. Resta anche senza rete.
            if (_auth.CurrentUser == null) await _auth.SignInAnonymouslyAsync();
            if (_silent) await InTime(Mine(ScoresCollection).GetSnapshotAsync(Source.Server));   // il server risponde di nuovo?
        }

        DocumentReference Mine(string collection)
        {
            if (!Ready) throw new Exception("non ancora collegati");
            return _db.Collection(collection).Document(UserId);
        }

        // ---- account ----

        public bool CanSignIn { get { return GoogleSignIn.Available; } }
        public bool SignedIn { get { return Ready && !_auth.CurrentUser.IsAnonymous; } }
        public string Email
        {
            get
            {
                if (!SignedIn) return "";
                if (!string.IsNullOrEmpty(_auth.CurrentUser.Email)) return _auth.CurrentUser.Email;
                foreach (IUserInfo p in _auth.CurrentUser.ProviderData) if (!string.IsNullOrEmpty(p.Email)) return p.Email;
                return "";
            }
        }

        public async Task<SignInResult> SignInAsync()
        {
            if (!Ready) throw new Exception("non ancora collegati");
            string token = await GoogleSignIn.TokenAsync();
            if (token == null) return SignInResult.Cancelled;
            Credential google = GoogleAuthProvider.GetCredential(token, null);
            try { await _auth.CurrentUser.LinkWithCredentialAsync(google); return SignInResult.Linked; }
            catch (Exception e) { if (!Taken(e)) throw; }
            // Quell'account ha gia' un giocatore: si passa al suo. Le righe di quello anonimo si tolgono adesso, dopo non se ne avrebbe piu' il permesso;
            // se l'accesso poi non riesce, si riscrivono dal salvataggio del telefono.
            await DeleteRowsAsync();
            await _auth.SignInAndRetrieveDataWithCredentialAsync(google);
            return SignInResult.Switched;
        }

        static bool Taken(Exception e)
        {
            var many = e as AggregateException; if (many != null) e = many.GetBaseException();
            var fire = e as FirebaseException;
            return fire != null && (fire.ErrorCode == (int)AuthError.CredentialAlreadyInUse || fire.ErrorCode == (int)AuthError.EmailAlreadyInUse);
        }

        public async Task SignOutAsync() { _auth.SignOut(); await RestartAsync(); }

        /// <summary>Un account anonimo nuovo; se la rete e' caduta proprio adesso, ci si riprova dopo come all'avvio.</summary>
        async Task RestartAsync()
        {
            try { await InitAsync(); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Nuovo account: " + e.Message); }
        }

        public async Task<bool> DeleteAccountAsync()
        {
            if (!Ready) throw new Exception("non ancora collegati");
            bool google = SignedIn;
            if (google)
            {
                string token = await GoogleSignIn.TokenAsync();      // Firebase elimina un account solo se si e' appena entrati
                if (token == null) return false;
                await _auth.CurrentUser.ReauthenticateAsync(GoogleAuthProvider.GetCredential(token, null));
            }
            await DeleteRowsAsync();
            try { await _auth.CurrentUser.DeleteAsync(); }
            catch (Exception e)
            {
                if (google) throw;
                UnityEngine.Debug.LogWarning("Account anonimo: " + e.Message);      // vuoto e senza dati: si abbandona
                _auth.SignOut();
            }
            await RestartAsync();
            return true;
        }

        async Task DeleteRowsAsync()
        {
            await InTime(Mine(ScoresCollection).DeleteAsync());
            await InTime(Mine(UsersCollection).DeleteAsync());
        }

        public Task DeleteScoreAsync() { return InTime(Mine(ScoresCollection).DeleteAsync()); }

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
            try { await InTime(Mine(ScoresCollection).SetAsync(data)); }
            catch (FirestoreException e)
            {
                if (e.ErrorCode != FirestoreError.PermissionDenied) throw;
                UnityEngine.Debug.LogWarning("Classifica: record non accettato");      // un altro telefono dello stesso account ne ha gia' uno piu' alto
            }
        }

        public async Task<SaveReply> SaveUserAsync(Dictionary<string, object> doc, string device, int rev)
        {
            DocumentReference at = Mine(UsersCollection);
            DateTime born = _auth.CurrentUser.Metadata.CreationTimestamp;
            object created = Timestamp.FromDateTime(born.Kind == DateTimeKind.Local ? born.ToUniversalTime() : DateTime.SpecifyKind(born, DateTimeKind.Utc));
            // Transazione: senza rete fallisce subito invece di restare in coda e coprire, giorni dopo, i dati piu' nuovi di un altro telefono
            Task<SaveReply> saved = _db.RunTransactionAsync(async tx =>
            {
                DocumentSnapshot snap = await tx.GetSnapshotAsync(at);
                Dictionary<string, object> old = snap.Exists ? snap.ToDictionary() : null;
                int was = UserDoc.Rev(old);
                if (old != null && was != rev && UserDoc.Device(old) != device) return new SaveReply { Other = old };
                var data = new Dictionary<string, object>(doc);
                data["createdAt"] = old != null && old.ContainsKey("createdAt") ? old["createdAt"] : created;      // non cambia mai
                data["updatedAt"] = FieldValue.ServerTimestamp;
                data["device"] = device; data["rev"] = was + 1;
                tx.Set(at, data);
                return new SaveReply { Rev = was + 1 };
            });
            await InTime(saved);
            return saved.Result;
        }

        public async Task<Dictionary<string, object>> LoadUserAsync()
        {
            Task<DocumentSnapshot> doc = Mine(UsersCollection).GetSnapshotAsync(Source.Server);
            await InTime(doc);
            return doc.Result.Exists ? doc.Result.ToDictionary() : null;
        }

        public async Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after)
        {
            Mine(ScoresCollection);      // senza account non si legge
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
            Task<DocumentSnapshot> mine = Mine(ScoresCollection).GetSnapshotAsync(Source.Server);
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
            Mine(ScoresCollection);
            string main = byLevel ? "levels" : "score", other = byLevel ? "score" : "levels";
            int a = byLevel ? bestLevels : bestScore, b = byLevel ? bestScore : bestLevels;
            CollectionReference all = _db.Collection(ScoresCollection);      // li conta il server: non si scaricano
            Task<AggregateQuerySnapshot> above = all.WhereGreaterThan(main, a).Count.GetSnapshotAsync(AggregateSource.Server);
            Task<AggregateQuerySnapshot> tied = all.WhereEqualTo(main, a).WhereGreaterThan(other, b).Count.GetSnapshotAsync(AggregateSource.Server);
            await InTime(Task.WhenAll(above, tied));
            return (int)(above.Result.Count + tied.Result.Count) + 1;
        }

        async Task InTime(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(ReplyMs)) != task) { _silent = true; throw new TimeoutException("Firestore non risponde"); }
            try { await task; _silent = false; }
            catch (FirestoreException e) { if (e.ErrorCode == FirestoreError.Unavailable) _silent = true; throw; }
        }

        public Task<Room> CreateRoomAsync(Catena4.Core.RoomRules rules, string nick) { Need(); return FirebaseRoom.CreateAsync(rules, UserId, nick); }
        public Task<Room> JoinRoomAsync(string code, string nick) { Need(); return FirebaseRoom.JoinAsync(code, UserId, nick); }
        public Task DropRoomAsync(string code) { return Ready ? FirebaseRoom.DropAsync(code) : Task.CompletedTask; }
        void Need() { if (!Online) throw new RoomException(RoomError.Network); }

        public void LogEvent(string name, Dictionary<string, object> parameters)
        {
            if (_auth == null) return;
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
