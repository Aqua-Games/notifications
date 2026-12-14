// Platform layer over com.unity.mobile.notifications: permission, channels, schedule, cancel, tapped route.
// The editor / desktop back end only records what would be scheduled.
using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#elif UNITY_IOS && !UNITY_EDITOR
using Unity.Notifications.iOS;
#endif

namespace AquaGames.Notifications
{
    public enum NotifyPermission { Unknown, Pending, Granted, Denied }

    public interface INotifier
    {
        NotifyPermission Permission { get; }
        /// <summary>Shows the OS dialog when the OS needs one. Poll Permission until it leaves Pending.</summary>
        void RequestPermission();
        void CancelAll();
        void Schedule(PlannedNote note);
        /// <summary>Route of the notification that opened or resumed the app (once), else null.</summary>
        string ConsumeTappedRoute();
        void Update();
    }

    /// <summary>
    /// A platform where a denied permission can be asked for again (Android: the system shows
    /// its dialog once more after a single "Don't allow"; iOS never does, so the iOS notifier does not implement it).
    /// </summary>
    public interface IPermissionRetry
    {
        /// <summary>The system dialog would show again (denied once, not for good).</summary>
        bool CanAskAgain { get; }
        /// <summary>Asks again when the system can show its dialog, else opens the app's notification settings.</summary>
        void RetryPermission();
    }

    public static class Notifier
    {
        public static INotifier Create(NotifyConfig config)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidNotifier(config);
#elif UNITY_IOS && !UNITY_EDITOR
            return new IosNotifier();
#else
            return new LogNotifier();
#endif
        }
    }

    public class LogNotifier : INotifier
    {
        public readonly List<PlannedNote> Scheduled = new();
        public string PendingTap;
        public NotifyPermission Permission { get; set; } = NotifyPermission.Unknown;
        public void RequestPermission() => Permission = NotifyPermission.Granted;
        public void CancelAll() => Scheduled.Clear();
        public void Schedule(PlannedNote note) => Scheduled.Add(note);
        public string ConsumeTappedRoute()
        {
            var route = PendingTap;
            PendingTap = null;
            return route;
        }
        public void Update() { }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    public class AndroidNotifier : INotifier, IPermissionRetry
    {
        const string Handled = "aqua-notif-handled";
        const string IdExtra = "com.unity.NotificationID";    // the tap intent's note id (Unity Mobile Notifications)
        const int LaunchedFromHistory = 0x00100000;           // Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY
        readonly NotifyConfig config;
        PermissionRequest request;
        bool settingsIfNoDialog;   // RetryPermission found no dialog to show: open the settings page
        float requestAt;

        public AndroidNotifier(NotifyConfig config)
        {
            this.config = config;
            AndroidNotificationCenter.Initialize();
            foreach (var c in config.channels)
                AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(c.id, c.name, c.description, Importance.Default));
        }

        public NotifyPermission Permission
        {
            get
            {
                if (request != null && request.Status == PermissionStatus.RequestPending) return NotifyPermission.Pending;
                return AndroidNotificationCenter.UserPermissionToPost switch
                {
                    PermissionStatus.Allowed => NotifyPermission.Granted,
                    PermissionStatus.NotRequested => NotifyPermission.Unknown,
                    PermissionStatus.RequestPending => NotifyPermission.Pending,
                    _ => NotifyPermission.Denied,
                };
            }
        }

        public void RequestPermission() => request = new PermissionRequest();
        public void CancelAll() => AndroidNotificationCenter.CancelAllNotifications(); // scheduled and in the tray

        // Denied is not final on Android. One "Don't allow" leaves the system dialog available once more;
        // after two (or with notifications blocked in the phone's Settings) only the settings page can turn them on.
        public bool CanAskAgain => AndroidNotificationCenter.ShouldShowPermissionToPostRationale;

        public void RetryPermission()
        {
            var status = AndroidNotificationCenter.UserPermissionToPost;
            if (status == PermissionStatus.Allowed) return;
            if (status == PermissionStatus.NotificationsBlockedForApp) { AndroidNotificationCenter.OpenNotificationSettings(); return; }
            // a request the system answers at once (no dialog shown) opens the settings page instead (Update)
            settingsIfNoDialog = !AndroidNotificationCenter.ShouldShowPermissionToPostRationale;
            requestAt = Time.realtimeSinceStartup;
            request = new PermissionRequest();
        }

        public void Schedule(PlannedNote n)
        {
            var a = new AndroidNotification
            {
                Title = n.title,
                Text = n.body,
                FireTime = n.fire,
                SmallIcon = NotifyConfig.SmallIconId,
                LargeIcon = NotifyConfig.LargeIconId,
                IntentData = n.route,
                ShouldAutoCancel = true,
                Color = config.androidColor,
            };
            AndroidNotificationCenter.SendNotificationWithExplicitID(a, n.channel, n.Id);
        }

        // The activity keeps the tap's intent until a new one arrives, so the same note id was read again on
        // every later resume (ad closed, screen unlocked, back from Recents) and found the NEW note the last leave
        // posted under that id. Now the id is taken out of the intent once read; an intent replayed from Recents
        // after the process died is ignored; a note whose fire time is still ahead was never shown, so never tapped.
        public string ConsumeTappedRoute()
        {
            AndroidNotificationIntentData intent;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var current = activity?.Call<AndroidJavaObject>("getIntent");
                if (current == null || !current.Call<bool>("hasExtra", IdExtra)) return null;
                bool replayed = (current.Call<int>("getFlags") & LaunchedFromHistory) != 0;
                intent = replayed ? null : AndroidNotificationCenter.GetLastNotificationIntent();
                current.Call("removeExtra", IdExtra);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[notifications] tapped note: " + e.Message);   // a lost route, never a crash
                return null;
            }
            if (intent == null) return null;
            if (intent.Notification.FireTime > DateTime.Now.AddMinutes(1)) return null;
            var key = $"{intent.Id}:{intent.Notification.FireTime.Ticks}";
            if (PlayerPrefs.GetString(Handled, "") == key) return null;
            PlayerPrefs.SetString(Handled, key);
            PlayerPrefs.Save();
            return intent.Notification.IntentData;
        }

        public void Update()
        {
            if (request == null || request.Status == PermissionStatus.RequestPending) return;
            // Answered with no dialog shown = denied for good: open the settings page. Android still starts its invisible
            // request screen, which pauses the game, so the answer reaches Unity 1-1.5 s after the request (measured
            // 1.2 s on a Redmi 12, Android 15; a 1 s limit never opened the page). A dialog the player did see and
            // declined leaves "can ask again" on, so that case never jumps to the settings page.
            float waited = Time.realtimeSinceStartup - requestAt;
            bool openSettings = settingsIfNoDialog && request.Status != PermissionStatus.Allowed && waited < 5f
                                && !AndroidNotificationCenter.ShouldShowPermissionToPostRationale;
            if (settingsIfNoDialog)
                Debug.Log($"[notifications] permission retry: {request.Status} after {waited:0.0} s, settings page: {openSettings}");
            request = null;
            settingsIfNoDialog = false;
            if (openSettings) AndroidNotificationCenter.OpenNotificationSettings();
        }
    }
