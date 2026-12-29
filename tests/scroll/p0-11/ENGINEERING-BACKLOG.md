# P0-11 engineering backlog — Worker 05 / web-gv-8f42

Scope: src/Scroll.cs and tests/scroll/p0-11/ plus dedicated CI. PR #8. Coordinator owns shared routing, reservation changes, merge and deployment. This backlog is a living engineering record, not a claim of production readiness.

## Verified defects and milestones

| Item | Evidence | Status |
|---|---|---|
| Wrong pane at center / independent split | Run 9 baseline B=300px; candidate both zero; nested child +100px, ancestor zero | Fixed in 2a41392 |
| Pre-cancelled request retains stale continuation | Run 8 baseline reproduced; candidate clears context; subsequent runs pass | Fixed in 94fcdf2 |
| Navigation just before dispatch | Run 7 onward rejected, destination offset zero | Verified |
| Reentrant overlapping dispatch | Run 11 baseline inner +300px, candidate both refused and zero movement; next request recovers | Fixed in a550392 |
| Child exact lower boundary | Run 12 child 3291->3191 on reversal, parent zero | Verified |
| Cancellation after observed movement | Run 12 offset 300->600, stale repeat refused; observation-to-return 0.2ms in this fixture | Verified; already dispatched input not undone |
| Bare repeat loses prior short/smooth cadence | Source review; native comparison added in current candidate | Candidate, CI pending |
| Superseded traversal continues until next outer guard | Source review; lease checks added inside bounded tree walks | Candidate, CI pending |

## Measured performance and investigations

Run 10: paired sampling median 872.1->868.7ms, p95 954.8->970.3ms, no material improvement established. Candidate DOM-end receipt to return median 227.3ms (20/20, 40ms reports). Run 11 median 859.0->858.3ms, p95 940.5->892.1ms (n=20 each); run 12 median 913.8->918.2ms, p95 990.6->1003.9ms. Variability between runs and fixed baseline-first ordering preclude strong speed claims. Run 10 settlement median 721.647ms, dispatch 0.512ms, target+pre-dispatch ~119ms. Run 11 cold baseline target 1400.424ms, candidate 96.256ms; likely cold/runner ordering effects, not causal evidence.

| Priority | Opportunity | Acceptance / required test | Ownership |
|---|---|---|---|
| P1 | Event-assisted settle; minimize post-completion delay | Measure UIA property event coverage, lag and missed events across ordinary, snap, delayed, dynamic and busy pages. Dedicated MTA subscription thread; bounded cleanup. Retain polling fallback, target/range/guard proof and existing minimum until evidence supports change. | P0-11 |
| P1 | Near-edge scroll chaining | Set child within 1/20/100px of boundary in both directions. Assert ancestor offset unchanged, no automatic retry; investigate bounded pattern operation or refuse unsafe motion. Exact edge is not enough. | P0-11 |
| P1 | Infinite feeds and anchoring | Add/prepend content before and during movement; verify false success never reported from percentage drift. Distinguish genuine motion from changing range. | P0-11 |
| P1 | Explicit pointed pane targeting | Real two-pane and nested point route, overlay and focus takeover; verify both axes and all offsets. Coordinate if routing changes needed. | P0-11 fixture/Scroll.cs |
| P1 | Statistical benchmark quality | Alternate baseline/candidate order in repeated disposable runs, report cold and warm separately, p50/p95, allocation/CPU/peak memory; no performance assertion without reproducibility. | P0-11 |
| P2 | Virtualized rows, scroll-to-item | Verify ScrollItemPattern/VirtualizedItemPattern behavior and item identity; don't realize items speculatively. | Scope proposal below |
| P2 | Horizontal axis, mixed axes, RTL | Explicit left/right commands, verify horizontal percent and no vertical movement, negative/positive phrasing and continuation; native wheel coordinates. | Scope proposal below |
| P2 | Browser zoom, PDF, canvas, Firefox/Edge, native lists | Confirm correct pane and no false success on unsupported surfaces; no fallback to global pointer. | P0-11 isolated fixtures |
| P2 | Mixed-DPI multi-display and physical takeover | Windows disposable multi-monitor desktop, negative coordinates, zoom, user input and focus handover; no access to physical rig here. | Coordinator test environment |
| P2 | Long-running resource/handle stability | 100+ repeated turns, working set and handle counts; bounded test logs, no personal content. | P0-11 |
| P3 | Cold parser / UIA initialization | Repeated fresh process tests before considering generated regex/prewarming; avoid background desktop access or startup regressions. | P0-11 |

