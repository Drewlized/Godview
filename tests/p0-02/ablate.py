"""Re-score complete archived CI speech-comparison ZIPs or paired text files.
Usage: python ablate.py speech-comparison.zip > comparisons.json
"""
import json
import re
import sys
import zipfile
from pathlib import Path
from english import tokens, controls, semantic_proxy
from metrics import latency, summarize


def corpus():
    cases = {f"{prefix}{voice}{i:02}.pcm": phrase
             for prefix in ("","noise") for voice in ("awb","kal16","slt","rms")
             for i,phrase in enumerate(controls)}
    cases["silence.pcm"] = ""
    return cases


def parse(log, cases):
    rows = {}
    for line in log.splitlines():
        m = re.fullmatch(r"(\S+\.pcm) ([0-9]+) ([0-9]+) (.*)", line)
        if not m:
            continue
        name, ms, errors, text = m.groups()
        if name in rows or name not in cases:
            raise ValueError(name)
        from metrics import edits
        if edits(tokens(cases[name]),tokens(text))[0] != int(errors):
            raise ValueError("Inconsistent error count for "+name)
        rows[name] = (int(ms), text)
    if set(rows) != set(cases):
        raise ValueError("Missing cases")
    return rows


def report(cases, rows):
    result = {"cold": next(iter(rows.items())), "warm_ms": latency([v[0] for v in list(rows.values())[1:]])}
    for label, group in [("all",cases),("clean",[n for n in cases if not n.startswith("noise") and cases[n]]),
                         ("noisy",[n for n in cases if n.startswith("noise")])]:
        result[label] = summarize({n:cases[n] for n in group},{n:rows[n][1] for n in group},tokens,semantic_proxy)
    return result


if __name__ == "__main__":
    cases = corpus()
    if len(sys.argv)==2:
        with zipfile.ZipFile(sys.argv[1]) as z:
            logs = [z.read(n+".txt").decode() for n in ("baseline","candidate")]
    else:
        logs = [Path(n).read_text() for n in sys.argv[1:]]
    a,b = [parse(log,cases) for log in logs]
    if list(a) != list(b):
        raise ValueError("Unmatched execution order")
    changes = {n:dict(reference=cases[n],before=a[n][1],after=b[n][1])
               for n in a if a[n][1]!=b[n][1]}
    print(json.dumps(dict(baseline=report(cases,a),candidate=report(cases,b),changes=changes),
                     indent=2,ensure_ascii=False))
