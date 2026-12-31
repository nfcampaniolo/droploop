using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;
using static Catena4.Core.Loc;

namespace Catena4.Game
{
    /// <summary>
    /// Il percorso dei Problemi a tutto schermo, dopo un problema superato: un sentiero di dieci pietre numerate, dal basso in alto.
    /// La pedina salta sulla pietra conquistata, poi si apre il lucchetto della successiva. Un tocco salta l'animazione.
    /// </summary>
    public sealed class PathView
    {
        const int N = PuzzlePath.StageLength, Dots = 4;
        const float W = 1080f, H = 1800f, Stone = 104f, Goal = 156f, Disc = 132f;

        static readonly Color[] Colors =
        {
            UiKit.Hex(0x7A5230), UiKit.Hex(0x5E646B), UiKit.Hex(0xB06A2C), UiKit.Hex(0x7E8C99), UiKit.Hex(0xB48A14), UiKit.Hex(0x3F8583), UiKit.Hex(0x2F7FCB),
        };
        public static Color ColorOf(int league) { return Colors[league - 1]; }

        /// <summary>Lucchetto chiuso al centro di una casella.</summary>
        public static Image Lock(Transform parent, Vector2 center, float size, Color color)
        {
            return UiKit.At(UiKit.MakeIcon(parent, Icons.Lock, color), center.x - size / 2f, center.y - size / 2f, size, size);
        }

        static Vector2 At(float i) { return new Vector2(W * 0.5f + 270f * Mathf.Sin(i * 0.95f + 0.4f), 1690f - i * 137f); }

        static Image Circle(Transform p, Color color, Vector2 center, float size)
        {
            return UiKit.At(UiKit.MakeIcon(p, UiKit.Circle, color), center.x - size / 2f, center.y - size / 2f, size, size);
        }

