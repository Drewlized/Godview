"""Deterministic virtual-time tests for a proposed observer. No Windows authority."""
from dataclasses import dataclass, replace
from math import ceil
from statistics import median


@dataclass(frozen=True)
class Evidence:
    process_epoch: int = 1
    window: int = 2
    tab: str = "selected"
    generation: int = 3
    result_revision: int = 5
    result: str = '“C++” -3 café 北京'
    destination: str = "results"
    submits: int = 1


def observe(snapshot, hints, cancel=3000, fixed=False):
    # Subscription precedes initial read. Hints can wake a read, never certify it.
    initial = Evidence(result_revision=4, destination="form")
    fallback = set(range(0, 2501, 125))
    schedule = fallback if fixed else fallback.union(t for t in hints if 0 <= t <= 2500)
    for t in sorted(schedule):
        if t >= cancel:
            return 'cancelled', cancel
        try:
            live = snapshot(t)
        except TimeoutError:
            continue
        if not live.tab or (live.process_epoch, live.window, live.tab) != (
                initial.process_epoch, initial.window, initial.tab):
            return 'lost', t
        if live.submits != 1 or live.generation < initial.generation:
            return 'uncertain', t
        if (live.destination == 'results' and live.result == initial.result and
                (live.generation > initial.generation or live.result_revision > initial.result_revision)):
            return 'verified', t
    return 'uncertain', 2500


if __name__ == "__main__":
    good = Evidence()
    old = replace(good, result_revision=4)
    for change in (dict(tab=""), dict(window=4), dict(process_epoch=9), dict(tab="other"),
                   dict(generation=2), dict(result="C++"), dict(destination="wrong"),
                   dict(submits=2), dict(result_revision=4)):
        assert observe(lambda t: replace(good, **change), [1, 1, 15])[0] != 'verified'
    assert observe(lambda t: good, [5]) == ('verified', 0)
    assert observe(lambda t: old, [], 40) == ('cancelled', 40)
    assert observe(lambda t: replace(old, generation=4), []) == ('verified', 0)
    def delayed(t):
        if t == 0:
            raise TimeoutError()
        return old if t < 176 else good
    assert observe(delayed, [40, 40, 176]) == ('verified', 176)
    assert observe(delayed, []) == ('verified', 250)
    assert observe(delayed, [176], 176) == ('cancelled', 176)
    print('Observer model passed 15 controls')
    for fixed in (True, False):
        samples = []
        for i in range(24):
            delay = 13 + 37*i
            hints = [] if i%4==0 else [1, delay, delay]
            status, elapsed = observe(lambda t: old if t < delay else good, hints, fixed=fixed)
            assert status == 'verified' and elapsed >= delay
            samples.append(elapsed-delay)
        samples.sort()
        print('Simulated detection delay ms', 'poll' if fixed else 'hint+poll',
              median(samples), samples[ceil(.95*24)-1], samples[-1], max(samples))
