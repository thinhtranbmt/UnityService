#!/usr/bin/env bash
# Usage: tools/build.sh <android|ios|ios-sim>   → Builds/android.apk or Builds/ios (Xcode project)
set -u
source "$(dirname "$0")/env.sh"
T="${1:-android}"
EXTRA=()
if [ "$T" = "ios-sim" ]; then T=ios; EXTRA=(-simulator); fi
BT=$([ "$T" = "ios" ] && echo iOS || echo Android)
LOG="$ROOT/Logs/build-$T.log"
rm -rf "$ROOT/Builds/$T" "$ROOT/Builds/$T.apk"
"$UNITY" -batchmode -nographics -projectPath "$ROOT" -buildTarget "$BT" \
  -executeMethod UnityService.Editor.CiBuild.Build -target "$T" -out "$ROOT/Builds/$T" "${EXTRA[@]}" -logFile "$LOG"
CODE=$?
grep -E "\[UnityService\] build|error CS|BuildFailedException|Exception:" "$LOG" | sort -u | head -20
exit $CODE
