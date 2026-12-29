using System;
#if CATENA_NOTIFICATIONS && (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using UnityEngine;
using Unity.Notifications;
#endif

namespace Catena4.Notifications
{
    /// <summary>
    /// Promemoria locali: al massimo uno al giorno, all'ora scelta, mai se il problema di oggi e' gia' fatto.
    /// Le notifiche locali si programmano in anticipo, quindi a ogni cambiamento si cancella tutto e si riprogramma.
    /// Dopo DaysAhead giorni senza aprire il gioco i promemoria smettono da soli.
    /// </summary>
    public static class Reminders
    {
        public const int DaysAhead = 7;

        /// <summary>Testi neutri e utili: mai colpevolizzare per la serie.</summary>
        public static string TextFor(int dayOffset, int riscatti)
        {
            if (riscatti > 0 && dayOffset % 3 == 2) return riscatti == 1 ? "Hai 1 Riscatto da fare" : "Hai " + riscatti + " Riscatti da fare";
            return "Il problema di oggi è pronto";
        }

        /// <summary>Quando deve suonare il promemoria del giorno `now + dayOffset`; null se quel giorno non serve.</summary>
        public static DateTime? FireTime(DateTime now, int dayOffset, int hour, bool dailyDoneToday)
        {
            var at = now.Date.AddDays(dayOffset).AddHours(hour);
            if (dayOffset == 0 && (dailyDoneToday || at <= now)) return null;
            return at;
        }

#if CATENA_NOTIFICATIONS && (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        static bool _ready;
        static void Init()
        {
            if (_ready) return;
            var args = NotificationCenterArgs.Default;
            args.AndroidChannelId = "promemoria";
            args.AndroidChannelName = "Promemoria";
            args.AndroidChannelDescription = "Al massimo un promemoria al giorno";
            NotificationCenter.Initialize(args);
            _ready = true;
        }

        public static void RequestPermission()
        {
            try { Init(); NotificationCenter.RequestPermission(); }
            catch (Exception e) { Debug.LogWarning("Notifiche: " + e.Message); }
        }

        public static void Reschedule(bool enabled, int hour, bool dailyDoneToday, int riscatti)
        {
            try
            {
                Init();
                NotificationCenter.CancelAllScheduledNotifications();
                if (!enabled) return;
                var now = DateTime.Now;
                for (int d = 0; d < DaysAhead; d++)
                {
                    var at = FireTime(now, d, hour, dailyDoneToday);
                    if (at == null) continue;
                    NotificationCenter.ScheduleNotification(new Notification { Title = "Catena 4", Text = TextFor(d, riscatti) },
                                                            new NotificationDateTimeSchedule(at.Value));
                }
            }
            catch (Exception e) { Debug.LogWarning("Notifiche: " + e.Message); }
        }
#else
        public static void RequestPermission() { }
        public static void Reschedule(bool enabled, int hour, bool dailyDoneToday, int riscatti) { }
#endif
    }
}
