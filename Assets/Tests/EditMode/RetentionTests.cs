using System;
using System.Collections.Generic;
using NUnit.Framework;
using Catena4.Core;

namespace Catena4.Tests
{
    public class ComboTests
    {
        static List<MoveClass> M(params MoveClass[] a) { return new List<MoveClass>(a); }

        [Test]
        public void ChainRulesAndMultiplier()
        {
            Assert.AreEqual(2, Combo.Chain(M(MoveClass.Migliore, MoveClass.Brillante)));
            Assert.AreEqual(2, Combo.Chain(M(MoveClass.Migliore, MoveClass.Brillante, MoveClass.Buona)));   // Buona la tiene
            Assert.AreEqual(0, Combo.Chain(M(MoveClass.Migliore, MoveClass.Imprecisione)));
            Assert.AreEqual(1, Combo.Chain(M(MoveClass.Svista, MoveClass.Migliore)));
            Assert.AreEqual(1.0, Combo.Multiplier(0), 1e-9);
            Assert.AreEqual(2.0, Combo.Multiplier(50), 1e-9);    // tetto a 10
        }

        [Test]
        public void ChainRaisesMovePoints()
        {
            var moves = M(MoveClass.Brillante, MoveClass.Migliore, MoveClass.Buona, MoveClass.Imprecisione);
            var s = Scoring.ForLevel(moves, MatchResult.Win, 4, 2, 30.0);
            // 40 (x1.0) + 20 (x1.1 = 22) + 10 (x1.2 = 12) + 0 = 74
            Assert.AreEqual(74, s.MovePoints);
            Assert.AreEqual(4, s.ComboBonus);
            Assert.AreEqual(2, s.MaxChain);
            Assert.AreEqual((int)Math.Round((74 + 400 + 30) * 1.5), s.Total);
        }

        [Test]
        public void ASvistaIsNeverMultiplied()
        {
            var moves = new List<MoveClass>();
            for (int i = 0; i < 10; i++) moves.Add(MoveClass.Migliore);
            moves.Add(MoveClass.Svista);
            var a = Scoring.ForLevel(moves, MatchResult.Loss, 1, 0, 0);
            int expected = 0; for (int i = 0; i < 10; i++) expected += (int)Math.Round(20 * Combo.Multiplier(i)); expected -= 25;
            Assert.AreEqual(expected, a.MovePoints);
        }
    }

    public class DailyTests
    {
        static PuzzleEntry[] Fake()
        {
            var l = new List<PuzzleEntry>();
            for (int t = 1; t <= 10; t++) for (int i = 0; i < 100; i++) l.Add(new PuzzleEntry { m = "3", k = "w", n = 3, o = 1, t = t });
            return l.ToArray();
        }

        [Test]
        public void DayNumbersAndWeekdays()
        {
            Assert.AreEqual(0, Daily.DayNumber(new DateTime(2026, 1, 1, 18, 30, 0)));
            Assert.AreEqual(349, Daily.DayNumber(new DateTime(2026, 12, 16)));
            // 2026-12-14 e' un lunedi' -> livello 3; la domenica 2026-12-20 -> livello 9
            Assert.AreEqual(3, Daily.TierOf(Daily.DayNumber(new DateTime(2026, 12, 14))));
            Assert.AreEqual(9, Daily.TierOf(Daily.DayNumber(new DateTime(2026, 12, 20))));
        }

        [Test]
        public void DailyPuzzleIsDeterministicAndInTheRightTier()
        {
            var p = Fake(); var seen = new HashSet<int>();
            for (int day = 0; day < 365; day++)
            {
                int i = Daily.PuzzleIndex(p, day);
                Assert.AreEqual(i, Daily.PuzzleIndex(p, day));
                Assert.AreEqual(Daily.TierOf(day), p[i].t);
                seen.Add(i);
            }
            Assert.IsTrue(seen.Count > 150);       // non si ripete sempre lo stesso
        }

        [Test]
        public void ShareTextHasNoSpoilers()
        {
            var t = Daily.ShareText(349, new List<MoveClass> { MoveClass.Migliore, MoveClass.Brillante, MoveClass.Buona }, true, 2, 5);
            Assert.IsTrue(t.Contains("#350"));
            Assert.IsTrue(t.Contains("\U0001F7E9\U0001F7E6\u2B1C"));
            Assert.IsTrue(t.Contains("5 days"));
            Assert.IsFalse(t.Contains("column"));
        }
    }

