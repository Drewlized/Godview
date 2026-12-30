# Display identity and local text search

[OCR capacity follow-up](https://github.com/Drewlized/Godview/actions/runs/52745309150/job/163248475564) at 29c3261343674a464292d547dd8bf38ec790ef17 passed 225 Windows offline checks including a stable corner match, a vanished label, the stalled-provider deadline and retry.

## P0-06 • c25bc37f8992771ba57333f5ade4182c102b139b

Desktop.SamplePanels, Latest and FullView now bind cached frames to the complete numbered monitor layout. A change during sampling clears buffered frames. CanReusePanels accepts a matching layout at 374 ms and rejects 375 ms, negative ages and changed device, number, primary flag, position or dimensions. The eight layout assertions passed among 37 capture checks. [Windows validation](https://github.com/Drewlized/Godview/actions/runs/52745982972/job/163250712396) passed 225 offline checks.

A device swap invisible to Windows display metadata cannot be detected. Reconnect, rotate and renumber real displays during continuous capture.

## P0-09 • 432c9a9f9ce97ebad4d04c4f075abef3bc88cc60

ScreenLookup.Parse separates the label from the requested display. Popup.Run prioritizes explicit local text searches over browser submission. Desktop.PageQuery rejects display lookups. Desktop.SearchLayout narrows LocateScreen before any pixel capture. 50 live-capture checks passed, including 13 parser cases. [Hosted Windows offline](https://github.com/Drewlized/Godview/actions/runs/52746608252/job/163252796294) passed 230 checks, including an injected capture that throws if the unrequested display is touched.

The route covers explicit English display suffixes. Test typed and spoken requests with Chrome focused, a disposable site logging submissions and an unavailable monitor. Require zero website submissions for local requests. Check explicit site searches and Wikipedia separately.

## P0-09 • 5d8de7f5705dd49d54c405dae7ee32cf16ff2497

Actions.CommandText keeps “on my desktop” when it scopes a local lookup. A before/after probe showed that “find invoice on my desktop” and “please look for print queue on my desktop, thanks!” previously produced page queries. Both now preserve local scope. Launch and dictation controls retained their expected text.

The Linux probe extracted CommandText and PageQuery with a passthrough RequestForm. The full Windows checks are in [the push workflow](https://github.com/Drewlized/Godview/actions/runs/52746912605). Verify end-to-end recognition and dispatch independently.

The Linux cross-builds target Windows x64. The capture tests exercise layout and routing decisions without reconfiguring a physical monitor. [WinForms display enumeration](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.screen.allscreens) supplies the current logical display list.
