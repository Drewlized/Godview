# P0-03 • Wide echo-delay search

At 65f7bdf0ebec85952f9a67d03d7113310169e7be, MicrophoneFilter uses WideCorrelation to evaluate adjacent reference offsets in SIMD lanes for wide searches. The selected offset is checked with the original dot product. Close scores, threshold-adjacent results, unsupported hardware and short or unusually long blocks use the original exact scan. Local refinement remains unchanged.

`dotnet run --project tests/echo-correlation -c Release` passed 18 synthetic cases, including repeated candidates, unrelated audio and short searches. On this Windows machine, the isolated 512-sample benchmark measured 0.33 ms for the wide search and 0.51 ms for the exact scan over 12 iterations. The Windows Release build and `pwsh -NoProfile -File tests/Offline.ps1` passed 227 offline checks.

This measures one synthetic search, with eight SIMD lanes. It does not establish end-to-end CPU use, echo suppression quality or speech recognition accuracy. Compare matched playback, near speech, double talk, music and silence on physical endpoints. Record false actions, missed requests and CPU under load before closing P0-03.

The [.NET SIMD documentation](https://learn.microsoft.com/en-us/dotnet/standard/simd) describes variable-width `Vector<T>` and hardware acceleration.
