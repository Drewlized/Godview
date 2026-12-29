from __future__ import annotations

"""Pure, synthetic-testable core for the future isolated Windows evidence collector.

This module deliberately contains no desktop hooks, keyboard capture, clipboard
access, or production dispatch. Native adapters must feed it bounded metadata.
"""
from dataclasses import dataclass
from collections import deque
from threading import Lock
import hashlib
import json
import re
import math
from typing import Any


_SHA256 = re.compile(r"^[0-9a-f]{64}$")
_MAX_METADATA_FIELDS = 64
_MAX_GAP_RECORDS = 4096
_MAX_EVENTS_PER_DIGEST = 100_000
_MAX_CANONICAL_BYTES = 16 * 1024 * 1024
_FORBIDDEN_PAYLOAD_KEYS = {
    "text", "typed_text", "keystroke_text", "clipboard", "clipboard_text",
    "password", "credential", "secret", "document_content", "page_content",
}


def _nonempty(value: Any) -> bool:
    return isinstance(value, str) and bool(value.strip())


@dataclass(frozen=True)
class ProcessIdentity:
    run_id: str
    pid: int
    creation_qpc: int
    image_path: str
    image_sha256: str

    def __post_init__(self):
        if not _nonempty(self.run_id) or not isinstance(self.pid, int) or isinstance(self.pid, bool) or self.pid <= 0:
            raise ValueError("invalid run-scoped process identity")
        if not isinstance(self.creation_qpc, int) or isinstance(self.creation_qpc, bool) or self.creation_qpc <= 0:
            raise ValueError("invalid process creation timestamp")
        if not _nonempty(self.image_path) or not isinstance(self.image_sha256, str) or not _SHA256.fullmatch(self.image_sha256):
            raise ValueError("process image path and SHA-256 are required")


@dataclass(frozen=True)
class WindowIdentity:
    run_id: str
    hwnd: int
    process: ProcessIdentity
    generation: int
    created_qpc: int

    def __post_init__(self):
        if self.run_id != self.process.run_id:
            raise ValueError("cross-run window/process identity")
        if not isinstance(self.hwnd, int) or isinstance(self.hwnd, bool) or self.hwnd <= 0:
            raise ValueError("invalid window handle")
        if not isinstance(self.generation, int) or isinstance(self.generation, bool) or self.generation < 1:
            raise ValueError("invalid window generation")
        if not isinstance(self.created_qpc, int) or isinstance(self.created_qpc, bool) or self.created_qpc <= 0:
            raise ValueError("invalid window creation timestamp")


class WindowIdentityRegistry:
    """Tracks HWND generations so handle reuse cannot alias an earlier window."""
    def __init__(self):
        self._generation: dict[tuple[str, int], int] = {}
        self._active: dict[tuple[str, int], WindowIdentity] = {}

    def create(self, run_id: str, hwnd: int, process: ProcessIdentity, qpc: int) -> WindowIdentity:
        key = (run_id, hwnd)
        if key in self._active:
            raise ValueError("window handle already active")
        generation = self._generation.get(key, 0) + 1
        identity = WindowIdentity(run_id, hwnd, process, generation, qpc)
        self._generation[key] = generation
        self._active[key] = identity
        return identity

    def destroy(self, identity: WindowIdentity) -> None:
        key = (identity.run_id, identity.hwnd)
        if self._active.get(key) != identity:
            raise ValueError("stale or reused window identity")
        del self._active[key]



@dataclass(frozen=True)
class CollectorSessionIdentity:
    run_id: str
    collector_id: str
    session_id: str
    generation: int
    started_qpc: int
    previous_receipt_digest: str | None


class CollectorSessionRegistry:
    """Synthetic restart chain: every collector restart gets a fresh session nonce."""
    def __init__(self):
        self._generation: dict[tuple[str, str], int] = {}
        self._last_started_qpc: dict[tuple[str, str], int] = {}
        self._last_receipt_digest: dict[tuple[str, str], str] = {}
        self._used_sessions: set[tuple[str, str, str]] = set()
        self._active: dict[tuple[str, str], CollectorSessionIdentity] = {}

    def start(self, run_id: str, collector_id: str, session_id: str, qpc: int) -> CollectorSessionIdentity:
        if not all(_nonempty(x) and x.isascii() for x in (run_id, collector_id, session_id)):
            raise ValueError("collector session identifiers must be nonempty ASCII tokens")
        if not isinstance(qpc, int) or isinstance(qpc, bool) or qpc <= 0:
            raise ValueError("invalid collector session QPC")
        key = (run_id, collector_id)
        session_key = (run_id, collector_id, session_id)
        if key in self._active or session_key in self._used_sessions:
            raise ValueError("collector session already active or nonce reused")
        prior_qpc = self._last_started_qpc.get(key, 0)
        if qpc <= prior_qpc:
            raise ValueError("collector restart QPC did not advance")
        generation = self._generation.get(key, 0) + 1
        identity = CollectorSessionIdentity(run_id, collector_id, session_id, generation, qpc,
                                            self._last_receipt_digest.get(key))
        self._generation[key] = generation
        self._last_started_qpc[key] = qpc
        self._used_sessions.add(session_key)
        self._active[key] = identity
        return identity

    def stop(self, identity: CollectorSessionIdentity, final_receipt_digest: str) -> None:
        key = (identity.run_id, identity.collector_id)
        if self._active.get(key) != identity or not isinstance(final_receipt_digest, str) or not _SHA256.fullmatch(final_receipt_digest):
            raise ValueError("stale session or invalid final receipt digest")
        self._last_receipt_digest[key] = final_receipt_digest
        del self._active[key]

