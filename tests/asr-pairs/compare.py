"""Compare the first two passes of the P0-02 synthetic parakeet-benchmark log.

Run with tests/p0-02 from 1bf484d607298e6217b003ef769e648812788ebc
on PYTHONPATH (english.py and metrics.py). No audio or models needed.
"""
from collections import Counter
import re
import sys

from english import controls, percentile, semantic_proxy

CASES = {f"{prefix}{voice}{i:02}.pcm": phrase
         for prefix in ("", "noise") for voice in ("awb", "slt", "rms", "kal16")
         for i, phrase in enumerate(controls)}
CASES["silence.pcm"] = ""


def put(table, name, value):
    if name not in CASES or name in table:
        raise ValueError("Unexpected or duplicate sample")
    table[name] = value


def read_pass(lines, guarded):
    hashes, results, primary, checks = {}, {}, {}, {}
    current = None
    padded = False
    for line in lines:
        line = re.sub(r"^\d{4}-\d\d-\d\dT[\d:.]+Z ", "", line.rstrip("\r\n"))
        if m := re.fullmatch(r"PCM (\w+\.pcm) sha256 ([0-9a-f]{64}) frames (\d+)", line):
            put(hashes, m[1], (m[2], int(m[3])))
        elif line.startswith("Padding pre/post ms:"):
            if padded or line != "Padding pre/post ms: 0 0" or hashes.keys() != CASES.keys():
                raise ValueError("Expected full unpadded corpus")
            padded = True
        elif m := re.match(r"sample=(\w+\.pcm) frames=(\d+) ", line):
            current = m[1]
            if not padded or current not in hashes or hashes[current][1] != int(m[2]):
                raise ValueError("Sample length mismatch")
        elif m := re.fullmatch(r"primary ms=\d+ transcript=(.*)", line):
            put(primary, current, m[1])
        elif m := re.fullmatch(r"verification ms=(\d+) primary=(.*?) secondary=.*", line):
            if primary.get(current) != m[2]:
                raise ValueError("Unpaired verification")
            put(checks, current, int(m[1]))
        elif m := re.fullmatch(r"(\w+\.pcm) (\d+) \d+ (.*)", line):
            put(results, m[1], (int(m[2]), m[3]))
            if len(results) == len(CASES):
                expected = set(CASES) - {"silence.pcm"} if guarded else set()
                if not padded or primary.keys() != expected:
                    raise ValueError("Unexpected decoder instrumentation")
                return hashes, results, primary, checks
    raise ValueError("Incomplete pass")


def compare(stream):
    lines = iter(stream)
    hashes, raw, _, _ = read_pass(lines, False)
    other, final, primary, checks = read_pass(lines, True)
    if hashes != other:
        raise ValueError("Different audio")
    failures = []
    if list(raw) != list(final):
        raise ValueError("Different replay order")
    for label, rows in (("raw", raw), ("guarded", final)):
        warm = [ms for ms, _ in list(rows.values())[1:]]
        print(label, "warm n/p50/p95 ms", len(warm), percentile(warm, .5), percentile(warm, .95))
        for group in ("all", "mute", "unmute"):
            counts = Counter(semantic_proxy(ref, rows[name][1])
                                      for name, ref in CASES.items()
                                      if group == "all" or ref == group)
            print(group, dict(counts))
            if label == "guarded":
                if group == "all" and counts["wrong"]:
                    failures.append("wrong guarded control")
                if group != "all" and not counts["correct"]:
                    failures.append("no correct " + group)
    print("verification count", len(checks))
    for name, text in sorted(primary.items()):
        ref = CASES[name]
        if raw[name][1] != text:
            print(name, "primary differs from raw")
        if text != final[name][1]:
            print(name, semantic_proxy(ref, text), "->", semantic_proxy(ref, final[name][1]),
                  "verification ms", checks.get(name))

    if failures:
        raise SystemExit(", ".join(failures))


if __name__ == "__main__":
    compare(sys.stdin)
