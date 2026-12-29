using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Core;
using Catena4.Notifications;

namespace Catena4.Game
{
    /// <summary>Navigazione e servizi condivisi: salvataggi, backend, suoni, corsie di calcolo, schede e avvisi.</summary>
    public sealed class App
    {
        public readonly SaveStore Save;
        public readonly IBackend Backend;
        public readonly PuzzleEntry[] Puzzles;
        public readonly Sfx Sfx;
        public readonly Lane AiLane = new Lane(), RateLane = new Lane();   // mai condivise tra IA e voti
        public readonly MatchScreen Match;
        public readonly Flows Flows;

        readonly RectTransform _screens, _overlay;
        readonly Pages _pages;
        readonly Queue<string> _toasts = new Queue<string>();
        CancellationTokenSource _flow = new CancellationTokenSource();
        GameObject _page;
        Action _back;
        bool _toasting, _disposed;

        public PlayerProgress Prog { get { return Save.Data.prog; } }
        public int Today { get { return Daily.DayNumber(DateTime.Now); } }

        public App(GameObject host, RectTransform root, SaveStore save, IBackend backend, PuzzleEntry[] puzzles)
        {
            Save = save; Backend = backend; Puzzles = puzzles;
            Sfx = new Sfx(host, () => !Save.Data.soundOff, () => !Save.Data.hapticsOff);
            _screens = UiKit.NewRect("Screens", root); UiKit.Place(_screens, 0, 0, 1, 1);
            _overlay = UiKit.NewRect("Overlay", root); UiKit.Place(_overlay, 0, 0, 1, 1);
            Match = new MatchScreen(this, _screens);
            _pages = new Pages(this);
            Flows = new Flows(this);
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

        RectTransform NewPage(Action back)
        {
            _flow.Cancel(); Clear(_overlay);
            if (_page != null) UnityEngine.Object.Destroy(_page);
            Match.Root.gameObject.SetActive(false);
            var rt = UiKit.NewRect("Page", _screens); UiKit.Place(rt, 0, 0, 1, 1);
            _page = rt.gameObject; _back = back;
            return rt;
        }

        public void Home() { BeginDay(); _pages.Home(NewPage(null)); }
        public void PuzzleList(int tier) { _pages.PuzzleList(NewPage(Home), tier); }
        public void Riscatti() { _pages.Riscatti(NewPage(Home)); }
        public void Shop() { _pages.Shop(NewPage(Home)); }
        public void Rules() { _pages.Rules(NewPage(Home)); }

        public void ShowMatch(Action exit)
        {
            if (_page != null) UnityEngine.Object.Destroy(_page);
            _page = null; _back = Match.OnBack; Match.ExitRequested = exit;
            Match.Root.gameObject.SetActive(true);
        }

        /// <summary>Tasto Indietro di Android.</summary>
        public void Back() { if (_back != null) _back(); }

        /// <summary>All'avvio e al rientro in primo piano: nuovo giorno, promemoria aggiornati.</summary>
        public void Resume()
        {
            BeginDay();
            if (_page != null && _back == null) _pages.Home(NewPage(null));
        }

        void BeginDay() { Prog.BeginDay(Today); Commit(); }

        /// <summary>Salva e riallinea i promemoria allo stato attuale.</summary>
        public void Commit()
        {
            Save.Save();
            var d = Save.Data;
            Reminders.Reschedule(d.reminders, d.reminderHour, Prog.DailyDone(Today), d.riscatti.Count);
        }

        // ---- servizi per le schermate ----

        public Sheet NewSheet() { return new Sheet(_overlay, Sfx); }

        public void MakeBack(Transform parent, UnityEngine.Events.UnityAction onClick)
        {
            var card = UiKit.At(UiKit.Card(parent, "Back", UiKit.Panel, UiKit.Line), 50f, 24f, 92f, 88f);
            UiKit.Place(UiKit.MakeIcon(card.transform, Icons.Back, UiKit.Fg).rectTransform, 0.25f, 0.25f, 0.75f, 0.75f);
            UiKit.Tappable(card, () => { Sfx.Tap(); onClick(); });
        }

        public void Log(string name, params object[] pairs)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) d[(string)pairs[i]] = pairs[i + 1];
            Backend.LogEvent(name, d);
        }

        public async void SubmitScore(int score, int levels)
        {
            try { await Backend.SubmitScoreAsync(score, levels); }
            catch (Exception e) { Debug.LogWarning("Classifica: " + e.Message); }
        }

        public void Share(string text)
        {
            Log("share_tapped");
            if (!Native.Share(text)) Toast("Testo copiato negli appunti");
        }

        public async void Toast(string text)
        {
            _toasts.Enqueue(text);
            if (_toasting) return;
            _toasting = true;
            while (_toasts.Count > 0 && _overlay != null)
            {
                string msg = _toasts.Dequeue();
                var p = UiKit.Card(_overlay.parent, "Toast", UiKit.Hex(0x1C2538), UiKit.Bonus);
                var rt = p.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.sizeDelta = new Vector2(900f, 104f);
                var t = UiKit.MakeLabel(rt, "Text", msg, 34, UiKit.Fg, TextAnchor.MiddleCenter, FontStyle.Bold);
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

        /// <summary>Festa per un record: stelline che cadono dietro la scheda.</summary>
        public async void Confetti()
        {
            var layer = UiKit.NewRect("Confetti", _overlay); UiKit.Place(layer, 0, 0, 1, 1);
            var rnd = new System.Random(); var bits = new RectTransform[36]; var from = new Vector2[36]; var speed = new float[36];
            var colors = new[] { UiKit.Me, UiKit.Opp, UiKit.Bonus, UiKit.Cyan };
            for (int i = 0; i < bits.Length; i++)
            {
                var img = UiKit.MakeIcon(layer, i % 3 == 0 ? Icons.Star : Icons.Sparkle, colors[i % 4]);
                bits[i] = img.rectTransform; float s = 30f + (float)rnd.NextDouble() * 40f;
                bits[i].anchorMin = bits[i].anchorMax = new Vector2((float)rnd.NextDouble(), 1f); bits[i].sizeDelta = new Vector2(s, s);
                from[i] = new Vector2(0f, 60f + (float)rnd.NextDouble() * 500f); speed[i] = 700f + (float)rnd.NextDouble() * 600f;
            }
            for (float t = 0f; t < 3.4f; t += Anim.Dt)
            {
                if (layer == null) return;
                for (int i = 0; i < bits.Length; i++)
                    bits[i].anchoredPosition = from[i] + new Vector2(Mathf.Sin(t * 3f + i) * 40f, -speed[i] * t);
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

        static readonly System.Globalization.NumberFormatInfo Thousands = new System.Globalization.NumberFormatInfo { NumberGroupSeparator = "." };
        public static string Num(int n) { return n.ToString("#,0", Thousands); }
        public static string Plural(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }
    }
}
