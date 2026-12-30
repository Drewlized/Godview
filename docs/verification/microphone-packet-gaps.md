# P0-02 • Microphone packet gaps

At ad34fb8525ac47cdbe58df0ddb086105f12c4851, Streaming.Listen starts a microphone timing record before opening the endpoint. MicHealth reports first-packet latency, maximum callback gap and the number of gaps at least 100 ms in the live microphone tooltip. A gap of 500 ms or longer fails the stream before the new block enters speech processing. The existing three-second no-packet watchdog remains in place.

Callback timing is not a hardware sample counter. A scheduling delay can trigger the conservative interruption rule even when the driver retained samples. This change does not estimate word error rate or prove device recovery.

`dotnet run --project tests/mic-health -c Release` passed nine synthetic cases, including the 499/500 ms boundary, empty packets, clipping and stall state. `pwsh -NoProfile -File tests/Offline.ps1` built the Windows Release application and passed 225 offline checks.

Next, use the [physical endpoint acceptance procedure](../../tests/p0-02/README.md) with a disposable account. Compare packet timing, missed words, false interruptions and reconnect behavior on the selected device under load. No physical microphone measurement was made here.
