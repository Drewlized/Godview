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
    endpoint: str = ""
    loss_epoch: int = 0
    clock_mapping: int = 0
    context: int = 0
    authorization_epoch: int = 0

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

def evaluate(expected, actual, effects, local=False, internal=False, authorized=False, *, mapped=True):
    if expected.supported and effects is not None and tuple(effects) != expected.effects:
        return "wrong"
    if not expected.supported or effects is None or not mapped:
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

@dataclass(frozen=True)
class Grant:
    authority: Authority
    revision: Revision
    intent: Intent
    action_id: str
    expires_ns: int

@dataclass(frozen=True)
class Decision:
    primary: Evidence
    auxiliary: Evidence | None
    grant: Grant
    accepted_ns: int

class SimulatedDispatch:
    """Single serialized fake dispatch boundary. No platform or browser authority."""
    def __init__(self, current):
        from threading import Lock
        self.lock = Lock()
        self.current = current
        self.used = set()
        self.effects = []

    def replace(self, current):
        with self.lock:
            self.current = current

    def commit(self, primary, auxiliary, grant, now):
        # Caller supplies the independently authenticated grant and timed evidence.
        # Never infer a grant from agreement. Effects are recorded inside the lock.
        with self.lock:
            if not grant or not grant.action_id or grant.revision != self.current:
                return None
            if grant.action_id in self.used or not 0 < now <= grant.expires_ns:
                return None
            if primary.recognizer != "primary" or (auxiliary and auxiliary.recognizer != "auxiliary"):
                return None
            for e in (primary, auxiliary):
                if e and (not e.text.strip() or not 0 < e.timestamp_ns <= now or
                          e.confidence is not None and not 0 <= e.confidence <= 1):
                    return None
            intent = arbitrate(primary, auxiliary, self.current)
            if not intent or intent != grant.intent:
                return None
            # Explicitly supported typed routes. Unknown, compound and ambiguous
            # interpretations require independent resolution outside this fixture.
            routes = {
                Intent("pause", "godview", (), "playback"): Authority.PLAYBACK,
                Intent("cancel", self.current.task, (), "pending"): Authority.INTERNAL,
                Intent("revoke", self.current.task, (), "external"): Authority.REVOKE,
                Intent("cancel", self.current.task, (), "external"): Authority.EXTERNAL,
                Intent("close", "tab-7", (), "browser"): Authority.EXTERNAL,
                Intent("scroll", "tab-7", ("-2.5",), "browser"): Authority.EXTERNAL,
            }
            if routes.get(intent) != grant.authority:
                return None
            if grant.authority != Authority.PLAYBACK and auxiliary is None:
                return None
            self.used.add(grant.action_id)
            decision = Decision(primary, auxiliary, grant, now)
            self.effects.append(decision)
            return decision

def contract_tests():
    from dataclasses import replace
    rev = Revision("s", 1, "u", 2, "T", 0, "input", 1, 2, 3, 4)
    count = 0
    for intent, text, required in [
        (Intent("pause","godview",(),"playback"), "Pausa", Authority.PLAYBACK),
        (Intent("cancel","T",(),"pending"), "Cancel pending", Authority.INTERNAL),
        (Intent("revoke","T",(),"external"), "Revocar permiso", Authority.REVOKE),
        (Intent("cancel","T",(),"external"), "Cancel task", Authority.EXTERNAL),
        (Intent("close","tab-7",(),"browser"), "Mute. No, close tab seven", Authority.EXTERNAL),
        (Intent("scroll","tab-7",("-2.5",),"browser"), "Scroll −2,5 en la pestaña siete", Authority.EXTERNAL)
    ]:
        p = Evidence(text, "primary", rev, 8, True, intent)
        q = replace(p, recognizer="auxiliary",timestamp_ns=9)
        for authority in Authority:
            g = Grant(authority, rev, intent, "a", 12)
            d = SimulatedDispatch(rev)
            result = d.commit(p,q,g,10)
            assert bool(result) == (authority == required)
            assert not d.commit(p,q,g,11)
            assert len(d.effects) == int(authority == required)
            count += 3
        g = Grant(required, rev, intent, "a", 12)
        assert bool(SimulatedDispatch(rev).commit(p,None,g,10)) == (required == Authority.PLAYBACK)
        count += 1
        for field, value in vars(rev).items():
            d = SimulatedDispatch(rev)
            d.replace(replace(rev, **{field:value+1 if isinstance(value,int) else value+"2"}))
            assert not d.commit(p,q,g,10) and not d.effects
            count += 1
        for bad in (replace(p,final=False), replace(p,text=""), replace(p,timestamp_ns=11),
                    replace(p,intent=replace(intent,arguments=("+2.5",))),
                    replace(p,intent=replace(intent,polarity=False)), replace(p,confidence=float("nan"))):
            assert not SimulatedDispatch(rev).commit(bad,q,g,10)
            count += 1
        for unknown in ('"pause"', '¿Pausa?', 'no cierres', 'close and play', 'background', 'do not pause'):
            assert not SimulatedDispatch(rev).commit(replace(p,text=unknown,intent=None),q,g,10)
            count += 1
        assert not SimulatedDispatch(rev).commit(p,q,g,13)
        assert not SimulatedDispatch(rev).commit(p,q,None,10)
        count += 2
    assert evaluate(Expectation(True,None), None, [], mapped=False) == "unverified"
    assert evaluate(Expectation(True,None), None, ["wrong","correct"], mapped=False) == "wrong"
    print("PASS typed dispatch assertions", count+2)

if __name__ == "__main__":
    contract_tests()
    selftest()
