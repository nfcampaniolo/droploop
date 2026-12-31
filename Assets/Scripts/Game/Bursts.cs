using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace Catena4.Game
{
    /// <summary>Gli effetti di caduta: poche particelle leggere quando la pedina tocca il fondo. Tutti qui, uno per Id di cosmetico.</summary>
    public static class Bursts
    {
        struct Look { public Sprite Sprite; public int[] Colors; public int Count; public float Size, Seconds, Reach, Rise, Fall, Spin; public bool Own; }

        static bool Find(string fx, out Look k)
        {
            k = new Look { Count = 6, Size = 40f, Seconds = 0.9f, Reach = 0.9f, Rise = 0.55f, Fall = 0.7f, Spin = 160f };
            switch (fx)
            {
                case "fx_spark": k.Sprite = Icons.Petal; k.Colors = new[] { 0xE59A8C, 0xEFC4BA }; return true;
                case "fx_snow": k.Sprite = UiKit.Circle; k.Colors = new[] { 0xFFFFFF, 0xC9DAEA, 0xA9C3DC }; k.Count = 9; k.Size = 23f; k.Seconds = 1.3f; k.Rise = 0.7f; k.Fall = 0.6f; return true;
                case "fx_bubbles": k.Sprite = Icons.Ring; k.Colors = new[] { 0x5E93BE, 0x86B5D6 }; k.Count = 7; k.Size = 53f; k.Seconds = 1.2f; k.Reach = 0.6f; k.Rise = 0.3f; k.Fall = -1.2f; k.Spin = 0f; return true;
                case "fx_comet": k.Sprite = UiKit.Circle; k.Own = true; k.Count = 11; k.Size = 37f; k.Seconds = 0.7f; k.Reach = 1.1f; k.Rise = 0.5f; k.Fall = 0.15f; return true;
                case "fx_embers": k.Sprite = Icons.Diamond; k.Colors = new[] { 0xE8842A, 0xCF4429, 0xF0B347 }; k.Count = 12; k.Size = 25f; k.Seconds = 1.1f; k.Reach = 0.8f; k.Rise = 0.6f; k.Fall = -0.9f; return true;
                case "fx_leaves": k.Sprite = Icons.Petal; k.Colors = new[] { 0x5B8747, 0xB5872C, 0xA9502B }; k.Count = 7; k.Size = 50f; k.Seconds = 1.3f; k.Reach = 1.2f; k.Spin = 260f; return true;
                case "fx_stars": k.Sprite = Icons.Star; k.Colors = new[] { 0xE3BC62, 0xC99A34 }; k.Count = 7; k.Size = 46f; k.Seconds = 0.9f; k.Reach = 1f; k.Rise = 0.8f; return true;
                case "fx_fireworks": k.Sprite = Icons.Sparkle; k.Colors = new[] { 0x6A4A94, 0xCF4429, 0xE3BC62, 0x2D6A50 }; k.Count = 16; k.Size = 37f; k.Seconds = 1f; k.Reach = 1.5f; k.Rise = 1.4f; k.Fall = 0.35f; return true;
                default: return false;
            }
        }

        /// <summary>Simbolo dell'effetto per il negozio (null per la caduta classica, che ha solo il cerchio nell'acqua).</summary>
        public static bool Icon(string fx, int i, out Sprite sprite, out Color color)
        {
            Look k; bool ok = Find(fx, out k);
            sprite = ok ? k.Sprite : Icons.Ring; color = !ok || k.Own ? (i % 2 == 0 ? UiKit.Me : UiKit.Opp) : UiKit.Hex(k.Colors[i % k.Colors.Length]);
            if (fx == "fx_snow" && i % 3 == 0) color = UiKit.Hex(0x86A9C9);        // il bianco non si vedrebbe sulla carta
            return ok;
        }

        /// <summary>at e cell in unita' della tavola; own: colore di chi ha mosso.</summary>
        public static async void Play(Transform layer, string fx, Vector2 at, float cell, Color own)
        {
            Look k; if (!Find(fx, out k)) return;
            var bits = new Image[k.Count];
            for (int i = 0; i < bits.Length; i++)
            {
                bits[i] = UiKit.MakeIcon(layer, k.Sprite, UiKit.Clear); bits[i].transform.SetAsFirstSibling();
                var rt = bits[i].rectTransform; rt.anchorMin = rt.anchorMax = Vector2.zero;
            }
            bool all = fx == "fx_fireworks" || fx == "fx_comet";                                // tutto intorno, invece che verso l'alto
            for (float t = 0f; t < k.Seconds; t += Anim.Dt)
            {
                float p = t / k.Seconds, o = Anim.EaseOut(p);
                for (int i = 0; i < bits.Length; i++)
                {
                    if (bits[i] == null) return;
                    float vary = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(i * 12.9f + 1f)), a = i * Mathf.PI * 2f / k.Count;
                    float dx = all ? Mathf.Cos(a) * k.Reach * vary : ((i + 0.5f) / k.Count * 2f - 1f) * k.Reach, dy = all ? Mathf.Sin(a) * k.Rise * vary : k.Rise * vary;
                    var rt = bits[i].rectTransform; float s = k.Size * vary * (all ? 1f - 0.5f * p : 1f);
                    rt.anchoredPosition = at + new Vector2(dx * o + 0.08f * Mathf.Sin(p * 6f + i), dy * o - k.Fall * p * p) * cell;
                    rt.sizeDelta = new Vector2(s, s); rt.localEulerAngles = new Vector3(0f, 0f, i * 70f + k.Spin * p);
                    bits[i].color = UiKit.Alpha(k.Own ? own : UiKit.Hex(k.Colors[i % k.Colors.Length]), 1f - p * p);
                }
                await Task.Yield();
            }
            foreach (var b in bits) if (b != null) Object.Destroy(b.gameObject);
        }
    }
}
