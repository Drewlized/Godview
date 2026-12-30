# Control identity and visible results

## P0-07 • a2bbc3a79ec0c2edb99765112f6b1271abf780ea

After a review delay, the same window can have a different inspection with a different item at the same index. Popup.Numbers now sends the reviewed Board.State to Desktop.Execute. Desktop.Choose and ResolveItem check inspection identity before looking up an ID. Popup.PointGuide asks Desktop.GuideStillValid to check the live label, kind, bounds, enabled state and visibility off the UI thread before drawing. It abandons a stale match instead of restoring an old inspection.

`dotnet run --project tests/guide-match` passed six prior ranking decisions and four InspectionGuard.RequireSame cases including distinct instances with equal metadata and a cleared inspection. These isolated tests do not exercise Windows, UI Automation or the overlay. The two-second guide wait bounds the caller, not a hung UI Automation provider. A control can still move after the last observation.

On Windows, force an inspection during approval with a different control at the same index. Verify no click is sent, then repeat without replacement and expect one click. Move or disable a matched control before the arrow appears and verify abstention.

## P0-01 • 3909de8c5e91ff14489c10e7d20bf1ebc0f8ea20

Both TogglePattern routes in Desktop.Execute use ControlTransition.Toggle. Read the current state again after validation, send one toggle, and poll for a different state. Allow 25 waits of 40 ms each, plus provider call time. A timeout reports uncertainty. There is no retry. This checks a transition, not a particular desired end state or the cause of the change. See [Microsoft's toggle pattern](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/implementing-the-ui-automation-toggle-control-pattern).

`dotnet run --project tests/control-transition` passed seven synthetic cases. Delayed and mixed states succeeded. A pre-dispatch change and cancellation sent no input. Cancellation after dispatch, a missing provider and an unchanged state each sent exactly one command. Provider exceptions propagate. Windows provider timing remains unmeasured.

Next, use a disposable Windows checkbox that ignores Toggle, then one with a delayed change. Exercise typed and live requests. Compare dispatch counts, visible state and turn logs, and check that a failed click stops the next step. Continue the [site and arrow trials](site-and-guide.md).

## Combined build

At 3909de8c5e91ff14489c10e7d20bf1ebc0f8ea20 the Linux cross-build passed with zero warnings and errors using .NET 10.0.405 and `dotnet build src/DrewOrbit.csproj --no-restore -c Release -p:EnableWindowsTargeting=true -p:RunAnalyzers=false` after restore. Analyzers were disabled for this combined build. Offline.ps1 and physical Windows acceptance remain pending.

## P0-01 follow-up

At e39a13ce8fcfc5515095cf9e01020b32e6a79a21, Desktop.Execute routes all four SelectionItemPattern paths through ControlTransition.Select. The [UI Automation selection operation](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.selectionitempattern.select) is followed by a read of IsSelected. An already selected item satisfies the observed state. No transition or application-level completion is inferred. The shared DispatchAndVerify loop repeats reads only.

`dotnet run --project tests/control-transition` passed the seven toggle regressions and five selection cases. Immediate and delayed confirmation passed, cancellation before dispatch sent no command, cancellation during a positive read prevented success, and an ignored selection stopped after one dispatch and 26 reads. Tests use synthetic providers. Slow synchronous UI Automation calls can extend elapsed time beyond the wait budget.

At 500e74566d622da5ccb9cf117d85fa7e37fc08db, Popup.Run and Understand pass their own trace ID to Operate, including nested page and toolbar actions. Code inspection found five callers, no remaining activeTrace field and fixed stage names for proposal, validation, before input, input return, execution return, destination check and both destination outcomes. A guide fallback also records its own stage. The callbacks report where the operation reached. Only a successful Arrived check emits destination verification.

Next, run overlapping typed and spoken requests on a disposable Windows profile. In “show task log”, check that cancellation and late callbacks stay with their initiating ID. Exercise a covered target, an ignored list selection and a link whose page never changes. Confirm the failure message and no subsequent action for each. Direct handlers outside Operate still need separate trace coverage.

The combined Linux cross-build at 500e74566d622da5ccb9cf117d85fa7e37fc08db passed with zero warnings and errors using the same command and analyzer setting above.

## Hosted Windows checks

[Run 52741796008](https://github.com/Drewlized/Godview/actions/runs/52741796008) at 231219eea4c4e8cbef47c68601972b4d5b6ac03f and [run 52742174769](https://github.com/Drewlized/Godview/actions/runs/52742174769) at 016a3d6c2b7d0cdda549bb724eb821bd3ce6ae1b each passed 162 original offline checks. [Run 52742268555](https://github.com/Drewlized/Godview/actions/runs/52742268555) at 8cee1a23a029aa368f3ce1b6bf545d0d201db115 passed 167 after adding five checks in Verify.cs. All three runs passed the Windows job and candidate and baseline startup/restart jobs.

The added cases run the application scorer against tied labels and learned aliases, check inspection identity and exercise one-shot selection and three-state toggling with simulated callbacks. They do not exercise live clicks. Reproduce with `pwsh -NoProfile -File tests/Offline.ps1` in the Windows workflow environment.

## P0-07 • 57bb30f0509b158b9b0f1533bc18c2fd9e652d78

Desktop.Execute captures the image's control-view hyperlink before focus or pointer feedback. ValidateClick rechecks the inspection, nearby reference and live control after the input callback on fallback routes. ImageLinkGuard.RequireCurrent rejects changes to the parent identity, usability, center containment, full name or exposed ValuePattern value. A bound link must also match. See [UI Automation IsEnabled](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.automationelement.automationelementinformation.isenabled).

Linux, .NET 10.0.405, Windows x64 Release cross-build passed with zero warnings and errors. The control-transition fixture passed 7 toggle, 6 selection (including provider loss after dispatch) and 6 image-link cases. Guide-match passed 6 ranking and 4 inspection checks. The fixtures exercise predicates and callbacks without a live UIA provider.

Next on Windows, replace a link around an unchanged image during pointer feedback. Repeat with a disabled parent, moved bounds, a changed URL and an unchanged control. Count actual invocations and destinations. Expect zero for changed targets and one for the stable case. A provider can omit or cache its URL, change before Execute begins or change after the last read. No physical result or score change claimed.

## Recent activity

At 26d5fe0f4ca67f33d6df077ac165dff2a11387ad, RecentActivity uses ActivitySummary.Describe to explain site timeouts and distinguish input return from verified arrival. `dotnet run --project tests/site-launch` passed the existing host and trace fixtures plus five distinct timeout descriptions, verified versus unconfirmed clicks, an unexpected event with a private URL and a legacy request stage. Check wrapping and event order in the actual Windows panel with a failed destination.

## P0-07 • 8ce4a41fe3c386366ae2b3cd77339ca01e2455cd

Windows x64 Release cross-build on Linux passed with zero warnings and errors. Desktop.Execute.RecheckPoint checks announced focus, coverage and hit after callbacks. InspectionGuard.RequirePointer passed stationary, unavailable and two movement cases. All 14 guide/inspection and 19 control cases passed.

On Windows move the cursor, cover the point and change the bound URL during validation. Count dispatches against an unchanged control.

## P1-02 • dacf343176e3b38dbee635e6c026830b20798691

Windows x64 Release cross-build on Linux passed with zero warnings and errors. GuideLayout.Frame and Plate adapt the guide to the monitor. Popup.FindOnDisplays hides old guides before OCR. Passed 36 layout positions, taskbar, missing display and undersized area plus 14 guide/inspection cases.

120 by 160 minimum is a layout choice. On mixed-DPI Windows displays check actual pixels, taskbar visibility, long labels, click-through and stale labels during repeated OCR.
