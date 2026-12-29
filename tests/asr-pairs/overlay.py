"""Exercise the PR decoder with the pinned recovery branch's model loader."""
from pathlib import Path

target = Path("recovery/src/Voice.cs")
source = target.read_text(encoding="utf-8-sig")
actual = Path("src/Voice.cs").read_text(encoding="utf-8-sig")


def section(text):
    begin = text.index("internal async Task<string> Decode(")
    return text[begin:text.index("static float Meter(", begin)]


target.write_text(source.replace(section(source), section(actual)), encoding="utf-8")
