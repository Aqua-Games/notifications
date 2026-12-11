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
    public class AndroidNotifier : INotifier
    {
        const string Handled = "aqua-notif-handled";
        readonly NotifyConfig config;
        PermissionRequest request;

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

        public string ConsumeTappedRoute()
        {
            var intent = AndroidNotificationCenter.GetLastNotificationIntent();
            if (intent == null) return null;
            var key = $"{intent.Id}:{intent.Notification.FireTime.Ticks}";
            if (PlayerPrefs.GetString(Handled, "") == key) return null;
            PlayerPrefs.SetString(Handled, key);
            PlayerPrefs.Save();
            return intent.Notification.IntentData;
        }

        public void Update() { }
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
                Data = n.route,
                ShowInForeground = false,
                ThreadIdentifier = n.channel,
                Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = wait, Repeats = false },
            });
        }

        public string ConsumeTappedRoute()
        {
            var n = iOSNotificationCenter.GetLastRespondedNotification();
            if (n == null) return null;
            var key = n.Identifier + ":" + n.Data;
            if (PlayerPrefs.GetString(Handled, "") == key) return null;
            PlayerPrefs.SetString(Handled, key);
            PlayerPrefs.Save();
            return n.Data;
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
