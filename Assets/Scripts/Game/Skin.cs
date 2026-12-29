using UnityEngine;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>Aspetto di pedine, tavola e caduta. Legge i cosmetici indossati (prog.Disc/Board/Fx).</summary>
    public sealed class Skin
    {
        public Color Me, Opp, Neutral, Board, Edge, Hole;
        public Sprite MeDisc, OppDisc;
        public bool Petals;

        /// <summary>Cosmetici gia' disegnati; gli altri del catalogo sono mostrati "in arrivo" e non si comprano.</summary>
        public static bool Available(string id)
        {
            var item = Cosmetics.Find(id);
            return item != null && (item.Cost == 0 || id == "disc_neon" || id == "board_wood" || id == "fx_spark");
        }

        public static Skin From(PlayerProgress p)
        {
            bool lacquer = p.Disc == "disc_neon", wood = p.Board == "board_wood";
            return new Skin
            {
                Neutral = UiKit.Neutral,
                Me = lacquer ? UiKit.Hex(0x37322F) : UiKit.Me, Opp = lacquer ? UiKit.Hex(0xB3262A) : UiKit.Opp,
                MeDisc = DiscSprite(lacquer ? 2 : 0), OppDisc = DiscSprite(lacquer ? 3 : 1),
                Board = wood ? UiKit.Hex(0xE2C69B) : UiKit.Panel, Edge = wood ? UiKit.Hex(0xC9A671) : UiKit.Line, Hole = wood ? UiKit.Hex(0xC4A06B) : UiKit.Hole,
                Petals = p.Fx == "fx_spark",
            };
        }

        static readonly Sprite[] Discs = new Sprite[4];

        /// <summary>Pedine piatte. Quella dell'avversario ha un anello inciso: si distinguono anche senza vedere i colori. 2 e 3 = laccate, con riflesso.</summary>
        static Sprite DiscSprite(int kind)
        {
            if (Discs[kind] != null) return Discs[kind];
            const int n = 160;
            bool ring = kind % 2 == 1, gloss = kind >= 2;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f, v = gloss ? 0.8f : 1f;
                    if (ring) v *= 1f - 0.2f * Mathf.Clamp01((0.05f - Mathf.Abs(d - 0.56f)) * n * 0.25f);
                    if (gloss)
                    {
                        float hx = dx + 0.1f, hy = dy - 0.16f;
                        v += 0.2f * Mathf.Clamp01(1f - (hx * hx * 14f + hy * hy * 60f));
                    }
                    byte g = (byte)(v * 255f);
                    px[y * n + x] = new Color32(g, g, g, (byte)(Mathf.Clamp01((1f - d) * n * 0.5f) * 255f));
                }
            return Discs[kind] = UiKit.ToSprite(px, n, n, 0);
        }
    }
}
