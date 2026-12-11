# Aqua Notifications

Local notifications (no server) for Android and iOS, on top of `com.unity.mobile.notifications` 2.4.2.
Extracted from Heartwood Guardians.

## Install
Package Manager > Add package from git URL:

    https://github.com/Aqua-Games/notifications.git#v1.0.0

The repo is private, so git on your machine must be signed in to GitHub.

## Set up
1. Assets > Create > Aqua > Notification Build Settings. Assign a white small icon and a large icon.
   Applied before every build (also Tools > Aqua > Apply Notification Settings).
2. Import the "Basic usage" sample, or copy its calls:

| When | Call |
|---|---|
| App start and every resume | `OnResume()` returns the tapped route and days away |
| Pause and quit | `OnLeave(candidates)` |
| Good moment, e.g. after first match | `if (ShouldAsk)` show your card, then `AnswerPrompt(yes)` |
| Settings switch | `SetEnabled(on)`; `false` means the OS permission is off |
| Every frame | `Update()` |

## How it works
- Opening the app cancels everything. Leaving plans again from the current game state, so text is never stale.
- Your game offers candidates (time, text, route, priority). The planner moves them into 09:00-21:30, drops
  anything under 90 minutes or over 14 days away, and keeps the highest priority per day.
- "Usual time" is the median start time of the last 7 sessions (default 18:30).
- No OS prompt at launch. Your card asks first, at most twice, 3 days apart.
- Android: channels from `NotifyConfig`, inexact alarms, rescheduled after reboot. Android 12 and older need no
  permission, so `ShouldAsk` stays false there and notes are scheduled while the switch is on.
- In the Editor, `LogNotifier` records the plan instead of posting.

All numbers are in `NotifyConfig`. Texts and localization stay in your game.
