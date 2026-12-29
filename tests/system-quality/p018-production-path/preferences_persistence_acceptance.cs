using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json;

namespace DrewOrbit;

internal static class PreferencesPersistenceAcceptance
{
    private static int _passed;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("FAIL " + name);
        _passed++;
        Console.WriteLine("PASS " + name);
    }

    public static int Main()
    {
        var root = Path.Combine(Path.GetTempPath(), "Godview-P018-Prefs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var legacy = JsonSerializer.Deserialize<Popup.Pref>("{\"Speak\":true}");
            Check(legacy is not null, "legacy preference JSON deserializes");
            var catalog = new[] { "Voice-A", "Windows System" };
            var legacyVoice = Popup.ResolveSavedVoice(legacy!.Speaker, catalog, "Windows System");
            Check(legacyVoice.Selected == "Windows System" && !legacyVoice.Unavailable,
                "legacy config with no saved voice resolves to the available Windows System fallback");

            var valid = Popup.ResolveSavedVoice("Voice-A", catalog, "Windows System");
            Check(valid.Selected == "Voice-A" && valid.SavedIdentity == "Voice-A" && !valid.Unavailable,
                "available stable voice identity remains selected");

            var missing = Popup.ResolveSavedVoice("Removed-Voice", catalog, "Windows System");
            Check(missing.Selected == "Windows System" && missing.SavedIdentity == "Removed-Voice" && missing.Unavailable,
                "unavailable voice shows fallback without destroying saved identity");

            Check(Popup.ShouldWritePreferences(false, false), "valid settings remain writable without recovery interaction");
            Check(!Popup.ShouldWritePreferences(true, false), "malformed settings are not overwritten before explicit user change");
            Check(Popup.ShouldWritePreferences(true, true), "explicit user change authorizes malformed settings recovery");

            var corruptPath = Path.Combine(root, "malformed-preferences.json");
            const string corruptBytes = "{ interrupted malformed settings";
            File.WriteAllText(corruptPath, corruptBytes, new UTF8Encoding(false));
            var backupPath = Popup.PreserveCorruptPreferences(corruptPath);
            Check(File.ReadAllText(corruptPath) == corruptBytes, "corrupt settings remain untouched during recovery backup");
            Check(File.ReadAllText(backupPath) == corruptBytes, "recovery backup preserves exact corrupt settings bytes");
            Check(backupPath.StartsWith(corruptPath + ".corrupt-", StringComparison.Ordinal) && backupPath.EndsWith(".bak", StringComparison.Ordinal),
                "corrupt settings backup uses a unique adjacent recovery name");

            var path = Path.Combine(root, "preferences.json");
            const string oldJson = "{\"Speaker\":\"Old-Voice\",\"Version\":3}";
            const string newJson = "{\"Speaker\":\"Voice-A\",\"Version\":4}";
            File.WriteAllText(path, oldJson, new UTF8Encoding(false));
            File.WriteAllText(path + ".tmp", "{ partial interrupted write", new UTF8Encoding(false));
            Check(File.ReadAllText(path) == oldJson, "interrupted stale temp does not replace committed settings");

            Popup.AtomicWritePreferences(path, newJson);
            Check(File.ReadAllText(path) == newJson, "complete new settings atomically replace previous settings");
            Check(File.ReadAllText(path + ".tmp") == "{ partial interrupted write", "uncommitted stale temp is not mistaken for committed settings");
            var tempPattern = "." + Path.GetFileName(path) + ".*.tmp";
            Check(Directory.GetFiles(root, tempPattern).Length == 0, "successful atomic write retires its unique temp file");

            bool lockedFailure = false;
            using (var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                try
                {
                    Popup.AtomicWritePreferences(path, "{\"Speaker\":\"Voice-B\",\"Version\":5}");
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    lockedFailure = true;
                }
                Check(lockedFailure, "locked destination reports persistence failure");
                held.Position = 0;
                using var reader = new StreamReader(held, Encoding.UTF8, true, 1024, leaveOpen: true);
                Check(reader.ReadToEnd() == newJson, "failed replacement preserves original settings bytes");
            }
            Check(Directory.GetFiles(root, tempPattern).Length == 0, "failed atomic write retires its unique temp file");

            const string retryJson = "{\"Speaker\":\"Voice-B\",\"Version\":5}";
            Popup.AtomicWritePreferences(path, retryJson);
            Check(File.ReadAllText(path) == retryJson, "settings save succeeds after locked destination is released");
            Check(Directory.GetFiles(root, tempPattern).Length == 0, "successful retry leaves no unique temp files");

            var concurrentPath = Path.Combine(root, "concurrent-preferences.json");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(0, 32, index =>
            {
                var payload = JsonSerializer.Serialize(new { Version = 4, Speaker = $"Voice-{index}", Revision = index });
                Popup.AtomicWritePreferences(concurrentPath, payload);
            });
            watch.Stop();
            using (var document = JsonDocument.Parse(File.ReadAllText(concurrentPath)))
            {
                var revision = document.RootElement.GetProperty("Revision").GetInt32();
                Check(revision >= 0 && revision < 32, "concurrent writers leave one complete valid JSON document");
            }
            Check(Directory.GetFiles(root, "." + Path.GetFileName(concurrentPath) + ".*.tmp").Length == 0,
                "concurrent preference writers retire all temporary files");

            var samples = new List<double>();
            for (var index = 0; index < 25; index++)
            {
                var payload = JsonSerializer.Serialize(new { Version = 4, Speaker = "Voice-A", Revision = index });
                var sample = System.Diagnostics.Stopwatch.StartNew();
                Popup.AtomicWritePreferences(concurrentPath, payload);
                sample.Stop();
                samples.Add(sample.Elapsed.TotalMilliseconds);
            }
            samples.Sort();
            Console.WriteLine($"PERSISTENCE_LATENCY n={samples.Count} median_ms={samples[samples.Count / 2]:F3} p95_ms={samples[(int)Math.Ceiling(samples.Count * .95) - 1]:F3} max_ms={samples[^1]:F3} concurrent_32_total_ms={watch.Elapsed.TotalMilliseconds:F3}");
            Console.WriteLine($"SUMMARY {_passed}/21 preference persistence checks passed");
            return 0;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
