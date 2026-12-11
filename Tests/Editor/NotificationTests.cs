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
    }
}
