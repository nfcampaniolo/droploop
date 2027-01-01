using System;
using System.Text;

namespace Catena4.Core
{
    /// <summary>Le scelte di chi crea la sfida con un amico.</summary>
    public sealed class RoomRules
    {
        public bool Gravity, Intruder;
        public int Games = 1;          // al meglio di 1, 3 o 5
    }

    /// <summary>
    /// Sfida con un amico. I due telefoni giocano la stessa partita senza mandarsi la tavola: dallo stesso seme nascono gli stessi eventi e ognuno
    /// vede se stesso come Piece.Hum. Per questo ogni scelta a caso deve venire dal seme e non dipendere dal colore (e' verificato nei test).
    /// </summary>
    public static class Friendly
    {
        /// <summary>Cambia quando due versioni del gioco non darebbero piu' la stessa partita.</summary>
        public const int Version = 1;
        public const int CodeLength = 6;
        const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";      // senza 0, O, 1 e I: si detta a voce

        public static string NewCode(Random rnd)
        {
            var c = new char[CodeLength];
            for (int i = 0; i < c.Length; i++) c[i] = Alphabet[rnd.Next(Alphabet.Length)];
            return new string(c);
        }

        /// <summary>Il codice come lo scrive una persona: minuscole, spazi e trattini non contano.</summary>
        public static string CleanCode(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") if (c != ' ' && c != '-') sb.Append(char.ToUpperInvariant(c));
            return sb.ToString();
        }

        public static bool IsCode(string s)
        {
            if (s == null || s.Length != CodeLength) return false;
            foreach (char c in s) if (Alphabet.IndexOf(c) < 0) return false;
            return true;
        }

        /// <summary>Chi comincia la prima partita lo decide il seme, poi si alterna.</summary>
        public static bool HostStarts(int seed, int game) { return ((seed & 1) + game) % 2 == 0; }

        public static int GameSeed(int seed, int game) { return unchecked(seed + game * 7919); }

        /// <summary>Stesso orologio di dropLoop; solo gli eventi scelti, mai il Turbo.</summary>
        public static LevelPlan Plan(RoomRules r, bool meFirst)
        {
            return new LevelPlan
            {
                HumanFirst = meFirst, TotalSeconds = Progression.StartSeconds, Increment = Progression.MoveSeconds,
                Events = !r.Gravity && !r.Intruder ? null : new EventRules { ChancePerPly = 0.15, MaxEvents = 2, Gravity = r.Gravity, Intruder = r.Intruder, Turbo = false },
            };
        }
    }

    /// <summary>
    /// Il conto di una sfida al meglio di N. Una patta non da' punti; dopo N partite vince chi e' avanti e, in parita', si gioca ancora, al massimo altre due volte.
    /// La partita singola puo' finire patta.
    /// </summary>
    public sealed class Series
    {
        public readonly int Games;
        public int Mine, Theirs, Played;
        public Series(int games) { Games = games; }

        public void Add(MatchResult r)
        {
            Played++;
            if (r == MatchResult.Win) Mine++; else if (r != MatchResult.Draw) Theirs++;
        }

        public bool Over
        {
            get
            {
                if (Mine > Games / 2 || Theirs > Games / 2) return true;
                if (Played < Games) return false;
                return Games == 1 || Mine != Theirs || Played >= Games + 2;
            }
        }

        public MatchResult Result { get { return Mine > Theirs ? MatchResult.Win : Mine < Theirs ? MatchResult.Loss : MatchResult.Draw; } }
    }
}
