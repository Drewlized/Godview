# Quick bar, speech and reply handling

Compared with [897aa1dd](https://github.com/Drewlized/Godview/commit/897aa1ddf23824283aa574d1d34ce26b032958a8), the [tested build](https://github.com/Drewlized/Godview/commit/bcaffc5db9f2cd17be7a13861db4c8d3dd72a3f3) passed 5,634 checks across 11 local suites. The Windows Release build completed with zero warnings or errors. All corresponding roadmap items remain in progress.

The [live dashboard](../../tools/live/README.md) shows each local suite as it runs. The speed comparisons below are recorded measurements.

## Quick mini view

Open **Settings → Look → Quick bar**, or choose **Quick** under **Mini view** in Colors and bar shape. The compact bar shares the regular editor and microphone. Click the title to type or return to a draft. An idle draft shows **Continue draft** without displaying its contents. The microphone button becomes a stop square during a task or voice session.

| Key | Behavior |
| --- | --- |
| Enter | Send a nonempty draft. Holding Enter does not submit it again. |
| Shift + Enter | Insert a line break at the selection. |
| Ctrl + Enter | Send and request that the editor reopen after the task. |
| Ctrl + comma | Open settings. |
| Escape | Close settings first. Otherwise stop an active task or voice session, clear a focused idle draft, or close the empty editor. |

The private Windows desktop passed 594 offline checks, including 13 new assertions for mini layouts, screen reader names, draft visibility, the shared editor, held keys and cancellation from the actual Stop button. Quick is the default for new settings files. Existing preferences persist. The editor only reopens if Godview still owns focus and no newer request or review has intervened. Live keyboard focus, audio, physical display scaling, docking and settings persistence after restart need separate checks.

## Task notes

The offscreen task notes fixture passed 14 checks covering disabled and empty history, redaction, readable selection, minimum layout, pinning, selection across refreshes and clearing stale details on a read failure. The task history fixture passed 156 checks. These checks used synthetic records. They do not establish live history, clipboard delivery or the outcome of a desktop action.

## Speech and screen context

[Speech correction results](quick-voice.md) include measurements for 512 warm requests and tests for contradictions, quoted targets and reported speech. The stop and completion fixtures passed 62 and 128 checks respectively.

The capture fixture passed 158 checks and the early answer fixture passed 16. A new label request replaces a pending refresh. A blocked native read retains its slot until it returns. Predictions depend on a matching capture generation and a distinct read identifier. Labels expire after 900 ms. Tests used simulated controls, clocks and model results. Physical displays, actual UI Automation stalls and end-to-end response time remain unmeasured.

## Streamed replies

The Windows mock HTTP run passed 83 stream checks and three timing checks. It covered incomplete replies, cancellation, stalled reads, excess events and late responses. Each benchmark reply contained 800 distinct sentence events. The harness checked the full returned text, excluded one warm-up and recorded 20 replies per version with `DOTNET_PROCESSOR_COUNT=3`.

| Per reply | Base | Changed |
| --- | ---: | ---: |
| Median | 713.18 ms | 7.03 ms |
| p95 | 728.47 ms | 7.95 ms |
| Mean managed allocation | 48,904,606 bytes | 1,097,553 bytes |

The replay measured local stream processing. It excludes live network delays, model inference, microphone capture and visible rendering. Unusually large or fragmented replies may hit the new limits.

## Compact editor and cancellation

The [next application revision](https://github.com/Drewlized/Godview/commit/c404c80881db092b7ede272c43e2b6e6e499985a) adds an inline Quick editor, an Escape hint and a menu for editing, settings and task notes. Returning to the editor clears the old notice tooltip. Keyboard focus on an ordinary notice defers its dismissal. An approval keeps its own deadline.

The Release build had zero warnings and errors. The isolated Windows run passed 599 checks. The small-bar fixture passed 143 checks and the settings panel passed 215. The markup checks cover keyboard reachability and the menu, with physical keyboard navigation, screen reader output and clipboard behavior left for live acceptance.

The nonstreaming provider fixture passed 17 checks with simulated HTTP responses. Header and body waits share the timeout. The response caps are 4 MiB for a message and 16 MiB for the catalog, including replies without a declared length. Larger legitimate responses also fail these limits. No provider account or live network was used.

## Corrections and pointing

The focused speech parser passed 3,782 checks. The larger set covers explicit replacements, repeated and vague recipients and changes that append another action. The same voice routing harness passed 2,097 checks against the original source. An intermediate version failed ten cases by discarding clear instructions such as “Don’t click that, click Save.” The corrected replay restored all ten. This is a regression recovery. It adds no measured gain over the original on that set.

The completion fixture passed 145 checks, including a full queue followed by an unrelated rejection and “wait, 30.” The last accepted request remains queued but loses its implicit correction target. A fresh complete command is required. An expired queue also refuses the detached number. Steering passed 428 checks.

Both pointer positions must remain in the same captured control. The focused bounds fixture improved from 6 to 26 passes on the same 26 examples. The movement fixture passed 77 checks. These results use synthetic identities and coordinates. Real adjacent controls and changing display scales need physical checks.

The [work queue](../WORK-QUEUE.md) links these tasks to test groups. The Knowledge [execution ledger](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/engineering/RESEARCH-EXECUTION-LEDGER.md) informed the checks for interruption, queue limits, control identity and pointing. The production implementation uses GODVIEW controls. The reference application, bundled dependencies, demos and private settings are excluded from the repository.

## Commands

Run from the repository root. The [speech checks](quick-voice.md#reproduce) have their own commands.

```powershell
$env:DOTNET_PROCESSOR_COUNT='3'
dotnet build src/DrewOrbit.csproj -c Release
pwsh -NoProfile -File tests/Offline.ps1
dotnet run -c Release --project tests/task-notes
dotnet run -c Release --project tests/task-history
dotnet run -c Release --project tests/live-capture
dotnet run -c Release --project tests/early-answer
pwsh -NoProfile -File tests/inference-load/Run-BrainStream.ps1
pwsh -NoProfile -File tools/live/verify.ps1 -Offline
node tools/live/check.cjs
```
