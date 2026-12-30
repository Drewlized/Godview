# P0-07 · Queued pointer references

At 9f8d43765afb5b27afc148e773175fcd1f636579, Desktop.PointNow records
the normalized window title and [process ID](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowthreadprocessid).
Pointing.CheckClick compares the current observation to the original,
including the window handle, bounds and cursor containment. The six-pixel
per-axis tolerance and age under eight seconds still apply. VisualMemory.PointFrame
and Desktop.MarkReference now require matching process and title too.

At 3636b7084761dc00191a024f7418cdfba5cfde31, Desktop.RequiresQueuePoint
recognizes explicit pointer actions, page targets, pointed copy and explicit
pointed video requests. Popup.ContinueSpeech rejects missing or stale
observations before Run can acquire another pointer. It clears remaining
dependent steps and asks the user to point again. Contextual continuations
such as “play it” stay on their existing routes.

Run `dotnet run --project tests/speech-completion -c Release --no-restore`
after restore. Linux .NET 10 passed 72 assertions after the identity
change and 79 after queue integration. The queue harness uses the real
point comparison and completion loop with a stub intent classifier,
cursor provider and dispatch. A stable reference dispatched once.
Missing original, unavailable current point, changed title, expiry,
cursor drift and changed process each dispatched zero times.

A matching title and position cannot detect a changed control within
the same window. A changing title can cause a conservative refusal.
Next run Windows Offline.ps1 including the new classification and frame
cases, then replay tab switches and same-title content changes while
a pointed click is queued. Measure false refusals and wrong hits.

Both Windows cross-builds passed with zero warnings and errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`.
