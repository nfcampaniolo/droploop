using System;
using NUnit.Framework;
using Catena4.Notifications;

namespace Catena4.Tests
{
    public class ReminderTests
    {
        static readonly DateTime Noon = new DateTime(2026, 5, 4, 12, 0, 0);

        [Test]
        public void SaltaOggiSeIlProblemaEFattoOLOraEPassata()
        {
            Assert.AreEqual(Noon.Date.AddHours(19), Reminders.FireTime(Noon, 0, 19, false));
            Assert.IsNull(Reminders.FireTime(Noon, 0, 19, true));
            Assert.IsNull(Reminders.FireTime(Noon, 0, 9, false));
        }

        [Test]
        public void UnoAlGiornoAllOraScelta()
        {
            for (int d = 1; d < Reminders.DaysAhead; d++)
                Assert.AreEqual(Noon.Date.AddDays(d).AddHours(19), Reminders.FireTime(Noon, d, 19, true));
        }
    }
}
