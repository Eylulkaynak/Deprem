#!/bin/bash
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
version="$(awk '/^m_EditorVersion:/ {gsub(/\r/, "", $2); print $2}' "$root/ProjectSettings/ProjectVersion.txt")"
unity="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
if [[ ! -x "$unity" ]]; then
    printf 'Unity %s bulunamadı. Unity Hub kurulumunu veya UNITY_EDITOR yolunu kontrol et.\n' "$version" >&2
    exit 1
fi
xcodebuild -version
xcrun --sdk iphoneos --show-sdk-version

builds="$root/Builds/DepremApp"
mkdir -p "$builds"
export DEPREM_IOS_BUILD_PATH
DEPREM_IOS_BUILD_PATH="$(mktemp -d "$builds/iPhone-XXXXXXXX")"
log="$DEPREM_IOS_BUILD_PATH/unity-export.log"
printf 'Unity dışa aktarma günlüğü: %s\n' "$log"
"$unity" -batchmode -quit -projectPath "$root" -buildTarget iOS \
    -executeMethod Deprem.Learning.Editor.MobileDeliveryBuilder.BuildIOS -logFile "$log"

project="$DEPREM_IOS_BUILD_PATH/Unity-iPhone.xcodeproj"
test -s "$project/project.pbxproj"
test -s "$DEPREM_IOS_BUILD_PATH/ios-build-info.txt"
xcodebuild -list -project "$project"
open "$project"
