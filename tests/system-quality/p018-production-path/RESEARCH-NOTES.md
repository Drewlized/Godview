# Agent evaluation research and Godview adaptations

Research uses public papers, official documentation and maintained repositories. No proprietary implementation details are inferred.

| System | Evaluation method | Godview adaptation | Limit |
|---|---|---|---|
| Windows Agent Arena | Reproducible Windows VM tasks, broad real apps, resettable state and parallel execution | Dedicated disposable VM, preflight and repeatable states | Heavy VM infrastructure; repository declares MIT, but review dependency licenses separately |
| OSWorld | 369 tasks with initial-state setup and custom execution-based evaluators | Explicit initial state and independent evaluator | Evaluator still needs trustworthy state evidence |
| WebArena | Self-hostable realistic websites and long-horizon web tasks | Local disposable websites and deterministic reset | Service state/dependencies need reset |
| VisualWebArena | Multimodal visual web tasks | Duplicate visual cards, small targets, ambiguous content and injection | Does not cover native Windows apps |
| BrowserGym / AgentLab | Unified browser interface and benchmark integrations | Modular browser fixture and replay API | Browser abstraction cannot prove native desktop correctness |
| ScreenSpot-Pro | High-resolution professional UI grounding, small controls and many apps | Target-size, resolution, mixed-DPI and coordinate transform tests | Grounding does not prove execution/final state |
| WindowsWorld | 181 tasks across 17 apps; about 78% multi-app and roughly five checkpoints/task | Per-app checkpoint scoring, not result-only | Current P0-18 multi-app workflows are file simulations |
| Agent S / Agent S2 | Experience-augmented hierarchical planning and dynamic subtask refinement | Preserve plan version, trajectory, checkpoint and recovery evidence | Research architecture is not proof of Godview internals |
| Microsoft UFO² | Host/App agent decomposition; UIA + Win32/COM with visual fallback | Native/visual adapter comparison and per-app contracts | Reference architecture, not a drop-in harness |
| DoomArena | Configurable adversarial environments and modular attacks | Explicit untrusted page/UI/context fault tags | Requires scoped threat model and safe test actions |
| Windows UI Automation | AutomationId, ControlType, Name and control patterns | Use UIA identity and patterns for actual Godview entry path | AutomationId is sibling-scoped and not guaranteed globally unique/stable |
| Playwright Trace Viewer | Action timeline, screenshots, before/action/after DOM snapshots | Retain traces on failure and correlate with audit IDs | Cannot observe native actions outside browser |
| Hypothesis | Property-based generation of edge cases/invariants | Generate first-action, abstention, gap, duplicate and timestamp cases | Complements curated scenarios |
| ETW / WPR / WPA | Non-invasive system/application event collection with selectable profiles | Keep WPR opt-in and session-ownership guarded | GeneralProfile is not GPU telemetry |
| OpenAI Skydive (public descriptions only) | Live desktop video/audio, real-time steering/interruption, takeover and stop control; public safety addendum describes real-time monitoring/intervention | Continuous observation, correction, takeover, stop-latency and policy-checkpoint tests | Public material does not disclose proprietary model internals |

## Public sources

- Windows Agent Arena paper/repository: https://arxiv.org/abs/2409.08264 · https://github.com/microsoft/WindowsAgentArena
- OSWorld: https://arxiv.org/abs/2404.07972
- WebArena: https://arxiv.org/abs/2307.13854 · https://github.com/web-arena-x/webarena
- VisualWebArena: https://aclanthology.org/2024.acl-long.50/
- BrowserGym: https://github.com/ServiceNow/BrowserGym
- ScreenSpot-Pro: https://arxiv.org/abs/2504.07981
- WindowsWorld: https://aclanthology.org/2026.findings-acl.750/ · https://github.com/HITsz-TMG/WindowsWorld
- Agent S: https://proceedings.iclr.cc/paper_files/paper/2025/hash/394c7c30ea87b5c3521b4d9e9d419071-Abstract-Conference.html
- DoomArena: https://openreview.net/pdf/d7f3d898926bf95b480a8e90453c30b3729d1933.pdf
- Microsoft UFO²: https://microsoft.github.io/UFO/ufo2/overview/ · https://www.microsoft.com/en-us/research/publication/ufo2-the-desktop-agentos/
- UIA: https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-usefortesting · https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.invokepattern
- Playwright traces: https://playwright.dev/python/docs/trace-viewer-intro
- Hypothesis: https://hypothesis.readthedocs.io/en/latest/
- WPR/ETW: https://learn.microsoft.com/windows-hardware/test/wpt/introduction-to-wpr · https://learn.microsoft.com/en-us/windows-hardware/test/wpt/event-tracing-for-windows
- OpenAI Skydive: https://openai.com/index/meet-skydive/ · https://learn.chatgpt.com/docs/features/skydive · https://deploymentsafety.openai.com/gpt-6-1-terra/skydive

No external benchmark source code was copied into P0-18. Repository license files/metadata inspected: Windows Agent Arena MIT; OSWorld Apache-2.0; WebArena Apache-2.0; VisualWebArena MIT; BrowserGym Apache-2.0. License references: https://github.com/microsoft/WindowsAgentArena/blob/main/LICENSE · https://github.com/xlang-ai/OSWorld/blob/main/LICENSE · https://github.com/web-arena-x/webarena/blob/main/LICENSE · https://github.com/web-arena-x/visualwebarena/blob/main/LICENSE · https://github.com/ServiceNow/BrowserGym/blob/main/LICENSE. These are repository-level licenses only; datasets, task content, website assets, models, submodules and third-party dependencies may have separate terms. WindowsWorld, Agent S and DoomArena repository/data licenses were not verified in this pass. Review the exact pinned revision and all transitive dependencies before any reuse.
