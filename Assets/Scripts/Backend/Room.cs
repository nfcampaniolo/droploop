using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Catena4.Core;

namespace Catena4.Backend
{
    public enum RoomError { NotFound, Full, Own, Version, Network }
    public sealed class RoomException : Exception
    {
        public readonly RoomError Error;
        public RoomException(RoomError error) : base("stanza: " + error) { Error = error; }
    }

    /// <summary>Perche' una partita con un amico si e' chiusa prima della fine sulla tavola.</summary>
    public enum RoomCut { None, FoeLeft, MeLeft, FoeTime, MeTime, Lost }

    /// <summary>
    /// La stanza di una sfida con un amico, vista da uno dei due telefoni: «h» chi l'ha creata, «g» chi e' entrato con il codice.
    /// Dati in rooms/{codice}, regole in firebase/database.rules.json. Mosse e chiusure si scrivono una volta sola e fa fede il server.
    /// Qui c'e' la logica; chi eredita sa solo leggere (Received) e scrivere (PutAsync).
    /// </summary>
    public abstract class Room
    {
        /// <summary>Dopo quanti secondi senza collegamento l'altro ha abbandonato (il server ne chiede almeno 25), e dopo quanti ci si arrende da scollegati.</summary>
        public static double AwaySeconds = 30.0, LostSeconds = 60.0;

        public string Code { get; protected set; }
        public bool Host { get; protected set; }
        public RoomRules Rules { get; protected set; }
        public int Seed { get; protected set; }
        public string Me { get { return Host ? "h" : "g"; } }
        public string Foe { get { return Host ? "g" : "h"; } }

        Dictionary<string, object> _data;
        bool _loaded, _broken, _claiming, _connected = true;
        readonly Stopwatch _foeAway = new Stopwatch(), _meAway = new Stopwatch(), _sinceClaim = Stopwatch.StartNew();

        protected abstract Task<bool> PutAsync(string path, object value);      // false se il server rifiuta; senza rete resta in attesa
        protected abstract void Delete();
        protected abstract void Stop();

        /// <summary>La stanza com'e' adesso; null se non c'e' piu'.</summary>
        protected void Received(Dictionary<string, object> data)
        {
            _data = data; if (data != null) _loaded = true;
            bool here = !FoeJoined || Get("on/" + Foe) is bool;
            if (here) _foeAway.Reset(); else if (!_foeAway.IsRunning) _foeAway.Start();
        }

        protected void Broken() { _broken = true; }

        public bool Connected
        {
            get { return _connected; }
            protected set { _connected = value; if (value) _meAway.Reset(); else if (!_meAway.IsRunning) _meAway.Start(); }
        }

        object Get(string path)
        {
            object at = _data;
            foreach (string key in path.Split('/'))
            {
                var map = at as Dictionary<string, object>;
                if (map == null || !map.TryGetValue(key, out at)) return null;
            }
            return at;
        }
        static int Int(object o, int otherwise) { return o is long ? (int)(long)o : o is int ? (int)o : o is double ? (int)(double)o : otherwise; }

        public bool FoeJoined { get { return Get((Host ? "guest" : "host") + "/uid") != null; } }
        /// <summary>Il nome dell'altro; vuoto se non rispetta le regole dei nickname (viene da un altro telefono: non ci si fida).</summary>
        public string FoeName
        {
            get { string n = Nickname.Clean(Get((Host ? "guest" : "host") + "/name") as string); return Nickname.Check(n) == NickCheck.Ok ? n : ""; }
        }
        public bool FoeHere { get { return !_foeAway.IsRunning; } }
        public int FoeReady { get { return Int(Get("ready/" + Foe), 0); } }

        /// <summary>La mossa numero `ply` della partita, se e' dell'altro ed e' arrivata. `left`: i secondi che gli restano.</summary>
        public bool FoeMove(int game, int ply, out int col, out double left)
        {
            string at = "games/g" + game + "/moves/" + Key(ply);
            col = Int(Get(at + "/c"), -1); left = Int(Get(at + "/l"), 0) / 1000.0;
            return Get(at + "/s") as string == Foe && col >= 0;
        }

        static string Key(int ply) { return "m" + ply.ToString("00"); }

        /// <summary>game &lt; 0: tra una partita e l'altra.</summary>
        public RoomCut Cut(int game)
        {
            string left = _claiming ? null : Get("left") as string;
            if (left == Foe || (_loaded && _data == null)) return RoomCut.FoeLeft;
            if (left == Me) return RoomCut.MeLeft;
            string late = game < 0 || _claiming ? null : Get("games/g" + game + "/end/s") as string;
            if (late == Foe) return RoomCut.FoeTime;
            if (late == Me) return RoomCut.MeTime;
            return _broken || _meAway.Elapsed.TotalSeconds > LostSeconds ? RoomCut.Lost : RoomCut.None;
        }

        // ---- cio' che scrive questo telefono ----

        public void Ready(int game) { Send("ready/" + Me, game); }

        public void Move(int game, int ply, int col, double left)
        {
            Send("games/g" + game + "/moves/" + Key(ply), new Dictionary<string, object> { { "s", Me }, { "c", col }, { "l", (int)(Math.Max(0.0, left) * 1000.0) } });
        }

        /// <summary>Il mio tempo e' finito.</summary>
        public void TimeUp(int game, int ply) { Send("games/g" + game + "/end", End(Me, ply)); }
        static Dictionary<string, object> End(string side, int ply) { return new Dictionary<string, object> { { "s", side }, { "p", Key(ply) } }; }

        /// <summary>L'altro non gioca da troppo: si chiede al server di chiudere. Se intanto la mossa e' arrivata, il server dice di no.</summary>
        public void ClaimTime(int game, int ply) { Claim("games/g" + game + "/end", End(Foe, ply)); }

        /// <summary>Da chiamare spesso: se l'altro e' scollegato da troppo, ha abbandonato.</summary>
        public void Watch() { if (_foeAway.Elapsed.TotalSeconds > AwaySeconds) Claim("left", Foe); }

        async void Claim(string path, object value)
        {
            if (_claiming || !_connected || _sinceClaim.Elapsed.TotalSeconds < 3.0) return;
            _claiming = true; _sinceClaim.Restart();
            try { await PutAsync(path, value); }        // finche' il server non risponde non vale
            finally { _claiming = false; }
        }

        async void Send(string path, object value)
        {
            bool ok = await PutAsync(path, value);
            if (!ok && Cut(-1) == RoomCut.None && !path.Contains("/moves/") && !path.Contains("/end")) _broken = true;
        }

        /// <summary>Si esce. Chi esce per ultimo cancella la stanza.</summary>
        public void Leave()
        {
            if (_data == null || !FoeJoined || Get("left") != null) Delete(); else Send("left", Me);
            Stop();
        }
    }
}
