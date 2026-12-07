# OS Practice for macOS

This is the existing SwiftUI/AppKit edition. The app entry point and views live here. The Swift exercise models are in [Sources](../Sources/).

From the repository root on a Mac with Xcode, run:

```sh
bash scripts/check.sh
bash scripts/build.sh
open "dist/OS Practice.app"
```

For a feature first implemented on Windows, use the linked Windows PR and shared exercise cases as the reference for a separate macOS PR. Hasan verifies the normal app flow and packaging on a Mac before merge.
