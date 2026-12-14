# Status
v1.0.3 (2026-12-14): the fixes found while testing Plane Empire on a Redmi 12 (Android 15, HyperOS), where the
same code ran first as an embedded copy.
- Verified on Unity 6000.3.8f1: 4 EditMode tests pass, Android and iOS player scripts compile.
- Verified on a real Android phone (Redmi 12, Android 15) inside Plane Empire: delivery, cancel on open, rescheduling
  after a phone restart, tap routing with tap intents sent over adb (the flags of a real tap; no second tap on a later
  resume), "Don't allow" twice on the system dialog, then the settings switch opens the app's notification settings.
- Not verified: iOS on a device.
- Heartwood Guardians itself still uses its own copy, not this package.

## Versions
- 1.0.3: Android asks again after one "Don't allow" (`IPermissionRetry`: `ShouldAsk` offers the card once more,
  `SetEnabled(true)` asks again or opens the notification settings page; a silent refusal counts as "denied for good"
  within 5 s, because the answer arrives 1-1.5 s late); a tap is read once (id removed from the intent, intents
  replayed from Recents ignored, notes not yet fired ignored); iOS note data is `route|fire time`, so a later note with
  the same id and route is a new tap; exact alarms on Android 11 and older.
- 1.0.2 (2026-12-11): adds the JSON module dependency. Extracted from Heartwood Guardians
  (Aqua-Games/brawl-showdown-unity).
- 1.0.1: sample and docs folders. 1.0.0: first version (its tag lacks the sample, do not use).
