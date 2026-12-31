using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    public struct DailyReward { public StreakChange Change; public int Streak; public int Gems; }
    public struct PuzzleOutcome { public int RatingBefore, RatingAfter; public string RankBefore, RankAfter; }

    /// <summary>
    /// Tutta la progressione "di contorno" del giocatore: rating dei problemi, serie giornaliera con scudi, missioni, gemme, cosmetici.
    /// Logica pura e serializzabile: la UI chiama questi metodi e mostra cio' che ritornano (toast, animazioni, suoni).
    /// </summary>
    [Serializable]
    public class PlayerProgress
    {
        public int Rating = PuzzleRating.Start;
        public int PuzzleGames;
        public int Gems;
        public int DailyDoneDay = -1;
        public int DailyStars;
        public int RiscattiDone;
        public DailyStreak Streak = new DailyStreak();
        public MissionBoard Missions = new MissionBoard();
        public List<string> Owned = new List<string> { "disc_classic", "board_midnight", "fx_classic" };
        public string Disc = "disc_classic", Board = "board_midnight", Fx = "fx_classic";

        public int[] Tool = { 1, 1 };       // per ToolKind; uno di prova a testa
        public List<string> Earned = new List<string>();     // stemmi
        public int Brilliants, BestChain, CleanWins, GravityWins;
        public int[] Feat = new int[Feats.Count];            // per FeatKind: quante volte e' riuscita

        public List<string> MastersBeaten = new List<string>();     // Maestri battuti (Id). Il nome del campo e' cambiato a ogni riordino dei Maestri (Beaten, MastersWon), cosi' tutti ripartono da zero: non riusare quelli vecchi

        /// <summary>Un Maestro e' stato battuto: le gemme si danno solo la prima volta.</summary>
        public int MasterBeaten(Master m)
        {
            if (MastersBeaten.Contains(m.Id)) return 0;
            MastersBeaten.Add(m.Id); Gems += m.Gems; return m.Gems;
        }

        public int ToolCount(ToolKind k) { return Tool[(int)k]; }
        public bool BuyTool(ToolKind k)
        {
            if (Gems < Tools.Cost(k)) return false;
            Gems -= Tools.Cost(k); Tool[(int)k]++; return true;
        }
        public bool UseTool(ToolKind k)
        {
            if (Tool[(int)k] <= 0) return false;
            Tool[(int)k]--; return true;
        }
        public void ReturnTool(ToolKind k) { Tool[(int)k]++; }

        /// <summary>Assegna gli stemmi appena raggiunti e le loro gemme. Ritorna solo quelli nuovi.</summary>
        public List<Badge> CheckBadges(BadgeInput input)
        {
            var fresh = new List<Badge>();
            foreach (var b in Badges.All())
            {
                if (Earned.Contains(b.Id) || Badges.Value(b.Id, this, input) < b.Target) continue;
                Earned.Add(b.Id); Gems += b.Gems; fresh.Add(b);
            }
            return fresh;
        }

        /// <summary>Consegna i cosmetici con obiettivo appena raggiunto. Va chiamato dopo CheckBadges (uno chiede tutti gli stemmi).</summary>
        public List<CosmeticItem> CheckUnlocks(BadgeInput input)
        {
            var fresh = new List<CosmeticItem>();
            foreach (var c in Cosmetics.All)
                if (c.Goal != GoalKind.None && !Owns(c.Id) && Cosmetics.Value(c, this, input) >= c.Target) { Owned.Add(c.Id); fresh.Add(c); }
            return fresh;
        }

        public void BeginDay(int day) { Missions.EnsureDay(day); }

        public bool DailyDone(int day) { return DailyDoneDay == day; }

        /// <summary>Un problema (anche quello del giorno) e' finito: aggiorna missioni e, solo al primo tentativo (rated), il rating.</summary>
        public PuzzleOutcome PuzzleFinished(PuzzleEntry p, bool solved, int stars, bool rated = true)
        {
            var o = new PuzzleOutcome { RatingBefore = Rating, RankBefore = PuzzleRating.Rank(Rating) };
            if (rated)
            {
                Rating = PuzzleRating.Update(Rating, PuzzleRating.OfPuzzle(p), PuzzleRating.ScoreOf(solved, stars), PuzzleGames);
                PuzzleGames++;
            }
            if (solved) Missions.Report(MissionKind.SolvePuzzles, 1);
            o.RatingAfter = Rating; o.RankAfter = PuzzleRating.Rank(Rating);
            return o;
        }

        /// <summary>Un passo sul percorso (`solved`: problemi risolti in tutto, compreso questo). Ritorna le gemme se la tappa e' finita.</summary>
        public int PathAdvanced(int solved)
        {
            int g = PuzzlePath.Step(solved) == PuzzlePath.StageLength ? PuzzlePath.StageGems : 0;
            Gems += g; return g;
        }

        /// <summary>Il problema del giorno e' stato risolto (una sola volta al giorno): serie, gemme, bonus settimanale.</summary>
        public DailyReward DailySolved(int day, int stars)
        {
            var r = new DailyReward { Change = StreakChange.Same, Streak = Streak.Count };
            if (DailyDoneDay == day) return r;
            r.Change = Streak.Register(day);
            DailyDoneDay = day; DailyStars = stars;
            r.Streak = Streak.Count;
            r.Gems = Rewards.DailyPuzzleGems;
            if (r.Change != StreakChange.Restarted && Streak.Count % 7 == 0) r.Gems += Rewards.StreakWeekGems;
            Gems += r.Gems;
            return r;
        }

        /// <summary>Un Riscatto e' stato risolto. Ritorna true se e' scattato uno scudo della serie.</summary>
        public bool RiscattoSolved() { int gems; return RiscattoSolved(out gems); }
        public bool RiscattoSolved(out int gems)
        {
            RiscattiDone++;
            gems = RiscattiDone % Rewards.RiscattiPerGems == 0 ? Rewards.RiscattiGems : 0; Gems += gems;
            Missions.Report(MissionKind.SolveRiscatti, 1);
            return RiscattiDone % Rewards.RiscattiPerShield == 0 && Streak.AddShield();
        }

        /// <summary>Fine di una partita di Infinity: aggiorna le missioni e i totali per gli stemmi.</summary>
        public void MatchFinished(IList<MoveClass> moves, MatchResult result, bool gravityHappened)
        {
            bool clean = true; int chain = 0, best = 0;
            foreach (var m in moves)
            {
                if (m == MoveClass.Imprecisione || m == MoveClass.Svista) clean = false;
                if (m == MoveClass.Brillante) Brilliants++;
                chain = Combo.Next(chain, m); if (chain > best) best = chain;
            }
            if (result == MatchResult.Win)
            {
                if (clean && moves.Count > 0) { Missions.Report(MissionKind.WinClean, 1); CleanWins++; }
                if (gravityHappened) { Missions.Report(MissionKind.WinWithGravity, 1); GravityWins++; }
            }
            if (best > BestChain) BestChain = best;
            Missions.ReportMax(MissionKind.Chain, best);
        }

        /// <summary>Fine di una partita di dropLoop: conta le imprese (vittorie particolari) che sbloccano i cosmetici.</summary>
        public void CountFeats(MatchEngine e, IList<MoveClass> moves, double secondsLeft)
        {
            foreach (var f in Feats.Of(e, moves, secondsLeft)) Feat[(int)f]++;
        }

        /// <summary>Un livello di Infinity e' stato superato (livello = quello appena finito). Ritorna le gemme date subito.</summary>
        public int LevelCleared(int level)
        {
            Missions.Report(MissionKind.ClearLevels, 1);
            int g = level % 5 == 0 ? Rewards.FiveLevelsGems : 0;
            Gems += g;
            return g;
        }

        public int ClaimMissions() { int g = Missions.Claim(); Gems += g; return g; }

        public bool Owns(string id) { return Owned.Contains(id); }

        public bool Buy(string id)
        {
            var item = Cosmetics.Find(id);
            if (item == null || item.Goal != GoalKind.None || Owns(id) || Gems < item.Cost) return false;
            Gems -= item.Cost; Owned.Add(id); return true;
        }

        public bool Equip(string id)
        {
            var item = Cosmetics.Find(id);
            if (item == null || !Owns(id)) return false;
            if (item.Kind == "disc") Disc = id; else if (item.Kind == "board") Board = id; else Fx = id;
            return true;
        }
    }
}
