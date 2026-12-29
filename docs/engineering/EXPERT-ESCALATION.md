# GODVIEW expert escalation ledger

**Purpose:** Reserve specialist-model usage for genuinely difficult problems while the primary lead engineer completes routine and substantial engineering independently.

**Canonical writer:** Primary lead engineer on `integration/lead-audio-baseline-20261229`. Specialist reviews are advisory; the lead integrates and verifies all changes.

## Escalation entry template

Copy this section for each issue that meets the escalation criteria in [AGENTS.md](../../AGENTS.md).

### [ID] — [short title]

- **Priority:** P0 / P1 / P2
- **Status:** Investigating / Ready for specialist / Specialist review / Integrated / Verified / Closed
- **Branch and exact SHA:**
- **Affected files and methods:**
- **User-visible impact:**
- **Minimal reproduction:** exact commands, fixture and expected/actual behavior
- **Evidence:** failing test names, relevant log excerpts, CI URL, artifact IDs and checksums
- **Measurements:** baseline/candidate, workload, sample count, p50/p95/p99/max and resource metrics where relevant
- **Attempts:** distinct approaches tried and why each failed
- **Research:** authoritative documentation/upstream sources already reviewed
- **Competing hypotheses:**
- **Specific questions for specialist:**
- **Proposed bounded correction:**
- **Acceptance criteria:** positive controls, negative controls and exact verification commands
- **Next executable action:**

## Rules

- Do not add routine bugs that the lead can reasonably fix.
- Escalate after three substantive distinct failed approaches, or sooner for serious architectural, concurrency, native-lifetime, security or data-integrity uncertainty.
- An escalation never suspends independent engineering.
- Never include credentials, tokens, private user data or secrets.
- Specialist output is not accepted until reviewed, integrated and tested by the lead.
- Keep exact source revisions and artifact provenance so the specialist does not need to rediscover context.
- Close entries only with reproducible evidence.

### GV-P0-19-UPDATE-01 — Safe activation and recovery

