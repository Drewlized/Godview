"""Isolate the pure Godview card predicates. Run only against a trusted checkout."""
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
root = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else here.parents[2]
src = root / "src"
media = (src / "MediaDetails.cs").read_text(encoding="utf-8-sig")
links = (src / "PageLinks.cs").read_text(encoding="utf-8-sig")
desktop = (src / "Desktop.cs").read_text(encoding="utf-8-sig")


def between(source, start, end):
    first = source.index(start)
    return source[first:source.index(end, first)]


# Fail on incompatible source rather than substituting a second implementation.
predicates = [
    between(media, "internal sealed record MediaDetail", "static PageRequest? MediaRequest"),
    between(media, "internal static bool MatchesMedia", "// Group adjacent"),
    between(desktop, "static string Words(string", "\n"),
    between(links, "internal bool Video=>", "internal bool Thumbnail"),
]
program = """using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

sealed record Probe(string Url, string Title, string Id)
{
""" + "\n".join(predicates) + """
    static void Main()
    {
        var rows = JsonSerializer.Deserialize<string[][]>(System.IO.File.ReadAllText("rows.json"))!;
        int checks = 0;
        foreach (var row in rows) {
            var id = row[0];
            var label = row[3]+" views · "+row[4]+" ago";
            void Check(string field, bool actual, bool expected) {
                if (actual != expected) throw new Exception($"{id}: {field} expected {expected}");
                checks++;
            }
            Check("video", new Probe("http://127.0.0.1/watch/"+id,row[1],"").Video,true);
            Check("120K", MatchesMedia(new MediaDetail(Views:120000),label), id is "reef" or "late" or "ad");
            Check("12K", MatchesMedia(new MediaDetail(Views:12000),label), id=="ridge");
            Check("2 days", MatchesMedia(new MediaDetail(Age:"2d"),label), id is "reef" or "ad");
            Check("2 months", MatchesMedia(new MediaDetail(Age:"2mo"),label), id=="late");
            Check("creator", MatchesMedia(new MediaDetail(Channel:"reef studio"),row[2],true),
                  id=="late" || (id=="reef" && row[2]!=""));
        }
        Console.WriteLine($"{checks} predicate checks passed on {rows.Length} fixture rows");
    }
}
"""
rows = subprocess.check_output(["node", str(here / "check.cjs"), "--rows"], text=True)
with TemporaryDirectory() as tmp:
    folder = Path(tmp)
    (folder / "rows.json").write_text(json.dumps(json.loads(rows)), encoding="utf-8")
    (folder / "Program.cs").write_text(program, encoding="utf-8")
    (folder / "Probe.csproj").write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
        '<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>', encoding="utf-8")
    (folder / "NuGet.Config").write_text(
        '<configuration><packageSources><clear/></packageSources></configuration>', encoding="utf-8")
    subprocess.run(["dotnet", "run", "-c", "Release"], cwd=folder, check=True)
