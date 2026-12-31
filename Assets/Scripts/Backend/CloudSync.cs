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

        static List<object> Copy(IEnumerable list) { var l = new List<object>(); foreach (var x in list) l.Add(x); return l; }

        /// <summary>Impronta del contenuto: se non cambia, non si riscrive niente nel database.</summary>
        public static string Signature(string userId, Dictionary<string, object> doc)
        {
            var sb = new StringBuilder(userId); Write(sb, doc);
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < sb.Length; i++) h = unchecked((h ^ sb[i]) * 1099511628211UL);
            return h.ToString("x16");
        }

        static void Write(StringBuilder sb, object o)
        {
            var map = o as Dictionary<string, object>; var list = o as List<object>;
            if (map != null) { sb.Append('{'); foreach (var kv in map) { sb.Append(kv.Key).Append(':'); Write(sb, kv.Value); } sb.Append('}'); }
            else if (list != null) { sb.Append('['); foreach (var x in list) Write(sb, x); sb.Append(']'); }
            else sb.Append(Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture)).Append(';');
        }
    }

    /// <summary>Tiene users/{uid} allineato al salvataggio locale, che resta quello vero: scrive poco dopo l'ultima modifica e solo se qualcosa e' cambiato.</summary>
    public sealed class CloudSync
    {
        const int QuietMs = 3000;
        readonly IBackend _backend; readonly SaveStore _save;
        bool _busy, _again;
        public CloudSync(IBackend backend, SaveStore save) { _backend = backend; _save = save; }

        /// <summary>Qualcosa puo' essere cambiato. Se manca la rete ci riprova la volta dopo.</summary>
        public async void Touch()
        {
            if (!_backend.Online || string.IsNullOrEmpty(_save.Data.nick)) return;
            _again = true;
            if (_busy) return;
            _busy = true;
            try
            {
                while (_again)
                {
                    _again = false;
                    await Task.Delay(QuietMs);
                    if (_again) continue;
                    var doc = UserDoc.Of(_save); string sig = UserDoc.Signature(_backend.UserId, doc);
                    if (sig == _save.Data.cloudSig) continue;
                    await _backend.SaveUserAsync(doc);
                    _save.Data.cloudSig = sig; _save.Save();
                }
            }
            catch (Exception e) { Debug.LogWarning("Salvataggio online: " + e.Message); }
            finally { _busy = false; }
        }
    }
}
