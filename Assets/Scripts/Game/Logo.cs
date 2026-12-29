using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// Il logo: «Drop» sopra «Loop», con le o e le pance delle p fatte di pedine. Le lettere sono un'immagine (Assets/Art/make_logo.py),
    /// le pedine sono quelle della partita e cadono al loro posto.
    /// </summary>
    public static class Logo
    {
        public const float Ratio = 3.72f / 5f;
        // centro x, centro y dall'alto, pezzo: in diametri di pedina, come in make_logo.py
        static readonly float[,] Discs = { { 1.87f, 2.72f, Piece.Ai }, { 3.01f, 2.72f, Piece.Hum }, { 4.48f, 2.72f, Piece.Hum }, { 3.01f, 1f, Piece.Hum }, { 4.48f, 1f, Piece.Ai } };

        public static RectTransform Make(Transform parent, float x, float y, float width)
        {
            var root = UiKit.At(UiKit.NewRect("Logo", parent), x, y, width, width * Ratio);
            UiKit.Place(UiKit.MakeIcon(root, Resources.Load<Sprite>("Logo/letters"), UiKit.Fg).rectTransform, 0f, 0f, 1f, 1f);
            var look = Skin.From(new PlayerProgress());
            float u = width / 5f;
            for (int i = 0; i < 5; i++)
            {
                bool me = Discs[i, 2] == Piece.Hum;
                var d = UiKit.At(UiKit.MakeIcon(root, me ? look.MeDisc : look.OppDisc, me ? look.Me : look.Opp), (Discs[i, 0] - 0.5f) * u, (Discs[i, 1] - 0.5f) * u, u, u);
                Fall(d, u, 0.1f + i * 0.09f);
            }
            return root;
        }

        static async void Fall(Image d, float u, float delay)
        {
            var rt = d.rectTransform; var end = rt.anchoredPosition; var color = d.color;
            for (float t = -delay; t < 0.46f; t += Anim.Dt)
            {
                if (d == null) return;
                float k = Mathf.Clamp01(t / 0.34f), hop = t > 0.34f ? Mathf.Sin((t - 0.34f) / 0.12f * Mathf.PI) * 0.05f : 0f;
                rt.anchoredPosition = end + new Vector2(0f, (1.6f * (1f - k * k) + hop) * u);
                d.color = UiKit.Alpha(color, Mathf.Clamp01(k * 3f));
                await Task.Yield();
            }
            if (d != null) { rt.anchoredPosition = end; d.color = color; }
        }
    }
}
