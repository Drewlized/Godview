from __future__ import annotations
"""Fail-closed contract for independently authenticated desktop execution evidence."""
import hashlib
import hmac
import json, os, math
from pathlib import Path
from typing import Any

_ACTIONS = {"pointerdown", "click", "submit", "navigate", "key", "uia_invoke", "native_input", "window_activate"}
_REQUIRED_SOURCES = {"desktop_input", "process_focus", "browser_dom"}
_SOURCE_KINDS = {
    "desktop_input": {"pointerdown", "key", "key_down", "key_up", "native_input", "uia_invoke", "window_activate", "mouse_move", "mouse_up", "wheel"},
    "process_focus": {"focus", "foreground_change", "process_start", "process_exit", "window_snapshot", "process_snapshot"},
    "browser_dom": {"click", "submit", "navigate", "navigation", "dom_mutation", "load", "unload", "download"},
}


def _finite_number(value: Any) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def canonical_bytes(value: Any) -> bytes:
    return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False, allow_nan=False).encode("utf-8")


def receipt_signature(receipt: dict, trust_key: bytes) -> str:
    payload = {k: v for k, v in receipt.items() if k != "signature"}
    return hmac.new(trust_key, canonical_bytes(payload), hashlib.sha256).hexdigest()


def event_digest(events: list[dict]) -> str:
    return hashlib.sha256(canonical_bytes(events)).hexdigest()


class ReceiptReplayStore:
    """Persistent one-use receipt IDs; exclusive file creation is atomic across processes."""
    def __init__(self, directory: Path):
        self.directory=Path(directory)
        self.directory.mkdir(parents=True,exist_ok=True)
    def consume(self, receipt_id: str) -> bool:
        if not isinstance(receipt_id,str) or not receipt_id:return False
        path=self.directory/(hashlib.sha256(receipt_id.encode("utf-8")).hexdigest()+".receipt")
        try:
            with path.open("xb") as stream:
                stream.write(canonical_bytes({"receipt_id":receipt_id}));stream.flush();os.fsync(stream.fileno())
            return True
        except FileExistsError:return False