    public class StreakTests
    {
        [Test]
        public void ConsecutiveDaysExtend()
        {
            var s = new DailyStreak();
            Assert.AreEqual(StreakChange.Restarted, s.Register(10));
            Assert.AreEqual(StreakChange.Same, s.Register(10));
            Assert.AreEqual(StreakChange.Extended, s.Register(11));
            Assert.AreEqual(2, s.Count);
        }

        [Test]
        public void OneMissedDayNeedsAShield()
        {
            var s = new DailyStreak(); s.Register(1); s.Register(2); s.Register(3);
            Assert.AreEqual(StreakChange.Restarted, s.Register(5));      // saltato il 4, nessuno scudo
            Assert.AreEqual(1, s.Count); Assert.AreEqual(3, s.Best);
            s.Register(6); s.Register(7); s.AddShield();
            Assert.AreEqual(StreakChange.ShieldUsed, s.Register(9));     // saltato l'8: lo scudo salva la serie
            Assert.AreEqual(4, s.Count); Assert.AreEqual(0, s.Shields);
            Assert.AreEqual(StreakChange.Restarted, s.Register(13));     // due giorni saltati: persa
        }

        [Test]
        public void AliveCountForTheHome()
        {
            var s = new DailyStreak(); s.Register(1); s.Register(2);
            Assert.AreEqual(2, s.AliveCount(2)); Assert.AreEqual(2, s.AliveCount(3));
            Assert.AreEqual(0, s.AliveCount(4));
            s.AddShield(); Assert.AreEqual(2, s.AliveCount(4)); Assert.AreEqual(0, s.AliveCount(5));
        }

        [Test]
        public void ShieldsAreCapped()
        {
            var s = new DailyStreak();
            Assert.IsTrue(s.AddShield()); Assert.IsTrue(s.AddShield()); Assert.IsFalse(s.AddShield());
        }
    }

    public class RatingTests
    {
        static PuzzleEntry P(int tier) { return new PuzzleEntry { m = "3", k = "w", n = 3, o = 1, t = tier }; }

        [Test]
        public void WinningAgainstAHardPuzzleGivesMore()
        {
            int easy = PuzzleRating.Update(800, PuzzleRating.OfPuzzle(P(1)), 1.0, 50);
            int hard = PuzzleRating.Update(800, PuzzleRating.OfPuzzle(P(8)), 1.0, 50);
            Assert.IsTrue(hard > easy); Assert.IsTrue(easy > 800);
            Assert.IsTrue(PuzzleRating.Update(800, PuzzleRating.OfPuzzle(P(1)), 0.0, 50) < 800);   // fallire un problema facile costa
            Assert.AreEqual(800, PuzzleRating.Update(800, PuzzleRating.OfPuzzle(P(8)), 0.0, 50));      // fallire uno molto difficile quasi niente
            Assert.IsTrue(PuzzleRating.Update(800, 700, 1.0, 0) - 800 > PuzzleRating.Update(800, 700, 1.0, 50) - 800);   // K alto all'inizio
        }

        [Test]
        public void RanksAreOrdered()
        {
            Assert.AreEqual("Novice", PuzzleRating.Rank(600)); Assert.AreEqual("Apprentice", PuzzleRating.Rank(800));
            Assert.AreEqual("Oracle", PuzzleRating.Rank(2000));
        }

        [Test]
        public void PuzzlesOpenInOrderOneAtATime()
        {
            var stars = new int[4];
            Assert.AreEqual(0, PuzzlePath.Next(stars)); Assert.IsTrue(PuzzlePath.Open(stars, 0)); Assert.IsFalse(PuzzlePath.Open(stars, 1));
            stars[0] = 2; stars[2] = 3;                 // il 3 risolto fuori ordine (vecchi salvataggi): chiuso finche' non si supera il 2
            Assert.AreEqual(1, PuzzlePath.Next(stars)); Assert.IsTrue(PuzzlePath.Open(stars, 0)); Assert.IsTrue(PuzzlePath.Open(stars, 1)); Assert.IsFalse(PuzzlePath.Open(stars, 2)); Assert.IsFalse(PuzzlePath.Open(stars, 3));
            stars[1] = 1; Assert.AreEqual(3, PuzzlePath.Next(stars));
            stars[3] = 1; Assert.AreEqual(-1, PuzzlePath.Next(stars)); Assert.IsTrue(PuzzlePath.Open(stars, 3));
        }

