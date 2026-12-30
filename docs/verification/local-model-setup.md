# P2-01 · Local chat and screen vision setup

## Choose an installation

Open **Settings → Models**. Pick a profile or manual model, review its full download size and press **Set up and start**. GODVIEW verifies the pinned Windows Vulkan runtime and each model with its vision files. A complete setup requests a local startup when idle. If the assistant is busy it leaves the task alone. Check the local engine status for readiness. File verification alone cannot establish that inference works.

For a 16 GB laptop GPU, try manual **Qwen3-VL 8B** first for visual tasks. Compare 4B on the same screens for latency. This starting recommendation is based on file footprint and the [earlier application checks](../STATUS.md). Actual device headroom, image cost and results vary. Select **Gaming** to keep the 2B profile on the CPU.

| Selection | Full download including runtime | What it installs |
|---|---:|---|
| Gaming or manual 2B | 1.58 GB | [Qwen3-VL 2B](https://huggingface.co/Qwen/Qwen3-VL-2B-Instruct-GGUF) |
| Manual 4B | 2.98 GB | [Qwen3-VL 4B](https://huggingface.co/Qwen/Qwen3-VL-4B-Instruct-GGUF) |
| Manual 8B | 5.81 GB | [Qwen3-VL 8B](https://huggingface.co/Qwen/Qwen3-VL-8B-Instruct-GGUF) |
| Maximum or manual 27B | 14.11 GB | [Qwen3.8 27B](https://huggingface.co/unsloth/Qwen3.8-27B-GGUF) |
| Balanced | 17.06 GB | 4B for routing and everyday tasks plus 27B for detailed requests and multiple displays |
| Qwen4 or Qwen4 CPU | 36.12 GB | [Qwen4 35B-A3B](https://huggingface.co/unsloth/Qwen4-35B-A3B-GGUF/tree/b068eeccbecff93347583944ec4d42bca763b8ce), two shards and a projector |

These are decimal download sizes. Allow additional disk space for runtime extraction and any repairs. Verified files can be reused. **Cancel setup** stops the remaining stages. Retry to resume available partial data. The individual runtime and model buttons remain available for smaller repairs. Speech and image generation are separate. Local inference needs no paid API or cloud account. Network access is necessary for missing assets. No model selection or provider changes as a side effect of setup.

The [pinned model records](../../src/strong-models.txt) use GGUF weights and a matching multimodal projector. The model cards list Apache 2.0. The [runtime archive](https://github.com/ggml-org/llama.cpp/releases/tag/b13805) and its digest are in [the installer manifest](../../src/speech-models.txt). The current [llama.cpp multimodal guide](https://github.com/ggml-org/llama.cpp/blob/master/docs/multimodal.md), also checked via Context7, explains the model/projector pair. Upstream capabilities do not prove support in the pinned build.

## Computer-use candidates to test

These are source leads reviewed on 2026-12-30. None of the following weights were added to the installer or tested in GODVIEW. Licenses are from the publisher pages. Compare proposed target locations offline first. A predicted coordinate must pass GODVIEW's own target, visibility, focus, consent and cancellation checks before any input.

| Candidate and weights | Published role | Proposed compatibility check |
|---|---|---|
| [Holo2 8B](https://huggingface.co/Hcompany/Holo2-8B) · Apache 2.0 | Computer navigation and grounding built on Qwen3-VL 8B Thinking | First trial for desktop grounding. Validate the image processor, chat template, coordinate mapping and parser before comparing with the existing Qwen3-VL Instruct profile. |
| [UI-TARS 1.5 7B](https://huggingface.co/ByteDance-Seed/UI-TARS-1.5-7B) · Apache 2.0 | Computer-use actions | Compare target accuracy and abstention. Map only supported actions into the existing proposal protocol, reject unknown sequences. |
| [Fara 7B](https://huggingface.co/microsoft/Fara-7B) · MIT | Browser actions from screenshots and history | Evaluate a bounded web adapter on disposable pages, including modal dialogs and unexpected redirects. |
| [GUI-Actor 7B](https://huggingface.co/microsoft/GUI-Actor-7B-Qwen2.5-VL) · MIT | Visual target proposals with a specialized attention head | Test a separate inference worker. A standard language-model GGUF can lose the grounding head. |
| [OmniParser v2](https://huggingface.co/microsoft/OmniParser-v2.0) | Icon regions and captions | Try the MIT icon_detect_v3 and icon_caption assets for unlabeled controls. The original icon_detect has separate AGPL-3.0 terms. Test a TorchScript worker before considering conversion. |

Evaluate motion separately with short-lived [optical-flow tracks](https://docs.opencv.org/4.x/d4/dee/tutorial_optical_flow.html) on synthetic moving controls. Reacquire identity after occlusion. Compare against fresh UI Automation and OCR for wrong-target rate, recall, abstention, time to first useful action, peak memory and interruption delay. Never reuse a predicted path as authorization to move the pointer.

## Implementation and evidence

At bcc3b7b575bf0a356e0988782964aaaa7a35f093, the previous installer only supplied the base 4B portion of Balanced and required a separate runtime step. LocalModelSetup snapshots the active selection, sequences the runtime and model installers, reuses validated local pairs, and stops on failure or cancellation. Popup.ModelInfo and InstallLocalAssetsClick show total size and stage, protect the selection during installation and start only when eligible. Brain.StartCore and setup share ModelSafety.Suffix. ModelSafety.PinnedBytes supplies exact lengths to the existing download space, range and integrity checks.

On Windows x64 with .NET SDK 10.0.405, the 11 entries in strong-models.txt matched the upstream LFS size and SHA-256 metadata for the pinned revisions via the Hugging Face model revision API with blobs enabled. This inspected metadata only.

- Run `dotnet build src/DrewOrbit.csproj -c Release`. Zero errors or warnings.
- Run `dotnet run --project tests/inference-load -c Release`. 44 checks passed including 16 new cases for planning, size, progress, bad profiles, isolated repairs, failed steps and cancellation at four boundaries. Setup transfers were substituted. Existing tests exercised real synthetic file checks and worker retirement.
- Run `pwsh -NoProfile -File tests/Offline.ps1`. 260 checks passed on a private Windows desktop. Two new WPF checks exercised the displayed Balanced plan and the routed cancel event against an in-progress fixture.

P2-01 remains open. Next run an isolated cold install, interrupt and resume a transfer, restart, check the loaded projector and compare actual image and action outcomes on 4B and 8B. No weights were downloaded, no live inference speed was measured and no personal settings were changed.
