using System;

namespace Catena4.Core
{
    /// <summary>Un Maestro: personaggio storico con la sua forza e le sue frasi.</summary>
    public sealed class Master
    {
        public string Id, Name;         // Name: chiave di Loc
        public double Error;            // probabilita' che non giochi la sua mossa migliore
        public int Depth;               // mosse che guarda avanti
        public int ExactEmpties;        // da quante caselle libere in giu' vede tutto fino in fondo (0 = mai)
        public bool Perfect;            // non sbaglia mai: sempre la mossa esatta, dalla prima (PerfectBook, poi il solutore)
        public int Gems;                // premio della prima vittoria
        public string[] Quotes;         // chiavi di Loc
        /// <summary>«27,5»: al massimo un decimale, con il separatore della lingua.</summary>
        public string ErrorText { get { int t = (int)Math.Round(Error * 1000); return t % 10 == 0 ? (t / 10).ToString() : t / 10 + Loc.DecimalPoint + t % 10; } }
    }

    /// <summary>
    /// Le sfide ai Maestri: dodici personaggi storici in fila, dal 30% di errori in giu' di 2,5 punti alla volta, e in fondo il Maestro Ignoto (la Morte), che gioca perfetto. Si apre il successivo battendo quello prima.
    /// Comincia sempre il giocatore; niente orologio, eventi o strumenti.
    /// </summary>
    public static class Masters
    {
        static Master M(string id, string name, double error, int depth, int exact, int gems, params string[] quotes)
        { return new Master { Id = id, Name = name, Error = error, Depth = depth, ExactEmpties = exact, Gems = gems, Quotes = quotes }; }

        /// <summary>Dal piu' debole al piu' forte. Gli Id sono nei salvataggi e nei nomi delle immagini (Resources/Masters).</summary>
        public static readonly Master[] All =
        {
            M("galileo", "Galileo", 0.300, 1, 0, 30, "And yet it moves.", "The book of nature is written in the language of mathematics.", "Sensory experience and necessary demonstrations."),
            M("cleopatra", "Cleopatra", 0.275, 1, 0, 40, "I will not be led in triumph.", "Your prey is cities, kingdoms and continents.", "Give me my robe, put on my crown."),
            M("shakespeare", "Shakespeare", 0.250, 1, 0, 50, "To be, or not to be: that is the question.", "All the world's a stage.", "Brevity is the soul of wit."),
            M("socrates", "Socrates", 0.225, 2, 0, 60, "I know that I know nothing.", "The unexamined life is not worth living.", "No one does wrong willingly."),
            M("hypatia", "Hypatia", 0.200, 2, 0, 80, "Reserve your right to think.", "Even to think wrongly is better than not to think at all.", "Life is an unfoldment: the further we travel, the more truth we understand."),
            M("archimedes", "Archimedes", 0.175, 3, 0, 100, "Eureka!", "Give me a place to stand and I will move the Earth.", "Do not disturb my circles!"),
            M("leonardo", "Leonardo", 0.150, 4, 8, 130, "Wisdom is the daughter of experience.", "Every obstacle yields to stern resolve.", "Iron rusts from disuse; inaction saps the vigour of the mind.", "Practice without theory is a ship without rudder or compass."),
            M("suntzu", "Sun Tzu", 0.125, 4, 10, 145, "All warfare is based on deception.", "Know the enemy and know yourself.", "Victorious warriors win first and then go to war."),
            M("caesar", "Julius Caesar", 0.100, 5, 12, 160, "Veni, vidi, vici.", "The die is cast.", "Men gladly believe what they wish to be true.", "In war, great events turn on small causes."),
            M("ada", "Ada Lovelace", 0.075, 6, 16, 200, "That brain of mine is something more than merely mortal.", "Imagination is the discovering faculty.", "The Analytical Engine weaves algebraical patterns.", "The more I study, the more insatiable I feel."),
            M("newton", "Newton", 0.050, 8, 22, 250, "If I have seen further, it is by standing on the shoulders of giants.", "I feign no hypotheses.", "To every action there is always an equal and opposite reaction.", "Truth is ever to be found in simplicity."),
            M("curie", "Marie Curie", 0.025, 10, 28, 350, "Nothing in life is to be feared, it is only to be understood.", "One never notices what has been done; one can only see what remains to be done.", "We must have perseverance and, above all, confidence in ourselves.", "The way of progress is neither swift nor easy."),
            new Master { Id = "unknown", Name = "The Unknown Master", Perfect = true, Depth = 10, ExactEmpties = 42, Gems = 500, Quotes = new[] { "Memento mori.", "Sooner or later, everyone plays me.", "I am in no hurry.", "No one escapes the last move." } },
        };

        /// <summary>Quanti ne puo' sfidare: i battuti e il primo ancora da battere.</summary>
        public static bool Open(PlayerProgress p, int index) { if (p.MastersBeaten.Contains(All[index].Id)) return true; for (int i = 0; i < index; i++) if (!p.MastersBeaten.Contains(All[i].Id)) return false; return true; }
        public static int BeatenCount(PlayerProgress p) { int n = 0; foreach (var m in All) if (p.MastersBeaten.Contains(m.Id)) n++; return n; }

        public static LevelPlan Plan(Master m)
        {
            return new LevelPlan { Level = 0, HumanFirst = true, Blunder = m.Error, Miss = Progression.MissOf(m.Error), Perfect = m.Perfect, Depth = m.Depth, NodeBudget = 400000L, ExactEmpties = m.ExactEmpties, TotalSeconds = 0, Increment = 0, Events = null };
        }
    }

    /// <summary>
    /// Quando un Maestro parla: solo dopo una sua mossa Migliore o Brillante, ogni tanto. Mai nelle prime mosse, mai due volte di seguito vicine,
    /// al massimo tre volte a partita e senza ripetersi.
    /// </summary>
    public sealed class MasterVoice
    {
        public const int FirstMove = 3, Gap = 4, MaxPerGame = 3;
        readonly Master _m; readonly Random _rnd; readonly int[] _order;
        int _spoken, _last = -100;

        public MasterVoice(Master m, Random rnd)
        {
            _m = m; _rnd = rnd; _order = new int[m.Quotes.Length];
            for (int i = 0; i < _order.Length; i++) { int j = rnd.Next(i + 1); _order[i] = _order[j]; _order[j] = i; }
        }

        /// <summary>Conviene valutare la mossa numero `move` del Maestro (da 1)? Se no, non parla di sicuro.</summary>
        public bool Ready(int move) { return move >= FirstMove && move - _last >= Gap && _spoken < Math.Min(MaxPerGame, _order.Length); }

        /// <summary>La frase da dire, null se tace.</summary>
        public string Say(int move, MoveClass grade)
        {
            if (!Ready(move) || (grade != MoveClass.Migliore && grade != MoveClass.Brillante) || _rnd.NextDouble() >= 0.6) return null;
            _last = move; return _m.Quotes[_order[_spoken++]];
        }
    }
}
