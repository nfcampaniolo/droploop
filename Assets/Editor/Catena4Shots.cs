using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Game;

namespace Catena4.EditorTools
{
    /// <summary>
    /// Prova da riga di comando: entra in Play, gioca con i pulsanti veri e salva le schermate in Builds/shots.
    /// Unity -batchmode -projectPath . -executeMethod Catena4.EditorTools.Catena4Shots.Run
    /// Si ferma se nell'editor c'e' gia' un salvataggio, per non toccarlo.
    /// </summary>
    [InitializeOnLoad]
    public static class Catena4Shots
    {
        const string Key = "catena4.shots", Save = "catena4.save2", Out = "Builds/shots/", Short = "catena4.shots.account", Errors = "catena4.shots.errors", Friend = "catena4.shots.friend";
        static IEnumerator _run; static RenderTexture _rt; static Camera _cam; static int _bad;

        static Catena4Shots()
        {
            if (!SessionState.GetBool(Key, false)) return;
            Application.logMessageReceived += (m, stack, type) =>
            {
                if (type == LogType.Exception && stack.Contains("Catena4")) { _bad++; Note(m + "\n" + stack); }
            };
            EditorApplication.update += Tick;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void FakeServer()
        {
            if (SessionState.GetBool(Key, false) && (SessionState.GetBool(Short, false) || SessionState.GetBool(Friend, false))) Catena4Bootstrap.TestBackend = () => _phone = new CloudCheck.Phone(new CloudCheck.Server()) { In = false };
        }

        /// <summary>Solo account, scelta dei progressi e rete che va e viene, con un server finto (circa un minuto).</summary>
        public static void RunAccount() { SessionState.SetBool(Short, true); Run(); }

        /// <summary>Solo Problemi e Riscatti giocati male: un errore non chiude, si fallisce solo perdendo.</summary>
        public static void RunErrors() { SessionState.SetBool(Errors, true); Run(); }

        /// <summary>Solo la sfida con un amico finto (FakeFriend): crea, entra, serie, rivincita, tempo, abbandono, rete.</summary>
        public static void RunFriend() { SessionState.SetBool(Friend, true); Run(); }

        public static void Run()
        {
            if (PlayerPrefs.HasKey(Save)) { Debug.LogError("C'e' un salvataggio nell'editor: mi fermo."); EditorApplication.Exit(3); return; }
            if (Directory.Exists(Out)) Directory.Delete(Out, true);
            Directory.CreateDirectory(Out);
            SessionState.SetBool(Key, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            EditorApplication.EnterPlaymode();
        }

        static void Note(string s) { File.AppendAllText(Out + "note.txt", s + "\n"); }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (_run == null) _run = SessionState.GetBool(Short, false) ? AccountScript() : SessionState.GetBool(Errors, false) ? ErrorsScript() : SessionState.GetBool(Friend, false) ? FriendScript() : Script();
            try { if (Step(_run)) return; } catch (Exception e) { _bad++; Note(e.ToString()); }
            EditorApplication.update -= Tick;
            PlayerPrefs.DeleteKey(Save); PlayerPrefs.Save();
            Note("errori " + _bad);
            EditorApplication.Exit(_bad == 0 ? 0 : 2);
        }

        static bool Step(IEnumerator it)
        {
            var inner = it.Current as IEnumerator;
            if (inner != null && Step(inner)) return true;
            return it.MoveNext();
        }

        static Button Find(string name) { return UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == name && b.interactable && b.isActiveAndEnabled); }
        static IEnumerator Wait(float s) { double t = EditorApplication.timeSinceStartup + s; while (EditorApplication.timeSinceStartup < t) yield return null; }
        static IEnumerator Until(Func<bool> f, float max) { double t = EditorApplication.timeSinceStartup + max; while (!f() && EditorApplication.timeSinceStartup < t) yield return null; if (!f()) { _bad++; Note("attesa scaduta"); } }
        static void Tap(string name) { var b = Find(name); if (b == null) { _bad++; Note("manca " + name); } else b.onClick.Invoke(); }

