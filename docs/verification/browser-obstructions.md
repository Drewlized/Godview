# P0-07 and P0-20 · Controls behind pop-ups

Windows 11 build 26300.10253, .NET SDK 10.0.405, win-x64, 2026-12-30.
Application revision `ca6cf19e72e1d77780463aa9680f7064b3501600`.

## What went wrong

On `7cf8c07f084bff4c456ccc24f24d411880e61544`, a second WinForms
button covered Forecast without changing its bounds or enabled state.
UI Automation still reported IsOffscreen=false. Desktop.Receives returned
false, yet DirectClick selected Forecast as ID 2. This was a bad proposal.
The normal independent dispatch path already had a later hit test.
The arrow path could still mark a covered control.

[Microsoft's IsOffscreen guidance](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.automationelement.automationelementinformation.isoffscreen)
explains the limitation. The [physical coordinate guidance](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-and-screen-scaling)
retrieved via Context7 describes the shared coordinate space for
TryGetClickablePoint, BoundingRectangle and FromPoint.
The [dialog pattern](https://www.w3.org/WAI/ARIA/apg/patterns/dialog-modal/)
explains why underlying page controls can be unavailable.
See [GODVIEW's interaction guide](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/engineering/goal-map/interaction.md)
and [target verification figure](https://github.com/Drewlized/GODVIEW-Knowledge/blob/main/archive/expanded-2026-12-29/figures/01-18.md).

## Implementation

- Desktop.InspectCore checks the UIA dialog role on document descendants
  and the general control walk. NoteDialog tests the center of at most
  four dialog candidates against window ownership and hit ancestry.
  DescribeView warns the planner when a dialog is exposed.
- Desktop.DirectClick and ConfirmDirectClick check the named target's
  physical action point. Operator.Next can return a specific stop before
  OCR or model fallback. A missing label with dialog evidence prompts
  for a choice. No page-supplied instructions or covering label are echoed
  by these responses. Exposed controls remain eligible for existing review.
- Desktop.GuideStillValid checks the actual arrow center. Desktop.Execute
  also checks activation without a pointer announcement. A covered target
  cannot redirect the proposed action to the covering element.

## Checks and remaining work

| Command | Observed result |
|---|---|
| `dotnet build src/DrewOrbit.csproj -c Release` | Succeeded, zero warnings or errors |
| `pwsh -NoProfile -File tests/Obstruction.ps1` | 13 checks passed across two private, cross-process WinForms and WPF windows |
| `pwsh -NoProfile -File tests/Offline.ps1` | 258 checks passed |

The obstruction fixture compiled the current application with a test entry
point. It verified one click on the exposed Radar button, zero Forecast or
Allow clicks, rejection of a late cover with both pointer modes, one
unobstructed and one withheld guide, an explicit Operator.Next stop,
fresh resolution after removal, and a WPF dialog containing an accessible
Details button. It used fixed input, no model and no personal desktop.

The CardDrift Release test entry point compiled with zero warnings or errors.
The hosted [standard Chrome job](https://github.com/Drewlized/Godview/actions/runs/52756393817) passed at
2d97ca7c219de640b669972f1c1b82f1621ccc6c. Its list includes the obstruction case, which requires an
acknowledged DOM overlay, no click, a blocked Forecast proposal and an
exposed Radar control. The separate layout job failed in that run. Test other browsers, nonsemantic canvas ads,
mixed display scaling and external notifications separately. The guide arrow
still tests its center only. UIA providers can omit dialog roles or return
stale hit information. No automatic ad dismissal or consent action was added.

## Partial covers and missing pictures

Follow-up on `2d97ca7c219de640b669972f1c1b82f1621ccc6c`, same machine and SDK.

Partial covers were expected to cause needless refusals. They did not.
`ActionPoint` prefers the UIA clickable point, which was an exposed point
in each case below. No production change was made for them.

| Cover over Forecast | Result | Clicks received |
|---|---|---|
| Small WinForms label over the center | Accepted | Forecast 1, label 0 |
| Small topmost window from another process | Accepted | Forecast 1, notice 0 |
| That window grown over the whole button after planning | Refused in both pointer modes | None added |
| Small WPF label over the center | Accepted | Forecast 1, label 0 |

A failed capture was a real defect. `Operator.Next` discarded the reason,
so the planner received a control list with no sign that the picture was
missing. A coordinate reply then stopped with only "No image is available
to review the click." The planner view and that stop now carry the reason
from `Operator.Capture`. Capture, privacy and click checks are unchanged.

`tests/Obstruction.ps1` now passes 30 checks. The planner cases use an
in-memory HTTP stub and no model. PrintWindow returns no usable frame on a
private desktop, so a successful picture, a covered hardware-composited
window and a real model's use of the reason remain unverified.
