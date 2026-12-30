# P0-04 · Follow-up capacity and corrections

At 39878ea329126c377385882f7ff9de5cd27eda19, Popup.QueueSpeech records
repeat suppression only after accepting a follow-up. A rejected fourth
request leaves the previous accepted transcript and time intact.
ExpireQueuedSpeech checks the oldest request before admission and
dispatch. After 15,000 ms the sequence is discarded together because
later steps may depend on the first. An arriving continuation is
declined with a repeat prompt. ClearQueuedSpeech releases suppression
for discarded work. The audio replay guard remains in place.

At f8c0fafeb93d5639d5345f663b8ffd4296e4210e, Popup.SubmitSpeech handles
explicit correction prefixes before capacity checks. A standalone
“scratch that” retires the active turn and queued requests without
dispatching the phrase. A replacement retains its negation and numbers.
This cannot reverse a desktop action already performed.

Run `dotnet run --project tests/speech-completion -c Release --no-restore`
after restore. On Linux .NET 10 the first revision passed 52 assertions
and the expanded suite passed 66. The harness compiles production queue
and submission methods with simulated time, UI, owner state and dispatch.
Cases cover FIFO order, pointer retention, a full queue, immediate retry,
expiry, standalone corrections, replacement text and literal dictation.

Both Windows cross-builds passed with zero warnings or errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`.
Next run `pwsh -NoProfile -File tests/Offline.ps1` on Windows to exercise
the new HandleWords checks, then replay actual microphone corrections
during a slow desktop task. No model or physical latency claims.