        [Test]
        public void LeaguesGoFromWoodToDiamond()
        {
            int last = 1; var names = new HashSet<string>();
            for (int t = 1; t <= 10; t++) { int l = PuzzlePath.League(P(t)); Assert.IsTrue(l == last || l == last + 1); last = l; names.Add(PuzzlePath.LeagueName(l)); }
            Assert.AreEqual(PuzzlePath.Leagues, last); Assert.AreEqual(PuzzlePath.Leagues, names.Count);
            Assert.AreEqual("Wood", PuzzlePath.LeagueName(1)); Assert.AreEqual("Diamond", PuzzlePath.LeagueName(PuzzlePath.Leagues));
        }

        [Test]
        public void OnlyTheFirstAttemptMovesTheRating()
        {
            var p = new PlayerProgress(); p.PuzzleFinished(P(3), false, 0); int after = p.Rating;
            Assert.Less(after, PuzzleRating.Start);
            p.PuzzleFinished(P(3), false, 0, false); p.PuzzleFinished(P(3), true, 3, false);
            Assert.AreEqual(after, p.Rating); Assert.AreEqual(1, p.PuzzleGames);
        }

        [Test]
        public void RecordHints()
        {
            var a = Records.Hint(1200, 1000); Assert.IsTrue(a.NewRecord);
            var b = Records.Hint(850, 1000); Assert.IsFalse(b.NewRecord); Assert.AreEqual(150, b.Missing); Assert.IsTrue(Records.IsClose(b));
            Assert.IsFalse(Records.IsClose(Records.Hint(300, 1000)));
        }
    }

    public class ProgressTests
    {
        static PuzzleEntry P(int tier) { return new PuzzleEntry { m = "3", k = "w", n = 3, o = 1, t = tier }; }

        [Test]
        public void MissionsAreDeterministicDistinctAndClaimable()
        {
            var a = new MissionBoard(); a.EnsureDay(100);
            var b = new MissionBoard(); b.EnsureDay(100);
            CollectionAssert.AreEqual(a.Kinds, b.Kinds);
            Assert.AreNotEqual(a.Kinds[0], a.Kinds[1]); Assert.AreNotEqual(a.Kinds[1], a.Kinds[2]); Assert.AreNotEqual(a.Kinds[0], a.Kinds[2]);
            var kinds = new HashSet<int>();
            for (int d = 0; d < 60; d++) { var m = new MissionBoard(); m.EnsureDay(d); foreach (int k in m.Kinds) kinds.Add(k); }
            Assert.AreEqual(6, kinds.Count);
            var k0 = (MissionKind)a.Kinds[0];
            a.Report(k0, 99);
            Assert.IsTrue(a.IsDone(0)); Assert.AreEqual(Rewards.MissionGems, a.Claim()); Assert.AreEqual(0, a.Claim());
            a.EnsureDay(100); Assert.IsTrue(a.Claimed[0]);              // stesso giorno: non si azzera
            a.EnsureDay(101); Assert.AreEqual(0, a.Progress[0]);        // nuovo giorno: azzerato
        }

        [Test]
        public void PuzzlePathPaysAtEveryTenthStep()
        {
            var p = new PlayerProgress(); int paid = 0;
            Assert.AreEqual(0, PuzzlePath.Step(0)); Assert.AreEqual(1, PuzzlePath.Step(1)); Assert.AreEqual(10, PuzzlePath.Step(10)); Assert.AreEqual(1, PuzzlePath.Step(11));
            for (int n = 1; n <= 25; n++) if (p.PathAdvanced(n) > 0) { paid++; Assert.AreEqual(0, n % 10); }
            Assert.AreEqual(2, paid); Assert.AreEqual(2 * PuzzlePath.StageGems, p.Gems);
        }

