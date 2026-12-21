# KernelLab for Windows

The Windows edition is a native C# and WPF app on .NET 10 LTS. It matches the [macOS edition](../macos/) screen for screen: the sidebar, top bar, CPU Scheduling, Deadlock, and I/O Devices.

| Folder | Purpose |
| --- | --- |
| `OSPractice.Core/` | Exercise logic with no UI dependencies. A port of the Swift models in `Sources/`, plus disk scheduling for I/O Devices. |
| `OSPractice.Checks/` | Console checks. Ports `Tests/SchedulingChecks.swift` and verifies every case in [`shared/`](../shared/). |
| `OSPractice.App/` | The WPF interface. One file per lecture screen, mirroring `macos/PracticeApp.swift`, `macos/DeadlockPractice.swift`, and `macos/IODevicesPractice.swift`. |
| `installer/` | Inno Setup script for `KernelLab-Setup.exe`. |
| `make-icon.ps1` | Renders `Assets/AppIcon.ico` and `AppIcon.png` from the shared crest, matching `macos/make-icon.swift`. |

## Requirements

- Windows 10 version 1809 or later, x64.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0): `winget install Microsoft.DotNet.SDK.10`
- To build the installer: [Inno Setup 6](https://jrsoftware.org/isinfo.php): `winget install JRSoftware.InnoSetup`

Students who install the app need neither: the build is self-contained.

## Check, run, and build

From the repository root in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File windows/check.ps1
dotnet run --project windows/OSPractice.App
powershell -ExecutionPolicy Bypass -File windows/build.ps1 -Version 1.0.0
```

`check.ps1` runs the engine checks, builds the app, and runs the scripted UI smoke flows. The smoke run (`KernelLab.exe --screenshots <folder>`) opens the real window, works through a lecture preset, a custom problem, both feedback modes, Undo, and the worked solution on each screen, writes `smoke.txt`, and saves screenshots to `.build/windows-smoke`.

`build.ps1` writes these files to `dist/windows/`, which Git ignores:

- `KernelLab-Setup.exe`: the installer for direct download through GitHub or the course LMS.
- `KernelLab-Windows-x64.zip`: the same app as a portable folder.
- `publish/`: the self-contained single-file `KernelLab.exe`.

The [Windows workflow](../.github/workflows/windows.yml) runs both scripts on every pull request and attaches the installer, ZIP, and screenshots as artifacts.

## Install and uninstall

1. Run `KernelLab-Setup.exe`. It installs for the current user, so no administrator prompt appears.
2. Open **KernelLab** from the Start menu.
3. To remove it, open **Settings → Apps → Installed apps**, find **KernelLab**, and choose **Uninstall**.

The installer is not code-signed yet, so Windows SmartScreen may show **Windows protected your PC**. Verify the installer against the SHA-256 checksum in GitHub Releases before running it. Stop if the checksum differs.

For an unattended install, run `"KernelLab-Setup.exe" /VERYSILENT`. The app goes to `%LOCALAPPDATA%\Programs\KernelLab`, and `unins000.exe /VERYSILENT` in that folder removes it.

## Keeping both editions in step

Exercise logic changes go into both `Sources/` and `OSPractice.Core/`, with a case in [`shared/`](../shared/) that both check programs verify. Keep each WPF screen's layout, labels, and flow matched to its SwiftUI counterpart.
