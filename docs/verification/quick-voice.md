# Faster speech correction and safer target changes

The parser now reuses fixed grammar, normalizes each clause once and avoids overlapping matches for repeated polite phrases. It checks whether the replacement refers to the rejected target, even when one name is quoted or two different ordinal forms refer to the same tab. It also distinguishes reported commands from direct requests.

## Release measurements

The baseline used the four source files from `897aa1ddf23824283aa574d1d34ce26b032958a8` in an isolated directory with the same test projects as the changed working tree. Both runs used Windows and .NET SDK 10.0.405 with `DOTNET_PROCESSOR_COUNT=3`. The timing loop measured `SpokenRepair.Resolve` on four fixed final transcripts after 64 warm-up calls.

| Measure | Base | Changed |
| --- | ---: | ---: |
| Median over 512 calls | 1,915.60 µs | 26.90 µs |
| p95 over 512 calls | 3,866.20 µs | 32.70 µs |
| Mean managed bytes allocated on the calling thread per turn | 1,532,817 | 1,102 |
| One “can you please” prefix | 1.310 ms | 0.080 ms |
| Ten repeated prefixes | 17.970 ms | 0.135 ms |
| Eighteen repeated prefixes | 2,143.257 ms | 0.205 ms |
| Spoken repair checks passed | 3,737 / 3,757 | 3,757 / 3,757 |

Each prefix case ran once. The baseline exceeded the 500 ms limit. The changed version passed that check and the 60,000-byte allocation limit. The expanded checks cover repeated quoted names, differing names such as “C++” and “C#”, literal dictation, searches, reported speech and explicit corrections.

## Reproduce

Run from the repository root. For the baseline, copy the same two test projects into a separate tree with `src/SpokenRepair.cs`, `src/SpokenDictation.cs`, `src/PlainSpeech.cs` and `src/StopRequest.cs` from the base revision. Run the first two projects in that tree too.

```powershell
$env:DOTNET_PROCESSOR_COUNT='3'
dotnet run -c Release --project tests/repair-speed
dotnet run -c Release --project tests/spoken-repair
dotnet run -c Release --project tests/plain-speech
dotnet run -c Release --project tests/stop-phrases
dotnet run -c Release --project tests/speech-completion
dotnet run -c Release --project tests/windows-intent
```

The remaining four projects passed 391, 62, 128 and 272 checks respectively, for 4,610 passing checks overall excluding the benchmark. These are text fixtures and simulated completion checks. Actual microphone accuracy, live intent routing, model time, input dispatch, UI feedback and end-to-end latency remain unmeasured here. Ambiguous replacements can lead to a clarification even when two similarly named targets are distinct.
