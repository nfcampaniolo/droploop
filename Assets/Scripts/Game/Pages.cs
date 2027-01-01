using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;
using static Catena4.Core.Loc;

namespace Catena4.Game
{
    /// <summary>Le schermate fuori dalla partita. Ogni apertura le ricostruisce dai dati salvati: niente stato da tenere allineato.</summary>
    public sealed partial class Pages
    {
        const float W = 980f, X = 50f, RowH = 168f;
        readonly App _app;
        public Pages(App app) { _app = app; }

        PlayerProgress Prog { get { return _app.Prog; } }

        /// <summary>Colonna larga 1080, centrata (sui tablet restano i margini).</summary>
        static RectTransform Column(Transform parent, float height)
        {
            var c = UiKit.NewRect("Column", parent);
            c.anchorMin = c.anchorMax = new Vector2(0.5f, 1f); c.pivot = new Vector2(0.5f, 1f);
            c.sizeDelta = new Vector2(1080f, height); c.anchoredPosition = Vector2.zero;
            return c;
        }

        static Text Label(Transform p, string text, int size, Color color, float x, float y, float w, float h, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
        {
            return UiKit.At(UiKit.MakeLabel(p, "Text", text, size, color, a, bold ? FontStyle.Bold : FontStyle.Normal), x, y, w, h);
        }

        Button Btn(Transform p, string name, string text, bool primary, float x, float y, float w, float h, Action onClick)
        {
            Text t;
            var b = UiKit.MakeAction(p, name, text, primary, () => { _app.Sfx.Tap(); onClick(); }, out t);
            t.resizeTextMaxSize = t.fontSize = h < 90f ? 30 : 40;
            return UiKit.At(b, x, y, w, h);
        }

        /// <summary>Riga di menu: un nome, al massimo un dato, un filo sotto.</summary>
        Transform MenuRow(Transform p, string name, string title, string value, Color valueColor, float y, Action onClick)
        {
            var row = UiKit.At(UiKit.MakePanel(p, name, UiKit.Bg), X, y, W, RowH);
            UiKit.Tappable(row, () => { _app.Sfx.Tap(); onClick(); });
            Label(row.transform, title, 46, UiKit.Fg, 0f, 0f, 560f, RowH, TextAnchor.MiddleLeft, true);
            Label(row.transform, value, 38, valueColor, 560f, 0f, 420f, RowH, TextAnchor.MiddleRight);
            if (value == "") UiKit.At(UiKit.MakeIcon(row.transform, Icons.Next, UiKit.Muted), W - 40f, RowH / 2f - 20f, 40f, 40f).gameObject.name = "Chevron";
            UiKit.At(UiKit.MakePanel(row.transform, "Rule", UiKit.Line), 0f, RowH - 2f, W, 2f);
            return row.transform;
        }

        static void Rule(Transform p, float y) { UiKit.At(UiKit.MakePanel(p, "Rule", UiKit.Line), X, y, W, 2f); }

        static void Bar(Transform p, float x, float y, float w, float fraction, Color color)
        {
            UiKit.At(UiKit.MakePill(p, "Track", UiKit.Line), x, y, w, 6f);
            if (fraction > 0f) UiKit.At(UiKit.MakePill(p, "Fill", color), x, y, Mathf.Max(6f, w * Mathf.Clamp01(fraction)), 6f);
        }

        void Header(Transform c, string title, Action back = null)
        {
            _app.MakeBack(c, () => (back ?? _app.Home)());
            Label(c, title, 46, UiKit.Fg, 146f, 24f, 560f, 88f, TextAnchor.MiddleLeft, true);
        }

        // ================================================================ Home

        /// <summary>Barra (profilo, marchio, impostazioni), logo, dropLoop a un tocco, tre icone. Si adatta all'altezza del telefono, senza scorrere.</summary>
        public void Home(RectTransform page)
        {
            Canvas.ForceUpdateCanvases();
            float height = Mathf.Max(1700f, page.rect.height);
            var c = Column(page, height);
            int today = _app.Today; var data = _app.Save.Data;

            bool claim = false;
            for (int i = 0; i < 3; i++) claim |= Prog.Missions.IsDone(i) && !Prog.Missions.Claimed[i];
            Badge(BarIcon(c, "Profile", Icons.Person, 50f, _app.Profile), claim ? "" : null, 66f, 2f);
            BarIcon(c, "Settings", Icons.Gear, 942f, _app.Settings);
            if (_app.Backend.CanSignIn && !_app.Backend.Online)
            {
                var off = UiKit.At(UiKit.MakePanel(c, "Offline", UiKit.Bg), 340f, 32f, 400f, 88f);
                Label(off.transform, T("Offline"), 34, UiKit.Muted, 0f, 0f, 400f, 88f, TextAnchor.MiddleCenter);
                UiKit.Tappable(off, () => { _app.Sfx.Tap(); _app.Run(OfflineAsync); });
            }

            // il logo sulla carta, sotto l'unico blocco pieno: indaco, con le onde seigaiha appena visibili
            const float top = 130f, icons = 250f, foot = 130f;
            float free = height - top - icons - foot, h = Mathf.Clamp(free * 0.33f, 430f, 560f), logo = Mathf.Clamp((free - h - 200f) / Logo.Ratio, 520f, 760f);
            float gap = (free - h - logo * Logo.Ratio) / 3f, y = top + gap;
            Logo.Make(c, 540f - logo / 2f, y, logo);
            y += logo * Logo.Ratio + gap;
            var run = _app.Save.LoadRun(); Color white = UiKit.OnFill, soft = UiKit.Hex(0xC6D0E6);
            var card = UiKit.At(UiKit.MakePanel(c, "Hero", UiKit.Me, true), X, y, W, h);
            var waves = UiKit.At(UiKit.MakePanel(card.transform, "Waves", UiKit.Alpha(white, 0.07f)), 12f, 12f, W - 24f, h - 24f);
            waves.sprite = Icons.Waves; waves.type = Image.Type.Tiled;
            Label(card.transform, "dropLoop", 80, white, 56f, 40f, 700f, 104f, TextAnchor.MiddleLeft, true);
            Label(card.transform, run != null ? T("Level {0}", run.Level) + "  ·  " + App.Num(run.Score) : _app.Save.TopScore > 0 ? T("Record {0}", App.Num(_app.Save.TopScore)) : T("How far can you go?"), 42, soft, 56f, 144f, 700f, 60f);
            Text t;
            var play = UiKit.MakeButton(card.transform, "Infinity", run != null ? T("Continue") : T("Play"), white, UiKit.Me, () => { _app.Sfx.Tap(); _app.Run(_app.Flows.InfinityPlayAsync); }, out t);
            t.resizeTextMaxSize = t.fontSize = 52;
            UiKit.At(play, 44f, h - 194f, W - 88f, 150f);
            var rank = UiKit.At(UiKit.MakePanel(card.transform, "Ranking", UiKit.Me, true), 844f, 44f, 96f, 96f);
            UiKit.Place(UiKit.MakeIcon(rank.transform, Icons.Podium, white).rectTransform, 0.2f, 0.2f, 0.8f, 0.8f);
            UiKit.Tappable(rank, () => { _app.Sfx.Tap(); _app.Ranking(true); });

            y += h + gap;
            Tile(c, "Puzzles", T("Puzzles"), Icons.Target, data.riscatti.Count > 0 ? data.riscatti.Count.ToString() : null, 0, y, () => _app.PuzzleList(0));
            Tile(c, "Masters", T("Masters"), Icons.Crown, null, 1, y, _app.Masters);
            Tile(c, "Friend", T("Friend"), Icons.Friends, null, 2, y, _app.Friend);
            bool done = Prog.DailyDone(today);
            Tile(c, "Daily", T("Today"), done ? Icons.Check : Icons.Calendar, done ? null : "", 3, y, () => _app.Run(done ? (Func<CancellationToken, Task>)DailyDoneAsync : _app.Flows.DailyAsync));

            var how = UiKit.At(UiKit.MakePanel(c, "HowTo", UiKit.Bg), 290f, height - foot, 500f, 96f);
            Label(how.transform, T("How to play"), 36, UiKit.Muted, 0f, 0f, 500f, 96f, TextAnchor.MiddleCenter);
            UiKit.Tappable(how, () => { _app.Sfx.Tap(); _app.Tutorial(); });
        }

        async Task OfflineAsync(CancellationToken ct)
        {
            await _app.NewSheet().Title(T("Offline"), UiKit.Fg).Text(T("You can play everything. Only the leaderboard and your account need a connection. Results sync by themselves when you're back online."))
                .Button("close", T("Close"), true).ShowAsync(ct);
        }

        Transform BarIcon(Transform p, string name, Sprite icon, float x, Action onClick)
        {
            var hit = UiKit.At(UiKit.MakePanel(p, name, UiKit.Panel), x, 32f, 88f, 88f);
            hit.sprite = UiKit.Circle;
            UiKit.Place(UiKit.MakeIcon(hit.transform, icon, UiKit.Fg).rectTransform, 0.26f, 0.26f, 0.74f, 0.74f);
            UiKit.Tappable(hit, () => { _app.Sfx.Tap(); onClick(); });
            return hit.transform;
        }

        /// <summary>Icona con il nome sotto, come sulla schermata del telefono. badge: null niente, "" un punto, altrimenti un numero.</summary>
        void Tile(Transform p, string name, string title, Sprite icon, string badge, int slot, float y, Action onClick)
        {
            var hit = UiKit.At(UiKit.MakePanel(p, name, UiKit.Bg, true), X + slot * 245f, y, 245f, 250f);
            var disc = UiKit.At(UiKit.MakeIcon(hit.transform, UiKit.Circle, UiKit.Panel), 41f, 0f, 162f, 162f);
            UiKit.Place(UiKit.MakeIcon(disc.transform, icon, UiKit.Me).rectTransform, 0.29f, 0.29f, 0.71f, 0.71f);
            Badge(disc.transform, badge, 118f, 4f);
            Label(hit.transform, title, 36, UiKit.Fg, 0f, 178f, 245f, 60f, TextAnchor.MiddleCenter, true);
            UiKit.Tappable(hit, () => { _app.Sfx.Tap(); onClick(); });
        }

        static void Badge(Transform p, string text, float x, float y)
        {
            if (text == null) return;
            float size = text == "" ? 24f : 48f;
            var b = UiKit.At(UiKit.MakeIcon(p, UiKit.Circle, UiKit.Opp), x, y, size, size);
            if (text != "") Label(b.transform, text, 26, UiKit.OnFill, 0f, 0f, size, size, TextAnchor.MiddleCenter, true);
        }

        /// <summary>Il problema di oggi e' gia' fatto: stelle, serie, condivisione.</summary>
        async Task DailyDoneAsync(CancellationToken ct)
        {
            var d = _app.Save.Data;
            while (true)
            {
                var s = _app.NewSheet().Title(T("Today"), UiKit.Fg).Stars(Prog.DailyStars)
                    .Row(T("Days in a row"), Prog.Streak.AliveCount(_app.Today).ToString(), UiKit.Fg);
                if (d.dailyShareDay == _app.Today) s.Button("share", T("Share"), true);
                if (await s.Button("close", T("Close"), false).ShowAsync(ct) != "share") return;
                _app.Share(d.dailyShare);
            }
        }

        // ================================================================ Profilo

        public void Profile(RectTransform page)
        {
            var c = Column(page, 1560f);
            Header(c, T("Profile"));
            string nick = _app.Save.Data.nick; bool named = !string.IsNullOrEmpty(nick);
            var row = UiKit.At(UiKit.MakePanel(c, "Nick", UiKit.Bg), X, 150f, W, 130f);
            UiKit.Tappable(row, () => { _app.Sfx.Tap(); _app.Run(async ct => { await _app.AskNickAsync(ct); _app.Profile(); }); });
            Label(row.transform, named ? nick : T("Your nickname"), 60, named ? UiKit.Me : UiKit.Muted, 0f, 0f, 680f, 130f, TextAnchor.MiddleLeft, true);
            if (named && _app.Backend.UserId != "") Label(row.transform, Nickname.Tag(_app.Backend.UserId), 34, UiKit.Muted, 690f, 0f, 200f, 130f, TextAnchor.MiddleRight);
            UiKit.At(UiKit.MakeIcon(row.transform, Icons.Pencil, UiKit.Muted), W - 56f, 39f, 52f, 52f);
            Rule(c, 290f);
            Label(c, PuzzleRating.Rank(Prog.Rating), 56, UiKit.Fg, X, 320f, 600f, 90f, TextAnchor.MiddleLeft, true);
            Label(c, T("Rating") + "  " + Prog.Rating, 38, UiKit.Muted, 600f, 320f, 430f, 90f, TextAnchor.MiddleRight);
            string[] names = { T("Highest level"), T("Highest score"), T("Days in a row"), T("Gems") };
            string[] values = { _app.Save.TopLevel.ToString(), App.Num(_app.Save.TopScore), Prog.Streak.AliveCount(_app.Today).ToString(), App.Num(Prog.Gems) };
            for (int i = 0; i < 4; i++)
            {
                float x = X + i % 2 * 490f, y = 450f + i / 2 * 180f;
                Label(c, values[i], 64, i == 0 ? UiKit.Me : UiKit.Fg, x, y, 470f, 80f);
                Label(c, names[i], 32, UiKit.Muted, x, y + 82f, 470f, 44f);
            }
            const float menu = 832f;
            Rule(c, menu - 2f);
            int done = 0, ready = 0;
            for (int i = 0; i < 3; i++) if (Prog.Missions.IsDone(i)) { done++; if (!Prog.Missions.Claimed[i]) ready++; }
            MenuRow(c, "Badges", T("Badges"), Prog.Earned.Count + " / " + Badges.Count, UiKit.Muted, menu + 2f * RowH, _app.BadgesPage);
            MenuRow(c, "Missions", T("Missions"), ready > 0 ? T("To collect") : done + " / 3", ready > 0 ? UiKit.Opp : UiKit.Muted, menu, _app.MissionsPage);
            MenuRow(c, "Shop", T("Shop"), Cosmetics.OwnedCount(Prog) + " / " + Cosmetics.All.Length, UiKit.Muted, menu + RowH, _app.Shop);
            if (_app.Backend.CanSignIn) MenuRow(c, "Account", T("Account"), _app.Backend.SignedIn ? "Google" : T("Guest"), UiKit.Muted, menu + 3f * RowH, _app.Account);
        }

        // ================================================================ Account

        /// <summary>Accedere e' facoltativo: serve solo a ritrovare i progressi su un altro telefono.</summary>
        public void Account(RectTransform page)
        {
            var c = Column(page, 1500f); bool signed = _app.Backend.SignedIn;
            Header(c, T("Account"), _app.Profile);
            Label(c, signed ? _app.Backend.Email : T("Guest"), 54, UiKit.Me, X, 160f, W, 90f, TextAnchor.MiddleLeft, true);
            UiKit.At(UiKit.Paragraph(UiKit.MakeLabel(c, "Text", signed ? T("Your progress is saved in your Google account.") : T("Sign in to keep your progress if you change phone. It's optional."),
                38, UiKit.Muted, TextAnchor.UpperLeft)), X, 262f, W, 170f);
            if (signed) Btn(c, "SignOut", T("Sign out"), false, X, 460f, W, 116f, () => _app.Run(SignOutAsync));
            else Btn(c, "Google", T("Sign in with Google"), true, X, 460f, W, 116f, () => _app.Run(async ct =>
            {
                bool entered = await _app.SignInAsync();
                ct.ThrowIfCancellationRequested();
                if (!entered) return;
                _app.Toast(T("Signed in")); _app.Home();             // la Home adotta o fa scegliere i progressi trovati
            }));
            var delete = UiKit.At(UiKit.MakePanel(c, "DeleteAccount", UiKit.Bg), X, 610f, W, 100f);
            Label(delete.transform, T("Delete account"), 38, UiKit.Red, 0f, 0f, W, 100f, TextAnchor.MiddleCenter);
            UiKit.Tappable(delete, () => { _app.Sfx.Tap(); _app.Run(DeleteAccountAsync); });
        }

        async Task SignOutAsync(CancellationToken ct)
        {
            if (await _app.NewSheet().Title(T("Sign out?"), UiKit.Fg).Text(T("Your progress stays in the account. This phone starts again from zero."))
                .Button("sign_out", T("Sign out"), true).Button("close", T("Close"), false).ShowAsync(ct) != "sign_out") return;
            await _app.SignOutAsync();
            if (!ct.IsCancellationRequested) _app.Account();
        }

        async Task DeleteAccountAsync(CancellationToken ct)
        {
            if (await _app.NewSheet().Title(T("Delete account?"), UiKit.Red).Text(T("Progress, nickname and leaderboard score are deleted forever."))
                .Button("delete", T("Delete forever"), true).Button("close", T("Close"), false).ShowAsync(ct) != "delete") return;
            bool gone = await _app.DeleteAccountAsync();
            if (ct.IsCancellationRequested) return;
            if (gone) { _app.Toast(T("Account deleted")); _app.Home(); }
        }

        // ================================================================ Stemmi

        /// <summary>Dodici stemmi: pieno se ottenuto, spento con i progressi se manca. Toccandolo si legge come si ottiene.</summary>
        public void BadgesPage(RectTransform page)
        {
            const float cell = W / 3f, rowH = 370f, size = 190f, height = 180f + 4f * rowH + 60f;
            var c = Column(UiKit.MakeScroll(page, height), height);
            Header(c, T("Badges"), _app.Profile);
            Label(c, Prog.Earned.Count + " / " + Badges.Count, 36, UiKit.Muted, 730f, 24f, 300f, 88f, TextAnchor.MiddleRight);
            var all = Badges.All(); var input = _app.Save.BadgeInput;
            for (int i = 0; i < all.Length; i++)
            {
                var b = all[i]; bool earned = Prog.Earned.Contains(b.Id);
                int value = Mathf.Min(b.Target, Badges.Value(b.Id, Prog, input));
                var hit = UiKit.At(UiKit.MakePanel(c, "Badge_" + b.Id, UiKit.Bg), X + i % 3 * cell, 170f + i / 3 * rowH, cell, rowH - 20f);
                UiKit.Tappable(hit, () => { _app.Sfx.Tap(); _app.Run(ct => BadgeAsync(b, earned, value, ct)); });
                var disc = UiKit.At(UiKit.MakeIcon(hit.transform, UiKit.Circle, earned ? UiKit.Me : UiKit.Hole), (cell - size) / 2f, 16f, size, size);
                UiKit.Place(UiKit.MakeIcon(disc.transform, Icons.Ring, UiKit.Alpha(UiKit.OnFill, earned ? 0.7f : 0f)).rectTransform, 0.05f, 0.05f, 0.95f, 0.95f);
                UiKit.Place(UiKit.MakeIcon(disc.transform, Icons.Crest(b.Id), earned ? UiKit.OnFill : UiKit.Neutral).rectTransform, 0.24f, 0.24f, 0.76f, 0.76f);
                Label(hit.transform, b.Name, 34, earned ? UiKit.Fg : UiKit.Muted, 6f, 222f, cell - 12f, 50f, TextAnchor.MiddleCenter, true);
                if (!earned) Label(hit.transform, value + " / " + b.Target, 30, UiKit.Muted, 0f, 272f, cell, 44f, TextAnchor.MiddleCenter);
            }
        }

        async Task BadgeAsync(Badge b, bool earned, int value, CancellationToken ct)
        {
            await _app.NewSheet().Title(b.Name, earned ? UiKit.Me : UiKit.Fg).Text(b.Goal)
                .Row(T("Progress"), earned ? T("Earned") : value + " / " + b.Target, UiKit.Fg)
                .Row(T("Reward"), T("{0} gems", b.Gems), UiKit.Violet)
                .Button("close", T("Close"), true).ShowAsync(ct);
        }

        // ================================================================ Classifica

        /// <summary>Solo due dati per giocatore: livello massimo e punteggio massimo. Si ordina per l'uno o per l'altro.</summary>
        public async Task RankingAsync(RectTransform page, bool byLevel, bool mine, CancellationToken ct)
        {
            const int pageSize = 50, above = 8; const float near = 900f;      // quanto manca al fondo quando si carica la pagina dopo
            var content = UiKit.MakeScroll(page, 400f); var c = Column(content, 400f);
            Header(c, T("Leaderboard"));
            for (int i = 0; i < 2; i++)
            {
                bool level = i == 0, on = level == byLevel;
                var tab = UiKit.At(UiKit.MakePanel(c, level ? "ByLevel" : "ByScore", UiKit.Bg), X + i * 490f, 150f, 490f, 100f);
                Label(tab.transform, level ? T("Highest level") : T("Highest score"), 38, on ? UiKit.Me : UiKit.Muted, 0f, 0f, 490f, 92f, TextAnchor.MiddleCenter, true);
                UiKit.At(UiKit.MakePanel(tab.transform, "Line", on ? UiKit.Me : UiKit.Line), 0f, on ? 96f : 98f, 490f, on ? 4f : 2f);
                UiKit.Tappable(tab, () => { _app.Sfx.Tap(); _app.Ranking(level); });
            }
            var save = _app.Save; var view = (RectTransform)content.parent; List<Backend.ScoreEntry> list = null; int rank = 0;
            try
            {
                await _app.SendScoreAsync();
                rank = await _app.Backend.RankAsync(save.TopScore, save.TopLevels, byLevel);
                if (mine) list = await _app.Backend.AroundMeAsync(above, byLevel);
                if (list == null || list.Count == 0) { mine = false; list = await _app.Backend.TopScoresAsync(pageSize, byLevel, null); }
            }
            catch (Exception e) { Debug.LogWarning("Classifica: " + e.Message); list = null; }
            ct.ThrowIfCancellationRequested();

            // in cima sempre la propria riga con la posizione vera, e il modo per arrivarci
            float y = 280f, myY = -1f;
            UiKit.At(UiKit.MakePanel(c, "Mine", UiKit.Alpha(UiKit.Me, 0.08f), true), X - 20f, y, W + 40f, 118f);
            RankRow(c, rank > 0 ? App.Num(rank) : "–", new Backend.ScoreEntry { Name = save.Data.nick, Score = save.TopScore, Levels = save.TopLevels, Me = true }, byLevel, y, false);
            y += 138f;
            if (mine) { Btn(c, "GoTop", T("Back to the top"), false, X, y, W, 88f, () => _app.Ranking(byLevel)); y += 108f; }
            else if (list != null && rank > 0)
            {
                Btn(c, "GoMine", T("Go to your position"), false, X, y, W, 88f, () =>
                {
                    if (myY < 0f) _app.Ranking(byLevel, true);                       // non ancora caricata: si riapre la classifica da li'
                    else GlideTo(content, Mathf.Clamp(myY - view.rect.height * 0.4f, 0f, Mathf.Max(0f, content.rect.height - view.rect.height)), ct);
                });
                y += 108f;
            }
            string note = list == null || !_app.Backend.Online ? T("No connection. Try again later.") : null;
            if (note != null) { Label(c, note, 34, UiKit.Muted, X, y + 24f, W, 60f); y += 84f; }

            Action fit = () => { content.sizeDelta = new Vector2(0f, y + 60f); c.sizeDelta = new Vector2(1080f, y + 60f); };     // lunga quanto l'elenco
            int place = mine && list.Count > above ? Mathf.Max(0, rank - list.Count) : 0;
            bool more = mine;                                                        // dopo la propria riga ci sono gli altri
            while (list != null)
            {
                foreach (var e in list) { if (e.Me) myY = y; RankRow(c, App.Num(++place), e, byLevel, y); y += 120f; }
                fit();
                if (!more && list.Count < pageSize) return;
                more = false;
                while (content.anchoredPosition.y + view.rect.height < y - near) await Anim.Frame(ct);
                object after = list[list.Count - 1].Cursor;
                try { list = await _app.Backend.TopScoresAsync(pageSize, byLevel, after); }
                catch (Exception e) { Debug.LogWarning("Classifica: " + e.Message); Label(c, T("No connection. Try again later."), 34, UiKit.Muted, X, y + 24f, W, 60f); y += 84f; list = null; }
                ct.ThrowIfCancellationRequested();
                if (list != null && list.Count == 0) return;
            }
            fit();
        }

        static async void GlideTo(RectTransform content, float to, CancellationToken ct)
        {
            float from = content.anchoredPosition.y;
            try { for (float t = 0f; t < 1f; ) { t = Mathf.Min(1f, t + Anim.Dt / 0.4f); content.anchoredPosition = new Vector2(0f, Mathf.Lerp(from, to, Anim.Smooth(t))); await Anim.Frame(ct); } }
            catch (OperationCanceledException) { }
        }

        void RankRow(Transform c, string place, Backend.ScoreEntry e, bool byLevel, float y, bool rule = true)
        {
            var color = e.Me ? UiKit.Me : UiKit.Fg;
            Label(c, place, 38, UiKit.Muted, X, y, 80f, 118f);
            bool tag = !string.IsNullOrEmpty(e.Tag);
            Label(c, string.IsNullOrEmpty(e.Name) ? T("You") : e.Name, 42, color, X + 90f, y + (tag ? 8f : 0f), 420f, tag ? 66f : 118f, TextAnchor.MiddleLeft, e.Me);
            if (tag) Label(c, e.Tag, 28, UiKit.Muted, X + 90f, y + 68f, 420f, 40f);
            Label(c, T("Level {0}", e.Levels + 1), 38, byLevel ? color : UiKit.Muted, X + 500f, y, 240f, 118f, TextAnchor.MiddleRight, byLevel);
            Label(c, App.Num(e.Score), 38, byLevel ? UiKit.Muted : color, X + 750f, y, 230f, 118f, TextAnchor.MiddleRight, !byLevel);
            if (rule) Rule(c, y + 118f);
        }

        // ================================================================ Impostazioni

        public void Settings(RectTransform page)
        {
            var c = Column(page, 1500f); var d = _app.Save.Data;
            Header(c, T("Settings"));
            float y = 150f;
            Switch(c, "Sound", T("Sound"), !d.soundOff, ref y, () => d.soundOff = !d.soundOff);
            Switch(c, "Haptics", T("Vibration"), !d.hapticsOff, ref y, () => d.hapticsOff = !d.hapticsOff);
            Switch(c, "Reminders", T("Reminder"), d.reminders, ref y, () =>
            {
                d.reminders = !d.reminders; d.remindersAsked = true;
                if (d.reminders) Notifications.Reminders.RequestPermission();
            });
            if (d.reminders)
            {
                MenuRow(c, "Hour", T("Reminder time"), d.reminderHour + ":00", UiKit.Me, y, () => { d.reminderHour = d.reminderHour >= 22 ? 8 : d.reminderHour + 1; _app.Commit(); _app.Settings(); });
                y += RowH;
            }
            MenuRow(c, "Language", T("Language"), LangName, UiKit.Muted, y, _app.Languages); y += RowH;
            MenuRow(c, "Tutorial", T("How to play"), "", UiKit.Muted, y, _app.Tutorial); y += RowH;
            MenuRow(c, "Rules", T("Rules"), "", UiKit.Muted, y, _app.Rules);
        }

        /// <summary>Ogni lingua scritta nella propria lingua: si riconosce anche se quella attiva non si capisce.</summary>
        public void Languages(RectTransform page)
        {
            var c = Column(page, 1500f);
            Header(c, T("Language"), _app.Settings);
            for (int i = 0; i < Codes.Length; i++)
            {
                string code = Codes[i]; bool on = Lang == code;
                var row = MenuRow(c, "Lang_" + code, Names[i], "", UiKit.Muted, 150f + i * RowH, () => { _app.Save.Data.lang = Lang = code; _app.Commit(); _app.Languages(); });
                var mark = row.Find("Chevron").GetComponent<Image>();
                if (on) { mark.sprite = Icons.Check; mark.color = UiKit.Me; } else UnityEngine.Object.Destroy(mark.gameObject);
            }
        }

        void Switch(Transform c, string name, string title, bool on, ref float y, Action flip)
        {
            var row = MenuRow(c, name, title, "", UiKit.Muted, y, () => { flip(); _app.Commit(); _app.Settings(); });
            SwitchMark(row, on);
            y += RowH;
        }

        static void SwitchMark(Transform row, bool on)
        {
            UnityEngine.Object.Destroy(row.Find("Chevron").gameObject);
            var track = UiKit.At(UiKit.MakePill(row, "Track", on ? UiKit.Me : UiKit.Neutral), 862f, 50f, 118f, 68f);
            UiKit.FitPill(track, 68f);
            UiKit.At(UiKit.MakeIcon(track.transform, UiKit.Circle, UiKit.OnFill), on ? 56f : 6f, 6f, 56f, 56f);
        }

        // ================================================================ Missioni

        public void Missions(RectTransform page)
        {
            const float y = 170f;
            var c = Column(page, 1200f);
            Header(c, T("Missions"), _app.Profile);
            Gems(c);
            var m = Prog.Missions;
            int ready = 0;
            for (int i = 0; i < 3; i++)
            {
                var kind = (MissionKind)m.Kinds[i]; int target = MissionBoard.TargetOf(kind);
                bool done = m.IsDone(i); float ry = y + i * 150f;
                if (done && !m.Claimed[i]) ready++;
                var color = m.Claimed[i] ? UiKit.Muted : done ? UiKit.Best : UiKit.Fg;
                Label(c, MissionBoard.Text(kind), 34, color, X, ry, 820f, 60f);
                if (m.Claimed[i]) UiKit.At(UiKit.MakeIcon(c, Icons.Check, UiKit.Best), X + W - 40f, ry + 10f, 40f, 40f);
                else Label(c, m.Progress[i] + " / " + target, 34, color, X + W - 140f, ry, 140f, 60f, TextAnchor.MiddleRight);
                Bar(c, X, ry + 78f, W, m.Progress[i] / (float)target, m.Claimed[i] ? UiKit.Muted : UiKit.Best);
            }
            if (ready > 0)
                Btn(c, "Claim", T("Collect {0} gems", ready * Rewards.MissionGems), true, X, y + 470f, W, 116f, () =>
                {
                    int gems = Prog.ClaimMissions();
                    _app.Log("mission_claimed", "gems", gems);
                    _app.Commit(); _app.MissionsPage();
                    _app.Sfx.Coin(); _app.Toast(T("+{0} gems", gems));
                });
        }

        void Gems(Transform c)
        {
            UiKit.At(UiKit.MakeIcon(c, Icons.Gem, UiKit.Violet), 1030f - 46f - App.Num(Prog.Gems).Length * 22f, 51f, 36f, 36f);
            Label(c, App.Num(Prog.Gems), 36, UiKit.Fg, 730f, 24f, 300f, 88f, TextAnchor.MiddleRight, true);
        }

        // ================================================================ Problemi

        /// <summary>Una pagina per colore, dal legno al diamante. Si va in ordine: tutto cio' che viene dopo il prossimo problema ha il lucchetto.</summary>
        public void PuzzleList(RectTransform page, int league)
        {
            var puzzles = _app.Puzzles; var stars = _app.Save.Data.puzzleStars;
            int next = PuzzlePath.Next(stars), reached = next >= 0 ? PuzzlePath.League(puzzles[next]) : PuzzlePath.Leagues;
            if (league < 1) league = reached;
            int total = 0, done = 0;
            for (int i = 0; i < puzzles.Length; i++) if (PuzzlePath.League(puzzles[i]) == league) { total++; if (stars[i] > 0) done++; }
            const float cell = 98f, rowH = 114f, shift = 130f, top = 590f + shift;      // shift: la riga del Riscatto
            float height = top + (total + 9) / 10 * rowH + 80f;
            var c = Column(UiKit.MakeScroll(page, height), height);
            Header(c, T("Puzzles"));
            Label(c, PuzzleRating.Rank(Prog.Rating) + "  " + Prog.Rating, 36, UiKit.Fg, 600f, 24f, 430f, 88f, TextAnchor.MiddleRight, true);
            if (next >= 0)
                Btn(c, "Next", T("Puzzle {0}", next + 1), true, X, 150f, W, 116f, () => _app.Run(ct => _app.Flows.PuzzleAsync(next, -1, ct)));

            // i propri errori sono problemi anche loro
            int mistakes = _app.Save.Data.riscatti.Count;
            var red = UiKit.At(UiKit.MakePanel(c, "Riscatti", UiKit.Bg), X, 282f, W, 120f);
            UiKit.At(UiKit.MakeIcon(red.transform, Icons.Again, UiKit.Me), 4f, 34f, 52f, 52f);
            Label(red.transform, T("Redemption"), 42, UiKit.Fg, 84f, 0f, 560f, 118f, TextAnchor.MiddleLeft, true);
            if (mistakes > 0) Label(red.transform, mistakes.ToString(), 40, UiKit.Opp, 640f, 0f, 270f, 118f, TextAnchor.MiddleRight, true);
            UiKit.At(UiKit.MakeIcon(red.transform, Icons.Next, UiKit.Muted), W - 40f, 40f, 40f, 40f);
            UiKit.At(UiKit.MakePanel(red.transform, "Rule", UiKit.Line), 0f, 118f, W, 2f);
            UiKit.Tappable(red, () => { _app.Sfx.Tap(); _app.Riscatti(); });

            const float tabW = W / PuzzlePath.Leagues;
            for (int l = 1; l <= PuzzlePath.Leagues; l++)
            {
                int ll = l; bool closed = l > reached;
                var tab = UiKit.At(UiKit.MakePanel(c, "League" + l, UiKit.Bg), X + (l - 1) * tabW, 296f + shift, tabW, 146f);
                var medal = UiKit.At(UiKit.MakeIcon(tab.transform, UiKit.Circle, UiKit.Alpha(PathView.ColorOf(l), closed ? 0.4f : 1f)), tabW / 2f - 42f, 6f, 84f, 84f);
                if (closed) PathView.Lock(medal.transform, new Vector2(42f, 42f), 40f, UiKit.OnFill);
                else UiKit.Place(UiKit.MakeIcon(medal.transform, l < reached || next < 0 ? Icons.Check : Icons.Star, UiKit.OnFill).rectTransform, 0.24f, 0.24f, 0.76f, 0.76f);
                Label(tab.transform, PuzzlePath.LeagueName(l), 25, l == league ? PathView.ColorOf(l) : UiKit.Muted, 2f, 94f, tabW - 4f, 40f, TextAnchor.MiddleCenter, l == league);
                if (l == league) UiKit.At(UiKit.MakePanel(tab.transform, "Line", PathView.ColorOf(l)), 16f, 140f, tabW - 32f, 5f);
                UiKit.Tappable(tab, () => { _app.Sfx.Tap(); _app.PuzzleList(ll); });
            }
            var color = PathView.ColorOf(league);
            Label(c, PuzzlePath.LeagueName(league), 52, color, X, 470f + shift, 600f, 72f, TextAnchor.MiddleLeft, true);
            Label(c, done + " / " + total, 38, UiKit.Muted, 700f, 470f + shift, 330f, 72f, TextAnchor.MiddleRight);
            Bar(c, X, 554f + shift, W, done / (float)total, color);

            int k = 0;
            for (int i = 0; i < puzzles.Length; i++)
            {
                if (PuzzlePath.League(puzzles[i]) != league) continue;
                int index = i, s = stars[i]; bool open = PuzzlePath.Open(stars, i);
                float x = X + k % 10 * cell + 4f, y = top + k / 10 * rowH; k++;
                var b = UiKit.At(open && s == 0 ? UiKit.Card(c, "P" + i, UiKit.Panel, color) : UiKit.MakePanel(c, "P" + i, open ? color : UiKit.Hole, true), x, y, 90f, 104f);
                string number = (i + 1).ToString();
                if (!open)
                {
                    PathView.Lock(b.transform, new Vector2(45f, 42f), 42f, UiKit.Neutral);
                    Label(b.transform, number, 22, UiKit.Neutral, 2f, 66f, 86f, 32f, TextAnchor.MiddleCenter);
                    continue;
                }
                Label(b.transform, number, s == 0 ? 36 : 30, s == 0 ? color : UiKit.OnFill, 2f, s == 0 ? 28f : 12f, 86f, 48f, TextAnchor.MiddleCenter, true);
                if (s > 0) for (int j = 0; j < 3; j++) UiKit.At(UiKit.MakeIcon(b.transform, Icons.Star, UiKit.Alpha(UiKit.OnFill, j < s ? 1f : 0.35f)), 9f + j * 24f, 66f, 24f, 24f);
                UiKit.Tappable(b, () => { _app.Sfx.Tap(); _app.Run(ct => _app.Flows.PuzzleAsync(index, -1, ct)); });
            }
        }

        // ================================================================ Riscatti

        public void Riscatti(RectTransform page)
        {
            var c = Column(page, 1000f); var d = _app.Save.Data;
            Header(c, T("Redemption"), () => _app.PuzzleList(0));
            Label(c, T("Play your mistakes again, to the end."), 34, UiKit.Muted, X, 150f, W, 60f);
            string[] names = { T("To do"), T("Redeemed") };
            string[] values = { d.riscatti.Count.ToString(), d.risDone.ToString() };
            for (int i = 0; i < 2; i++)
            {
                var s = UiKit.At(UiKit.NewRect("Stat", c), X + i * 332f, 250f, 316f, 150f);
                Label(s.transform, names[i], 30, UiKit.Muted, 0f, 84f, 316f, 44f);
                Label(s.transform, values[i], 64, UiKit.Fg, 0f, 0f, 316f, 84f);
            }
            if (d.riscatti.Count > 0) Btn(c, "Start", T("Start"), true, X, 450f, W, 124f, () => _app.Run(_app.Flows.RiscattiAsync));
            else Label(c, T("Nothing to redeem for now."), 38, UiKit.Fg, X, 450f, W, 70f);
        }

        // ================================================================ Maestri

        /// <summary>I dieci Maestri in fila, dal piu' debole: ritratto, nome, quanto sbaglia. Quelli ancora chiusi sono spenti, col lucchetto.</summary>
        public void MastersPage(RectTransform page)
        {
            const float rowH = 200f, top = 160f; float height = top + Masters.All.Length * rowH + 60f;
            var c = Column(UiKit.MakeScroll(page, height), height);
            Header(c, T("Masters"));
            Label(c, Masters.BeatenCount(Prog) + " / " + Masters.All.Length, 36, UiKit.Muted, 730f, 24f, 300f, 88f, TextAnchor.MiddleRight);
            for (int i = 0; i < Masters.All.Length; i++)
            {
                var m = Masters.All[i]; int index = i; bool open = Masters.Open(Prog, i), beaten = Prog.MastersBeaten.Contains(m.Id);
                var row = UiKit.At(UiKit.MakePanel(c, "Master" + i, UiKit.Bg), X, top + i * rowH, W, rowH);
                UiKit.At(UiKit.MakeIcon(row.transform, MasterView.Portrait(m.Id), open ? Color.white : UiKit.Alpha(Color.white, 0.32f)), 0f, 20f, 160f, 160f);
                Label(row.transform, T(m.Name), 44, open ? UiKit.Fg : UiKit.Muted, 200f, 38f, 520f, 66f, TextAnchor.MiddleLeft, true);
                Label(row.transform, T("Mistakes {0}%", m.ErrorText), 32, UiKit.Muted, 200f, 104f, 520f, 50f);
                if (beaten) UiKit.At(UiKit.MakeIcon(row.transform, Icons.Check, UiKit.Best), W - 52f, rowH / 2f - 22f, 44f, 44f);
                else
                {
                    Price(row.transform, m.Gems, open ? 790f : 800f, rowH / 2f - 21f, open);
                    UiKit.At(UiKit.MakeIcon(row.transform, open ? Icons.Next : Icons.Lock, open ? UiKit.Me : UiKit.Neutral), W - 50f, rowH / 2f - 20f, 40f, 40f);
                }
                if (open) UiKit.Tappable(row, () => { _app.Sfx.Tap(); _app.Run(ct => _app.Flows.MasterAsync(index, ct)); });
                UiKit.At(UiKit.MakePanel(row.transform, "Rule", UiKit.Line), 200f, rowH - 2f, W - 200f, 2f);
            }
        }

        // ================================================================ Negozio

        static readonly string[] Tabs = { "disc", "board", "fx", "tool" };
        const float ShopCell = W / 3f;

        /// <summary>Quattro schede. Pedine, tavole e cadute sono griglie senza riquadri: disegno, nome, prezzo o progresso. Tutto il resto sta nella scheda dell'oggetto.</summary>
        public void Shop(RectTransform page, string tab)
        {
            var scroll = UiKit.MakeScroll(page, 100f);
            var c = Column(scroll, 100f);
            Header(c, T("Shop"), _app.Profile);
            Gems(c);
            string[] titles = { T("Discs"), T("Board"), T("Drop"), T("Tools") };
            for (int i = 0; i < 4; i++)
            {
                string id = Tabs[i]; bool on = id == tab;
                var t = UiKit.At(UiKit.MakePanel(c, "Tab_" + id, UiKit.Bg), X + i * W / 4f, 146f, W / 4f, 96f);
                Label(t.transform, titles[i], 34, on ? UiKit.Fg : UiKit.Muted, 4f, 0f, W / 4f - 8f, 88f, TextAnchor.MiddleCenter, on);
                if (on) UiKit.At(UiKit.MakePill(t.transform, "Line", UiKit.Me), W / 8f - 28f, 86f, 56f, 6f);
                UiKit.Tappable(t, () => { _app.Sfx.Tap(); _app.Shop(id); });
            }
            float y = 300f;
            if (tab == "tool") for (int k = 0; k < Tools.Count; k++) { ToolRow(c, (ToolKind)k, y); y += 210f; }
            else
            {
                var paint = new List<KeyValuePair<Image, Func<Sprite>>>();
                y = ShopGrid(c, tab, false, y, paint);
                Label(c, T("To unlock"), 34, UiKit.Muted, X, y, W, 60f, TextAnchor.MiddleCenter);
                y = ShopGrid(c, tab, true, y + 96f, paint);
                Paint(paint);
            }
            c.sizeDelta = new Vector2(1080f, y + 60f); scroll.sizeDelta = new Vector2(0f, y + 60f);
        }

        float ShopGrid(Transform c, string kind, bool goals, float y, List<KeyValuePair<Image, Func<Sprite>>> paint)
        {
            int n = 0; float rowH = kind == "board" ? 350f : 300f;
            foreach (var item in Cosmetics.All)
                if (item.Kind == kind && item.Goal != GoalKind.None == goals) { ShopItem(c, item, X + n % 3 * ShopCell, y + n / 3 * rowH, rowH, paint); n++; }
            return y + (n + 2) / 3 * rowH + 24f;
        }

        void ShopItem(Transform c, CosmeticItem item, float x, float y, float rowH, List<KeyValuePair<Image, Func<Sprite>>> paint)
        {
            const float w = ShopCell;
            bool owned = Prog.Owns(item.Id), on = item.Id == Prog.Disc || item.Id == Prog.Board || item.Id == Prog.Fx;
            var hit = UiKit.At(UiKit.MakePanel(c, "Item_" + item.Id, UiKit.Bg, true), x, y, w, rowH - 14f);
            UiKit.Tappable(hit, () => { _app.Sfx.Tap(); _app.Run(ct => ItemAsync(item, ct)); });
            float art = ArtHeight(item.Kind);
            if (item.Kind == "disc")
                for (int i = 1; i >= 0; i--)                                                     // la tua davanti
                {
                    bool opp = i == 1;
                    var d = UiKit.At(UiKit.MakeIcon(hit.transform, UiKit.Circle, UiKit.Hex(opp ? item.Other : item.Main)), w / 2f - 116f + i * 92f, 20f, 140f, 140f);
                    Later(paint, d, Skin.Ready(item), () => Skin.Disc(item, opp));
                }
            else if (item.Kind == "board")
            {
                var back = UiKit.At(UiKit.MakePanel(hit.transform, "Holes", UiKit.Hex(item.Hole), true), w / 2f - 119f, 22f, 238f, 156f);
                var face = UiKit.At(UiKit.MakePanel(hit.transform, "Face", UiKit.Hex(item.Main), true), w / 2f - 120f, 20f, 240f, 160f);
                Later(paint, face, BoardView.FaceReady(item, 3), () => BoardView.FaceOf(item, 3, 2, 80));
            }
            else
                for (int i = 0; i < 3; i++)
                {
                    Sprite sprite; Color color; Bursts.Icon(item.Id, i, out sprite, out color);
                    float s = i == 1 ? 84f : 52f;
                    UiKit.At(UiKit.MakeIcon(hit.transform, sprite, color), w / 2f - s / 2f + (i - 1) * 78f, (i == 1 ? 72f : 112f) - s / 2f, s, s).rectTransform.localEulerAngles = new Vector3(0f, 0f, (1 - i) * 24f);
                }
            Label(hit.transform, T(item.Name), 32, on ? UiKit.Me : UiKit.Fg, 8f, art, w - 16f, 48f, TextAnchor.MiddleCenter, true);
            float ly = art + 48f;
            if (on) Label(hit.transform, T("In use"), 28, UiKit.Me, 0f, ly, w, 42f, TextAnchor.MiddleCenter);
            else if (owned) UiKit.At(UiKit.MakeIcon(hit.transform, Icons.Check, UiKit.Muted), w / 2f - 15f, ly + 6f, 30f, 30f);
            else if (item.Goal != GoalKind.None)
            {
                int value = Mathf.Min(item.Target, Cosmetics.Value(item, Prog, _app.Save.BadgeInput));
                Label(hit.transform, value + " / " + item.Target, 28, UiKit.Muted, 0f, ly, w, 42f, TextAnchor.MiddleCenter);
            }
            else Price(hit.transform, item.Cost, w / 2f, ly, Prog.Gems >= item.Cost);
        }
        static float ArtHeight(string kind) { return kind == "board" ? 194f : kind == "disc" ? 172f : 168f; }

        /// <summary>Gemma e numero, centrati su x. Spento se non basta.</summary>
        static void Price(Transform p, int cost, float x, float y, bool enough)
        {
            string s = App.Num(cost); float w = s.Length * 16f;
            UiKit.At(UiKit.MakeIcon(p, Icons.Gem, enough ? UiKit.Violet : UiKit.Neutral), x - w / 2f - 20f, y + 8f, 26f, 26f);
            Label(p, s, 28, enough ? UiKit.Fg : UiKit.Muted, x - w / 2f + 14f, y, 160f, 42f);
        }

        static void Later(List<KeyValuePair<Image, Func<Sprite>>> paint, Image img, bool ready, Func<Sprite> make)
        {
            if (ready) Finish(img, make()); else paint.Add(new KeyValuePair<Image, Func<Sprite>>(img, make));
        }
        static void Finish(Image img, Sprite s) { img.sprite = s; img.type = Image.Type.Simple; img.color = Color.white; }

        /// <summary>Disegna le immagini mancanti un po' per fotogramma, dall'alto: la pagina si apre subito. Restano in memoria per le volte dopo.</summary>
        static async void Paint(List<KeyValuePair<Image, Func<Sprite>>> list)
        {
            foreach (var p in list)
            {
                await Task.Yield();
                if (p.Key == null) return;                                                       // pagina chiusa
                Finish(p.Key, p.Value());
            }
        }

        /// <summary>La scheda di un oggetto: lo si vede in partita su una tavola vera, poi si compra, si usa o si legge come sbloccarlo.</summary>
        async Task ItemAsync(CosmeticItem item, CancellationToken ct)
        {
            bool owned = Prog.Owns(item.Id), on = item.Id == Prog.Disc || item.Id == Prog.Board || item.Id == Prog.Fx, goal = item.Goal != GoalKind.None;
            var look = Skin.Of(item.Kind == "disc" ? item.Id : Prog.Disc, item.Kind == "board" ? item.Id : Prog.Board, item.Kind == "fx" ? item.Id : Prog.Fx);
            BoardView board = null; const float k = 0.8f;
            var s = _app.NewSheet().Title(T(item.Name), UiKit.Fg).Space(BoardView.Height * k, (box, inner) =>
            {
                board = new BoardView(box);
                UiKit.At(board.Root, (inner - BoardView.Width) / 2f, (k - 1f) * BoardView.Height / 2f, BoardView.Width, BoardView.Height).localScale = new Vector3(k, k, 1f);
            });
            if (goal && !owned)
            {
                int value = Mathf.Min(item.Target, Cosmetics.Value(item, Prog, _app.Save.BadgeInput));
                s.Text(Cosmetics.GoalText(item), UiKit.Fg, 36).Row(T("Progress"), value + " / " + item.Target, UiKit.Me);
            }
            else if (!owned && Prog.Gems < item.Cost) s.Row(T("Price"), T("{0} gems", App.Num(item.Cost)), UiKit.Violet).Row(T("Still needed"), App.Num(item.Cost - Prog.Gems), UiKit.Fg);
            else if (!owned) s.Button("buy", T("Buy for {0} gems", App.Num(item.Cost)), true);
            else if (!on) s.Button("use", T("Use"), true);
            s.Button("close", T("Close"), false);
            string choice;
            using (var demo = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                Demo(board, look, demo.Token);
                try { choice = await s.ShowAsync(ct); } finally { demo.Cancel(); }
            }
            if (choice == "close" || (choice == "buy" && !Prog.Buy(item.Id))) return;
            Prog.Equip(item.Id); _app.Commit();
            float at = ScrollTop; _app.Shop(item.Kind); ScrollTop = at;
            if (choice != "buy") return;
            _app.Log("cosmetic_bought", "id", item.Id);
            _app.Sfx.Coin(); _app.Toast(T("{0}: yours, and already in use", T(item.Name)));
        }

        /// <summary>Dove si e' arrivati a scorrere: dopo un acquisto la pagina si ricostruisce ma non torna in cima.</summary>
        float ScrollTop
        {
            get { var s = _app.PageScroll; return s == null ? 0f : s.content.anchoredPosition.y; }
            set { var s = _app.PageScroll; if (s != null) s.content.anchoredPosition = new Vector2(0f, value); }
        }

        /// <summary>Anteprima viva: poche mosse che cadono, poi si ricomincia.</summary>
        static async void Demo(BoardView board, Skin look, CancellationToken ct)
        {
            int[] moves = { 3, 2, 3, 3, 4, 2, 1, 4, 2, 5 };
            try
            {
                while (true)
                {
                    var s = new State(); foreach (int c in new[] { 3, 4, 2, 0 }) s.Drop(c, s.Empties() % 2 == 0 ? Piece.Hum : Piece.Ai);
                    board.SetState(s, look);
                    foreach (int c in moves)
                    {
                        await Anim.Wait(0.55f, ct);
                        int piece = s.Empties() % 2 == 0 ? Piece.Hum : Piece.Ai, row = s.Drop(c, piece);
                        await board.DropAsync(c, row, piece, null, ct);
                    }
                    await Anim.Wait(1.4f, ct);
                }
            }
            catch (OperationCanceledException) { }
        }

        void ToolRow(Transform c, ToolKind kind, float y)
        {
            UiKit.At(UiKit.MakeIcon(c, kind == ToolKind.Undo ? Icons.Undo : Icons.UpDown, UiKit.Me), X + 10f, y + 32f, 76f, 76f);
            Label(c, Tools.Name(kind) + "  ×" + Prog.ToolCount(kind), 40, UiKit.Fg, X + 126f, y, 560f, 64f, TextAnchor.MiddleLeft, true);
            Label(c, Tools.Text(kind), 30, UiKit.Muted, X + 126f, y + 64f, 560f, 92f, TextAnchor.UpperLeft);
            var b = Btn(c, "Buy_" + kind, "", true, X + W - 220f, y + 28f, 220f, 88f, () =>
            {
                if (!Prog.BuyTool(kind)) return;
                _app.Commit(); _app.Log("tool_bought", "id", kind.ToString());
                _app.Shop("tool"); _app.Sfx.Coin();
            });
            UiKit.At(UiKit.MakeIcon(b.transform, Icons.Gem, UiKit.OnFill), 62f, 29f, 30f, 30f);
            Label(b.transform, Tools.Cost(kind).ToString(), 34, UiKit.OnFill, 106f, 0f, 100f, 86f, TextAnchor.MiddleLeft, true);
            b.interactable = Prog.Gems >= Tools.Cost(kind);
            Rule(c, y + 178f);
        }

        // ================================================================ Regole

        public void Rules(RectTransform page)
        {
            var scroll = UiKit.MakeScroll(page, 100f);
            var c = Column(scroll, 100f);
            Header(c, T("Rules"), _app.Settings);
            float y = 140f;
            Action<string> head = t => { Label(c, t, 42, UiKit.Fg, X, y, W, 60f, TextAnchor.MiddleLeft, true); y += 68f; };
            Action<string> text = t =>
            {
                float h = UiKit.EstimateLines(t, 33, W) * 33f * UiKit.LineHeight;
                UiKit.Paragraph(Label(c, t, 33, UiKit.Muted, X, y, W, h, TextAnchor.UpperLeft)); y += h + 20f;
            };
            text(T("Four in a row wins. Your clock runs only on your turn."));
            head(T("Move grades"));
            string[] notes = { T("very rare: right, but hard to see"), T("the strongest move"), T("the result does not change"), T("from win to draw, or from draw to loss"), T("you were winning, now you are losing") };
            for (int i = 0; i < 5; i++)
            {
                var cls = (MoveClass)i;
                UiKit.At(RatingUi.Chip(c, cls, false), X, y, 52f, 52f);
                Label(c, RatingUi.Name(cls), 33, RatingUi.ColorOf(cls), X + 70f, y, 230f, 52f, TextAnchor.MiddleLeft, true);
                Label(c, notes[i], 29, UiKit.Muted, X + 300f, y, 680f, 52f);
                y += 64f;
            }
            y += 8f;
            text(T("Hollow stamp: estimated grade."));
            text(T("After a game or a puzzle, Review shows the exact grade of every move, why, and how it could have gone."));
            text(T("Under the board, how each column ends: +4 wins in 4 moves, = draws, −3 loses in 3."));
            head(T("Chain"));
            text(T("Best and Brilliant moves in a row: +10% points each, up to double. A mistake breaks it."));
            head("dropLoop");
            text(T("You start with 1 minute; every move gives back 10 seconds."));
            text(T("Win to level up. If you lose, or run out of time, you start again from level 1 with 0 points. A draw replays the level. The leaderboard keeps your highest level and highest score."));
            head(T("Events, from level 2"));
            text(T("They come at random, announced 4 moves ahead.\nGravity: the board flips.\nIntruder: a neutral disc drops in.\nTurbo: the clock runs twice as fast for 6 moves."));
            head(T("Tools"));
            text(T("For dropLoop, one of each per game. You get them with gems, in the shop.\nUndo: takes back your last move.\nGravity: the board flips after your move and the reply."));
            head(T("Masters"));
            text(T("Twelve great minds, each making fewer mistakes than the one before. You always start; no clock, no events. Beat one to open the next and earn gems. At the end waits the Unknown Master, who never errs."));
            head(T("Play with a friend"));
            text(T("Online, with a code. Same clock as dropLoop; you choose Gravity, Intruder and how many games. Whoever leaves, or stays offline for 30 seconds, loses the challenge. No gems or records at stake."));
            head(T("Redemption"));
            text(T("Your mistakes come back as puzzles. Every 3 solved earns 5 gems, every 4 a shield."));
            head(T("Today"));
            text(T("A puzzle fails only if you lose. Three stars with the best moves, two for a slower win, one if you slip but save the draw."));
            text(T("One puzzle a day, the same for everyone. A shield saves your streak if you miss a day."));
            var size = new Vector2(0f, y + 40f);
            scroll.sizeDelta = size; c.sizeDelta = new Vector2(1080f, size.y);
        }
    }
}
