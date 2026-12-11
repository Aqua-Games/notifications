# Working on this package
- `Runtime/NotificationPlanner.cs` is pure rules; `NotificationService.cs` is the flow; `Notifier.cs` is the only
  platform code. Game-specific text and rewards do not belong here.
- Tests: add the package to a Unity 6000.x project, list it under `testables` in `Packages/manifest.json`, run EditMode tests.
- Code under `UNITY_ANDROID && !UNITY_EDITOR` is not compiled by the Editor. Check it with
  `PlayerBuildInterface.CompilePlayerScripts` or a device build.
- Single-file build: `Tools~/build_unitypackage.sh <out.unitypackage>` (exports, then imports into an empty project).
- Keep `.meta` files committed. After a change: bump `package.json` version, tag `vX.Y.Z`, update STATUS.md and README.
