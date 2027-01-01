using System;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Core;
using static Catena4.Core.Loc;

namespace Catena4.Game
{
    /// <summary>La pagina della sfida con un amico: tre scelte, poi si crea la sfida o si entra con un codice.</summary>
    public sealed partial class Pages
    {
        public void Friend(RectTransform page)
        {
            var c = Column(page, 1500f); var d = _app.Save.Data;
            Header(c, T("Play with a friend"));
            FriendSwitch(c, "Gravity", T("Gravity"), !d.friendNoGravity, 150f, () => d.friendNoGravity = !d.friendNoGravity);
            FriendSwitch(c, "Intruder", T("Intruder"), !d.friendNoIntruder, 150f + RowH, () => d.friendNoIntruder = !d.friendNoIntruder);

            float y = 150f + 2f * RowH + 30f;
            Label(c, T("Games"), 46, UiKit.Fg, X, y, W, 70f, TextAnchor.MiddleLeft, true);
            int[] games = { 1, 3, 5 };
            for (int i = 0; i < 3; i++)
            {
                int n = games[i]; bool on = d.friendGames == n; float w = (W - 32f) / 3f;
                var b = UiKit.At(UiKit.Card(c, "Games" + n, on ? UiKit.Me : UiKit.Panel, on ? UiKit.Me : UiKit.Line), X + i * (w + 16f), y + 84f, w, 110f);
                Label(b.transform, GamesText(n), 36, on ? UiKit.OnFill : UiKit.Fg, 8f, 0f, w - 16f, 110f, TextAnchor.MiddleCenter, on);
                UiKit.Tappable(b, () => { _app.Sfx.Tap(); d.friendGames = n; _app.Save.Save(); _app.Friend(); });
            }
            Btn(c, "Create", T("Create the challenge"), true, X, y + 264f, W, 124f, () => _app.Run(_app.Friends.HostAsync));
            Btn(c, "Join", T("I have a code"), false, X, y + 404f, W, 110f, () => _app.Run(_app.Friends.JoinAsync));
        }

        public static string GamesText(int n) { return n == 1 ? T("Single game") : T("Best of {0}", n); }

        void FriendSwitch(Transform c, string name, string title, bool on, float y, Action flip)
        {
            var row = MenuRow(c, name, title, "", UiKit.Muted, y, () => { flip(); _app.Save.Save(); _app.Friend(); });
            SwitchMark(row, on);
        }
    }
}
