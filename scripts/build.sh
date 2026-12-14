#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")/.."
mkdir -p .build dist
stage=$(mktemp -d .build/package.XXXXXX)
app="$stage/OS Practice.app"
archive="$stage/OS Practice.zip"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"

swiftc -swift-version 6 -O -target "$(uname -m)-apple-macosx14.0" \
    Sources/Scheduling.swift Sources/ProblemTable.swift Sources/PracticeProgress.swift \
    Sources/LectureQuestions.swift Sources/Deadlock.swift Sources/DiskScheduling.swift \
    macos/PracticeLog.swift macos/Dashboard.swift macos/Presentation.swift macos/DeadlockPractice.swift macos/IODevicesPractice.swift macos/PracticeApp.swift \
    -o "$app/Contents/MacOS/OSPractice"

iconset=".build/OSPractice.iconset"
swift macos/make-icon.swift Sources/Resources/Academy.png "$iconset"
iconutil -c icns "$iconset" -o "$app/Contents/Resources/AppIcon.icns"
cp macos/Info.plist "$app/Contents/Info.plist"
codesign --force --sign - "$app"
codesign --verify --strict "$app"

/usr/bin/ditto -c -k --keepParent "$app" "$archive"
/usr/bin/unzip -tq "$archive"

# Keep previous bundles out of dist so Finder can use the canonical name.
if [[ -d "dist/OS Practice.app" ]]; then
    mv "dist/OS Practice.app" "$stage/previous-OS Practice.app"
fi
for duplicate in dist/OS\ Practice\ [0-9]*.app dist/OS\ Practice\ [0-9]*.zip; do
    name=${duplicate##*/}
    if [[ -e "$duplicate" && "$name" =~ ^OS\ Practice\ [0-9]+\.(app|zip)$ ]]; then
        mv "$duplicate" "$stage/$name"
    fi
done
mv "$app" "dist/OS Practice.app"
mv -f "$archive" "dist/OS Practice.zip"
printf '%s\n' "$PWD/dist/OS Practice.app"
