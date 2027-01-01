using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Catena4.Backend;
using Catena4.Core;

namespace Catena4.EditorTools
{
    /// <summary>Un amico finto per le prove della sfida: una stanza in memoria con le stesse condizioni delle regole vere e un secondo telefono che gioca con il suo motore.</summary>
    public sealed class FakeFriend
    {
        /// <summary>La stanza nel server: mosse, chiusure e abbandono si scrivono una volta sola.</summary>
        public sealed class Server
        {
            public Dictionary<string, object> Data; public string Code; public int Seed; public RoomRules Rules; public readonly List<Side> Sides = new List<Side>();

            public Server(string code, int seed, RoomRules rules)
            {
                Code = code; Seed = seed; Rules = rules;
                Data = new Dictionary<string, object> { { "host", Person("Anna") }, { "on", new Dictionary<string, object>() } };
            }
            public static Dictionary<string, object> Person(string name) { return new Dictionary<string, object> { { "uid", "x" }, { "name", name } }; }

            public object Get(string path)
            {
                object at = Data;
                foreach (string k in path.Split('/')) { var m = at as Dictionary<string, object>; if (m == null || !m.TryGetValue(k, out at)) return null; }
                return at;
            }

            public bool Put(string path, object value)
            {
                if (Data == null) return false;
                bool move = path.Contains("/moves/"), end = path.EndsWith("/end"); var p = path.Split('/');
                if ((move || end || path == "left") && Get(path) != null) return false;
                if (move && (Get("left") != null || Get(p[0] + "/" + p[1] + "/end") != null)) return false;
                if (end && Get(p[0] + "/" + p[1] + "/moves/" + ((Dictionary<string, object>)value)["p"]) != null) return false;
                var at = Data;
                for (int i = 0; i < p.Length - 1; i++) { object next; if (!at.TryGetValue(p[i], out next)) at[p[i]] = next = new Dictionary<string, object>(); at = (Dictionary<string, object>)next; }
                at[p[p.Length - 1]] = value; Tell(); return true;
            }

            public void Tell() { foreach (var s in Sides.ToArray()) s.Hear(Data == null ? null : (Dictionary<string, object>)Copy(Data)); }
            /// <summary>I numeri arrivano come long, come da Firebase.</summary>
            static object Copy(object o) { var m = o as Dictionary<string, object>; return m != null ? m.ToDictionary(k => k.Key, k => Copy(k.Value)) : o is int ? (long)(int)o : o; }
        }

        public sealed class Side : Room
        {
            readonly Server _s;
            public Side(Server s, bool host) { _s = s; Host = host; Code = s.Code; Rules = s.Rules; Seed = s.Seed; s.Sides.Add(this); s.Put("on/" + Me, true); }
            public void Hear(Dictionary<string, object> d) { Received(d); }
            public void Net(bool on) { Connected = on; }
            protected override Task<bool> PutAsync(string path, object value) { return Task.FromResult(_s.Put(path, value)); }
            protected override void Delete() { _s.Data = null; _s.Tell(); }
            protected override void Stop() { _s.Sides.Remove(this); }
        }

        public readonly Server S; public Side App, Me; public MatchEngine Engine;
        public bool WantsNext = true, Plays = true; public double Left = 60; public int Game = -1;
        readonly Random _rnd = new Random(5);

        public FakeFriend(RoomRules rules, bool appHosts, int seed)
        {
            S = new Server("ABC234", seed, rules);
            App = null;
            if (!appHosts) { Join("Marco"); Me = new Side(S, true); App = new Side(S, false); } else App = new Side(S, true);
        }

        void Join(string name) { S.Data["guest"] = Server.Person(name); S.Tell(); }
        /// <summary>L'amico inserisce il codice.</summary>
        public void Enter() { Join("Giulia"); Me = new Side(S, false); }

        /// <summary>Da chiamare spesso: e' il telefono dell'amico.</summary>
        public void Tick()
        {
            if (Me == null || S.Data == null || S.Get("left") != null) return;
            if (Engine == null || Engine.Over || S.Get("games/g" + Game + "/end") != null)
            {
                if (WantsNext && Equals(S.Get("ready/" + Me.Me) ?? 0, Game + 1)) Me.Ready(Game + 2);
                if (Me.FoeReady < Game + 2 || !Equals(S.Get("ready/" + Me.Me), Game + 2)) return;
                Game++; Left = 60; Engine = new MatchEngine(Friendly.Plan(Me.Rules, Friendly.HostStarts(Me.Seed, Game) == Me.Host), Friendly.GameSeed(Me.Seed, Game)); return;
            }
            int col; double left;
            if (Engine.Turn == Piece.Ai) { if (Me.FoeMove(Game, Engine.Ply, out col, out left)) Engine.Play(col, SpecialKind.None); return; }
            if (!Plays) return;
            do col = _rnd.Next(7); while (Engine.S.H[col] >= 6);
            int ply = Engine.Ply; Left += 7; Engine.Play(col, SpecialKind.None); Me.Move(Game, ply, col, Left);
        }

        /// <summary>Le due tavole sono la stessa partita vista dai due lati?</summary>
        public bool Same(MatchEngine app)
        {
            if (app.Ply != Engine.Ply || app.S.G != Engine.S.G) return false;
            for (int i = 0; i < 42; i++) { int p = app.S.Cells[i], q = Engine.S.Cells[i]; if ((p == Piece.Hum ? Piece.Ai : p == Piece.Ai ? Piece.Hum : p) != q) return false; }
            return true;
        }
    }
}
