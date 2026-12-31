using System;
using System.Collections.Generic;
using System.Threading;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// Calcola la revisione delle mosse in sottofondo, dall'ultima alla prima. In dropLoop parte con la partita e segue le mosse man mano che
    /// si giocano, cosi' alla fine resta poco da aspettare. Non mostra niente: i risultati si vedono solo nella ReviewScreen, quando ci sono tutti.
    /// </summary>
    public sealed class ReviewJob
    {
        readonly Lane _lane;
        readonly List<PlayedMove> _h;           // la lista viva della partita: si legge solo dal thread principale
        readonly CancellationTokenSource _stop;

        public ReviewJob(Lane lane, List<PlayedMove> history, CancellationToken ct)
        {
            _lane = lane; _h = history; _stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Run();
        }

        public int Count { get { return _h.Count; } }
        public int Ready { get { int n = 0; foreach (var m in _h) if (m.Review != null) n++; return n; } }
        /// <summary>Un calcolo e' andato in errore: chi aspetta deve smettere.</summary>
        public bool Broken { get; private set; }
        public void Stop() { _stop.Cancel(); }

        async void Run()
        {
            var ct = _stop.Token;
            try
            {
                while (true)
                {
                    int at = _h.FindLastIndex(m => m.Review == null);
                    if (at < 0) { await Anim.Frame(ct); continue; }
                    var move = _h[at];
                    var r = await Anim.Await(_lane.Run(an =>
                    {
                        an.Cancel = ct;
                        try { return ct.IsCancellationRequested ? null : Reviewer.Analyze(an, move); }
                        finally { an.Cancel = CancellationToken.None; }
                    }), ct);
                    if (r == null) return;
                    move.Review = r;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Broken = true; UnityEngine.Debug.LogException(e); }
        }
    }
}