        [Test]
        public void ToolsCostGemsAndAreConsumed()
        {
            var p = new PlayerProgress { Gems = 50 };
            Assert.AreEqual(1, p.ToolCount(ToolKind.Undo)); Assert.AreEqual(1, p.ToolCount(ToolKind.Gravity));
            Assert.IsTrue(p.BuyTool(ToolKind.Undo)); Assert.AreEqual(20, p.Gems); Assert.AreEqual(2, p.ToolCount(ToolKind.Undo));
            Assert.IsFalse(p.BuyTool(ToolKind.Gravity)); Assert.AreEqual(20, p.Gems);
            Assert.IsTrue(p.UseTool(ToolKind.Gravity)); Assert.IsFalse(p.UseTool(ToolKind.Gravity)); Assert.AreEqual(0, p.ToolCount(ToolKind.Gravity));
        }

        [Test]
        public void BadgesAreEarnedOnceAndPayGems()
        {
            var p = new PlayerProgress();
            Assert.AreEqual(0, p.CheckBadges(new BadgeInput { TopLevel = 4 }).Count);
            Assert.AreEqual(2, p.CheckBadges(new BadgeInput { TopLevel = 12 }).Count); Assert.AreEqual(15, p.Gems);
            Assert.AreEqual(0, p.CheckBadges(new BadgeInput { TopLevel = 12 }).Count); Assert.AreEqual(15, p.Gems);
            var win = new List<MoveClass>(); for (int i = 0; i < 10; i++) win.Add(MoveClass.Brillante);
            p.MatchFinished(win, MatchResult.Win, true);
            Assert.AreEqual(2, p.CheckBadges(new BadgeInput()).Count);          // 10 Brillanti e catena di 10
            Assert.AreEqual(1, p.CleanWins); Assert.AreEqual(1, p.GravityWins);
            var ids = new HashSet<string>(); foreach (var b in Badges.All()) Assert.IsTrue(ids.Add(b.Id) && b.Target > 0 && b.Gems > 0);
        }

        [Test]
        public void PuzzleDailyAndRiscattoFlow()
        {
            var p = new PlayerProgress(); p.BeginDay(10);
            var o = p.PuzzleFinished(P(3), true, 3);
            Assert.IsTrue(o.RatingAfter > o.RatingBefore); Assert.AreEqual(1, p.PuzzleGames);
            var d = p.DailySolved(10, 3);
            Assert.AreEqual(StreakChange.Restarted, d.Change); Assert.AreEqual(Rewards.DailyPuzzleGems, d.Gems);
            var again = p.DailySolved(10, 3); Assert.AreEqual(0, again.Gems);       // una volta al giorno
            Assert.AreEqual(Rewards.DailyPuzzleGems, p.Gems);
            bool shield = false;
            int before = p.Gems;
            for (int i = 0; i < Rewards.RiscattiPerShield; i++) shield = p.RiscattoSolved();
            Assert.AreEqual(before + Rewards.RiscattiGems, p.Gems);      // il terzo da' le gemme
            Assert.IsTrue(shield); Assert.AreEqual(1, p.Streak.Shields);
        }

        [Test]
        public void WeeklyStreakBonus()
        {
            var p = new PlayerProgress(); int last = 0;
            for (int day = 0; day < 7; day++) last = p.DailySolved(day, 3).Gems;
            Assert.AreEqual(Rewards.DailyPuzzleGems + Rewards.StreakWeekGems, last);
        }

        [Test]
        public void MatchAndLevelEventsFeedTheMissions()
        {
            var p = new PlayerProgress(); p.Missions.Kinds = new[] { (int)MissionKind.WinClean, (int)MissionKind.Chain, (int)MissionKind.ClearLevels };
            p.Missions.Day = 5; p.Missions.Progress = new int[3]; p.Missions.Claimed = new bool[3];
            var moves = new List<MoveClass>(); for (int i = 0; i < 6; i++) moves.Add(MoveClass.Migliore);
            p.MatchFinished(moves, MatchResult.Win, false);
            Assert.IsTrue(p.Missions.IsDone(0)); Assert.IsTrue(p.Missions.IsDone(1));
            Assert.AreEqual(Rewards.FiveLevelsGems, p.LevelCleared(5)); Assert.AreEqual(0, p.LevelCleared(6));
            Assert.AreEqual(2, p.Missions.Progress[2]);
            Assert.AreEqual(2 * Rewards.MissionGems, p.ClaimMissions());
            var dirty = new PlayerProgress(); dirty.Missions.Kinds = new[] { (int)MissionKind.WinClean, 0, 0 }; dirty.Missions.Day = 1;
            dirty.MatchFinished(new List<MoveClass> { MoveClass.Migliore, MoveClass.Svista }, MatchResult.Win, false);
            Assert.AreEqual(0, dirty.Missions.Progress[0]);
        }

