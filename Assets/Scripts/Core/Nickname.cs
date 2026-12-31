using System;
using System.Text;

namespace Catena4.Core
{
    public enum NickCheck { Ok, Short, Long, Letters, Rude }

    /// <summary>
    /// Il nome scelto dal giocatore, obbligatorio e non unico: in classifica due nomi uguali si distinguono con Tag.
    /// Le stesse regole, tranne le parole offensive, sono controllate dal server in firebase/firestore.rules.
    /// </summary>
    public static class Nickname
    {
        public const int Min = 3, Max = 16;

        // radici che non compaiono in parole innocue: vietate ovunque, anche spezzate da spazi o scritte con le cifre
        static readonly string[] Roots =
        {
            "fuck", "nigger", "nigga", "faggot", "whore", "bitch", "hitler",
            "cazzo", "vaffancul", "stronz", "puttan", "frocio", "ricchion", "coglion", "porcodio", "diocane",
            "mierda", "pendej", "maricon", "gilipoll", "caralho", "buceta", "arrombad",
        };
        // parole vietate solo da sole: dentro altre parole sono innocue (Yoshito, nazionale)
        static readonly string[] Words = { "shit", "cunt", "nazi", "rape", "negro", "troia", "merda", "puta", "puto", "porra", "viado" };

        /// <summary>Senza spazi ai lati o doppi, con gli accenti in un carattere solo.</summary>
        public static string Clean(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
                if (!char.IsWhiteSpace(c)) sb.Append(c); else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            string t = sb.ToString().Trim();
            try { return t.Normalize(NormalizationForm.FormC); } catch (ArgumentException) { return t; }   // mezza emoji: la ferma Check
        }

        /// <summary>Controlla un nome gia' passato da Clean.</summary>
        public static NickCheck Check(string nick)
        {
            foreach (char c in nick) if (!char.IsLetterOrDigit(c) && !IsMark(c)) return NickCheck.Letters;
            if (nick.Length < Min) return NickCheck.Short;
            if (nick.Length > Max) return NickCheck.Long;
            if (IsMark(nick[0]) || IsMark(nick[nick.Length - 1])) return NickCheck.Letters;
            return IsRude(nick) ? NickCheck.Rude : NickCheck.Ok;
        }

        static bool IsMark(char c) { return c == ' ' || c == '.' || c == '_' || c == '-'; }

        static bool IsRude(string nick)
        {
            var words = Plain(nick).Split(new[] { ' ', '.', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
            string joined = string.Concat(words);
            foreach (var r in Roots) if (joined.Contains(r)) return true;
            foreach (var w in Words) if (joined == w || Array.IndexOf(words, w) >= 0) return true;
            return false;
        }

        static string Plain(string s)
        {
            return s.ToLowerInvariant().Replace('0', 'o').Replace('1', 'i').Replace('3', 'e').Replace('4', 'a').Replace('5', 's').Replace('7', 't');
        }

        /// <summary>Quattro caratteri dall'identificativo, per distinguere due nomi uguali: «#RXT9».</summary>
        public static string Tag(string userId) { return string.IsNullOrEmpty(userId) ? "" : "#" + userId.Substring(0, Math.Min(4, userId.Length)).ToUpperInvariant(); }
    }

    /// <summary>Le stelle dei problemi in una stringa, una cifra a problema: nel database occupa 1 KB invece di mille numeri.</summary>
    public static class StarCode
    {
        public static string Encode(int[] stars)
        {
            var c = new char[stars.Length];
            for (int i = 0; i < c.Length; i++) c[i] = (char)('0' + Math.Max(0, Math.Min(3, stars[i])));
            return new string(c);
        }

        public static int[] Decode(string s, int count)
        {
            var a = new int[count];
            for (int i = 0; i < count && s != null && i < s.Length; i++) if (s[i] >= '0' && s[i] <= '3') a[i] = s[i] - '0';
            return a;
        }
    }
}
