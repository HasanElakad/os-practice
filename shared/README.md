# Shared exercise data

Store platform-neutral lecture presets and worked result fixtures here as features are added to both desktop editions. A case should identify its source slide when applicable, record all inputs and algorithm settings, and state the expected result or accepted invariants. For disk scheduling, record the starting track, pending requests, direction and bounds where applicable, service order, and total head movement.

The platforms consume or verify the same cases using their own implementations. For a feature that starts on Windows, link its shared cases in the macOS follow-up PR so the results can be verified on both editions.

| File | Checked by |
| --- | --- |
| [`io-devices/disk-scheduling-cases.json`](io-devices/disk-scheduling-cases.json) | `Tests/DiskSchedulingChecks.swift` (in `scripts/check.sh`) and `windows/OSPractice.Checks` |
| [`scheduling/scheduling-cases.json`](scheduling/scheduling-cases.json) | `windows/OSPractice.Checks`. The values come from `Tests/SchedulingChecks.swift` and hand-worked lecture charts. |
| [`deadlock/deadlock-cases.json`](deadlock/deadlock-cases.json) | `windows/OSPractice.Checks`. The values come from `Tests/SchedulingChecks.swift` and hand-worked lecture examples. |

Each file's `conventions` block explains its fields. The disk scheduling file also records the lecture conventions the engines follow, such as SCAN turning at the last request, as in Table 11.2.