        [Test]
        public void CosmeticsNeedGems()
        {
            var p = new PlayerProgress();
            Assert.IsFalse(p.Buy("disc_neon")); p.Gems = 260;
            Assert.IsTrue(p.Buy("disc_neon")); Assert.AreEqual(60, p.Gems);
            Assert.IsFalse(p.Buy("disc_neon"));
            Assert.IsTrue(p.Equip("disc_neon")); Assert.AreEqual("disc_neon", p.Disc);
            Assert.IsFalse(p.Equip("disc_gold")); Assert.IsFalse(p.Buy("non_esiste"));
        }

        [Test]
        public void GoalCosmeticsAreUnlockedNotBought()
        {
            var p = new PlayerProgress { Gems = 100000 };
            Assert.IsFalse(p.Buy("disc_pebble")); Assert.AreEqual(0, p.CheckUnlocks(new BadgeInput { TopLevel = 7 }).Count);
            Assert.AreEqual("disc_pebble", p.CheckUnlocks(new BadgeInput { TopLevel = 8 })[0].Id);
            Assert.AreEqual(0, p.CheckUnlocks(new BadgeInput { TopLevel = 8 }).Count); Assert.IsTrue(p.Equip("disc_pebble"));
            Assert.AreEqual(100000, p.Gems);
            // con tutto al massimo si sblocca tutto: nessun obiettivo resta senza il suo conteggio
            p.Brilliants = p.BestChain = p.CleanWins = p.GravityWins = p.RiscattiDone = p.Streak.Best = 5000;
            for (int i = 0; i < Feats.Count; i++) p.Feat[i] = 5000;
            var all = new BadgeInput { TopLevel = 5000, PuzzlesSolved = 1000, PuzzlesPerfect = 1000 };
            p.CheckBadges(all); p.CheckUnlocks(all);
            foreach (var c in Cosmetics.All) if (c.Goal != GoalKind.None) Assert.IsTrue(p.Owns(c.Id), c.Id);
        }

        static double Far(int a, int b)
        {
            double s = 0; for (int k = 0; k <= 16; k += 8) { double d = ((a >> k) & 255) - ((b >> k) & 255); s += d * d; }
            return Math.Sqrt(s);
        }

        /// <summary>Id unici, tante pedine da comprare quante da sbloccare, e ogni pedina si distingue dall'avversario e dai buchi di ogni tavola.</summary>
        [Test]
        public void CatalogueIsSoundAndReadable()
        {
            var ids = new HashSet<string>(); int buy = 0, earn = 0;
            foreach (var c in Cosmetics.All)
            {
                Assert.IsTrue(ids.Add(c.Id), c.Id); Assert.AreSame(c, Cosmetics.Find(c.Id));
                if (c.Goal != GoalKind.None) { Assert.AreEqual(0, c.Cost, c.Id); Assert.Greater(c.Target, 0, c.Id); Assert.IsNotEmpty(Cosmetics.GoalText(c)); }
                if (c.Kind != "disc") continue;
                if (c.Goal != GoalKind.None) earn++; else if (c.Cost > 0) buy++;
                Assert.Greater(Far(c.Main, c.Other), 90, c.Id);
                foreach (var b in Cosmetics.All) if (b.Kind == "board") { Assert.Greater(Far(c.Main, b.Hole), 110, c.Id + b.Id); Assert.Greater(Far(c.Other, b.Hole), 110, c.Id + b.Id); }
            }
            Assert.AreEqual(21, buy); Assert.AreEqual(buy, earn);
            foreach (var id in new PlayerProgress().Owned) Assert.AreEqual(0, Cosmetics.Find(id).Cost, id);
            Assert.AreEqual("disc_classic", Cosmetics.Worn("sparito", "disc").Id);
        }

