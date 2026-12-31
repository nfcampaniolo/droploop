using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Catena4.Core;

namespace Catena4.Backend
{
    /// <summary>
    /// Cosa va nel documento privato users/{uid}: tutto cio' che si perderebbe cambiando telefono.
    /// Restano solo sul telefono lingua, suoni, vibrazione, promemoria, avvisi gia' visti e registrazioni delle partite.
    /// Un campo nuovo di primo livello va aggiunto anche in firebase/firestore.rules.
    /// </summary>
    public static class UserDoc
    {
        public const int Version = 1;

        public static Dictionary<string, object> Of(SaveStore save)
        {
            PlayerSave d = save.Data; PlayerProgress p = d.prog; RunState run = save.LoadRun();
            var open = new List<object>();
            foreach (var r in d.riscatti) open.Add(new Dictionary<string, object> { { "g", r.g }, { "gg", r.gg }, { "src", r.src ?? "" }, { "p", r.p } });
            var drop = new Dictionary<string, object> { { "score", save.TopScore }, { "levels", save.TopLevels } };
            if (run != null) drop["run"] = new Dictionary<string, object> { { "level", run.Level }, { "score", run.Score }, { "streak", run.Streak }, { "cleared", run.Cleared } };
            return new Dictionary<string, object>
            {
                { "v", Version },
                { "nick", d.nick },
                { "drop", drop },
                { "puzzles", new Dictionary<string, object> { { "stars", StarCode.Encode(d.puzzleStars) }, { "rating", p.Rating }, { "games", p.PuzzleGames }, { "rated", d.ratedPuzzle } } },
                { "riscatti", new Dictionary<string, object> { { "open", open }, { "done", d.risDone }, { "count", p.RiscattiDone } } },
                { "daily", new Dictionary<string, object>
                    {
                        { "day", p.DailyDoneDay }, { "stars", p.DailyStars },
                        { "streak", p.Streak.Count }, { "best", p.Streak.Best }, { "last", p.Streak.LastDay }, { "shields", p.Streak.Shields },
                        { "missionDay", p.Missions.Day }, { "missions", Copy(p.Missions.Kinds) }, { "progress", Copy(p.Missions.Progress) }, { "claimed", Copy(p.Missions.Claimed) },
                    } },
                { "items", new Dictionary<string, object> { { "gems", p.Gems }, { "tools", Copy(p.Tool) }, { "owned", Copy(p.Owned) }, { "disc", p.Disc }, { "board", p.Board }, { "fx", p.Fx } } },
                { "goals", new Dictionary<string, object>
                    {
                        { "badges", Copy(p.Earned) }, { "masters", Copy(p.MastersBeaten) }, { "feats", Copy(p.Feat) },
                        { "brilliants", p.Brilliants }, { "chain", p.BestChain }, { "clean", p.CleanWins }, { "gravity", p.GravityWins },
                    } },
            };
        }

