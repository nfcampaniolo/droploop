using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>Le schermate fuori dalla partita. Ogni apertura le ricostruisce dai dati salvati: niente stato da tenere allineato.</summary>
    public sealed class Pages
    {
        const float W = 980f, X = 50f;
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
            var b = UiKit.MakeButton(p, name, text, primary ? UiKit.Me : UiKit.Line, primary ? UiKit.Ink : UiKit.Fg, () => { _app.Sfx.Tap(); onClick(); }, out t);
            t.resizeTextMaxSize = t.fontSize = h < 90f ? 32 : 44;
            return UiKit.At(b, x, y, w, h);
        }

        Image TapCard(Transform p, string name, float y, float h, Action onClick, float x = X, float w = W)
        {
            var c = UiKit.At(UiKit.Card(p, name, UiKit.Panel, UiKit.Line), x, y, w, h);
            UiKit.Tappable(c, () => { _app.Sfx.Tap(); onClick(); });
            return c;
        }

        static void Badge(Transform p, Sprite icon, Color color, string text, float x, float y, float w)
        {
            var pill = UiKit.At(UiKit.MakePill(p, "Badge", UiKit.Alpha(color, 0.16f)), x, y, w, 60f);
            UiKit.At(UiKit.MakeIcon(pill.transform, icon, color), 16f, 11f, 38f, 38f);
            Label(pill.transform, text, 30, color, 62f, 0f, w - 74f, 60f, TextAnchor.MiddleLeft, true);
        }

        static void Bar(Transform p, float x, float y, float w, float fraction, Color color)
        {
            UiKit.At(UiKit.MakePill(p, "Track", UiKit.Line), x, y, w, 14f);
            if (fraction > 0f) UiKit.At(UiKit.MakePill(p, "Fill", color), x, y, Mathf.Max(14f, w * Mathf.Clamp01(fraction)), 14f);
        }

        void Header(Transform c, string title)
        {
            _app.MakeBack(c, _app.Home);
            Label(c, title, 48, UiKit.Fg, 166f, 24f, 560f, 88f, TextAnchor.MiddleLeft, true);
        }

        // ================================================================ Home

        public void Home(RectTransform page)
        {
            const float height = 1890f;
            var c = Column(UiKit.MakeScroll(page, height), height);
            int today = _app.Today; var save = _app.Save; var data = save.Data;

            Label(c, "Catena <color=#3EE6B4>4</color>", 80, UiKit.Fg, X, 24f, 520f, 100f, TextAnchor.MiddleLeft, true);
            Badge(c, Icons.Gem, UiKit.Cyan, App.Num(Prog.Gems), 700f, 44f, 210f);
            var gear = UiKit.At(UiKit.Card(c, "Settings", UiKit.Panel, UiKit.Line), 938f, 30f, 92f, 88f);
            UiKit.Place(UiKit.MakeIcon(gear.transform, Icons.Gear, UiKit.Muted).rectTransform, 0.22f, 0.22f, 0.78f, 0.78f);
            UiKit.Tappable(gear, () => { _app.Sfx.Tap(); _app.Run(SettingsAsync); });

            float y = 150f;
            y += DailyCard(c, y, today) + 24f;
            y += Missions(c, y) + 24f;

            var run = save.LoadRun();
            var inf = TapCard(c, "Infinity", y, 176f, () => _app.Run(_app.Flows.InfinityEntryAsync));
            inf.color = UiKit.Hex(0x1F2350);
            Label(inf.transform, "Infinity", 50, UiKit.Fg, 36f, 24f, 560f, 64f, TextAnchor.MiddleLeft, true);
            Label(inf.transform, run != null ? "Riprendi: livello " + run.Level + " · " + App.Plural(run.Lives, "vita", "vite") + " · " + App.Num(run.Score) + " punti"
                                             : "Partite sempre più dure, una dopo l'altra", 32, run != null ? UiKit.Bonus : UiKit.Muted, 36f, 94f, 900f, 50f);
            y += 200f;

            int solved = 0; foreach (int s in data.puzzleStars) if (s > 0) solved++;
            var puz = TapCard(c, "Puzzles", y, 160f, () => _app.PuzzleList(0));
            Label(puz.transform, "Problemi", 44, UiKit.Fg, 36f, 20f, 440f, 60f, TextAnchor.MiddleLeft, true);
            Label(puz.transform, solved + " / " + _app.Puzzles.Length + " risolti", 32, UiKit.Muted, 36f, 86f, 440f, 46f);
            Label(puz.transform, Prog.Rating.ToString(), 52, UiKit.Me, 560f, 18f, 384f, 64f, TextAnchor.MiddleRight, true);
            Label(puz.transform, PuzzleRating.Rank(Prog.Rating), 32, UiKit.Muted, 560f, 86f, 384f, 46f, TextAnchor.MiddleRight);
            y += 184f;

            var ris = TapCard(c, "Riscatti", y, 160f, _app.Riscatti);
            Label(ris.transform, "Riscatto", 44, UiKit.Fg, 36f, 20f, 440f, 60f, TextAnchor.MiddleLeft, true);
            Label(ris.transform, data.riscatti.Count > 0 ? "I tuoi errori, trasformati in problemi" : "Gli errori delle partite arrivano qui", 32, UiKit.Muted, 36f, 86f, 700f, 46f);
            if (data.riscatti.Count > 0)
            {
                var n = UiKit.At(UiKit.MakePill(ris.transform, "Count", UiKit.Bonus), 836f, 44f, 108f, 72f);
                Label(n.transform, data.riscatti.Count.ToString(), 40, UiKit.Ink, 0f, 0f, 108f, 72f, TextAnchor.MiddleCenter, true);
            }
            y += 184f;

            Btn(c, "Shop", "Negozio", false, X, y, 478f, 104f, _app.Shop);
            Btn(c, "Rules", "Regole", false, X + 502f, y, 478f, 104f, _app.Rules);
            y += 128f;

            string[] names = { "Record", "Livelli superati", "Vite di riserva" };
            string[] values = { App.Num(save.Best), save.BestLevels.ToString(), data.reserve + " / " + Backend.SaveStore.MaxReserve };
            for (int i = 0; i < 3; i++)
            {
                var s = UiKit.At(UiKit.Card(c, "Stat", UiKit.Panel, UiKit.Line), X + i * 332f, y, 316f, 116f);
                Label(s.transform, names[i], 26, UiKit.Muted, 24f, 12f, 268f, 36f);
                Label(s.transform, values[i], 42, UiKit.Fg, 24f, 50f, 268f, 54f, TextAnchor.MiddleLeft, true);
            }
        }

        float DailyCard(Transform c, float y, int today)
        {
            bool done = Prog.DailyDone(today);
            int alive = Prog.Streak.AliveCount(today);
            float h = done ? 250f : 350f;
            var card = UiKit.At(UiKit.Card(c, "Daily", UiKit.Hex(done ? 0x171935 : 0x17352F), done ? UiKit.Line : UiKit.Hex(0x2A5A4D)), X, y, W, h);
            Label(card.transform, "Problema del giorno", 46, UiKit.Fg, 36f, 24f, 600f, 62f, TextAnchor.MiddleLeft, true);
            var p = _app.Puzzles[_app.Flows.DailyIndex];

            Badge(card.transform, Icons.Flame, alive > 0 ? UiKit.Bonus : UiKit.Muted, alive.ToString(), 660f, 26f, 136f);
            Badge(card.transform, Icons.Shield, Prog.Streak.Shields > 0 ? UiKit.Cyan : UiKit.Muted, Prog.Streak.Shields + "/" + DailyStreak.MaxShields, 808f, 26f, 140f);

            if (done)
            {
                for (int i = 0; i < 3; i++)
                    UiKit.At(UiKit.MakeIcon(card.transform, Icons.Star, i < Prog.DailyStars ? UiKit.Bonus : UiKit.Line), 36f + i * 62f, 116f, 54f, 54f);
                Label(card.transform, "Fatto. Domani ce n'è uno nuovo", 32, UiKit.Muted, 36f, 182f, 560f, 46f);
                if (_app.Save.Data.dailyShareDay == today)
                    Btn(card.transform, "Share", "Condividi", false, 640f, 130f, 304f, 88f, () => _app.Share(_app.Save.Data.dailyShare));
                return h;
            }
            Label(card.transform, Flows.GoalOf(p) + " · livello " + p.t, 34, UiKit.Muted, 36f, 92f, 560f, 48f);
            bool shieldNeeded = alive > 0 && Prog.Streak.LastDay < today - 1;
            if (alive > 0)
                Label(card.transform, shieldNeeded ? "Risolvilo oggi: uno scudo tiene viva la serie" : "Risolvilo oggi per arrivare a " + (alive + 1) + " giorni di fila",
                      32, UiKit.Bonus, 36f, 144f, 908f, 46f, TextAnchor.MiddleLeft, true);
            Btn(card.transform, "PlayDaily", "Gioca il problema di oggi", true, 36f, 204f, 908f, 118f, () => _app.Run(_app.Flows.DailyAsync));
            return h;
        }

        float Missions(Transform c, float y)
        {
            const float h = 366f;
            var m = Prog.Missions;
            var card = UiKit.At(UiKit.Card(c, "Missions", UiKit.Panel, UiKit.Line), X, y, W, h);
            Label(card.transform, "Missioni di oggi", 38, UiKit.Fg, 36f, 18f, 560f, 56f, TextAnchor.MiddleLeft, true);
            int ready = 0;
            for (int i = 0; i < 3; i++)
            {
                var kind = (MissionKind)m.Kinds[i]; int target = MissionBoard.TargetOf(kind);
                bool done = m.IsDone(i); float ry = 92f + i * 88f;
                if (done && !m.Claimed[i]) ready++;
                var color = m.Claimed[i] ? UiKit.Muted : done ? UiKit.Me : UiKit.Fg;
                Label(card.transform, MissionBoard.Text(kind).Replace("Gravita'", "Gravità"), 31, color, 36f, ry, 760f, 46f);
                if (m.Claimed[i]) UiKit.At(UiKit.MakeIcon(card.transform, Icons.Check, UiKit.Me), 896f, ry, 48f, 48f);
                else Label(card.transform, m.Progress[i] + " / " + target, 31, color, 800f, ry, 144f, 46f, TextAnchor.MiddleRight, true);
                Bar(card.transform, 36f, ry + 52f, 908f, m.Progress[i] / (float)target, m.Claimed[i] ? UiKit.Muted : UiKit.Me);
            }
            if (ready > 0)
                Btn(card.transform, "Claim", "Ritira +" + ready * Rewards.MissionGems, true, 644f, 12f, 300f, 70f, () =>
                {
                    int gems = Prog.ClaimMissions();
                    _app.Log("mission_claimed", "gems", gems);
                    _app.Commit(); _app.Home();
                    _app.Sfx.Coin(); _app.Toast("+" + gems + " gemme");
                });
            else Label(card.transform, "+" + Rewards.MissionGems + " gemme l'una", 28, UiKit.Muted, 600f, 18f, 344f, 56f, TextAnchor.MiddleRight);
            return h;
        }

        // ================================================================ impostazioni

        async Task SettingsAsync(CancellationToken ct)
        {
            var d = _app.Save.Data;
            while (true)
            {
                var s = _app.NewSheet().Title("Impostazioni", UiKit.Fg)
                    .Button("sound", "Suoni: " + (d.soundOff ? "spenti" : "accesi"), false)
                    .Button("haptics", "Vibrazione: " + (d.hapticsOff ? "spenta" : "accesa"), false)
                    .Button("reminders", "Promemoria: " + (d.reminders ? "attivo" : "spento"), false);
                if (d.reminders) s.Button("hour", "Ora del promemoria: " + d.reminderHour + ":00", false);
                s.Text(_app.AiLane.MaxMs > 0.0 ? "Mossa dell'avversario: ultima " + (int)_app.AiLane.LastMs + " ms, massima " + (int)_app.AiLane.MaxMs + " ms"
                                               : "I tempi dell'avversario compaiono qui dopo una partita.", UiKit.Muted, 28);
                string r = await s.Button("close", "Chiudi", true).ShowAsync(ct);
                if (r == "close") { _app.Commit(); return; }
                if (r == "sound") d.soundOff = !d.soundOff;
                if (r == "haptics") d.hapticsOff = !d.hapticsOff;
                if (r == "hour") d.reminderHour = d.reminderHour >= 22 ? 8 : d.reminderHour + 1;
                if (r == "reminders")
                {
                    d.reminders = !d.reminders; d.remindersAsked = true;
                    if (d.reminders) Notifications.Reminders.RequestPermission();
                }
                _app.Commit();
            }
        }

        // ================================================================ Problemi

        public void PuzzleList(RectTransform page, int tier)
        {
            var puzzles = _app.Puzzles; var stars = _app.Save.Data.puzzleStars;
            int next = PuzzleRating.Suggest(puzzles, stars, Prog.Rating);
            if (tier < 1) tier = next >= 0 ? puzzles[next].t : 1;
            const float height = 1880f;
            var c = Column(UiKit.MakeScroll(page, height), height);
            Header(c, "Problemi");
            Label(c, Prog.Rating.ToString(), 48, UiKit.Me, 740f, 18f, 290f, 58f, TextAnchor.MiddleRight, true);
            Label(c, PuzzleRating.Rank(Prog.Rating), 30, UiKit.Muted, 740f, 74f, 290f, 42f, TextAnchor.MiddleRight);

            var count = new int[11]; var done = new int[11]; int all = 0;
            for (int i = 0; i < puzzles.Length; i++) { count[puzzles[i].t]++; if (stars[i] > 0) { done[puzzles[i].t]++; all++; } }
            Label(c, all + " / " + puzzles.Length + " risolti", 32, UiKit.Muted, X, 136f, W, 44f);
            Bar(c, X, 190f, W, all / (float)puzzles.Length, UiKit.Me);
            if (next >= 0)
                Btn(c, "Next", "Prossimo: problema " + (next + 1) + " · livello " + puzzles[next].t, true, X, 230f, W, 116f, () => _app.Run(ct => _app.Flows.PuzzleAsync(next, -1, ct)));

            for (int t = 1; t <= 10; t++)
            {
                int tt = t; float x = X + (t - 1) % 5 * 199f, y = 378f + (t - 1) / 5 * 126f;
                var tab = UiKit.At(UiKit.Card(c, "Tier" + t, UiKit.Panel, t == tier ? UiKit.Me : UiKit.Line), x, y, 184f, 112f);
                Label(tab.transform, "Livello " + t, 30, t == tier ? UiKit.Me : UiKit.Fg, 8f, 12f, 168f, 46f, TextAnchor.MiddleCenter, true);
                Label(tab.transform, done[t] + "/" + count[t], 26, UiKit.Muted, 8f, 60f, 168f, 38f, TextAnchor.MiddleCenter);
                UiKit.Tappable(tab, () => { _app.Sfx.Tap(); _app.PuzzleList(tt); });
            }

            int k = 0; const float cell = 98f, top = 656f;
            for (int i = 0; i < puzzles.Length; i++)
            {
                if (puzzles[i].t != tier) continue;
                int index = i, s = stars[i];
                var b = UiKit.At(UiKit.MakePanel(c, "P" + i, s == 0 ? UiKit.Panel : s == 3 ? UiKit.Hex(0x26654F) : UiKit.Hex(0x1D4A3D), true), X + k % 10 * cell + 4f, top + k / 10 * 114f, 90f, 104f);
                Label(b.transform, (i + 1).ToString(), 30, s == 0 ? UiKit.Muted : UiKit.Fg, 2f, 12f, 86f, 48f, TextAnchor.MiddleCenter, s > 0);
                for (int j = 0; j < s; j++) UiKit.At(UiKit.MakeIcon(b.transform, Icons.Star, UiKit.Bonus), 45f - s * 12f + j * 24f, 66f, 24f, 24f);
                UiKit.Tappable(b, () => { _app.Sfx.Tap(); _app.Run(ct => _app.Flows.PuzzleAsync(index, -1, ct)); });
                k++;
            }
        }

        // ================================================================ Riscatti

        public void Riscatti(RectTransform page)
        {
            var c = Column(page, 1000f); var d = _app.Save.Data;
            Header(c, "Riscatto");
            string text = "Le posizioni in cui hai sbagliato tornano qui. Trova la mossa giusta in 20 secondi: se ci riesci, l'errore esce dall'elenco.";
            Label(c, text, 34, UiKit.Muted, X, 150f, W, 140f, TextAnchor.UpperLeft);
            string[] names = { "Da fare", "Riscattati", "Vite di riserva" };
            string[] values = { d.riscatti.Count.ToString(), d.risDone.ToString(), d.reserve + " / " + Backend.SaveStore.MaxReserve };
            for (int i = 0; i < 3; i++)
            {
                var s = UiKit.At(UiKit.Card(c, "Stat", UiKit.Panel, UiKit.Line), X + i * 332f, 310f, 316f, 130f);
                Label(s.transform, names[i], 28, UiKit.Muted, 24f, 14f, 268f, 40f);
                Label(s.transform, values[i], 48, UiKit.Fg, 24f, 56f, 268f, 62f, TextAnchor.MiddleLeft, true);
            }
            Label(c, "Ogni 3 Riscatti riusciti: una vita di riserva per Infinity.\nOgni " + Rewards.RiscattiPerShield + ": uno scudo per la serie giornaliera (massimo " + DailyStreak.MaxShields + ").",
                  32, UiKit.Muted, X, 470f, W, 110f, TextAnchor.UpperLeft);
            if (d.riscatti.Count > 0) Btn(c, "Start", "Inizia", true, X, 610f, W, 124f, () => _app.Run(_app.Flows.RiscattiAsync));
            else Label(c, "Nessun errore da riscattare. Gioca a Infinity o ai Problemi: quelli nuovi compaiono qui.", 36, UiKit.Fg, X, 610f, W, 110f, TextAnchor.UpperLeft);
        }

        // ================================================================ Negozio

        public void Shop(RectTransform page)
        {
            const float height = 1880f;
            var c = Column(UiKit.MakeScroll(page, height), height);
            Header(c, "Negozio");
            Badge(c, Icons.Gem, UiKit.Cyan, App.Num(Prog.Gems), 820f, 38f, 210f);
            Label(c, "Le gemme si guadagnano giocando: problema del giorno, missioni, livelli.", 32, UiKit.Muted, X, 126f, W, 50f);
            string[] kinds = { "disc", "board", "fx" }; string[] titles = { "Pedine", "Tavola", "Caduta" };
            float y = 196f;
            for (int k = 0; k < 3; k++)
            {
                Label(c, titles[k], 38, UiKit.Fg, X, y, W, 56f, TextAnchor.MiddleLeft, true);
                y += 66f;
                foreach (var item in Cosmetics.All)
                {
                    if (item.Kind != kinds[k]) continue;
                    ShopRow(c, item, y);
                    y += 130f;
                }
                y += 24f;
            }
        }

        void ShopRow(Transform c, CosmeticItem item, float y)
        {
            bool owned = Prog.Owns(item.Id), on = item.Id == Prog.Disc || item.Id == Prog.Board || item.Id == Prog.Fx, ready = Skin.Available(item.Id);
            var row = UiKit.At(UiKit.Card(c, item.Id, UiKit.Panel, on ? UiKit.Me : UiKit.Line), X, y, W, 116f);
            // anteprima: l'oggetto applicato all'aspetto attuale
            var look = Skin.From(new PlayerProgress { Disc = item.Kind == "disc" ? item.Id : Prog.Disc, Board = item.Kind == "board" ? item.Id : Prog.Board, Fx = item.Id });
            if (item.Kind == "board") UiKit.At(UiKit.MakePanel(row.transform, "Swatch", ready ? look.BoardTop : UiKit.Line, true), 28f, 20f, 122f, 76f);
            else
                for (int i = 0; i < 2; i++)
                {
                    var d = UiKit.At(UiKit.MakeIcon(row.transform, look.Disc, ready ? (i == 0 ? look.Me : look.Opp) : UiKit.Line), 24f + i * 62f, 24f, 68f, 68f);
                    if (item.Kind == "fx") { d.sprite = look.Sparks ? Icons.Sparkle : UiKit.Circle; }
                }
            Label(row.transform, item.Name, 38, ready ? UiKit.Fg : UiKit.Muted, 180f, 0f, 420f, 116f, TextAnchor.MiddleLeft, true);
            if (on) Label(row.transform, "In uso", 34, UiKit.Me, 660f, 0f, 290f, 116f, TextAnchor.MiddleRight, true);
            else if (owned) Btn(row.transform, "Equip", "Usa", false, 700f, 18f, 250f, 80f, () => { Prog.Equip(item.Id); _app.Commit(); _app.Shop(); });
            else if (!ready) Label(row.transform, "In arrivo", 32, UiKit.Muted, 660f, 0f, 290f, 116f, TextAnchor.MiddleRight);
            else
            {
                var b = Btn(row.transform, "Buy", item.Cost + " gemme", true, 700f, 18f, 250f, 80f, () =>
                {
                    if (!Prog.Buy(item.Id)) return;
                    Prog.Equip(item.Id); _app.Commit();
                    _app.Log("cosmetic_bought", "id", item.Id);
                    _app.Shop(); _app.Sfx.Coin(); _app.Toast(item.Name + ": tuo, e già in uso");
                });
                b.interactable = Prog.Gems >= item.Cost;
            }
        }

        // ================================================================ Regole

        public void Rules(RectTransform page)
        {
            var scroll = UiKit.MakeScroll(page, 100f);
            var c = Column(scroll, 100f);
            Header(c, "Regole");
            float y = 140f;
            Action<string> head = t => { Label(c, t, 42, UiKit.Fg, X, y, W, 60f, TextAnchor.MiddleLeft, true); y += 68f; };
            Action<string> text = t =>
            {
                float h = UiKit.EstimateLines(t, 33, W) * 42f;
                Label(c, t, 33, UiKit.Muted, X, y, W, h, TextAnchor.UpperLeft); y += h + 20f;
            };
            text("Metti in fila quattro pedine prima dell'avversario. Hai un orologio per tutta la partita: scorre solo nel tuo turno e recupera qualche secondo a ogni mossa.");
            head("Il voto alle mosse");
            string[] notes = { "l'unica mossa che tiene il risultato, e non è ovvia", "la mossa ottima", "stesso risultato, ma meno precisa", "il risultato peggiora di un gradino", "butti via la partita" };
            for (int i = 0; i < 5; i++)
            {
                var cls = (MoveClass)i;
                UiKit.At(RatingUi.Chip(c, cls, false), X, y, 52f, 52f);
                Label(c, RatingUi.Name(cls), 33, RatingUi.ColorOf(cls), X + 70f, y, 230f, 52f, TextAnchor.MiddleLeft, true);
                Label(c, notes[i], 29, UiKit.Muted, X + 300f, y, 680f, 52f);
                y += 64f;
            }
            y += 8f;
            text("Il segno «~ stima» indica un voto calcolato per approssimazione: capita in apertura e quando sta per arrivare un evento.");
            head("Catena");
            text("Le mosse Migliori e Brillanti di fila formano una catena: ogni anello vale +10% sui punti della mossa, fino al doppio. Una Buona la mantiene, un errore la spezza.");
            head("Infinity");
            text("Partite una dopo l'altra, da tavola vuota, contro avversari sempre più forti. Se vinci passi di livello, se pareggi rigiochi, se perdi o scade il tempo perdi una vita. Ne hai 3, più fino a 2 di riserva; ogni 5 livelli ne guadagni una.");
            head("Eventi, dal livello 2");
            text("Sono annunciati 4 mosse prima: 2 tue e 2 dell'avversario.\nGravità: la tavola si ribalta. Se nascono linee per entrambi è patta.\nIntruso: cade una pedina neutra nella colonna evidenziata.\nTurbo: l'orologio corre il doppio per 6 mosse.");
            head("Le tue mosse speciali");
            text("Una Gravità e un Intruso a partita. Tocca il pulsante, poi la colonna. La tua Gravità scatta dopo la risposta avversaria, il tuo Intruso cade subito in una colonna a caso.");
            head("Problemi e Riscatto");
            text("Nei Problemi una sola mossa conserva il risultato. Risolverli fa salire il rating.\nI tuoi errori con voto esatto diventano Riscatti: ogni 3 risolti una vita di riserva, ogni 4 uno scudo.");
            head("Problema del giorno");
            text("È lo stesso per tutti e diventa più difficile da lunedì a domenica. Risolverlo ogni giorno allunga la serie; uno scudo la salva se salti un giorno.");
            var size = new Vector2(0f, y + 40f);
            scroll.sizeDelta = size; c.sizeDelta = new Vector2(1080f, size.y);
        }
    }
}