        /// <summary>Un problema fallisce solo perdendo; un errore senza sconfitta vale una stella.</summary>
        [Test]
        public void PuzzleFailsOnlyWhenLost()
        {
            var best = new[] { MoveClass.Migliore, MoveClass.Brillante }; var slow = new[] { MoveClass.Buona, MoveClass.Migliore }; var slip = new[] { MoveClass.Migliore, MoveClass.Imprecisione };
            Assert.AreEqual(3, PuzzleRating.StarsOf(best, true, MatchResult.Win)); Assert.AreEqual(3, PuzzleRating.StarsOf(best, false, MatchResult.Draw));
            Assert.AreEqual(2, PuzzleRating.StarsOf(slow, true, MatchResult.Win));
            Assert.AreEqual(1, PuzzleRating.StarsOf(slip, true, MatchResult.Draw)); Assert.AreEqual(1, PuzzleRating.StarsOf(slip, true, MatchResult.Win));
            Assert.AreEqual(0, PuzzleRating.StarsOf(slip, true, MatchResult.Loss)); Assert.AreEqual(0, PuzzleRating.StarsOf(best, false, MatchResult.Loss));
            Assert.Greater(PuzzleRating.ScoreOf(true, 2), PuzzleRating.ScoreOf(true, 1)); Assert.Greater(PuzzleRating.ScoreOf(true, 1), PuzzleRating.ScoreOf(false, 0));
        }

        [Test]
        public void MastersAreInOrderAndOpenOneByOne()
        {
            var p = new PlayerProgress(); var ids = new HashSet<string>(); var texts = new HashSet<string>(); foreach (var r in Loc.Rows) texts.Add(r[0]);
            int last = Masters.All.Length - 1; Assert.AreEqual(12, last); Assert.AreEqual("galileo", Masters.All[0].Id); Assert.AreEqual("0", Masters.All[last].ErrorText);
            Loc.Lang = "it"; Assert.AreEqual("27,5", Masters.All[1].ErrorText); Loc.Lang = "en"; Assert.AreEqual("27.5", Masters.All[1].ErrorText); Assert.AreEqual("30", Masters.All[0].ErrorText);
            for (int i = 0; i < Masters.All.Length; i++)
            {
                var m = Masters.All[i]; Assert.AreEqual(0.30 - 0.025 * i, m.Error, 1e-9, m.Id); Assert.IsTrue(ids.Add(m.Id)); Assert.IsTrue(texts.Contains(m.Name), m.Name); Assert.GreaterOrEqual(m.Quotes.Length, 3);
                foreach (var q in m.Quotes) Assert.IsTrue(texts.Contains(q), q);
                if (i > 0)
                {
                    var b = Masters.All[i - 1];
                    Assert.GreaterOrEqual(m.Depth, b.Depth); Assert.GreaterOrEqual(m.ExactEmpties, b.ExactEmpties); Assert.Greater(m.Gems, b.Gems);
                }
                var plan = Masters.Plan(m); Assert.IsTrue(plan.HumanFirst); Assert.IsNull(plan.Events); Assert.AreEqual(0, plan.TotalSeconds);
                Assert.IsTrue(Masters.Open(p, i)); if (i < last) Assert.IsFalse(Masters.Open(p, i + 1)); Assert.AreEqual(i == last, plan.Perfect);
                int before = p.Gems; Assert.AreEqual(m.Gems, p.MasterBeaten(m)); Assert.AreEqual(0, p.MasterBeaten(m)); Assert.AreEqual(before + m.Gems, p.Gems);
            }
            Assert.AreEqual(13, Masters.BeatenCount(p));
            var old = new PlayerProgress(); old.MastersBeaten.Add("caesar");             // battuto fuori ordine: non apre quelli dopo
            Assert.IsTrue(Masters.Open(old, 0)); Assert.IsFalse(Masters.Open(old, 1)); Assert.IsTrue(Masters.Open(old, 8)); Assert.IsFalse(Masters.Open(old, 9));
        }

