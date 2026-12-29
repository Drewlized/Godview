# P0-02 microphone and English checks

Run from the repository root. No microphone, signed-in desktop, or saved profile is required.

## Fast regressions

Run `python tests/p0-02/check.py` with Python 3.10+ and the .NET 10 SDK. This extracts the current production methods and compiles them with synthetic endpoint enumeration, a capture spy and a scripted Whisper reader. It tests the retry decision and cancellation independently of model output. The stereo converter and microphone counters run directly. A missing extraction boundary or any failed check makes the process fail.

## Optional local speech benchmark

Use FFmpeg with the Flite filter and both rms and slt voices, a little-endian host, Python 3.10+, .NET 10 and the same Whisper.net packages as the app. NuGet access may be required on first build. Supply an existing local ggml-tiny.en.bin from ggerganov/whisper.cpp. The script checks the model SHA-256 before use.

~~~sh
python tests/p0-02/english.py /path/to/ggml-tiny.en.bin
~~~

The benchmark compiles the Whisper methods from src/Voice.cs and generates 18 commands with each voice at 16 kHz, with and without deterministic uniform noise. It includes digital silence. Temporary samples and the model copy are removed at normal exit. No model or audio is uploaded. Run baseline and candidate sequentially on the same machine with the same package versions. For the baseline, use this same harness with the earlier Voice.cs in a separate checkout.

Scoring lowercases and extracts alphanumeric tokens. Word error rate is total word edits divided by reference words. Repeated insertions count individually. Exact matches require identical word sequences. Timings include the first model load. Record cold-start separately for performance decisions. Inspect the output for stop, cancel, negation, counts and substitutions even when aggregate error improves. This measures selected-model transcripts only. It does not exercise Parakeet, live turn assembly, action routing or real microphones.

## Short English control suite

Use `python tests/p0-02/english.py /path/to/ggml-tiny.en.bin --controls` with Flite voices rms, slt, awb and kal16. The suite compares single-word controls with genuine close requests, unmute, negations, unrelated words and silence. Report misses separately from false controls. A generated transcript is never executed. This benchmark tests the selected decoder in isolation. It does not unlock unverified models in Audio settings.

## Device acceptance on a disposable Windows account

1. Open Audio with two recording endpoints and two playback endpoints. Select each independently. Save and reopen, then restart. Confirm both endpoint identities. Repeat with duplicate labels and reordered devices. Windows default must remain an explicit choice.
2. Remove a named endpoint before a test and during capture. Check that no other endpoint receives or provides audio, no truncated command is delivered and the other selection remains intact. Save an unrelated setting and reconnect at another index. Verify the same identity on the next request.
3. Use Check mic to see peak dBFS and first-packet time. Stop early or complete the ten-second check: both must retain the application gain. The meter shows pre-gain peak amplitude. Check quiet, clipped and missing input warnings. It does not write operating-system settings.
4. With English selected, use Test speech. Speak the displayed four words in order. Select another named input and repeat at the same gain and model. Record the two score rows, repeat with silence, cancellation and a missing local model. Samples and transcripts must stay out of files and the action dispatcher. WaveIn startup and local decode milliseconds are separate measurements. Neither measures acoustic or virtual-device transport delay.
5. Test live interruption, echo and partial/final disagreement with P0-04. Keep model selection, device settings and input conditions fixed. No automatic gain, noise-gate or recognition threshold changes are part of this comparison.
