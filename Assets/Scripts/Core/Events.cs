using System;
using System.Collections.Generic;

namespace Catena4.Core
{
    public enum EventKind { Gravity, Intruder, Turbo }
    public enum EventSource { System, Player }

    /// <summary>
    /// Un evento programmato. Si "attiva" subito dopo che sono state giocate AtPly mosse in totale (di entrambi).
    /// Gli eventi di sistema vengono annunciati LeadPlies mosse prima: il giocatore ha il tempo di prepararsi.
    /// </summary>
    public sealed class GameEvent
    {
        public EventKind Kind;
        public EventSource Source;
        public int AnnouncedAtPly;
        public int AtPly;
        public int Col = -1;     // solo Intruso: colonna in cui cade (se nel frattempo e' piena, nella prima libera a destra, circolare)

        public GameEvent Copy() { return (GameEvent)MemberwiseClone(); }
        public int Remaining(int ply) { return AtPly - ply; }
    }

    public sealed class EventRules
    {
        public double ChancePerPly;   // probabilita' di annunciare un evento a ogni mossa, se se ne puo' annunciare uno
        public int MaxEvents;         // eventi di sistema per partita
        public int MinPly = 6;        // niente eventi nelle prime mosse
        public int CutoffEmpties = 14; // niente eventi quando restano poche caselle: il finale resta esatto
        public bool Gravity = true, Intruder = true, Turbo = true;     // quali possono capitare
    }

    public static class EventScheduler
    {
        public const int LeadPlies = 4;       // "annunciati con 4 mosse di anticipo"
        public const int TurboPlies = 6;      // durata del Turbo: orologio a velocita' doppia per 6 mosse

        /// <summary>
        /// Chiamata dopo ogni mossa. Ritorna un nuovo evento annunciato oppure null.
        /// pending: eventi gia' in coda (se ce n'e' uno di sistema non se ne annuncia un altro: uno alla volta).
        /// </summary>
        public static GameEvent TryAnnounce(EventRules rules, State s, int ply, IList<GameEvent> pending, int systemEventsSoFar, Random rnd)
        {
            if (rules == null || rules.MaxEvents <= systemEventsSoFar) return null;
            if (ply < rules.MinPly) return null;
            foreach (var e in pending) if (e.Source == EventSource.System) return null;
            // l'evento scatta tra LeadPlies mosse: serve che a quel punto restino abbastanza caselle
            if (s.Empties() - LeadPlies < rules.CutoffEmpties) return null;
            if (rnd.NextDouble() >= rules.ChancePerPly) return null;

            bool neutralFree = rules.Intruder && s.NeutralCount() == 0;
            foreach (var e in pending) if (e.Kind == EventKind.Intruder) neutralFree = false;
            double wG = rules.Gravity ? 0.40 : 0.0, wI = neutralFree ? 0.35 : 0.0, wT = rules.Turbo ? 0.25 : 0.0;
            if (wG + wI + wT <= 0.0) return null;
            double x = rnd.NextDouble() * (wG + wI + wT);
            var ev = new GameEvent { Source = EventSource.System, AnnouncedAtPly = ply, AtPly = ply + LeadPlies };
            if (x < wG) ev.Kind = EventKind.Gravity;
            else if (x < wG + wI) { ev.Kind = EventKind.Intruder; ev.Col = rnd.Next(7); }
            else ev.Kind = EventKind.Turbo;
            return ev;
        }

        /// <summary>Colonna effettiva dell'Intruso, o -1 se la scacchiera e' piena.</summary>
        public static int IntruderColumn(State s, int wanted)
        {
            for (int i = 0; i < 7; i++) { int c = (wanted + i) % 7; if (s.H[c] < 6) return c; }
            return -1;
        }
    }
}

namespace Catena4.Core
{
    public enum SpecialKind { None, Gravity, Intruder }
    public enum LineOutcome { None, HumOnly, AiOnly, Both }

    /// <summary>Effetto degli eventi sulla scacchiera. Usato sia dalla partita sia dalla ricerca, cosi' le regole sono una sola.</summary>
    public static class EventFx
    {
        /// <summary>
        /// Applica l'evento a s. Gravita': ribalta le colonne e controlla le linee (entrambi = patta).
        /// Intruso: cade la pedina neutra (col/row dicono dove, -1 se la scacchiera era piena). Turbo: nessun effetto sul tavolo.
        /// </summary>
        public static LineOutcome Apply(State s, GameEvent e, out int col, out int row)
        {
            col = -1; row = -1;
            if (e.Kind == EventKind.Gravity)
            {
                s.Flip();
                bool h = s.HasLineFast(Piece.Hum), a = s.HasLineFast(Piece.Ai);
                return h && a ? LineOutcome.Both : h ? LineOutcome.HumOnly : a ? LineOutcome.AiOnly : LineOutcome.None;
            }
            if (e.Kind == EventKind.Intruder)
            {
                int c = EventScheduler.IntruderColumn(s, e.Col);
                if (c >= 0) { col = c; row = s.Drop(c, Piece.Neu); }
            }
            return LineOutcome.None;
        }
    }
}
