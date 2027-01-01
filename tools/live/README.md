# Godview performance and checks

On Windows with Node.js 22+, PowerShell 7 and the .NET 10 SDK, run from the repository root.

```powershell
node tools/live/server.cjs
```

Open [the local dashboard](http://127.0.0.1:48137/). In another terminal, run the focused checks with the private Windows desktop suite.

```powershell
pwsh -NoProfile -File tools/live/verify.ps1 -Offline
```

The browser reads local results every two seconds. Expand a row to see its scope, time and revision. Omit `-Offline` to run the 28 focused local test groups alone. With Windows integration there are 29 local groups. The 30th group comes from the hosted Windows workflow. The total includes successful checks from passing local groups and verified hosted actions for this revision, even if the full hosted group failed. IN-22 stays marked “failing on Windows” until a completed run for this revision explicitly verifies the background action. A failure elsewhere in that run does not erase this evidence. Tests can overlap. Neither a passing fixture nor the sum establishes accuracy on a real desktop.

The current branch, five recent code changes and the local tracking reference update from Git. No automatic fetch runs. Earlier revisions are excluded from the current count. Run from a clean checkout for reproducible results because the revision label identifies HEAD, excluding uncommitted edits. The [before and after measurements](../../docs/verification/quick-bar.md) are recorded benchmarks, independent of the live test counts.

## Work queue

Pick one assigned ID from the [work queue](../../docs/WORK-QUEUE.md), read its short note and find the named check on the dashboard. Report the ID, change, test result and remaining risk before taking another row. Hardware and follow-up rows need separate acceptance work.

The dashboard reads results from `GET /status`. [GET /queue](http://127.0.0.1:48137/queue) reads both Markdown tables in order and returns a JSON array with `id`, `lane`, `check`, `task` and `note` fields. A missing or invalid queue returns HTTP 503. Run `node tools/live/check.cjs` to test both features with simulated data and no running server.

The server binds to loopback and serves read-only paths. It cannot run a test from the browser. The runner writes only suite states, counts, timestamps and revisions to ignored `artifacts/live/results.json`. No task history, screen content, microphone data or credentials are collected. Stop the server with Ctrl+C.

## Hosted Windows results

Run `node tools/live/sync-hosted.cjs` with GitHub CLI signed in to update the hosted group from the latest Windows focus job for the checked-out revision. The dashboard picks up the new counts on its next poll. The importer also accepts job log text on standard input with `--stdin <commit SHA> <run ID> <success|failure|running|cancelled>`. Only aggregate counts and the GitHub run link are saved. Run `node tools/live/hosted.test.cjs` to verify the log parser.
