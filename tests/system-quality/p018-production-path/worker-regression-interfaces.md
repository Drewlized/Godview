# Worker regression coordination — read-only

P0-18 consumes published behavior and adds independent tests only. It does not edit reserved worker paths.

| Worker | Published change inspected | Independent regression cases |
|---|---|---|
| 01 | PR #1 browser/p0-07-codex-targeting, 192f5f42cdf6dbeea420cc13bbcf986d5e6360f9: PageLinks.cs, VisualCards.cs, multi-monitor targeting | stale/reordered cards, duplicate accessible title, small icon, overlay, moved window, cross-display and DPI race |
| 02 | PR #4 work/P0-02/6b33766d-cb6c-83ea-990e-de31e976814a, 984cf3f81bc41f5f79e0a65d5f94be64921385b7: AudioSetup.cs, Voice.cs, WASAPI probe | wrong endpoint, unplug/replug, silence, noisy negation, duplicate transcript, cancellation during partial/final disagreement |
| 03 | PR #10 work/P1-05/gv-w03-orch-20261229, 223ef5166e4729d00a888267696696d5186573d7: TaskOrchestration.cs, OrchestrationJournal.cs | correction, “other one”, stop/go back, rapid request, context invalidation |
| 05 | PR #8 work/P0-11/web-gv-8f42, 1b35a36751ae3e54603f54ae629fead9043ecca7: Scroll.cs and isolated native scroll tests | nested pane, horizontal scroll, focus loss, takeover, stale continuation, reverse scroll |
| 06 | PR #9 work/P0-16/pc01-w06-a93d270c, 12b59816623b701d99714dfb0f4044cfee335319: ModelSafety.cs and verifier benchmark | cold/warm startup, delayed inference, CPU/RAM/handles, model failure, memory soak |

No production defect is confirmed by these read-only inspections. Defect reports require exact commit, reproduction, expected/actual behavior, logs, severity and owner.
