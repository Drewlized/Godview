# P0-04 · Delayed checks and turn reset

At f640c50721fe483279246d9a5bc3a075527c0e0e, OnWords clears the
finished phrase when queueing its speaker check. CheckSpeaker restores
newer words with their draft through SpeechPartial.Restore. A rejected
older speaker no longer replaces the newer partial with a listening hint.
ResetTurns discards provisional speech, pointer context and forecasts.

At 06075673e19b3f041e5c6da31a62de0d93da234c, CheckWake, CheckReview and
RecoverMissed call StillOwned after awaiting their decoder. This rejects
results after a turn reset even if the phrase number and consent object
are unchanged. Existing exact-word, review expiry and owner checks remain.

On Linux with .NET 10 after restore, the following checks passed.

- `dotnet run --project tests/speech-draft -c Release --no-restore`
  passed 30 helper assertions, including later words with and without reset.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`
  passed at both implementation revisions with zero warnings and errors.
- A temporary .NET 10 console harness compiled the three callback methods
  extracted from source with CallbackFence.cs and stubbed UI, matching
  and dispatch methods. Each route produced one effect on current completion
  and zero after epoch change, stream replacement or cancellation (12/12).
  This isolated experiment did not exercise recognition or WPF.

The Windows Verify.cs cases gate CheckSpeaker and the three decoders with
TaskCompletionSource. Run `pwsh -NoProfile -File tests/Offline.ps1` on
Windows next. Confirm corrected numbers, negation, stop, reset and renewed
approval. Measure microphone overlap and interruption delay separately.
