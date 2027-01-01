#if CATENA_FIREBASE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Database;
using Catena4.Core;

namespace Catena4.Backend
{
    /// <summary>Una stanza nel Realtime Database: un ascolto su tutta la stanza, che e' piccola, e scritture sui singoli campi.</summary>
    public sealed class FirebaseRoom : Room
    {
        /// <summary>Indirizzo del database delle sfide; vuoto: quello predefinito, scritto in google-services.json.</summary>
        const string Url = "";
        const int ReplyMs = 8000;

        static FirebaseDatabase Db { get { return Url == "" ? FirebaseDatabase.DefaultInstance : FirebaseDatabase.GetInstance(FirebaseApp.DefaultInstance, Url); } }
        static DatabaseReference At(string code) { return Db.GetReference("rooms").Child(code); }

        readonly DatabaseReference _at, _link;

        FirebaseRoom(string code, bool host, RoomRules rules, int seed)
        {
            Code = code; Host = host; Rules = rules; Seed = seed;
            _at = At(code); _link = Db.GetReference(".info/connected");
            _at.ValueChanged += OnRoom; _link.ValueChanged += OnLink;
        }

        public static async Task<Room> CreateAsync(RoomRules rules, string uid, string nick)
        {
            var rnd = new Random();
            for (int i = 0; i < 4; i++)
            {
                string code = Friendly.NewCode(rnd); int seed = rnd.Next(1, int.MaxValue);
                var data = new Dictionary<string, object>
                {
                    { "v", Friendly.Version }, { "at", ServerValue.Timestamp }, { "seed", seed },
                    { "host", new Dictionary<string, object> { { "uid", uid }, { "name", nick } } },
                    { "rules", new Dictionary<string, object> { { "g", rules.Gravity }, { "i", rules.Intruder }, { "n", rules.Games } } },
                };
                if (await InTime(At(code).SetValueAsync(data))) return new FirebaseRoom(code, true, rules, seed);      // rifiutato: il codice e' occupato, se ne prova un altro
            }
            throw new RoomException(RoomError.Network);
        }

        public static async Task<Room> JoinAsync(string code, string uid, string nick)
        {
            Task<DataSnapshot> get = At(code).GetValueAsync();
            if (!await InTime(get)) throw new RoomException(RoomError.Full);           // la legge solo chi ci gioca: il posto e' gia' preso
            DataSnapshot room = get.Result;
            if (!room.Exists || room.Child("left").Exists) throw new RoomException(RoomError.NotFound);
            if (Convert.ToInt32(room.Child("v").Value) != Friendly.Version) throw new RoomException(RoomError.Version);
            if (room.Child("host/uid").Value as string == uid) throw new RoomException(RoomError.Own);
            var rules = new RoomRules { Gravity = true.Equals(room.Child("rules/g").Value), Intruder = true.Equals(room.Child("rules/i").Value), Games = Convert.ToInt32(room.Child("rules/n").Value) };
            int seed = Convert.ToInt32(room.Child("seed").Value);
            if (!await InTime(At(code).Child("guest").SetValueAsync(new Dictionary<string, object> { { "uid", uid }, { "name", nick } }))) throw new RoomException(RoomError.Full);
            return new FirebaseRoom(code, false, rules, seed);
        }

        public static async Task DropAsync(string code)
        {
            try { await InTime(At(code).RemoveValueAsync()); } catch (Exception) { }
        }

        /// <summary>true fatto, false rifiutato dalle regole.</summary>
        static async Task<bool> Done(Task task)
        {
            try { await task; return true; }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Stanza: " + e.Message); return false; }
        }

        static async Task<bool> InTime(Task task)
        {
            Task<bool> done = Done(task);
            if (await Task.WhenAny(done, Task.Delay(ReplyMs)) != done) { Db.PurgeOutstandingWrites(); throw new RoomException(RoomError.Network); }
            return done.Result;
        }

        void OnRoom(object sender, ValueChangedEventArgs e)
        {
            if (e.DatabaseError != null) { UnityEngine.Debug.LogWarning("Stanza: " + e.DatabaseError.Message); Broken(); return; }
            Received(e.Snapshot.Value as Dictionary<string, object>);
        }

        /// <summary>A ogni collegamento, anche dopo una caduta: «ci sono», e il server scrivera' da solo quando non ci saro' piu'.</summary>
        async void OnLink(object sender, ValueChangedEventArgs e)
        {
            if (e.DatabaseError != null) return;
            Connected = true.Equals(e.Snapshot.Value);
            if (!Connected) return;
            DatabaseReference on = _at.Child("on/" + Me);
            await Done(on.OnDisconnect().SetValue(ServerValue.Timestamp));
            await Done(on.SetValueAsync(true));
        }

        protected override Task<bool> PutAsync(string path, object value) { return Done(_at.Child(path).SetValueAsync(value)); }
        protected override void Delete() { _ = Done(_at.RemoveValueAsync()); }
        protected override void Stop() { _at.ValueChanged -= OnRoom; _link.ValueChanged -= OnLink; _ = Done(_at.Child("on/" + Me).OnDisconnect().Cancel()); }
    }
}
#endif
