using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Core;
using static Catena4.Core.Loc;
using Catena4.Notifications;

namespace Catena4.Game
{
    /// <summary>Navigazione e servizi condivisi: salvataggi, backend, suoni, corsie di calcolo, schede e avvisi.</summary>
    public sealed class App
    {
        public readonly SaveStore Save;
        public readonly IBackend Backend;
        readonly CloudSync _cloud;
        public readonly PuzzleEntry[] Puzzles;
        public readonly Sfx Sfx;
        public readonly Lane AiLane = new Lane(), RateLane = new Lane();   // mai condivise tra IA e voti
        Lane _reviewLane;
        /// <summary>Per rivedere le partite intere: tabella grande (84 MB), creata alla prima partita.</summary>
        public Lane ReviewLane { get { return _reviewLane ?? (_reviewLane = new Lane(Reviewer.TableLog)); } }
        public readonly MatchScreen Match;
        public readonly Flows Flows;
        public readonly FriendFlow Friends;

        readonly RectTransform _screens, _overlay;
        readonly Pages _pages;
        readonly Queue<string> _toasts = new Queue<string>();
        CancellationTokenSource _flow = new CancellationTokenSource();
        GameObject _page;
        Action _back;
        string _kind;
        bool _toasting, _disposed;

        public PlayerProgress Prog { get { return Save.Data.prog; } }
        public int Today { get { return Daily.DayNumber(DateTime.Now); } }

        public App(GameObject host, RectTransform root, SaveStore save, IBackend backend, PuzzleEntry[] puzzles)
        {
            Save = save; Backend = backend; Puzzles = puzzles; _cloud = new CloudSync(backend, save);
            Sfx = new Sfx(host, () => !Save.Data.soundOff, () => !Save.Data.hapticsOff);
            _screens = UiKit.NewRect("Screens", root); UiKit.Place(_screens, 0, 0, 1, 1);
            _overlay = UiKit.NewRect("Overlay", root); UiKit.Place(_overlay, 0, 0, 1, 1);
            Match = new MatchScreen(this, _screens);
            _pages = new Pages(this);
            Flows = new Flows(this); Friends = new FriendFlow(this);
        }

        // ---- navigazione ----

