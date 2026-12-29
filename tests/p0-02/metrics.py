"""Deterministic text-only metrics. Character distance includes inter-word spaces.
Input text is normalized only for edit distance. Ties prefer fewer substitutions,
then fewer insertions. No score here represents an actual effect or permission.
"""
from collections import Counter
import math


def edits(a, b):
    def add(row, index):
        v = list(row)
        v[0] += 1
        v[index] += 1
        return tuple(v)

    prev = [(j, 0, j, 0) for j in range(len(b)+1)]
    for i, x in enumerate(a):
        row = [(i+1, 0, 0, i+1)]
        for j, y in enumerate(b):
            row.append(min(prev[j] if x == y else add(prev[j], 1),
                           add(row[j], 2), add(prev[j+1], 3)))
        prev = row
    return prev[-1]


def summarize(cases, observations, tokens, semantic_proxy):
    if not cases or set(cases) != set(observations):
        raise ValueError("Incomplete observation set")
    totals = Counter()
    for name, reference in cases.items():
        text = observations[name]
        ref, hyp = tokens(reference), tokens(text)
        e, s, i, d = edits(ref, hyp)
        totals.update(cases=1, words=len(ref), errors=e, substitutions=s, insertions=i,
                      deletions=d, characters=len(" ".join(ref)),
                      char_errors=edits(" ".join(ref), " ".join(hyp))[0],
                      exact=int(ref == hyp), empty=int(not text.strip()))
        totals[semantic_proxy(reference, text)] += 1
    for label, num, den in [("wer","errors","words"),("cer","char_errors","characters")]:
        totals[label] = round(totals[num]/totals[den],6) if totals[den] else None
    totals["known_noncommand_agreements"] = totals["no_bare_control"]
    totals["missed_intent"] = totals["rejected"]
    totals["correct_intent"] = totals["correct"]
    totals["wrong_intent"] = totals["wrong"]
    totals["covered"] = len(cases)-totals["unsupported_reference"]-totals["unscored"]
    return dict(totals)


def latency(milliseconds):
    if any(not math.isfinite(v) or v < 0 for v in milliseconds):
        raise ValueError("Invalid time")
    a = sorted(milliseconds)
    return dict(n=len(a), **{f"p{p}": a[math.ceil(p*len(a)/100)-1] if a else None
                            for p in (50,95,99,100)})
