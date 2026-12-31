# Request outcomes on Windows

The 20 highest priority paths reviewed, ordered by potential for an unintended action or a missing result. Paths are relative to src at 213653ce01e9ae6661c7509b6ed95c0386113685. Several paths converge on one repair. Some already had a recovery path and should stay quiet until it ends.

| Rank | File and line | Finding and disposition |
|---|---|---|
| 1 | DelayTurn.cs:182 | Stopping cleared the session and could release a queued action. Now only normal completion releases it. |
| 2 | DelayTurn.cs:181 | A five-second poll could abandon an approved request. Removed the poll. |
| 3 | WatchForTurn.cs:205 | Watch approval used the same detached poll. Bound it to the approving turn. |
| 4 | DelayTurn.cs:174 | Approval said okay even if scheduling failed. Now reports whether queued. |
| 5 | SeveralTurn.cs:129 | A split timeout could route a compound request as a single action. Now ends with an explanation. |
| 6 | SpeechCompletion.cs:96 | Cancelled decoder work cleared queued requests silently. Now reports a failed check unless stopped or a progress message already covers it. |
| 7 | WindowsDevices.cs:184 | Failed playback after a rewind could sound successful. Now reports refusal, missing capability or uncertainty without repeating input. |
| 8 | SeveralTurn.cs:208 | Lost listening dropped remaining spoken steps. Added a caption. |
| 9 | DelayTurn.cs:107 | A later mute change silently removed an automatic unmute. Reports the removal once. |
| 10 | DelayTurn.cs:87 | Stale approval buttons returned silently. Now explains expiration. |
| 11 | WatchForTurn.cs:159 | A busy reader or timeout looked like a negative observation. Track missed reads. |
| 12 | WatchForTurn.cs:160 | Provider exceptions vanished. Retain the same uncertainty through retries. |
| 13 | WatchForTurn.cs:139 | Expiry now reports uncertainty when a read failed and no event was confirmed. |
| 14 | Popup.cs:638 | Protected. Replace the empty-body return with a guard that calls Caption("What would you like me to do?") for a current, non-cancelled, nonblank addressed turn and then returns. |
| 15 | Popup.cs:1295 | Protected. For cancellation without explicit stop, replacement or a parts summary, record the cancellation reason at its source and show Caption("The request ended before I could confirm the result.") only for the current owner. |
| 16 | Popup.cs:1314 | Protected. Replace the two-sentence timeout text with “I couldn’t confirm the result in time.” Use it for the bar too. Never recommend repeating uncertain input. |
| 17 | WindowsTurn.cs:291 | Optional readings can fail silently during troubleshooting. Steps still arrive. Consider one missing-data note alongside the steps. |
| 18 | DelayTurn.cs:140 | Preparation failure falls through to an unavailable message. No second notification needed. |
| 19 | WatchForTurn.cs:188 | Failed action resolution already produces an unavailable message on the next line. |
| 20 | ScreenWatchTurn.cs:104 | A failed capture is retried. The third unread result already emits a warning. Avoid one alert per poll. |

## Remaining verification

Check native speech interruption, physical takeover, tray notifications, media sessions and approval buttons in a disposable Windows profile. Exercise delayed approval with a long speech tail and with stop, then verify no action is replayed. Verify a previously unreadable watch can still report a later confirmed result. This review covers request boundaries and cannot establish that every provider, device or UI failure is observable.

## Local evidence

Revision 67f0b0c12d4db5533aa6d794868910d157580abd, Linux with .NET SDK 10.0.100. Each command runs a local fixture.

- `dotnet run --project tests/speech-completion` passed 144 checks after a clean rebuild, including decoder cancellation and owner changes.
- `dotnet run --project tests/watch-for-turn` passed 121 checks, including repeated provider failure and one expiry notice.
- `dotnet run --project tests/due-action` passed 10 checks including the superseded unmute.

The speech fixture models the dispatcher and final busy check. It does not operate the tray or a real media player. No Windows runtime or PowerShell offline suite was available here.

## Windows follow-up

Revision b2f8fef82612991fd5ab8f9a77c1fa6a2e135519 passed [Windows Server 2025 CI](https://github.com/Drewlized/Godview/actions/runs/52924190840). The build, 160 speech checks, 125 watch checks, 10 due-action checks and 476 private-desktop offline checks passed. The speech fixture now uses the production handoff, including its busy guards. Approval tokens must match the active turn. Failed folder reads can recover without repeated notices.

Two additional simulated clock cases reproduced acceptance of a provider result after expiry on this revision. Recheck both clocks after a read and before processing the next watch. No physical input, live microphone or real media session was exercised.
