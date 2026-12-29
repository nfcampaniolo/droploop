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
        public static Sprite Diamond { get { return Get("diamond", () => Poly(new[] { V(0.5f, 0.04f), V(0.96f, 0.5f), V(0.5f, 0.96f), V(0.04f, 0.5f) })); } }
        public static Sprite Gem { get { return Get("gem", () => Poly(new[] { V(0.5f, 0.08f), V(0.95f, 0.6f), V(0.74f, 0.88f), V(0.26f, 0.88f), V(0.05f, 0.6f) })); } }
        public static Sprite Shield { get { return Get("shield", () => Poly(new[] { V(0.5f, 0.96f), V(0.88f, 0.82f), V(0.86f, 0.42f), V(0.72f, 0.2f), V(0.5f, 0.04f), V(0.28f, 0.2f), V(0.14f, 0.42f), V(0.12f, 0.82f) })); } }
        public static Sprite Flame { get { return Get("flame", () => Poly(new[] { V(0.54f, 0.97f), V(0.6f, 0.78f), V(0.72f, 0.64f), V(0.82f, 0.46f), V(0.82f, 0.27f), V(0.7f, 0.1f), V(0.5f, 0.03f), V(0.3f, 0.1f), V(0.18f, 0.27f), V(0.2f, 0.45f), V(0.3f, 0.6f), V(0.36f, 0.5f), V(0.42f, 0.7f) })); } }
        public static Sprite Heart { get { return Get("heart", () => Poly(HeartPoints())); } }
        public static Sprite UpDown { get { return Get("updown", () => Union(new[] { V(0.5f, 0.97f), V(0.8f, 0.64f), V(0.59f, 0.64f), V(0.59f, 0.36f), V(0.8f, 0.36f), V(0.5f, 0.03f), V(0.2f, 0.36f), V(0.41f, 0.36f), V(0.41f, 0.64f), V(0.2f, 0.64f) })); } }
        public static Sprite Bolt { get { return Get("bolt", () => Poly(new[] { V(0.6f, 0.97f), V(0.2f, 0.45f), V(0.46f, 0.45f), V(0.38f, 0.03f), V(0.8f, 0.57f), V(0.54f, 0.57f) })); } }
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
