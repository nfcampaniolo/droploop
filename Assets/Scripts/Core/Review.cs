using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    /// <summary>Come si chiude una linea vinta.</summary>
    public enum LineEnd { None, AtOnce, DoubleThreat, BlockOpensAbove, NoSafeCell, Flip }

    /// <summary>Una continuazione con le mosse migliori di entrambi: le colonne, la prima e' la mossa di partenza.</summary>
    public sealed class ReviewLine
    {
        public readonly List<int> Cols = new List<int>();
        public bool Complete;          // arriva alla fine della partita
        public LineEnd End;
    }

    /// <summary>
    /// La revisione di una mossa: voto, com'e' andata e come poteva andare, e perche'. Ogni frase viene da un fatto controllato sulla
    /// posizione o sulla linea calcolata, mai da un'impressione. I testi si costruiscono con Loc quando servono, sul thread principale.
    /// </summary>
    public sealed class MoveReview
    {
        public PlayedMove Move;
        public Judgement J;
        public int BestCol;
        public bool Provisional;       // stima del primo giro: il calcolo esatto deve ancora essere fatto
        public ReviewLine Played = new ReviewLine(), Best = new ReviewLine();   // vuote se il voto e' stimato
        /// <summary>Punteggio esatto di ogni colonna (Illegal = piena), da AllColumns caselle libere in giu'; altrimenti null.</summary>
        public int[] Cols;
        // fatti
        public bool Over; public MatchResult Result; public bool ByFlip;         // la mossa chiude la partita
        public int MissedWin = -1, LeftOpen = -1, OpenedFor = -1, Stopped = -1, Tempting = -1;  // colonne, -1 = non e' successo
        public bool TwoThreats, OnlyMove, EventsCounted;

        /// <summary>Nessuna mossa valeva di piu'. Con uno strumento la colonna migliore puo' essere la stessa, ma senza usarlo.</summary>
        public bool IsBest { get { return J.Chosen >= J.Best; } }

        static string Moves(int n) { return n == 1 ? Loc.T("1 move") : Loc.T("{0} moves", n); }
        static string Col(int c) { return (c + 1).ToString(); }

        /// <summary>Esito con le mosse migliori di entrambi, sempre dal punto di vista del giocatore.</summary>
        public string Outcome(int score)
        {
            if (J.Estimated) return "—";
            if (score == 0) return Loc.T("Draw");
            int n = score > 0 ? Judge.WinN(score, J.E) : Judge.LoseN(score, J.E);
            return Loc.T(score > 0 == (Move.Mover == Piece.Hum) ? "You win in {0}" : "You lose in {0}", Moves(n));
        }
        /// <summary>1 vince il giocatore, 0 patta, -1 perde.</summary>
        public int SideOf(double score) { return Math.Sign(score) * (Move.Mover == Piece.Hum ? 1 : -1); }
        public string PlayedOutcome { get { return Outcome((int)Math.Round(J.Chosen)); } }
        public string BestOutcome { get { return Outcome(J.Best); } }

        static string EndText(LineEnd e)
        {
            switch (e)
            {
                case LineEnd.DoubleThreat: return Loc.T("It ends with two threats at once: only one can be stopped.");
                case LineEnd.BlockOpensAbove: return Loc.T("It ends with a forced block that opens the cell above.");
                case LineEnd.NoSafeCell: return Loc.T("In the end no safe cell is left: any move gives away the four.");
                case LineEnd.Flip: return Loc.T("It is decided when the board flips.");
                default: return "";
            }
        }

        string Reply() { return Played.Cols.Count > 1 ? Loc.T("The other side answers in column {0}.", Col(Played.Cols[1])) : ""; }

        /// <summary>Perche' la mossa ha questo voto.</summary>
        public string Why()
        {
            var t = new List<string>();
            int best = J.Best, bs = Judge.Sgn(best), cs = Math.Sign(J.Chosen);
            bool worse = J.Cls == MoveClass.Imprecisione || J.Cls == MoveClass.Svista || J.Cls == MoveClass.Buona;
            bool mine = Result == (Move.Mover == Piece.Hum ? MatchResult.Win : MatchResult.Loss);
            if (Over && Result == MatchResult.Draw) t.Add(ByFlip ? Loc.T("When the board flips both sides have four in a row: a draw.") : Loc.T("The board is full: a draw."));
            else if (Over && ByFlip) t.Add(mine ? Loc.T("When the board flips, it makes four in a row.") : Loc.T("When the board flips, the other side has four in a row."));
            else if (Over) t.Add(Loc.T("Four in a row."));
            else if (Stopped >= 0) t.Add(Loc.T("It stops the four in column {0}.", Col(Stopped)));

            if (MissedWin >= 0) t.Add(Loc.T("It misses the four in column {0}.", Col(MissedWin)));
            if (LeftOpen >= 0) t.Add(Loc.T("It leaves the other side the four in column {0}.", Col(LeftOpen)));
            else if (OpenedFor >= 0) t.Add(OpenedFor == Move.Col ? Loc.T("It opens the cell above: the other side makes four there.") : Loc.T("Now the other side makes four in column {0}.", Col(OpenedFor)));

            if (Provisional) t.Add(Loc.T("This is a first estimate: the exact calculation is still running."));
            else if (J.Estimated) t.Add(Loc.T("The exact calculation takes too long here: this grade is an estimate."));
            else if (!Over && Move.Special != SpecialKind.None && cs > bs) t.Add(Loc.T("The tool gives more than any normal move."));
            else if (!Over && worse && cs != bs)
            {
                if (bs > 0 && MissedWin < 0) { t.Add(Loc.T("There was a forced win in column {0}.", Col(BestCol))); if (cs == 0) t.Add(EndText(Best.End)); }
                if (cs < 0 && LeftOpen < 0 && OpenedFor < 0) { t.Add(Loc.T("With the best replies it now loses.")); t.Add(Reply()); t.Add(EndText(Played.End)); }
                if (cs == 0) t.Add(Reply());
                if (cs < 0 && bs == 0) t.Add(Loc.T("Column {0} held the draw.", Col(BestCol)));
            }
            else if (!Over && worse && bs > 0 && MissedWin < 0) t.Add(Loc.T("It still wins, but in {0} instead of {1}.", Moves(Judge.WinN((int)Math.Round(J.Chosen), J.E)), Moves(Judge.WinN(best, J.E))));
            else if (!Over && worse && bs < 0) t.Add(Loc.T("The position was already lost, but column {0} held out longer.", Col(BestCol)));
            else if (!Over && !worse)
            {
                if (bs < 0) t.Add(Loc.T("The position was already lost: this holds out the longest."));
                else if (OnlyMove && bs > 0) t.Add(Loc.T("It is the only move that wins."));
                else if (OnlyMove && Stopped < 0) t.Add(Loc.T("It is the only move that holds the draw."));
                else if (bs > 0) t.Add(Loc.T("It is the quickest way to win."));
                else if (Stopped < 0) t.Add(Loc.T("It keeps the balance: with the best moves it is a draw."));
                if (J.Cls == MoveClass.Brillante) t.Add(Tempting < 0 || Cols == null ? Loc.T("At first sight another column looks better.")
                    : Cols[Tempting] == 0 ? Loc.T("At first sight column {0} looks better, but it only draws.", Col(Tempting))
                    : Loc.T("At first sight column {0} looks better, but it loses in {1}.", Col(Tempting), Moves(Judge.LoseN(Cols[Tempting], J.E))));
                if (bs > 0) t.Add(TwoThreats ? Loc.T("It makes two threats at once: only one can be stopped.") : EndText(Played.End));
            }
            if (!J.Estimated && !Over && worse && Move.Special != SpecialKind.None) t.Add(Loc.T("It was better without the tool."));
            if (!J.Estimated && EventsCounted) t.Add(Loc.T("The announced event is counted."));
            t.RemoveAll(string.IsNullOrEmpty);
            return string.Join(Loc.Lang == "ja" ? "" : " ", t.ToArray());
        }
    }

    /// <summary>Calcola la revisione. Pesante: su un thread di lavoro, con un Analyzer proprio.</summary>
    public static class Reviewer
    {
        /// <summary>Tabella del solutore per rivedere una partita dall'inizio (84 MB): nelle posizioni d'apertura quella normale si sovrascrive di continuo.</summary>
        public const int TableLog = 23;
        /// <summary>Una linea vinta si segue fino alla fine se finisce entro queste mosse (di entrambi), altrimenti se ne mostra l'inizio.</summary>
        public const int FullLine = 15, ShortLine = 7;
        /// <summary>Fino a queste caselle libere si calcola l'esito di tutte le colonne (tutti i problemi ci stanno).</summary>
        public const int AllColumns = 28;
        const long ShortLineNodes = 1000000L;
        static readonly int[] Order = { 3, 2, 4, 1, 5, 0, 6 };

        /// <summary>null se il calcolo e' stato annullato (Analyzer.Cancel).</summary>
        public static MoveReview Analyze(Analyzer an, PlayedMove m) { return Analyze(an, m, Progression.ReviewNodes); }

        /// <summary>Primo giro, breve: se non basta il voto e' una stima da rifare con Analyze (Provisional).</summary>
        public static MoveReview Quick(Analyzer an, PlayedMove m)
        {
            var r = Analyze(an, m, Progression.ReviewQuickNodes);
            if (r != null) r.Provisional = r.J.Estimated;
            return r;
        }

        public static MoveReview Analyze(Analyzer an, PlayedMove m, long nodes)
        {
            int me = m.Mover, opp = Piece.Other(me); var s = m.Before.S;
            var r = new MoveReview { Move = m, J = an.Rate(m.Before, me, m.Col, m.Special, nodes, Progression.RateDepth, Progression.RateNodeBudget) };
            if (an.Cancel.IsCancellationRequested) return null;
            var sc = an.LastScores;
            r.BestCol = r.IsBest ? m.Col : Pick(sc);
            foreach (var e in m.Before.Events) if (e.Kind != EventKind.Turbo) r.EventsCounted = true;

            // fatti sulla tavola, prima e dopo
            var after = MatchEngine.FromSnapshot(m.Before, me);
            Step end = null; bool flipped = false;
            if (m.Special == SpecialKind.Intruder) return r;                       // la colonna dell'Intruso e' un caso: niente linee da mostrare
            foreach (var st in after.Play(m.Col, m.Special).Steps) { if (st.Kind == StepKind.End) end = st; if (st.Kind == StepKind.Flip) flipped = true; }
            r.Over = after.Over; r.Result = after.Result; r.ByFlip = r.Over && flipped;
            var wins = Judge.ThreatCols(s, me); var threats = Judge.ThreatCols(s, opp);
            bool four = r.Over && !flipped && end.Cells != null;
            if (wins.Count > 0 && !four) r.MissedWin = wins[0];
            if (threats.Contains(m.Col) && !four) r.Stopped = m.Col;
            if (!r.Over)
            {
                var now = Judge.ThreatCols(after.S, opp);
                foreach (int c in now) if (threats.Contains(c) && c != m.Col && !flipped) { r.LeftOpen = c; break; }
                if (r.LeftOpen < 0 && now.Count > 0) r.OpenedFor = now.Contains(m.Col) ? m.Col : now[0];
                r.TwoThreats = now.Count == 0 && after.Pending.TrueForAll(e => e.Kind == EventKind.Turbo) && Judge.ThreatCols(after.S, me).Count >= 2;
            }
            int legal = s.Legal().Count;
            r.OnlyMove = r.IsBest && !r.J.Estimated && m.Special == SpecialKind.None && r.J.Keep == 1 && legal > 1;
            if (r.J.Estimated) return r;

            if (s.Empties() <= AllColumns) r.Cols = an.ExactScores(m.Before, me, nodes);
            if (r.J.Cls == MoveClass.Brillante) r.Tempting = Judge.Tempting(s, me);
            r.Played = Line(an, m.Before, me, m.Col, m.Special, (int)Math.Round(r.J.Chosen), nodes);
            r.Best = r.IsBest ? r.Played : Line(an, m.Before, me, r.BestCol, SpecialKind.None, r.J.Best, nodes);
            return an.Cancel.IsCancellationRequested ? null : r;
        }

        static int Pick(int[] sc)
        {
            int best = -1;
            foreach (int c in Order) if (sc[c] != Solver.Illegal && (best < 0 || sc[c] > sc[best])) best = c;
            return best;
        }

        /// <summary>Gioca col e poi le mosse migliori di entrambi: chi vince va di fretta, chi perde resiste il piu' possibile.</summary>
        static ReviewLine Line(Analyzer an, Position from, int mover, int col, SpecialKind special, int score, long nodes)
        {
            var line = new ReviewLine(); var g = MatchEngine.FromSnapshot(from, mover);
            int E = from.S.Empties(), plies = score > 0 ? 2 * Judge.WinN(score, E) : score < 0 ? 2 * Judge.LoseN(score, E) : int.MaxValue;
            int max = plies <= FullLine + 1 ? FullLine + 1 : ShortLine;
            if (max == ShortLine) nodes = Math.Min(nodes, ShortLineNodes);         // in apertura un passo puo' costare secondi: ci si ferma prima
            int win = score > 0 ? mover : Piece.Other(mover), left = score > 0 ? Judge.WinN(score, E) : score < 0 ? Judge.LoseN(score, E) : 0;   // mosse che mancano a chi vince
            MoveReport rep = null;
            while (!g.Over && line.Cols.Count < max)
            {
                if (line.Cols.Count > 0)
                {
                    // il valore si conosce gia': contano le mosse che restano a chi vince
                    int e = g.S.Empties(); bool winning = score != 0 && win == g.Turn;
                    int sc = score == 0 ? 0 : winning ? ((e + 1) >> 1) - left + 1 : left - 1 - (e >> 1);
                    var danger = Judge.ThreatCols(g.S, Piece.Other(g.Turn));
                    col = an.BestMove(g.Snapshot(), g.Turn, sc, danger.Count > 0 ? danger[0] : -1, nodes); special = SpecialKind.None;
                    if (col < 0) return line;
                }
                if (score != 0 && g.Turn == win) left--;
                line.Cols.Add(col); rep = g.Play(col, special);
            }
            line.Complete = g.Over;
            if (g.Over && g.Result != MatchResult.Draw) line.End = EndOf(g, rep);
            return line;
        }

        static LineEnd EndOf(MatchEngine g, MoveReport last)
        {
            foreach (var st in last.Steps) if (st.Kind == StepKind.Flip) return LineEnd.Flip;
            int n = g.History.Count; if (n == 1) return LineEnd.AtOnce;
            var win = g.History[n - 1]; var reply = g.History[n - 2];               // l'ultima mossa di chi perde
            foreach (var e in reply.Before.Events) if (e.Kind != EventKind.Turbo) return LineEnd.None;
            var t = Judge.ThreatCols(reply.Before.S, win.Mover);
            if (t.Count >= 2) return LineEnd.DoubleThreat;
            if (t.Count == 1) return t[0] == reply.Col && win.Col == reply.Col ? LineEnd.BlockOpensAbove : LineEnd.None;
            foreach (int c in reply.Before.S.Legal())
            {
                var u = reply.Before.S.Clone(); u.Drop(c, reply.Mover);
                if (Judge.ThreatCols(u, win.Mover).Count == 0) return LineEnd.None;
            }
            return LineEnd.NoSafeCell;
        }
    }
}
