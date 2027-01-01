using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Catena4.Backend;
using Catena4.Core;

namespace Catena4.EditorTools
{
    /// <summary>
    /// Prova la sincronizzazione senza rete, con due telefoni finti dello stesso account:
    /// -batchmode -executeMethod Catena4.EditorTools.CloudCheck.Run. Esce con 0 se tutto torna.
    /// </summary>
    public static class CloudCheck
    {
        const string Key = "catena4.save2";
        static int _bad;

        public static void Run()
        {
            if (PlayerPrefs.HasKey(Key)) { Debug.LogError("C'e' un salvataggio nell'editor: mi fermo."); EditorApplication.Exit(3); return; }
            _bad = 0;
            try { RoundTrip(); TwoPhones(); Switch(); }
            catch (Exception e) { _bad++; Debug.LogException(e); }
            PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save();
            Debug.Log("[CloudCheck] errori " + _bad);
            EditorApplication.Exit(_bad == 0 ? 0 : 1);
        }

        static void Is(string name, bool ok) { if (!ok) _bad++; Debug.Log("[CloudCheck] " + (ok ? "ok  " : "KO  ") + name); }

        static SaveStore Fresh() { PlayerPrefs.DeleteKey(Key); var s = new SaveStore(); var d = s.Data; PlayerPrefs.DeleteKey(Key); return d == null ? null : s; }

        public static SaveStore Played(string nick, int score)
        {
            var s = Fresh(); var d = s.Data; var p = d.prog;
            d.nick = nick; d.best = score; d.bestLevels = 7; d.risDone = 5; d.ratedPuzzle = 12;
            for (int i = 0; i < 40; i++) d.puzzleStars[i * 3] = 1 + i % 3;
            d.riscatti.Add(new RiscattoEntry { g = new string('0', 41) + "1", gg = 1, src = "puz", p = 9 });
            d.run = JsonUtility.ToJson(new RunState { Level = 4, Score = 900, Streak = 3, Cleared = 3 });
            p.Rating = 1234; p.PuzzleGames = 33; p.Gems = 210; p.DailyDoneDay = 20000; p.DailyStars = 2; p.RiscattiDone = 6;
            p.Streak.Count = 4; p.Streak.Best = 9; p.Streak.LastDay = 20000; p.Streak.Shields = 1;
            p.Missions.Day = 20000; p.Missions.Kinds = new[] { 1, 3, 5 }; p.Missions.Progress = new[] { 1, 2, 0 }; p.Missions.Claimed = new[] { true, false, false };
            p.Tool = new[] { 3, 2 }; p.Brilliants = 2; p.BestChain = 8; p.CleanWins = 5; p.GravityWins = 4; p.Feat[0] = 3;
            foreach (var c in Cosmetics.All) if (c.Kind == "disc" && !p.Owned.Contains(c.Id)) { p.Owned.Add(c.Id); p.Disc = c.Id; break; }
            p.Earned.Add(Badges.All()[0].Id); p.MastersBeaten.Add(Masters.All[0].Id);
            return s;
        }

        /// <summary>Come torna da Firestore: tutti i numeri interi sono long.</summary>
        static object Wire(object o)
        {
            var m = o as Dictionary<string, object>; var l = o as List<object>;
            if (m != null) { var r = new Dictionary<string, object>(); foreach (var kv in m) r[kv.Key] = Wire(kv.Value); return r; }
            if (l != null) { var r = new List<object>(); foreach (var x in l) r.Add(Wire(x)); return r; }
            return o is int ? (long)(int)o : o;
        }
        public static Dictionary<string, object> Wire(Dictionary<string, object> d) { return (Dictionary<string, object>)Wire((object)d); }

        static string Text(object o)
        {
            var m = o as Dictionary<string, object>; var l = o as List<object>;
            if (m != null) { var keys = new List<string>(m.Keys); keys.Sort(); string s = "{"; foreach (var k in keys) s += k + ":" + Text(m[k]) + ","; return s + "}"; }
            if (l != null) { string s = "["; foreach (var x in l) s += Text(x) + ","; return s + "]"; }
            return Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture);
        }

