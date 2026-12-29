using System;
using System.IO;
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
            Check(legacyVoice.Selected == "Voice-A" && !legacyVoice.Unavailable,
                "legacy config with no saved voice resolves to first available voice");

            var valid = Popup.ResolveSavedVoice("Voice-A", catalog, "Windows System");
            Check(valid.Selected == "Voice-A" && valid.SavedIdentity == "Voice-A" && !valid.Unavailable,
                "available stable voice identity remains selected");

            var missing = Popup.ResolveSavedVoice("Removed-Voice", catalog, "Windows System");
            Check(missing.Selected == "Windows System" && missing.SavedIdentity == "Removed-Voice" && missing.Unavailable,
                "unavailable voice shows fallback without destroying saved identity");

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

            Console.WriteLine($"SUMMARY {_passed}/13 preference persistence checks passed");
            return 0;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
