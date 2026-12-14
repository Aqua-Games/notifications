// The whole flow, no UI: clear on open, plan on leave, tap routing, usual play hour, permission prompt rules.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AquaGames.Notifications
{
    [Serializable]
    public class NotifyState
    {
        public bool on = true;
        public int prompts;
        public long promptAfterUnix;
        public long lastSeenUnix;
        public List<int> sessionMinutes = new();
    }

    public struct ResumeInfo
    {
        public string route;   // tapped notification, or null
        public int daysAway;   // calendar days since the last leave
    }

    public interface INotifyStore
    {
        NotifyState Load();
        void Save(NotifyState state);
    }

    public class PlayerPrefsStore : INotifyStore
    {
        const string Key = "aqua-notif-state";
        public NotifyState Load() => JsonUtility.FromJson<NotifyState>(PlayerPrefs.GetString(Key, "")) ?? new NotifyState();
        public void Save(NotifyState state)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }
    }

    public class NotificationService
    {
        const int SameSessionSeconds = 30 * 60; // OS dialog, store sheet, quick app switch

        readonly NotifyConfig config;
        readonly INotifier notifier;
        readonly INotifyStore store;
        readonly Func<DateTimeOffset> clock;
        readonly NotifyState state;

        public NotificationService(NotifyConfig config, INotifier notifier = null, INotifyStore store = null, Func<DateTimeOffset> clock = null)
        {
            this.config = config;
            this.notifier = notifier ?? Notifier.Create(config);
            this.store = store ?? new PlayerPrefsStore();
            this.clock = clock ?? (() => DateTimeOffset.Now);
            state = this.store.Load();
        }

        public INotifier Backend => notifier;
        public bool Enabled => state.on;
        public bool Allowed => state.on && notifier.Permission == NotifyPermission.Granted;

        /// <summary>Median start time of the last 7 sessions.</summary>
        public int PreferredMinute => state.sessionMinutes.Count == 0
            ? config.defaultMinute
            : state.sessionMinutes.OrderBy(m => m).ElementAt(state.sessionMinutes.Count / 2);

        /// <summary>The usual play time, <paramref name="dayOffset"/> days from today.</summary>
        public DateTime AtUsualTime(int dayOffset) => clock().DateTime.Date.AddDays(dayOffset).AddMinutes(PreferredMinute);

        /// <summary>Call on app start and on every return to the foreground.</summary>
        public ResumeInfo OnResume()
        {
            notifier.CancelAll();
            var now = clock();
            var daysAway = state.lastSeenUnix <= 0 ? 0
                : (now.DateTime.Date - DateTimeOffset.FromUnixTimeSeconds(state.lastSeenUnix).ToOffset(now.Offset).Date).Days;
            if (state.lastSeenUnix == 0 || now.ToUnixTimeSeconds() - state.lastSeenUnix >= SameSessionSeconds)
            {
                state.sessionMinutes.Add(now.Hour * 60 + now.Minute);
                if (state.sessionMinutes.Count > 7) state.sessionMinutes.RemoveAt(0);
            }
            store.Save(state);
            return new ResumeInfo { route = notifier.ConsumeTappedRoute(), daysAway = daysAway };
        }

        /// <summary>Call on pause and quit. Returns what was scheduled.</summary>
        public List<PlannedNote> OnLeave(IEnumerable<PlannedNote> candidates)
        {
            state.lastSeenUnix = clock().ToUnixTimeSeconds();
            store.Save(state);
            notifier.CancelAll();
            if (!Allowed) return new List<PlannedNote>();
            var plan = NotificationPlanner.Plan(candidates, clock().DateTime, config);
            foreach (var note in plan) notifier.Schedule(note);
            return plan;
        }

        /// <summary>Show your own explanation card now? Call at a good moment, never on first launch.</summary>
        public bool ShouldAsk => state.on && state.prompts < config.maxPrompts && clock().ToUnixTimeSeconds() >= state.promptAfterUnix
            && CanAsk(notifier.Permission);

        // never asked, or (Android) denied once while the system would still show its dialog
        bool CanAsk(NotifyPermission p) => p == NotifyPermission.Unknown
            || (p == NotifyPermission.Denied && notifier is IPermissionRetry r && r.CanAskAgain);

        /// <summary>The player's answer on your card. Only "yes" opens the OS dialog.</summary>
        public void AnswerPrompt(bool yes)
        {
            state.prompts++;
            state.promptAfterUnix = clock().ToUnixTimeSeconds() + config.daysBetweenPrompts * 86400L;
            if (yes)
            {
                state.on = true;
                notifier.RequestPermission();
            }
            store.Save(state);
        }

        /// <summary>Settings switch. False = the OS permission is off; only the phone's Settings can change it (Android
        /// opens them when it cannot ask again).</summary>
        public bool SetEnabled(bool on)
        {
            state.on = on;
            store.Save(state);
            if (!on)
            {
                notifier.CancelAll();
                return true;
            }
            var p = notifier.Permission;
            if (p == NotifyPermission.Unknown) notifier.RequestPermission();
            // Android asks again, or opens the app's notification settings when the system will not ask
            else if (p == NotifyPermission.Denied && notifier is IPermissionRetry r) r.RetryPermission();
            return notifier.Permission != NotifyPermission.Denied;
        }

        /// <summary>Call every frame (releases the iOS permission request).</summary>
        public void Update() => notifier.Update();
    }
}