@dataclass(frozen=True)
class ClockEstimate:
    utc_ns: int
    uncertainty_ns: int


@dataclass(frozen=True)
class QpcUtcAnchor:
    qpc_midpoint: int
    utc_midpoint_ns: int
    frequency: int
    uncertainty_ns: int
    drift_ppm_bound: int

    @classmethod
    def bracketed(cls, qpc_before: int, utc_midpoint_ns: int, qpc_after: int, frequency: int,
                  drift_ppm_bound: int) -> "QpcUtcAnchor":
        if any(not isinstance(x, int) or isinstance(x, bool) for x in (qpc_before, utc_midpoint_ns, qpc_after, frequency, drift_ppm_bound)):
            raise ValueError("clock anchor values must be integers")
        if qpc_before <= 0 or qpc_after < qpc_before or utc_midpoint_ns <= 0 or frequency <= 0 or drift_ppm_bound < 0:
            raise ValueError("invalid clock anchor")
        midpoint = (qpc_before + qpc_after) // 2
        # Half the bracketing interval plus one QPC tick is a conservative
        # minimum uncertainty; it is not a guarantee against later clock drift.
        uncertainty = ((qpc_after - qpc_before + 1) * 1_000_000_000 + 2 * frequency - 1) // (2 * frequency)
        return cls(midpoint, utc_midpoint_ns, frequency, uncertainty, drift_ppm_bound)

    def convert(self, qpc: int) -> ClockEstimate:
        if not isinstance(qpc, int) or isinstance(qpc, bool):
            raise ValueError("QPC value must be an integer")
        delta = qpc - self.qpc_midpoint
        utc = self.utc_midpoint_ns + (delta * 1_000_000_000) // self.frequency
        # Convert QPC ticks to elapsed nanoseconds before applying ppm.
        # Applying ppm directly to raw ticks is dimensionally incorrect.
        elapsed_ns = (abs(delta) * 1_000_000_000 + self.frequency - 1) // self.frequency
        drift_margin = (elapsed_ns * self.drift_ppm_bound + 999_999) // 1_000_000
        return ClockEstimate(utc, self.uncertainty_ns + drift_margin + 1)

    @staticmethod
    def definitely_before(left: ClockEstimate, right: ClockEstimate) -> bool:
        return left.utc_ns + left.uncertainty_ns < right.utc_ns - right.uncertainty_ns


class SourceCoverage:
    """Explicit source interval and loss accounting; unknown is never complete."""
    def __init__(self, name: str):
        if not _nonempty(name):
            raise ValueError("source name required")
        self.name = name
        self.started_qpc: int | None = None
        self.ended_qpc: int | None = None
        self.event_count = 0
        self.last_event_qpc: int | None = None
        self.lost_events = 0
        self.gaps: list[str] = []

    def start(self, qpc: int) -> None:
        if self.started_qpc is not None or not isinstance(qpc, int) or isinstance(qpc, bool) or qpc <= 0:
            raise ValueError("invalid or repeated source start")
        self.started_qpc = qpc

    def record(self, qpc: int) -> None:
        if (self.started_qpc is None or self.ended_qpc is not None
                or not isinstance(qpc, int) or isinstance(qpc, bool) or qpc < self.started_qpc
                or (self.last_event_qpc is not None and qpc < self.last_event_qpc)):
            raise ValueError("event outside or out of order within active source interval")
        if self.event_count >= 1_000_000:
            raise ValueError("source event count exceeds run bound")
        self.event_count += 1
        self.last_event_qpc = qpc

    def mark_loss(self, reason: str, lost_events: int = 1) -> None:
        if not _nonempty(reason) or not isinstance(lost_events, int) or isinstance(lost_events, bool) or lost_events < 1:
            raise ValueError("invalid source loss record")
        if len(reason) > 128 or len(self.gaps) >= _MAX_GAP_RECORDS:
            raise ValueError("source loss ledger exceeds bound")
        if self.lost_events + lost_events > 2**63 - 1:
            raise ValueError("source loss count exceeds bound")
        self.gaps.append(reason)
        self.lost_events += lost_events

    def stop(self, qpc: int) -> None:
        if (self.started_qpc is None or self.ended_qpc is not None
                or not isinstance(qpc, int) or isinstance(qpc, bool) or qpc < self.started_qpc
                or (self.last_event_qpc is not None and qpc < self.last_event_qpc)):
            raise ValueError("invalid source stop")
        self.ended_qpc = qpc

    def covers(self, start_qpc: int, end_qpc: int) -> bool:
        return (self.started_qpc is not None and self.ended_qpc is not None
                and self.started_qpc <= start_qpc and self.ended_qpc >= end_qpc
                and self.lost_events == 0 and not self.gaps)


