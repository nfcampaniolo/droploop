using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>Come si sblocca un cosmetico che non si compra. None: si compra con le gemme (o e' gia' tuo, se costa 0).</summary>
    public enum GoalKind
    {
        None, Level, Puzzles, Perfect, Brilliants, Chain, Clean, Gravity, Redeem, Streak, Badges,
        Diagonal, Quick, Long, Turbo, Intruder, Double, LastSeconds, AllBest
    }

    /// <summary>Disegno inciso su pedine e tavole (Game/Motifs.cs). Plain = tinta unita.</summary>
    public enum Motif
    {
        Plain, Gloss, Dots, Stripes, Half, Flower, Checker, Waves, Bamboo, Moon, Sun, Hex, Snow, Pinwheel, Scales, Rings, Star, Marble, Coin, Cracks, Chrysanthemum,
        Pebble, Mountain, Bolt, Gate, Crown, Cross, Lattice, Eye, Spiral, Facets, Spark, Comet, Links, Clover, Hourglass, Heart, Flame, Eclipse, Slash, Arrow, Twins,
        Grain, Weave, Sky
    }

    /// <summary>
    /// Un cosmetico: si compra con gemme guadagnate giocando oppure si sblocca con un obiettivo; mai con soldi veri.
    /// Colori 0xRRGGBB. disc: Main tu, Other avversario. board: Main faccia, Other bordo, Hole buchi. Accent: tinta del disegno, -1 = Main schiarito.
    /// </summary>
    public sealed class CosmeticItem
    {
        public string Id, Name, Kind;   // Kind: disc | board | fx
        public int Cost;
        public GoalKind Goal; public int Target;
        public Motif Motif;
        public int Main, Other, Accent = -1, Hole;
    }

    public static class Cosmetics
    {
        const int Gilt = 0xE3BC62;

        static CosmeticItem Disc(string id, string name, int cost, Motif m, int me, int opp, int accent = -1)
        { return new CosmeticItem { Id = "disc_" + id, Name = name, Kind = "disc", Cost = cost, Motif = m, Main = me, Other = opp, Accent = accent }; }
        static CosmeticItem Disc(string id, string name, GoalKind goal, int target, Motif m, int me, int opp, int accent = -1)
        { var c = Disc(id, name, 0, m, me, opp, accent); c.Goal = goal; c.Target = target; return c; }
        static CosmeticItem Board(string id, string name, int cost, Motif m, int face, int edge, int hole, int accent = -1)
        { return new CosmeticItem { Id = "board_" + id, Name = name, Kind = "board", Cost = cost, Motif = m, Main = face, Other = edge, Hole = hole, Accent = accent }; }
        static CosmeticItem Board(string id, string name, GoalKind goal, int target, Motif m, int face, int edge, int hole, int accent = -1)
        { var c = Board(id, name, 0, m, face, edge, hole, accent); c.Goal = goal; c.Target = target; return c; }
        static CosmeticItem Fx(string id, string name, int cost, GoalKind goal = GoalKind.None, int target = 0)
        { return new CosmeticItem { Id = "fx_" + id, Name = name, Kind = "fx", Cost = cost, Goal = goal, Target = target }; }

        /// <summary>Gli Id finiscono nei salvataggi: non cambiarli.</summary>
        public static readonly CosmeticItem[] All =
        {
            // pedine: si comprano
            Disc("classic", "Classic", 0, Motif.Plain, 0x26437A, 0xCF4429),
            Disc("dots", "Dots", 150, Motif.Dots, 0x2A4D7C, 0xD0604A),
            Disc("stripes", "Stripes", 150, Motif.Stripes, 0x1F6460, 0xD07427),
            Disc("neon", "Lacquer", 200, Motif.Gloss, 0x37322F, 0xB3262A),
            Disc("matcha", "Matcha", 200, Motif.Half, 0x44693A, 0xC08318),
            Disc("sakura", "Sakura", 250, Motif.Flower, 0x573C70, 0xD36482),
            Disc("checker", "Checkers", 250, Motif.Checker, 0x2B3A55, 0xB5472F),
            Disc("waves", "Waves", 300, Motif.Waves, 0x1E5A8A, 0xCB5B38),
            Disc("bamboo", "Bamboo", 300, Motif.Bamboo, 0x2F6546, 0xB47A25),
            Disc("glass", "Glass", 350, Motif.Gloss, 0x23749E, 0xBF4F78),
            Disc("moon", "Moon", 350, Motif.Moon, 0x2C3566, 0xB9772A),
            Disc("sun", "Sun", 400, Motif.Sun, 0x1C5C78, 0xD2502B),
            Disc("hex", "Tortoise shell", 400, Motif.Hex, 0x285A4D, 0xA8442E),
            Disc("snow", "Snow", 500, Motif.Snow, 0x2C5E93, 0x9C4470),
            Disc("pinwheel", "Pinwheel", 500, Motif.Pinwheel, 0x36507F, 0xC8553D),
            Disc("scales", "Scales", 600, Motif.Scales, 0x23485C, 0xB83A3A),
            Disc("rings", "Ripples", 600, Motif.Rings, 0x22577A, 0xC1502E),
            Disc("star", "Star", 700, Motif.Star, 0x333F70, 0xB06C16),
            Disc("marble", "Marble", 900, Motif.Marble, 0x2F4A5E, 0x96483A),
            Disc("gold", "Gold", 1200, Motif.Coin, 0x2B2F3A, 0xA9322B, Gilt),
            Disc("kintsugi", "Kintsugi", 1800, Motif.Cracks, 0x22304F, 0x8E2F26, Gilt),
            Disc("kiku", "Chrysanthemum", 2500, Motif.Chrysanthemum, 0x1D3B63, 0xB5301F, Gilt),
            // pedine: si sbloccano
            Disc("pebble", "Pebble", GoalKind.Level, 8, Motif.Pebble, 0x41586B, 0xB0603C),
            Disc("mountain", "Mountain", GoalKind.Level, 20, Motif.Mountain, 0x2B557F, 0xBE4D3A, 0xF1EEE6),
            Disc("bolt", "Lightning", GoalKind.Level, 35, Motif.Bolt, 0x38407A, 0xC06A1C),
            Disc("gate", "Torii", GoalKind.Level, 60, Motif.Gate, 0x24476B, 0xC23B26, 0xF1EEE6),
            Disc("crown", "Crown", GoalKind.Level, 100, Motif.Crown, 0x3A2C5E, 0xA62B33, Gilt),
            Disc("cross", "Cross", GoalKind.Puzzles, 25, Motif.Cross, 0x2D5B6E, 0xC4573B),
            Disc("lattice", "Shoji", GoalKind.Puzzles, 100, Motif.Lattice, 0x3B4A5A, 0xA9582F),
            Disc("eye", "Eye", GoalKind.Puzzles, 300, Motif.Eye, 0x1F5C6B, 0xB83F55),
            Disc("spiral", "Spiral", GoalKind.Puzzles, 600, Motif.Spiral, 0x2E3F78, 0xC24D28),
            Disc("diamond", "Diamond", GoalKind.Perfect, 100, Motif.Facets, 0x256FA0, 0xB5406A),
            Disc("spark", "Spark", GoalKind.Brilliants, 1, Motif.Spark, 0x4B3A86, 0xC75B2B),
            Disc("comet", "Comet", GoalKind.Brilliants, 10, Motif.Comet, 0x25305F, 0xA83A5C, Gilt),
            Disc("links", "Links", GoalKind.Chain, 8, Motif.Links, 0x265A63, 0xBC5A2A),
            Disc("clover", "Clover", GoalKind.Clean, 25, Motif.Clover, 0x2B6A48, 0xC2553A),
            Disc("hourglass", "Hourglass", GoalKind.Gravity, 15, Motif.Hourglass, 0x3A4C74, 0xB4642A),
            Disc("heart", "Heart", GoalKind.Redeem, 40, Motif.Heart, 0x4A3F7C, 0xC43B50),
            Disc("flame", "Flame", GoalKind.Streak, 14, Motif.Flame, 0x2A4F75, 0xCB4A22),
            Disc("eclipse", "Eclipse", GoalKind.Streak, 30, Motif.Eclipse, 0x20243A, 0x9E2F2A, Gilt),
            Disc("slash", "Diagonal", GoalKind.Diagonal, 10, Motif.Slash, 0x21607A, 0xC95632),
            Disc("arrow", "Arrow", GoalKind.Quick, 1, Motif.Arrow, 0x2C4C80, 0xBF4A35),
            Disc("twins", "Twins", GoalKind.Double, 1, Motif.Twins, 0x51407A, 0xBC6420),
            // tavole: buchi sempre chiari, cosi' ogni pedina si legge su ogni tavola
            Board("midnight", "Paper", 0, Motif.Plain, 0xFFFFFF, 0xDADBD6, 0xE6E7E3),
            Board("sand", "Sand", 250, Motif.Plain, 0xEADFC8, 0xCDBE9F, 0xF6F0E3),
            Board("wood", "Wood", 300, Motif.Grain, 0xDDBE90, 0xBF9A63, 0xF3E6CF),
            Board("matcha", "Matcha", 350, Motif.Plain, 0xA9BC8E, 0x85996A, 0xEAF0DF),
            Board("sakura", "Sakura", 450, Motif.Plain, 0xE9BFC6, 0xCF98A2, 0xF9ECEE),
            Board("circuit", "Waves", 600, Motif.Waves, 0x7FA3BF, 0x5D839F, 0xE6EEF3),
            Board("slate", "Slate", 800, Motif.Plain, 0x5C6673, 0x434C58, 0xE4E7EA),
            Board("indigo", "Indigo", 1100, Motif.Weave, 0x2B4069, 0x1C2D4E, 0xE3E8F1),
            Board("urushi", "Lacquer", 1600, Motif.Plain, 0x26211F, 0xB9923F, 0xEFE8DC),
            Board("tatami", "Tatami", GoalKind.Intruder, 10, Motif.Weave, 0xC3BE8A, 0x9A9562, 0xF1EFDC),
            Board("bamboo", "Bamboo", GoalKind.Turbo, 5, Motif.Bamboo, 0x7FA27A, 0x5C7F58, 0xE8F0E5),
            Board("night", "Night sky", GoalKind.Badges, Badges.Count, Motif.Sky, 0x1C2340, 0x0F1429, 0xE2E5F0, Gilt),
            // cadute (Game/Bursts.cs)
            Fx("classic", "Classic drop", 0), Fx("spark", "Petals", 250), Fx("snow", "Snow", 350), Fx("bubbles", "Bubbles", 450), Fx("comet", "Ink", 700), Fx("embers", "Embers", 1000),
            Fx("leaves", "Leaves", 0, GoalKind.Long, 3), Fx("stars", "Stars", 0, GoalKind.LastSeconds, 3), Fx("fireworks", "Fireworks", 0, GoalKind.AllBest, 1),
        };

        public static CosmeticItem Find(string id) { foreach (var c in All) if (c.Id == id) return c; return null; }
        /// <summary>Come Find, ma un Id sconosciuto (salvataggio strano) vale quello di partenza dello stesso tipo.</summary>
        public static CosmeticItem Worn(string id, string kind)
        {
            var c = Find(id); if (c != null && c.Kind == kind) return c;
            foreach (var d in All) if (d.Kind == kind) return d;
            return null;
        }
        public static int OwnedCount(PlayerProgress p) { int n = 0; foreach (var c in All) if (p.Owns(c.Id)) n++; return n; }

        /// <summary>A che punto e' l'obiettivo.</summary>
        public static int Value(CosmeticItem c, PlayerProgress p, BadgeInput i)
        {
            switch (c.Goal)
            {
                case GoalKind.None: return 0;
                case GoalKind.Level: return i.TopLevel;
                case GoalKind.Puzzles: return i.PuzzlesSolved;
                case GoalKind.Perfect: return i.PuzzlesPerfect;
                case GoalKind.Brilliants: return p.Brilliants;
                case GoalKind.Chain: return p.BestChain;
                case GoalKind.Clean: return p.CleanWins;
                case GoalKind.Gravity: return p.GravityWins;
                case GoalKind.Redeem: return p.RiscattiDone;
                case GoalKind.Streak: return p.Streak.Best;
                case GoalKind.Badges: return p.Earned.Count;
                default: return p.Feat[(int)c.Goal - (int)GoalKind.Diagonal];
            }
        }

        /// <summary>L'obiettivo in parole, nella lingua attuale.</summary>
        public static string GoalText(CosmeticItem c)
        {
            int n = c.Target;
            switch (c.Goal)
            {
                case GoalKind.None: return "";
                case GoalKind.Level: return Loc.T("Reach level {0}", n);
                case GoalKind.Puzzles: return Loc.T("Solve {0} puzzles", n);
                case GoalKind.Perfect: return Loc.T("Puzzles solved with three stars: {0}", n);
                case GoalKind.Brilliants: return Loc.T("Brilliant moves in dropLoop: {0}", n);
                case GoalKind.Chain: return Loc.T("Make a chain of {0} best moves", n);
                case GoalKind.Clean: return Loc.T("Win {0} games with no Inaccuracies or Blunders", n);
                case GoalKind.Gravity: return Loc.T("Win {0} games with Gravity", n);
                case GoalKind.Redeem: return Loc.T("Redeem {0} mistakes", n);
                case GoalKind.Streak: return Loc.T("Solve Today {0} days in a row", n);
                case GoalKind.Badges: return Loc.T("Earn all {0} badges", n);
                case GoalKind.Diagonal: return Loc.T("dropLoop wins with a diagonal line: {0}", n);
                case GoalKind.Quick: return Loc.T("Win a dropLoop game in {0} moves or fewer", Feats.QuickMoves);
                case GoalKind.Long: return Loc.T("dropLoop wins after at least 16 of your moves: {0}", n);
                case GoalKind.Turbo: return Loc.T("dropLoop wins during a Turbo: {0}", n);
                case GoalKind.Intruder: return Loc.T("dropLoop wins with an Intruder on the board: {0}", n);
                case GoalKind.Double: return Loc.T("Win a dropLoop game with two lines at once");
                case GoalKind.LastSeconds: return Loc.T("dropLoop wins with less than 15 seconds left: {0}", n);
                default: return Loc.T("Win a dropLoop game with only Best and Brilliant moves, at least {0}", Feats.AllBestMoves);
            }
        }
    }
}
