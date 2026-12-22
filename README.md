# Aqua Notifications

Local notifications for Unity games on Android and iOS. No server, no push service. Built on Unity's
`com.unity.mobile.notifications` 2.4.2 and extracted from Heartwood Guardians.

You decide **what** to say. The package decides **when**, asks for permission, and tells you which notification the
player tapped.

## Contents
1. [Install](#install)
2. [Set up](#set-up)
3. [Quick start](#quick-start)
4. [How it works](#how-it-works)
5. [API](#api)
6. [Settings](#settings-notifyconfig)
7. [Platform behaviour](#platform-behaviour)
8. [Testing](#testing)
9. [Troubleshooting](#troubleshooting)

## Install

Use one of the two, not both.

**A. Unity package file.** Assets > Import Package > Custom Package, pick `AquaNotifications-x.y.z.unitypackage`.
Files land in `Assets/AquaNotifications`. Unity Mobile Notifications is added automatically if it is missing
(needs internet).

**B. Git URL.** Package Manager > Add package from git URL:

    https://github.com/Aqua-Games/notifications.git#v1.0.2

The repository is private, so git on your machine must be signed in to GitHub. The dependency is resolved for you.

Requires Unity 6000.0 or newer. Tested on 6000.3.8f1.

## Set up

1. Assets > Create > Aqua > Notification Build Settings.
2. Assign the icons:
   - **Small icon:** white shape on a transparent background. Android draws only the alpha channel, so a coloured
     picture shows as a white square.
   - **Large icon:** usually your app icon.
3. Nothing else. The settings are applied before every build, or on demand with
   Tools > Aqua > Apply Notification Settings.

Applying them:
- **replaces** the drawable resources listed in Project Settings > Mobile Notifications;
- turns on rescheduling after a device reboot;
- uses exact alarms where they need no permission (Android 11 and older) and inexact ones on Android 12+ (no
  exact-alarm permission is declared);
- turns off the iOS permission prompt at launch and the remote notification capability.

Without a Notification Build Settings asset, your project settings are left alone and a warning is logged.

## Quick start

Add the sample (`NotificationsExample`) to an object in your first scene, or write your own:

```csharp
using System.Collections.Generic;
using AquaGames.Notifications;
using UnityEngine;

public class GameNotifications : MonoBehaviour
{
    NotificationService notes;

    void Start()
    {
        notes = new NotificationService(new NotifyConfig());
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

    IEnumerable<PlannedNote> Candidates()
    {
        yield return new PlannedNote
        {
            fire = notes.AtUsualTime(1),   // tomorrow, at the player's usual time
            title = "Daily reward ready",
            body = "Claim it today.",
            route = "daily",
            priority = 50,
        };
    }

    void Handle(ResumeInfo info)
    {
        if (info.route == "daily") { /* open your daily reward screen */ }
        if (info.daysAway >= 3) { /* give a welcome back gift */ }
    }
}
```

Keep this object alive across scenes (`DontDestroyOnLoad`) and create only one.

You also need two pieces of your own UI:

```csharp
// 1. At a good moment (for example after the first finished level), never on first launch:
if (notes.ShouldAsk) ShowMyCard();          // explain what you will send
// card buttons:
notes.AnswerPrompt(true);                   // "Yes": opens the system dialog
notes.AnswerPrompt(false);                  // "Not now"

// 2. Settings screen:
toggle.isOn = notes.Enabled;
if (!notes.SetEnabled(on)) ShowMessage("Allow notifications in your phone's Settings.");
```

## How it works

### The cycle

```
app opens / resumes  ->  OnResume()
                           cancel everything (scheduled and already shown)
                           record the session start time
                           return the tapped route and days away

app pauses / quits   ->  OnLeave(candidates)
                           save the leave time
                           cancel everything
                           stop here if switched off or not permitted
                           plan the candidates, schedule the result
```

Everything is planned again each time the player leaves, from the current game state. A notification therefore never
describes a reward that was already claimed.

### Planning rules

For each candidate, in this order:

1. **Time window.** Before 09:00 moves to 09:00 the same day. After 21:30 moves to 09:00 the next day.
2. **Too soon.** Less than 90 minutes from now is dropped.
3. **Too far.** More than 14.5 days from now is dropped.
4. **One per day.** Only the highest `priority` on each calendar day survives. On a tie the first one offered wins.
5. **Optional evening note (1.1.0).** With `eveningSlot = true` in `NotifyConfig`, a candidate with `evening = true` that fires at or
   after `eveningFromMinute` (default 19:00) competes for a second slot that day, for example "your streak ends tonight". It keeps its
   own id (`EveningIdBase` + day). Closer than `eveningGapMinutes` (default 120) to the day's other note: only the higher priority of
   the two stays. Alone on its day it simply takes the normal slot. Off by default: the planner then works exactly as in 1.0.x.

Example, player leaves Monday 12:00:

| Candidate | Priority | Result |
|---|---|---|
| Monday 12:30 "energy full" | 40 | dropped, too soon |
| Tuesday 18:30 "daily reward" | 50 | dropped, loses Tuesday |
| Tuesday 20:00 "streak ends" | 90 | scheduled |
| Wednesday 23:00 "chest ready" | 60 | moved to Thursday 09:00, scheduled |

### The player's usual time

`AtUsualTime(n)` is the median start time of the last 7 sessions, n days from today. Default is 18:30. Returning
within 30 minutes of leaving counts as the same session.

### Permission

No system dialog appears at launch. `ShouldAsk` is true only when the switch is on, the system has not been asked,
and your card was shown fewer than 2 times, at least 3 days apart. Only "Yes" opens the system dialog.

On Android one "Don't allow" is not final: while the system would still show its dialog, `ShouldAsk` offers your card
once more (same limits). `SetEnabled(true)` with the permission denied asks again, or opens the app's notification
settings page when the system will not show its dialog any more (two refusals, or blocked in the phone's Settings).
iOS shows its dialog only once; after that only the Settings app can change it.

The package does not decide the "good moment": call `ShouldAsk` where it fits your game.

### Tap routing

`route` is any string you choose, without `|`. It travels with the notification and comes back once from
`OnResume()` when the player taps it. If the player is mid-level, store it and open the screen when they reach the
menu. A later resume (an ad closed, back from the app switcher) is not a second tap.

## API

### NotificationService

| Member | What it does |
|---|---|
| `new NotificationService(config, notifier, store, clock)` | Only `config` is required; the rest are for tests or custom saving. |
| `OnResume()` | Returns `ResumeInfo { route, daysAway }`. `route` is null unless a notification was tapped. |
| `OnLeave(candidates)` | Plans and schedules. Returns the scheduled list. |
| `AtUsualTime(dayOffset)` | Local `DateTime` at the usual time. |
| `PreferredMinute` | The usual time in minutes after midnight. |
| `ShouldAsk` / `AnswerPrompt(yes)` | Your permission card. |
| `SetEnabled(on)` / `Enabled` | Settings switch. `SetEnabled` returns false when the system permission is denied (Android first asks again or opens the notification settings page). |
| `Allowed` | Switch on and permission granted. |
| `Update()` | Call every frame. |
| `Backend` | The `INotifier` in use. |

`daysAway` counts calendar days: leaving Friday 23:00 and returning Monday 09:00 is 3.

### PlannedNote

| Field | Meaning |
|---|---|
| `fire` | Local time you would like. |
| `title`, `body` | Text, already translated. |
| `route` | What a tap should open. |
| `channel` | Android channel id (`rewards` or `events` by default). Also the iOS thread id. |
| `priority` | Higher wins the day. |

### NotificationPlanner

`Plan(candidates, now, config)` and `Snap(time, config)` are pure functions. Use them to preview or test a plan.

### Saving

State is stored in `PlayerPrefs` (`aqua-notif-state`, `aqua-notif-handled`). To keep it in your own save file,
implement `INotifyStore` and pass it to the constructor.

## Settings (NotifyConfig)

| Field | Default | Meaning |
|---|---|---|
| `windowStartMinute` | 540 (09:00) | Earliest time |
| `windowEndMinute` | 1290 (21:30) | Latest time |
| `horizonDays` | 14 | How far ahead to plan |
| `minDelayMinutes` | 90 | Quiet time after leaving |
| `defaultMinute` | 1110 (18:30) | Usual time before any session is recorded |
| `maxPrompts` | 2 | Times your card may be shown |
| `daysBetweenPrompts` | 3 | Gap between them |
| `androidColor` | forest green | Android accent colour |
| `channels` | rewards, events | Android channels: id, name, description |

Add a channel to `channels` before using its id in a note. Translate channel names before creating the service.

## Platform behaviour

**Android**
- Android 13 and newer ask for permission. Android 12 and older normally need none, so `ShouldAsk` stays false and
  notifications are scheduled while the switch is on.
- Android 12+ alarms are inexact: delivery can be up to about an hour late, more when the phone is idle. Android 11
  and older alarms are exact.
- Rescheduling after a reboot needs `RECEIVE_BOOT_COMPLETED` in the final manifest. Google Mobile Ads 25.x removes
  it (`tools:node="remove"`): declare it again in the app's own (launcher) manifest with `tools:node="replace"` and
  check the APK with `aapt2 dump permissions`. Install location must not be "prefer external".
- The permission answer reaches the game 1-1.5 s after the request even when no dialog is shown (Android still
  starts its invisible request screen, which pauses the game). The package allows 5 s before it treats a silent
  refusal as "denied for good" and opens the settings page.
- The tapped note's id is removed from the activity intent once read, and an intent replayed from Recents after the
  app was closed is ignored.
- Some makers (Xiaomi, Oppo, Huawei and others) stop background alarms unless the player allows autostart. No
  package can override that.

**iOS**
- Nothing is shown while the app is in the foreground.
- A note less than 60 seconds away is skipped.
- A denied permission can only be changed in the iOS Settings app.

**Editor and other platforms:** nothing is posted. `LogNotifier` records what would have been scheduled.

## Testing

**In the Editor**

```csharp
var log = new LogNotifier { Permission = NotifyPermission.Granted };
var notes = new NotificationService(new NotifyConfig(), log);
foreach (var n in notes.OnLeave(myCandidates)) Debug.Log(n);
log.PendingTap = "daily";                    // simulate a tap
Debug.Log(notes.OnResume().route);           // daily
```

Pass a `clock` function to the constructor to move time forward.

**On a phone.** For a development build only, set `minDelayMinutes = 1`, offer a note at
`DateTime.Now.AddMinutes(2)`, allow notifications, send the app to the background and wait. Tap it and check the
route. This must be done between 09:00 and 21:30, or widen the window.

**Unit tests** ship with the git version (`Tests/Editor`). Add the package to `testables` in
`Packages/manifest.json` to run them.

## Troubleshooting

| Problem | Check |
|---|---|
| Nothing arrives | `Allowed` is true; `OnLeave` runs; the returned list is not empty; the time passes the planning rules. |
| White square icon on Android | Small icon needs a transparent background. |
| App icon shown instead of yours | Notification Build Settings asset is missing or has no icons. |
| Permission card never appears | Already asked, switched off, shown twice, or Android 12 and older. |
| Tap does nothing | `OnResume` must run on start and on resume, and your code must handle the route. |
| Compile errors after unity package import | Wait for Unity Mobile Notifications to install; if offline, add it in Package Manager. |
| Types not found in your own asmdef | Add a reference to `AquaGames.Notifications`. |
