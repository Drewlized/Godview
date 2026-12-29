# P0-16 engineering backlog

Updated for branch `work/P0-16/pc01-w06-a93d270c`. Keep findings evidence-led; close an item only with a repeatable before/after result on the same model, inputs, build and machine.

## Verified in this assignment

- Full SHA-256 verification remains mandatory for every required model asset. Invalid assets and verification errors cancel sibling reads; caller cancellation remains distinguishable.
- A synthetic 96 MiB warm-file benchmark found no stable throughput benefit from reads larger than 1 MiB. Disabling the redundant `FileStream` buffer reduces measured synchronous verifier-thread allocation from about 1 MiB/run to below 1 KiB/run, with throughput inside run-to-run noise.
- The complete 121-check offline suite can run on a Windows host without installed Paint by injecting the known Paint catalog record into a temporary CI copy of `Apps.cs`. The production source and catalog assertions are not changed.
- Privacy-safe in-memory timing snapshots now separate asset discovery, integrity verification, hardware discovery, launch-to-health-ready, payload serialization, first streamed content, stream duration, and response completion. Per-model completed request latency retains a bounded window of 128 duration samples; p50 is reported immediately, p95 after 20 samples, and p99 after 100. Request samples retain only model/version labels, outcome, character/chunk counts, server CPU delta and working set before/after; they do not retain prompts, images or response text. Four executable stream tests cover delayed first content, completion, in-stream cancellation, and an incomplete stream; three tests cover percentile thresholds, concurrent adds and the window bound.
- The current llama.cpp health interface does not separate process launch, model load and health readiness. The combined duration is labeled launch-to-ready (includes model load). Time-to-first-content includes queue/prompt processing; chunk count is not tokenizer token throughput. Process CPU deltas can include concurrent work in the shared server. GPU/VRAM and peak working set remain unavailable in this first instrumentation slice.

## Next measurement cycles

1. **Real model cold and warm paths** — obtain coordinator-approved assets and a fixed reference machine. Record OS/build, GPU and driver, available RAM/VRAM, exact model hashes, cold/warm distinction, verification duration, engine startup, first token, prompt throughput, generation throughput, peak process working set, and GPU memory/utilization. Compare 4B, 8B and Qwen4 on an identical input set. Current checkout has no engine directory or model weights, so no real-model result is claimed.
2. **Failure and cancellation recovery** — measure cancellation during hash, engine load, prompt prefill and token streaming; confirm model integrity is rechecked after restart and no orphan server remains. Add integration cases only when disposable model assets are available.
3. **Balanced profile model switching** — it routes routine work to 4B and selected complex work to 27B, while `Ensure` replaces the single server when the selected model changes. Measure repeated 4B↔27B turn latency and peak RAM/VRAM. Evaluate residency or a deliberate hysteresis policy against the memory budget before changing model selection or load behavior.
4. **Prompt/KV cache** — llama.cpp prompt RAM cache is currently disabled with `--cache-ram 0`, and idle-slot caching is also disabled. Test a bounded cache with `--metrics`, per-slot separation, alternating conversation and route requests, cache eviction, cancellation, and memory pressure. Never share user/task prefixes across slots or persist content to disk without an explicit privacy review.
5. **Concurrent subsystem pressure (Workers 01 and 02)** — coordinate representative screen-frame preprocessing and speech-recognition load with model inference. Record per-process and system CPU, RAM, GPU engine, VRAM, queue delay, TTFT and task completion under isolated and overlapping load. Keep their reserved files untouched; agree on the test fixture, hardware, and telemetry fields before making cross-subsystem scheduling proposals.
6. **Vision-specialist option** — compare the current llama.cpp GGUF vision path against a small ONNX grounding model only if the existing installed runtime or approved packaging can host it. ONNX Runtime execution providers (CUDA, TensorRT, DirectML, OpenVINO) accelerate compatible ONNX graphs; they do not directly accelerate the current GGUF model. Measure preprocessing, grounding accuracy, load cost and resource contention before proposing a dependency.

## Architecture research to turn into measured prototypes

- llama.cpp currently offers continuous batching, RAM prompt caching, speculative decoding and `/metrics`; cache and speculative paths need the exact shipped server build and model tested before enabling.
- OpenAI Skydive is a reference for concurrent perception, action and interruption with fast safety monitoring. Its desktop product is not a drop-in local inference runtime for Godview; use it as an interaction architecture reference, not as a performance result for this app.
- Qwen3-VL offers agent-oriented visual perception and grounding capabilities. UI-TARS and specialist grounding systems are candidate baselines only; evaluate supported formats, licensing, maintenance and quality on Godview's fixture set before adoption.
- ONNX Runtime, CUDA, TensorRT, DirectML, Vulkan and OpenVINO apply to model/build combinations they support. Keep the current verified GGUF path as the baseline and test alternatives on the same host and task set.

## Coordination

Worker 06 needs the representative screen and speech workloads, overlap test conditions, and resource telemetry definitions from Workers 01 and 02. This branch changes only P0-16 files and CI; it does not change their reserved code.
