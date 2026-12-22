using System;
using System.Collections.Generic;
using UnityEngine;

namespace AquaGames.Notifications
{
    [Serializable]
    public class NotifyChannel
    {
        public string id, name, description;
    }

    [Serializable]
    public class NotifyConfig
    {
        public const string SmallIconId = "icon_small", LargeIconId = "icon_large";

        [Header("Allowed local time, minutes after midnight")]
        public int windowStartMinute = 9 * 60;
        public int windowEndMinute = 21 * 60 + 30;

        [Header("Planning")]
        public int horizonDays = 14;
        public int minDelayMinutes = 90;
        public int defaultMinute = 18 * 60 + 30;

        [Header("Second note a day (off = one a day)")]
        [Tooltip("Lets notes marked evening (for example a streak that ends tonight) come as a second note on a day.")]
        public bool eveningSlot = false;
        [Tooltip("An evening note must fire at or after this minute; earlier ones count as normal notes.")]
        public int eveningFromMinute = 19 * 60;
        [Tooltip("Closer than this to the day's other note: only the higher priority of the two is kept.")]
        public int eveningGapMinutes = 120;

        [Header("Permission card")]
        public int maxPrompts = 2;
        public int daysBetweenPrompts = 3;

        [Header("Android")]
        public Color androidColor = new(0.18f, 0.43f, 0.33f);
        public List<NotifyChannel> channels = new()
        {
            new NotifyChannel { id = "rewards", name = "Rewards", description = "Rewards that are ready" },
            new NotifyChannel { id = "events", name = "Events", description = "Live events" },
        };
    }
}
