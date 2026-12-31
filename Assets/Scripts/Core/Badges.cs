using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>Uno stemma: un obiettivo a lungo termine, si guadagna una volta sola e da' gemme. La UI ne disegna il simbolo a partire da Id.</summary>
    public sealed class Badge
    {
        public string Id, Name, Goal;
        public int Target, Gems;
    }

    /// <summary>Totali che non stanno in PlayerProgress: record della serie, problemi risolti e problemi con tre stelle.</summary>
    public struct BadgeInput { public int TopLevel, PuzzlesSolved, PuzzlesPerfect; }

    public static class Badges
    {
        static Badge B(string id, string name, string goal, int target, int gems) { return new Badge { Id = id, Name = name, Goal = goal, Target = target, Gems = gems }; }

        public const int Count = 12;

        /// <summary>Testi nella lingua attuale.</summary>
        public static Badge[] All()
        {
            return new[]
            {
                B("level5", Loc.T("Beginner"), Loc.T("Reach level {0}", 5), 5, 5),
                B("level12", Loc.T("Challenger"), Loc.T("Reach level {0}", 12), 12, 10),
                B("level25", Loc.T("Veteran"), Loc.T("Reach level {0}", 25), 25, 20),
                B("level50", Loc.T("Champion"), Loc.T("Reach level {0}", 50), 50, 40),
                B("level100", Loc.T("Genius"), Loc.T("Reach level {0}", 100), 100, 100),
                B("brilliant", Loc.T("Inspired"), Loc.T("Play {0} Brilliant moves in dropLoop", 3), 3, 10),
                B("chain", Loc.T("Unbroken"), Loc.T("Make a chain of {0} best moves", 10), 10, 15),
                B("clean", Loc.T("Flawless"), Loc.T("Win {0} games with no Inaccuracies or Blunders", 10), 10, 20),
                B("gravity", Loc.T("Upside down"), Loc.T("Win {0} games with Gravity", 5), 5, 10),
                B("puzzles", Loc.T("Solver"), Loc.T("Solve {0} puzzles", 50), 50, 20),
                B("redeem", Loc.T("Second chance"), Loc.T("Redeem {0} mistakes", 20), 20, 20),
                B("week", Loc.T("Seven days"), Loc.T("Solve Today {0} days in a row", 7), 7, 20),
            };
        }

        public static int Value(string id, PlayerProgress p, BadgeInput i)
        {
            switch (id)
            {
                case "brilliant": return p.Brilliants;
                case "chain": return p.BestChain;
                case "clean": return p.CleanWins;
                case "gravity": return p.GravityWins;
                case "puzzles": return i.PuzzlesSolved;
                case "redeem": return p.RiscattiDone;
                case "week": return p.Streak.Best;
                default: return i.TopLevel;
            }
        }
    }
}
