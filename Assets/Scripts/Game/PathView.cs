using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>Il percorso dei Problemi: dieci pietre lungo un sentiero e una gemma in fondo. La pedina del giocatore salta sulla pietra appena conquistata.</summary>
    public static class PathView
    {
        public const float Height = 250f;
        const int Dots = 5;                      // puntini tra una pietra e l'altra

        static Vector2 At(float i, float width)
        {
            return new Vector2(44f + (width - 88f) * i / PuzzlePath.StageLength, 142f - 58f * Mathf.Sin(i * Mathf.PI / 2.5f));
        }

        static Image Disc(Transform p, Sprite sprite, Color color, Vector2 center, float size)
        {
            return UiKit.At(UiKit.MakeIcon(p, sprite, color), center.x - size / 2f, center.y - size / 2f, size, size);
        }

        /// <summary>solved: problemi risolti in tutto, compreso quello appena finito. L'animazione parte da sola e non va attesa.</summary>
        public static void Add(RectTransform parent, float x, float y, float width, int solved, Skin skin, Sfx sfx)
        {
            var box = UiKit.At(UiKit.NewRect("Path", parent), x, y, width, Height);
            int step = PuzzlePath.Step(solved), n = PuzzlePath.StageLength;
            var fresh = new Image[Dots];
            for (int i = 0; i < n; i++)
                for (int d = 0; d < Dots; d++)
                {
                    var dot = Disc(box, UiKit.Circle, i < step - 1 ? UiKit.Me : UiKit.Line, At(i + (d + 1f) / (Dots + 1f), width), 7f);
                    if (i == step - 1) fresh[d] = dot;
                }
            Image target = null, gem = null;
            for (int i = 0; i <= n; i++)
            {
                bool goal = i == n;
                var stone = Disc(box, UiKit.Circle, i < step ? UiKit.Me : goal ? UiKit.Alpha(UiKit.Violet, 0.14f) : UiKit.Hole, At(i, width), goal ? 82f : i == 0 ? 26f : 44f);
                if (goal) { gem = UiKit.MakeIcon(stone.transform, Icons.Gem, UiKit.Violet); UiKit.Place(gem.rectTransform, 0.24f, 0.24f, 0.76f, 0.76f); }
                if (i == step) target = stone;
            }
            var ring = Disc(box, Icons.Ring, UiKit.Clear, At(step, width), 60f);
            var me = Disc(box, skin.MeDisc, skin.Me, At(step - 1, width), 60f);
            Hop(me.rectTransform, target, ring, fresh, At(step - 1, width), At(step, width), step, sfx);
        }

        static async void Hop(RectTransform me, Image target, Image ring, Image[] dots, Vector2 a, Vector2 b, int step, Sfx sfx)
        {
            Vector2 home = me.anchoredPosition;
            for (float t = 0f; t < 0.55f; t += Anim.Dt) { await Task.Yield(); if (me == null) return; }      // prima si legge il titolo
            const float air = 0.55f;
            for (float t = 0f; t < air; t += Anim.Dt)
            {
                float k = Anim.Smooth(t / air), arc = 4f * k * (1f - k);
                me.anchoredPosition = home + new Vector2((b.x - a.x) * k, -(b.y - a.y) * k + 74f * arc);
                me.localScale = Vector3.one * (1f + 0.14f * arc);
                for (int d = 0; d < dots.Length; d++) if (k > (d + 1f) / (dots.Length + 1f)) dots[d].color = UiKit.Me;
                await Task.Yield();
                if (me == null) return;
            }
            me.anchoredPosition = home + new Vector2(b.x - a.x, -(b.y - a.y)); me.localScale = Vector3.one;
            bool goal = step == PuzzlePath.StageLength;
            target.color = goal ? UiKit.Violet : UiKit.Me;
            Anim.Pop(me, 1.18f, 0.28f);
            if (goal) sfx.Coin(); else sfx.Chain(step);
            Color c = goal ? UiKit.Violet : UiKit.Me; float reach = goal ? 2.6f : 1.8f;
            for (float t = 0f; t < 0.6f; t += Anim.Dt)                                                          // un cerchio nell'acqua
            {
                if (ring == null) return;
                float k = Anim.EaseOut(t / 0.6f);
                ring.transform.localScale = Vector3.one * Mathf.Lerp(1f, reach, k); ring.color = UiKit.Alpha(c, 1f - k);
                await Task.Yield();
            }
            if (ring != null) ring.color = UiKit.Clear;
        }
    }
}
