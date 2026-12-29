using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text.Json;

internal static class Program
{
    const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    const string Expected = "AUDIO_HW FAIL IOException: Select and save a named microphone and named speakers in GODVIEW Audio settings first.";
    static int winmmAttempts;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Pass the published Windows application directory.");
        string app = Path.GetFullPath(args[0]);
        var context = AssemblyLoadContext.Default;
        context.Resolving += (loader, name) =>
        {
            string path = Path.Combine(app, name.Name + ".dll");
            return File.Exists(path) ? loader.LoadFromAssemblyPath(path) : null;
        };
        var assembly = context.LoadFromAssemblyPath(Path.Combine(app, "DrewOrbit.dll"));
        // A regression must fail before even enumerating WinMM endpoints on the runner.
        NativeLibrary.SetDllImportResolver(assembly, GuardAudio);
        NativeLibrary.SetDllImportResolver(context.LoadFromAssemblyName(new AssemblyName("NAudio.WinMM")), GuardAudio);
        var root = Directory.CreateTempSubdirectory("godview-audio-cli-");
        try
        {
            var paths = assembly.GetType("DrewOrbit.AppPaths", throwOnError: true)!;
            var isolate = paths.GetMethod("UseIsolatedLocalDataRoot", PrivateStatic)
                ?? throw new MissingMethodException("AppPaths.UseIsolatedLocalDataRoot");
            isolate.Invoke(null, [root.FullName]);
            string preferences = RequirePath("DrewOrbit.Popup", "PrefFile", "Drew Orbit", "preferences.json");
            string audio = RequirePath("DrewOrbit.AudioSetup", "SettingsFile", "DrewOrbit", "audio.json");
            var entry = assembly.EntryPoint ?? throw new MissingMethodException("DrewOrbit entry point");
            var voices = (string[]?)assembly.GetType("DrewOrbit.Voice", throwOnError: true)!
                .GetProperty("Voices")?.GetValue(null) ?? throw new MissingMemberException("Voice.Voices");
            byte[] saved = JsonSerializer.SerializeToUtf8Bytes(new { Speaker = voices.First(), Rate = 1.0 });
            File.WriteAllBytes(preferences, saved);
            foreach (var (mic, speakers) in new[] { ("", ""), ("", "fixture-output"), ("fixture-input", "") })
            {
                byte[] settings = JsonSerializer.SerializeToUtf8Bytes(new { Mic = mic, Speakers = speakers, Language = "en" });
                File.WriteAllBytes(audio, settings);
                CheckRefusal(entry);
                if (!File.ReadAllBytes(preferences).SequenceEqual(saved) || !File.ReadAllBytes(audio).SequenceEqual(settings))
                    throw new InvalidOperationException("The refused hardware command changed saved settings.");
            }
            Console.WriteLine("AUDIO_CLI PASS 3 named endpoint refusals, exit=1, no WinMM access, settings preserved.");
            return 0;

            string RequirePath(string type, string field, string folder, string file)
            {
                string expected = Path.Combine(root.FullName, folder, file);
                var actual = assembly.GetType(type, throwOnError: true)!.GetField(field, PrivateStatic)?.GetValue(null);
                if (!string.Equals(actual as string, expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Refusing to write outside the isolated fixture for {field}.");
                Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
                return expected;
            }
        }
        finally { root.Delete(recursive: true); }
    }

    static nint GuardAudio(string library, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(Path.GetFileNameWithoutExtension(library), "winmm", StringComparison.OrdinalIgnoreCase))
            return IntPtr.Zero;
        Interlocked.Increment(ref winmmAttempts);
        throw new InvalidOperationException("Hardware access attempted before checking named endpoints.");
    }

    static void CheckRefusal(MethodInfo entry)
    {
        var (input, output, error) = (Console.In, Console.Out, Console.Error);
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        int result;
        try
        {
            Console.SetIn(new NoOperator());
            Console.SetOut(stdout);
            Console.SetError(stderr);
            Environment.ExitCode = 0;
            entry.Invoke(null, [new[] { "--audio-hardware-acceptance" }]);
            result = Environment.ExitCode;
        }
        finally
        {
            Environment.ExitCode = 0;
            Console.SetIn(input);
            Console.SetOut(output);
            Console.SetError(error);
        }
        if (winmmAttempts != 0 || stdout.ToString().Contains("MIC name=", StringComparison.Ordinal))
            throw new InvalidOperationException("The refused command reached physical endpoint setup.");
        if (result != 1 || stderr.ToString().Trim() != Expected)
            throw new InvalidOperationException($"Expected named endpoint refusal with exit 1, got {result}: {stderr}");
    }

    sealed class NoOperator : TextReader
    {
        public override string ReadLine() => throw new InvalidOperationException("Unexpected request to start recording.");
    }
}
