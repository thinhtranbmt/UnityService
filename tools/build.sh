#!/usr/bin/env bash
# Usage: tools/build.sh <android|ios>   → Builds/android.apk or Builds/ios (Xcode project)
set -u
source "$(dirname "$0")/env.sh"
T="${1:-android}"
BT=$([ "$T" = "ios" ] && echo iOS || echo Android)
LOG="$ROOT/Logs/build-$T.log"
rm -rf "$ROOT/Builds/$T" "$ROOT/Builds/$T.apk"
"$UNITY" -batchmode -nographics -projectPath "$ROOT" -buildTarget "$BT" \
  -executeMethod UnityService.Editor.CiBuild.Build -target "$T" -out "$ROOT/Builds/$T" -logFile "$LOG"
CODE=$?
grep -E "\[UnityService\] build|error CS|BuildFailedException|Exception:" "$LOG" | sort -u | head -20
exit $CODE
