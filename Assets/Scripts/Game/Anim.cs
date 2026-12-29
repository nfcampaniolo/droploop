using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Catena4.Game
{
    /// <summary>Animazioni con async/await sul thread principale (Task.Yield riprende al fotogramma dopo).</summary>
    public static class Anim
    {
        /// <summary>Tempo del fotogramma, limitato: al rientro dal background l'orologio non salta.</summary>
        public static float Dt { get { return Mathf.Min(Time.unscaledDeltaTime, 0.25f); } }

        public static async Task Frame(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Yield();
            ct.ThrowIfCancellationRequested();
        }

        public static async Task Wait(float seconds, CancellationToken ct)
        {
            for (float t = 0f; t < seconds; t += Dt) await Frame(ct);
        }

        /// <summary>Chiama step(0..1) a ogni fotogramma; l'ultima chiamata e' sempre 1.</summary>
        public static async Task Run(float seconds, Action<float> step, CancellationToken ct)
        {
            for (float t = 0f; t < seconds; t += Dt) { step(t / seconds); await Frame(ct); }
            step(1f);
        }

        public static float Smooth(float k) { return k * k * (3f - 2f * k); }

        /// <summary>Parte decisa e si posa piano.</summary>
        public static float EaseOut(float k) { k = 1f - k; return 1f - k * k * k; }

        /// <summary>Comparsa di pagine e schede: dissolvenza e un piccolo passo verso l'alto. Non va attesa.</summary>
        public static async void Appear(RectTransform fade, RectTransform slide, float rise, float seconds)
        {
            var group = fade.gameObject.AddComponent<CanvasGroup>();
            Vector2 home = slide.anchoredPosition;
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (group == null || slide == null) return;
                float k = EaseOut(e / seconds);
                group.alpha = k; slide.anchoredPosition = home + new Vector2(0f, -rise * (1f - k));
                await Task.Yield();
            }
            if (group == null || slide == null) return;
            group.alpha = 1f; slide.anchoredPosition = home;
        }

        /// <summary>Il gesto del timbro: arriva grande e si ferma di colpo sulla carta.</summary>
        public static async void Stamp(Transform t, float seconds)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (t == null) return;
                float s = Mathf.Lerp(1.7f, 1f, EaseOut(e / seconds));
                t.localScale = new Vector3(s, s, 1f);
                await Task.Yield();
            }
            if (t != null) t.localScale = Vector3.one;
        }

        /// <summary>Attende un calcolo su un thread di lavoro; se il flusso viene annullato, il risultato si scarta.</summary>
        public static async Task<T> Await<T>(Task<T> task, CancellationToken ct)
        {
            while (!task.IsCompleted) await Frame(ct);
            return await task;
        }

        /// <summary>Piccolo rimbalzo di scala. Non va atteso: se l'oggetto sparisce, smette da solo.</summary>
        public static async void Pop(Transform t, float peak, float seconds)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (t == null) return;
                float s = 1f + (peak - 1f) * Mathf.Sin(e / seconds * Mathf.PI);
                t.localScale = new Vector3(s, s, 1f);
                await Task.Yield();
            }
            if (t != null) t.localScale = Vector3.one;
        }

        public static async void Count(UnityEngine.UI.Text label, int from, int to, float seconds, Func<int, string> format)
        {
            for (float e = 0f; e < seconds; e += Dt)
            {
                if (label == null) return;
                label.text = format(Mathf.RoundToInt(Mathf.Lerp(from, to, Smooth(e / seconds))));
                await Task.Yield();
            }
            if (label != null) label.text = format(to);
        }
    }
}
