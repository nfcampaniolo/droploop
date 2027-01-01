using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Catena4.Backend;
using Catena4.Core;
using static Catena4.Core.Loc;

namespace Catena4.Game
{
    /// <summary>
    /// La sfida con un amico: stanza con codice, una o piu' partite, rivincita. E' l'unica modalita' che ha bisogno della rete.
    /// Non tocca progressi, gemme o record: tra amici si potrebbero regalare. Comunque si esca (Indietro, Home, errore) la stanza si lascia nel finally.
    /// </summary>
    public sealed class FriendFlow
    {
        const float NextSeconds = 20f;      // tra due partite della stessa sfida si va avanti da soli
        readonly App _app;
        public FriendFlow(App app) { _app = app; }

        string Nick { get { return _app.Save.Data.nick; } }

        // ================================================================ stanza

        public async Task HostAsync(CancellationToken ct)
        {
            if (!await ReadyAsync(ct)) return;
            var d = _app.Save.Data; Room room;
            try { room = await _app.Backend.CreateRoomAsync(new RoomRules { Gravity = !d.friendNoGravity, Intruder = !d.friendNoIntruder, Games = d.friendGames }, Nick); }
            catch (RoomException e) { _app.Toast(ErrorText(e.Error)); return; }
            await InRoomAsync(room, async () =>
            {
                while (!room.FoeJoined)
                {
                    string r = await _app.NewSheet().Title(T("Challenge ready"), UiKit.Fg).Text(T("Give this code to your friend:"))
                        .Space(130f, (box, w) => UiKit.At(UiKit.MakeLabel(box, "Code", Spaced(room.Code), 92, UiKit.Me, TextAnchor.MiddleCenter, FontStyle.Bold), 0f, 0f, w, 130f))
                        .Text(T("Waiting for your friend…")).Button("share", T("Share the code"), true).Button("close", T("Cancel"), false)
                        .ShowUntilAsync(() => room.FoeJoined, ct);
                    if (r == "share") _app.Share(T("I challenge you on DropLooP! Tap Friend, then enter the code {0}", room.Code));
                    if (r == "close") { _app.Friend(); return; }
                }
                await PlayAsync(room, ct);
            }, ct);
        }

        static string Spaced(string code) { return code.Substring(0, 3) + " " + code.Substring(3); }

        public async Task JoinAsync(CancellationToken ct)
        {
            if (!await ReadyAsync(ct)) return;
            string typed = "", wrong = null; Room room = null;
            while (room == null)
            {
                InputField field; Text hint;
                var sheet = _app.NewSheet().Title(T("Your friend's code"), UiKit.Fg).Field("CodeField", typed, Friendly.CodeLength + 2, out field)
                    .Hint(wrong ?? T("Six letters or numbers."), out hint).Button("join", T("Play"), true).Button("close", T("Cancel"), false);
                if (wrong != null) hint.color = UiKit.Red;
                sheet.Guard(id =>
                {
                    if (id != "join" || Friendly.IsCode(Friendly.CleanCode(field.text))) return true;
                    hint.text = T("Six letters or numbers."); hint.color = UiKit.Red; return false;
                });
                if (await sheet.ShowAsync(ct) != "join") return;
                typed = Friendly.CleanCode(field.text);
                try { room = await _app.Backend.JoinRoomAsync(typed, Nick); }
                catch (RoomException e) { ct.ThrowIfCancellationRequested(); wrong = ErrorText(e.Error); }
            }
            await InRoomAsync(room, () => PlayAsync(room, ct), ct);
        }

        async Task<bool> ReadyAsync(CancellationToken ct)
        {
            await _app.EnsureNickAsync(ct);
            if (!_app.Backend.Online) { _app.Toast(T("You need a connection to play with a friend")); return false; }
            string last = _app.Save.Data.lastRoom;
            if (!string.IsNullOrEmpty(last)) { _app.Save.Data.lastRoom = ""; _app.Save.Save(); _ = _app.Backend.DropRoomAsync(last); }      // rimasta da una chiusura improvvisa
            return true;
        }

        async Task InRoomAsync(Room room, Func<Task> play, CancellationToken ct)
        {
            try
            {
                _app.Save.Data.lastRoom = room.Code; _app.Save.Save();
                ct.ThrowIfCancellationRequested();                    // intanto si e' andati altrove
                await play();
            }
            finally { room.Leave(); _app.Save.Data.lastRoom = ""; _app.Save.Save(); }
        }

        static string ErrorText(RoomError e)
        {
            switch (e)
            {
                case RoomError.NotFound: return T("No challenge with this code.");
                case RoomError.Full: return T("Two players are already in.");
                case RoomError.Own: return T("This is your own code: give it to your friend.");
                case RoomError.Version: return T("You and your friend need the same version of the game.");
                default: return T("No connection. Try again later.");
            }
        }

        // ================================================================ sfida

