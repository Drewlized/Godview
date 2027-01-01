# Godview performance and checks

On Windows with Node.js 22+, PowerShell 7 and the .NET 10 SDK, run from the repository root.

```powershell
node tools/live/server.cjs
```

Open [the local dashboard](http://127.0.0.1:48137/). In another terminal, run the focused checks with the private Windows desktop suite.

```powershell
pwsh -NoProfile -File tools/live/verify.ps1 -Offline
```

The browser reads local results every two seconds. Expand a row to see its scope, time and revision. Omit `-Offline` to run the ten focused suites alone. Scores show assertion counts. Tests can overlap. Neither a passing fixture nor the sum establishes accuracy on a real desktop.

The current branch, five recent code changes and the local tracking reference update from Git. No automatic fetch runs. Earlier revisions are excluded from the current count. Run from a clean checkout for reproducible results because the revision label identifies HEAD, excluding uncommitted edits. The [before and after measurements](../../docs/verification/quick-bar.md) are recorded benchmarks, independent of the live test counts.

The server binds to loopback and serves two read-only paths. It cannot run a test from the browser. The runner writes only suite states, counts, timestamps and revisions to ignored `artifacts/live/results.json`. No task history, screen content, microphone data or credentials are collected. Stop the server with Ctrl+C.
