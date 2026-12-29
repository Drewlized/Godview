# Benchmark methods adapted for P0-18

- Windows Agent Arena: reproducible Windows desktop tasks and environment setup; adapt VM isolation and task postconditions.
- OSWorld: known initial state and executable evaluators; adapt independent postcondition checks and resettable scenarios.
- WindowsWorld: multi-application workflows with intermediate checkpoints; adapt checkpoint scoring.
- ScreenSpot-Pro: high-resolution grounding and small controls; adapt target-size and mixed-DPI fixtures.
- BrowserGym: shared browser task/action interface; adapt deterministic fixture reset and action ledgers.
- DoomArena: malicious-environment and prompt-injection threat models; adapt visible/hidden page attacks.
- Microsoft UFO/UFO²: UI Automation/native controls plus visual grounding; adapt same-task cross-control tests.
- Agent S: trajectory-level computer-use evaluation; retain failed-action traces.
- OpenAI Skydive: real-time multimodal interaction, interruption and streaming state; adapt event timing and takeover checks.

Microsoft UI Automation is an accessibility and automated-testing object model; its control tree and AutomationId are preferable to brittle visible labels. OS-level input injection requires an unlocked interactive desktop, so the P0-18 workflow gates production UIA behind a dedicated self-hosted runner and explicit preflight. Playwright Trace Viewer provides before/action/after DOM snapshots, screenshots, network and console records; P0-18 retains traces only for failed synthetic-fixture cases.

Windows instrumentation: ETW/WPR/WPA for CPU scheduling, process/thread lifetime, disk and GPU traces where supported. P0-18 has an opt-in WPR GeneralProfile wrapper that refuses to take over an existing trace. GeneralProfile is not GPU/VRAM evidence; GPU telemetry needs a validated provider/profile. Portable psutil samples record RSS, Windows working set, CPU, handles and threads. Record fixture seed, build/app SHA, browser version, screen geometry/DPI, scenario and action timestamps. Fault injection is restricted to disposable fixtures.