        static void RoundTrip()
        {
            var a = Played("Anna", 5000); var doc = UserDoc.Of(a); var b = Fresh();
            Is("telefono nuovo vuoto", UserDoc.IsEmpty(b)); Is("telefono usato non vuoto", !UserDoc.IsEmpty(a));
            UserDoc.Apply(b, Wire(doc));
            Is("andata e ritorno: tutto uguale", Text(UserDoc.Of(b)) == Text(doc));
            Is("riepilogo", UserDoc.SummaryOf(Wire(doc)).Solved == 40 && UserDoc.SummaryOf(Wire(doc)).Level == 8 && UserDoc.SummaryOf(Wire(doc)).Gems == 210);
            UserDoc.Apply(b, new Dictionary<string, object> { { "nick", "Vuoto" } });
            Is("documento incompleto: niente eccezioni", b.Data.nick == "Vuoto" && b.TopScore == 0);
            a.Data.lang = "it"; a.Data.tutorialSeen = true; a.Reset();
            Is("uscita: progressi a zero, preferenze restano", UserDoc.IsEmpty(a) && a.Data.lang == "it" && a.Data.tutorialSeen && string.IsNullOrEmpty(a.Data.nick));
        }

        public sealed class Server { public Dictionary<string, object> Doc; public int Score = -1, Writes; }

