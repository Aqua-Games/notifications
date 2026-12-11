using System.Collections.Generic;
using AquaGames.Notifications;
using UnityEngine;

public class NotificationsExample : MonoBehaviour
{
    [SerializeField] NotifyConfig config = new();
    NotificationService notes;

    void Start()
    {
        notes = new NotificationService(config);
        Handle(notes.OnResume());
    }

    void Update() => notes.Update();

    void OnApplicationPause(bool paused)
    {
        if (notes == null) return;
        if (paused) notes.OnLeave(Candidates());
        else Handle(notes.OnResume());
    }

    void OnApplicationQuit() => notes?.OnLeave(Candidates());

    // Build these from real game state: only promise what the game gives.
    IEnumerable<PlannedNote> Candidates()
    {
        yield return new PlannedNote { fire = notes.AtUsualTime(1), title = "Daily reward ready", body = "Claim it today.", route = "daily", priority = 50 };
        foreach (var day in new[] { 3, 7, 14 })
            yield return new PlannedNote { fire = notes.AtUsualTime(day), title = "Welcome back", body = "Your gift is waiting.", route = "lobby", priority = 80 };
    }

    void Handle(ResumeInfo info)
    {
        if (info.route != null) Debug.Log("Open screen: " + info.route);
        if (info.daysAway >= 3) Debug.Log("Give the welcome back gift");
    }

    // Hook to your UI: if (ShouldAsk) show your card, then call Answer.
    public bool ShouldAsk => notes.ShouldAsk;
    public void Answer(bool yes) => notes.AnswerPrompt(yes);
}
