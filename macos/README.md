# OS Practice for macOS

This is the existing SwiftUI/AppKit edition. The app entry point and views live here. The Swift exercise models are in [Sources](../Sources/).

From the repository root on a Mac with Xcode, run:

```sh
bash scripts/check.sh
bash scripts/build.sh
open "dist/OS Practice.app"
```

For a feature first implemented on Windows, use the linked Windows PR and shared exercise cases as the reference for a separate macOS PR. Hasan verifies the normal app flow and packaging on a Mac before merge.

## Dashboard and classroom use

Home opens the three modules and shows recent practice. Practice history stores the last 100 attempts locally in Application Support under `OS Practice/history-v1.json`. Select Resume to continue the original inputs, Retry for a fresh attempt, or the information icon to review mistakes. A guided completion includes help from a revealed step, auto-fill or final answer.

Open an exercise and choose **Presentation mode** at the bottom right. The full-screen board starts at step zero using the current problem. Use the left and right arrows to move through the worked example, Restart to repeat it, and Escape to return. The board leaves practice answers and history untouched.
