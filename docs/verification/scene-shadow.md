# Silent trial of a live screen index

Base: `3b6ded4` with the lighter patches for current main, privacy patch 3 and the
private window check, 2026-12-30. Built on Linux with .NET SDK 10.0.116. **It has not
run on Windows yet.** The trial is off by default.

The index keeps the names and places of controls and text on every display. A
change removes what it touched until that area is read again. The trial looks up
what Godview is about to click, before Godview inspects the window, and records
whether both agree. It never acts, and nothing reads its answer.

## Turn it on

```powershell
[Environment]::SetEnvironmentVariable('ORBIT_SCENE_SHADOW','1','User')
```

Restart Godview and start live voice. Set the value to `$null` to turn it off.

## When it looks

Without the trial, live voice copies the displays only for a request that needs
them. With it, a sound at the microphone starts a round: a copy of every display
six times a second (five in Gaming, eight in Maximum) until four seconds after
the last sound. Between rounds nothing is copied or read, and no loop or
repeating timer runs. A single timer drops the pictures and the index two
minutes after the last round. Standby and stopping voice drop them at once.

A round that starts after a silence compares the displays with what it saw last
and reads only what changed. A room with constant sound keeps one round going.

## What is kept

Screen text and pixels stay in memory and are cleared when live voice stops. The
log holds fixed words, counts and times. It has no labels, titles, requests, app
names or positions. It stops growing at 1 MB.

Every picture comes from `Desktop.SamplePanels`, which paints protected windows
black before it publishes a set. The index reads only published sets, so it never
holds the pixels of a terminal, a password manager or a system prompt. If the
open windows can't be checked, that set is dropped.

A private browser window stays out too. Before and after each copy the open
windows are listed. A browser window is black in the index's own copy until
`Desktop.PrivateCheck` has proven it normal, and its controls are not read. An
unclear answer keeps it out and is asked again after 2 seconds, then ever less
often. The answers are window numbers only, and are dropped with the pictures.
The shared pictures, which a question about all displays also uses, are not
changed by this.

The log is `%LOCALAPPDATA%\Drew Orbit\scene-shadow.log`. To count the results:

```powershell
Select-String 'today=(\w+)' "$env:LOCALAPPDATA\Drew Orbit\scene-shadow.log" |
  ForEach-Object { ($_.Line -split ' ')[2,3] -join ' ' } | Group-Object | Sort-Object Count -Descending
```

| Verdict | Meaning |
|---|---|
| Agree | One match, in the same place |
| Elsewhere | One match, in a different place. Look into every one |
| OnlyIndex | One match, where Godview asked a question |
| Unsure | The index saw several matches |
| Unread | Part of the window had changed and was not read yet |
| NotFound | The index had no match |
| BothAsk | Neither had one answer |

`Elsewhere` with `today=Planner` can be a correct first step towards the goal,
such as opening a menu. With `Named` or `Point` one of the two is wrong.
`motion=True` means a video or caret in that window was not read. Check whether
those answers are as reliable as the rest.

## Pass condition

At least 300 lookups on disposable tasks with `Agree` or `Elsewhere`, and no
`Elsewhere` that turns out to be the index's mistake. Also compare Godview's
processor use during speech with the trial on and off.

## Checked

- `dotnet run --project tests/scene-index -c Release`: 85 checks passed.
- The Release application compiles with no warnings.
- An unchanged 2560x1600 frame took about 2 ms to compare on a cloud processor.

## Not proven

- The private window check on Windows. Run `tests/PrivateWindow.ps1` before the
  first trial. If a browser gives no clear sign, all its windows stay out and
  its lookups are missing from the log.
- Everything that needs Windows: frames, control reads, text reads, the log in
  use, and `tests/Offline.ps1`.
- The display lock is held while each changed frame is compared and copied. The
  time on a real PC is unknown. `frameP95Ms` in the log records it.
- A page can report old controls for a moment after its pixels change. The trial
  waits 300 ms, which may be too short.
- Only the window in use has its controls read. Other windows have text only.
- A video counts as motion after five seconds of looking, added up over rounds.
  Until then the area around it answers `Unread`.
- A request made soon after voice starts can also answer `Unread`, because the
  first round has every display to read.
