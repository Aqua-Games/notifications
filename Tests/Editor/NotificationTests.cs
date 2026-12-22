using System;
using NUnit.Framework;

namespace AquaGames.Notifications.Tests
{
    public class NotificationTests
    {
        class MemoryStore : INotifyStore
        {
            NotifyState state = new();
            public NotifyState Load() => state;
            public void Save(NotifyState s) => state = s;
        }

        // Android-like notifier: one "Don't allow" leaves the system dialog available once more
        class RetryNotifier : LogNotifier, IPermissionRetry
        {
            public bool CanAskAgain { get; set; }
            public int Retries;
            public void RetryPermission() => Retries++;
        }

        static readonly NotifyConfig Config = new();
        static readonly DateTime Now = new(2026, 3, 2, 12, 0, 0);
        static PlannedNote Note(DateTime fire, int priority = 1, string title = "t") => new() { fire = fire, priority = priority, title = title };

        [Test]
        public void SnapsIntoWindow()
        {
            Assert.AreEqual(new DateTime(2026, 3, 3, 9, 0, 0), NotificationPlanner.Snap(new DateTime(2026, 3, 3, 4, 0, 0), Config));
            Assert.AreEqual(new DateTime(2026, 3, 4, 9, 0, 0), NotificationPlanner.Snap(new DateTime(2026, 3, 3, 23, 0, 0), Config));
        }

        [Test]
        public void OnePerDayHighestPriorityAndLimits()
        {
            var plan = NotificationPlanner.Plan(new[]
            {
                Note(Now.AddDays(1), 1, "low"), Note(Now.AddDays(1).AddHours(2), 9, "high"),
                Note(Now.AddMinutes(10)), Note(Now.AddDays(30)),
            }, Now, Config);
            Assert.AreEqual(1, plan.Count);
            Assert.AreEqual("high", plan[0].title);
        }

        [Test]
        public void EveningSlot()
        {
            var cfg = new NotifyConfig { eveningSlot = true };
            PlannedNote Ev(DateTime t, int p, string title) { var n = Note(t, p, title); n.evening = true; return n; }
            var d1 = Now.Date.AddDays(1); var d2 = d1.AddDays(1); var d3 = d2.AddDays(1);
            var plan = NotificationPlanner.Plan(new[]
            {
                Note(d1.AddHours(17), 60, "daily1"), Ev(d1.AddHours(20.5), 95, "risk1"),   // 3.5 h apart: both
                Note(d2.AddHours(19.5), 60, "daily2"), Ev(d2.AddHours(20.5), 95, "risk2"),   // 1 h apart: the higher one
                Ev(d3.AddHours(20.5), 95, "risk3"),                                          // alone: normal slot
                Ev(d3.AddDays(1).AddHours(15), 95, "early"), Note(d3.AddDays(1).AddHours(10), 99, "main4"),   // before 19:00: a normal note
            }, Now, cfg);
            CollectionAssert.AreEqual(new[] { "daily1", "risk1", "risk2", "risk3", "main4" }, plan.ConvertAll(n => n.title));
            Assert.IsTrue(plan[1].evening); Assert.IsFalse(plan[2].evening); Assert.IsFalse(plan[3].evening);
            Assert.AreEqual(plan[0].Id + PlannedNote.EveningIdBase, plan[1].Id);
            var off = NotificationPlanner.Plan(new[] { Note(d1.AddHours(17), 60, "daily1"), Ev(d1.AddHours(20.5), 95, "risk1") }, Now, Config);
            CollectionAssert.AreEqual(new[] { "risk1" }, off.ConvertAll(n => n.title));   // slot off: one a day as before
        }

        [Test]
        public void ServiceFlow()
        {
            var time = new DateTimeOffset(Now, TimeSpan.Zero);
            var log = new LogNotifier();
            var s = new NotificationService(Config, log, new MemoryStore(), () => time);
            s.OnResume();
            Assert.AreEqual(12 * 60, s.PreferredMinute);
            Assert.IsEmpty(s.OnLeave(new[] { Note(s.AtUsualTime(1)) }), "no permission, nothing scheduled");
            Assert.IsTrue(s.ShouldAsk);
            s.AnswerPrompt(false);
            Assert.IsFalse(s.ShouldAsk);
            time = time.AddDays(3);
            Assert.IsTrue(s.ShouldAsk);
            s.AnswerPrompt(true);
            s.OnLeave(new[] { Note(s.AtUsualTime(1)) });
            Assert.AreEqual(1, log.Scheduled.Count);
            time = time.AddDays(4);
            log.PendingTap = "market";
            var info = s.OnResume();
            Assert.AreEqual("market", info.route);
            Assert.AreEqual(4, info.daysAway);
            Assert.IsEmpty(log.Scheduled);
        }

        [Test]
        public void DeniedOnceAsksAgainOnAndroidOnly()
        {
            var time = new DateTimeOffset(Now, TimeSpan.Zero);
            var android = new RetryNotifier { Permission = NotifyPermission.Denied, CanAskAgain = true };
            var s = new NotificationService(Config, android, new MemoryStore(), () => time);
            Assert.IsTrue(s.ShouldAsk, "denied once: the card may come back");
            s.AnswerPrompt(false);
            Assert.IsFalse(s.ShouldAsk, "the usual gap between cards still applies");
            time = time.AddDays(3);
            android.CanAskAgain = false;
            Assert.IsFalse(s.ShouldAsk, "denied for good: no card");
            Assert.IsFalse(s.SetEnabled(true), "the switch reports the denial");
            Assert.AreEqual(1, android.Retries, "the switch asked again or opened the settings page");

            var ios = new LogNotifier { Permission = NotifyPermission.Denied };   // no IPermissionRetry
            var t = new NotificationService(Config, ios, new MemoryStore(), () => time);
            Assert.IsFalse(t.ShouldAsk);
            Assert.IsFalse(t.SetEnabled(true));
            Assert.AreEqual(NotifyPermission.Denied, ios.Permission, "never asked again");
        }
    }
}
