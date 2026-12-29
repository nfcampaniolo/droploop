using System;
using System.Collections.Generic;
using System.Text;

namespace Catena4.Core
{
    /// <summary>Catena di mosse buone: Migliore e Brillante la allungano, Buona la tiene, Imprecisione e Svista la spezzano.</summary>
    public static class Combo
    {
        public const int MaxChain = 10;
        public static double Multiplier(int chain) { return 1.0 + 0.1 * Math.Min(chain, MaxChain); }
        public static int Next(int chain, MoveClass c)
        {
            if (c == MoveClass.Brillante || c == MoveClass.Migliore) return chain + 1;
            if (c == MoveClass.Buona) return chain;
            return 0;
        }
        /// <summary>Lunghezza attuale della catena dopo le mosse date (serve alla UI per tono del suono e contatore).</summary>
        public static int Chain(IList<MoveClass> moves) { int c = 0; foreach (var m in moves) c = Next(c, m); return c; }
    }

    /// <summary>Problema del giorno: lo stesso per tutti, piu' difficile con l'avanzare della settimana. Il giorno e' un numero (giorni dal 2026-01-01, data locale).</summary>
    public static class Daily
    {
        static readonly DateTime Epoch = new DateTime(2026, 1, 1);
        // lunedi' ... domenica
        static readonly int[] TierByWeekday = { 3, 4, 5, 6, 7, 8, 9 };

        public static int DayNumber(DateTime localDate) { return (int)(localDate.Date - Epoch).TotalDays; }
        public static DateTime DateOf(int day) { return Epoch.AddDays(day); }
        static int Weekday(int day) { return ((int)DateOf(day).DayOfWeek + 6) % 7; }   // 0 = lunedi'

        public static int TierOf(int day) { return TierByWeekday[Weekday(day)]; }

        /// <summary>Indice nel vettore dei problemi: deterministico, uguale per tutti, tra quelli del livello del giorno.</summary>
        public static int PuzzleIndex(PuzzleEntry[] puzzles, int day)
        {
            int tier = TierOf(day);
            var idx = new List<int>();
            for (int i = 0; i < puzzles.Length; i++) if (puzzles[i].t == tier) idx.Add(i);
            if (idx.Count == 0) return Math.Abs(day) % puzzles.Length;
            uint h = (uint)day * 2654435761u + 0x9E3779B9u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return idx[(int)(h % (uint)idx.Count)];
        }

        static string Square(MoveClass c)
        {
            switch (c)
            {
                case MoveClass.Brillante: return "\U0001F7E6";   // blu
                case MoveClass.Migliore: return "\U0001F7E9";    // verde
                case MoveClass.Buona: return "\U0001F7E8";       // giallo
                case MoveClass.Imprecisione: return "\U0001F7E7"; // arancio
                default: return "\U0001F7E5";                    // rosso
            }
        }

        /// <summary>Testo da condividere, senza spoiler (solo i colori dei voti).</summary>
        public static string ShareText(int day, IList<MoveClass> moves, bool solved, int stars, int streak)
        {
            var sb = new StringBuilder();
            sb.Append("DropLooP · ").Append(Loc.T("Puzzle #{0}", day + 1)).Append(solved ? "  " + new string('★', stars) + new string('☆', 3 - stars) : "  ✖").Append('\n');
            foreach (var m in moves) sb.Append(Square(m));
            if (streak > 1) sb.Append("\n\U0001F525 ").Append(Loc.T("{0} days in a row", streak));
            return sb.ToString();
        }
    }

    public enum StreakChange { Same, Extended, ShieldUsed, Restarted }

    /// <summary>Serie di giorni giocati. Un giorno saltato la azzera, a meno che non ci sia uno scudo (se ne guadagnano giocando i Riscatti).</summary>
    [Serializable]
    public class DailyStreak
    {
        public const int MaxShields = 2;
        public int LastDay = -1;
        public int Count;
        public int Best;
        public int Shields;

        /// <summary>Da chiamare quando si completa l'attivita' del giorno (problema del giorno). Un solo giorno saltato consuma uno scudo; di piu' azzerano.</summary>
        public StreakChange Register(int day)
        {
            if (day == LastDay) return StreakChange.Same;
            StreakChange res;
            if (LastDay < 0 || day < LastDay) { Count = 1; res = StreakChange.Restarted; }
            else if (day == LastDay + 1) { Count++; res = StreakChange.Extended; }
            else if (day == LastDay + 2 && Shields > 0) { Shields--; Count++; res = StreakChange.ShieldUsed; }
            else { Count = 1; res = StreakChange.Restarted; }
            LastDay = day;
            if (Count > Best) Best = Count;
            return res;
        }

        /// <summary>Quanti giorni di serie ha ancora chi guarda oggi (0 se e' gia' persa e non c'e' scudo): serve alla Home.</summary>
        public int AliveCount(int today)
        {
            if (LastDay < 0) return 0;
            if (today <= LastDay + 1) return Count;
            if (today == LastDay + 2 && Shields > 0) return Count;
            return 0;
        }

