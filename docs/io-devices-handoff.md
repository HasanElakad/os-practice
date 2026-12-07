# I/O Devices module handoff

Kamal, paste the prompt below into your coding assistant after opening the OS Practice repository. Attach `IO devices.pptx` separately so the assistant can use the course examples and verify their slide numbers.

## Prompt to paste

> Implement the **I/O Devices** practice module in the existing **OS Practice** desktop app. Start from the latest `origin/main` in a fresh checkout, or fetch it into your existing checkout. Create a feature branch such as `feature/io-devices-practice`. Keep unrelated work in the checkout intact.
>
> **Work on Windows first.** Follow `AGENTS.md` and implement the I/O screen and Windows code under `windows/`. Use one project issue to link the Windows PR and a separate macOS implementation PR that Hasan can test. Put reusable question data and worked result fixtures in `shared/` so both editions use the same inputs. If you need a Mac UI change, describe it in the handoff for Hasan.
>
> **Use the existing app as your design reference.** Read `CONTRIBUTING.md` and inspect `macos/PracticeApp.swift`, `macos/DeadlockPractice.swift`, and `Sources/LectureQuestions.swift`. Open CPU Scheduling and Deadlock in the app if you can run macOS locally. Keep the sidebar, top bar, layout, typography, colors, buttons, and feedback conventions. Follow the existing SwiftUI panels and button styles as the visual reference for Windows controls. Confine edits to the I/O module, the small changes needed to connect it to its existing sidebar entry and lecture-question button, and its build and verification wiring. Leave Scheduling, Deadlock, app branding, and distribution behavior intact. Use dedicated I/O files for the interface and exercise logic. Avoid unrelated refactors or framework changes.
>
> **Start with disk scheduling.** Use the supplied I/O Devices lecture to select the algorithms and examples. Model head position, pending track requests, direction and disk bounds where the algorithm needs them. Let students pick the next request, show the head path and cumulative head movement, and explain the distance calculation in the worked solution. Match the lecture’s conventions. If a convention is ambiguous, record the assumption in the pull request and ask Hasan or Dr. Mustafa to review it.
>
> **Follow the existing exercise flow.** Open the module through the existing I/O Devices sidebar item. Put **Lecture questions** in the same top-bar position as in Scheduling and Deadlock. Keep the cards in slide order and show the slide number and enough inputs to recognize the exercise. Selecting **Practice question** should load the lecture’s exact inputs and algorithm settings with a fresh attempt. Use verified questions from the supplied deck. Keep the deck outside Git. If the deck is unavailable, identify which presets could not be verified.
>
> Provide **Random table** and **Edit table** for supported inputs, then let students work through the exercise one step at a time. Follow the existing controls for immediate feedback, **Check only at the end**, **Undo**, **Reset**, and **Show final answer**. A wrong choice in immediate mode should explain the error and let the student retry. End-only mode should retain the attempt until the student checks it. For live teaching, **Reveal next step** should reveal one decision and update the diagram and totals, so Dr. Essam can pause for a class prediction before continuing.
>
> **Verify before handing it back.** Check the solver against the selected lecture examples and cover direction, ties, repeated requests, endpoints, and wraparound where relevant. Run Windows checks locally and smoke-test Scheduling and Deadlock in the Windows edition. In I/O Devices, verify one lecture preset, one custom problem, both feedback modes, Undo, and the worked solution. For the macOS follow-up, Hasan runs `bash scripts/check.sh` and `bash scripts/build.sh` and checks the same cases in the Mac app.
>
> Push the feature branch and open a pull request into `main`. Include the lecture slides used, any algorithm assumptions, verification results, and a screenshot or recording if available. Leave the PR open for Hasan’s review and Dr. Mustafa’s feedback.
