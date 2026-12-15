#!/usr/bin/env bash
# Usage: tools/sim-selftest.sh ["iPhone 17"]
# Builds the sample for the iOS Simulator, compiles it with Xcode, runs it on a booted simulator and prints the
# [SelfTest] lines (Assets/Sample/SelfTest.cs). Exit 0 only if the self-test reports fail=0.
set -u
source "$(dirname "$0")/env.sh"
SIM="${1:-iPhone 17}"
"$ROOT/tools/build.sh" ios-sim | tail -1 || exit 1
cd "$ROOT/Builds/ios" || exit 1
xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Debug -sdk iphonesimulator \
  -destination "platform=iOS Simulator,name=$SIM" -derivedDataPath ../dd CODE_SIGNING_ALLOWED=NO build > ../xcodebuild.log 2>&1 \
  || { echo "XCODE BUILD FAILED:"; grep -E "error:" ../xcodebuild.log | sort -u | head -10; exit 1; }
cd "$ROOT/Builds"
APP=$(ls -d dd/Build/Products/Debug-iphonesimulator/*.app | head -1)
BID=$(/usr/libexec/PlistBuddy -c "Print CFBundleIdentifier" "$APP/Info.plist")
xcrun simctl boot "$SIM" 2>/dev/null; xcrun simctl bootstatus "$SIM" -b > /dev/null
xcrun simctl uninstall "$SIM" "$BID" 2>/dev/null
xcrun simctl install "$SIM" "$APP" || exit 1
rm -f selftest.log
xcrun simctl launch --console-pty --terminate-running-process "$SIM" "$BID" > selftest.log 2>&1 &
for _ in $(seq 1 60); do sleep 3; grep -q "\[SelfTest\] DONE" selftest.log && break; done
grep "^\[SelfTest\]" selftest.log
grep -q "\[SelfTest\] DONE .*fail=0 " selftest.log
