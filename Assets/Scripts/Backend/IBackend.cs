using System.Collections.Generic;
using System.Threading.Tasks;
using Catena4.Core;

namespace Catena4.Backend
{
    public struct ScoreEntry
    {
        public string Name;
        public string Tag;     // distingue due nomi uguali (Nickname.Tag)
        public int Score;
        public int Levels;     // livelli superati: quello raggiunto e' uno in piu'
        public bool Me;
        public object Cursor;  // da qui riparte la pagina dopo (solo il backend sa cos'e')
    }

    public enum SignInResult
    {
        Cancelled,
        Linked,      // l'account Google si e' aggiunto a quello del telefono: stesso UserId, stessi dati
        Switched,    // quell'account Google aveva gia' un giocatore: ora UserId e' il suo
    }

    /// <summary>Esito di un salvataggio: scritto (Rev), oppure fermato perche' un altro telefono ha scritto dopo l'ultima volta (Other, il suo documento).</summary>
    public struct SaveReply { public int Rev; public Dictionary<string, object> Other; }

    /// <summary>
    /// Tutto ciò che il gioco chiede al "mondo online". Ha due implementazioni:
    /// OfflineBackend (sempre presente) e FirebaseBackend (attivo con CATENA_FIREBASE).
    /// </summary>
    public interface IBackend
    {
        /// <summary>Collegati adesso. Cambia durante il gioco: senza rete si gioca lo stesso e si sincronizza al ritorno.</summary>
        bool Online { get; }
        /// <summary>Vuoto finche' non ci si e' collegati la prima volta.</summary>
        string UserId { get; }
        /// <summary>Si collega, o si ricollega. Si puo' richiamare quando si vuole.</summary>
        Task InitAsync();

        // ---- account ----
        /// <summary>Su questo telefono si puo' accedere con Google?</summary>
        bool CanSignIn { get; }
        /// <summary>false: account anonimo.</summary>
        bool SignedIn { get; }
        string Email { get; }
        Task<SignInResult> SignInAsync();
        /// <summary>Esce e ricomincia con un account anonimo nuovo.</summary>
        Task SignOutAsync();
        /// <summary>Elimina dati, punteggio e account, poi ricomincia con uno anonimo nuovo. false se il giocatore ha annullato la conferma di Google.</summary>
        Task<bool> DeleteAccountAsync();

        /// <summary>JSON con le regole di bilanciamento da Remote Config, oppure null/vuoto.</summary>
        Task<string> FetchRulesJsonAsync();
        /// <summary>I due record del giocatore, indipendenti tra loro (possono venire da serie diverse).</summary>
        Task SubmitScoreAsync(string nick, int bestScore, int bestLevels);
        /// <summary>Toglie il giocatore dalla classifica (i record non possono scendere: per abbassarli si riparte da zero).</summary>
        Task DeleteScoreAsync();
        /// <summary>Riscrive per intero il documento privato del giocatore (UserDoc), se dopo la revisione `rev` non l'ha scritto un telefono diverso da `device`.</summary>
        Task<SaveReply> SaveUserAsync(Dictionary<string, object> doc, string device, int rev);
        /// <summary>Il documento privato del giocatore; null se non c'e'.</summary>
        Task<Dictionary<string, object>> LoadUserAsync();
        /// <summary>Una pagina della classifica, dal primo oppure da dopo `after` (Cursor dell'ultima riga). A pari dato principale conta l'altro.</summary>
        Task<List<ScoreEntry>> TopScoresAsync(int count, bool byLevel, object after);
        /// <summary>Il giocatore e fino a `above` righe subito sopra di lui, in ordine: l'ultima e' la sua. Vuota se non e' in classifica.</summary>
        Task<List<ScoreEntry>> AroundMeAsync(int above, bool byLevel);
        /// <summary>La posizione di chi ha questi record (da 1); 0 se non si sa.</summary>
        Task<int> RankAsync(int bestScore, int bestLevels, bool byLevel);
        // ---- sfide con un amico (RoomException se non si puo') ----
        Task<Room> CreateRoomAsync(RoomRules rules, string nick);
        Task<Room> JoinRoomAsync(string code, string nick);
        /// <summary>Cancella una stanza rimasta da una sfida interrotta. Non da' errori.</summary>
        Task DropRoomAsync(string code);
        void LogEvent(string name, Dictionary<string, object> parameters);
    }
}
