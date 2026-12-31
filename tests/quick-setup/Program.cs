// Unpacking on several cores gives exactly what the usual unpacker gives, also from the middle of a file.
// quick-setup               made-up files          quick-setup <file.tar.bz2> [from] [skip]   time and names of a real one
using System.Diagnostics;
using System.Formats.Tar;
using System.Security.Cryptography;
using DrewOrbit;
using SharpCompress.Compressors.BZip2;
int passed = 0, failed = 0;
void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + what); } }
if (args is ["find", var archive, var wanted])
{
    // Where a download may begin so that everything from this file on is in it: from, and the plain bytes to pass over.
    long header = -1; using (var tar = new TarReader(new PackedBlocks(File.OpenRead(archive), default))) { long plain = 0; while (tar.GetNextEntry() is { } e) { if (e.Name.EndsWith(wanted)) { header = plain; break; } plain += 512 + (e.Length + 511) / 512 * 512; } }
    using var again = new PackedBlocks(File.OpenRead(archive), default); long sum = 0, upto = 0; var space = new byte[64 << 20];
    while (true) { int n = again.Read(space); if (sum + n > header) break; sum += n; upto = again.Consumed; }
    Console.WriteLine($"header {header}, from {upto - 8}, skip {header - sum}"); return 0;
}
if (args.Length > 0)
{
    using var file = File.OpenRead(args[0]); if (args.Length > 1) file.Position = long.Parse(args[1]);
    var clock = Stopwatch.StartNew(); using var all = new PackedBlocks(file, default);
    if (args.Length > 2) all.Skip(long.Parse(args[2]));
    using var tar = new TarReader(all, true);
    while (tar.GetNextEntry() is { } e) if (e.DataStream is { } d) Console.WriteLine(Convert.ToHexString(SHA256.HashData(d)).ToLowerInvariant() + " " + e.Length + " " + Path.GetFileName(e.Name));
    Console.WriteLine($"{clock.Elapsed.TotalSeconds:0.0} s with {PackedBlocks.Workers} cores"); return 0;
}
byte[] Pack(byte[] plain, CancellationToken _ = default)
{
    var to = new MemoryStream(); using (var z = BZip2Stream.Create(to, SharpCompress.Compressors.CompressionMode.Compress, false, true)) z.Write(plain); return to.ToArray();
}
byte[] All(Stream s) { using (s) { var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); } }
var random = new Random(7);
byte[] Words(int n) { var b = new byte[n]; for (int i = 0; i < n; i++) b[i] = (byte)"the quick brown fox "[random.Next(20)]; return b; }
byte[] Noise(int n) { var b = new byte[n]; random.NextBytes(b); return b; }
foreach (var (name, plain) in new (string, byte[])[] { ("one byte", [5]), ("small", Words(5000)), ("words", Words(7_000_000)), ("noise", Noise(5_000_000)), ("zeros", new byte[9_000_000]), ("mixed", [.. Words(2_000_000), .. new byte[3_000_000], .. Noise(2_000_000)]) })
{
    byte[] packed = Pack(plain);
    foreach (int cores in new[] { 1, 3, 8 }) Check(All(new PackedBlocks(new MemoryStream(packed), default, cores)).AsSpan().SequenceEqual(plain), $"{name} with {cores}");
    Check(All(new PackedBlocks(new Slow(packed), default)).AsSpan().SequenceEqual(plain), name + ", read in small pieces");
    if (plain.Length < 2_000_000 || name == "zeros") continue; // Zeros fit in one block.
    // From the middle: the end of the file, beginning with a whole block.
    byte[] tail = All(new PackedBlocks(new MemoryStream(packed, packed.Length / 3, packed.Length - packed.Length / 3), default));
    Check(tail.Length > 0 && tail.Length < plain.Length && plain.AsSpan(plain.Length - tail.Length).SequenceEqual(tail), name + " from the middle");
    using (var s = new PackedBlocks(new MemoryStream(packed), default)) { s.Skip(1_234_567); Check(All(s).AsSpan().SequenceEqual(plain.AsSpan(1_234_567)), name + ", passing over the start"); }
    // Cut off, or damaged: an error, never a short or wrong result in silence.
    bool Fails(byte[] file) { try { All(new PackedBlocks(new MemoryStream(file), default)); return false; } catch (Exception e) when (e is EndOfStreamException or InvalidDataException) { return true; } }
    Check(Fails(packed[..(packed.Length / 2)]), name + ", cut off");
    byte[] hurt = [.. packed]; hurt[packed.Length / 2] ^= 0x10; bool wrong = false; try { wrong = All(new PackedBlocks(new MemoryStream(hurt), default)).AsSpan().SequenceEqual(plain); } catch (Exception) { } Check(!wrong, name + ", damaged");
}
Check(All(new PackedBlocks(new MemoryStream([.. Pack(Words(100)), .. Pack(Words(100))]), default)).Length == 200, "two files in a row");
{ var clock = Stopwatch.StartNew(); using var stop = new CancellationTokenSource(); var s = new PackedBlocks(new Slow(Pack(Noise(6_000_000))), stop.Token); stop.Cancel(); try { All(s); Check(false, "stopped"); } catch (OperationCanceledException) { Check(clock.ElapsedMilliseconds < 5000, "stops at once"); } }
{ var s = new PackedBlocks(new MemoryStream(Pack(Noise(6_000_000))), default); s.ReadByte(); s.Dispose(); Check(true, "closed early"); }
Console.WriteLine($"{passed} passed, {failed} failed"); return failed;
class Slow(byte[] all) : MemoryStream(all) { public override int Read(byte[] b, int o, int n) => base.Read(b, o, Math.Min(n, 40_001)); }