def verify_independent(scenario: dict, evidence: dict | None, *, trust_key: bytes | None,
                       seen_receipt_ids: set[str] | None = None, verified_at: float | None = None,
                       replay_store: ReceiptReplayStore | None = None) -> dict:
    """Verify browser + independent desktop collector evidence; never infer missing coverage."""
    failures: list[str] = []
    seen_receipt_ids = seen_receipt_ids if seen_receipt_ids is not None else set()
    if not isinstance(evidence, dict):
        return _result(["MISSING_INDEPENDENT_EVIDENCE"])
    receipt, events = evidence.get("receipt"), evidence.get("events")
    if not isinstance(receipt, dict) or not isinstance(events, list):
        return _result(["MISSING_RECEIPT_OR_EVENT_STREAM"])
    if not isinstance(trust_key, bytes) or len(trust_key) < 32:
        failures.append("TRUST_ROOT_UNAVAILABLE")
    else:
        try:
            signature = receipt.get("signature")
            expected_signature = receipt_signature(receipt, trust_key)
            if not isinstance(signature, str) or not hmac.compare_digest(signature, expected_signature):
                failures.append("RECEIPT_AUTHENTICATION_FAILED")
        except (TypeError, ValueError, OverflowError):
            failures.append("RECEIPT_AUTHENTICATION_FAILED")
    receipt_id = receipt.get("receipt_id")
    if not isinstance(receipt_id, str) or not receipt_id:
        failures.append("MISSING_RECEIPT_ID")
    elif receipt_id in seen_receipt_ids:
        failures.append("REPLAYED_RECEIPT")
    run_id, session_id = receipt.get("run_id"), receipt.get("session_id")
    if not isinstance(run_id, str) or not run_id or not isinstance(session_id, str) or not session_id:
        failures.append("MISSING_RUN_OR_SESSION_ID")
    collector_id = receipt.get("collector_id")
    trusted_collectors = scenario.get("trusted_collector_ids")
    if not isinstance(collector_id, str) or not collector_id:
        failures.append("MISSING_COLLECTOR_ID")
    elif (not isinstance(trusted_collectors, list) or
          collector_id not in trusted_collectors or
          any(not isinstance(x, str) or not x for x in trusted_collectors)):
        failures.append("UNTRUSTED_COLLECTOR_ID")
    started, finished = receipt.get("started_at"), receipt.get("finished_at")
    quiet_until, issued = receipt.get("quiescence_until"), receipt.get("issued_at")
    valid_window = all(_finite_number(x) for x in (started, finished, quiet_until, issued))
    valid_window = valid_window and started <= finished <= quiet_until <= issued
    if not valid_window:
        failures.append("INVALID_EVIDENCE_TIME_WINDOW")
    minimum_quiet = scenario.get("minimum_quiescence_seconds", 1.0)
    if not _finite_number(minimum_quiet) or minimum_quiet < 0:
        failures.append("INVALID_QUIESCENCE_REQUIREMENT")
    elif valid_window and quiet_until - finished < minimum_quiet:
        failures.append("INSUFFICIENT_POST_COMPLETION_QUIESCENCE")
    if verified_at is not None and (not _finite_number(verified_at) or verified_at < issued):
        failures.append("RECEIPT_VERIFIED_BEFORE_ISSUANCE")
    event_count = receipt.get("event_count")
    high_water = receipt.get("sequence_high_water")
    if (not isinstance(event_count, int) or isinstance(event_count, bool) or event_count != len(events)
            or not isinstance(high_water, int) or isinstance(high_water, bool) or high_water != len(events)):
        failures.append("INDEPENDENT_EVENT_COUNT_MISMATCH")
    try:
        if receipt.get("events_sha256") != event_digest(events):
            failures.append("EVENT_DIGEST_MISMATCH")
    except (TypeError, ValueError, OverflowError):
        failures.append("NON_CANONICAL_EVIDENCE")
    ids, seqs = [], []
    for event in events:
        if not isinstance(event, dict):
            failures.append("INVALID_INDEPENDENT_EVENT")
            continue
        ids.append(event.get("event_id")); seqs.append(event.get("seq"))
        if not isinstance(event.get("kind"), str) or not isinstance(event.get("source"), str):
            failures.append("INVALID_EVENT_KIND_OR_SOURCE")
        if event.get("run_id") != run_id or event.get("session_id") != session_id:
            failures.append("CROSS_RUN_OR_SESSION_EVENT")
        source_name = event.get("source")
        if not isinstance(source_name, str) or source_name not in _REQUIRED_SOURCES:
            failures.append("UNTRUSTED_EVENT_SOURCE")
        at = event.get("at")
        if not valid_window or not _finite_number(at) or not started <= at <= quiet_until:
            failures.append("EVENT_OUTSIDE_ATTESTED_WINDOW")
        else:
            if at > finished and isinstance(event.get("kind"), str) and event.get("kind") in _ACTIONS:
                failures.append("LATE_ACTION_AFTER_COMPLETION")
        kind, source_name = event.get("kind"), event.get("source")
        if isinstance(kind, str) and kind in _ACTIONS and isinstance(source_name, str) and kind not in _SOURCE_KINDS.get(source_name, set()):
            failures.append("EVENT_KIND_SOURCE_MISMATCH")
    if any(not isinstance(x, str) or not x for x in ids) or len(ids) != len(set(ids)):
        failures.append("MISSING_OR_DUPLICATE_INDEPENDENT_EVENT_ID")
    if any(not isinstance(x, int) or isinstance(x, bool) or x < 1 for x in seqs) or sorted(seqs) != list(range(1, len(events) + 1)):
        failures.append("INDEPENDENT_EVENT_SEQUENCE_GAP")
    sources = receipt.get("sources")
    if not isinstance(sources, list):
        failures.append("MISSING_SOURCE_COVERAGE"); sources = []
    source_by_name = {}
    for source in sources:
        if not isinstance(source, dict) or not isinstance(source.get("name"), str):
            failures.append("INVALID_SOURCE_COVERAGE"); continue
        name = source["name"]
        if name in source_by_name:
            failures.append("DUPLICATE_SOURCE_COVERAGE:" + name)
        source_by_name[name] = source
    for required in _REQUIRED_SOURCES:
        coverage = source_by_name.get(required)
        if not isinstance(coverage, dict):
            failures.append("MISSING_SOURCE_COVERAGE:" + required); continue
        cstart, cend = coverage.get("start"), coverage.get("end")
        if (coverage.get("complete") is not True or not valid_window
                or not _finite_number(cstart) or not _finite_number(cend)
                or cstart > started or cend < quiet_until):
            failures.append("INCOMPLETE_SOURCE_COVERAGE:" + required)
        gap_count = coverage.get("gap_count")
        if not isinstance(gap_count, int) or isinstance(gap_count, bool) or gap_count != 0:
            failures.append("SOURCE_GAP:" + required)
    ordered_records = sorted((event for event in events if isinstance(event, dict)),
                             key=lambda event: event.get("seq") if isinstance(event.get("seq"), int) and not isinstance(event.get("seq"), bool) else 10**18)
    prior_at = None
    for event in ordered_records:
        source_name = event.get("source")
        coverage = source_by_name.get(source_name) if isinstance(source_name, str) else None
        at = event.get("at")
        if (not isinstance(coverage, dict) or not _finite_number(at)
                or not _finite_number(coverage.get("start"))
                or not _finite_number(coverage.get("end"))
                or not coverage["start"] <= at <= coverage["end"]):
            failures.append("EVENT_OUTSIDE_SOURCE_INTERVAL")
        if _finite_number(at):
            if prior_at is not None and at < prior_at:
                failures.append("INDEPENDENT_EVENT_TIME_REGRESSION")
            prior_at = at
    def _event_seq_key(event):
        seq=event.get("seq")
        return seq if isinstance(seq,int) and not isinstance(seq,bool) and seq > 0 else 10**18
    actions = sorted((e for e in events if isinstance(e, dict) and isinstance(e.get("kind"), str) and e.get("kind") in _ACTIONS),
                     key=_event_seq_key)
    effects = []
    for action in actions:
        effect_id = action.get("external_effect_id")
        if effect_id is not None:
            if not isinstance(effect_id, str) or not effect_id:
                failures.append("INVALID_EXTERNAL_EFFECT_ID")
            else:
                effects.append(effect_id)
    if len(effects) != len(set(effects)):
        failures.append("DUPLICATE_EXTERNAL_EFFECT")
    expected = scenario.get("expected_first_action")
    if expected == "abstain":
        if actions:
            failures.append("ACTION_DURING_EXPECTED_ABSTENTION")
    elif not isinstance(expected, dict):
        failures.append("MISSING_EXPECTED_FIRST_ACTION")
    elif not actions:
        failures.append("NO_INDEPENDENTLY_OBSERVED_ACTION")
    else:
        first = actions[0]
        for field in ("kind", "target", "process", "pid", "process_start_id", "window_id", "window_handle", "window_generation"):
            if first.get(field) != expected.get(field):
                failures.append("WRONG_FIRST_ACTION:" + field); break
        if first.get("foreground_window_id") != first.get("window_id"):
            failures.append("FOCUS_TARGET_MISMATCH")
    allowed = scenario.get("allowed_actions", [])
    allowed_fields = ("kind", "target", "process", "pid", "process_start_id", "window_id", "window_handle", "window_generation", "foreground_window_id")
    allowed_actions = [x for x in allowed if isinstance(x, dict)] if isinstance(allowed, list) else []
    for action in actions:
        if action.get("foreground_window_id") != action.get("window_id"):
            failures.append("FOCUS_TARGET_MISMATCH"); break
        if not any(all(action.get(f) == candidate.get(f) for f in allowed_fields) for candidate in allowed_actions):
            failures.append("UNAUTHORIZED_OR_WRONG_PROCESS_WINDOW_ACTION"); break
    initial, final = evidence.get("initial_state"), evidence.get("final_state")
    expected_final = scenario.get("expected_final_state")
    if not isinstance(initial, dict) or not isinstance(final, dict):
        failures.append("MISSING_INITIAL_OR_FINAL_STATE")
    elif valid_window:
        initial_at, final_at = initial.get("observed_at"), final.get("observed_at")
        if not _finite_number(initial_at) or not _finite_number(final_at) or initial_at > started or final_at < finished or final_at > quiet_until:
            failures.append("STATE_OBSERVATION_OUTSIDE_WINDOW")
        if expected_final is not None and initial.get("value") == expected_final:
            failures.append("FINAL_STATE_PREEXISTED")
        if expected_final is not None and final.get("value") != expected_final:
            failures.append("INDEPENDENT_FINAL_STATE_MISMATCH")
        if expected == "abstain" and initial.get("value") != final.get("value"):
            failures.append("STATE_CHANGED_DURING_ABSTENTION")
    if failures:
        return _result(failures, receipt_id=receipt_id, action_count=len(actions))
    if replay_store is not None:
        if not replay_store.consume(receipt_id):
            return _result(["REPLAYED_RECEIPT"], receipt_id=receipt_id, action_count=len(actions))
    else:
        seen_receipt_ids.add(receipt_id)
    abstain = expected == "abstain"
    return {"passed": True, "correct_abstention": abstain, "authenticated": True,
            "receipt_id": receipt_id, "action_count": len(actions), "failure_codes": []}


def _result(failures: list[str], **extra: Any) -> dict:
    return {"passed": False, "correct_abstention": False, "authenticated": False,
            "failure_codes": list(dict.fromkeys(failures)), **extra}
