#!/usr/bin/env bash
# Usage: tools/compile.sh [Android|iOS|Standalone]  (default Android — module defines only exist for Android/iOS)
# Opens the project in batch mode for that target and fails on any C# compile error.
set -u
source "$(dirname "$0")/env.sh"
TARGET="${1:-Android}"
LOG="$ROOT/Logs/compile-$TARGET.log"
ARGS=(-batchmode -nographics -quit -projectPath "$ROOT" -logFile "$LOG")
[ "$TARGET" != "Standalone" ] && ARGS+=(-buildTarget "$TARGET")
"$UNITY" "${ARGS[@]}"
CODE=$?
ERR=$(grep -E "error CS[0-9]+" "$LOG" | sort -u)
if [ -n "$ERR" ]; then echo "$ERR" | head -40; exit 1; fi
[ $CODE -ne 0 ] && { echo "Unity exited $CODE"; tail -20 "$LOG"; exit $CODE; }
echo "compile OK ($TARGET): $(ls "$ROOT/Library/ScriptAssemblies" | grep -E '^UnityService\.Module\..*\.dll$' | tr '\n' ' ')"
