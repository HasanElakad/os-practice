# Contributing to KernelLab

## Getting access

Anyone can fork KernelLab and open a pull request. Only [Hasan](https://github.com/HasanElakad) and [Kamal](https://github.com/kamalfathalla2005-art) have write access. Hasan reviews contributions to `main`. Push your changes to your fork if you are an external contributor.

## Local development

Follow the [macOS instructions](README.md#macos) or [Windows build guide](windows/README.md). Both platforms run checks on pull requests.

## Task and branch workflow

1. Pick or create an issue with a concrete outcome and assign yourself.
2. Add the **in-progress** label and create a short branch, such as `feature/deadlock-exercises` or `fix/queue-animation`.
3. Make focused commits. Keep generated bundles and private account information out of Git.
4. Push your branch and open a pull request linked to the issue.
5. Include checks you ran and a screenshot or recording for visible interface changes.
6. Add **ready-for-review** to the issue and request review from your teammate or TA.
7. Address review comments and leave merging to the maintainers.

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