        /// <summary>Segnala i testi tagliati o rimpiccioliti troppo per entrare nel loro spazio.</summary>
        static void CheckTexts(string shot)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled || t.text == "") continue;
                var g = t.cachedTextGenerator; float used = !t.resizeTextForBestFit ? 1f : g.fontSizeUsedForBestFit / (t.resizeTextMaxSize * t.pixelsPerUnit);
                if (g.characterCountVisible < t.text.TrimEnd().Length || used < 0.8f) Note("stretto " + shot + " " + used.ToString("0.00") + ": " + t.text.Replace("\n", " / "));
            }
        }

        static void Shot(string name)
        {
            Canvas.ForceUpdateCanvases(); _cam.Render(); CheckTexts(name);
            var old = RenderTexture.active; RenderTexture.active = _rt;
            var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); t.Apply(); RenderTexture.active = old;
            File.WriteAllBytes(Out + name + ".png", t.EncodeToPNG()); UnityEngine.Object.Destroy(t);
        }

        /// <summary>Caso truccato: il prossimo evento annunciato e' un Turbo (l'ultima fascia di EventScheduler).</summary>
        sealed class AlwaysTurbo : System.Random { public override double NextDouble() { return 0.999; } }

        /// <summary>Scorre la revisione aperta: tutte le mosse devono avere un voto; poi gioca una continuazione e chiude.</summary>
        static IEnumerator ReviewTour(App app, string shot, bool full)
        {
            var h = ((MatchConfig)typeof(MatchScreen).GetField("_cfg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(app.Match)).Engine.History;
            double t0 = EditorApplication.timeSinceStartup;
            int ready = h.Count(m => m.Review != null);
            if (full) { yield return Wait(0.25f); Shot(shot + "_calcolo"); }
            yield return Until(() => Find("ReviewMove0") != null, 120f);
            if (h.Any(m => m.Review == null)) { _bad++; Note("revisione aperta prima di essere pronta"); }
            Note(shot + ": " + h.Count + " mosse, gia' pronte " + ready + ", attesa " + (EditorApplication.timeSinceStartup - t0).ToString("0.0") + " s, stimate " + h.Count(m => m.Review != null && m.Review.J.Estimated));
            int n = 0;
            for (int i = 0; i < h.Count; i++)
            {
                if (i > 0) Tap("ReviewNext");
                if (h[i].Review == null || (h[i].Review.IsBest && i != h.Count - 1) || n++ > 5) continue;
                yield return Wait(1.6f); Shot(shot + "_" + (i + 1)); Note((i + 1) + ". " + h[i].Review.J.Cls + " · " + h[i].Review.Why());
                if (n == 1 && Find("ReviewBest") != null) { Tap("ReviewBest"); yield return Wait(3.5f); Shot(shot + "_linea"); }
            }
            app.Back(); yield return Until(() => GameObject.Find("Review") == null && (Find("back") != null || Find("home") != null), 5f); yield return Wait(0.4f);
        }

        static CloudCheck.Phone _phone;
        static void Check(string what, bool ok) { if (!ok) _bad++; Note((ok ? "ok " : "KO ") + what); }

        static IEnumerator AccountScript()
        {
            yield return Stage();
            var app = UnityEngine.Object.FindFirstObjectByType<Catena4Bootstrap>().App;
            Tap("Skip"); yield return Wait(0.6f); Check("online: nessun avviso", Find("Offline") == null);

            // telefono nuovo, dalla scheda del nome: Google annullato, poi l'account che ha gia' dei progressi
            var old = new CloudCheck.Server { Doc = CloudCheck.Wire(Backend.UserDoc.Of(CloudCheck.Played("Marco Neri", 5000))) }; old.Doc["rev"] = 4L; old.Doc["device"] = "altro";
            Tap("Daily"); yield return Wait(0.5f); Shot("30_nickname_account"); Tap("google"); yield return Wait(0.5f); Check("annullato: si torna al nome", Find("nick_ok") != null && !_phone.In);
            _phone.Google = Backend.SignInResult.Switched; _phone.Existing = old; Tap("google"); yield return Wait(1.2f);
            Check("telefono nuovo: progressi ritrovati senza chiedere", app.Save.Data.nick == "Marco Neri" && app.Save.TopScore == 5000 && Find("keep_phone") == null && Find("Daily") != null); Shot("31_home_ritrovati");
            app.Profile(); yield return Wait(0.4f); Shot("32_profilo"); Tap("Account"); yield return Wait(0.4f); Shot("33_account");

            // in aereo: si gioca, l'avviso c'e', al ritorno si sincronizza
            app.Home(); yield return Wait(0.3f); _phone.Net = false; yield return Wait(0.6f); Shot("34_home_offline"); Check("offline: avviso", Find("Offline") != null);
            Tap("Offline"); yield return Wait(0.5f); Shot("35_offline"); Tap("close"); yield return Wait(0.4f);
            Tap("Infinity"); yield return Until(() => Find("Column3") != null, 20f); Check("offline si gioca", Find("Column3") != null); app.Home(); yield return Wait(0.3f);
            app.Save.Best = 6000; app.Commit(); app.Account(); yield return Wait(0.3f); Tap("SignOut"); yield return Wait(0.4f); Shot("36_esci"); Tap("sign_out"); yield return Wait(0.6f);
            Check("offline non si esce: si perderebbe qualcosa", _phone.In && app.Save.Best == 6000); app.Home(); yield return Wait(3f);
            int writes = old.Writes; _phone.Net = true; yield return Wait(0.8f); Shot("37_di_nuovo_online");
            Check("al ritorno tutto sincronizzato", Find("Offline") == null && old.Writes == writes + 1 && old.Score == 6000);

            // un altro telefono e' andato avanti e anche questo: si sceglie
            var other = CloudCheck.Wire(Backend.UserDoc.Of(app.Save)); ((Dictionary<string, object>)other["items"])["gems"] = 999L; other["rev"] = 40L; other["device"] = "altro";
            _phone.Net = false; yield return Wait(0.3f); app.Save.Best = 7000; app.Commit(); old.Doc = other; _phone.Net = true; yield return Wait(1f);
            Shot("38_scelta"); Check("due progressi: si sceglie", Find("keep_phone") != null && Find("keep_account") != null);
            app.Back(); app.Resume(); yield return Wait(0.6f); Check("la scelta non si salta", Find("keep_phone") != null);
            Tap("keep_phone"); yield return Wait(4f); Check("tenuti quelli del telefono", old.Score == 7000 && Backend.UserDoc.Rev(old.Doc) == 41 && app.Prog.Gems != 999);
            other["rev"] = 50L; other["device"] = "altro"; _phone.Net = false; yield return Wait(0.3f); app.Save.Best = 7100; app.Commit(); old.Doc = other; _phone.Net = true; yield return Wait(1f);
            Tap("keep_account"); yield return Wait(0.6f); Check("tenuti quelli dell'account", app.Prog.Gems == 999 && Find("keep_phone") == null);

            // uscita, poi accesso da ospite con un account mai usato, poi eliminazione
            app.Account(); yield return Wait(0.3f); Tap("SignOut"); yield return Wait(0.4f); Tap("sign_out"); yield return Wait(0.8f); Shot("39_ospite");
            Check("uscito: telefono da zero, account intatto", !_phone.In && string.IsNullOrEmpty(app.Save.Data.nick) && app.Save.TopScore == 0 && old.Doc != null && app.Save.Data.tutorialSeen);
            app.Save.Data.nick = "Bruno"; app.Save.Best = 300; app.Commit(); yield return Wait(6.5f); var mine = _phone.S; Check("ospite salvato", mine.Doc != null);
            _phone.Google = Backend.SignInResult.Linked; Tap("Google"); yield return Wait(0.8f); Shot("40_collegato"); Check("collegato: stessi progressi", _phone.In && app.Save.Data.nick == "Bruno" && _phone.S == mine && Find("Daily") != null);
            app.Account(); yield return Wait(0.3f); Tap("DeleteAccount"); yield return Wait(0.4f); Shot("41_elimina"); Tap("delete"); yield return Wait(0.8f);
            Check("eliminato tutto", mine.Doc == null && mine.Score == -1 && !_phone.In && string.IsNullOrEmpty(app.Save.Data.nick));
            long rev = 90;
            foreach (string lang in new[] { "it", "es", "pt", "ja" })
            {
                app.Save.Data.lang = Catena4.Core.Loc.Lang = lang; _phone.In = false; app.Account(); yield return Wait(0.3f); Shot("42_ospite_" + lang);
                Tap("DeleteAccount"); yield return Wait(0.4f); Shot("43_elimina_" + lang); Tap("close"); yield return Wait(0.3f);
                app.Home(); _phone.Net = false; yield return Wait(0.3f); Tap("Offline"); yield return Wait(0.4f); Shot("44_offline_" + lang); Tap("close"); yield return Wait(0.3f);
                app.Save.Data.nick = "Bruno"; app.Save.Best = 300; app.Commit(); _phone.In = true; other["rev"] = ++rev; _phone.S.Doc = other; _phone.Net = true; yield return Wait(1f); Shot("45_scelta_" + lang);
                Tap("keep_account"); yield return Wait(0.5f);
            }
        }

        static FakeFriend _friend;
        static MatchConfig Live(App app) { return (MatchConfig)typeof(MatchScreen).GetField("_cfg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(app.Match); }
        static bool Said(string text) { return UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text == text); }
        static bool OnBoard(App app) { return Enumerable.Range(0, 7).Any(c => Find("Column" + c) != null); }

        /// <summary>Gioca (bene) contro l'amico finto finche' compare uno dei pulsanti, al massimo `moves` mosse.</summary>
        static IEnumerator Versus(App app, int moves, string shot, params string[] stop)
        {
            var mind = new Catena4.Core.Analyzer(); int n = 0; double end = EditorApplication.timeSinceStartup + 90;
            while (!stop.Any(s => Find(s) != null) && EditorApplication.timeSinceStartup < end)
            {
                _friend.Tick();
                if (OnBoard(app))
                {
                    if (n == moves) yield break;
                    var e = Live(app).Engine; if (!_friend.Same(e)) { _bad++; Note("le due tavole sono diverse alla mossa " + e.Ply); yield break; }
                    if (n == 2 && shot != null) Shot(shot);
                    var sc = mind.Scores(e.Snapshot(), Catena4.Core.Piece.Hum, 5, 20000L);
                    Tap("Column" + Enumerable.Range(0, 7).Where(c => sc[c] != Catena4.Core.Solver.Illegal).OrderByDescending(c => sc[c]).First()); n++;
                }
                yield return Wait(0.1f);
            }
            if (EditorApplication.timeSinceStartup >= end) { _bad++; Note("partita con l'amico non finita"); }
        }

        static IEnumerator Ticks(Func<bool> f, float max) { yield return Until(() => { _friend.Tick(); return f(); }, max); }

        static IEnumerator FriendScript()
        {
            yield return Stage();
            var app = UnityEngine.Object.FindFirstObjectByType<Catena4Bootstrap>().App; app.EndTutorial(); app.Save.Data.nick = "Marco"; Catena4.Core.Loc.Lang = "it"; int gems = app.Prog.Gems;
            app.Save.AddRiscatto(Catena4.Core.State.FromMoves(app.Puzzles[0].m), "inf"); app.Home(); yield return Wait(0.5f); Shot("60_home");
            Tap("Puzzles"); yield return Wait(0.4f); Shot("60_problemi"); Tap("Riscatti"); yield return Wait(0.4f); Shot("60_riscatti"); app.Back(); yield return Wait(0.3f); Check("Indietro dai Riscatti: Problemi", Find("Riscatti") != null && Find("P0") != null);

            // crea: al meglio di 3, solo Gravita'
            app.Home(); yield return Wait(0.3f); Tap("Friend"); yield return Wait(0.4f); Shot("61_amico"); Tap("Intruder"); yield return Wait(0.2f); Tap("Games3"); yield return Wait(0.3f); Shot("61_scelte");
            Catena4.Core.RoomRules asked = null; _phone.OnCreate = r => { asked = r; _friend = new FakeFriend(r, true, 4); return _friend.App; };
            Tap("Create"); yield return Wait(0.5f); Shot("62_codice"); Check("scelte nella stanza", asked != null && asked.Gravity && !asked.Intruder && asked.Games == 3 && app.Save.Data.lastRoom == "ABC234");
            _friend.Enter(); yield return Versus(app, 99, "63_partita", "next", "again"); yield return Wait(0.6f); _friend.Tick(); Shot("64_tra_due_partite");
            Check("prima partita: " + Live(app).Engine.Result + " qui, " + _friend.Engine.Result + " dall'amico", Live(app).Engine.Result == Catena4.Core.MatchResult.Win && _friend.Engine.Result == Catena4.Core.MatchResult.Loss && Find("next") != null);
            _friend.WantsNext = false; Tap("next"); yield return Wait(0.3f);
            for (int i = 0; i < 5 && Find("next") != null; i++) yield return Wait(0.2f);
            _friend.WantsNext = true; yield return Ticks(() => OnBoard(app), 10f); _friend.WantsNext = false; yield return Versus(app, 99, null, "next", "again"); yield return Wait(0.6f); Shot("65_fine_sfida"); Check("nessun avviso prima della richiesta", !Said("Giulia vuole la rivincita")); Check("2 a 0: la sfida e' finita", Find("again") != null && _friend.Game == 1);
            _friend.WantsNext = true; yield return Ticks(() => GameObject.Find("again") != null && Said("Giulia vuole la rivincita"), 5f); yield return Wait(0.3f); Shot("66_vuole_la_rivincita"); Check("l'avviso della rivincita", Said("Giulia vuole la rivincita"));
            Tap("again"); yield return Ticks(() => OnBoard(app), 10f); yield return Versus(app, 2, null, "next", "again"); Check("rivincita cominciata", _friend.Game == 2 && OnBoard(app));

            // l'amico perde il collegamento e non torna
            Room.AwaySeconds = 2.5; _friend.S.Put("on/g", 123L); yield return Wait(0.7f); Shot("67_amico_offline"); Check("si aspetta prima di dare la vittoria", Find("back") == null);
            yield return Until(() => Find("back") != null, 10f); yield return Wait(0.5f); Shot("68_abbandono"); Check("abbandono: vinta, niente rivincita", Find("again") == null && Equals(_friend.S.Get("left"), "g"));
            Tap("back"); yield return Wait(0.5f); Check("stanza cancellata", _friend.S.Data == null && Find("Create") != null && app.Save.Data.lastRoom == ""); Room.AwaySeconds = 30;

            // entra con un codice
            _phone.OnJoin = c => { throw new RoomException(RoomError.NotFound); };
            Tap("Join"); yield return Wait(0.5f); Shot("70_inserisci"); UnityEngine.Object.FindFirstObjectByType<InputField>().text = "abc"; Tap("join"); yield return Wait(0.3f); Shot("70_corto"); Check("codice corto: non passa", Find("join") != null);
            UnityEngine.Object.FindFirstObjectByType<InputField>().text = "abc 234"; Tap("join"); yield return Wait(0.5f); Shot("70_non_esiste"); Check("codice inesistente: si riprova", Find("join") != null);
            string typed = null; _phone.OnJoin = c => { typed = c; _friend = new FakeFriend(new Catena4.Core.RoomRules { Gravity = true, Intruder = true, Games = 1 }, false, 9); return _friend.App; };
            Tap("join"); yield return Versus(app, 2, null, "again"); Check("entrato con il codice", typed == "ABC234" && OnBoard(app));

            // all'amico finisce il tempo: si aspetta un po', poi vale
            _friend.Left = -6.5; yield return Versus(app, 1, null, "again"); _friend.Plays = false; Tap("Column" + Enumerable.Range(0, 7).First(c => Find("Column" + c) != null));
            yield return Ticks(() => Find("again") != null, 20f); yield return Wait(0.6f); Shot("71_tempo_amico"); Check("tempo dell'amico: vinta", Equals(_friend.S.Get("games/g0/end/s"), "h"));
            // rivincita, e il tempo finisce qui
            _friend.Plays = true; Tap("again"); yield return Ticks(() => OnBoard(app), 10f); yield return Versus(app, 1, null, "again");
            typeof(MatchScreen).GetField("_left", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(app.Match, 0.4); yield return Ticks(() => Find("again") != null, 6f); yield return Wait(0.6f); Shot("72_tempo_mio");
            Check("il mio tempo: persa", Equals(_friend.S.Get("games/g1/end/s"), "g"));
            // rivincita, e si abbandona
            Tap("again"); yield return Ticks(() => OnBoard(app), 10f); yield return Versus(app, 1, null, "again"); app.Back(); yield return Wait(0.4f); Shot("73_conferma"); Tap("leave"); yield return Until(() => Find("Create") != null, 3f); yield return Wait(0.3f);
            Check("abbandono mio: lo sa anche l'amico", Equals(_friend.S.Get("left"), "g") && Find("Create") != null && _friend.Me.Cut(2) == RoomCut.FoeLeft);

            // senza rete: a partita in corso, poi dalla pagina
            _phone.OnCreate = r => { _friend = new FakeFriend(r, true, 4); return _friend.App; };
            Tap("Create"); yield return Wait(0.3f); _friend.Enter(); yield return Versus(app, 1, null, "again"); Room.LostSeconds = 2; _friend.App.Net(false); yield return Wait(0.6f); Shot("74_io_offline");
            yield return Until(() => Find("back") != null, 10f); yield return Wait(0.5f); Shot("75_collegamento_perso"); Check("collegamento perso: persa", Find("back") != null); Tap("back"); Room.LostSeconds = 60; yield return Wait(0.4f);
            // si esce mentre si aspetta: la stanza sparisce
            Tap("Create"); yield return Wait(0.3f); app.Back(); yield return Wait(0.3f); Check("sfida annullata: niente stanza", _friend.S.Data == null);
            app.Friend(); _phone.Net = false; _phone.OnCreate = r => { Check("offline non si crea", false); return null; }; yield return Wait(0.3f); Tap("Create"); yield return Wait(0.5f); Shot("76_offline"); _phone.Net = true; yield return Wait(2.5f);
            Check("gemme intatte", app.Prog.Gems == gems);

            foreach (string lang in new[] { "en", "es", "pt", "ja" })
            {
                app.Save.Data.lang = Catena4.Core.Loc.Lang = lang; app.Home(); yield return Wait(0.3f); Shot("80_home_" + lang); app.Friend(); yield return Wait(0.3f); Shot("81_amico_" + lang); app.Rules(); yield return Wait(0.3f); Shot("82_regole_" + lang);
                app.PuzzleList(0); yield return Wait(0.3f); Shot("83_problemi_" + lang); app.Friend(); yield return Wait(0.2f);
                _phone.OnCreate = r => { _friend = new FakeFriend(new Catena4.Core.RoomRules { Games = 3 }, true, 4); return _friend.App; };
                Tap("Create"); yield return Wait(0.4f); Shot("84_codice_" + lang); _friend.Enter(); yield return Versus(app, 1, null, "again");
                _friend.S.Put("games/g0/end", new Dictionary<string, object> { { "s", "g" }, { "p", "m30" } }); yield return Until(() => Find("next") != null, 5f); yield return Wait(0.4f); Shot("85_tempo_" + lang); _friend.S.Put("left", "g");
                yield return Until(() => Find("back") != null, 5f); yield return Wait(0.4f); Shot("86_abbandono_" + lang); Tap("back"); yield return Wait(0.3f);
            }
        }

        static IEnumerator ErrorsScript()
        {
            yield return Stage();
            var app = UnityEngine.Object.FindFirstObjectByType<Catena4Bootstrap>().App; app.EndTutorial(); app.Save.Data.nick = "Marco";
            int pi = Array.FindIndex(app.Puzzles, q => q.k == "w" && q.n == 4); var start = Catena4.Core.State.FromMoves(app.Puzzles[pi].m);
            app.Run(ct => app.Flows.PuzzleAsync(pi, -1, ct)); yield return Wait(0.5f);
            yield return PlayOut(app, "50_problema", true); Check("problema perso: finisce nei Riscatti", app.Save.Data.riscatti.Count == 1 && app.Save.Stars(pi) == 0);
            app.Save.Data.riscatti.Clear(); app.Save.AddRiscatto(start, "inf");
            app.Run(app.Flows.RiscattiAsync); yield return Wait(0.5f);
            yield return PlayOut(app, "51_riscatto", true); Check("riscatto perso: resta in elenco", app.Save.Data.riscatti.Count == 1);
            Tap("retry"); yield return Wait(0.6f);
            yield return PlayOut(app, "52_riscatto_giusto", false); Check("riscatto vinto: esce dall'elenco", app.Save.Data.riscatti.Count == 0);
        }

        /// <summary>Gioca fino alla scheda finale la mossa migliore, oppure (badly) una che perde, ma il piu' tardi possibile: la partita deve andare avanti dopo il primo errore e chiudersi con la sconfitta.</summary>
        static IEnumerator PlayOut(App app, string shot, bool badly)
        {
            var field = typeof(MatchScreen).GetField("_cfg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var engine = ((MatchConfig)field.GetValue(app.Match)).Engine; var judge = new Catena4.Core.Analyzer(); int mine = 0;
            while (mine < 25)
            {
                yield return Until(() => Enumerable.Range(0, 7).Any(c => Find("Column" + c) != null) || Find("back") != null, 20f);
                if (Find("back") != null) break;
                if (mine == 1) Shot(shot + "_dopo_la_prima");
                var sc = judge.Scores(engine.Snapshot(), Catena4.Core.Piece.Hum, Catena4.Core.Progression.RateDepth, Catena4.Core.Progression.RateNodeBudget);
                Tap("Column" + Enumerable.Range(0, 7).Where(c => sc[c] != Catena4.Core.Solver.Illegal).OrderBy(c => !badly ? -sc[c] : sc[c] < 0 ? -sc[c] - 100000 : sc[c]).First()); mine++; yield return Wait(0.1f);
            }
            yield return Wait(1f); Shot(shot + "_fine");
            Check(shot + ": " + mine + " mosse, " + engine.Result, engine.Over && mine > 1 && engine.Result == (badly ? Catena4.Core.MatchResult.Loss : Catena4.Core.MatchResult.Win));
        }

        static IEnumerator Stage()
        {
            yield return Until(() => Find("Skip") != null, 20f);
            _rt = new RenderTexture(1080, 2280, 24);
            _cam = UnityEngine.Object.FindFirstObjectByType<Camera>(); _cam.cullingMask = -1; _cam.targetTexture = _rt;
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _cam;
        }

        static IEnumerator Script()
        {
            yield return Stage();
            var app = UnityEngine.Object.FindFirstObjectByType<Catena4Bootstrap>().App;
            app.Tutorial(); yield return Wait(0.6f); Shot("00_a");
            Tap("Column4"); yield return Until(() => Find("TutorialNext") != null, 8f); Shot("00_b"); Tap("TutorialNext");
            yield return Wait(0.3f); Shot("00_c"); Tap("Column3"); yield return Until(() => Find("TutorialNext") != null, 8f); Tap("TutorialNext");
            yield return Wait(1f); Shot("00_d"); Tap("TutorialNext"); yield return Wait(0.2f); yield return Until(() => Find("TutorialNext") != null, 8f); Shot("00_d2"); Tap("TutorialNext");
            yield return Wait(0.3f); Shot("00_e"); Tap("TutorialNext");
            yield return Wait(0.2f); yield return Until(() => Find("TutorialNext") != null, 8f); Shot("00_f"); Tap("Skip");
            yield return Wait(1f); Shot("01_home");
            foreach (string page in new[] { "Puzzles", "Riscatti", "Profile", "Missions", "Shop", "Badges", "Settings", "Rules" })
            {
                if (page == "Riscatti") app.PuzzleList(0);
                else if (page == "Missions" || page == "Shop" || page == "Badges") app.Profile(); else if (page == "Rules") app.Settings(); else app.Home();
                yield return Wait(0.3f); Tap(page); yield return Wait(0.4f); Shot("02_" + page.ToLowerInvariant());
                if (page == "Puzzles" && (Find("P0") == null || Find("P1") != null)) { _bad++; Note("problemi non in ordine"); }
            }
            app.Home(); yield return Wait(0.3f);
            // prima partita: serve un nickname, e quelli non validi non passano
            Tap("Daily"); yield return Wait(0.5f); Shot("03_nickname");
            var nick = UnityEngine.Object.FindFirstObjectByType<InputField>();
            foreach (string wrong in new[] { "", "ab", "ciao!", "Cazzone" })
            {
                nick.text = wrong; Tap("nick_ok"); yield return Wait(0.2f);
                if (Find("nick_ok") == null || !string.IsNullOrEmpty(app.Save.Data.nick)) { _bad++; Note("nickname accettato: " + wrong); }
            }
            Shot("03_nickname_errore"); app.Back(); yield return Wait(0.4f);
            if (Find("nick_ok") != null || Find("Daily") == null) { _bad++; Note("Indietro non chiude il nickname"); }
            Tap("Daily"); yield return Wait(0.4f); nick = UnityEngine.Object.FindFirstObjectByType<InputField>(); nick.text = "  Marco   Neri "; Tap("nick_ok"); yield return Wait(0.5f);
            if (app.Save.Data.nick != "Marco Neri") { _bad++; Note("nickname non salvato: " + app.Save.Data.nick); }
            Shot("03_oggi");
            yield return Until(() => Find("Column0") != null, 10f); Tap("Column0");
            // un errore non chiude il problema: si va avanti fino alla fine
            for (int k = 0; k < 22 && Find("back") == null; k++)
            {
                yield return Until(() => Enumerable.Range(0, 7).Any(c => Find("Column" + c) != null) || Find("back") != null, 30f);
                if (Find("back") == null) { Tap("Column" + Enumerable.Range(0, 7).First(c => Find("Column" + c) != null)); yield return Wait(0.15f); }
            }
            yield return Wait(1f); Shot("04_errore"); Note("problema finito con " + app.Prog.DailyStars + " stelle, riscatti " + app.Save.Data.riscatti.Count);
            Tap("review"); yield return ReviewTour(app, "18_revisione_problema", false);
            app.Profile(); yield return Wait(0.4f); Tap("Nick"); yield return Wait(0.5f); Shot("03_nickname_cambia");
            UnityEngine.Object.FindFirstObjectByType<InputField>().text = "WWWWWWWWWWWWWWWW"; Tap("nick_ok"); yield return Wait(0.5f); Shot("03_profilo");
            if (app.Save.Data.nick != "WWWWWWWWWWWWWWWW") { _bad++; Note("nickname non cambiato"); }
            app.Home(); yield return Wait(0.3f);
            Tap("Infinity");
            int n = 0;
            foreach (int c in new[] { 3, 3, 2, 4, 1, 5, 6, 0, 2, 4, 3, 1, 5, 6, 0, 2, 4, 1, 5, 6, 0 }.Concat(Enumerable.Range(0, 70).Select(i => i % 7)))      // poi ogni colonna libera, finche' la partita non finisce
            {
                yield return Until(() => Enumerable.Range(0, 7).Any(i => Find("Column" + i) != null) || Find("next") != null || Find("again") != null, 20f);
                if (Find("next") != null || Find("again") != null) break;
                if (n == 3) Shot("06_partita");
                if (n == 2 && app.Prog.ToolCount(Catena4.Core.ToolKind.Undo) == 1)
                {
                    Tap("ToolUndo"); yield return Wait(0.4f);
                    if (app.Prog.ToolCount(Catena4.Core.ToolKind.Undo) != 0) { _bad++; Note("annulla non usato"); }
                }
                if (n == 2 && app.Prog.ToolCount(Catena4.Core.ToolKind.Gravity) == 1) { Tap("ToolGravity"); yield return Wait(0.4f); Shot("05_gravita_scelta"); }
                if (Find("Column" + c) == null) continue;
                Tap("Column" + c); n++; yield return Wait(0.1f);
                if (n == 3)
                {
                    if (app.Prog.ToolCount(Catena4.Core.ToolKind.Gravity) != 0) { _bad++; Note("gravita' non usata"); }
                    yield return Until(() => GameObject.Find("GravityUp") != null, 10f); yield return Wait(1f); Shot("05_gravita_usata");
                }
                if (n == 4) { yield return Wait(0.32f); Shot("07_caduta"); }
            }
            yield return Until(() => Find("next") != null || Find("again") != null, 25f); yield return Wait(1.2f); Shot("08_fine_livello");
            Tap("review"); yield return ReviewTour(app, "18_revisione", true);
            Tap("Peek"); yield return Wait(0.3f); Shot("09_tavola"); app.Home(); yield return Wait(1f); Shot("10_home_dopo");
            Tap("Infinity"); yield return Until(() => Find("Column3") != null || Find("Column0") != null, 20f); yield return Wait(0.3f); Shot("11_continua");

            // Riscatti: un problema da rifare tutto e una posizione di partita, giocati fino in fondo con le mosse migliori
            int pi = Array.FindIndex(app.Puzzles, q => q.k == "w" && q.n == 4), pj = Array.FindIndex(app.Puzzles, pi + 1, q => q.k == "w" && q.n == 4);
            app.Home(); app.Save.Data.riscatti.Clear();
            app.Save.AddRiscatto(Catena4.Core.State.FromMoves(app.Puzzles[pi].m), "puz", pi + 1);
            app.Save.AddRiscatto(Catena4.Core.State.FromMoves(app.Puzzles[pj].m), "inf");
            var cfg = typeof(MatchScreen).GetField("_cfg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var best = new Catena4.Core.Analyzer();
            app.Riscatti(); yield return Wait(0.4f); Shot("12_riscatti"); Tap("Start"); yield return Wait(0.3f);
            for (int k = 0; k < 2; k++)
            {
                int mine = 0;
                while (mine < 25)
                {
                    yield return Until(() => Enumerable.Range(0, 7).Any(c => Find("Column" + c) != null) || Find("back") != null, 20f);
                    if (Find("back") != null) break;
                    if (mine == 1) Shot("13_riscatto_" + k);
                    if (mine == 1 && k == 0)
                    {
                        Tap("ReviewLive"); yield return Until(() => GameObject.Find("Review") != null, 5f); yield return Wait(1.5f); Shot("18_revisione_durante");
                        Tap("ReviewNext"); yield return Wait(1.2f); Shot("18_revisione_durante_2"); Tap("ReviewNext"); yield return Until(() => GameObject.Find("Review") == null && Enumerable.Range(0, 7).Any(c => Find("Column" + c) != null), 5f);
                    }
                    var sc = best.Scores(((MatchConfig)cfg.GetValue(app.Match)).Engine.Snapshot(), Catena4.Core.Piece.Hum, Catena4.Core.Progression.RateDepth, Catena4.Core.Progression.RateNodeBudget);
                    int col = Enumerable.Range(0, 7).Where(c => sc[c] != Catena4.Core.Solver.Illegal).OrderByDescending(c => sc[c]).First();
                    Tap("Column" + col); mine++; yield return Wait(0.1f);
                }
                yield return Wait(0.8f); Shot("14_riscatto_fine_" + k);
                int left = app.Save.Data.riscatti.Count;
                Note("riscatto " + k + ": mosse " + mine + ", restano " + left);
                if (mine < 2 || left != 1 - k) { _bad++; Note("riscatto non completato"); }
                if (k == 0) { Tap("next"); yield return Wait(0.4f); }
            }

            // percorso dei Problemi: un passo a meta' tappa, poi l'ultimo del legno (tappa chiusa, si apre la pietra)
            foreach (int at in new[] { pi, 99 })
            {
                var stars = app.Save.Data.puzzleStars; Array.Clear(stars, 0, stars.Length);
                for (int i = 0; i < at; i++) stars[i] = 1 + i % 3;
                int gems = app.Prog.Gems;
                app.Run(ct => app.Flows.PuzzleAsync(at, -1, ct)); yield return Wait(0.4f);
                for (int mine = 0; mine < 22; mine++)
                {
                    yield return Until(() => Enumerable.Range(0, 7).Any(c => Find("Column" + c) != null) || GameObject.Find("PathShow") != null || Find("retry") != null, 20f);
                    if (GameObject.Find("PathShow") != null || Find("retry") != null) break;
                    var sc = best.Scores(((MatchConfig)cfg.GetValue(app.Match)).Engine.Snapshot(), Catena4.Core.Piece.Hum, Catena4.Core.Progression.RateDepth, Catena4.Core.Progression.RateNodeBudget);
                    Tap("Column" + Enumerable.Range(0, 7).Where(c => sc[c] != Catena4.Core.Solver.Illegal).OrderByDescending(c => sc[c]).First()); yield return Wait(0.1f);
                }
                yield return Wait(1.1f); Shot("15_percorso_salto_" + at); yield return Wait(1.7f); Shot("16_percorso_" + at);
                yield return Until(() => Find("next") != null, 8f); yield return Wait(1f); Shot("16_scheda_" + at);
                if (app.Save.PuzzlesSolved != at + 1) { _bad++; Note("percorso non avanzato"); }
                if (at == 99 && app.Prog.Gems < gems + Catena4.Core.PuzzlePath.StageGems) { _bad++; Note("tappa senza premio"); }
            }
            foreach (int league in new[] { 1, 2, 7 }) { app.PuzzleList(league); yield return Wait(0.5f); Shot("17_problemi_" + league); }
            if (Find("P999") != null) { _bad++; Note("il diamante e' aperto"); }

            // le altre lingue
            foreach (string code in new[] { "it", "es", "pt", "ja" })
            {
                app.Languages(); yield return Wait(0.1f); Tap("Lang_" + code); yield return Wait(0.1f);
                app.Home(); yield return Wait(0.8f); Shot("20_" + code + "_1");
                app.Settings(); yield return Wait(0.35f); Shot("20_" + code + "_2");
                app.Rules(); yield return Wait(0.35f); Shot("20_" + code + "_3");
                app.Shop(); yield return Wait(0.35f); Shot("20_" + code + "_4");
                app.MissionsPage(); yield return Wait(0.35f); Shot("21_" + code + "_1");
                app.Riscatti(); yield return Wait(0.35f); Shot("21_" + code + "_2");
                app.Profile(); yield return Wait(0.35f); Shot("21_" + code + "_3");
                app.Tutorial(); yield return Wait(0.35f); Shot("21_" + code + "_4");
                app.Home(); var g = new Catena4.Core.MatchEngine(Catena4.Core.Progression.Plan(1), 1);
                foreach (int c in new[] { 3, 3, 3, 3, 2, 4, 1, 0, 4, 4, 5, 2, 2, 1, 1, 5 }) if (!g.Over) g.Play(c, Catena4.Core.SpecialKind.None);
                app.Run(ct => ReviewScreen.ShowAsync(app, g.History, false, ct));
                yield return Until(() => Find("ReviewMove0") != null, 120f);
                int longest = Enumerable.Range(0, g.History.Count).OrderByDescending(i => g.History[i].Review.Why().Length).First();
                for (int i = 0; i < longest; i++) Tap("ReviewNext");
                yield return Wait(1.6f); Shot("22_revisione_" + code);
            }
            // Maestri: elenco, una partita intera, la frase, la scheda
            Catena4.Core.Loc.Lang = "it"; app.Home(); yield return Wait(0.4f); Shot("40_home"); Tap("Masters"); yield return Wait(0.5f); Shot("40_maestri");
            if (Find("Master0") == null || Find("Master1") != null) { _bad++; Note("Maestri non in ordine"); }
            for (int i = 0; i < Catena4.Core.Masters.All.Length - 1; i++) app.Prog.MastersBeaten.Add(Catena4.Core.Masters.All[i].Id);
            bool said = false; int games = 0;
            for (int who = Catena4.Core.Masters.All.Length - 1; who >= 0 && games < 3; who -= 4, games++)
            {
                app.Masters(); yield return Wait(0.3f); Tap("Master" + who); yield return Wait(0.8f); if (games == 0) Shot("41_inizio");
                double stop = EditorApplication.timeSinceStartup + 90; var dice = new System.Random(who);
                while (Find("again") == null && EditorApplication.timeSinceStartup < stop)
                {
                    if (GameObject.Find("Bubble") != null) { yield return Wait(0.35f); if (GameObject.Find("Bubble") != null) { Shot("42_frase_" + who); said = true; } }
                    var free = Enumerable.Range(0, 7).Where(c => Find("Column" + c) != null).ToList();
                    if (free.Count > 0) Tap("Column" + free[dice.Next(free.Count)]);
                    yield return Wait(0.15f);
                }
                if (Find("again") == null) { _bad++; Note("partita col Maestro non finita"); }
                yield return Wait(1f); Shot("43_fine_" + who);
            }
            app.Masters(); yield return Wait(0.3f); GameObject.Find("Content").GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 700f); yield return Wait(0.3f); Shot("40_maestri_aperti");
            Note("Maestro ha parlato: " + said); app.Prog.MastersBeaten.Clear();
            // vittoria: Galileo sbaglia sempre, dall'altra parte si gioca bene; devono arrivare le gemme e aprirsi Cleopatra
            var mind = new Catena4.Core.Analyzer(); int had = app.Prog.Gems;
            for (int round = 0; round < 3 && app.Prog.MastersBeaten.Count == 0; round++)
            {
                app.Masters(); yield return Wait(0.3f); Tap("Master0"); yield return Wait(0.5f);
                var e = ((MatchConfig)typeof(MatchScreen).GetField("_cfg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(app.Match)).Engine; e.Plan.Blunder = e.Plan.Miss = 1.0;
                double stop = EditorApplication.timeSinceStartup + 60;
                while (Find("again") == null && EditorApplication.timeSinceStartup < stop)
                {
                    if (!e.Over && Enumerable.Range(0, 7).Any(c => Find("Column" + c) != null))
                    {
                        var sc = mind.Scores(e.Snapshot(), Catena4.Core.Piece.Hum, 5, 20000L);
                        Tap("Column" + Enumerable.Range(0, 7).Where(c => sc[c] != Catena4.Core.Solver.Illegal).OrderByDescending(c => sc[c]).First());
                    }
                    yield return Wait(0.15f);
                }
            }
            yield return Wait(1.2f); Shot("45_vittoria");
            if (app.Prog.MastersBeaten.Count != 1 || Find("next") == null || app.Prog.Gems < had + 30) { _bad++; Note("vittoria sul Maestro non premiata"); }
            else { Tap("next"); yield return Wait(0.6f); Shot("45_successivo"); }
            // ogni frase in ogni lingua deve stare nel fumetto
            app.Home(); yield return Wait(0.3f);
            foreach (string code in Catena4.Core.Loc.Codes)
            {
                Catena4.Core.Loc.Lang = code;
                foreach (var m in Catena4.Core.Masters.All)
                    foreach (var q in m.Quotes)
                    {
                        var box = UiKit.At(UiKit.NewRect("Prova", app.Overlay), 50f, 300f, 980f, 270f); var view = new MasterView(box, m, new System.Random(1));
                        typeof(MasterView).GetMethod("Speak", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(view, new object[] { Catena4.Core.Loc.T(q) });
                        Canvas.ForceUpdateCanvases(); CheckTexts("fumetto " + code + " " + m.Id); UnityEngine.Object.DestroyImmediate(box.gameObject);
                    }
            }
            Catena4.Core.Loc.Lang = "ja"; app.Masters(); yield return Wait(0.4f); Shot("44_maestri_ja");
            // eventi casuali: una serie al livello 7, in giapponese, finche' non se ne vede uno
            app.Ranking(true); yield return Wait(0.5f); Shot("33_classifica"); Tap("ByScore"); yield return Wait(0.4f);
            app.Home(); app.Prog.ReturnTool(Catena4.Core.ToolKind.Undo); bool turbo = false, offered = false, banner = false, flipped = false, lost = false;
            app.Save.SaveRun(new Catena4.Core.RunState { Level = 71, Cleared = 70, Score = 41230 }); app.Home(); yield return Wait(0.2f); Tap("Infinity");
            var rnd = new System.Random(3); double end = EditorApplication.timeSinceStartup + 45;
            while (EditorApplication.timeSinceStartup < end && !(banner && flipped && lost && turbo))
            {
                if (Find("next") != null) { Tap("next"); yield return Wait(0.3f); }
                var live = cfg.GetValue(app.Match) as MatchConfig;            // eventi piu' frequenti, per vederli tutti in poco tempo
                if (live != null && live.Engine.Plan.Events != null) { live.Engine.Plan.Events.ChancePerPly = 1.0; live.Engine.Plan.Events.MinPly = 1; }
                if (live != null && !turbo) typeof(Catena4.Core.MatchEngine).GetField("_rnd", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(live.Engine, new AlwaysTurbo());
                if (Find("gotit") != null) { if (turbo) { _bad++; Note("Turbo spiegato due volte"); } yield return Wait(0.5f); Shot("38_turbo"); turbo = true; Tap("gotit"); yield return Wait(0.3f); }
                if (Find("undo") != null) { yield return Wait(0.5f); Shot("34_riprendi"); offered = true; Tap("undo"); yield return Wait(0.4f); }
                if (Find("again") != null) { yield return Wait(1.3f); if (!lost) Shot("32_fine_serie"); lost = true; Tap("again"); yield return Wait(0.3f); app.Home(); app.Save.SaveRun(new Catena4.Core.RunState { Level = 71 }); Tap("Infinity"); yield return Wait(0.3f); }
                if (!banner && GameObject.Find("Banner") != null) { banner = true; yield return Wait(0.4f); Shot("30_evento"); }
                if (!flipped && GameObject.Find("GravityUp") != null) { flipped = true; yield return Wait(1.2f); Shot("31_gravita"); }
                var cols = Enumerable.Range(0, 7).Where(c => Find("Column" + c) != null).ToList();
                if (cols.Count > 0) Tap("Column" + cols[rnd.Next(cols.Count)]);
                yield return Wait(0.15f);
            }
            Note("evento visto: " + banner + ", tavola ribaltata: " + flipped + ", sconfitta: " + lost + ", ripresa: " + offered + ", turbo spiegato: " + turbo);
            if (!turbo) { _bad++; Note("Turbo mai visto"); }
            Catena4.Core.Loc.Lang = "it"; app.Prog.Gems = 700; app.Shop(); yield return Wait(4f); Shot("35_negozio_pedine");
            var list = GameObject.Find("Content").GetComponent<RectTransform>(); list.anchoredPosition = new Vector2(0f, 2300f); yield return Wait(0.3f); Shot("35_negozio_pedine_2");
            Tap("Item_disc_waves"); yield return Wait(2.5f); Shot("35_scheda_compra"); Tap("buy"); yield return Wait(0.5f); Shot("35_comprata");
            if (app.Prog.Gems != 400 || app.Prog.Disc != "disc_waves") { _bad++; Note("pedina non comprata"); }
            Tap("Item_disc_crown"); yield return Wait(2f); Shot("35_scheda_obiettivo"); Tap("close"); yield return Wait(0.3f);
            Tap("Item_disc_kiku"); yield return Wait(4f); Shot("35_scheda_cara"); Tap("close"); yield return Wait(0.3f);
            Tap("Tab_board"); yield return Wait(1.5f); Shot("35_negozio_tavole"); Tap("Item_board_night"); yield return Wait(4f); Shot("35_scheda_tavola"); Tap("close"); yield return Wait(0.3f);
            Tap("Tab_fx"); yield return Wait(0.5f); Shot("35_negozio_cadute"); Tap("Item_fx_fireworks"); yield return Wait(1.35f); Shot("35_scheda_caduta"); Tap("close"); yield return Wait(0.3f);
            Catena4.Core.Loc.Lang = "ja"; app.Shop(); yield return Wait(0.5f); Shot("35_negozio_ja");
            app.Prog.Gems = 50; Tap("Tab_tool"); yield return Wait(0.4f); Tap("Buy_Undo"); yield return Wait(0.4f); Shot("35_strumenti");
            if (app.Prog.Gems != 20 || app.Prog.ToolCount(Catena4.Core.ToolKind.Undo) < 1) { _bad++; Note("acquisto non riuscito"); }
            app.BadgesPage(); yield return Wait(3f); Shot("36_stemmi"); Tap("Badge_level100"); yield return Wait(0.5f); Shot("37_stemma");
        }
    }
}
