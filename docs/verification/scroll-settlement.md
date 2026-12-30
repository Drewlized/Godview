# P0-11 • Scroll settlement timing

At 5bfaffdc32311ed939b2d61992ea77fb2f6d7870, Scroll.ApplyScroll measures elapsed monotonic time after dispatch. ScrollSettlement requires 120 ms of unchanged position, at least 660 ms for browser wheel movement, and rejects observations at or beyond 1140 ms. A new position restarts the stability period. The existing target, range, direction and cancellation checks remain in the dispatch and confirmation paths.

`dotnet run --project tests/scroll-settlement -c Release` passed nine synthetic timing cases. `pwsh -NoProfile -File tests/Offline.ps1` built the Windows Release application and passed 225 offline checks. A synchronous Windows provider call can still outlast the deadline. The deadline limits polling between calls and does not cancel native work.

Next, compare baseline and candidate on disposable Windows sessions with nested panes, horizontal and vertical scrolling, dynamic feeds, boundaries and cancellation. Record p50/p95/p99 and wrong-pane movement. No physical speed improvement is established by these tests.

The [Windows UI Automation property](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.scrollpattern.scrollpatterninformation.verticalscrollpercent?view=windowsdesktop-10.0) reports position as a percentage of the content area. A stable percentage alone cannot prove a stable viewport when content changes, so the existing range and target checks remain necessary.
