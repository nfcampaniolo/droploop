using UnityEngine;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>Aspetto di pedine, tavola e caduta. Legge i cosmetici indossati (prog.Disc/Board/Fx).</summary>
    public sealed class Skin
    {
        public Color Me, Opp, Neutral, BoardTop, BoardBottom, Hole;
        public Sprite Disc;
        public bool Sparks;

        /// <summary>Cosmetici gia' disegnati; gli altri del catalogo sono mostrati "in arrivo" e non si comprano.</summary>
        public static bool Available(string id)
        {
            var item = Cosmetics.Find(id);
            return item != null && (item.Cost == 0 || id == "disc_neon" || id == "board_wood" || id == "fx_spark");
        }

        public static Skin From(PlayerProgress p)
        {
            var s = new Skin { Neutral = UiKit.Neutral, Me = UiKit.Me, Opp = UiKit.Opp, Hole = UiKit.Hole };
            bool neon = p.Disc == "disc_neon";
            if (neon) { s.Me = UiKit.Hex(0x2BFFC6); s.Opp = UiKit.Hex(0xFF3FA4); }
            s.Disc = DiscSprite(neon);
            bool wood = p.Board == "board_wood";
            s.BoardTop = UiKit.Hex(wood ? 0x9A6A3C : 0x2A4A9C);
            s.BoardBottom = UiKit.Hex(wood ? 0x6B4423 : 0x1B3374);
            s.Sparks = p.Fx == "fx_spark";
            return s;
        }

        static readonly Sprite[] Discs = new Sprite[2];

        /// <summary>Pedina in scala di grigi, colorata dall'Image: sfumata (classica) oppure anello luminoso (neon).</summary>
        static Sprite DiscSprite(bool neon)
        {
            int k = neon ? 1 : 0;
            if (Discs[k] != null) return Discs[k];
            const int n = 128;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f, v;
                    float a = Mathf.Clamp01((1f - d) * n * 0.5f);
                    if (neon) v = d > 0.8f ? 1f : d > 0.68f ? 0.3f : Mathf.Lerp(0.75f, 0.42f, d / 0.68f);
                    else
                    {
                        float hx = dx + 0.14f, hy = dy - 0.18f;               // luce in alto a sinistra
                        v = Mathf.Lerp(1f, 0.62f, Mathf.Clamp01(Mathf.Sqrt(hx * hx + hy * hy) * 1.45f));
                        if (d > 0.62f && d < 0.7f) v *= 0.88f;
                    }
                    byte g = (byte)(v * 255f);
                    px[y * n + x] = new Color32(g, g, g, (byte)(a * 255f));
                }
            return Discs[k] = UiKit.ToSprite(px, n, n, 0);
        }
    }
}
