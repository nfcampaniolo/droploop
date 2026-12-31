using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>
    /// Lingue del gioco. Il testo inglese nel codice e' la chiave: T("Play") cerca la traduzione in LocTable e, se manca, resta in inglese.
    /// </summary>
    public static partial class Loc
    {
        public static readonly string[] Codes = { "en", "it", "es", "pt", "ja" };
        public static readonly string[] Names = { "English", "Italiano", "Español", "Português", "日本語" };
        static int _lang;
        static Dictionary<string, string[]> _table;

        /// <summary>Codice della lingua in uso; un codice sconosciuto o vuoto vale inglese.</summary>
        public static string Lang
        {
            get { return Codes[_lang]; }
            set { _lang = System.Math.Max(0, System.Array.IndexOf(Codes, value)); }
        }
        public static string LangName { get { return Names[_lang]; } }
        /// <summary>Separatore delle migliaia: virgola in inglese e giapponese, punto nelle altre.</summary>
        public static string Thousands { get { return _lang == 0 || _lang == 4 ? "," : "."; } }

        public static string DecimalPoint { get { return _lang == 0 || _lang == 4 ? "." : ","; } }

        public static string T(string english)
        {
            if (_lang == 0) return english;
            if (_table == null) { _table = new Dictionary<string, string[]>(); foreach (var r in Rows) _table[r[0]] = r; }
            string[] row;
            return _table.TryGetValue(english, out row) ? row[_lang] : english;
        }
        public static string T(string english, params object[] args) { return string.Format(T(english), args); }
    }
}
