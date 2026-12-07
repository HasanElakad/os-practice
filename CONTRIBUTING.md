# Contributing to OS Practice

## Getting access

The repository owner can invite collaborators from **Settings → Collaborators** using their GitHub usernames. Kamal needs write access to contribute branches. Dr. Mustafa can use issues, pull requests, and the commit history to follow progress and provide feedback.

## Local development

Clone the repository using the README instructions. macOS with Xcode is required to build the current interface. Any collaborator can edit and review the sources remotely through GitHub, and GitHub Actions provides a macOS build check. Windows desktop support is a tracked future task.

The project has no third-party package dependencies. Open the folder in your preferred editor, make changes, then run:

```sh
bash scripts/check.sh
bash scripts/build.sh
open "dist/OS Practice.app"
```

## Task and branch workflow

1. Pick or create an issue with a concrete outcome and assign yourself.
2. Add the **in-progress** label and create a short branch, such as `feature/deadlock-exercises` or `fix/queue-animation`.
3. Make focused commits. Keep generated bundles and private account information out of Git.
4. Push your branch and open a pull request linked to the issue.
5. Include checks you ran and a screenshot or recording for visible interface changes.
6. Add **ready-for-review** to the issue and request review from your teammate or TA.
7. Address review comments, merge the pull request, and close the issue.

Example commands:

```sh
git switch main
git pull --ff-only
git switch -c feature/my-change
# Edit and verify the change.
git add Sources scripts Tests
git commit -m "Describe the change"
git push -u origin feature/my-change
```

## Scheduling correctness

Keep the scheduler separate from the interface. Verify changes with small worked examples covering arrivals, idle intervals, ties, preemption, quantum expiration, and simultaneous CPU activity when relevant. New queue settings must affect the answer key and the student replay consistently.

## Coding assistant handoffs

Read [AGENTS.md](AGENTS.md) for platform boundaries and the Windows-to-macOS feature workflow.

- [I/O Devices handoff](docs/io-devices-handoff.md) covers the exercise module and how to match the existing interface.
- [Windows port handoff](docs/windows-port-handoff.md) covers the Windows edition, parity checks, and installer.

## Recording progress for Dr. Mustafa

Post completed work, remaining work, and any questions on the relevant issue before each review. After an in-person demonstration, record the date, what was shown, feedback received, and next steps. Link the demonstrated commit or pull request so the TA can inspect the exact version.

## Preparing a release

Run checks and the build, review the packaged app, and attach only the latest validated output to the release. Current macOS binaries match the build machine's architecture. Check architecture, signing, and installation on the intended student devices before announcing a release.