        /// <summary>Il contrario di Of: i progressi del telefono diventano quelli del documento (cosi' come arriva da Firestore: long, liste e mappe).</summary>
        public static void Apply(SaveStore save, Dictionary<string, object> doc)
        {
            PlayerSave d = save.Data;
            Dictionary<string, object> drop = Map(doc, "drop"), run = Map(drop, "run"), puz = Map(doc, "puzzles"), ris = Map(doc, "riscatti"),
                                       day = Map(doc, "daily"), items = Map(doc, "items"), goals = Map(doc, "goals");
            var p = new PlayerProgress();
            d.nick = Str(doc, "nick", d.nick);
            d.best = Int(drop, "score", 0); d.bestLevels = Int(drop, "levels", 0);
            d.run = run.Count == 0 ? "" : JsonUtility.ToJson(new RunState { Level = Int(run, "level", 1), Score = Int(run, "score", 0), Streak = Int(run, "streak", 0), Cleared = Int(run, "cleared", 0) });
            d.runRecord = null; d.runRecordScore = 0; d.lastRecord = null; d.dailyShareDay = -1; d.dailyShare = null; d.reserve = 0;     // restano sull'altro telefono

            d.puzzleStars = StarCode.Decode(Str(puz, "stars", ""), d.puzzleStars.Length);
            p.Rating = Int(puz, "rating", p.Rating); p.PuzzleGames = Int(puz, "games", 0); d.ratedPuzzle = Int(puz, "rated", 0);

            d.riscatti = new List<RiscattoEntry>();
            foreach (object o in Items(ris, "open"))
            {
                var r = o as Dictionary<string, object>; string g = r == null ? "" : Str(r, "g", "");
                if (g.Length == 42) d.riscatti.Add(new RiscattoEntry { g = g, gg = Int(r, "gg", 0), src = Str(r, "src", ""), p = Int(r, "p", 0) });
            }
            d.risDone = Int(ris, "done", 0); p.RiscattiDone = Int(ris, "count", 0);

            p.DailyDoneDay = Int(day, "day", -1); p.DailyStars = Int(day, "stars", 0);
            p.Streak.Count = Int(day, "streak", 0); p.Streak.Best = Int(day, "best", 0); p.Streak.LastDay = Int(day, "last", -1); p.Streak.Shields = Int(day, "shields", 0);
            p.Missions.Day = Int(day, "missionDay", -1); Fill(p.Missions.Kinds, day, "missions"); Fill(p.Missions.Progress, day, "progress");
            var claimed = Items(day, "claimed");
            for (int i = 0; i < p.Missions.Claimed.Length && i < claimed.Count; i++) p.Missions.Claimed[i] = claimed[i] is bool && (bool)claimed[i];

            p.Gems = Int(items, "gems", 0); Fill(p.Tool, items, "tools");
            foreach (string id in Names(items, "owned")) if (!p.Owned.Contains(id)) p.Owned.Add(id);
            string disc = Str(items, "disc", p.Disc), board = Str(items, "board", p.Board), fx = Str(items, "fx", p.Fx);
            if (p.Owned.Contains(disc)) p.Disc = disc;
            if (p.Owned.Contains(board)) p.Board = board;
            if (p.Owned.Contains(fx)) p.Fx = fx;

            p.Earned = Names(goals, "badges"); p.MastersBeaten = Names(goals, "masters"); Fill(p.Feat, goals, "feats");
            p.Brilliants = Int(goals, "brilliants", 0); p.BestChain = Int(goals, "chain", 0); p.CleanWins = Int(goals, "clean", 0); p.GravityWins = Int(goals, "gravity", 0);
            d.prog = p;
        }

        /// <summary>Un telefono su cui non si e' ancora ottenuto niente: prende i progressi dell'account senza chiedere.</summary>
        public static bool IsEmpty(SaveStore save)
        {
            PlayerProgress p = save.Data.prog;
            return save.TopScore == 0 && save.TopLevels == 0 && save.PuzzlesSolved == 0 && p.PuzzleGames == 0 && save.Data.risDone == 0
                && p.MastersBeaten.Count == 0 && p.Earned.Count == 0 && p.Gems == 0 && save.LoadRun() == null;
        }

        /// <summary>Cio' che si mostra al giocatore quando deve scegliere tra due progressi.</summary>
        public struct Summary { public string Nick; public int Level, Solved, Gems; }
        public static Summary SummaryOf(Dictionary<string, object> doc)
        {
            Dictionary<string, object> drop = Map(doc, "drop"); int solved = 0;
            foreach (char c in Str(Map(doc, "puzzles"), "stars", "")) if (c > '0') solved++;
            return new Summary { Nick = Str(doc, "nick", ""), Level = Int(drop, "levels", 0) + 1, Solved = solved, Gems = Int(Map(doc, "items"), "gems", 0) };
        }

        public static int Rev(Dictionary<string, object> doc) { return doc == null ? 0 : Int(doc, "rev", 0); }
        public static string Device(Dictionary<string, object> doc) { return doc == null ? "" : Str(doc, "device", ""); }

