using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Owner-operated physical endpoint verification. Audio and hypotheses remain in
/// memory; emitted evidence is limited to counters, timings and word-error counts.
/// </summary>
internal static class AudioHardwareAcceptance
{
    const string Reference = "pause stop cancel mute";
    const int ContentionSeconds = 90;
    static readonly string[] ReferenceWords = Words(Reference);

    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool AllocConsole();
    [DllImport("kernel32.dll")]
    static extern IntPtr GetConsoleWindow();

    internal static async Task<int> RunAsync(string preferencesPath, bool instanceOwned)
    {
        try
        {
            bool attached = AttachConsole(uint.MaxValue);
            int attachError = attached ? 0 : Marshal.GetLastWin32Error();
            // AttachConsole returns ERROR_ACCESS_DENIED when already attached.
            if (!attached && attachError != 5 && GetConsoleWindow() == IntPtr.Zero && !AllocConsole())
                throw new IOException("Could not attach a console for the acceptance run.");
            TextWriter output = Console.Out, errorOutput = Console.Error;
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            // Setting OutputEncoding can recreate the standard writers. Preserve
            // a caller's redirected writers, which the no-device CI test captures.
            Console.SetOut(output);
            Console.SetError(errorOutput);
            Console.WriteLine("GODVIEW physical audio acceptance; evidence contains no transcript or audio.");
            Console.WriteLine("Use an isolated Windows account with approved local voice and engine assets.");
            if (!instanceOwned)
                throw new IOException("Close the running GODVIEW instance before starting physical acceptance.");
            using var userCancel = new CancellationTokenSource();
            ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; userCancel.Cancel(); };
            Console.CancelKeyPress += cancel;
            try { return await RunCoreAsync(preferencesPath, userCancel.Token); }
            finally { Console.CancelKeyPress -= cancel; }
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("AUDIO_HW CANCELLED by operator.");
            return 2;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"AUDIO_HW FAIL {error.GetType().Name}: {error.Message}");
            return 1;
        }
    }

    static async Task<int> RunCoreAsync(string preferencesPath, CancellationToken token)
    {
        if (!File.Exists(preferencesPath))
            throw new FileNotFoundException("Save an explicit voice selection in GODVIEW first.", preferencesPath);
        Popup.Pref preferences;
        using (var file = new FileStream(preferencesPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            preferences = JsonSerializer.Deserialize<Popup.Pref>(file)
                ?? throw new InvalidDataException("Saved voice preferences are empty.");
        if (string.IsNullOrWhiteSpace(preferences.Speaker))
            throw new InvalidDataException("Choose and save a named GODVIEW voice before acceptance.");

        // Refuse an unnamed route before resolving models or constructing a voice.
        // This keeps the preflight fail-closed and independent of installed assets.
        AudioSetup.HardwareRoute route = AudioSetup.ReadHardwareRoute();
        if (route.Language != "en")
            throw new InvalidDataException("Set GODVIEW recognition language to English for this acceptance phrase.");

        var resolved = Popup.ResolveSavedVoice(preferences.Speaker, Voice.Voices, Voice.Voices[^1]);
        if(!Voice.IsVoiceAvailable(resolved.Selected))resolved=(Voice.Voices[^1],resolved.SavedIdentity,true);
        if (resolved.Unavailable || !Voice.Voices.Contains(resolved.Selected, StringComparer.Ordinal))
            throw new InvalidDataException("The saved voice is unavailable. Select an installed voice in GODVIEW.");

        using var voice = new Voice { Selected = resolved.Selected, Speed = Math.Clamp(preferences.Rate, .85, 1.25) };
        AudioSetup.Restore(voice);
        if (voice.Language != "en")
            throw new InvalidDataException("Set GODVIEW recognition language to English for this acceptance phrase.");
        if (voice.ResolveDevice?.Invoke(true, voice.InputDevice) != route.MicrophoneIndex ||
            voice.ResolveDevice?.Invoke(false, voice.OutputDevice) != route.SpeakerIndex)
            throw new IOException("The saved GODVIEW endpoint changed during acceptance setup.");

        Console.WriteLine($"MIC name=\"{route.Microphone}\" id_sha256={route.MicrophoneFingerprint} winmm_index={route.MicrophoneIndex}");
        Console.WriteLine($"SPEAKERS name=\"{route.Speakers}\" id_sha256={route.SpeakerFingerprint} winmm_index={route.SpeakerIndex}");
        Console.WriteLine($"VOICE name=\"{voice.Selected}\" language=en model={route.WhisperModel} gain={route.Gain.ToString("0.00", CultureInfo.InvariantCulture)}");

        await VerifyCaptureAsync(voice, "capture-1", token);
        await VerifyPlaybackAsync(voice, token);
        await VerifyDisconnectAndReconnectAsync(voice, route, token);
        await VerifyCaptureAsync(voice, "capture-after-reconnect", token);
        await ProfileContentionAsync(voice, token);
        Console.WriteLine("AUDIO_HW PASS physical endpoint, capture, selected voice playback, fail-closed disconnect, reconnect, and contention profile.");
        return 0;
    }

    static async Task VerifyCaptureAsync(Voice voice, string name, CancellationToken token)
    {
        Console.WriteLine($"\n{name}: press Enter, speak \"{Reference}\" once in a normal voice, then stay silent until the result.");
        Console.ReadLine();
        int packets = 0;
        float maxMeter = 0;
        long firstPacket = 0;
        long transcribingAt = 0;
        long start = Stopwatch.GetTimestamp();
        void Meter(float value)
        {
            long at = Stopwatch.GetTimestamp();
            Interlocked.CompareExchange(ref firstPacket, at, 0);
            Interlocked.Increment(ref packets);
            if (value > maxMeter) maxMeter = value;
        }
        void Transcribing() => Interlocked.CompareExchange(ref transcribingAt, Stopwatch.GetTimestamp(), 0);
        voice.Transcribing += Transcribing;
        string decoded;
        try { decoded = await voice.ListenAsync(Meter, token); }
        finally { voice.Transcribing -= Transcribing; }
        long end = Stopwatch.GetTimestamp();
        double firstMs = firstPacket == 0 ? -1 : Stopwatch.GetElapsedTime(start, firstPacket).TotalMilliseconds;
        double captureMs = transcribingAt == 0 ? Stopwatch.GetElapsedTime(start, end).TotalMilliseconds : Stopwatch.GetElapsedTime(start, transcribingAt).TotalMilliseconds;
        double decodeMs = transcribingAt == 0 ? 0 : Stopwatch.GetElapsedTime(transcribingAt, end).TotalMilliseconds;
        int edits = WordEdits(ReferenceWords, Words(decoded));
        Console.WriteLine($"{name} packets={Math.Max(0, packets-1)} first_packet_ms={firstMs:0.0} capture_ms={captureMs:0.0} decode_ms={decodeMs:0.0} meter_peak={maxMeter:0.000} expected_words={ReferenceWords.Length} word_edits={edits} wer_pct={100.0*edits/ReferenceWords.Length:0.0}");
        if (packets < 2 || firstMs < 0 || maxMeter <= 0)
            throw new IOException($"{name}: selected microphone did not deliver a nonzero packet level.");
    }

    static async Task VerifyPlaybackAsync(Voice voice, CancellationToken token)
    {
        Console.WriteLine("\nPlayback: GODVIEW will speak through the saved speakers. Listen, then type heard and press Enter.");
        int callbacks = 0;
        float peak = 0;
        var timer = Stopwatch.StartNew();
        await voice.SpeakAsync("Godview selected voice audio verification.", value =>
        {
            Interlocked.Increment(ref callbacks);
            if (value > peak) peak = value;
        }, token);
        timer.Stop();
        if (callbacks == 0 || peak <= 0)
            throw new IOException("Selected voice playback produced no consumed audio level.");
        Console.WriteLine($"playback callbacks={callbacks} meter_peak={peak:0.000} elapsed_ms={timer.Elapsed.TotalMilliseconds:0.0}");
        if (!string.Equals(Console.ReadLine()?.Trim(), "heard", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Operator did not confirm audible playback on the selected speakers.");
    }

    static async Task VerifyDisconnectAndReconnectAsync(Voice voice, AudioSetup.HardwareRoute original, CancellationToken token)
    {
        Console.WriteLine("\nDisconnect: press Enter to start live GODVIEW streaming capture. When packets are flowing, unplug the selected microphone and press Enter. Reconnect that same microphone when prompted.");
        Console.ReadLine();
        using var engine = new Streaming();
        using var run = CancellationTokenSource.CreateLinkedTokenSource(token);
        long packets = 0;
        engine.Observe = _ => Interlocked.Increment(ref packets);
        Task capture = engine.Listen(voice, (_, _, _) => { }, _ => { }, run.Token);
        try
        {
            var startup = Stopwatch.StartNew();
            while (Volatile.Read(ref packets) < 8 && startup.Elapsed < TimeSpan.FromSeconds(8))
            {
                token.ThrowIfCancellationRequested();
                if (capture.IsCompleted) await capture;
                await Task.Delay(50, token);
            }
            if (Volatile.Read(ref packets) < 8)
                throw new IOException("Selected microphone did not deliver live streaming packets before disconnect test.");
            Console.WriteLine($"disconnect ready packets={packets}; unplug the named microphone now and press Enter.");
            Console.ReadLine();
            var unplug = Stopwatch.StartNew();
            Task ended = await Task.WhenAny(capture, Task.Delay(TimeSpan.FromSeconds(8), token));
            token.ThrowIfCancellationRequested();
            if (ended != capture)
                throw new IOException("Streaming did not stop within 8 seconds after the selected microphone was unplugged.");
            Exception? failure = null;
            try { await capture; }
            catch (Exception error) { failure = error; }
            if (failure is null)
                throw new IOException("Streaming returned normally after the selected microphone was unplugged.");
            if (failure is OperationCanceledException)
                throw new IOException("Streaming was cancelled instead of reporting the removed microphone.");
            if (AudioSetup.IsNamedMicrophonePresent(original.MicrophoneFingerprint))
                throw new IOException("The selected microphone still enumerates; physical removal was not verified.");
            // A native driver error also proves fail-closed behavior here: the
            // named endpoint is absent, the selected capture task ended, and no
            // second/default route is opened.
            Console.WriteLine($"disconnect fail_closed exception={failure.GetType().Name} elapsed_ms={unplug.Elapsed.TotalMilliseconds:0.0}");

            Console.WriteLine("Reconnect the same named microphone. Press Enter only after Windows shows it ready.");
            Console.ReadLine();
            AudioSetup.HardwareRoute? restored = null;
            var reconnect = Stopwatch.StartNew();
            while (reconnect.Elapsed < TimeSpan.FromSeconds(30))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var current = AudioSetup.ReadHardwareRoute();
                    if (current.MicrophoneFingerprint == original.MicrophoneFingerprint &&
                        current.SpeakerFingerprint == original.SpeakerFingerprint)
                    {
                        restored = current;
                        break;
                    }
                }
                catch (IOException) { }
                await Task.Delay(300, token);
            }
            if (restored is null)
                throw new IOException("The selected endpoint identities did not return unchanged after reconnect.");
            Console.WriteLine($"reconnect PASS same_microphone_sha256={restored.MicrophoneFingerprint} winmm_index={restored.MicrophoneIndex} elapsed_ms={reconnect.Elapsed.TotalMilliseconds:0.0}");
        }
        finally
        {
            run.Cancel();
            try { await capture.WaitAsync(TimeSpan.FromSeconds(4)); } catch { }
        }
    }

    static async Task ProfileContentionAsync(Voice voice, CancellationToken token)
    {
        Console.WriteLine($"\nContention: for {ContentionSeconds} seconds, repeat \"{Reference}\" every 8–12 seconds. GODVIEW streaming recognition and the local offline decoder will run at the same time. Press Ctrl+C to cancel.");
        using var engine = new Streaming();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        long blocks = 0, partials = 0, finals = 0, empty = 0, skipped = 0;
        long lastBlock = 0, maxGapTicks = 0;
        int busy = 0;
        var decodeMilliseconds = new List<double>();
        var wordEdits = new List<int>();
        var decodeGate = new object();
        Task latestDecode = Task.CompletedTask;
        engine.Observe = _ =>
        {
            long now = Stopwatch.GetTimestamp();
            long previous = Interlocked.Exchange(ref lastBlock, now);
            if (previous != 0)
            {
                long gap = now - previous;
                long current;
                do { current = Volatile.Read(ref maxGapTicks); if (gap <= current) break; }
                while (Interlocked.CompareExchange(ref maxGapTicks, gap, current) != current);
            }
            Interlocked.Increment(ref blocks);
        };
        using var process = Process.GetCurrentProcess();
        double cpuStart = process.TotalProcessorTime.TotalSeconds;
        long memoryStart = process.WorkingSet64, memoryPeak = memoryStart;
        long sessionStart = Stopwatch.GetTimestamp();
        Task sampler = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                try { await Task.Delay(500, stop.Token); }
                catch (OperationCanceledException) { break; }
                long memory = process.WorkingSet64, old;
                do { old = Volatile.Read(ref memoryPeak); if (memory <= old) break; }
                while (Interlocked.CompareExchange(ref memoryPeak, memory, old) != old);
            }
        }, CancellationToken.None);
        Task capture = engine.Listen(voice, (text, final, samples) =>
        {
            if (!final) { Interlocked.Increment(ref partials); return; }
            Interlocked.Increment(ref finals);
            if (samples.Length == 0) { Interlocked.Increment(ref empty); return; }
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) { Interlocked.Increment(ref skipped); return; }
            Task decode = Task.Run(async () =>
            {
                var timer = Stopwatch.StartNew();
                try
                {
                    string result = await voice.Decode(samples, token);
                    timer.Stop();
                    lock (decodeGate)
                    {
                        decodeMilliseconds.Add(timer.Elapsed.TotalMilliseconds);
                        wordEdits.Add(WordEdits(ReferenceWords, Words(result)));
                    }
                }
                finally { Volatile.Write(ref busy, 0); }
            }, CancellationToken.None);
            lock (decodeGate) latestDecode = decode;
        }, _ => { }, stop.Token);

        try
        {
            Task timed = Task.Delay(TimeSpan.FromSeconds(ContentionSeconds), token);
            Task completed = await Task.WhenAny(capture, timed);
            if (completed == capture) await capture;
            else token.ThrowIfCancellationRequested();
        }
        finally
        {
            stop.Cancel();
            try { await capture; }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
            await sampler;
        }
        Task lastDecode;
        lock (decodeGate) lastDecode = latestDecode;
        await lastDecode;
        process.Refresh();
        double cpuSeconds = process.TotalProcessorTime.TotalSeconds - cpuStart;
        double maxGapMs = maxGapTicks == 0 ? 0 : maxGapTicks * 1000.0 / Stopwatch.Frequency;
        double duration = Stopwatch.GetElapsedTime(sessionStart).TotalSeconds;
        double[] decodeSamples;
        int edits, decodedCount;
        lock (decodeGate)
        {
            decodeSamples = decodeMilliseconds.Order().ToArray();
            decodedCount = wordEdits.Count;
            edits = wordEdits.Sum();
        }
        double p50 = Percentile(decodeSamples, .50), p95 = Percentile(decodeSamples, .95);
        Console.WriteLine($"contention duration_s={duration:0.0} capture_blocks={blocks} capture_rate_hz={engine.CaptureRate} max_block_gap_ms={maxGapMs:0.0} dropped_blocks={engine.Dropped} partials={partials} finals={finals} empty_finals={empty} offline_decodes={decodedCount} offline_skipped_busy={skipped} offline_word_edits={edits} offline_expected_words={decodedCount*ReferenceWords.Length} offline_wer_pct={(decodedCount==0?0:100.0*edits/(decodedCount*ReferenceWords.Length)):0.0} decoder_p50_ms={p50:0.0} decoder_p95_ms={p95:0.0} decoder_max_ms={(decodeSamples.Length==0?0:decodeSamples[^1]):0.0} cpu_seconds={cpuSeconds:0.00} working_set_start_mib={memoryStart/1048576.0:0.0} working_set_peak_delta_mib={Math.Max(0,memoryPeak-memoryStart)/1048576.0:0.0}");
        if (blocks == 0 || finals == 0 || decodedCount == 0)
            throw new IOException("Contention profile did not receive spoken finals and complete a local decode.");
        if (engine.Dropped != 0)
            throw new IOException("The production streaming capture dropped blocks under contention.");
    }

    static string[] Words(string text) => Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}']+")
        .Select(match => match.Value).ToArray();

    static int WordEdits(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        var prior = Enumerable.Range(0, actual.Count + 1).ToArray();
        var next = new int[actual.Count + 1];
        for (int i = 1; i <= expected.Count; i++)
        {
            next[0] = i;
            for (int j = 1; j <= actual.Count; j++)
                next[j] = Math.Min(Math.Min(next[j-1] + 1, prior[j] + 1), prior[j-1] + (expected[i-1] == actual[j-1] ? 0 : 1));
            (prior, next) = (next, prior);
        }
        return prior[actual.Count];
    }

    static double Percentile(double[] values, double percentile) =>
        values.Length == 0 ? 0 : values[(int)Math.Ceiling(percentile * values.Length) - 1];

}
