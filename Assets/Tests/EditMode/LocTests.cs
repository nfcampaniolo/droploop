using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Catena4.Core;

namespace Catena4.Tests
{
    public class LocTests
    {
        [TearDown] public void BackToEnglish() { Loc.Lang = "en"; }

        [Test]
        public void EveryRowIsCompleteAndKeepsThePlaceholders()
        {
            var seen = new HashSet<string>();
            foreach (var r in Loc.Rows)
            {
                Assert.AreEqual(Loc.Codes.Length, r.Length, r[0]);
                Assert.IsTrue(seen.Add(r[0]), "doppia: " + r[0]);
                foreach (var t in r)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(t), r[0]);
                    Assert.AreEqual(r[0].Contains("{0}"), t.Contains("{0}"), t);
                }
            }
        }

        [Test]
        public void UnknownLanguageIsEnglish()
        {
            Loc.Lang = "it"; Assert.AreEqual("Gioca", Loc.T("Play")); Assert.AreEqual("Livello 3", Loc.T("Level {0}", 3));
            Loc.Lang = "ja"; Assert.AreEqual("プレイ", Loc.T("Play")); Assert.AreEqual("not in table", Loc.T("not in table"));
            Loc.Lang = "xx"; Assert.AreEqual("en", Loc.Lang); Assert.AreEqual("Play", Loc.T("Play"));
            Loc.Lang = null; Assert.AreEqual("en", Loc.Lang);
        }

        /// <summary>Ogni T("...") scritto nel codice ha la sua riga di traduzione.</summary>
        [Test]
        public void EveryTextInTheCodeIsTranslated()
        {
            if (!Directory.Exists("Assets/Scripts")) Assert.Ignore("sorgenti non disponibili");
            var keys = new HashSet<string>(); foreach (var r in Loc.Rows) keys.Add(r[0]);
            int found = 0;
            foreach (var file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file).StartsWith("Loc")) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(file), "\\bT\\(\"((?:[^\"\\\\]|\\\\.)*)\""))
                {
                    string key = m.Groups[1].Value.Replace("\\n", "\n"); found++;
                    Assert.IsTrue(keys.Contains(key), Path.GetFileName(file) + ": " + key);
                }
            }
            Assert.Greater(found, 100);
            Assert.AreEqual(Badges.Count, Badges.All().Length);
            foreach (var c in Cosmetics.All) Assert.IsTrue(keys.Contains(c.Name), c.Name);
        }
    }
}