## Research sources and engineering implications

- OpenAI Skydive: https://openai.com/index/meet-skydive/ and https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows — continuous feedback and user interruption; design for bounded operations and explicit takeovers, not claims of equal speed.
- OSWorld: https://arxiv.org/abs/2404.07972 and https://github.com/xlang-ai/osworld — reproducible initial states and execution-based scoring; reuse methodology with synthetic fixtures, no dependency or copying. https://arxiv.org/abs/2606.29537 — longer dynamic workflows require final-state and intermediate constraint evidence.
- Playwright https://playwright.dev/docs/actionability and https://playwright.dev/docs/api/class-mouse — separate actionability and outcome proof; wheel return is not completion.
- Microsoft UIA https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-threading and https://learn.microsoft.com/en-us/windows/desktop/api/UIAutomationClient/nf-uiautomationclient-iuiautomation-addpropertychangedeventhandler — single MTA owner for event lifecycle, avoid concurrent handler addition/removal; measure before enabling.
- Microsoft ScrollPattern https://learn.microsoft.com/dotnet/api/system.windows.automation.scrollpattern — horizontal/vertical independent support; no silent axis fallback.
- MDN https://developer.mozilla.org/en-US/docs/Glossary/Scroll_chaining and https://developer.mozilla.org/en-US/docs/Web/CSS/Guides/Scroll_anchoring — ancestor movement and content-induced offset drift require independent checks.

No new library adopted; built-in APIs and existing test dependencies suffice. No production browser instrumentation, remote debugging, private data or global input hook proposed.

## Coordinator scope expansion request (not authorized; no changes made)

Proposed related assignment: **axis-aware and item-grounded scrolling**. Keep P0-11 reservation until verification; request a new or expanded claim after coordinator checks active owners. Proposed files: src/Scroll.cs (axis-aware request and execution), src/Popup.cs (integrator-owned dispatch/clarification only if necessary), src/Desktop.cs (legacy navigation / pointed route only if necessary), src/Verify.cs (integrator-owned offline parser assertions), tests/scroll/p0-11/ and dedicated P0-11 CI. First audit routing and determine minimal exact diff; do not touch Popup.cs, Desktop.cs or Verify.cs without written coordinator reservation. Acceptance: no cross-axis movement; repeat preserves axis and explicit cadence; unsupported axis/item refuses; nested ambiguity, cancellation, target identity, cursor preservation and offline/real Windows regressions all pass. For a cross-domain persistent observation pipeline inspired by Skydive, submit a separate design to the owners of LivePlanner/Brain and capture/routing; no work on their files here.

## Run 13 and horizontal candidate

Run 13 all jobs PASS. Baseline short/bare/ordinary/explicit-short/bare = 100/300/300/100/300px; candidate 100/100/300/100/100px. Warm median 910.6->906.6ms, p95 1057.5->993.1ms, no causal speed claim. New axis candidate uses existing generic ScrollRequest/NavigateScroll dispatch in Popup.cs (read only; no integration patch required for explicit left/right). Axis-specific UIA discovery, continuation and verification; WM_MOUSEHWHEEL signed direction as documented by Microsoft, same renderer guard and no fallback to global input. Horizontal additionally checks vertical position at dispatch, during sampling and at return. No diagonal action, arbitrary left-panel inference or unsupported-axis fallback. Native mixed-axis fixture verifies actual horizontal pixel offsets and vertical invariance; RTL and edge chaining not yet verified. Sources: https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-mousehwheel and https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.scrollpattern.setscrollpercent?view=windowsdesktop-10.0 and https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/implementing-the-ui-automation-scroll-control-pattern .

