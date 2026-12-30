# P0-10 · Switch to a tab, then use a control

At 86701c700b8c94465dadddbd38da4211b7d3793f, Operator.TabStep reads typed controls from the current inspection.
Before this revision it parsed the text written for the planner. Each line
there ends in a row and host suffix, so no tab name ever matched. The first
step fell through to the model and the second always reported a lost tab. A
tab named "Journal [selected]" also looked the same as a selected Journal.

Selection now comes from UI Automation. A click from TabStep carries the view
it was read from, and Desktop.Execute refuses it for any other view.

On Windows x64 with .NET SDK 10.0.405:

- `pwsh -NoProfile -File tests/TabStep.ps1` passed 16 checks using a WPF tab
  window on a private desktop. They cover selected, unselected, reordered,
  renamed, duplicate and lookalike tabs, and a stale control ID. On the
  2d97ca7 sources 12 of these behaviors failed.
- `pwsh -NoProfile -File tests/Offline.ps1` passed 283 checks.

Chrome was not used. Real tab names, tabs inside web pages and the full
switch and click journey still need a disposable browser. No tab click was
dispatched. WinForms tabs did not appear in inspection in a trial fixture.
Planner clicks are not bound to a view.

## Slow activation

Operator.Next inspected once, 240 ms after the click. A tab that took longer
to become active stopped the task. It now reads again for up to two seconds.
Each read replaces the view and its control IDs. TabStep.ps1 passes 21 checks,
including a 700 ms activation, a tab renamed during the wait, a tab that never
activates and a stop during the wait. The slow, renamed and stop cases failed
before the change. Real page load times in Chrome were not measured.
