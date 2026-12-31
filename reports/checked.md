# GODVIEW draft review · 2026-12-31

Twelve open drafts with source names beginning with `astra/` through #43. Four reviewers each owned three drafts. #32 is this report. Each verdict applies only to the linked revision.

| PR | Reviewed commit | Verdict | Main reason | Join order |
|---|---|---|---|---|
| [#31](https://github.com/Drewlized/Godview/pull/31) | [9cd07ea0](https://github.com/Drewlized/Godview/commit/9cd07ea05a1f745d52a075f4f7a47f167ac2a0a3) | TAKE AFTER A CHANGE | Closing during a failed clear can hide that private entries remain (`MemoryWindow.cs:100–106`). | Hold |
| [#33](https://github.com/Drewlized/Godview/pull/33) | [a238e4e9](https://github.com/Drewlized/Godview/commit/a238e4e94fd811cc9f522835cdce5122dcc1ad8c) | TAKE AFTER A CHANGE | “Click Right” selected Delete in a fixture (`ControlMeaning.cs:46–53,77–94`). | Hold |
| [#34](https://github.com/Drewlized/Godview/pull/34) | [ac64990e](https://github.com/Drewlized/Godview/commit/ac64990eeb48b4d6b3bf6cec818f4437e934d81b) | TAKE AFTER A CHANGE | The same Preview ticket command has incompatible expected outcomes (`tests/practice/README.md:318–322`). | Hold |
| [#35](https://github.com/Drewlized/Godview/pull/35) | [e851fae0](https://github.com/Drewlized/Godview/commit/e851fae0ff1b46eaab4d3031034c661d0c4d18c4) | TAKE AFTER A CHANGE | An off-center nested list can take an unpointed scroll away from the centered document (`Scroll.cs:137–154`). | Hold |
| [#36](https://github.com/Drewlized/Godview/pull/36) | [fd2e583d](https://github.com/Drewlized/Godview/commit/fd2e583ddccee44512c45eaa2e440adbbcba297b) | TAKE AFTER A CHANGE | A persistent save failure can prevent Quit indefinitely (`Preferences.cs:207–217`). | Hold |
| [#37](https://github.com/Drewlized/Godview/pull/37) | [66751292](https://github.com/Drewlized/Godview/commit/66751292050598b52914cd1d94aa706df6cf65e4) | TAKE | The Models pane defers its inventory and decoder warmup checks microphone ownership and memory (`SpeechStartup.cs:12–26`). | 2 |
| [#38](https://github.com/Drewlized/Godview/pull/38) | [a1df905c](https://github.com/Drewlized/Godview/commit/a1df905c27a1d5643ee8d1bb25910e201b4b58f8) | TAKE AFTER A CHANGE | Old work can attach to a replacement session after stop (`DelayTurn.cs:173–185`). | Hold |
| [#39](https://github.com/Drewlized/Godview/pull/39) | [907ee298](https://github.com/Drewlized/Godview/commit/907ee29856df9c0f7a9a683dc4f79a21bae29159) | TAKE | The Chrome harness waits for stable tab names and geometry while retaining focus guards (`Chrome.cs:121–142`). | 1 |
| [#40](https://github.com/Drewlized/Godview/pull/40) | [9ff02bd4](https://github.com/Drewlized/Godview/commit/9ff02bd4a0f9dd67fa988005c6d4ebcc97be03a1) | TAKE | Exact target, phrase and focus matching in a reference catalog with no live dispatch (`ShortcutCatalog.cs:30–51`). | 3 |
| [#41](https://github.com/Drewlized/Godview/pull/41) | [253eedef](https://github.com/Drewlized/Godview/commit/253eedef1f4a857e0f0df4a77c995e73ea035814) | TAKE | Ambiguous suggestions are withheld and proposed matches require confirmation (`SoundsAlike.cs:12–62`). | 4 |
| [#42](https://github.com/Drewlized/Godview/pull/42) | [fa72060b](https://github.com/Drewlized/Godview/commit/fa72060bb224f018ec05a267c8cb04c7187e78cf) | TAKE AFTER A CHANGE | The live help card still bypasses the selector (`AbilitiesTurn.cs:24`, `FirstWords.cs:14`). | Hold |
| [#43](https://github.com/Drewlized/Godview/pull/43) | [9dc07425](https://github.com/Drewlized/Godview/commit/9dc07425ee74cfe72f4ce2b062e4bcd82615f811) | TAKE | The parser preserves uncertainty for ambiguous clock times without dispatching actions (`SpokenValue.cs:250–274`). | 5 |

Start with the test harness, then the startup change, then the independent catalog, suggestion helper and parser. These last three have no live integration in the reviewed changes. Hold the other seven for the fixes and regression checks in their individual comments.

## Revision and conflict checks

**Later pushes:** #31, #33, #34, #35, #38 and #39 moved after review. Recheck their changes before integration, including #39 before step 1. New versions of #31, #33, #35 and #38 all edit `.github/workflows/astra-windows.yml`. Reconcile those workflow edits separately.

None of the twelve protected files changed. Local three-way text checks against the common base found no conflict in the reviewed roadmap files or Preferences.cs (#36 and #37). The combined evidence JSON parsed. This does not verify runtime compatibility.

## Verification

All 12 linked revisions passed `dotnet build src -p:EnableWindowsTargeting=true` on Linux with .NET SDK 10.0.405. The compiler exited with code 137 on initial runs for #33, #34 and #39. Lower-concurrency retries passed.

- #33 passed 136 existing checks. Added probes reproduced two wrong selections, including Delete for “click Right”. #35 passed 16 timing checks.
- #36 failed the locked-file replacement case on Linux. The other checks passed separately with that Windows case excluded.
- #38 passed 144 speech-completion and 121 watch checks. Two of ten due-action checks failed twice.
- #40–43 passed 847, 196, 16 and 404 portable checks respectively. #34 passed JavaScript syntax checking, #37 passed the roadmap check and #39’s Chrome harness compiled.
- Windows WPF, live UI Automation, microphone and playback behavior, real action dispatch and speed improvements remain unverified.
