// Stand-ins for the microphone driver, NAudio 2.2.1's WaveInEvent and the voice settings.
// The reading loop, the queue, the speech model and its settings are the app's own code.
global using System.Buffers;
global using System.Text.RegularExpressions;
namespace NAudio
{
    enum MmResult { Ok, Bad = 32 }
    class MmException : Exception { public MmResult Result; }
}
namespace NAudio.Wave
{
    record struct WaveFormat(int SampleRate, int Bits, int Channels);
    class WaveInEventArgs(byte[] buffer, int count) : EventArgs { public byte[] Buffer = buffer; public int BytesRecorded = count; }
    class StoppedEventArgs(Exception? e) : EventArgs { public Exception? Exception = e; }
    record struct Capabilities(string ProductName);
    // Windows fills the buffers it was given in order, in real time, and throws sound away when it has none.
    sealed class WaveInEvent : IDisposable
    {
        internal static Func<long, short> Sound = _ => 0; // Mono 16 kHz sample at a position that goes on across restarts.
        internal static long Played, Lost;
        sealed class Buffer(int size) { public readonly byte[] Data = new byte[size]; public volatile bool Done; }
        public int DeviceNumber, BufferMilliseconds, NumberOfBuffers;
        public WaveFormat WaveFormat;
        public event EventHandler<WaveInEventArgs>? DataAvailable;
        public event EventHandler<StoppedEventArgs>? RecordingStopped;
        public static Capabilities GetCapabilities(int i) => new("test");
        readonly AutoResetEvent ready = new(false);
        readonly System.Collections.Concurrent.ConcurrentQueue<Buffer> given = new();
        Buffer[] buffers = []; volatile bool on;
        public void StartRecording()
        {
            int size = BufferMilliseconds * WaveFormat.SampleRate / 1000 * 2 * WaveFormat.Channels;
            buffers = Enumerable.Range(0, NumberOfBuffers).Select(_ => new Buffer(size)).ToArray();
            foreach (var b in buffers) given.Enqueue(b);
            on = true;
            var driver = new Thread(Drive) { IsBackground = true, Priority = ThreadPriority.Highest }; driver.Start();
            ThreadPool.QueueUserWorkItem(_ => Record());
        }
        internal static readonly System.Diagnostics.Stopwatch Clock = new();
        void Drive()
        {
            // The room goes on while the microphone restarts.
            long at = Clock.ElapsedMilliseconds / BufferMilliseconds;
            while (on)
            {
                long wait = (at + 1) * BufferMilliseconds - Clock.ElapsedMilliseconds;
                if (wait > 0) { Thread.Sleep((int)wait); continue; }
                if (given.TryDequeue(out var b))
                {
                    int per = WaveFormat.SampleRate / 16000, n = BufferMilliseconds * 16;
                    for (int i = 0; i < n; i++)
                    {
                        short v = Sound(at * n + i);
                        for (int k = 0; k < per * WaveFormat.Channels; k++) BitConverter.TryWriteBytes(b.Data.AsSpan((i * per * WaveFormat.Channels + k) * 2), v);
                    }
                    b.Done = true; ready.Set();
                }
                else Interlocked.Increment(ref Lost);
                at++; Volatile.Write(ref Played, at * BufferMilliseconds);
            }
        }
        void Record()
        {
            while (on)
            {
                if (!ready.WaitOne(200)) continue;
                foreach (var b in buffers) if (b.Done)
                {
                    DataAvailable?.Invoke(this, new(b.Data, b.Data.Length));
                    if (on) { b.Done = false; given.Enqueue(b); }
                }
            }
            RecordingStopped?.Invoke(this, new(null));
        }
        public void StopRecording() { on = false; ready.Set(); }
        public void Dispose() => on = false;
    }
}
namespace DrewOrbit
{
    enum HearReason { NotSpeech, TooShort, NoWords, ReadingsDiffer, SoundedLikeMe }
    static class AppPaths { internal static string LocalDataRoot = Path.Combine(Path.GetTempPath(), "busy-listening"); internal static string Data(string file) => Path.Combine(LocalDataRoot, file); }
    static class ModelStore { internal static string Root = ""; internal static string VoiceAsset(string name) => Path.Combine(Root, Path.GetFileName(name)); }
    // The careful words on screen are not part of this test.
    sealed class ExactWords(Func<float[], (string, string[], float[])> read) { internal Action<string>? Shown;internal string Live = ""; internal void Hear(List<float> recorded, bool talking, Func<float[], float[]>? only = null) { } internal void End() { } internal object Read => read; }
    sealed class Voice
    {
        internal static (string, string[], float[]) ReadSoFar(float[] data) => ("", [], []);
        internal static string FinalSpeech(float[] data, CancellationToken token) => "";
        internal static MainVoice? MakeMainVoice() => null;
        internal readonly PlaybackReference OutputReference = new();
        internal float Gain = 1;
        internal bool RemovePcSound => false;
        internal (CancellationToken Token, Func<bool> Current, Func<int> Resolve) CaptureRoute() => (default, () => true, () => 0);
        // The speech detector is not part of this test.
        internal sealed class Endpoint : IDisposable
        {
            internal bool ContainsSpeech(ReadOnlySpan<float> data) { double sum = 0; foreach (float v in data) sum += v * v; return Math.Sqrt(sum / Math.Max(1, data.Length)) > .004; }
            public void Dispose() { }
        }
    }
}
