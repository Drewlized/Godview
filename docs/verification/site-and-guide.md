# Site verification and guide decisions

## P0-01 • e42055568f4d4019446222e45254fd1031bbf291

Typed named-site dispatch in Popup and live Understand pass the turn logger to Desktop.PositionLaunch. SiteLaunch tracks the furthest observed stage. The bounded Flow queue receives fixed stage names without page addresses or labels. Desktop.LaunchHost retains its HTTPS, host, port and path rules. Foreground verification rechecks focus after settling. A distinct new background frame remains eligible.

`dotnet run --project tests/site-launch` passed. The fixture exercised five timeout messages, unreadable addresses, HTTP, lookalike hosts, credentials, ports, path boundaries and 32 repeated matches. The exact trace contained four transitions plus five explicitly requested timeout reports.

A matching host can already be open. This does not prove a new navigation, successful login or page readiness. On Windows, run “open Facebook” typed and live with a fresh profile, an existing tab, a competing foreground window and a blocked launch. Compare the turn IDs and destination with the actual browser. Repeat with a failed visible click and trace the first missing step.

## P0-07 • 24200011bbca1e7ee8e81259c6fdffcae7250380

Popup.PointGuide delegates history lookup to Desktop.MatchGuide only when no positive candidate exists. A tie keeps the numbered fallback. UniqueLabel requires exactly one visible occurrence of the suggested label.

`dotnet run --project tests/guide-match` passed six decisions with a substitute scorer. Cases cover a tie, a unique result, a saved alias, a missing alias, duplicate saved targets and disabled history. The fixture isolates the decision from UI Automation, OCR and the real LabelScore.

Next, use a disposable Windows profile with a learned alias and two equally ranked controls. Verify numbered choices appear without an arrow, then repeat after removing one control. Record correct hits, wrong hits and abstentions across the remaining backlog cases.

## Scope

Linux with .NET SDK 10.0.405. Windows desktop, microphone, Offline.ps1 and physical latency checks remain pending. Neither fixture contributes a measured Skydive score. The separate knowledge repository returned 404, so these entries await transfer to its individual ledger.

The combined Windows Release cross-build passed with zero warnings and errors using `dotnet restore src/DrewOrbit.csproj -p:EnableWindowsTargeting=true` and `dotnet build src/DrewOrbit.csproj --no-restore -c Release -p:EnableWindowsTargeting=true -p:RunAnalyzers=false`. Analyzers were disabled for this combined build.
