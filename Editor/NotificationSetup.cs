// Applies the Mobile Notifications project settings from the NotificationBuildSettings asset, before every build.
using Unity.Notifications;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AquaGames.Notifications.EditorTools
{
    public class NotificationSetup : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Apply();

        [MenuItem("Tools/Aqua/Apply Notification Settings")]
        public static void Apply()
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(NotificationBuildSettings));
            if (guids.Length == 0)
            {
                Debug.LogWarning("[notifications] no NotificationBuildSettings asset: icons and project settings left as they are");
                return;
            }
            var s = AssetDatabase.LoadAssetAtPath<NotificationBuildSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
            NotificationSettings.AndroidSettings.ClearDrawableResources();
            Add(NotifyConfig.SmallIconId, s.smallIcon, NotificationIconType.Small);
            Add(NotifyConfig.LargeIconId, s.largeIcon, NotificationIconType.Large);
            NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart = true;
            // Exact alarms where they need no permission (Android 11 and older, where an inexact alarm can come many
            // hours late). Android 12+ would need the exact-alarm permission, which is not declared, so alarms stay
            // inexact there (up to about an hour late: plan with that margin)
            NotificationSettings.AndroidSettings.ExactSchedulingOption = AndroidExactSchedulingOption.ExactWhenAvailable;
            NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false; // your card asks first
            NotificationSettings.iOSSettings.AddRemoteNotificationCapability = false;
            AssetDatabase.SaveAssets();
        }

        static void Add(string id, Texture2D texture, NotificationIconType type)
        {
            if (texture == null) return;
            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) is TextureImporter ti && !ti.isReadable)
            {
                ti.isReadable = true; // the package copies the pixels into Android drawables
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            NotificationSettings.AndroidSettings.AddDrawableResource(id, texture, type);
        }
    }
}
