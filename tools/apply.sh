#!/usr/bin/env bash
# Usage: tools/apply.sh "admob,fa"   ("" = remove every module)
set -u
source "$(dirname "$0")/env.sh"
LOG="$ROOT/Logs/apply.log"
"$UNITY" -batchmode -nographics -projectPath "$ROOT" -executeMethod UnityService.Editor.CiEntry.Apply -modules "${1:-}" -logFile "$LOG"
CODE=$?
grep -E "\[UnityService\]|error CS" "$LOG" | sort -u | head -30
exit $CODE
