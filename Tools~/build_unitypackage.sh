#!/bin/bash
# Builds a .unitypackage from this repo and checks that it imports and compiles in an empty project.
# Usage: Tools~/build_unitypackage.sh <out.unitypackage>   (UNITY=/path/to/Unity to override the editor)
set -euo pipefail
OUT="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
R="$(cd "$(dirname "$0")/.." && pwd)"
U="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.8f1/Unity.app/Contents/MacOS/Unity}"
W="$(mktemp -d)"
B="$W/export"; V="$W/verify"; D="$B/Assets/AquaNotifications"
for p in "$B" "$V"; do
  mkdir -p "$p/Assets" "$p/Packages" "$p/ProjectSettings"
  echo "m_EditorVersion: 6000.3.8f1" > "$p/ProjectSettings/ProjectVersion.txt"
done
echo '{ "dependencies": { "com.unity.mobile.notifications": "2.4.2", "com.unity.modules.jsonserialize": "1.0.0" } }' > "$B/Packages/manifest.json"
echo '{ "dependencies": {} }' > "$V/Packages/manifest.json"

mkdir -p "$D/Installer" "$D/Sample" "$B/Assets/Editor"
cp -R "$R/Runtime" "$R/Runtime.meta" "$R/Editor" "$R/Editor.meta" "$R/README.md" "$R/README.md.meta" "$D/"
cp "$R/Samples~/Basic/NotificationsExample.cs" "$D/Sample/"

# Our assemblies stay off until the dependencies exist, so the installer can compile and add them.
python3 -I - "$D" <<'PY'
import json, sys
D = sys.argv[1]
deps = [("com.unity.mobile.notifications", "AQUA_HAS_MOBILE_NOTIFICATIONS"), ("com.unity.modules.jsonserialize", "AQUA_HAS_JSON")]
guard = {"versionDefines": [{"name": n, "expression": "", "define": d} for n, d in deps], "defineConstraints": [d for _, d in deps]}
def write(path, j):
    with open(path, "w") as f:
        json.dump(j, f, indent=2)
for p in ["Runtime/AquaGames.Notifications.asmdef", "Editor/AquaGames.Notifications.Editor.asmdef"]:
    with open(f"{D}/{p}") as f:
        j = json.load(f)
    write(f"{D}/{p}", {**j, **guard})
write(f"{D}/Sample/AquaGames.Notifications.Sample.asmdef", {"name": "AquaGames.Notifications.Sample", "references": ["AquaGames.Notifications"], **guard})
write(f"{D}/Installer/AquaGames.Notifications.Installer.asmdef", {"name": "AquaGames.Notifications.Installer", "includePlatforms": ["Editor"]})
PY

cat > "$D/Installer/NotificationsInstaller.cs" <<'CS'
// A .unitypackage cannot declare dependencies, so add the missing ones.
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;

namespace AquaGames.Notifications.Installer
{
    [InitializeOnLoad]
    static class NotificationsInstaller
    {
        static NotificationsInstaller()
        {
            var missing = new[] { ("com.unity.mobile.notifications", "2.4.2"), ("com.unity.modules.jsonserialize", "1.0.0") }
                .Where(d => UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + d.Item1) == null)
                .Select(d => d.Item1 + "@" + d.Item2).ToArray();
            if (missing.Length > 0) Client.AddAndRemove(missing);
        }
    }
}
CS
cat > "$B/Assets/Editor/Export.cs" <<'CS'
using UnityEditor;
public static class Export
{
    public static void Run() => AssetDatabase.ExportPackage("Assets/AquaNotifications", "AquaNotifications.unitypackage", ExportPackageOptions.Recurse);
}
CS
"$U" -batchmode -quit -projectPath "$B" -executeMethod Export.Run -logFile "$W/export.log"

"$U" -batchmode -quit -projectPath "$V" -importPackage "$B/AquaNotifications.unitypackage" -logFile "$W/import.log"
"$U" -batchmode -projectPath "$V" -logFile "$W/open.log" &
PID=$!
DLL="$V/Library/ScriptAssemblies/AquaGames.Notifications.Sample.dll"
for _ in $(seq 90); do [ -f "$DLL" ] && break; /bin/sleep 3; done
kill "$PID" || true
echo "empty project manifest after import:"; cat "$V/Packages/manifest.json"
ls "$V/Library/ScriptAssemblies" | grep Aqua || true
[ -f "$DLL" ] || { echo "FAILED: sample did not compile, logs in $W"; exit 1; }
cp "$B/AquaNotifications.unitypackage" "$OUT"
echo "OK $OUT (logs in $W)"
