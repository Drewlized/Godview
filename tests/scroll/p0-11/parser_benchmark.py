"""Generate a parser-only comparison from exact reserved/shared repository methods."""
import pathlib
import re
import subprocess
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[3]
REF = "8515b2984a9685aee4863016f86f5bfc8b613dd2"
def read(path, reference=None):
    if reference:
        return subprocess.check_output(["git","-C",str(ROOT),"show",f"{reference}:{path}"], text=True)
    return (ROOT/path).read_text(encoding="utf-8-sig")
def between(source, start, end):
    if source.count(start)!=1 or source.count(end)!=1:
        raise RuntimeError(f"Extraction seam changed: {start!r}/{end!r}")
    return source[source.index(start):source.index(end)]
words=next(line for line in read("src/Desktop.cs").splitlines() if "static string Words(string s)" in line)
def parser(class_name, source, generated_regex=False):
    part=between(source,"    // Interpret a direction","    // Retain only geometry")
    if generated_regex:
        # Keep the exact pattern expressions and all calling code. Only the
        # construction mechanism differs; source-generator fallback is allowed.
        def convert(m):
            name, pattern = m.groups()
            return (f"    [GeneratedRegex({pattern})]\n"
                    f"    private static partial Regex {name}Generated();\n"
                    f"    static readonly Regex {name}={name}Generated();")
        part, count = re.subn(r"^    static readonly Regex (Scroll\w+)=new\((.*)\);$",convert,part,flags=re.M)
        if count != 10:
            raise RuntimeError(f"Expected 10 immutable scroll grammars, got {count}")
    return f"internal static partial class {class_name} {{\n{words}\n{part}\n}}\n"
actions=between(read("src/Actions.cs"),"    internal static string CommandText(string text)","    // Building the plan is side-effect free")
intent=read("src/Intent.cs")
sites=between(intent,"    internal static readonly Dictionary<string,string> Sites=","    // The current turn alone must support an audio adjustment.")
discussion=between(intent,"    internal static bool IsDiscussion(string text)","    public static bool DirectApp")
address=read("src/AssistantAddress.cs").split("internal static class AssistantAddress",1)[1]
form=read("src/RequestForm.cs").split("internal static class RequestForm",1)[1]
generated = (
    "using System;\nusing System.Collections.Generic;\nusing System.Text.RegularExpressions;\nnamespace DrewOrbit;\n"
    +parser("DesktopReference",read("src/Scroll.cs",REF))
    +parser("DesktopCandidate",read("src/Scroll.cs"))
    +parser("DesktopGenerated",read("src/Scroll.cs"),generated_regex=True)
    +"internal static class Actions {\n"+actions+"\n}\n"
    +"internal static class Intent {\n"+sites+discussion+"\n}\n"
    +"internal static class AssistantAddress"+address+"\n"
    +"internal static class RequestForm"+form+"\n"
)
with tempfile.TemporaryDirectory(prefix="p011-parser-") as folder:
    p=pathlib.Path(folder)
    (p/"Extracted.cs").write_text(generated,encoding="utf-8")
    (p/"Program.cs").write_text((pathlib.Path(__file__).parent/"parser_benchmark.cs").read_text(encoding="utf-8"),encoding="utf-8")
    (p/"Parser.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup></Project>',encoding="utf-8")
    subprocess.run(["dotnet","run","--project",str(p/"Parser.csproj"),"-c","Release"],check=True,cwd=ROOT)
