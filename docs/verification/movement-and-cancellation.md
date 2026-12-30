# Moving controls and live cancellation

## P0-07 · Matching controls at activation

[e03b7accffb3863574fd2d058e96f71bfa3cecd0](https://github.com/Drewlized/Godview/commit/e03b7accffb3863574fd2d058e96f71bfa3cecd0) binds the other top-ranked matches to the inspected view in Desktop.DirectClick for directional and ordinal decisions. Desktop.Execute uses RankingStable at activation to check the original peers first and the selected control last. Both accessible and independent paths reject changes. The existing Unchanged predicate compares visibility, enabled state, password protection, bounds, label and type. A moved competitor invalidates the decision even if the chosen button never moved.

Popup.Verify exercises the production ranking guard with three synthetic rectangles. It allows an unchanged set and rejects a moved peer and a moved target. The check covers previously matched controls. Newly inserted controls and changes between the last UI Automation read and native invocation still require testing. A blocked provider can delay revalidation.

## P0-04 · Live speech

- [e03b7accffb3863574fd2d058e96f71bfa3cecd0](https://github.com/Drewlized/Godview/commit/e03b7accffb3863574fd2d058e96f71bfa3cecd0) rechecks ownership after asynchronous interruption retry and suppresses stale failure captions. Popup.FinalizeWords consumes a pending decoder task in the test. One case cancels while it is pending. Another resets the turn and then supplies a late command. Both check issuance and queue state.
- [f116e7dd4335bbc595c51477104dbd0434a92bc1](https://github.com/Drewlized/Godview/commit/f116e7dd4335bbc595c51477104dbd0434a92bc1) makes LivePlanner.Take wait on the linked prediction token. Popup.RouteSpoken links fallback classification to the microphone lifetime. A stalled resolver stays incomplete while its caller is released. A subsequent prediction must still work.
- [2a324484c1b02cd6ae635d5269331a1739593fdf](https://github.com/Drewlized/Godview/commit/2a324484c1b02cd6ae635d5269331a1739593fdf) adds a queued Popup.CheckSpeaker callback with a replaced task owner, then exercises partial and final stop through Popup.HandleWords. Final stop must cancel the active task and clear the pending queue.

The three-second test bounds detect stalls. They do not measure typical latency. Tests inject transcript tasks and strings. No microphone, speaker recognition or real mixer operation was exercised.

## Next integrated checks

1. On a disposable WPF window with two identically named buttons, move the other button during pointer announcement. Count actual invocations. Require zero after movement and one correct invocation when stable. Repeat with a newly added third match.
2. Replay speech through a selected Windows endpoint with a task in progress. Timestamp speech onset, final callback, cancellation and last input. Report p50 and p95 interruption delay, false stops, missed stops and stale actions separately.

## WPF layout and pixel boundaries

[ebc36fc33c2762380025bc0c068e70a9e6170f8b](https://github.com/Drewlized/Godview/commit/ebc36fc33c2762380025bc0c068e70a9e6170f8b) adds Popup.VerifyMovingButtons. Two WPF buttons share a name. One crosses the stationary rightmost target, then returns. The disconnected layout uses production direction selection and ranking checks with synthetic WPF routed click events. It exercises no cross-process UI Automation or global pointer input.

[b6d1d23b0e961b0a19e57cdffcc9266198bab149](https://github.com/Drewlized/Godview/commit/b6d1d23b0e961b0a19e57cdffcc9266198bab149) adds Desktop.PhysicalActionPoint. Use an interior integer pixel for a valid fractional hint. Reject the far edges and fall back to the center for unusable hints. Keep existing hit and coverage checks. Cases include negative monitor origins, fractional rectangles and a NaN hint. These are geometry checks only.

[UI Automation coordinate systems](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-and-screen-scaling) · [Win32 point containment](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-ptinrect) · [Canceling a wait in .NET](https://learn.microsoft.com/en-us/dotnet/standard/asynchronous-programming-patterns/cancel-non-cancelable-async-operations)

## Windows verification

Run `pwsh -NoProfile -File tests/Offline.ps1` on Windows. Totals include concurrent contributors' cases.

| Run | Source | Offline checks |
|---|---|---:|
| [93](https://github.com/Drewlized/Godview/actions/runs/52742604711) | e03b7ac | 193 |
| [95](https://github.com/Drewlized/Godview/actions/runs/52742751193) | f116e7d | 198 |
| [97](https://github.com/Drewlized/Godview/actions/runs/52742899441) | 2a32448 | 201 |
| [103](https://github.com/Drewlized/Godview/actions/runs/52743201616) | ebc36fc | 207 |
| [107](https://github.com/Drewlized/Godview/actions/runs/52743402760) | b6d1d23 | 213 |

All five runs passed the Windows job and both startup/restart jobs. The original suite ran without the alternate Paint catalog. No live hardware or benchmark score was inferred.

## Overlapping display searches

[00ac8bea701e39908c3de7ce49b61726c1f044d9](https://github.com/Drewlized/Godview/commit/00ac8bea701e39908c3de7ce49b61726c1f044d9) adds Popup.RunDisplaySearch. Popup.FindOnDisplays now retains the initial opacity across replacements. Cancel the earlier search before capturing the next image. Only the current owner restores opacity. Popup.Verify runs both completion orders with controlled tasks and a starting opacity of 0.75. The obsolete task must reject its result. A physical multi-monitor search with slow OCR, display removal and rapid cancellation remains open.

[WPF threading model](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/threading-model) was consulted via Context7. Capture runs off the UI thread. Window state remains dispatcher-owned.

[Windows run 110](https://github.com/Drewlized/Godview/actions/runs/52743701086) passed compilation, the original offline suite and candidate and baseline startup/restart checks.