        public bool AddShield() { if (Shields >= MaxShields) return false; Shields++; return true; }
    }

    /// <summary>Punteggio di abilita' sui problemi, stile Elo. Parte da 800.</summary>
    public static class PuzzleRating
    {
        public const int Start = 800;
        public static int OfPuzzle(PuzzleEntry p) { return 600 + 150 * (p.t - 1); }

        /// <summary>score: 1 = risolto 3 stelle, 0.8 = 2 stelle, 0 = fallito. games = problemi giocati finora (K piu' alto all'inizio).</summary>
        public static int Update(int rating, int puzzleRating, double score, int games)
        {
            double expected = 1.0 / (1.0 + Math.Pow(10.0, (puzzleRating - rating) / 400.0));
            double k = games < 20 ? 40.0 : 24.0;
            int next = (int)Math.Round(rating + k * (score - expected));
            return Math.Max(100, next);
        }
        public static double ScoreOf(bool solved, int stars) { return !solved ? 0.0 : stars >= 3 ? 1.0 : 0.8; }

        public static string Rank(int rating)
        {
            if (rating < 700) return Loc.T("Novice");
            if (rating < 900) return Loc.T("Apprentice");
            if (rating < 1100) return Loc.T("Player");
            if (rating < 1300) return Loc.T("Strategist");
            if (rating < 1500) return Loc.T("Master");
            if (rating < 1700) return Loc.T("Grandmaster");
            return Loc.T("Oracle");
        }
    }

    public struct RecordHint
    {
        public bool NewRecord;
        public int Missing;        // punti che mancavano al record (0 se nuovo record)
        public double Fraction;    // 0..1, avanzamento verso il record
    }

    public static class Records
    {
        /// <summary>Fine serie: "Nuovo record!" oppure "Ti mancavano X punti". Chi e' vicino al record (>= 70%) viene spinto a riprovare.</summary>
        public static RecordHint Hint(int score, int best)
        {
            if (score > best) return new RecordHint { NewRecord = true, Missing = 0, Fraction = 1.0 };
            return new RecordHint { NewRecord = false, Missing = best - score, Fraction = best <= 0 ? 0 : (double)score / best };
        }
        public static bool IsClose(RecordHint h) { return !h.NewRecord && h.Fraction >= 0.7; }
    }

    // ---- missioni e gemme ----

    public enum MissionKind { WinClean, WinWithGravity, SolveRiscatti, SolvePuzzles, Chain, ClearLevels }

    public static class Rewards
    {
        public const int MissionGems = 10;
        public const int DailyPuzzleGems = 5;
        public const int StreakWeekGems = 20;     // ogni 7 giorni di serie
        public const int FiveLevelsGems = 5;      // ogni 5 livelli superati in Infinity
        public const int RiscattiPerGems = 3, RiscattiGems = 5;   // ogni 3 Riscatti risolti: +5 gemme
        public const int RiscattiPerShield = 4;   // ogni 4 Riscatti risolti: +1 scudo della serie
    }

    [Serializable]
    public class MissionBoard
    {
        public int Day = -1;
        public int[] Kinds = new int[3];
        public int[] Progress = new int[3];
        public bool[] Claimed = new bool[3];

        static readonly int[] Targets = { 1, 1, 3, 3, 5, 3 };    // per MissionKind
        public static int TargetOf(MissionKind k) { return Targets[(int)k]; }

        public static string Text(MissionKind k)
        {
            switch (k)
            {
                case MissionKind.WinClean: return Loc.T("Win a game with no Inaccuracies or Blunders");
                case MissionKind.WinWithGravity: return Loc.T("Win a game with Gravity");
                case MissionKind.SolveRiscatti: return Loc.T("Redeem 3 mistakes");
                case MissionKind.SolvePuzzles: return Loc.T("Solve 3 puzzles");
                case MissionKind.Chain: return Loc.T("Make a chain of 5 best moves");
                default: return Loc.T("Clear 3 dropLoop levels");
            }
        }

        /// <summary>Se e' un nuovo giorno, estrae tre missioni diverse (deterministiche sul giorno) e azzera i progressi.</summary>
        public void EnsureDay(int day)
        {
            if (Day == day && Kinds != null && Kinds.Length == 3) return;
            Day = day; Progress = new int[3]; Claimed = new bool[3]; Kinds = new int[3];
            uint h = (uint)day * 2654435761u + 0x85EBCA6Bu;
            var pool = new List<int> { 0, 1, 2, 3, 4, 5 };
            for (int i = 0; i < 3; i++)
            {
                h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;
                int pick = (int)(h % (uint)pool.Count);
                Kinds[i] = pool[pick]; pool.RemoveAt(pick);
            }
        }

