#!/usr/bin/env bash
# Usage: tools/test.sh <EditMode|PlayMode> [filter-regex]
set -u
source "$(dirname "$0")/env.sh"
PLATFORM="${1:-EditMode}"; FILTER="${2:-}"
XML="$ROOT/Logs/test-$PLATFORM.xml"; LOG="$ROOT/Logs/test-$PLATFORM.log"
rm -f "$XML"
ARGS=(-batchmode -nographics -projectPath "$ROOT" -runTests -testPlatform "$PLATFORM" -testResults "$XML" -logFile "$LOG")
[ -n "$FILTER" ] && ARGS+=(-testFilter "$FILTER")
[ -n "${TARGET:-}" ] && ARGS+=(-buildTarget "$TARGET")   # e.g. TARGET=Android / iOS / StandaloneOSX
"$UNITY" "${ARGS[@]}"
CODE=$?
if [ ! -f "$XML" ]; then
  echo "NO RESULTS (exit $CODE). Compile errors:"; grep -E "error CS[0-9]+" "$LOG" | sort -u | head -30
  exit 1
fi
python3 - "$XML" <<'PY'
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
for tc in r.iter('test-case'):
    if tc.get('result') == 'Failed':
        msg = tc.find('./failure/message')
        print('FAILED:', tc.get('fullname'), '-', (msg.text or '').strip().splitlines()[0] if msg is not None and msg.text else '')
print(f"total={r.get('total')} passed={r.get('passed')} failed={r.get('failed')} skipped={r.get('skipped')}")
sys.exit(0 if r.get('failed') == '0' and r.get('total') != '0' else 1)
PY
