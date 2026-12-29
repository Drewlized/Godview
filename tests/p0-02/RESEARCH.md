# Native audio and streaming research

## Native packet contract
Microsoft GetBuffer: https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudiocaptureclient-getbuffer
Flags: https://learn.microsoft.com/en-us/windows/win32/api/audioclient/ne-audioclient-_audclnt_bufferflags

Device position is stream-relative frames; QPC timestamp is in 100ns units, not raw counter ticks. Release packets promptly. Silent flag means ignore payload and supply zeros; discontinuity invalidates affected utterance; timestamp error makes timing unreliable. Callback spacing is not frame continuity. Isolated Continuity class is a consumer-side prototype, not wired to native packets or action dispatch. Require explicit fresh utterance boundary after gap, reject stale generations, never silently switch endpoint.

## Candidate streaming recognition
Moonshine: https://github.com/moonshine-ai/moonshine
Model inventory: https://github.com/moonshine-ai/moonshine/blob/main/docs/models/available-models.md
License: https://github.com/moonshine-ai/moonshine/blob/main/docs/license.md
Upstream advertises local streaming STT, Windows, English and Spanish among other languages. Streaming models MIT; legacy non-streaming Spanish Base is noncommercial. Verify exact model license and digest before download. No Godview measurements yet.
Sherpa Zipformer: https://github.com/k2-fsa/sherpa-onnx/blob/master/flutter/sherpa_onnx/example/example.md
Upstream lists Windows x64 English and Chinese/English streaming examples. Existing Sherpa dependency makes isolated experiment attractive; model-specific license and integrity still require verification.

Compare identical PCM, fixed runner, cold/warm latency, first partial/final, WER, correct/rejected/wrong controls, CPU/RSS, GPU/VRAM where available. No production dependency changes. Streaming partials cannot authorize consequential actions. Model sizes and comparative resource results not yet established. No extra audio filtering proposed.
