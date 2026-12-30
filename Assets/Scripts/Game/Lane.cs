using System;
using System.Threading.Tasks;
using Catena4.Core;

namespace Catena4.Game
{
    /// <summary>
    /// Un Analyzer con la sua coda: i calcoli girano fuori dal thread principale e uno alla volta. Se si esce da una partita con un
    /// calcolo ancora in corso, la partita nuova aspetta il suo turno invece di usare lo stesso Analyzer da due thread.
    /// </summary>
    public sealed class Lane
    {
        readonly Analyzer _an;
        public Lane() : this(Solver.DefaultLog) { }
        public Lane(int tableLog) { _an = new Analyzer(tableLog); }
        Task _tail = Task.CompletedTask;
        /// <summary>Durata dell'ultimo calcolo e massimo della sessione (ms), per la diagnostica sul telefono.</summary>
        public double LastMs, MaxMs;

        /// <summary>Da chiamare dal thread principale, passando solo copie (Snapshot).</summary>
        public Task<T> Run<T>(Func<Analyzer, T> work)
        {
            var next = _tail.ContinueWith(_ =>
            {
                var t0 = DateTime.UtcNow;
                T res = work(_an);
                LastMs = (DateTime.UtcNow - t0).TotalMilliseconds;
                if (LastMs > MaxMs) MaxMs = LastMs;
                return res;
            }, TaskScheduler.Default);
            _tail = next;
            return next;
        }
    }
}
