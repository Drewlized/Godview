# Worker 04 / P0-18 handoff: P0-11 production scroll regression cases

Worker 05, web-gv-8f42. PR #8, reserved branch work/P0-11/web-gv-8f42. For disposable Windows interactive VM only. Do not run on user's active desktop. Use the dedicated NativeScroll.ps1 -DisposableSession from the branch; exact commits/runs below. The harness invokes production Desktop.ScrollRequest/NavigateScroll with independent loopback DOM offset telemetry and physical cursor samples; it does not cover full speech-to-Popup routing. Request coordinator approval before shared routing edits.

| Scenario | Exact evidence | Expected / actual |
|---|---|---|
| Split-pane ambiguity | 2a41392cd6448b2f24a41184361e17b13b6739ca, run 52500387357 | Unpointed request must refuse; baseline secondary pane +300px; candidate both zero. |
| Nested target | same run | Child +100px; ancestor/page unchanged. |
| Stale continuation after pre-cancel | 94fcdf2a900d9e12afd338ed826885c670f22bd2, run 52499176196 | Baseline stale repeat moved; candidate refused; subsequent runs pass. |
| Navigation before dispatch | 6498f4f1d071afa1c3a45024f630e83f8c9965ed, run 52497527498 | Change page in final guard, new doc must stay zero; verified refusal. |
| Reentrant request | a5503928753bc21b8891ab45e873899db02c1df7, run 52501622206 | Inner baseline moved +300px; candidate both interrupted, no movement, recovery verified. |
| Exact nested bottom | 49a239989c89877bafe2b7f8181b226df4cebef6, run 52502016000 | Refuse at bottom; reverse 3291->3191; parent zero. |
| Post-dispatch cancellation | same run | After independent first movement, cancel; already sent movement 300->600; no successful reply/stale repeat; fixture cancellation-to-return 0.2ms. |
| Cadence | 962daa39d1ac85cd18763d6d0f076a784b9ac8e0, run 52502715280 | short/bare/ordinary/short/bare baseline 100/300/300/100/300px, candidate 100/100/300/100/100px. |
| Horizontal mixed axis | 1b35a36751ae3e54603f54ae629fead9043ecca7 plus harness fix 947f7cc7e276fcf64c4f618a4f78c6aec76243ec | Expect target scrollLeft change only, no scrollTop/page/other pane or cursor movement. Candidate not yet verified. |
| Grounded item | 390b0468dd85dea8b68b809cf227e3abdb9afc28 plus harness fix 947f7cc | One unique synthetic offscreen button; independent elementFromPoint visibility and click count; unsupported pattern must refuse; runtime pending. |
| User takeover | pending physical rig | Change focus, mouse or keyboard during settlement; no success after detected takeover, no repeat, no retry. |

Additional system-wide assertions for P0-18: drive the actual input/voice route through its authorized interface, record parsed intent and cancellation token lifetime, exact response, all independent offsets and actual click count. Do not interpret safe refusal as completed movement. Compare same fixture, viewport, browser, DPI, starting positions, direction and step size. Verify other workers' changes together only after coordinator-approved integration. No personal profile or external page. Do not modify Scroll.cs from P0-18 without coordination.

CI links: https://github.com/Drewlized/Godview/actions/runs/52500387357 , https://github.com/Drewlized/Godview/actions/runs/52501622206 , https://github.com/Drewlized/Godview/actions/runs/52502016000 , https://github.com/Drewlized/Godview/actions/runs/52502715280 , https://github.com/Drewlized/Godview/actions/runs/52504611320 .