        async Task PlayAsync(Room room, CancellationToken ct)
        {
            string foe = room.FoeName == "" ? T("Opponent") : room.FoeName;
            _app.ShowMatch(_app.Friend); Title(room, foe, new Series(room.Rules.Games)); _app.Match.Board.SetState(new State(), Skin.From(_app.Prog));
            int game = 0;
            while (true)
            {
                var series = new Series(room.Rules.Games); MatchEngine engine = null; var last = new MatchOutcome(); int from = game;
                while (!series.Over)
                {
                    last.Cut = await MeetAsync(room, foe, series, last, game, ct);
                    if (last.Cut != RoomCut.None) { last.Result = last.Cut == RoomCut.FoeLeft ? MatchResult.Win : MatchResult.Loss; break; }
                    engine = new MatchEngine(Friendly.Plan(room.Rules, Friendly.HostStarts(room.Seed, game) == room.Host), Friendly.GameSeed(room.Seed, game));
                    Title(room, foe, series);
                    _app.Log("friend_game", "games", room.Rules.Games);
                    last = await _app.Match.PlayAsync(new MatchConfig
                    {
                        Engine = engine, Seconds = engine.Plan.TotalSeconds, Increment = engine.Plan.Increment, ConfirmExit = true, OnlyBest = true, Room = room, Game = game,
                    }, ct);
                    if (last.Abandoned) { _app.Friend(); return; }
                    if (last.Cut != RoomCut.None) { if (last.Result == MatchResult.Win) _app.Sfx.Win(); else _app.Sfx.Lose(); }
                    game++;
                    if (last.Cut != RoomCut.None && last.Cut != RoomCut.FoeTime && last.Cut != RoomCut.MeTime) break;       // abbandono: finisce la sfida, non solo la partita
                    series.Add(last.Result);
                }
                if (!await EndAsync(room, foe, series, last, engine, game > from, game, ct)) { _app.Friend(); return; }
            }
        }

        void Title(Room room, string foe, Series s)
        {
            string goal = Pages.GamesText(room.Rules.Games) + (room.Rules.Games > 1 ? "  ·  " + s.Mine + " – " + s.Theirs : "");
            _app.Match.Setup(foe, goal, "", -1, Progression.StartSeconds);
        }

        /// <summary>Ci si aspetta prima di ogni partita: l'orologio parte solo quando ci sono tutti e due.</summary>
        async Task<RoomCut> MeetAsync(Room room, string foe, Series series, MatchOutcome last, int game, CancellationToken ct)
        {
            Action stay = () => { }, back = null;
            if (series.Played > 0)
            {
                back = _app.SwapBack(stay);                           // a sfida aperta Indietro non deve farla perdere per sbaglio
                float until = Time.realtimeSinceStartup + NextSeconds;
                await Score(_app.NewSheet().Title(ResultText(last.Result), ColorOf(last.Result)), foe, series, last).Button("next", T("Next game"), true)
                    .ShowUntilAsync(() => Time.realtimeSinceStartup > until || Closed(room), ct);
            }
            room.Ready(game + 1);
            string r = null;
            if (!Met(room, game)) r = await _app.NewSheet().Title(T("Waiting for {0}…", foe), UiKit.Fg).Button("leave", T("Leave"), false).ShowUntilAsync(() => Met(room, game), ct);
            if (back != null) _app.RestoreBack(stay, back);
            if (r == "leave") { _app.Friend(); ct.ThrowIfCancellationRequested(); }
            return room.Cut(-1);
        }

        static bool Met(Room room, int game) { return room.FoeReady > game || Closed(room); }
        static bool Closed(Room room) { room.Watch(); return room.Cut(-1) != RoomCut.None; }

        /// <summary>Il risultato della sfida. Ritorna true se si gioca la rivincita.</summary>
        async Task<bool> EndAsync(Room room, string foe, Series series, MatchOutcome last, MatchEngine engine, bool started, int played, CancellationToken ct)
        {
            bool cut = last.Cut == RoomCut.FoeLeft || last.Cut == RoomCut.MeLeft || last.Cut == RoomCut.Lost; var result = cut ? last.Result : series.Result;
            if (started) _app.Log("friend_end", "result", result.ToString(), "cut", last.Cut.ToString());
            while (true)
            {
                bool gone = Closed(room), wants = room.FoeReady > played;      // puo' averla chiesta anche prima che qui finisse l'animazione
                var s = _app.NewSheet();
                if (!started) s.Title(last.Cut == RoomCut.FoeLeft ? T("{0} has left", foe) : T("Connection lost"), UiKit.Fg);
                else
                {
                    Score(s.Title(ResultText(result), ColorOf(result)), foe, series, last);
                    if (gone && !cut) s.Text(T("{0} has left", foe)); else if (wants) s.Text(T("{0} wants a rematch", foe), UiKit.Me, 36);
                }
                if (!gone) s.Button("again", T("Rematch"), true);
                if (engine != null && engine.History.Count > 0) s.Button("review", T("Review"), false);
                s.Button("back", T("Done"), gone);
                string r = await s.Peek().ShowUntilAsync(() => Closed(room) != gone || room.FoeReady > played != wants, ct);
                if (r == "again") return true;
                if (r == "back") return false;
                if (r == "review") { _app.Log("review_open"); await ReviewScreen.ShowAsync(_app, engine.History, false, ct); }
            }
        }

        static Sheet Score(Sheet s, string foe, Series series, MatchOutcome last)
        {
            string why = CutText(last.Cut, foe); if (why != null) s.Text(why);
            bool left = last.Cut == RoomCut.FoeLeft || last.Cut == RoomCut.MeLeft || last.Cut == RoomCut.Lost;      // decide l'abbandono, non il punteggio
            return series.Games == 1 || left ? s : s.Row(T("You"), series.Mine.ToString(), UiKit.Me, true).Row(foe, series.Theirs.ToString(), UiKit.Opp, true);
        }

        static string CutText(RoomCut c, string foe)
        {
            switch (c)
            {
                case RoomCut.FoeLeft: return T("{0} has left", foe);
                case RoomCut.FoeTime: return T("{0} ran out of time", foe);
                case RoomCut.MeTime: return T("You ran out of time");
                case RoomCut.MeLeft: case RoomCut.Lost: return T("Connection lost");
                default: return null;
            }
        }

        static string ResultText(MatchResult r) { return r == MatchResult.Win ? T("Victory") : r == MatchResult.Draw ? T("Draw") : T("Defeat"); }
        static Color ColorOf(MatchResult r) { return r == MatchResult.Win ? UiKit.Me : r == MatchResult.Draw ? UiKit.Fg : UiKit.Red; }
    }
}
