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

UI Automation AutomationId is used for stable control identity, ValuePattern sets the text and InvokePattern calls the Talk/Send action. The runner inspects the app's mini/full-view state and refuses to submit if mini mode would route the button to voice instead of text. Browser event beacons are ordered by client sequence/time for deterministic first-action scoring.

Windows instrumentation: ETW/WPR/WPA for CPU scheduling, process/thread lifetime, disk and GPU traces where supported. P0-18 has opt-in WPR GeneralProfile capture that refuses to take over an existing trace. Process samples include RSS, working set, CPU, handles and threads. If nvidia-smi is installed, GPU utilization and VRAM used/total are sampled; otherwise status is explicitly unavailable. GeneralProfile alone is not GPU telemetry. Record app SHA, browser version, screen geometry/system DPI, scenario and action timestamps. Fault injection is restricted to disposable fixtures.