        public sealed class Phone : IBackend
        {
            public Server S; public bool Net = true, In = true; public string Id = "u1";
            public Phone(Server s) { S = s; }
            public bool Online { get { return Net; } }
            public string UserId { get { return Id; } }
            public bool CanSignIn { get { return true; } }
            public bool SignedIn { get { return In; } }
            public string Email { get { return In ? "marco.neri@example.com" : ""; } }
            public Task InitAsync() { return Task.CompletedTask; }
            /// <summary>Che cosa risponde la finestra di Google, e il server dell'account trovato.</summary>
            public SignInResult Google = SignInResult.Cancelled; public Server Existing;
            public Task<SignInResult> SignInAsync()
            {
                if (Google != SignInResult.Cancelled) In = true;
                if (Google == SignInResult.Switched) { S = Existing; Id = "u2"; }
                return Task.FromResult(Google);
            }
            public Task SignOutAsync() { In = false; Id = "u3"; S = new Server(); return Task.CompletedTask; }
            public Task<bool> DeleteAccountAsync() { S.Doc = null; S.Score = -1; In = false; Id = "u4"; S = new Server(); return Task.FromResult(true); }
            public Task<string> FetchRulesJsonAsync() { return Task.FromResult(""); }
            public Task SubmitScoreAsync(string nick, int score, int levels) { if (score >= S.Score) S.Score = score; return Task.CompletedTask; }
            public Task DeleteScoreAsync() { S.Score = -1; return Task.CompletedTask; }
            public Task<Dictionary<string, object>> LoadUserAsync() { return Task.FromResult(S.Doc); }
            public Task<SaveReply> SaveUserAsync(Dictionary<string, object> doc, string device, int rev)      // le stesse condizioni di FirebaseBackend
            {
                int was = UserDoc.Rev(S.Doc);
                if (S.Doc != null && was != rev && UserDoc.Device(S.Doc) != device) return Task.FromResult(new SaveReply { Other = S.Doc });
                var d = Wire(doc); d["device"] = device; d["rev"] = (long)(was + 1); S.Doc = d; S.Writes++;
                return Task.FromResult(new SaveReply { Rev = was + 1 });
            }
            public Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after) { return Task.FromResult(new List<ScoreEntry>()); }
            public Task<List<ScoreEntry>> AroundMeAsync(int above, bool byLevel) { return Task.FromResult(new List<ScoreEntry>()); }
            public Task<int> RankAsync(int a, int b, bool c) { return Task.FromResult(0); }
            public Func<RoomRules, Room> OnCreate; public Func<string, Room> OnJoin;
            public Task<Room> CreateRoomAsync(RoomRules rules, string nick) { return Task.FromResult(OnCreate(rules)); }
            public Task<Room> JoinRoomAsync(string code, string nick) { return Task.FromResult(OnJoin(code)); }
            public Task DropRoomAsync(string code) { return Task.CompletedTask; }
            public void LogEvent(string name, Dictionary<string, object> parameters) { }
        }

        static void TwoPhones()
        {
            var server = new Server(); var na = new Phone(server); var nb = new Phone(server);
            var a = Played("Anna", 5000); var ca = new CloudSync(na, a);
            Is("primo salvataggio", ca.SyncAsync(false).Result && server.Writes == 1);
            Is("niente di nuovo, niente scrittura", ca.SyncAsync(false).Result && server.Writes == 1);
            a.Data.prog.Missions.Day++; Is("le missioni del nuovo giorno non scrivono", !ca.Waiting);

            var b = Fresh(); var cb = new CloudSync(nb, b); cb.NewAccount(true);
            cb.CheckAsync().Wait(); Is("telefono nuovo: trova i progressi e non chiede", cb.Other != null && cb.NothingToLose);
            cb.TakeOther(); Is("telefono nuovo: li ha presi", b.Data.nick == "Anna" && b.TopScore == 5000 && !cb.Waiting);

            // in aereo: A gioca senza rete, poi torna
            na.Net = false; a.Data.best = 6000;
            Is("offline: non scrive e lo sa", !ca.SyncAsync(false).Result && ca.Waiting && server.Writes == 1);
            na.Net = true; Is("di nuovo online: scrive", ca.SyncAsync(false).Result && !ca.Waiting && server.Writes == 2);
            ca.SendScoreAsync().Wait(); Is("e aggiorna la classifica", server.Score == 6000);

            cb.CheckAsync().Wait(); Is("B fermo: si aggiorna senza chiedere", cb.Other != null && cb.NothingToLose); cb.TakeOther(); Is("B aggiornato", b.TopScore == 6000);

            // tutti e due avanti senza rete
            a.Data.best = 7000; b.Data.best = 6500;
            Is("A scrive per primo", ca.SyncAsync(false).Result);
            Is("B non copre A: deve scegliere", !cb.SyncAsync(false).Result && cb.Other != null && !cb.NothingToLose && UserDoc.SummaryOf(server.Doc).Nick == "Anna" && server.Writes == 3);
            cb.SendScoreAsync().Wait(); Is("finche' non sceglie, niente classifica", server.Score == 6000);
            ca.SendScoreAsync().Wait();
            cb.KeepPhone(); Is("B tiene i suoi: scritti", cb.SyncAsync(false).Result && server.Writes == 4);
            cb.SendScoreAsync().Wait(); Is("e la riga in classifica riparte dai suoi", server.Score == 6500);
            ca.CheckAsync().Wait(); Is("A se ne accorge", ca.Other != null && ca.NothingToLose);
        }

        static void Switch()
        {
            var server = new Server(); var n = new Phone(server); var s = Played("Bruno", 100); var c = new CloudSync(n, s);
            c.NewAccount(true); Is("account cambiato: prima si confronta", c.Blocked);
            Is("account senza progressi: tiene il telefono", c.SyncAsync(false).Result && server.Writes == 1 && UserDoc.SummaryOf(server.Doc).Nick == "Bruno");
            server.Doc = Wire(UserDoc.Of(Played("Carla", 9))); server.Doc["rev"] = 5L; server.Doc["device"] = "altro";
            c.NewAccount(true); c.SyncAsync(false).Wait();
            Is("due progressi: si sceglie", c.Other != null && !c.NothingToLose && server.Writes == 1);
            var legacy = Played("Dino", 50); var old = new Server { Doc = Wire(UserDoc.Of(legacy)) };
            Is("documento della versione precedente: si aggiorna", new CloudSync(new Phone(old), legacy).SyncAsync(false).Result && UserDoc.Rev(old.Doc) == 1);
        }
    }
}
