# P0-16 local model benchmark harness

This isolated tool verifies existing local model assets with the production `ModelSafety.VerifyFile` implementation, and can run an opt-in benchmark against an already installed `llama-server.exe`. It never downloads models. Verification-only is the default. Keep the output file private; it records asset hashes, timings, resource snapshots and fixture image hashes, but not prompts or generated text.

For read-only device, driver, and telemetry discovery, run `tests/p0-16/benchmark/HardwareInventory.ps1`. It does not install drivers, compile models, or start inference. It reports Windows-visible NPU/GPU devices, present Intel AI Boost driver, whether a Python OpenVINO runtime is importable (and its device list if so), available GPU/NPU performance-counter sets, and an optional system-wide `nvidia-smi` snapshot. Device presence does not establish that a framework can execute a model on that device.

`--self-test` also exercises the isolated `ResourceBudgetScheduler` policy: bounded concurrent enqueue, replacement by latest key, interactive admission and overload rejection, age-based fairness, stale-generation/expired/canceled retirement, and device choices based on validated model support, queue/memory headroom and thermal/contended flags. Its `DeviceOffer.ModelValidated` must represent prior real model compilation and execution on that exact backend; queue policy alone cannot claim acceleration. The prototype only returns a plan, never starts or cancels hardware work, and is not wired into production.

## Offline check

```powershell
dotnet run --project tests/p0-16/benchmark/ModelBenchmark.csproj -c Release -- --self-test
```

## Verify an existing local model without inference

```powershell
dotnet run --project tests/p0-16/benchmark/ModelBenchmark.csproj -c Release -- --model 2B --engine-dir <approved-engine-directory> --manifest src/strong-models.txt
```

## Inference run

Only use in a separate window after verifying the personal Godview application and other inference workloads are idle. Use assets already approved for use and a new output path. The harness refuses to start if known Godview or llama-server processes are active, binds its server to loopback, verifies model files before use, and creates the output without overwriting an existing file. Actual model execution is deliberately excluded from CI and was not run as part of this change.

The first version supports the installed Vulkan or CPU llama.cpp server. It records launch-to-health, payload preparation, first streamed content, full response, optional server token counters, server working set/CPU time, exact asset hashes, host details and optional NVIDIA system-wide snapshots. Reports separate the first fresh server process from later process starts, and the first request in each process from later requests in that process. These are process/request warmup buckets, not a claim of cold disk cache: OS file cache state is uncontrolled. Stream chunks are not called tokens. GPU snapshots are system-wide, not request-attributable. Independent GPU utilization attribution is unavailable. Percentile p95/p99 are omitted until sample count reaches 20/100 respectively; reports retain individual numeric samples for offline uncertainty analysis.

Prompt caching stays disabled by default to match production. For controlled cache experiments, set `--cache-ram <MiB>` and optionally `--cache-idle-slots`; compare equal runs with `--cache-ram 0` and nonzero bounded cache. `--prompt-mode rotate` varies a fixed synthetic user prompt, while `--prompt-mode repeat` repeats the same fixed prompt to create a reuse case. These controls do not change application defaults. Keep cache experiments in one isolated server lifetime and do not use private conversation context.

The harness requires the model assets named by `ModelSafety.Required` for the selected model (including the vision projector where applicable), plus a trusted manifest and matching engine installation. It does not alter production settings, and benchmark results alone do not justify changing defaults.