        /// <summary>Annulla quello che era in corso e avvia un nuovo flusso. Un errore imprevisto riporta alla Home invece di bloccare.</summary>
        public async void Run(Func<CancellationToken, Task> flow)
        {
            if (_disposed) return;
            _flow.Cancel();
            _flow = new CancellationTokenSource();
            var ct = _flow.Token;
            Clear(_overlay);
            try { await flow(ct); }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!ct.IsCancellationRequested) Home();
            }
        }

        public void Dispose() { _disposed = true; _flow.Cancel(); }

        RectTransform NewPage(Action back, string kind)
        {
            bool same = _page != null && _kind == kind; _kind = kind;
            _flow.Cancel(); Clear(_overlay);
            if (_page != null) UnityEngine.Object.Destroy(_page);
            Match.Root.gameObject.SetActive(false);
            var rt = UiKit.NewRect("Page", _screens); UiKit.Place(rt, 0, 0, 1, 1);
            _page = rt.gameObject; _back = back;
            if (!same) Anim.Appear(rt, rt, 28f, 0.22f);        // riaprire la stessa pagina (aggiornamento) non anima
            return rt;
        }

        /// <summary>Qui, e solo qui, si adottano o si scelgono i progressi arrivati da un altro telefono: nessuna partita e' in corso.</summary>
        public void Home()
        {
            if (_cloud.Other != null && _cloud.NothingToLose) { _cloud.TakeOther(); SubmitScore(); Toast(T("Progress updated from your account")); }
            BeginDay(); _pages.Home(NewPage(null, "Home"));
            if (_cloud.Other != null) Run(ChooseProgressAsync);
        }
        bool AtHome { get { return _page != null && _kind == "Home" && _back == null && _overlay.childCount == 0; } }
        /// <summary>league 0: la pagina del prossimo problema.</summary>
        public void PuzzleList(int league) { _pages.PuzzleList(NewPage(Home, "PuzzleList"), league); }
        public void Riscatti() { _pages.Riscatti(NewPage(() => PuzzleList(0), "Riscatti")); }
        public void Friend() { _pages.Friend(NewPage(Home, "Friend")); }
        public void Masters() { _pages.MastersPage(NewPage(Home, "Masters")); }
        public void Profile() { _pages.Profile(NewPage(Home, "Profile")); }
        /// <summary>mine: si apre intorno alla posizione del giocatore invece che dal primo.</summary>
        public void Ranking(bool byLevel, bool mine = false) { var page = NewPage(Home, "Ranking"); Run(ct => _pages.RankingAsync(page, byLevel, mine, ct)); }
        public void Account() { _pages.Account(NewPage(Profile, "Account")); }
        public void Shop() { Shop("disc"); }
        /// <summary>tab: disc, board, fx oppure tool.</summary>
        public void Shop(string tab) { _pages.Shop(NewPage(Profile, "Shop"), tab); }
        public void MissionsPage() { _pages.Missions(NewPage(Profile, "Missions")); }
        public void BadgesPage() { _pages.BadgesPage(NewPage(Profile, "Badges")); }
        public void Settings() { _pages.Settings(NewPage(Home, "Settings")); }
        public void Languages() { _pages.Languages(NewPage(Settings, "Languages")); }
        public void Rules() { _pages.Rules(NewPage(Settings, "Rules")); }

        /// <summary>Al primo avvio si impara a giocare, poi si va sempre alla Home.</summary>
        public void Start() { if (Save.Data.tutorialSeen) Home(); else Tutorial(); }
        public void Tutorial()
        {
            BeginDay();
            var page = NewPage(EndTutorial, "Tutorial");
            var t = new Tutorial(this, page);
            Run(t.PlayAsync);
        }
        public void TutorialSeen() { Save.Data.tutorialSeen = true; Save.Save(); }
        public void EndTutorial() { TutorialSeen(); Home(); }

        // ---- nickname ----

        /// <summary>Prima di giocare serve un nome: si chiede una volta sola. Il tasto Indietro riporta alla Home e la partita non comincia.</summary>
        public async Task EnsureNickAsync(CancellationToken ct)
        {
            if (!string.IsNullOrEmpty(Save.Data.nick)) return;
            Action mine = Home, old = SwapBack(mine);
            await AskNickAsync(ct);
            RestoreBack(mine, old);
        }

        /// <summary>La scheda del nome: si chiude solo con un nome valido o, se ce n'e' gia' uno, con «Chiudi». Funziona anche senza rete.</summary>
        public async Task AskNickAsync(CancellationToken ct)
        {
            string old = Save.Data.nick; bool first = string.IsNullOrEmpty(old);
            InputField field; Text hint;
            string typed = old, choice;
        again:
            var sheet = NewSheet().Title(T("Your nickname"), UiKit.Fg).Field("NickField", typed, Nickname.Max, out field)
                .Hint(T("Others will see it in the leaderboard."), out hint).Button("nick_ok", first ? T("Continue") : T("Save"), true);
            if (!first) sheet.Button("close", T("Close"), false);
            else if (Backend.CanSignIn && Backend.Online && !Backend.SignedIn) sheet.Button("google", T("I already have an account"), false);
            sheet.Guard(id =>
            {
                if (id != "nick_ok") return true;
                string wrong = NickError(Nickname.Check(Nickname.Clean(field.text)));
                if (wrong != null) { hint.text = wrong; hint.color = UiKit.Red; }
                return wrong == null;
            });
            choice = await sheet.ShowAsync(ct);
            if (choice == "google")
            {
                typed = field.text;
                bool entered = await SignInAsync();
                ct.ThrowIfCancellationRequested();
                if (entered && (_cloud.Other != null || !string.IsNullOrEmpty(Save.Data.nick))) { Home(); ct.ThrowIfCancellationRequested(); }     // si riparte dalla Home con i progressi ritrovati
                goto again;
            }
            if (choice != "nick_ok") return;
            string nick = Nickname.Clean(field.text);
            if (nick == old) return;
            Save.Data.nick = nick; Commit(); SubmitScore();       // la classifica mostra subito il nome nuovo
            Log(first ? "nick_chosen" : "nick_changed");
        }

        // ---- account e rete ----

        /// <summary>Accesso con Google. true se ora il telefono e' collegato; gli eventuali progressi da scegliere li propone la Home.</summary>
        public async Task<bool> SignInAsync()
        {
            if (!Backend.Online) { Toast(T("No connection. Try again later.")); return false; }
            _cloud.Stop();
            try
            {
                var result = await Backend.SignInAsync();
                if (result == SignInResult.Cancelled) return false;
                if (result == SignInResult.Switched) { _cloud.NewAccount(true); await CheckCloudAfterSwitch(); }
                Log("google_sign_in", "existing", result == SignInResult.Switched ? 1 : 0);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Accesso Google: " + e); _cloud.Forget();
                Toast(T("Something went wrong. Try again later.")); return false;
            }
            finally { _cloud.Start(); SubmitScore(); }
        }

        /// <summary>I progressi dell'account appena trovato. Se la rete cade proprio ora si guardano piu' tardi: finche' non si sa, non si scrive niente.</summary>
        async Task CheckCloudAfterSwitch()
        {
            _cloud.Start();
            try { await _cloud.CheckAsync(); }
            catch (Exception e) { Debug.LogWarning("Progressi dell'account: " + e.Message); }
            finally { _cloud.Stop(); }
        }

        /// <summary>Due progressi diversi: sceglie il giocatore, l'altro viene sostituito.</summary>
        async Task ChooseProgressAsync(CancellationToken ct)
        {
            var here = UserDoc.SummaryOf(UserDoc.Of(Save)); var there = UserDoc.SummaryOf(_cloud.Other);
            var sheet = NewSheet().Title(T("Which progress do you keep?"), UiKit.Fg).Text(T("The other one will be replaced."));
            Describe(sheet, T("On this phone"), here); Describe(sheet, T("In your account"), there);
            string choice = await sheet.Button("keep_account", T("Keep the account's"), true).Button("keep_phone", T("Keep this phone's"), true).ShowAsync(ct);
            if (_cloud.Other == null) return;
            if (choice == "keep_account") _cloud.TakeOther(); else _cloud.KeepPhone();
            SubmitScore();
            Log("progress_chosen", "phone", choice == "keep_phone" ? 1 : 0);
            Home();
        }

        static void Describe(Sheet s, string title, UserDoc.Summary p)
        {
            s.Row(title, p.Nick, UiKit.Me, true).Row(T("Highest level"), Num(p.Level), UiKit.Fg).Row(T("Puzzles"), Num(p.Solved), UiKit.Fg).Row(T("Gems"), Num(p.Gems), UiKit.Fg);
        }

        /// <summary>Prima si salva tutto nell'account, poi il telefono ricomincia da zero come ospite.</summary>
        public async Task SignOutAsync()
        {
            if (_cloud.Other != null) { Home(); return; }
            bool saved = false;
            try { saved = await _cloud.SyncAsync(true); if (saved) await _cloud.SendScoreAsync(); }
            catch (Exception e) { saved = false; Debug.LogWarning("Uscita: " + e.Message); }
            if (_cloud.Other != null) { Home(); return; }
            if (!saved) { Toast(T("No connection. Try again later.")); return; }
            _cloud.Stop();
            try { Save.Reset(); _cloud.NewAccount(false); await Backend.SignOutAsync(); }
            finally { _cloud.Start(); }
            Log("signed_out");
        }

        /// <summary>true se l'account e tutti i suoi dati non ci sono piu'.</summary>
        public async Task<bool> DeleteAccountAsync()
        {
            if (!Backend.Online) { Toast(T("No connection. Try again later.")); return false; }
            _cloud.Stop();
            try
            {
                if (!await Backend.DeleteAccountAsync()) return false;
                Save.Reset(); _cloud.NewAccount(false);
                Log("account_deleted"); return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Eliminazione: " + e); _cloud.Forget();
                Toast(T("Something went wrong. Try again later.")); return false;
            }
            finally { _cloud.Start(); }
        }

        const float RetrySeconds = 15f;
        bool _online, _wasOffline, _connecting;
        float _nextTry;

        /// <summary>A ogni fotogramma: si accorge di quando la rete se ne va e torna. Senza rete si gioca a tutto, al ritorno si sincronizza da solo.</summary>
        public void Tick()
        {
            if (_disposed) return;
            bool now = Backend.Online;
            if (now != _online)
            {
                _online = now;
                if (now) Reconnected(); else _wasOffline = true;
                if (AtHome) Home();
            }
            if (!now && !_connecting && Time.realtimeSinceStartup >= _nextTry && Application.internetReachability != NetworkReachability.NotReachable) Reconnect();
        }

        async void Reconnect()
        {
            _connecting = true;
            try { await Backend.InitAsync(); }
            catch (Exception e) { Debug.LogWarning("Ancora offline: " + e.Message); }
            finally { _connecting = false; _nextTry = Time.realtimeSinceStartup + RetrySeconds; }
        }

        async void Reconnected()
        {
            bool waiting = _wasOffline && _cloud.Waiting; _wasOffline = false;
            try
            {
                await _cloud.CheckAsync();
                bool saved = await _cloud.SyncAsync(false);
                await _cloud.SendScoreAsync();
                if (_disposed) return;
                if (_cloud.Other != null) { if (AtHome) Home(); }
                else if (saved && waiting && AtHome) Toast(T("Back online: results synced"));
            }
            catch (Exception e) { Debug.LogWarning("Sincronizzazione: " + e.Message); }
        }

        static string NickError(NickCheck c)
        {
            switch (c)
            {
                case NickCheck.Ok: return null;
                case NickCheck.Short: return T("At least {0} characters.", Nickname.Min);
                case NickCheck.Long: return T("At most {0} characters.", Nickname.Max);
                case NickCheck.Letters: return T("Only letters and numbers, with spaces or . _ - in between.");
                default: return T("Please choose another nickname.");
            }
        }

        public void ShowMatch(Action exit)
        {
            if (_page != null) { _page.SetActive(false); UnityEngine.Object.Destroy(_page); }
            _page = null; _back = Match.OnBack; Match.ExitRequested = exit;
            Match.Root.gameObject.SetActive(true);
        }

        /// <summary>Una schermata sopra le altre prende il tasto Indietro; alla chiusura lo restituisce, se intanto non si e' andati altrove.</summary>
        public Action SwapBack(Action back) { var old = _back; _back = back; return old; }
        public void RestoreBack(Action mine, Action old) { if (_back == mine) _back = old; }

        /// <summary>Tasto Indietro di Android.</summary>
        public void Back() { if (_back != null) _back(); }

        /// <summary>All'avvio e al rientro in primo piano: nuovo giorno, promemoria aggiornati.</summary>
        public void Resume()
        {
            if (_page != null && _back == null) Home(); else BeginDay();
            if (_online) Reconnected();                    // intanto un altro telefono puo' essere andato avanti
        }

        void BeginDay() { Prog.BeginDay(Today); Commit(); }

        /// <summary>Salva e riallinea i promemoria allo stato attuale.</summary>
        public void Commit()
        {
            foreach (var b in Prog.CheckBadges(Save.BadgeInput)) { Log("badge", "id", b.Id); Toast(T("New badge: {0}", b.Name) + "  ·  " + T("+{0} gems", b.Gems)); }
            var items = Prog.CheckUnlocks(Save.BadgeInput);
            foreach (var c in items) Log("unlocked", "id", c.Id);
            if (items.Count == 1) Toast(T("Unlocked: {0}", T(items[0].Name))); else if (items.Count > 1) Toast(T("Unlocked in the shop: {0}", items.Count));
            Save.Save(); _cloud.Touch();
            var d = Save.Data;
            Reminders.Reschedule(d.reminders, d.reminderHour, Prog.DailyDone(Today), d.riscatti.Count);
        }

        // ---- servizi per le schermate ----

        /// <summary>L'area che scorre nella pagina aperta, se c'e'.</summary>
        public ScrollRect PageScroll { get { return _page == null ? null : _page.GetComponentInChildren<ScrollRect>(); } }
        public Transform Overlay { get { return _overlay; } }
        public Sheet NewSheet() { return new Sheet(_overlay, Sfx); }

        public void MakeBack(Transform parent, UnityEngine.Events.UnityAction onClick)
        {
            var hit = UiKit.At(UiKit.MakePanel(parent, "Back", UiKit.Bg, true), 30f, 20f, 100f, 96f);
            UiKit.Place(UiKit.MakeIcon(hit.transform, Icons.Back, UiKit.Fg).rectTransform, 0.24f, 0.24f, 0.76f, 0.76f);
            UiKit.Tappable(hit, () => { Sfx.Tap(); onClick(); });
        }

        public void Log(string name, params object[] pairs)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) d[(string)pairs[i]] = pairs[i + 1];
            Backend.LogEvent(name, d);
        }

        /// <summary>Come SubmitScore, ma si puo' aspettare e segnala gli errori.</summary>
        public Task SendScoreAsync() { return _cloud.SendScoreAsync(); }

        /// <summary>Manda alla classifica i due record. Se manca la rete ci riprova al suo ritorno.</summary>
        public async void SubmitScore()
        {
            if (!Backend.Online) return;
            try { await _cloud.SendScoreAsync(); }
            catch (Exception e) { Debug.LogWarning("Classifica: " + e.Message); }
        }

        public void Share(string text)
        {
            Log("share_tapped");
            if (!Native.Share(text)) Toast(T("Text copied to clipboard"));
        }

        public async void Toast(string text)
        {
            _toasts.Enqueue(text);
            if (_toasting) return;
            _toasting = true;
            while (_toasts.Count > 0 && _overlay != null)
            {
                string msg = _toasts.Dequeue();
                var p = UiKit.Card(_overlay.parent, "Toast", UiKit.Fg, UiKit.Fg);
                var rt = p.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.sizeDelta = new Vector2(860f, 92f);
                var t = UiKit.MakeLabel(rt, "Text", msg, 32, UiKit.OnFill, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiKit.Place(t.rectTransform, 0.04f, 0f, 0.96f, 1f);
                for (float e = 0f; e < 2.4f; e += Anim.Dt)
                {
                    if (p == null) return;
                    rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(80f, -190f, Anim.Smooth(Mathf.Clamp01(e * 5f))));
                    await Task.Yield();
                }
                if (p != null) UnityEngine.Object.Destroy(p.gameObject);
            }
            _toasting = false;
        }

        /// <summary>Festa per un record: petali che scendono piano dietro la scheda.</summary>
        public async void Confetti()
        {
            const int n = 22;
            var layer = UiKit.NewRect("Confetti", _overlay); UiKit.Place(layer, 0, 0, 1, 1);
            var rnd = new System.Random(); var bits = new RectTransform[n]; var from = new Vector2[n]; var speed = new float[n];
            var colors = new[] { UiKit.Opp, UiKit.Hex(0xE59A8C), UiKit.Hex(0xEFC4BA) };
            for (int i = 0; i < n; i++)
            {
                bits[i] = UiKit.MakeIcon(layer, Icons.Petal, colors[i % 3]).rectTransform; float s = 30f + (float)rnd.NextDouble() * 22f;
                bits[i].anchorMin = bits[i].anchorMax = new Vector2((float)rnd.NextDouble(), 1f); bits[i].sizeDelta = new Vector2(s, s);
                from[i] = new Vector2(0f, 60f + (float)rnd.NextDouble() * 700f); speed[i] = 420f + (float)rnd.NextDouble() * 260f;
            }
            for (float t = 0f; t < 6f; t += Anim.Dt)
            {
                if (layer == null) return;
                for (int i = 0; i < n; i++)
                {
                    bits[i].anchoredPosition = from[i] + new Vector2(Mathf.Sin(t * 1.6f + i) * 70f, -speed[i] * t);
                    bits[i].localEulerAngles = new Vector3(0f, 0f, i * 40f + Mathf.Sin(t * 1.3f + i) * 60f);
                }
                await Task.Yield();
            }
            if (layer != null) UnityEngine.Object.Destroy(layer.gameObject);
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var go = t.GetChild(i).gameObject;
                go.SetActive(false);                 // Destroy ha effetto a fine fotogramma
                UnityEngine.Object.Destroy(go);
            }
        }

        public static string Num(int n) { return n.ToString("#,0", new System.Globalization.NumberFormatInfo { NumberGroupSeparator = Loc.Thousands }); }
    }
}
