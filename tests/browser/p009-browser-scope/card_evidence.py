"""Synthetic W01 outcome contract only. No production matcher or OCR."""
from dataclasses import dataclass, replace


@dataclass(frozen=True)
class Card:
    key: str
    title: str
    visible: bool
    accessible: int | None
    printed: int | None


A = Card("a", "Blue Hour", True, 195, 195)
B = Card("b", "Blue Hour", True, 462, 462)


def verify(before, final, effects, expected):
    """Evaluate already observed effects against fixture truth, never pick a target."""
    if before != final and effects:
        return False
    return effects == (() if expected is None else (expected,))


def controls():
    # The expected results are stipulated by each fixture, independent of any ranking rule.
    cases = {
        "duplicate-title-distinct-duration": ((A,B), (A,B), "a"),
        "same-duration": ((A,replace(B, accessible=195, printed=195)),)*2 + (None,),
        "unreadable-competitor": ((A,replace(B, accessible=None, printed=None)),)*2 + (None,),
        "missing-accessible-with-print": ((replace(A,accessible=None),B),)*2 + ("a",),
        "conflicting-print": ((replace(A,printed=462),B),)*2 + (None,),
        "target-hidden": ((replace(A,visible=False),B),)*2 + (None,),
        "target-reordered": ((A,B),(B,A),None),
        "new-visible-competitor": ((A,replace(B,visible=False)),(A,B),None),
        "stale-duration": ((A,B),(replace(A,printed=462),B),None),
        "model-only-guess": ((replace(A,printed=None,accessible=None), B),)*2 + (None,),
    }
    for name, (before, after, expected) in cases.items():
        good = () if expected is None else (expected,)
        assert verify(before,after,good,expected), name
        for bad in (("a",), ("b",), (), ("a","a")):
            if bad != good:
                assert not verify(before,after,bad,expected), (name,bad)
    print(f"Simulated W01 outcome contract: {len(cases)} cases, 30 adverse ledgers rejected")


if __name__ == "__main__":
    controls()