        /// <summary>Somma `amount` ai progressi delle missioni di quel tipo (per Chain usa ReportMax).</summary>
        public void Report(MissionKind k, int amount)
        {
            for (int i = 0; i < 3; i++) if (Kinds[i] == (int)k) Progress[i] = Math.Min(TargetOf(k), Progress[i] + amount);
        }
        public void ReportMax(MissionKind k, int value)
        {
            for (int i = 0; i < 3; i++) if (Kinds[i] == (int)k) Progress[i] = Math.Min(TargetOf(k), Math.Max(Progress[i], value));
        }
        public bool IsDone(int i) { return Progress[i] >= TargetOf((MissionKind)Kinds[i]); }

        /// <summary>Incassa le missioni completate e non ancora ritirate. Ritorna le gemme guadagnate.</summary>
        public int Claim()
        {
            int gems = 0;
            for (int i = 0; i < 3; i++) if (IsDone(i) && !Claimed[i]) { Claimed[i] = true; gems += Rewards.MissionGems; }
            return gems;
        }
    }

    /// <summary>Percorso dei Problemi: ogni problema risolto per la prima volta e' un passo, ogni dieci passi una tappa con premio.</summary>
    public static class PuzzlePath
    {
        public const int StageLength = 10, StageGems = 10;
        /// <summary>Posizione nella tappa (1..10) dopo `solved` problemi risolti; 0 se nessuno.</summary>
        public static int Step(int solved) { return solved <= 0 ? 0 : (solved - 1) % StageLength + 1; }

        /// <summary>I problemi si fanno in ordine, dal piu' facile, uno per volta: e' aperto il primo non ancora risolto. -1 se sono finiti.</summary>
        public static int Next(int[] stars) { for (int i = 0; i < stars.Length; i++) if (stars[i] == 0) return i; return -1; }
        /// <summary>Un problema si apre solo quando si e' superato il precedente. Quelli gia' fatti si rigiocano per le stelle.</summary>
        public static bool Open(int[] stars, int index) { int n = Next(stars); return n < 0 || index <= n; }

        // colori del percorso, dal piu' facile: 1 legno, 2 pietra, 3 bronzo, 4 argento, 5 oro, 6 platino, 7 diamante
        public const int Leagues = 7;
        static readonly int[] LeagueByTier = { 1, 2, 3, 4, 4, 5, 5, 6, 6, 7 };
        public static int League(PuzzleEntry p) { return LeagueByTier[p.t - 1]; }
        public static string LeagueName(int league)
        {
            switch (league)
            {
                case 1: return Loc.T("Wood");
                case 2: return Loc.T("Stone");
                case 3: return Loc.T("Bronze");
                case 4: return Loc.T("Silver");
                case 5: return Loc.T("Gold");
                case 6: return Loc.T("Platinum");
                default: return Loc.T("Diamond");
            }
        }
    }

    /// <summary>Strumenti: si comprano con le gemme e si consumano, solo in dropLoop, al massimo uno per tipo a partita (lo garantisce MatchEngine).</summary>
    public enum ToolKind { Undo, Gravity }

    public static class Tools
    {
        public const int Count = 2;
        public static int Cost(ToolKind k) { return k == ToolKind.Undo ? 15 : 20; }
        public static string Name(ToolKind k) { return k == ToolKind.Undo ? Loc.T("Undo") : Loc.T("Gravity"); }
        public static string Text(ToolKind k) { return k == ToolKind.Undo ? Loc.T("Take back your last move.") : Loc.T("The board flips after your move and the reply."); }
    }

    /// <summary>Cosmetici: si comprano solo con gemme guadagnate giocando. Nessun acquisto con soldi veri nel prototipo.</summary>
    public sealed class CosmeticItem
    {
        public string Id, Name, Kind;   // Kind: disc | board | fx
        public int Cost;
        public CosmeticItem(string id, string name, string kind, int cost) { Id = id; Name = name; Kind = kind; Cost = cost; }
    }

    public static class Cosmetics
    {
        public static readonly CosmeticItem[] All =
        {
            new CosmeticItem("disc_classic", "Classic", "disc", 0),
            new CosmeticItem("disc_neon", "Lacquer", "disc", 40),
            new CosmeticItem("disc_glass", "Glass", "disc", 80),
            new CosmeticItem("disc_gold", "Gold", "disc", 160),
            new CosmeticItem("board_midnight", "Paper", "board", 0),
            new CosmeticItem("board_wood", "Wood", "board", 60),
            new CosmeticItem("board_circuit", "Waves", "board", 120),
            new CosmeticItem("fx_classic", "Classic drop", "fx", 0),
            new CosmeticItem("fx_spark", "Petals", "fx", 50),
            new CosmeticItem("fx_comet", "Ink", "fx", 100),
        };
        public static CosmeticItem Find(string id) { foreach (var c in All) if (c.Id == id) return c; return null; }
    }
}
