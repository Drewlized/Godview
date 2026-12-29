# P0-07 physical-display verification
Run only in a dedicated, disposable **interactive Windows test session/VM**, not your everyday desktop. Use two or more active extended displays (not mirrored), ideally one to the left/above primary and a different scale factor on each. Windows 11 x64, .NET 10 SDK, PowerShell 7, Chrome and English Windows OCR language are required. Disconnect or close real accounts/windows; do not move the cursor or operate the test session while automation runs. No Godview installation or model assets are needed.

From a fresh, separate checkout of the P0-07 branch, open an elevated PowerShell 7 **in that disposable session**. This elevation is for the test launcher only; Chrome is launched under a newly created password-randomized standard local user. The script refuses if a Chrome or Godview process is already present in that same session. It removes the temporary account in a finally block, launches unique Chrome profiles, and removes the exact temporary Windows user profile when unloaded (otherwise logs deferred cleanup). It never terminates a pre-existing Chrome process. Logs/build copies stay locally under artifacts/browser-target-*.

```powershell
git clone --branch browser/p0-07-codex-targeting https://github.com/Drewlized/Godview.git Godview-p007-test
cd Godview-p007-test
pwsh -NoProfile -File tests/BrowserTargeting.ps1 -DisposableSession
```

Optional: add `-Benchmark` for the stable-only paired Windows latency comparison (12 samples per variant per display, reverse block order); baseline is a detached test copy of the pre-final-visual-guard files, not a production installation. The normal matrix always runs the current candidate. The default command refuses fewer than two displays; only hosted CI uses -AllowSingleDisplay.

Record `Test head`, display count, display bounds/work areas, DPI, each case and SUMMARY from matrix.txt. Required results per display: six correct activations, zero wrong/unverified, all negative cases correctly abstain (16 on one screen; 17 with the additional cross-monitor case). The harness checks the entire fixture window is contained in the selected display work area at startup and after successful activation and moves only its own fixture window at the checkpoint, expecting zero clicks. The test uses local synthetic HTML and OCR, not a live site, and does not verify physical mouse independence during active use, real microphone, or model output. If Chrome fails to start, the fixture retries once before any action, with a new unique profile. No action is retried. If a display cannot fit the layout, report a failure and its geometry; do not count it as passed. No claim of multi-monitor coverage without a run reporting at least two actual displays.

For broader human testing in the same disposable session: arrange one display left/above primary, repeat with mixed DPI; run the matrix after switching primary and after disconnect/reconnect (between runs only). Observe the cursor stays available; do not perform destructive actions or operate real accounts. Share only summary lines and synthetic case names with coordinator, not screenshots, passwords or logs containing personal information.
