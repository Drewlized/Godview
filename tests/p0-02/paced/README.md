# Paced synthetic audio

From this folder run with .NET 10 and FFmpeg with Flite. No microphone, model or output device is used.

```sh
bash run.sh 1 1 8 > steady-and-faults.jsonl
bash run.sh 8 1 8 > accelerated.jsonl
bash run.sh 1 1 4 > reduced-capacity.jsonl
```

The arguments are replay speed, cycles per trial and packet capacity per generation. For sustained replay increase cycles. Each cycle pads a hash-checked 23,680-frame synthetic Pause to 1.6 s. The mono stream uses signed PCM16. The stereo stream repeats each source sample across three frames and both float32 channels solely to exercise native payload size. No quality claim follows from that expansion.

The 32 ms interval models the configured WaveInEvent callback cadence. The other intervals model candidate WASAPI delivery cadences. Both use the same real OwnedPacketRing with a dedicated consumer and drop-newest overflow. This isolates cadence and payload size. It does not emulate WinMM buffer return, actual hardware engine periods or native capture API costs. The consumer validates byte equality and strict packet order. Stale packets are counted even when payloads match and cannot establish eligible speech. No VAD, inference or application authorization is simulated in this timing loop.

Each schedule runs at both rates. Faults combine batches, deterministic jitter, a 100 ppm schedule offset, one 220 ms consumer stall, one discontinuity and one generation replacement. The cancellation trial rejects a staged packet midway and drains earlier publications. Cancelled packets count as dropped. A replacement can strand retired packets. Lost duration includes stranded and dropped packets, excluding stale but consumed packets. Producer waits use sleep and spin, so CPU includes deliberate pacing overhead. No period recommendation should be made from one run.

## Evidence

measurements.csv contains all 108 per-trial records in command order from Linux x64, .NET SDK 10.0.100. Times are milliseconds with nearest-rank percentiles. The first trial in each process includes cold costs. Admission ends immediately before publication or after a failed stage. Residence ends after payload verification. First-frame age starts at the nominal first sample. In-flight counts sample publications minus completed reads and can include a consumer processing a packet or stranded retired packets. Rejected attempts contribute zero to that distribution. Deadline misses are callbacks more than one replay period late. Memory fields are bytes. Producer allocation excludes fixtures and the consumer. CPU and working set are process-wide. No run was filtered.

drain.csv records three successive runs of python tests/p0-02/check.py. The injected player reads real NAudio PCM and confirms retirement at a simulated 10 ms device boundary. These values measure trigger to simulated drain, excluding speech onset, recognition, physical DAC and acoustic tail. The 48 token trials had p50/p95/max of 6.295/12.351/12.411 ms. The 48 selection switches had 6.351/13.497/21.096 ms. P99 equals the maximum at this count.

A first 10 ms append allocated 15,876,096 bytes at 22.05 kHz and 17,280,096 at 24 kHz. Keep the existing playback capacity until shorter streaming buffers can be tested for underruns, cancellation during backpressure and production synthesis burst sizes.

repeat.csv is a separate 36-trial sensitivity run using bash run.sh 1 2 8. Each steady and fault trial spans two cycles. Some trials overlapped local .NET compilation. Uncontrolled host scheduling and workload overlap prevent attribution of changes to duration alone. Across the 12 steady cases 138 of 11,400 attempted packets dropped, versus 16 of 5,700 in the original single-cycle run. A longer controlled soak and counterbalanced workload order remain necessary.
