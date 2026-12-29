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

Windows instrumentation plan: ETW/WPR/WPA for CPU scheduling, process/thread lifetime, disk and GPU traces where supported. Keep psutil RSS/CPU/thread samples as portable baseline; do not claim VRAM without a GPU telemetry provider. Record fixture seed, build/app SHA, browser version, screen geometry/DPI, scenario and action timestamps. Fault injection is restricted to disposable fixtures.
