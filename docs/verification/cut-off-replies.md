# P2-01 · Replies that stop at the length limit

At e00389fc2283805d5ce39b66011b1a40b58fde37, Brain.Complete keeps the reported finish reason. Before this
revision `[DONE]` counted as success whatever the reason, so a plan or route
that reached the token limit could be used if its JSON happened to close.
The Messages API path ignored `stop_reason` in the same way.

Plans, routes and choices now require a normal stop. A chat answer keeps its
partial text and says that it was cut off. The notice stays out of model
history. An error record inside a stream is reported as an error.

On Windows x64 with .NET SDK 10.0.405, against a local stub server:

- `dotnet run --project tests/truncated-replies -c Release` passed 29 checks.
  With the 2d97ca7 sources, 13 passed and 16 failed.
- `pwsh -NoProfile -File tests/inference-load/Run.ps1` passed. At 2d97ca7 its
  BrainStream step did not compile (`DecodeTiming` missing). The hosted
  inference workflow failed at 6e3b36a with that same compiler error.

The [pinned llama.cpp source](https://github.com/ggml-org/llama.cpp/tree/b13805/tools/server)
reports `length` and then sends `[DONE]` when a limit is reached.

No model was run, so the frequency of cut-off replies is unmeasured. OpenAI,
OpenRouter, Gemini and Claude were not contacted. The notice was not checked
in the window or in speech. A finished plan with missing coordinates is a
separate case that this change does not cover.