        static readonly Dictionary<string, object> NoMap = new Dictionary<string, object>();
        static readonly List<object> NoList = new List<object>();
        static Dictionary<string, object> Map(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) ? o as Dictionary<string, object> ?? NoMap : NoMap; }
        static List<object> Items(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) ? o as List<object> ?? NoList : NoList; }
        static string Str(Dictionary<string, object> d, string k, string otherwise) { object o; return d.TryGetValue(k, out o) ? o as string ?? otherwise : otherwise; }
        static int Int(Dictionary<string, object> d, string k, int otherwise) { object o; return d.TryGetValue(k, out o) ? ToInt(o, otherwise) : otherwise; }
        static int ToInt(object o, int otherwise) { return o is long ? (int)(long)o : o is int ? (int)o : o is double ? (int)(double)o : otherwise; }
        static void Fill(int[] to, Dictionary<string, object> d, string k) { var l = Items(d, k); for (int i = 0; i < to.Length && i < l.Count; i++) to[i] = ToInt(l[i], to[i]); }
        static List<string> Names(Dictionary<string, object> d, string k) { var l = new List<string>(); foreach (object o in Items(d, k)) if (o is string) l.Add((string)o); return l; }

        static List<object> Copy(IEnumerable list) { var l = new List<object>(); foreach (var x in list) l.Add(x); return l; }

        /// <summary>Impronta del contenuto: se non cambia, non si riscrive niente nel database. Le missioni del giorno non contano: cambiano da sole a mezzanotte.</summary>
        public static string Signature(string userId, Dictionary<string, object> doc)
        {
            var sb = new StringBuilder(userId); Write(sb, doc);
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < sb.Length; i++) h = unchecked((h ^ sb[i]) * 1099511628211UL);
            return h.ToString("x16");
        }

        static readonly string[] Passing = { "missionDay", "missions", "progress", "claimed" };
        static void Write(StringBuilder sb, object o)
        {
            var map = o as Dictionary<string, object>; var list = o as List<object>;
            if (map != null) { sb.Append('{'); foreach (var kv in map) { if (Array.IndexOf(Passing, kv.Key) >= 0) continue; sb.Append(kv.Key).Append(':'); Write(sb, kv.Value); } sb.Append('}'); }
            else if (list != null) { sb.Append('['); foreach (var x in list) Write(sb, x); sb.Append(']'); }
            else sb.Append(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture)).Append(';');
        }
    }

    /// <summary>
    /// Tiene users/{uid} allineato al salvataggio locale. Si gioca sempre sul salvataggio locale, con o senza rete; quando c'e' rete si scrive poco dopo
    /// l'ultima modifica e solo se qualcosa e' cambiato. Se intanto ha scritto un altro telefono dello stesso account non si copre niente:
    /// il suo documento resta in Other finche' App non lo adotta o il giocatore non sceglie.
    /// </summary>
    public sealed class CloudSync
    {
        const int QuietMs = 3000;
        readonly IBackend _backend; readonly SaveStore _save;
        bool _busy, _again;
        int _stopped, _epoch;       // _epoch cambia quando cambia l'account o si sceglie: le risposte partite prima non contano piu'
        public CloudSync(IBackend backend, SaveStore save) { _backend = backend; _save = save; }

        /// <summary>I progressi salvati da un altro telefono, diversi da questi; null se non c'e' niente da decidere.</summary>
        public Dictionary<string, object> Other { get; private set; }

        /// <summary>Ci sono risultati non ancora arrivati online?</summary>
        public bool Waiting { get { return Named && UserDoc.Signature(_backend.UserId, UserDoc.Of(_save)) != _save.Data.cloudSig; } }

        /// <summary>Puo' prendere i progressi dell'altro telefono senza chiedere: qui non c'e' niente, o niente di nuovo dall'ultima volta.</summary>
        public bool NothingToLose { get { return UserDoc.IsEmpty(_save) || Named && !Waiting; } }

        public bool Blocked { get { return _stopped > 0 || Other != null || _save.Data.cloudRev < 0; } }
        bool Named { get { return !string.IsNullOrEmpty(_save.Data.nick); } }
        string Device { get { if (string.IsNullOrEmpty(_save.Data.device)) { _save.Data.device = Guid.NewGuid().ToString("N"); _save.Save(); } return _save.Data.device; } }

        /// <summary>Durante un cambio di account non si legge e non si scrive.</summary>
        public void Stop() { _stopped++; _epoch++; }
        public void Start() { _stopped--; Touch(); }

        /// <summary>Il telefono e' passato a un altro account. compare: quell'account puo' avere gia' dei progressi.</summary>
        public void NewAccount(bool compare)
        {
            _epoch++; Other = null; PlayerSave d = _save.Data;
            d.cloudSig = ""; d.scoreSent = ""; d.scoreReset = false; d.device = ""; d.cloudRev = compare ? -1 : 0; _save.Save();
        }

        /// <summary>Forza una riscrittura al prossimo giro (l'eliminazione delle righe puo' essersi fermata a meta').</summary>
        public void Forget() { _save.Data.cloudSig = ""; _save.Data.scoreSent = ""; _save.Save(); }

        /// <summary>Guarda se un altro telefono dello stesso account e' andato avanti. Un account anonimo sta su un telefono solo: non si legge niente.</summary>
        public async Task CheckAsync()
        {
            if (!_backend.Online || _stopped > 0 || Other != null) return;
            if (!_backend.SignedIn) { if (_save.Data.cloudRev < 0) { _save.Data.cloudRev = 0; _save.Save(); } return; }
            int epoch = _epoch;
            Dictionary<string, object> doc = await _backend.LoadUserAsync();
            if (epoch != _epoch) return;
            Found(doc);
            if (Other == null && _save.Data.cloudRev < 0) { _save.Data.cloudRev = UserDoc.Rev(doc); _save.Save(); }
        }

        void Found(Dictionary<string, object> doc)
        {
            if (doc != null && UserDoc.Rev(doc) != _save.Data.cloudRev && UserDoc.Device(doc) != Device) Other = doc;
        }

        /// <summary>I progressi dell'altro telefono sostituiscono quelli di questo.</summary>
        public void TakeOther()
        {
            Dictionary<string, object> doc = Other; Other = null; _epoch++;
            UserDoc.Apply(_save, doc); PlayerSave d = _save.Data;
            d.cloudRev = UserDoc.Rev(doc); d.cloudSig = UserDoc.Signature(_backend.UserId, UserDoc.Of(_save)); d.scoreSent = ""; d.scoreReset = false; _save.Save();
        }

        /// <summary>I progressi di questo telefono sostituiscono quelli salvati nell'account.</summary>
        public void KeepPhone()
        {
            PlayerSave d = _save.Data; d.cloudRev = UserDoc.Rev(Other); d.cloudSig = ""; d.scoreSent = ""; d.scoreReset = true;
            Other = null; _epoch++; _save.Save(); Touch();
        }

        /// <summary>Qualcosa puo' essere cambiato. Se manca la rete ci si riprova alla prossima modifica o al ritorno della rete.</summary>
        public async void Touch()
        {
            if (!_backend.Online || !Named && _save.Data.cloudRev >= 0) return;
            _again = true;
            if (_busy) return;
            _busy = true;
            try
            {
                while (_again)
                {
                    _again = false;
                    await Task.Delay(QuietMs);
                    if (!_again) await SyncAsync(false);
                }
            }
            catch (Exception e) { Debug.LogWarning("Salvataggio online: " + e.Message); }
            finally { _busy = false; }
        }

        /// <summary>Allinea adesso. Ritorna true se online c'e' tutto quello che c'e' qui. force: anche se l'impronta non e' cambiata.</summary>
        public async Task<bool> SyncAsync(bool force)
        {
            if (!_backend.Online || _stopped > 0) return false;
            if (_save.Data.cloudRev < 0) await CheckAsync();
            if (Blocked) return false;
            if (!Named) return true;
            int epoch = _epoch; string device = Device;
            Dictionary<string, object> doc = UserDoc.Of(_save); string sig = UserDoc.Signature(_backend.UserId, doc);
            if (!force && sig == _save.Data.cloudSig) return true;
            SaveReply reply = await _backend.SaveUserAsync(doc, device, _save.Data.cloudRev);
            if (epoch != _epoch) return false;
            if (reply.Other != null) { Found(reply.Other); return false; }
            _save.Data.cloudSig = sig; _save.Data.cloudRev = reply.Rev; _save.Save();
            return true;
        }

        /// <summary>Manda alla classifica i due record, se non ci sono gia'.</summary>
        public async Task SendScoreAsync()
        {
            PlayerSave d = _save.Data;
            if (Blocked || !Named) return;
            int epoch = _epoch, score = _save.TopScore, levels = _save.TopLevels;
            string sent = _backend.UserId + "|" + d.nick + "|" + score + "|" + levels;
            if (sent == d.scoreSent && !d.scoreReset) return;
            if (d.scoreReset)
            {
                await _backend.DeleteScoreAsync();
                if (epoch != _epoch) return;
                d.scoreReset = false; _save.Save();
            }
            await _backend.SubmitScoreAsync(d.nick, score, levels);
            if (epoch != _epoch) return;
            d.scoreSent = sent; _save.Save();
        }
    }
}
