using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    public enum StepKind { Drop, Intruder, Flip, Announce, Turbo, End }

    /// <summary>Un passo da animare, nell'ordine in cui e' successo.</summary>
    public sealed class Step
    {
        public StepKind Kind;
        public int Col = -1, Row = -1, Piece;
        public GameEvent Event;                 // Announce / Flip / Intruder / Turbo
        public List<int[]> Cells;               // End: celle da evidenziare (linee vincenti)
        public MatchResult Result;              // End (dal punto di vista del giocatore)
    }

    /// <summary>Una mossa giocata, con la partita com'era prima: e' quello che serve alla revisione.</summary>
    public sealed class PlayedMove
    {
        public Position Before;
        public int Mover, Col;
        public SpecialKind Special;
        public List<Step> Steps;
        public MoveReview Review;      // quando e' stata calcolata
    }

    public sealed class MoveReport
    {
        public readonly List<Step> Steps = new List<Step>();
        public bool Over;
        public MatchResult Result;
    }

    /// <summary>
    /// Una partita di Infinity: scacchiera vuota, eventi annunciati con LeadPlies mosse di anticipo, mosse speciali del giocatore
    /// (Gravita' e Intruso, una a testa per partita; l'interfaccia offre solo la Gravita', come strumento del negozio). Nessuna dipendenza da Unity, nessun orologio: l'orologio e' del layer Game
    /// (usa ClockSpeed). Non e' thread-safe: Play va chiamata dal thread principale; per l'IA usa Snapshot() + Analyzer.
    /// </summary>
    public sealed class MatchEngine
    {
        public readonly State S = new State();
        public readonly LevelPlan Plan;
        public int Ply;
        public int Turn;
        public bool Over;
        public MatchResult Result;
        public readonly List<GameEvent> Pending = new List<GameEvent>();
        public int SystemEventsSoFar;
        public bool UsedGravity, UsedIntruder;
        public bool GravityHappened;            // la tavola si e' ribaltata almeno una volta (missione)
        public int TurboUntilPly;
        readonly Random _rnd;
        /// <summary>Le mosse giocate, di entrambi. L'Annulla toglie quelle riprese.</summary>
        public readonly List<PlayedMove> History = new List<PlayedMove>();

        // com'era la partita prima dell'ultima mossa del giocatore (per Undo)
        sealed class Saved { public State S; public int Ply, Events, Turbo; public bool Grav, Intr, Flipped; public List<GameEvent> Pending; }
        Saved _before;
        public bool UsedUndo;

        /// <summary>Annulla: una volta per partita, nel turno del giocatore oppure subito dopo una sconfitta sulla tavola.</summary>
        public bool CanUndo { get { return !UsedUndo && _before != null && (Over ? Result == MatchResult.Loss : Turn == Piece.Hum); } }

        /// <summary>Torna a prima dell'ultima mossa del giocatore (toglie anche la risposta). Gli eventi gia' annunciati allora restano annunciati.</summary>
        public void Undo()
        {
            if (!CanUndo) throw new InvalidOperationException("niente da annullare");
            var b = _before; _before = null; UsedUndo = true;
            Array.Copy(b.S.Cells, S.Cells, 42); Array.Copy(b.S.H, S.H, 7); S.G = b.S.G;
            Ply = b.Ply; SystemEventsSoFar = b.Events; TurboUntilPly = b.Turbo;
            UsedGravity = b.Grav; UsedIntruder = b.Intr; GravityHappened = b.Flipped;
            Pending.Clear(); Pending.AddRange(b.Pending);
            Turn = Piece.Hum; Over = false; Result = default(MatchResult);
            int last = History.Count - 1; while (History[last].Mover != Piece.Hum) last--;
            History.RemoveRange(last, History.Count - last);
        }

        public MatchEngine(LevelPlan plan, int seed)
        {
            Plan = plan; _rnd = new Random(seed);
            Turn = plan.HumanFirst ? Piece.Hum : Piece.Ai;
        }

        /// <summary>
        /// Partita da una posizione gia' avviata (Problemi e Riscatti): tocca al giocatore, nessun evento di sistema,
        /// l'avversario non sbaglia. Le mosse speciali restano disponibili solo se le abiliti con allowSpecials.
        /// </summary>
        public static MatchEngine FromPosition(State start, int seed, bool allowSpecials)
        {
            var plan = new LevelPlan { Level = 0, HumanFirst = true, Blunder = 0.0, Depth = 8, NodeBudget = 400000L, TotalSeconds = 0, Increment = 0, Events = null };
            var m = new MatchEngine(plan, seed);
            var c = start.Clone();
            m.Load(c, allowSpecials);
            return m;
        }

        /// <summary>Riprende da una fotografia, con gli eventi gia' annunciati e senza annunciarne altri: serve a mostrare come poteva andare.</summary>
        public static MatchEngine FromSnapshot(Position p, int turn)
        {
            var m = FromPosition(p.S, 0, true);
            m.Ply = p.Ply; m.Turn = turn;
            foreach (var e in p.Events) m.Pending.Add(e.Copy());
            return m;
        }

        void Load(State s, bool allowSpecials)
        {
            for (int c = 0; c < 7; c++) for (int r = 0; r < s.H[c]; r++) S.Drop(c, s.Cells[c * 6 + r]);
            S.G = s.G;
            Ply = 42 - S.Empties() - S.NeutralCount();
            if (!allowSpecials) { UsedGravity = true; UsedIntruder = true; }
        }

        public Position Snapshot() { return new Position(S, Ply, Pending); }

        /// <summary>L'orologio del giocatore scorre a doppia velocita' durante il Turbo.</summary>
        public double ClockSpeed { get { return Ply < TurboUntilPly ? 2.0 : 1.0; } }

        public bool CanArm(SpecialKind k)
        {
            if (Over || Turn != Piece.Hum) return false;
            if (k == SpecialKind.Gravity)
            {
                if (UsedGravity || S.Empties() < 6) return false;
                foreach (var e in Pending) if (e.AtPly <= Ply + 2) return false;   // niente due ribaltamenti ravvicinati
                return true;
            }
            if (k == SpecialKind.Intruder)
            {
                if (UsedIntruder || S.NeutralCount() > 0 || S.Empties() < 6) return false;
                foreach (var e in Pending) if (e.Kind == EventKind.Intruder) return false;   // una sola pedina neutra per partita
                return true;
            }
            return true;
        }

        /// <summary>Gioca la mossa del giocatore di turno (con la mossa speciale annunciata, solo per il giocatore).</summary>
        public MoveReport Play(int col, SpecialKind special)
        {
            if (Over) throw new InvalidOperationException("partita finita");
            if (col < 0 || col > 6 || S.H[col] >= 6) throw new ArgumentException("colonna non valida");
            if (special != SpecialKind.None && !CanArm(special)) throw new InvalidOperationException("mossa speciale non disponibile");
            var rep = new MoveReport();
            int piece = Turn;
            if (piece == Piece.Hum && !UsedUndo)
                _before = new Saved { S = S.Clone(), Ply = Ply, Events = SystemEventsSoFar, Turbo = TurboUntilPly, Grav = UsedGravity, Intr = UsedIntruder, Flipped = GravityHappened, Pending = new List<GameEvent>(Pending) };

            History.Add(new PlayedMove { Before = Snapshot(), Mover = piece, Col = col, Special = special, Steps = rep.Steps });
            int row = S.Drop(col, piece); Ply++;
            rep.Steps.Add(new Step { Kind = StepKind.Drop, Col = col, Row = row, Piece = piece });
            if (S.IsWin(col, row, piece)) { End(rep, piece == Piece.Hum ? MatchResult.Win : MatchResult.Loss, S.LineCellsAt(col, row, piece)); return rep; }
            if (S.Empties() == 0) { End(rep, MatchResult.Draw, null); return rep; }

            if (special == SpecialKind.Intruder)
            {
                UsedIntruder = true;
                int c = EventScheduler.IntruderColumn(S, _rnd.Next(7));
                int r = S.Drop(c, Piece.Neu);
                rep.Steps.Add(new Step { Kind = StepKind.Intruder, Col = c, Row = r, Piece = Piece.Neu });
                if (S.Empties() == 0) { End(rep, MatchResult.Draw, null); return rep; }
            }
            else if (special == SpecialKind.Gravity)
            {
                UsedGravity = true;
                var g = new GameEvent { Kind = EventKind.Gravity, Source = EventSource.Player, AnnouncedAtPly = Ply, AtPly = Ply + 1 };
                Pending.Add(g);
                rep.Steps.Add(new Step { Kind = StepKind.Announce, Event = g });
            }

            // eventi che scattano ora
            var due = new List<GameEvent>();
            foreach (var e in Pending) if (e.AtPly == Ply) due.Add(e);
            foreach (var e in due)
            {
                Pending.Remove(e);
                int ec, er;
                if (e.Kind == EventKind.Turbo)
                {
                    TurboUntilPly = Ply + EventScheduler.TurboPlies;
                    rep.Steps.Add(new Step { Kind = StepKind.Turbo, Event = e });
                    continue;
                }
                var lo = EventFx.Apply(S, e, out ec, out er);
                if (e.Kind == EventKind.Intruder)
                {
                    if (ec >= 0) rep.Steps.Add(new Step { Kind = StepKind.Intruder, Col = ec, Row = er, Piece = Piece.Neu, Event = e });
                    if (S.Empties() == 0) { End(rep, MatchResult.Draw, null); return rep; }
                    continue;
                }
                // Gravita'
                GravityHappened = true;
                rep.Steps.Add(new Step { Kind = StepKind.Flip, Event = e });
                if (lo == LineOutcome.Both) { var cells = S.AllLineCells(Piece.Hum); cells.AddRange(S.AllLineCells(Piece.Ai)); End(rep, MatchResult.Draw, cells); return rep; }
                if (lo == LineOutcome.HumOnly) { End(rep, MatchResult.Win, S.AllLineCells(Piece.Hum)); return rep; }
                if (lo == LineOutcome.AiOnly) { End(rep, MatchResult.Loss, S.AllLineCells(Piece.Ai)); return rep; }
                if (S.Empties() == 0) { End(rep, MatchResult.Draw, null); return rep; }
            }

            var ann = EventScheduler.TryAnnounce(Plan.Events, S, Ply, Pending, SystemEventsSoFar, _rnd);
            if (ann != null)
            {
                Pending.Add(ann); SystemEventsSoFar++;
                rep.Steps.Add(new Step { Kind = StepKind.Announce, Event = ann });
            }
            Turn = Piece.Other(Turn);
            return rep;
        }

        void End(MoveReport rep, MatchResult res, List<int[]> cells)
        {
            Over = true; Result = res; rep.Over = true; rep.Result = res;
            rep.Steps.Add(new Step { Kind = StepKind.End, Result = res, Cells = cells });
        }

        /// <summary>Mossa dell'avversario (calcolo pesante: chiamala su un thread di lavoro con un Analyzer tuo).</summary>
        public static int ChooseAiMove(Analyzer an, Position p, LevelPlan plan, Random rnd)
        {
            if (plan.Perfect) return an.PerfectMove(p.S, Piece.Ai);
            int depth = plan.Deeper > 0.0 && rnd.NextDouble() < plan.Deeper ? plan.Depth + 1 : plan.Depth;
            if (plan.Miss < 1.0 && Analyzer.Threatened(p) && rnd.NextDouble() >= plan.Miss) return an.Parry(p, plan.Blunder, depth, plan.NodeBudget, plan.ExactEmpties, rnd);
            return an.AiMove(p, plan.Blunder, depth, plan.NodeBudget, plan.ExactEmpties, rnd);
        }
    }
}
