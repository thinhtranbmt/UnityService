#!/usr/bin/env bash
# Opens the project in batch mode and fails if any C# compile error is logged.
set -u
source "$(dirname "$0")/env.sh"
LOG="$ROOT/Logs/compile.log"
"$UNITY" -batchmode -nographics -quit -projectPath "$ROOT" -logFile "$LOG"
CODE=$?
ERR=$(grep -E "error CS[0-9]+" "$LOG" | sort -u)
if [ -n "$ERR" ]; then echo "$ERR" | head -40; exit 1; fi
[ $CODE -ne 0 ] && { echo "Unity exited $CODE"; tail -20 "$LOG"; exit $CODE; }
echo "compile OK"
