# Visual context, prediction and timing

Application revision [711bafbf35d58fc83bec6c78f970562df920cbf0](https://github.com/Drewlized/Godview/commit/711bafbf35d58fc83bec6c78f970562df920cbf0).

## Changes

- Screen text observations preserve bounded OCR word rectangles in normalized image coordinates for sparse accessibility trees. The planner receives the observations with the image. Navigation hints require evidence in the current tree.
- Explicit current-page searches stay on the general browser route. Video context is rechecked against the current window.
- Partial intent preparation can warm the local application catalog. A matching final request is required to reuse a prediction. Preparation does not dispatch an action.
- Local decode speed uses the server's predicted token count and duration when present. Missing or invalid timing data remains unavailable.

## Checks

Ran `pwsh -NoProfile -File tests/Offline.ps1` on Windows. The isolated desktop run passed 139 checks, including coordinate normalization, current-page search, hint evidence, prediction invalidation and decode timing parsing. The script published the Release application into a disposable directory.

## Limits

The checks use fixtures and mocked timing data. They do not establish live OCR accuracy on unfamiliar applications, end-to-end voice latency, a measured decode rate on the user's hardware, or a 500 tok/s result. Test real multi-display windows, noisy speech, interruptions and matched model workloads before marking the integrated roadmap items verified.
