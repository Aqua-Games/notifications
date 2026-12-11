// Pure rules: candidates from the game + the local clock -> what really gets scheduled.
using System;
using System.Collections.Generic;

namespace AquaGames.Notifications
{
    public class PlannedNote
    {
        public DateTime fire;                 // local time
        public string title, body;
        public string route = "";             // where a tap leads; the game decides what it means
        public string channel = "rewards";    // Android channel id, iOS thread id
        public int priority;                  // highest wins the day
        /// <summary>One note per calendar day, so the day number is a stable id.</summary>
        public int Id => (int)(fire.Date - new DateTime(2020, 1, 1)).TotalDays;
        public override string ToString() => $"{fire:ddd dd HH:mm} {title} | {body}";
    }

    public static class NotificationPlanner
    {
        /// <summary>Snaps every candidate into the allowed window, drops those too soon or too far,
        /// keeps the highest priority per calendar day. Sorted by fire time. Does not modify the input.</summary>
        public static List<PlannedNote> Plan(IEnumerable<PlannedNote> candidates, DateTime now, NotifyConfig config)
        {
            var byDay = new Dictionary<DateTime, PlannedNote>();
            var earliest = now.AddMinutes(config.minDelayMinutes);
            var latest = now.AddDays(config.horizonDays + 0.5);
            foreach (var c in candidates)
            {
                var when = Snap(c.fire, config);
                if (when < earliest || when > latest) continue;
                if (byDay.TryGetValue(when.Date, out var current) && current.priority >= c.priority) continue;
                byDay[when.Date] = new PlannedNote { fire = when, title = c.title, body = c.body, route = c.route, channel = c.channel, priority = c.priority };
            }
            var result = new List<PlannedNote>(byDay.Values);
            result.Sort((a, b) => a.fire.CompareTo(b.fire));
            return result;
        }

        /// <summary>Before the window: same day at its start. After it: next day at its start.</summary>
        public static DateTime Snap(DateTime t, NotifyConfig config)
        {
            var minute = t.Hour * 60 + t.Minute;
            if (minute < config.windowStartMinute) return t.Date.AddMinutes(config.windowStartMinute);
            if (minute > config.windowEndMinute) return t.Date.AddDays(1).AddMinutes(config.windowStartMinute);
            return t;
        }
    }
}
