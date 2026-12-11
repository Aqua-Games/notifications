// Create via Assets > Create > Aqua > Notification Build Settings and assign the icons.
using UnityEngine;

namespace AquaGames.Notifications.EditorTools
{
    [CreateAssetMenu(menuName = "Aqua/Notification Build Settings", fileName = "NotificationBuildSettings")]
    public class NotificationBuildSettings : ScriptableObject
    {
        [Tooltip("White silhouette on transparent background")] public Texture2D smallIcon;
        [Tooltip("Usually the app icon")] public Texture2D largeIcon;
    }
}