class BoundedEventQueue:
    """Thread-safe bounded metadata queue; overflow is explicit source loss."""
    def __init__(self, capacity: int, coverage: SourceCoverage):
        if (not isinstance(capacity, int) or isinstance(capacity, bool)
                or capacity < 1 or capacity > 65_536):
            raise ValueError("event queue capacity outside supported bound")
        if not isinstance(coverage, SourceCoverage):
            raise ValueError("event queue requires source coverage ledger")
        self.capacity = capacity
        self.coverage = coverage
        self._items: deque[dict[str, Any]] = deque()
        self._lock = Lock()
        self.dropped_events = 0

    def offer(self, event: dict[str, Any], qpc: int) -> bool:
        if not isinstance(event, dict):
            raise ValueError("event queue accepts metadata objects only")
        validate_bounded_metadata(event)
        with self._lock:
            if len(self._items) >= self.capacity:
                self.coverage.mark_loss("EVENT_QUEUE_OVERFLOW", 1)
                self.dropped_events += 1
                return False
            self.coverage.record(qpc)
            self._items.append(dict(event))
            return True

    def drain(self, max_items: int | None = None) -> list[dict[str, Any]]:
        if (max_items is not None and
                (not isinstance(max_items, int) or isinstance(max_items, bool) or max_items < 0)):
            raise ValueError("invalid event queue drain limit")
        with self._lock:
            count = len(self._items) if max_items is None else min(max_items, len(self._items))
            return [self._items.popleft() for _ in range(count)]

    @property
    def queued_count(self) -> int:
        with self._lock:
            return len(self._items)


class CancellationFence:
    """Rejects new actions after cancellation and all events after final receipt."""
    def __init__(self):
        self.cancel_sequence: int | None = None
        self.final_sequence: int | None = None

    def cancel(self, sequence: int) -> None:
        if not isinstance(sequence, int) or isinstance(sequence, bool) or sequence < 1:
            raise ValueError("invalid cancellation sequence")
        if self.cancel_sequence is not None:
            raise ValueError("cancellation already fenced")
        self.cancel_sequence = sequence

    def finalize(self, sequence: int) -> None:
        if not isinstance(sequence, int) or isinstance(sequence, bool) or sequence < 1:
            raise ValueError("invalid final sequence")
        if self.final_sequence is not None or (self.cancel_sequence is not None and sequence < self.cancel_sequence):
            raise ValueError("invalid finalization order")
        self.final_sequence = sequence

    def permits_action(self, sequence: int) -> bool:
        if not isinstance(sequence, int) or isinstance(sequence, bool) or sequence < 1:
            return False
        return ((self.cancel_sequence is None or sequence < self.cancel_sequence)
                and (self.final_sequence is None or sequence <= self.final_sequence))

    def permits_observation(self, sequence: int) -> bool:
        return (isinstance(sequence, int) and not isinstance(sequence, bool) and sequence >= 1
                and (self.final_sequence is None or sequence <= self.final_sequence))


def validate_bounded_metadata(payload: dict[str, Any]) -> None:
    """Reject obvious personal-content fields before any event is journaled."""
    if not isinstance(payload, dict):
        raise ValueError("metadata payload must be an object")
    if len(payload) > _MAX_METADATA_FIELDS:
        raise ValueError("metadata field count exceeds bound")
    for key, value in payload.items():
        if (not isinstance(key, str) or not key.isascii() or not key
                or len(key) > 64 or key.casefold() in _FORBIDDEN_PAYLOAD_KEYS):
            raise ValueError("invalid or sensitive metadata field")
        if isinstance(value, str) and (len(value) > 1024 or not value.isprintable()):
            raise ValueError("metadata value exceeds bound or contains controls")
        if isinstance(value, int) and not isinstance(value, bool) and not -(2**63) <= value < 2**63:
            raise ValueError("metadata integer exceeds bound")
        if isinstance(value, float) and not math.isfinite(value):
            raise ValueError("metadata number must be finite")
        if not (value is None or isinstance(value, (str, int, float, bool))):
            raise ValueError("nested or binary payloads are forbidden")


def canonical_event_digest(events: list[dict[str, Any]]) -> str:
    if not isinstance(events, list) or len(events) > _MAX_EVENTS_PER_DIGEST:
        raise ValueError("event ledger exceeds count bound")
    for event in events:
        validate_bounded_metadata(event)
    encoded = json.dumps(events, sort_keys=True, separators=(",", ":"), ensure_ascii=False, allow_nan=False).encode("utf-8")
    if len(encoded) > _MAX_CANONICAL_BYTES:
        raise ValueError("canonical event ledger exceeds byte bound")
    return hashlib.sha256(encoded).hexdigest()