- **Priority:** P0
- **Status:** Specialist review integrated; activation and rollback remain unimplemented
- **Branch and exact SHA:** `integration/lead-audio-baseline-20261229` at `cbf041f0314ecf3874a8321aa885223dd3d11a15`
- **Affected files and methods:** `src/AppUpdates.cs` (`Interpret`, `DownloadVerifiedAsync`, `SendPackageAsync`, `ExistingPackageMatchesAsync`, `RejectUnsafeStagePath`); `src/AppUpdateUi.cs` (`CheckGodviewUpdates`).
- **User-visible impact:** The app can discover a stable release and download its x64 asset into LocalAppData after explicit consent. Size and SHA-256 are checked before same-volume promotion. The UI does not install it. Settings and user data have not been tested across an update.
- **Minimal reproduction:** On Windows, run `dotnet run --project tests/app-updater/UpdateDiscovery.csproj -c Release`. Synthetic release JSON and a deterministic `HttpMessageHandler` exercise verified bytes, idempotent reuse, digest mismatch, short content, HTTP failure, interrupted read, allowed and foreign redirects, HTTP 206, unsafe paths and collision refusal. This does not exercise a real GitHub asset or installation.
- **Evidence:** Previous metadata-only baseline passed 24/24 updater checks in [run 52562092232](https://github.com/Drewlized/Godview/actions/runs/52562092232). [Run 52562665394](https://github.com/Drewlized/Godview/actions/runs/52562665394) failed the separate P0-18 UIA harness because a `ShowInTaskbar=false` WPF window was searched through `RootElement.Children`; the log first reported `visible=True title=Audio · Godview`. The harness was changed to use the HWND and [run 52565184787](https://github.com/Drewlized/Godview/actions/runs/52565184787) passed on `fb774ffaa6013605038dd927f5a521fbff68ae84`. [Run 52566251992](https://github.com/Drewlized/Godview/actions/runs/52566251992) completed failed on `cbf041f0314ecf3874a8321aa885223dd3d11a15`: Release publish, baseline/candidate startup and restart, original/matched offline checks, W02, W04 persistence and intent regression passed; updater tests and P018 UIA acceptance failed. Updater stopped at the staged-collision case because the fixture used package version `0.36.1` while the validated URL tag was `v0.36.1`; nullable analysis also warned on `tag`. P018 UIA threw `ArgumentException: hwnd cannot be IntPtr.Zero` after the lock was released before a queued UIA Quit click ran. GitHub exposed job status but denied the detailed log ZIP to this environment. Local .NET SDK and PowerShell are unavailable.
- **Measurements:** No update-package latency, full release package, process-restart, recovery or rollback measurements yet.
- **Attempts:** The original integration code only checked release metadata and opened the official page; it did not download, install or recover. The owner’s prior checkpoint reports searching the mounted files, Library ZIP inventory, branches and nine pages of Actions artifacts for P0-19 R5–R9 without finding the R8/R9 source archive. Their exact filenames and checksums were not supplied. A first staging draft used automatic redirects and cleaned a random partial path without tracking ownership. Specialist review identified these risks; `cbf041f` now disables automatic redirects, allowlists the GitHub asset host, requires HTTP 200, scopes writers and response disposal before promotion, tracks partial-file ownership, reuses only size/hash-matching stage files and rejects app-tree/reparse paths.
- **Research:** Specialist review cited [.NET 10 redirect handling](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Net.Http/src/System/Net/Http/SocketsHttpHandler/RedirectHandler.cs), [HttpResponseMessage disposal](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Net.Http/src/System/Net/Http/HttpResponseMessage.cs#L210), [GitHub immutable releases](https://docs.github.com/en/code-security/concepts/supply-chain-security/immutable-releases), [WinVerifyTrust](https://learn.microsoft.com/en-us/windows/win32/api/wintrust/nf-wintrust-wintrust), [GetFinalPathNameByHandleW](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfinalpathnamebyhandlew) and [ReplaceFileW failure states](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew). The SHA-256 match authenticates the downloaded bytes against GitHub API metadata; it is not a publisher signature or release attestation.
- **Competing hypotheses:** Activation could use a ZIP-based version directory plus a signed launcher and version pointer, or a signed MSIX/installer. The repository currently advertises ZIP, MSIX and EXE assets but has no recorded signer identity, immutable release attestation, canonical installation identity, updater journal or health contract. Existing `engine`, `voice` and Godview profile directories may be provisioned separately and must not be replaced.
- **Specialist review:** An independent Astra review recommended a signed launcher, immutable version directories and a durable per-installation journal. It noted that the current `--quit` route forwards to a session-wide singleton and that a PID-scoped tray event does not prove the prior process retired. Activation must wait on the actual process handle, launch the candidate by absolute path, bind readiness to that process/version/transaction and require sustained health before committing. Rollback must reconcile journal, pointer and running process after restart.
- **Proposed correction:** Keep staging non-installing. Before activation, establish package and publisher identity, canonical installation path, exact ownership of runtime/profile data, durable transaction phases and an isolated helper process. Do not replace the active image or record success from a quit request alone.
- **Acceptance criteria:** Real signed x64 package; wrong signer, architecture, version, dependency or hash refused; profile and separate runtime assets byte-identical; interrupted writer never deleted while owned; active process handle confirmed retired; activation journal survives forced termination after each phase; candidate health proven by its own process handle and transaction ID; failed health restores the previous working version; repeated update and rollback do not duplicate effects.
- **Next executable action:** Run the corrected synthetic updater suite and full Windows workflow on the next exact integration SHA. Then locate or request the missing R8/R9 archive if it becomes available; otherwise define the package signer/attestation and installation identity from actual release configuration before implementing activation and rollback. Continue unrelated verified P0 work while that release configuration is absent.

### GV-P0-18-UIA-01 — Deterministic close and isolated persistence acceptance

- **Priority:** P0 (test data-integrity boundary); product close-guard behavior remains under acceptance
- **Status:** Fix implemented locally; Windows verification pending
- **Branch and exact SHA:** Failure reproduced on `integration/lead-audio-baseline-20261229` at `cbf041f0314ecf3874a8321aa885223dd3d11a15`; candidate correction is uncommitted at ledger edit time.
- **Affected files and methods:** `tests/system-quality/p018-production-path/preferences-ui-acceptance/Program.cs` (`Main`, `RunAcceptance`, `Invoke`, `SelectDifferentVoice`, `EnsureInside`); `src/AppPaths.cs`; persisted paths in `src/Popup.cs`, `src/AudioSetup.cs`, `src/Gestures.cs`, `src/Lessons.cs`, `src/SpeakerFilter.cs`, `src/PublicLibrary.cs`, `src/Providers.cs`, and `src/AppUpdateUi.cs`.
- **User-visible impact:** No product defect is established. The acceptance test could release a held file lock before WPF processed a queued UIA Quit, then lose the window and fail to prove save cancellation. The test also relied on `LOCALAPPDATA` environment mutation without proving .NET resolved the app’s paths under its temporary directory; its malformed-file writes could target the runner account’s real preferences.
- **Minimal reproduction:** On Windows, publish `src/DrewOrbit.csproj` to `artifacts/program`, then run `dotnet run --project tests/system-quality/p018-production-path/preferences-ui-acceptance/PreferencesUiAcceptance.csproj -c Release -- artifacts/program`. At failing source SHA `cbf041f`, UIA runs Done and Quit while the preferences file has `FileShare.None`; Run `52566251992` failed with zero HWND at `Program.cs:154` after the Quit request ran after the lock was released.
- **Evidence:** [Run 52566251992, integrated Windows job](https://github.com/Drewlized/Godview/actions/runs/52566251992/job/162646201046) reports both updater and UIA steps failed; both startup/restart matrix jobs and other integrated regression steps passed. Exact UIA exception was `ArgumentException: hwnd cannot be IntPtr.Zero` from `AutomationElement.FromHandle`. The Actions job JSON is available; downloading its detailed log ZIP returned HTTP 403 in this environment.
- **Measurements:** No timing measurements are relevant. The harness has a 10-second bounded dispatcher barrier and state waits.
- **Attempts:** Replacing desktop `RootElement.Children` enumeration with the known WPF HWND fixed the earlier window-discovery failure and passed run `52565184787`. That did not order a later UIA `InvokePattern` click against a higher-priority `Dispatcher.Invoke`, so the Quit event remained queued past the lock scope. Initial fixture isolation set `LOCALAPPDATA` but never checked `Popup.PrefFile` or `AudioSetup.SettingsFile` before writing.
- **Research:** [WPF ButtonAutomationPeer](https://github.com/dotnet/wpf/blob/v10.0.0/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Automation/Peers/ButtonAutomationPeer.cs#L38-L50) schedules the click at Input priority; [WPF Dispatcher](https://github.com/dotnet/wpf/blob/v10.0.0/src/Microsoft.DotNet.Wpf/src/WindowsBase/System/Windows/Threading/Dispatcher.cs#L626-L630) processes higher-priority work first; [WPF Window closing implementation](https://github.com/dotnet/wpf/blob/v10.0.0/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Window.cs#L4340-L4418) cancels closure when a handler sets `Cancel`. Runtime `Environment.GetFolderPath(LocalApplicationData)` uses the Windows known-folder path, so setting the process environment variable alone is not a proof of isolation.
- **Competing hypotheses:** Failure could be a test-only ordering race or a production close-guard defect. A test can distinguish these by recording the `Closing` event after the production handler, checking `Cancel`, observing no `Closed` event and a stable HWND while locked, then requiring a normal close after durable retry.
- **Proposed bounded correction:** Drain WPF work through a bounded Background-priority dispatcher barrier after UIA actions and selection. Record first and later Closing results and Closed event. Centralize app-data root reads behind `AppPaths`, set its isolated root before loading preference/audio static paths, and verify both paths are descendants of a unique temp root before writing malformed fixtures.
- **Acceptance criteria:** Exact Windows UIA acceptance passes with a confirmed cancelled close and no Closed event while preferences are locked, same visible nonzero HWND, and successful close after retry; audio Cancel is observed to close its window; every malformed fixture path is proven inside the unique temp root before any write. Full Release Windows workflow passes on the recorded SHA.
- **Next executable action:** Commit and push the focused harness/path-isolation changes, then inspect exact Windows workflow results and amend this entry with the verified source SHA and any failures.
