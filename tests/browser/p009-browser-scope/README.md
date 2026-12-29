# P0-09 browser scope

Drewlized23 · web-2ebabb2b16f5 · [PR #7](https://github.com/Drewlized/Godview/pull/7) · baseline 50d31b2b3ca8ead9e1f31251b9170eb74a74598a

Run the dedicated branch workflow on disposable hosted runners. Never use an occupied desktop. The harness references production code by copying the checkout into an isolated build and choosing a test startup object. No application source file in the checkout is patched. Production changes require coordinator allocation.

## Evidence boundaries

| Layer | What is exercised | What a pass does not establish |
| --- | --- | --- |
| Private desktop | Unmodified x64 Release publish, then baseline Offline.ps1 in a temporary copy with a Paint catalog entry for Windows Server | Installed Paint discovery or browser behavior |
| Predicate checks | Desktop.WikiTerm and PageIntent in the compiled Godview assembly | Which route wins in the integrated UI |
| Native browser | Godview Desktop methods, real Chrome, disposable Windows account and profiles, local HTTP records, document URL, tab count and tab identity | Microphone, model, full application orchestration or live websites |
| Browser observer | Playwright-driven local pages, input and submit records, request count, final URL and page marker | Godview choosing an element or producing a verified response |
| Synthetic controls | Mutated observation records and W01 expected-effect ledgers | Live OCR, ranking, model fallback, tab admission or OS dispatch |

For Python 3.12, run `python -B effects.py` and `python -B card_evidence.py`. The optional `python -B effects.py --browser` requires Playwright 1.58.0 and its Chromium binary. Intercepted pages use only synthetic data. The paired benchmark alternates the order of identical fixture workloads with a 200 ms wait and a document-ready condition versus the same condition alone. Both arms must meet identical effect checks. Report sample count and tails, noting p99 equals the maximum for 24 samples. The wait is a test comparator, not a measured production delay.

## How to interpret failures

1. Compare the explicit web/Google/GitHub commands with an active Wikipedia page against an explicit Wikipedia command. A non-null WikiTerm for an external scope is a predicate failure. Check routing order separately before concluding an app-level wrong action.
2. Compare the input, submit payload, actual GET, final browser URL and selected tab. A text change alone is insufficient. The missing-field and cancellation probes require zero observed site activity. A negative result is limited to the observation interval.
3. Check below-fold links before and after an explicit page-down. Duplicate links require abstention. Opening a new tab and returning is a navigation primitive check. It does not prove correct execution of a compound spoken command.
4. Investigate failures before changing expectations. Keep failed production cases visible. W01 owns visual-card selection. DIAZEL owns tab and language routing. W05 owns scrolling. W04 owns integrated acceptance and independent evidence.

## Engineering references

- [Chromium accessibility architecture](https://chromium.googlesource.com/chromium/src/+/HEAD/docs/accessibility/overview.md) explains the browser-side accessibility snapshot. Compare UI Automation observations with an independent HTTP effect and a fresh document read.
- [UI Automation caching](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/caching-in-ui-automation-clients) informs the matched read-only discovery benchmark. Never dispatch based solely on a cached element.
- [Playwright actionability](https://playwright.dev/python/docs/actionability) describes the preconditions for simulated user actions. These do not prove a destination. The observer separately checks submission, request count and result identity.
- [OSWorld](https://arxiv.org/abs/2404.07972) motivates separate fixture setup and execution-based outcome checks. The observer additionally checks intermediate events to catch duplicate dispatch.

### Cancellation and timing detail

Guard 3 runs immediately before ValuePattern.SetValue. A token cancelled there must prevent any input event. Guard 4 runs after verified text entry. Cancellation there permits the earlier write and must suppress submission. Record the guard where cancellation was requested separately from the last guard visited. A later read-only guard is not an additional dispatch.

The journal benchmark compares 24 interleaved pairs of live and CacheRequest reads of the same enabled, offscreen and name properties. Reject different field sequences. CPU is process time accumulated by the harness, allocations are managed bytes on its calling thread, and the working set is a point sample. Neither includes Chrome resource usage. Guard timestamps include provider waits. They are not individual native API durations. A negative cancellation interval means no cancellation was measured.

### SearchWiki probe and readiness experiments

The hosted build embeds the SearchWiki method text from the checked-out source in a nested test class. Only the document resolver (disposable HTTP origin) and a post-RequireFocus callback (cancellation at the second validation) are bound locally. The source files remain unchanged. The probe requires an already selected fixture document. It cannot validate real Wikipedia host recognition, named-tab discovery, speech, Popup dispatch or provider atomicity. The retry and replacement cases require exactly one input event and zero submissions. A page reload at the same URL must invalidate the old grant. The redirect and new-tab controls require rejection of an incorrect success message even when the exact query survives.

Discovery rotates three read-only arms across identical field snapshots. Reusing a cache configuration still fetches a fresh snapshot per operation. No cached values authorize execution. InPage has a 20 × 125 ms wait budget in the no-result path plus a 140 ms field settle and provider work. readiness.py models hints, delayed evidence and bounded fallback with a virtual clock. Model timings describe scheduling only. A real observer needs enrollment before dispatch, an immediate live read, cancellation-aware bounded waits, late callback fencing and cleanup on the subscribing thread. A verified snapshot alone cannot retire an external operation.
