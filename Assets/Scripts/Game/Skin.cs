using System.Collections.Generic;
using UnityEngine;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>Aspetto di pedine, tavola e caduta: disegna i cosmetici indossati (prog.Disc/Board/Fx), i cui dati stanno in Core/Cosmetics.</summary>
    public sealed class Skin
    {
        /// <summary>Me e Opp sono i colori di fondo (cerchi nell'acqua, segnaposto); le immagini delle pedine sono gia' colorate e si usano con la tinta bianca.</summary>
        public Color Me, Opp, Neutral, Board, Edge, Hole;
        public Sprite MeDisc, OppDisc, NeutralDisc;
        public CosmeticItem Face;
        public string Fx;

        public static Skin From(PlayerProgress p) { return Of(p.Disc, p.Board, p.Fx); }

        public static Skin Of(string disc, string board, string fx)
        {
            var d = Cosmetics.Worn(disc, "disc"); var b = Cosmetics.Worn(board, "board");
            return new Skin
            {
                Neutral = UiKit.Neutral, Me = UiKit.Hex(d.Main), Opp = UiKit.Hex(d.Other),
                MeDisc = Disc(d, false), OppDisc = Disc(d, true), NeutralDisc = UiKit.Circle,
                Face = b, Board = UiKit.Hex(b.Main), Edge = UiKit.Hex(b.Other), Hole = UiKit.Hex(b.Hole),
                Fx = Cosmetics.Worn(fx, "fx").Id,
            };
        }

        static readonly Dictionary<string, Sprite> Discs = new Dictionary<string, Sprite>();

        public static bool Ready(CosmeticItem item) { return Discs.ContainsKey(item.Id + 1); }

        /// <summary>Una pedina gia' colorata. Quella dell'avversario ha un anello: si distinguono anche senza vedere i colori.</summary>
        public static Sprite Disc(CosmeticItem item, bool opponent)
        {
            Sprite s; string key = item.Id + (opponent ? 1 : 0);
            if (Discs.TryGetValue(key, out s) && s != null) return s;
            const int n = 144;
            bool plain = item.Motif == Motif.Plain;
            var px = new Color32[n * n]; var q = new double[4]; int main = opponent ? item.Other : item.Main;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    double dx = (x + 0.5) / n * 2 - 1, dy = (y + 0.5) / n * 2 - 1;
                    Motifs.Disc(item.Motif, main, item.Accent, opponent && !plain, dx, dy, 2.0 / n, q);
                    if (plain && opponent)                                                      // le classiche: anello inciso, piu' scuro
                    {
                        double v = 1 - 0.2 * Mathf.Clamp01((float)((0.05 - System.Math.Abs(System.Math.Sqrt(dx * dx + dy * dy) - 0.56)) * n * 0.25));
                        q[0] *= v; q[1] *= v; q[2] *= v;
                    }
                    px[y * n + x] = new Color32((byte)(q[0] * 255), (byte)(q[1] * 255), (byte)(q[2] * 255), (byte)(q[3] * 255));
                }
            return Discs[key] = UiKit.ToSprite(px, n, n, 0);
        }
    }
}
