# P0-04 · Speech corrections across queued turns

At 613849f0169bd2b5fe7fcbe565fbc6f50b0737a7, Popup.CheckSpeaker
restores the next SpeechDraft after handling an older final. Previously
it restored the decoder and cancellation source after DropDraft had
cleared the newer hypothesis. Popup.OnWords could then skip the
comparison that revokes a provisional decode after a correction.

EarlyDecode binds the LivePlanner.Key, task and cancellation source.
PreviewTranscript checks the draft identity. FinalizeWords takes its
draft before awaiting and releases the source without cancelling a
matching local intent forecast. Dropped drafts cancel before disposal.

Linux .NET 10, `dotnet run --project tests/speech-draft -c Release`
passed 26 assertions. Four combinations cover consumed and unconsumed
prior drafts with and without session reset. Fixtures check changed
numbers, negation and cancel keys, late completion, shared task identity
and linked forecast survival. Windows cross-build passed with zero
warnings and errors using
`dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true --no-restore`
after restore.

The fixture calls the ownership helpers directly. Windows Offline.ps1,
real microphone timing and dispatcher integration remain open. Next
delay one queued speaker check while a second turn changes from
“select two” to “select three”. Verify the earlier decode cannot
dispatch, measure correction latency and repeat with stop and reset.
