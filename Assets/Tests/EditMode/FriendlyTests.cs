using System;
using NUnit.Framework;
using Catena4.Core;

namespace Catena4.Tests
{
    public class FriendlyTests
    {
        static MatchResult Mirror(MatchResult r) { return r == MatchResult.Win ? MatchResult.Loss : r == MatchResult.Loss ? MatchResult.Win : r; }

        /// <summary>I due telefoni, che vedono ognuno se stesso come Hum, restano sulla stessa partita: tavola, eventi, turno e risultato.</summary>
        [Test]
        public void BothPhonesPlayTheSameGame()
        {
            int gravity = 0, intruder = 0, draws = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                var rules = new RoomRules { Gravity = seed % 4 != 1 && seed % 4 != 3, Intruder = seed % 4 < 2 }; var rnd = new Random(seed * 31 + 7); int game = seed % 5;
                bool host = Friendly.HostStarts(seed, game); int gs = Friendly.GameSeed(seed, game);
                var a = new MatchEngine(Friendly.Plan(rules, host), gs); var b = new MatchEngine(Friendly.Plan(rules, !host), gs);
                while (!a.Over)
                {
                    Assert.AreEqual(a.Turn == Piece.Hum, b.Turn == Piece.Ai); int col; do col = rnd.Next(7); while (a.S.H[col] >= 6);
                    var ra = a.Play(col, SpecialKind.None); var rb = b.Play(col, SpecialKind.None);
                    Assert.AreEqual(ra.Steps.Count, rb.Steps.Count);
                    for (int i = 0; i < ra.Steps.Count; i++)
                    {
                        var x = ra.Steps[i]; var y = rb.Steps[i]; Assert.AreEqual(x.Kind, y.Kind); Assert.AreEqual(x.Col, y.Col); Assert.AreEqual(x.Row, y.Row);
                        if (x.Kind == StepKind.Flip) gravity++; if (x.Kind == StepKind.Intruder) intruder++;
                        if (x.Kind == StepKind.Flip) Assert.IsTrue(rules.Gravity); if (x.Kind == StepKind.Intruder) Assert.IsTrue(rules.Intruder); Assert.AreNotEqual(StepKind.Turbo, x.Kind);
                    }
                    Assert.AreEqual(a.S.G, b.S.G); Assert.AreEqual(a.Ply, b.Ply); Assert.AreEqual(1.0, a.ClockSpeed);
                    for (int i = 0; i < 42; i++) { int p = a.S.Cells[i], q = b.S.Cells[i]; Assert.AreEqual(p == Piece.Hum ? Piece.Ai : p == Piece.Ai ? Piece.Hum : p, q); }
                }
                Assert.IsTrue(b.Over); Assert.AreEqual(Mirror(a.Result), b.Result); if (a.Result == MatchResult.Draw) draws++;
            }
            Assert.Greater(gravity, 50); Assert.Greater(intruder, 50);
        }

        [Test]
        public void ClockIsTheOneOfDropLoop()
        {
            var p = Friendly.Plan(new RoomRules(), true);
            Assert.AreEqual(60, p.TotalSeconds); Assert.AreEqual(10.0, p.Increment); Assert.IsNull(p.Events); Assert.IsTrue(p.HumanFirst);
        }

        [Test]
        public void WhoStartsAlternates()
        {
            for (int seed = 0; seed < 4; seed++) for (int g = 0; g < 6; g++) Assert.AreNotEqual(Friendly.HostStarts(seed, g), Friendly.HostStarts(seed, g + 1));
            Assert.AreNotEqual(Friendly.HostStarts(1, 0), Friendly.HostStarts(2, 0));
        }

        static Series Play(int games, string results)
        {
            var s = new Series(games);
            foreach (char c in results) { Assert.IsFalse(s.Over, games + " " + results); s.Add(c == 'w' ? MatchResult.Win : c == 'd' ? MatchResult.Draw : c == 't' ? MatchResult.Timeout : MatchResult.Loss); }
            return s;
        }

        [Test]
        public void SeriesEndsWhenItShould()
        {
            foreach (var x in new[] { "1 w w", "1 l l", "1 d d", "1 t l", "3 ww w", "3 wlw w", "3 ltx l", "3 wld- -", "3 wdd w", "3 dddw w", "3 ddddd d", "5 www w", "5 wlwlw w", "5 wwldd w", "5 wwlld- -" })
            {
                var p = x.Split(' '); int games = int.Parse(p[0]); string played = p[1].TrimEnd('-', 'x'); var s = Play(games, played);
                Assert.AreEqual(p[2] != "-", s.Over, x); if (!s.Over) continue;
                Assert.AreEqual(p[2] == "w" ? MatchResult.Win : p[2] == "d" ? MatchResult.Draw : MatchResult.Loss, s.Result, x);
            }
        }

        [Test]
        public void CodesAreEasyToShare()
        {
            var rnd = new Random(3);
            for (int i = 0; i < 2000; i++)
            {
                string c = Friendly.NewCode(rnd); Assert.IsTrue(Friendly.IsCode(c)); Assert.IsTrue(c.IndexOfAny("01OI".ToCharArray()) < 0);
                Assert.AreEqual(c, Friendly.CleanCode(" " + c.Substring(0, 3).ToLowerInvariant() + "-" + c.Substring(3) + " "));
            }
            foreach (string bad in new[] { null, "", "ABC", "ABCDEFG", "ABC0EF", "ABCIEF", "ABC/EF", "ÀBCDEF" }) Assert.IsFalse(Friendly.IsCode(bad));
        }
    }
}
