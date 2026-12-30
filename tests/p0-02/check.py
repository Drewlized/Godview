"""Run with Python 3 and .NET 10. Compile actual methods with fake devices, no audio I/O."""
from pathlib import Path
from tempfile import TemporaryDirectory
import subprocess

src = Path(__file__).resolve().parents[2] / "src"
setup = (src / "AudioSetup.cs").read_text(encoding="utf-8")
voice = (src / "Voice.cs").read_text(encoding="utf-8")


def section(source, start, end):
    pos = source.index(start)
    return source[pos:source.index(end, pos)]


with TemporaryDirectory() as directory:
    root = Path(directory)
    (root / "Check.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><NuGetAudit>false</NuGetAudit></PropertyGroup>
<ItemGroup><PackageReference Include="NAudio.WinMM" Version="2.2.1"/></ItemGroup>
</Project>""", encoding="utf-8")
    for name in ("Input48.cs", "MicHealth.cs"):
        (root / name).write_bytes((src / name).read_bytes())
    capture = Path(__file__).with_name("CaptureFixture.cs").read_text(encoding="utf-8")
    (root / "CaptureFixture.cs").write_text(capture.replace(
        "// CAPTURE", section(voice, "async Task<float[]> Capture(", "static readonly Lazy<OfflineRecognizer>")),
        encoding="utf-8")
    playback = Path(__file__).with_name("PlaybackFixture.cs").read_text(encoding="utf-8")
    (root / "PlaybackFixture.cs").write_text(playback.replace("// PLAYBACK", "\n".join([
        section(voice, "static readonly string[] SpeakerNames", "public double Speed"),
        section(voice, "sealed class Metered", "static OfflineTts LoadKokoro"),
        section(voice, "internal static IEnumerable<string> SpeechParts(", "internal static string PrepareSpeech("),
        section(voice, "internal static IEnumerable<string> WindowsParts(", "// Send only plain text")
    ])), encoding="utf-8")
    streaming = (src / "Streaming.cs").read_text(encoding="utf-8")
    stream_fixture = Path(__file__).with_name("StreamingFixture.cs").read_text(encoding="utf-8")
    (root / "StreamingFixture.cs").write_text(stream_fixture.replace(
        "// STREAMING", section(streaming, "    public async Task Listen(", "    public void Dispose()=>decoder.Dispose();")
        .replace("public async Task Listen(", "async Task Listen(")), encoding="utf-8")
    preferences = (src / "Preferences.cs").read_text(encoding="utf-8")
    preview_fixture = Path(__file__).with_name("PreviewFixture.cs").read_text(encoding="utf-8")
    (root / "PreviewFixture.cs").write_text(preview_fixture.replace(
        "// PREVIEW", section(preferences, "    void StopSample()", "    void ThemeClick")), encoding="utf-8")
    fixture = Path(__file__).with_name("Fixture.cs").read_text(encoding="utf-8")
    agreement = (src / "AudioControlAgreement.cs").read_text(encoding="utf-8")
    methods = [
        "static class AudioControlAgreement {\n" +
        section(agreement, "    internal static bool Veto(", "\n}") +
        "\n    internal static Task<string> Read(WhisperFactory factory, float[] audio, bool contrast, CancellationToken ct) => throw new InvalidOperationException();\n}",
        section(setup, "internal static string MicFailure(", "void Level("),
        section(voice, "internal static bool SupportsWhisperModel", "internal static readonly string[] Languages"),
        section(setup, "sealed record Config", "static readonly string SettingsFile"),
        section(setup, "static int Resolve(", "static List<Endpoint> ListEndpoints"),
        section(setup, "static Config ReadConfig()", "public static void Restore"),
        section(setup, "void Refresh(", "void Notice("),
        section(setup, "internal static int WordEdits(", "// Each sample is"),
        section(voice, "readonly SemaphoreSlim whisperGate", "int closing;"),
        section(voice, "internal async Task<string> Decode(", "async Task<string> VerifyWhisper("),
        section(voice, "async Task<string> ProcessWhisper(", "static async Task<string> ReadWhisper("),
        section(voice, "readonly object selectionLock", "public double Speed"),
        section(voice, "public async Task<string> ListenAsync", "// Compute a speech boundary"),
    ]
    (root / "Program.cs").write_text(fixture.replace("// METHODS", "\n".join(methods)), encoding="utf-8")
    subprocess.run(["dotnet", "run", "-c", "Release"], cwd=root, check=True)
