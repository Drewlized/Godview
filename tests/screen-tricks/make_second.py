"""Writes decisions for --second-check: what a model picked for a request, and whether that is right.
Usage: make_second.py <questions.jsonl> <answers.jsonl> <out.jsonl>   or   make_second.py --routes <today.jsonl> <out.jsonl>
Questions hold request, window, controls ("3. Reply (Button)") and answer; answers hold id and said ("[3]").
Real decisions are what the model said. Forced ones ask what happens when the model points at another control
of the same window. Two wrong ones and the right one are taken for each question, always the same ones."""
import json, random, re, sys
PROGRAM = {"chrome": "chrome", "edge": "msedge", "firefox": "firefox", "outlook": "olk", "settings": "systemsettings", "file explorer": "explorer", "word": "winword", "excel": "excel", "powerpoint": "powerpnt", "notepad": "notepad", "spotify": "spotify", "discord": "discord", "vlc": "vlc"}
program = lambda title: next((p for n, p in PROGRAM.items() if title.lower().endswith(n) or title.lower() == n), "")
rows = []
if sys.argv[1] == "--routes":
    R = [json.loads(l) for f in sys.argv[2:-1] for l in open(f, encoding="utf-8")]; pick = random.Random(7)
    for n, r in enumerate(R):
        got = r["got"] or {}; add = lambda g, right, source: rows.append(dict(id=r["id"], source=source, request=r["request"], action=g.get("kind", ""), target=str(g.get("value", "")), kind="", process="", title="", right=right))
        add(got, r["score"] == "right", "model"); add(r["want"], True, "forced")
        for _ in range(2):
            o = pick.choice(R)
            if o["want"] != r["want"]: add(o["want"], False, "forced")
else:
    Q = {q["id"]: q for q in map(json.loads, open(sys.argv[1], encoding="utf-8"))}; pick = random.Random(7)
    for a in map(json.loads, open(sys.argv[2], encoding="utf-8")):
        q = Q.get(a["id"])
        # "Press this, then that": the first press may be fine, so these can't be judged.
        if q is None or "later" in q["answer"]: continue
        parts = [re.fullmatch(r"(\d+)\. (.*) \((\w+)\)", c) for c in q["controls"]]; controls = {int(m[1]): (m[2], m[3]) for m in parts if m}
        right = {x for x in q["answer"] if isinstance(x, int)}; said = re.search(r"\d+", a["said"])
        def add(n, source): rows.append(dict(id=a["id"], source=source, request=q["request"], action="click", target=controls[n][0], kind=controls[n][1], process=program(q["window"]), title=q["window"], right=n in right))
        if said and int(said[0]) in controls: add(int(said[0]), "model")
        for n in sorted(right & controls.keys()): add(n, "forced")
        # A second control with the same name is as good as the right one.
        others = [n for n in controls if n not in right and controls[n][0] not in {controls[r][0] for r in right if r in controls}]
        for n in pick.sample(others, min(2, len(others))): add(n, "forced")
json.dump(rows, open(sys.argv[-1], "w", encoding="utf-8")); print(len(rows), "decisions")
