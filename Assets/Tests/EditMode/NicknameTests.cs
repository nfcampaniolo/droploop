using NUnit.Framework;
using Catena4.Core;

namespace Catena4.Tests
{
    public class NicknameTests
    {
        static NickCheck Of(string s) { return Nickname.Check(Nickname.Clean(s)); }

        [Test]
        public void GoodNamesPass()
        {
            foreach (var s in new[] { "Marco", "Ana 99", "José", "niccolò_f", "さくら", "ユーザー", "J.R. Smith", "123", "abcdefghijklmnop" })
                Assert.AreEqual(NickCheck.Ok, Of(s), s);
        }

        [Test]
        public void BadNamesSayWhy()
        {
            foreach (var s in new[] { null, "", "   ", "ab", "a " }) Assert.AreEqual(NickCheck.Short, Of(s), s);
            Assert.AreEqual(NickCheck.Long, Of("abcdefghijklmnopq"));
            foreach (var s in new[] { "a<b>c", "ciao!", "me@x.it", "\U0001F600\U0001F600", "_marco", "marco-", "..." }) Assert.AreEqual(NickCheck.Letters, Of(s), s);
        }

        [Test]
        public void RudeNamesAreRefusedButInnocentOnesAreNot()
        {
            foreach (var s in new[] { "Cazzone", "c4zz0", "f u c k", "xX_Fuck_Xx", "Shit", "big shit", "M3rda" }) Assert.AreEqual(NickCheck.Rude, Of(s), s);
            foreach (var s in new[] { "Yoshito", "Nazionale", "Scunthorpe", "Computa", "Montenegro", "Drape" }) Assert.AreEqual(NickCheck.Ok, Of(s), s);
        }

        [Test]
        public void CleanTrimsAndJoinsSpaces()
        {
            Assert.AreEqual("Ana Maria", Nickname.Clean("  Ana \t  Maria "));
            Assert.AreEqual("Jos\u00e9", Nickname.Clean("Jose\u0301"));
        }

        [Test]
        public void TagComesFromTheUserId()
        {
            Assert.AreEqual("#RXT9", Nickname.Tag("RxT95nBZ")); Assert.AreEqual("", Nickname.Tag("")); Assert.AreEqual("", Nickname.Tag(null));
        }

        [Test]
        public void StarsSurviveTheRoundTrip()
        {
            var a = new int[1000]; for (int i = 0; i < a.Length; i++) a[i] = i * 7 % 4;
            string s = StarCode.Encode(a);
            Assert.AreEqual(1000, s.Length); Assert.AreEqual(a, StarCode.Decode(s, 1000));
            Assert.AreEqual(new[] { 1, 0, 3, 0 }, StarCode.Decode("1x3", 4)); Assert.AreEqual(new int[2], StarCode.Decode(null, 2));
        }
    }
}
