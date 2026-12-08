# OS Practice

An interactive desktop application for learning and teaching Operating Systems through worked exercises.

Developed by **Hasan Mohamed Othman** and **Kamal Fathalla** for the Operating Systems course. Progress will be reviewed with **Dr. Mustafa**, the course TA, through GitHub and in-person demonstrations.

## Current prototype

The CPU scheduling module supports FCFS, SJF, SRTF, Round Robin, and multilevel scheduling with one CPU or a CPU per queue. Students can:

- Choose a question from the lecture, enter their own process table, or generate a random problem.
- Configure arrival times, priorities, and multilevel queue policies and quanta.
- Build a Gantt chart using process buttons and watch remaining burst times and ready queues update.
- Use immediate feedback or check a completed attempt.
- View the final schedule and worked waiting and turnaround calculations.

The Deadlock module covers resource-allocation graphs and Banker’s algorithm. It includes lecture questions, random and custom tables, step-by-step practice, and controls to reveal one step or the full solution in class. The I/O Devices module covers disk scheduling with FIFO, SSTF, SCAN, and C-SCAN. Students pick the next track request, watch the head path and total head movement, and compare a worked distance calculation, using the lecture's Table 11.2 example or their own requests. Other planned topics include synchronization, main memory, virtual memory, processes, and threads.

## Platform status

The working prototype uses SwiftUI and AppKit and runs on **macOS 14 or later**. The local build targets the Mac's processor architecture. A native Windows edition (C# and WPF on .NET 10) lives in [`windows/`](windows/) with the same screens and exercises. It ships as a self-contained x64 installer, `OS Practice Setup.exe`. See the [Windows README](windows/README.md) for build and install steps.

## Build and run on macOS

Install Xcode and its command-line tools, then clone this repository.

```sh
git clone https://github.com/HasanElakad/os-practice.git
cd os-practice
bash scripts/check.sh
bash scripts/build.sh
open "dist/OS Practice.app"
```

The build produces two release files in `dist/`:

- `OS Practice.app`
- `OS Practice.zip`

Subsequent builds replace these files and move previous bundles into the ignored `.build/` directory. Avoid extracting the ZIP in `dist/`, since Finder may create a numbered duplicate.

The prototype has a local ad hoc signature. Trusted signing and notarization for student downloads are future distribution work.

## Collaborating

See [CONTRIBUTING.md](CONTRIBUTING.md) for local development, branches, pull requests, and review. Use [GitHub Issues](https://github.com/HasanElakad/os-practice/issues) to track work.

A typical task moves through **planned → in progress → ready for review → complete**. Each pull request should link its issue, explain the change, and include verification. TA feedback and in-person demonstration notes can be recorded on the relevant issue.

## Source layout

| Location | Purpose |
| --- | --- |
| `Sources/Scheduling.swift` | Scheduling algorithms and metrics |
| `Sources/PracticeProgress.swift` | Replay of student placements and queue state |
| `Sources/ProblemTable.swift` | Table input validation and random generation |
| `Sources/LectureQuestions.swift` | Lecture question data and slide references |
| `Sources/DiskScheduling.swift` | Disk scheduling algorithms, student replay, and I/O lecture presets |
| [`macos/`](macos/) | SwiftUI desktop interface and Mac app resources |
| [`windows/`](windows/) | Windows desktop edition workspace |
| [`shared/`](shared/) | Cross-platform exercise data and expected result conventions |
| `Sources/Resources/` | University crest |
| `scripts/` | Validation, icon generation, and app packaging |
| `Tests/` | Scheduling, deadlock, and disk scheduling regression checks |

The repository includes structured question data with slide references. The original course presentations and PDFs are kept outside the repository. The crest identifies the course prototype. Permission for wider redistribution of course material and university branding should be confirmed before public release.

## Releases and course delivery

GitHub Actions checks pull requests and builds a downloadable macOS artifact. Validated installers are intended to be shared through GitHub Releases and the course LMS once the supported platforms and distribution setup are ready.

No open-source license has been selected. Confirm licensing with both contributors before a public release.
