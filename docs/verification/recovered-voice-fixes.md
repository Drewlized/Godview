# Fixes recovered from pull request 30, and numbered controls

Six behaviours from pull request 30 were rebuilt on the current code. The commits credit their source.
Numbered controls (T-157) were fixed at the same time.

| Behaviour | Before | After |
|---|---|---|
| Speech startup | One failed load stayed failed until restart | The next request loads again. Overlapping callers share one load |
| Mute and volume | Talking about mute could mute the PC. "Mute this conversation" muted everything | The request must ask for system sound. An unclear one gets a question. Each change is read back once |
| Reading selected text | No deadline | 5 s deadline, Stop ends the wait, one read at a time |
| Mute check | Clips over 2.0 s were not checked | Clips up to 2.5 s are checked |
| Spoken clip length | "Three minute fifteen second" became a title | It matches 3:15. An unclear length gets a question |
| Long replies | Unpunctuated and CJK text waited for the end. One long exchange was dropped from context | Speech starts at an early break. Both ends of the exchange are kept |
| Numbered controls | A stalled app kept a worker for 30 s and a second one started | One read at a time, about 5 s, and a late read is discarded |

## Checks

- `pwsh -NoProfile -File tests/Offline.ps1`: 394 passed
- `tests/p0-02/check.py`: 199 passed
- `dotnet run -c Release --project tests/selection/Checks.csproj`: deadline 153 ms against a 150 ms test budget
- `pwsh -NoProfile -File tests/StalledControls.ps1`: 9 passed with a real stalled window on a private desktop
- Release build: 0 warnings, 0 errors

## Limits

Speech loading, volume and mute used stubs. No microphone, speaker, real speech pack or live video page
was used. How the new sentence breaks sound was not judged. While one app is hung, "show numbers" is
refused for other apps until that read ends.