### Coordinator / Worker 04 reproducibility note

Voice-to-action contract: existing Popup.cs branch consumes non-null Desktop.ScrollRequest(q) and passes it unchanged to Desktop.NavigateScroll. No shared edit needed for explicit horizontal scroll. Proposed future typed item interface: internal static string RevealScrollItem(nint h, AutomationElement item, CancellationToken token, Action? before=null); caller must supply a uniquely grounded live item in the authorized window, never free-text guessed selector. Verify current identity, window/page, visibility, hit-test and no unintended activation; unsupported virtualized item or ambiguous target must refuse. Do not expose until coordinator agrees how item grounding and cancellation are routed. Multi-step "until" requires bounded budget and fresh verified progress per step; never unbounded autonomous input. Worker 04: please use the cadence regression and explicit scroll left/right parser contract for speech tests if within your claim; preserve modifiers and stop cancellation, do not translate generic move-left into scroll-left. No cross-worker files changed.

### Typed item reveal prototype (unwired)

Added RevealScrollItem(nint, AutomationElement, CancellationToken, Action?) within Scroll.cs. Caller must supply already-grounded item; no name search, virtualization realization, click or wheel fallback in production. Uses scroll lease, live window/page/item identity, current root ancestry and hit-tested visibility; one ScrollItemPattern.ScrollIntoView call followed by bounded verification with existing conservative browser settlement timing. Unsupported providers refuse; already-visible item does not scroll. Synthetic harness grounds unique offscreen button, measures independent DOM visibility/offset and activation count, and tests pre-cancel and idempotence. Prior comparison compiles without prototype via test-only reflection. Provider support and runtime correctness pending CI. No shared routing or user-facing item command enabled; coordinator approval still required for grounding contract.

### Run 16 harness correction and expanded test cycle

Run 16 Windows Release and Chromium DOM passed, native baseline build failed CS0136 in ScrollIntegration.cs (nested root declaration). Commit 947f7cc renames the item-root local and scopes the focus timing seam to NavigateScroll (new item reveal had a second Measure). Both source variants have exactly one occurrence of every timing seam after static checks. No production change, baseline remains 962daa3. Run 17 is the first corrected harness execution. Additional test-only cycle expands standard/short mixed-axis moves, vertical→horizontal and horizontal→vertical transitions, post-dispatch horizontal interruption and stale repeat. Adds process allocation delta, sampled handle/thread peak and delta, nearest-rank p99 (n=20, equals max; not a robust tail estimate). These are harness-process metrics including telemetry, not total browser/OS resource use; baseline-first ordering remains a limitation. Worker 04 reproduction matrix in WORKER04-REPRO.md. Remaining separate cases: nested horizontal and RTL (UIA logical axis vs DOM physical direction), native non-Chromium apps, physical takeover/mixed DPI, longer stress samples, event-delivery calibration and bounded item search.

Research: https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-eventsforclients (providers can omit events; single registration owner), https://microsoft.github.io/Hybrid-Computer-Use/ (short-lived semantic refs, live target checks and diffs), https://arxiv.org/abs/2504.14603 (UFO2 hybrid UIA/vision and isolated desktop), https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows (interruptible interaction). Architectural proposal: keep semantic reference and independent outcome proof separate; restrict any future search loop to a coordinator-approved target, explicit step/time budget, fresh page identity and observed progress, stop on cancellation, no movement, ambiguity or repeated state. No new production dependency or event-based wait reduction yet.
