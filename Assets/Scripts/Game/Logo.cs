using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace Catena4.Game
{
    /// <summary>Il logo: una pedina che scende, con la sua scia. Le immagini vengono da Assets/Art/make_logo.py, come le icone dell'app.</summary>
    public static class Logo
    {
        const float H = 2.1f, TrailAlpha = 0.42f;      // altezza in diametri di pedina e intensita' della scia, come in make_logo.py

        /// <summary>Centrato in x, alto `height` a partire da y.</summary>
        public static RectTransform Make(Transform parent, float x, float y, float height)
        {
            float u = height / H;
            var root = UiKit.At(UiKit.NewRect("Logo", parent), x - u / 2f, y, u, height);
            var trail = UiKit.MakeIcon(root, Resources.Load<Sprite>("Logo/trail"), UiKit.Clear);
            trail.preserveAspect = false; trail.rectTransform.pivot = new Vector2(0.5f, 1f);
            UiKit.Place(trail.rectTransform, 0f, 0f, 1f, 1f);
            var disc = UiKit.At(UiKit.MakeIcon(root, Resources.Load<Sprite>("Logo/disc"), UiKit.Me), 0f, height - u, u, u);
            Fall(disc, trail, height - u);
            return root;
        }

        /// <summary>Parte piano dall'alto e si posa piano, senza rimbalzo; la scia si allunga dietro.</summary>
        static async void Fall(Image disc, Image trail, float drop)
        {
            const float seconds = 0.9f;
            var rt = disc.rectTransform; var end = rt.anchoredPosition;
            for (float t = 0f; t < seconds; t += Anim.Dt)
            {
                if (disc == null) return;
                float k = Anim.Smooth(t / seconds);
                rt.anchoredPosition = end + new Vector2(0f, drop * (1f - k));
                disc.color = UiKit.Alpha(UiKit.Me, Mathf.Clamp01(t / 0.25f));
                trail.rectTransform.localScale = new Vector3(1f, (1f + k * (H - 1f)) / H, 1f);
                trail.color = UiKit.Alpha(UiKit.Me, TrailAlpha * k);
                await Task.Yield();
            }
            if (disc == null) return;
            rt.anchoredPosition = end; disc.color = UiKit.Me;
            trail.rectTransform.localScale = Vector3.one; trail.color = UiKit.Alpha(UiKit.Me, TrailAlpha);
        }
    }
}
