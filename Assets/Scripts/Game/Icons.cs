using System.Collections.Generic;
using UnityEngine;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>Icone disegnate da codice: i simboli (stelle, fiamma, scudo...) non dipendono dai font del telefono.</summary>
    public static class Icons
    {
        const int Size = 96, Sub = 3;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Star { get { return Get("star", () => Poly(StarPoints(5, 0.48f, 0.2f))); } }
        public static Sprite Sparkle { get { return Get("sparkle", () => Poly(StarPoints(4, 0.49f, 0.15f))); } }
        public static Sprite Check { get { return Get("check", () => Lines(0.075f, V(0.17f, 0.5f), V(0.41f, 0.25f), V(0.83f, 0.74f))); } }
        public static Sprite Back { get { return Get("back", () => Lines(0.06f, V(0.62f, 0.2f), V(0.34f, 0.5f), V(0.62f, 0.8f))); } }
        public static Sprite Ring { get { return Get("ring", () => Fill((x, y) =>
            {
                float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f));
                return d < 0.49f && d > 0.44f;
            })); } }
        public static Sprite Next { get { return Get("next", () => Lines(0.05f, V(0.38f, 0.2f), V(0.66f, 0.5f), V(0.38f, 0.8f))); } }
        public static Sprite Petal { get { return Get("petal", () => Fill((x, y) =>
            {
                float dx = (x - 0.5f) / 0.3f, dy = (y - 0.48f) / 0.46f;                 // ovale con l'intaccatura in punta
                return dx * dx + dy * dy < 1f && y < 0.8f + Mathf.Abs(x - 0.5f) * 1.6f;
            })); } }
        /// <summary>Onde seigaiha: archi concentrici a squame. Unico ornamento, usato una volta sola nella Home.</summary>
        public static Sprite Waves { get { return Get("waves", MakeWaves); } }
        public static Sprite Diamond { get { return Get("diamond", () => Poly(new[] { V(0.5f, 0.04f), V(0.96f, 0.5f), V(0.5f, 0.96f), V(0.04f, 0.5f) })); } }
        public static Sprite Gem { get { return Get("gem", () => Poly(new[] { V(0.5f, 0.08f), V(0.95f, 0.6f), V(0.74f, 0.88f), V(0.26f, 0.88f), V(0.05f, 0.6f) })); } }
        public static Sprite Shield { get { return Get("shield", () => Poly(new[] { V(0.5f, 0.96f), V(0.88f, 0.82f), V(0.86f, 0.42f), V(0.72f, 0.2f), V(0.5f, 0.04f), V(0.28f, 0.2f), V(0.14f, 0.42f), V(0.12f, 0.82f) })); } }
        public static Sprite Flame { get { return Get("flame", () => Poly(new[] { V(0.54f, 0.97f), V(0.6f, 0.78f), V(0.72f, 0.64f), V(0.82f, 0.46f), V(0.82f, 0.27f), V(0.7f, 0.1f), V(0.5f, 0.03f), V(0.3f, 0.1f), V(0.18f, 0.27f), V(0.2f, 0.45f), V(0.3f, 0.6f), V(0.36f, 0.5f), V(0.42f, 0.7f) })); } }
        public static Sprite Heart { get { return Get("heart", () => Poly(HeartPoints())); } }
        public static Sprite UpDown { get { return Get("updown", () => Union(new[] { V(0.5f, 0.97f), V(0.8f, 0.64f), V(0.59f, 0.64f), V(0.59f, 0.36f), V(0.8f, 0.36f), V(0.5f, 0.03f), V(0.2f, 0.36f), V(0.41f, 0.36f), V(0.41f, 0.64f), V(0.2f, 0.64f) })); } }
        public static Sprite Bolt { get { return Get("bolt", () => Poly(new[] { V(0.6f, 0.97f), V(0.2f, 0.45f), V(0.46f, 0.45f), V(0.38f, 0.03f), V(0.8f, 0.57f), V(0.54f, 0.57f) })); } }
        /// <summary>Podio: la classifica.</summary>
        public static Sprite Podium { get { return Get("podium", () => Fill((x, y) =>
            {
                if (y < 0.1f) return false;
                return (x > 0.08f && x < 0.33f && y < 0.56f) || (x > 0.375f && x < 0.625f && y < 0.9f) || (x > 0.67f && x < 0.92f && y < 0.42f);
            })); } }
        /// <summary>Due punte in avanti: il Turbo.</summary>
        public static Sprite Fast { get { return Get("fast", () => Fill((x, y) =>
            {
                float reach = 0.42f * (1f - Mathf.Abs(y - 0.5f) / 0.36f);
                return (x > 0.08f && x < 0.08f + reach) || (x > 0.5f && x < 0.5f + reach);
            })); } }
        public static Sprite Person { get { return Get("person", () => Fill((x, y) =>
            {
                float dx = x - 0.5f, hy = y - 0.71f, sx = dx / 0.37f, sy = (y - 0.08f) / 0.34f;
                return dx * dx + hy * hy < 0.036f || (y > 0.08f && sx * sx + sy * sy < 1f);
            })); } }
        /// <summary>Bersaglio: i Problemi (trova la mossa).</summary>
        public static Sprite Target { get { return Get("target", () => Fill((x, y) =>
            {
                float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f));
                return d < 0.13f || (d > 0.38f && d < 0.46f);
            })); } }
        /// <summary>Freccia che torna indietro: il Riscatto.</summary>
        public static Sprite Again { get { return Get("again", () => Fill((x, y) =>
            {
                float dx = x - 0.5f, dy = y - 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (d > 0.32f && d < 0.4f && (a < 20f || a > 75f)) return true;
                float along = -0.342f * dx + 0.94f * dy, across = 0.94f * dx + 0.342f * dy - 0.36f;      // punta in fondo all'arco, a 20 gradi
                return along > 0f && along < 0.2f && Mathf.Abs(across) < (0.2f - along) * 0.75f;
            })); } }
        public static Sprite Calendar { get { return Get("calendar", () => Fill((x, y) =>
            {
                float dx = Mathf.Abs(x - 0.5f);
                if (dx > 0.17f && dx < 0.25f && y > 0.8f && y < 0.94f) return true;
                if (dx > 0.4f || y < 0.08f || y > 0.84f) return false;
                if (dx > 0.32f || y < 0.16f || y > 0.62f) return true;
                return dx * dx + (y - 0.39f) * (y - 0.39f) < 0.0085f;
            })); } }
        public static Sprite Gear { get { return Get("gear", () => Fill((x, y) =>
            {
                float dx = x - 0.5f, dy = y - 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Cos(Mathf.Atan2(dy, dx) * 8f) > 0f ? 0.47f : 0.36f;
                return d < edge && d > 0.16f;
            })); } }

        /// <summary>Icona del voto; null per Imprecisione e Svista, che usano il testo "?!" e "??".</summary>
        public static Sprite Of(MoveClass c)
        {
            return c == MoveClass.Brillante ? Sparkle : c == MoveClass.Migliore ? Star : c == MoveClass.Buona ? Check : null;
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        static Sprite Get(string key, System.Func<Sprite> make)
        {
            Sprite s;
            if (!Cache.TryGetValue(key, out s) || s == null) { s = make(); Cache[key] = s; }
            return s;
        }

        static Vector2[] StarPoints(int tips, float outer, float inner)
        {
            var p = new Vector2[tips * 2];
            for (int i = 0; i < p.Length; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / tips, r = i % 2 == 0 ? outer : inner;
                p[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r);
            }
            return p;
        }

        static Vector2[] HeartPoints()
        {
            var p = new Vector2[48];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i * Mathf.PI * 2f / p.Length, s = Mathf.Sin(t);
                p[i] = new Vector2(0.5f + 0.46f * s * s * s,
                    0.53f + (13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)) * 0.029f);
            }
            return p;
        }

        static Sprite MakeWaves()
        {
            const int w = 480, h = 360; const float r = 60f;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                // le file piu' basse stanno davanti: vale la prima squama che contiene il punto
                float a = 0f;
                for (int row = 0; row <= (int)(y / (r * 0.5f)) + 1; row++)
                {
                    float cy = (row - 1) * r * 0.5f, off = row % 2 == 0 ? 0f : r;
                    float cx = Mathf.RoundToInt((x - off) / (2f * r)) * 2f * r + off;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d > r) continue;
                    for (int k = 0; k < 3; k++) a = Mathf.Max(a, Mathf.Clamp01(2.2f - Mathf.Abs(d - (r - 2f - k * 17f))));
                    break;
                }
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            return UiKit.ToSprite(px, w, h, 0);
        }

        static Sprite Union(Vector2[] p) { return Poly(p); }

        static Sprite Poly(Vector2[] p)
        {
            return Fill((x, y) =>
            {
                bool inside = false;
                for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                    if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
                return inside;
            });
        }

        static Sprite Lines(float half, params Vector2[] p)
        {
            return Fill((x, y) =>
            {
                for (int i = 1; i < p.Length; i++)
                {
                    Vector2 a = p[i - 1], d = p[i] - a, q = new Vector2(x, y) - a;
                    float t = Mathf.Clamp01((q.x * d.x + q.y * d.y) / (d.x * d.x + d.y * d.y));
                    float ex = q.x - d.x * t, ey = q.y - d.y * t;
                    if (ex * ex + ey * ey < half * half) return true;
                }
                return false;
            });
        }

        static Sprite Fill(System.Func<float, float, bool> inside)
        {
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int n = 0;
                    for (int sy = 0; sy < Sub; sy++)
                        for (int sx = 0; sx < Sub; sx++)
                            if (inside((x + (sx + 0.5f) / Sub) / Size, (y + (sy + 0.5f) / Sub) / Size)) n++;
                    px[y * Size + x] = new Color32(255, 255, 255, (byte)(255 * n / (Sub * Sub)));
                }
            return UiKit.ToSprite(px, Size, Size, 0);
        }
    }
}