        /// <summary>index: il problema appena superato (da 0); gems: premio di fine tappa, 0 se non e' la decima pietra.</summary>
        public static async Task ShowAsync(Transform parent, int index, int league, int gems, Skin skin, Sfx sfx, CancellationToken ct)
        {
            int step = PuzzlePath.Step(index + 1), first = index + 1 - step;           // first: problemi prima di questa tappa
            var color = ColorOf(league); bool skip = false;
            var root = UiKit.NewRect("PathShow", parent); UiKit.Place(root, 0, 0, 1, 1);
            try
            {
                var bg = UiKit.MakePanel(root, "PathSkip", UiKit.Bg, false, true); UiKit.Place(bg.rectTransform, 0, 0, 1, 1);
                bg.rectTransform.offsetMin = new Vector2(-600f, -600f); bg.rectTransform.offsetMax = new Vector2(600f, 600f);
                UiKit.Tappable(bg, () => skip = true).transition = Selectable.Transition.None;
                var box = UiKit.NewRect("Box", root);
                box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f); box.sizeDelta = new Vector2(W, H); box.anchoredPosition = Vector2.zero;
                UiKit.At(UiKit.MakeLabel(box, "League", PuzzlePath.LeagueName(league), 72, color, TextAnchor.MiddleLeft, FontStyle.Bold), 50f, 10f, 640f, 100f);
                var count = UiKit.At(UiKit.MakeLabel(box, "Count", step - 1 + " / " + N, 48, UiKit.Muted, TextAnchor.MiddleRight), 700f, 10f, 330f, 100f);

                var trail = new Image[Dots];
                for (int i = 0; i < N; i++)
                    for (int d = 0; d < Dots; d++)
                    {
                        var dot = Circle(box, i < step - 1 ? color : UiKit.Line, At(i + (d + 1f) / (Dots + 1f)), 14f);
                        if (i == step - 1) trail[d] = dot;
                    }
                var stones = new Image[N + 1]; var numbers = new Text[N + 1]; var locks = new Image[N + 1];
                for (int i = 0; i <= N; i++)
                {
                    bool done = i < step; float size = i == N ? Goal : i == 0 ? 56f : Stone;
                    stones[i] = Circle(box, done ? color : UiKit.Hole, At(i), size);
                    if (i == 0) continue;
                    var mid = new Vector2(size / 2f, size / 2f);
                    if (i == N) UiKit.Place(UiKit.MakeIcon(stones[i].transform, Icons.Gem, UiKit.Violet).rectTransform, 0.25f, 0.23f, 0.75f, 0.73f);
                    else if (i <= step)
                    {
                        numbers[i] = UiKit.MakeLabel(stones[i].transform, "Number", (first + i).ToString(), 40, done ? UiKit.OnFill : UiKit.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
                        UiKit.Place(numbers[i].rectTransform, 0.05f, 0f, 0.95f, 1f);
                    }
                    else locks[i] = Lock(stones[i].transform, mid, 46f, UiKit.Neutral);
                }
                Vector2 a = At(step - 1), b = At(step);
                var ring = UiKit.At(UiKit.MakeIcon(box, Icons.Ring, UiKit.Clear), b.x - Disc / 2f, b.y - Disc / 2f, Disc, Disc);
                var me = UiKit.At(UiKit.MakeIcon(box, skin.MeDisc, Color.white), a.x - Disc / 2f, a.y - Disc / 2f, Disc, Disc).rectTransform;
                Vector2 home = me.anchoredPosition;
                Anim.Appear(root, box, 0f, 0.25f);

                System.Func<float, System.Action<float>, Task> run = async (seconds, f) =>
                {
                    for (float t = 0f; t < seconds && !skip; t += Anim.Dt) { f(t / seconds); await Anim.Frame(ct); }
                    f(1f);
                };
                await run(0.7f, k => { });
                await run(0.95f, k =>
                {
                    float e = Anim.Smooth(k), arc = 4f * e * (1f - e);
                    me.anchoredPosition = home + new Vector2((b.x - a.x) * e, -(b.y - a.y) * e + 130f * arc);
                    me.localScale = Vector3.one * (1f + 0.25f * arc);
                    for (int d = 0; d < Dots; d++) if (e > (d + 1f) / (Dots + 1f)) trail[d].color = color;
                });
                bool goal = step == N;
                stones[step].color = goal ? UiKit.Violet : color;
                count.text = step + " / " + N; count.color = color;
                if (goal) sfx.Coin(); else sfx.Chain(step);
                if (goal && gems > 0)
                {
                    var prize = UiKit.At(UiKit.MakeLabel(box, "Prize", T("+{0} gems", gems), 60, UiKit.Violet, TextAnchor.MiddleCenter, FontStyle.Bold), b.x - 260f, b.y + 84f, 520f, 90f);
                    Anim.Pop(prize.transform, 1.3f, 0.4f);
                }
                float reach = goal ? 3.2f : 2.4f;
                await run(0.6f, k =>
                {
                    float e = Anim.EaseOut(k), squash = Mathf.Sin(k * Mathf.PI) * 0.16f;
                    ring.transform.localScale = Vector3.one * Mathf.Lerp(1f, reach, e); ring.color = UiKit.Alpha(goal ? UiKit.Violet : color, 1f - e);
                    me.localScale = Vector3.one * (1f + squash);
                });
                if (!goal && step + 1 < N)
                {
                    // il lucchetto del prossimo trema, sparisce e resta il numero
                    var lk = locks[step + 1]; var next = stones[step + 1];
                    await run(0.35f, k => lk.transform.localEulerAngles = new Vector3(0f, 0f, 16f * Mathf.Sin(k * Mathf.PI * 4f)));
                    if (!skip) sfx.Tap();
                    lk.gameObject.SetActive(false); next.color = UiKit.Alpha(color, 0.22f);
                    var n = UiKit.MakeLabel(next.transform, "Number", (first + step + 1).ToString(), 40, color, TextAnchor.MiddleCenter, FontStyle.Bold);
                    UiKit.Place(n.rectTransform, 0.05f, 0f, 0.95f, 1f);
                    Anim.Pop(next.transform, 1.25f, 0.35f);
                }
                await run(goal ? 1.5f : 1.1f, k => { });
            }
            finally { if (root != null) Object.Destroy(root.gameObject); }
        }
    }
}
