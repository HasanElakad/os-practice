# OS Practice repository instructions

OS Practice ships as separate macOS and Windows desktop apps in the same repository. The existing macOS app is the visual and behavioral reference.

- `macos/` contains the SwiftUI/AppKit interface and bundle resources. Work on Mac features there in a dedicated PR for Hasan to build and test on macOS.
- `windows/` is the Windows implementation and installer workspace. For Windows tasks, work there and add Windows CI as needed. The macOS code, build entry points, and existing workflow must remain available.
- `Sources/` contains the existing Swift exercise logic. Use it to understand current behavior. Changes here affect the Mac build and belong in a reviewed Swift or cross-platform PR.
- `shared/` is for platform-neutral exercise data and expected results. Use it for inputs both versions need. Keep platform-specific UI, packaging, and runtime dependencies in the respective platform folders.

## Contributing a feature to both editions

1. Track the feature on one issue with separate Windows and macOS checkboxes or linked PRs.
2. Develop the Windows implementation on a feature branch. Publish shared inputs, slide references, and expected results with the PR. Preserve the Mac layout, controls, and exercise flow when translating them into Windows controls.
3. Carry the feature into a separate macOS PR using the same inputs and expected results. Hasan runs the Mac app and checks the interface and behavior before that PR is merged. Track feature status per platform and mark it complete for both after both versions are verified.
4. Use feature branches and pull requests for platform changes. Leave merges to the project maintainers after review.

## Verification

For macOS, run `bash scripts/check.sh` and `bash scripts/build.sh` on a Mac and smoke-test the affected exercise. For Windows, run the Windows checks and test the normal desktop entry point on Windows. For shared data or logic changes, verify the same worked cases on both platforms when both implementations exist. Record any platform checks still pending in the PR. Keep generated artifacts and original lecture decks outside Git.
