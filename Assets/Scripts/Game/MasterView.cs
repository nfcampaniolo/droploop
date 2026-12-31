using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;
using static Catena4.Core.Loc;

namespace Catena4.Game
{
    /// <summary>Il Maestro durante la partita: ritratto e, ogni tanto, un fumetto con una sua frase mentre muove le labbra. Le immagini sono di Assets/Art/make_masters.py.</summary>
    public sealed class MasterView
    {
        const float Face = 236f;
        readonly Master _m; readonly RectTransform _box; readonly Image _face; readonly MasterVoice _voice;
        GameObject _bubble;

        public static Sprite Portrait(string id, bool talking = false) { return Resources.Load<Sprite>("Masters/" + id + (talking ? "_talk" : "")); }

        /// <summary>Occupa la fascia sopra la tavola: 980 x 270.</summary>
        public MasterView(RectTransform box, Master m, System.Random rnd)
        {
            _m = m; _box = box; _voice = new MasterVoice(m, rnd);
            _face = UiKit.At(UiKit.MakeIcon(box, Portrait(m.Id), Color.white), 0f, 14f, Face, Face);
            _face.name = "MasterFace";
        }

        public bool Ready(int move) { return _voice.Ready(move); }

        /// <summary>Il voto della mossa numero `move` del Maestro: se e' tra le migliori, forse parla.</summary>
        public void Judged(int move, MoveClass grade)
        {
            string line = _voice.Say(move, grade);
            if (line != null) Speak(T(line));
        }

        async void Speak(string text)
        {
            if (_bubble != null) UnityEngine.Object.Destroy(_bubble);
            // il fumetto sta sopra i nomi dei giocatori, con la punta verso la bocca
            var card = UiKit.At(UiKit.Card(_box, "Bubble", UiKit.Panel, UiKit.Line), Face + 30f, 0f, 980f - Face - 30f, 124f);
            _bubble = card.gameObject;
            UiKit.At(UiKit.MakeIcon(card.transform, Icons.Diamond, UiKit.Panel), -13f, 78f, 28f, 28f);
            UiKit.Place(UiKit.MakeLabel(card.transform, "Text", text, 32, UiKit.Fg, TextAnchor.MiddleLeft).rectTransform, 0.04f, 0.04f, 0.97f, 0.96f);
            Anim.Pop(card.transform, 1.06f, 0.25f);
            var mine = _bubble; Sprite closed = Portrait(_m.Id), open = Portrait(_m.Id, true);
            float talk = Mathf.Clamp(text.Length * (text[0] >= 0x3000 ? 0.09f : 0.045f), 0.9f, 3f), stay = talk + 3f;
            for (float t = 0f; t < stay; t += Anim.Dt)
            {
                if (_face == null || mine == null || _bubble != mine) return;               // partita chiusa o frase nuova
                _face.sprite = t < talk && Mathf.Sin(t * 21f) + 0.5f * Mathf.Sin(t * 13f) > 0f ? open : closed;
                await Task.Yield();
            }
            if (_face != null) _face.sprite = closed;
            if (mine != null) UnityEngine.Object.Destroy(mine);
        }
    }
}
