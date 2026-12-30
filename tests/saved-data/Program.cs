using System.Text.Json;
using DrewOrbit;

// Runs anywhere. The stub below stands in for Windows file protection, which is not under test.
int failed = 0;
void Check(bool ok, string name) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
T? Try<T>(Func<T> f, out Exception? error) { try { error = null; return f(); } catch (Exception e) { error = e; return default; } }
var folder = Directory.CreateTempSubdirectory("godview-saved-data-").FullName;
try
{
    var path = Path.Combine(folder, "memory.bin");
    var ahead = DateTimeOffset.UtcNow.AddHours(3);
    var note = new MemoryItem(Guid.NewGuid(), "first", ahead, ahead, "user-explicit");
    var other = note with { Id = Guid.NewGuid(), Text = "second" };
    File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(new MemoryFile(2, [note, other])));
    var store = new MemoryStore(path, true);
    Check(store.Replace(note.Id, "edited"), "Edit a note saved while the PC clock was ahead");
    var items = Try(store.List, out var error);
    Check(error == null && items!.Count == 2 && items[0].Text == "edited", "All notes still load after that edit" + (error == null ? "" : " (" + error.Message + ")"));
    File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(new MemoryFile(2, [note with { UpdatedAt = ahead.AddHours(-3) }])));
    Check(Try(store.List, out _)?.Count == 1, "A file already locked out by the old rule opens again");

    var file = Path.Combine(folder, "vocabulary.bin");
    var words = new Lessons(file);
    for (int i = 0; i < 510; i++) words.Observe("spoken name " + i, "Button " + i);
    Check(words.Teach("when i say the bench i mean obs studio")?.StartsWith("I’ll remember") == true, "Automatic learning does not use up taught phrases");
    Check(words.Teach("show my vocabulary") == "the bench → obs studio", "The taught phrase is listed");
    for (int i = 0; i < 499; i++) words.Teach($"when i say phrase {i} i mean target {i}");
    Check(words.Teach("when i say one more i mean too many") == "Your vocabulary is full.", "Taught phrases still stop at 500");
    Check(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllBytes(file))!.Count == 1000, "Learned labels still stop at 500");

    File.WriteAllText(file, "damaged");
    Try(() => { words.Observe("spoken name", "Button"); return 0; }, out error);
    Check(error == null, "A damaged file does not fail a finished click");
    Check(File.ReadAllText(file) == "damaged", "A damaged file is not silently replaced");
    var reply = Try(() => words.Teach("show my vocabulary"), out error);
    Check(error == null && reply!.Contains("forget my vocabulary"), "A damaged file explains how to recover");
    words.Teach("forget my vocabulary");
    Check(words.Teach("when i say the bench i mean obs studio")?.StartsWith("I’ll remember") == true, "Teaching works after clearing");
}
finally { Directory.Delete(folder, true); }
Console.WriteLine(failed == 0 ? "All saved data checks passed." : failed + " failed.");
return failed;

namespace System.Security.Cryptography
{
    enum DataProtectionScope { CurrentUser }
    static class ProtectedData
    {
        public static byte[] Protect(byte[] data, byte[]? entropy, DataProtectionScope scope) => (byte[])data.Clone();
        public static byte[] Unprotect(byte[] data, byte[]? entropy, DataProtectionScope scope) => (byte[])data.Clone();
    }
}