        /// <summary>Parlano solo dopo una mossa tra le migliori, poco, e senza ripetersi.</summary>
        [Test]
        public void MastersSpeakNowAndThen()
        {
            int total = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                var m = Masters.All[seed % Masters.All.Length]; var v = new MasterVoice(m, new Random(seed)); var said = new HashSet<string>(); int last = -100;
                for (int move = 1; move <= 21; move++)
                {
                    var grade = (MoveClass)(move * 7 % 5); string q = v.Say(move, seed % 3 == 0 ? grade : MoveClass.Migliore);
                    if (q == null) continue;
                    if (seed % 3 == 0) Assert.IsTrue(grade == MoveClass.Migliore || grade == MoveClass.Brillante);
                    Assert.IsTrue(said.Add(q)); Assert.GreaterOrEqual(move, MasterVoice.FirstMove); Assert.GreaterOrEqual(move - last, MasterVoice.Gap); last = move;
                }
                Assert.LessOrEqual(said.Count, MasterVoice.MaxPerGame); total += said.Count;
            }
            Assert.Greater(total, 300);
        }

        [Test]
        public void FeatsComeFromTheFinishedGame()
        {
            // tu in colonna 0, l'altro in colonna 1: quattro in verticale in quattro mosse
            var plan = new LevelPlan { HumanFirst = true }; var e = new MatchEngine(plan, 1); var moves = new List<MoveClass>();
            for (int i = 0; i < 3; i++) { e.Play(0, SpecialKind.None); e.Play(1, SpecialKind.None); moves.Add(MoveClass.Migliore); }
            moves.Add(MoveClass.Migliore);
            CollectionAssert.IsEmpty(Feats.Of(e, moves, 60));                     // non e' finita
            e.Play(0, SpecialKind.None);
            CollectionAssert.AreEquivalent(new[] { FeatKind.Quick }, Feats.Of(e, moves, 60));
            moves.Add(MoveClass.Brillante); e.TurboUntilPly = 99;
            CollectionAssert.AreEquivalent(new[] { FeatKind.Quick, FeatKind.AllBest, FeatKind.Turbo, FeatKind.LastSeconds }, Feats.Of(e, moves, 14.9));
            // fila orizzontale e diagonale chiuse insieme in (3, 0): le altre pedine sono gia' a posto
            var s = new State(); int[,] col = { { 0, 1 }, { 1, 1 }, { 1, 2 }, { 1, 1 }, { 2, 1 }, { 2, 1 }, { 0, 2 }, { 0, 2 }, { 0, 1 } };
            for (int i = 0; i < 9; i++) s.Drop(col[i, 0], col[i, 1]);
            var d = MatchEngine.FromPosition(s, 1, false);
            Assert.IsFalse(d.Over); d.Play(3, SpecialKind.None);
            Assert.IsTrue(d.Over); CollectionAssert.IsSubsetOf(new[] { FeatKind.Double, FeatKind.Diagonal }, Feats.Of(d, moves, 60));
            var p = new PlayerProgress(); p.CountFeats(d, moves, 60); Assert.AreEqual(1, p.Feat[(int)FeatKind.Double]); Assert.AreEqual(0, p.Feat[(int)FeatKind.LastSeconds]);
        }
    }

    public class RecordTests
    {
        [Test]
        public void ReplayReproducesTheSameGame()
        {
            var rnd = new Random(2); int compared = 0;
            for (int g = 0; g < 60; g++)
            {
                var plan = Progression.Plan(2 + g % 10);
                var m = new MatchEngine(plan, 500 + g);
                var rec = new MatchRecord { Level = plan.Level, Seed = 500 + g, HumanFirst = plan.HumanFirst };
                int guard = 0;
                while (!m.Over && guard++ < 60)
                {
                    SpecialKind sp = SpecialKind.None;
                    if (m.Turn == Piece.Hum && rnd.NextDouble() < 0.2) { if (m.CanArm(SpecialKind.Gravity)) sp = SpecialKind.Gravity; else if (m.CanArm(SpecialKind.Intruder)) sp = SpecialKind.Intruder; }
                    var l = m.S.Legal(); int col = l[rnd.Next(l.Count)];
                    m.Play(col, sp); rec.Add(col, sp);
                }
                int steps = 0; var again = rec.Replay((i, r) => steps++);
                Assert.AreEqual(m.S.GridString(), again.S.GridString());
                Assert.AreEqual(m.S.G, again.S.G);
                Assert.AreEqual(m.Result, again.Result);
                Assert.AreEqual(m.Ply, again.Ply);
                Assert.AreEqual(rec.Cols.Count, steps); compared++;
            }
            Assert.AreEqual(60, compared);
        }
    }
}
