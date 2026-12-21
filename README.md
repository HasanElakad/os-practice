# KernelLab

Practice CPU scheduling, deadlock detection and disk scheduling one step at a time. Check each move, save an attempt for later, or use presentation mode to walk a class through a solution.

Created by [Hasan Mohamed Othman](https://github.com/HasanElakad) and [Kamal Fathalla](https://github.com/kamalfathalla2005-art).

[Download for Windows](https://github.com/HasanElakad/os-practice/releases/latest/download/KernelLab-Setup.exe) · [Build on macOS](#macos) · [Watch the video guide](https://youtu.be/uCohih3geqc)

The video uses the previous name, **OS Practice**. You can also open it from **How to use** in either app. **About** links to both developers and this repository.

## Windows

1. Download `KernelLab-Setup.exe` from [GitHub Releases](https://github.com/HasanElakad/os-practice/releases/latest). The x64 installer includes the .NET runtime.
2. The installer is unsigned. Before running it, open PowerShell in the download folder and run `Get-FileHash .\KernelLab-Setup.exe -Algorithm SHA256`. Check the result against the release checksum. Stop if they differ.
3. Open the installer, click **Next**, choose the installation folder and optional desktop shortcut, then select **Install** and **Finish**.
4. Start **KernelLab** from the Start menu. To remove it, use **Settings → Apps → Installed apps**.

See the [Windows build guide](windows/README.md) to compile it yourself.

## macOS

Use a Mac running macOS 14 or later. Install Xcode with Swift 6 support, open it once to finish setup, and check that `xcrun swiftc --version` reports Swift 6 or later. If Git or the command-line tools are missing, run `xcode-select --install` in Terminal and finish the installation first.

### First run

In Terminal, run these commands from a folder where you keep projects. Stop if a command fails.

```sh
git clone https://github.com/HasanElakad/os-practice.git
cd os-practice
bash scripts/check.sh
bash scripts/build.sh
open "dist/KernelLab.app"
```

The build targets your Mac’s processor and signs the app locally. To launch it later, open `dist/KernelLab.app` in Finder or copy the app into Applications.

### Update an existing copy

Quit the app, open Terminal in the existing `os-practice` folder and run the following. Save any local edits before switching branches.

```sh
git switch main
git pull --ff-only
bash scripts/check.sh
bash scripts/build.sh
open "dist/KernelLab.app"
```

If you copied the app into Applications, replace that copy after rebuilding. Practice history is stored separately and survives updates.

### If macOS shows a warning

KernelLab has no Apple Developer ID signature or notarization. Build from the source you reviewed using the commands above. If macOS still blocks a verified copy because the developer cannot be verified, try opening it once, then go to **System Settings → Privacy & Security → Open Anyway** and confirm for this app only. Keep Gatekeeper enabled. If macOS reports malware or a damaged app, stop and check the source. See [Apple’s guidance](https://support.apple.com/en-us/102445).

## Exercises

The CPU scheduling module supports FCFS, SJF, SRTF, Round Robin, and multilevel scheduling with one CPU or a CPU per queue. Students can:

- Choose a question from the lecture, enter their own process table, or generate a random problem.
- Configure arrival times, priorities, and multilevel queue policies and quanta.
- Build a Gantt chart using process buttons and watch remaining burst times and ready queues update.
- Use immediate feedback or check a completed attempt.
- View the final schedule and worked waiting and turnaround calculations.

The Deadlock module covers resource-allocation graphs and Banker’s algorithm. It includes lecture questions, random and custom tables, step-by-step practice, and controls to reveal one step or the full solution in class. The I/O Devices module covers disk scheduling with FIFO, SSTF, SCAN, and C-SCAN. Students pick the next track request, watch the head path and total head movement, and compare a worked distance calculation, using the lecture's Table 11.2 example or their own requests. Other planned topics include synchronization, main memory, virtual memory, processes, and threads.

## Contributing

Fork the project and open a pull request. See [CONTRIBUTING.md](CONTRIBUTING.md) for the review process and [Issues](https://github.com/HasanElakad/os-practice/issues) for planned work.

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

The repository includes structured exercise data and slide references. Original lecture decks and PDFs stay outside Git. No open-source license has been selected.
