# Live screen (off unless ORBIT_LIVE_SCREEN=1)

GODVIEW watches the window in front all the time while the microphone is on, and reads its words when the window stands still again. A request that needs words from the picture then finds them ready.

- **Watching** (`ScreenFeed`): Windows' Desktop Duplication tells which places changed. The picture is given back unread, so no picture leaves the graphics card for watching. A still display wakes the thread twice a second. When something moves elsewhere on the display, or the mouse moves, it is at most nine times a second.
- **When to read** (`Stillness`): 150 ms after the last change. A video or a blinking cursor is recognised after 4 seconds and doesn't keep the rest unread.
- **Reading ahead** (`DetailReader.Ahead`): the same picture and the same parts as a request. The words are kept under a SHA-256 of the exact pixels. One different pixel means that the part is read again, so a request gets the answer that it would get without this, only sooner.
- **Rest**: three times as long as the reading took. One of the two reading lanes stays free for requests.
- **Never read ahead**: private browser windows, windows with a password box or a box named like one, windows that give no clear answer, protected apps and password managers, while a job is taught and the person said "look away", on battery, the Gaming profile, full-screen programs, games, presentations, remote desktop, a locked PC, a graphics card that had trouble.
- **Asked twice**: private window and password box, before and after the picture. If the second answer isn't a clear no, the picture is thrown away unread.
- **Kept**: words of at most 32 parts, in memory. Forgotten when the microphone rests or stops and when any of the full-screen rules above apply.

It presses nothing and gives nobody a target.

## Checked
`dotnet run --project tests/live-screen` (Linux, stand-in reader): 71 checks. 400 random pages give the same answer with and without reading ahead.

## Measured on a PC (three displays, GODVIEW closed, 2026-12-31)
All three displays give the live view. A change was known 4.7 ms after painting (longest 7.9, none of 40 missed). Reading a page took 232 to 1,057 ms when asked and 7 to 22 ms when read ahead, with the same answers. Watching a still window cost 3.1% of one processor with 30 looks a second. The number of looks is lower now, and the cost hasn't been measured again.

## What the trial on the PC has to check
Each reading writes one line with numbers only, "live screen read … parts", to `voice-steps.log`.
1. Flicker: GODVIEW's bar, orb and answers stay still while you read, type and scroll in Chrome, in a dark program and in one with a video.
2. Cost: microphone on, nothing said, 2 minutes on a still window and 2 minutes with something moving on the same display. Under 1% of one processor is the aim.
3. Speed: "click" plus a word that only the picture shows, five times with the switch and five times without.
4. Right place: scroll or change the page, ask at once, and the press still lands on the word where it is now.
5. Private: a private window, a sign-in page and a password manager in front. No new line "live screen read".
6. "Look away" while teaching: no new line until "keep watching".
7. A full-screen game or video, then back: it lets go of the display, frames don't drop, and it reads again afterwards.
8. Display unplugged, sleep, lock and a permission question of Windows: it comes back by itself, without a graphics driver error.
9. Microphone off and on quickly, ten times: it still reads, and only one thread "Live screen" is there.
10. An hour of ordinary work: memory stays level, and other programs, such as Chrome and Excel, don't get slower.

## Known limits
A window with a playing video gains less: the parts that contain the video are never the same twice. A password that a page shows as ordinary text, without a box or a name for it, isn't recognised. Its words then stay in memory like any other. The process names of the password managers are not checked on a PC.
