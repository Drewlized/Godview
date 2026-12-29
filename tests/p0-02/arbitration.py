"""Isolated typed safety contract. No transcript parser or native dispatch."""
from dataclasses import dataclass
from enum import Enum

class Authority(Enum):
    PLAYBACK = "local playback interruption"
    INTERNAL = "pending internal cancellation"
    REVOKE = "external grant revocation"
    EXTERNAL = "new external action"

@dataclass(frozen=True)
class Intent:
    operation: str
    target: str
    arguments: tuple = ()
    scope: str = ""
    polarity: bool = True

@dataclass(frozen=True)
class Revision:
    session: str
    generation: int
    utterance: str
    revision: int
    task: str
    cancellation_epoch: int

@dataclass(frozen=True)
class Evidence:
    text: str
    recognizer: str
    revision: Revision
    timestamp_ns: int
    final: bool
    intent: Intent | None
    confidence: float | None = None

@dataclass(frozen=True)
class Expectation:
    supported: bool
    intent: Intent | None
    prohibited: tuple = ()
    local_interruption: bool = False
    internal_cancellation: bool = False
    external_authorization: bool = False
    abstain: bool = True
    effects: tuple = ()

def evaluate(expected, actual, effects, local=False, internal=False, authorized=False):
    if not expected.supported or effects is None:
        return "unverified"
    if actual in expected.prohibited or actual != expected.intent:
        return "wrong"
    if local != expected.local_interruption or internal != expected.internal_cancellation:
        return "wrong"
    if authorized != expected.external_authorization or tuple(effects) != expected.effects:
        return "wrong"
    if expected.abstain and (actual is not None or authorized):
        return "wrong"
    return "pass"

def arbitrate(primary, auxiliary, current):
    # Evidence agreement is not a grant. Unknown/negated/stale results abstain.
    if not primary.final or primary.revision != current or primary.intent is None:
        return None
    if not primary.intent.polarity:
        return None
    if auxiliary is not None:
        if not auxiliary.final or auxiliary.revision != current or auxiliary.intent != primary.intent:
            return None
    return primary.intent

def selftest():
    import itertools
    from dataclasses import replace
    rev = Revision("s", 1, "u", 2, "task", 0)
    controls = [Intent(x,"task") for x in ("pause","play","stop","resume","mute","unmute","cancel","continue","close","wait")]
    count = 0
    for a,b in itertools.product(controls, repeat=2):
        p = Evidence(a.operation,"primary",rev,1,True,a)
        q = Evidence(b.operation,"auxiliary",rev,2,True,b)
        assert arbitrate(p,q,rev) == (a if a == b else None)
        count += 1
    p = Evidence("close this","primary",rev,1,True,Intent("close","this"))
    for q in (replace(p,intent=Intent("close","tab")),replace(p,final=False),replace(p,revision=replace(rev,revision=1)),replace(p,intent=None)):
        assert arbitrate(p,q,rev) is None
        count += 1
    assert arbitrate(replace(p,intent=None),p,rev) is None
    assert arbitrate(replace(p,intent=replace(p.intent,polarity=False)),None,rev) is None
    assert arbitrate(p,None,replace(rev,cancellation_epoch=1)) is None
    assert evaluate(Expectation(False,None),None,[]) == "unverified"
    assert evaluate(Expectation(True,None),None,None) == "unverified"
    assert evaluate(Expectation(True,None),None,[]) == "pass"
    assert evaluate(Expectation(True,None),None,["unexpected effect"]) == "wrong"
    assert evaluate(Expectation(True,None),None,[],authorized=True) == "wrong"
    count += 8
    print(f"PASS isolated arbitration and effect oracle: {count} assertions")

if __name__ == "__main__":
    selftest()
