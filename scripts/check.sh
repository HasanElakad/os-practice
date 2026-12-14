#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p .build
swiftc -swift-version 6 -O \
    Sources/Scheduling.swift Sources/ProblemTable.swift Sources/PracticeProgress.swift \
    Sources/LectureQuestions.swift Sources/Deadlock.swift Tests/SchedulingChecks.swift \
    -o .build/scheduling-checks
.build/scheduling-checks
swiftc -swift-version 6 -O \
    Sources/DiskScheduling.swift Tests/DiskSchedulingChecks.swift \
    -o .build/disk-scheduling-checks
.build/disk-scheduling-checks
if [[ "$(uname -s)" == Darwin ]]; then
    swiftc -swift-version 6 -O Sources/*.swift macos/PracticeLog.swift Tests/PracticeLogChecks.swift \
        -o .build/practice-log-checks
    .build/practice-log-checks
fi