#endif

#if UNITY_IOS && !UNITY_EDITOR
    public class IosNotifier : INotifier
    {
        const string Handled = "aqua-notif-handled";
        AuthorizationRequest request;

        public NotifyPermission Permission
        {
            get
            {
                if (request != null && !request.IsFinished) return NotifyPermission.Pending;
                return iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus switch
                {
                    AuthorizationStatus.Authorized => NotifyPermission.Granted,
                    AuthorizationStatus.Provisional => NotifyPermission.Granted,
                    AuthorizationStatus.Ephemeral => NotifyPermission.Granted,
                    AuthorizationStatus.Denied => NotifyPermission.Denied,
                    _ => NotifyPermission.Unknown,
                };
            }
        }

        public void RequestPermission() => request = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound, false);

        public void CancelAll()
        {
            iOSNotificationCenter.RemoveAllScheduledNotifications();
            iOSNotificationCenter.RemoveAllDeliveredNotifications();
        }

        public void Schedule(PlannedNote n)
        {
            var wait = n.fire - DateTime.Now;
            if (wait.TotalSeconds < 60) return;
            iOSNotificationCenter.ScheduleNotification(new iOSNotification
            {
                Identifier = "aqua-" + n.Id,
                Title = n.title,
                Body = n.body,
                // route|fire time: a later note with the same id and route is still a new tap (ConsumeTappedRoute
                // dedupes on the whole value and returns the route part)
                Data = n.route + "|" + n.fire.ToUniversalTime().Ticks,
                ShowInForeground = false,
                ThreadIdentifier = n.channel,
                Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = wait, Repeats = false },
            });
        }

        public string ConsumeTappedRoute()
        {
            var n = iOSNotificationCenter.GetLastRespondedNotification();
            if (n == null) return null;
            // Data is "route|stamp" (one stamp per posted note, so a later note of the same type and slot is a new
            // tap; notes posted by your own code may carry the route alone); the route is the part before '|'
            var key = n.Identifier + ":" + n.Data;
            if (PlayerPrefs.GetString(Handled, "") == key) return null;
            PlayerPrefs.SetString(Handled, key);
            PlayerPrefs.Save();
            var data = n.Data ?? "";
            int bar = data.IndexOf('|');
            return bar >= 0 ? data.Substring(0, bar) : data;
        }

        public void Update()
        {
            if (request == null || !request.IsFinished) return;
            request.Dispose();
            request = null;
        }
    }
#endif
}
