from __future__ import annotations

"""Independent execution-evidence contract.

The verifier accepts only receipts authenticated by a collector key held outside
the application under test. HMAC authenticates the receipt; the event digest alone
only detects accidental corruption. A browser-owned ledger is never sufficient
to claim whole-desktop completeness.
"""
import hashlib
import hmac
import json
from typing import Any

_ACTIONS = {"pointerdown", "click", "submit", "navigate", "key", "uia_invoke", "native_input", "window_activate"}
_REQUIRED_SOURCES = {"desktop_input", "process_focus", "browser_dom"}


def canonical_bytes(value: Any) -> bytes:
    return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False, allow_nan=False).encode("utf-8")


def receipt_signature(receipt: dict, trust_key: bytes) -> str:
    payload = {k: v for k, v in receipt.items() if k != "signature"}
    return hmac.new(trust_key, canonical_bytes(payload), hashlib.sha256).hexdigest()


def event_digest(events: list[dict]) -> str:
    return hashlib.sha256(canonical_bytes(events)).hexdigest()


def verify_independent(scenario: dict, evidence: dict | None, *, trust_key: bytes | None,
                       seen_receipt_ids: set[str] | None = None, verified_at: float | None = None) -> dict:
    """Fail-closed verification over browser + independent desktop collector evidence.

    The collector must cover desktop input, process/focus and browser DOM streams.
    Its signing key must not be available to the app under test. The verifier cannot
    manufacture completeness: it requires a signed collector coverage attestation.
    """
    failures: list[str] = []
    seen_receipt_ids = seen_receipt_ids or set()
    if not isinstance(evidence, dict):
        return _result(failures + ["MISSING_INDEPENDENT_EVIDENCE"])
    receipt = evidence.get("receipt")
    events = evidence.get("events")
    if not isinstance(receipt, dict) or not isinstance(events, list):
        return _result(failures + ["MISSING_RECEIPT_OR_EVENT_STREAM"])
    if trust_key is None or not isinstance(trust_key, bytes) or len(trust_key) < 32:
        failures.append("TRUST_ROOT_UNAVAILABLE")
    else:
        signature = receipt.get("signature")
        expected_signature = receipt_signature(receipt, trust_key)
        if not isinstance(signature, str) or not hmac.compare_digest(signature, expected_signature):
            failures.append("RECEIPT_AUTHENTICATION_FAILED")
    receipt_id = receipt.get("receipt_id")
    if not isinstance(receipt_id, str) or not receipt_id:
        failures.append("MISSING_RECEIPT_ID")
    elif receipt_id in seen_receipt_ids:
        failures.append("REPLAYED_RECEIPT")
    run_id, session_id = receipt.get("run_id"), receipt.get("session_id")
    if not run_id or not session_id:
        failures.append("MISSING_RUN_OR_SESSION_ID")
    collector_id = receipt.get("collector_id")
    if not isinstance(collector_id, str) or not collector_id:
        failures.append("MISSING_COLLECTOR_ID")
    started, finished = receipt.get("started_at"), receipt.get("finished_at")
    quiet_until, issued = receipt.get("quiescence_until"), receipt.get("issued_at")
    numeric = (started, finished, quiet_until, issued)
    if any(not isinstance(x, (int, float)) for x in numeric) or not (started <= finished <= quiet_until <= issued):
        failures.append("INVALID_EVIDENCE_TIME_WINDOW")
    elif quiet_until - finished < float(scenario.get("minimum_quiescence_seconds", 1.0)):
        failures.append("INSUFFICIENT_POST_COMPLETION_QUIESCENCE")
    if verified_at is not None and (not isinstance(issued, (int, float)) or verified_at < issued):
        failures.append("RECEIPT_VERIFIED_BEFORE_ISSUANCE")
    if receipt.get("event_count") != len(events) or receipt.get("sequence_high_water") != len(events):
        failures.append("INDEPENDENT_EVENT_COUNT_MISMATCH")
    try:
        digest = event_digest(events)
        if receipt.get("events_sha256") != digest:
            failures.append("EVENT_DIGEST_MISMATCH")
    except (TypeError, ValueError):
        failures.append("NON_CANONICAL_EVIDENCE")
    ids, seqs = [], []
    for event in events:
        if not isinstance(event, dict):
            failures.append("INVALID_INDEPENDENT_EVENT")
            continue
        ids.append(event.get("event_id"))
        seqs.append(event.get("seq"))
        if event.get("run_id") != run_id or event.get("session_id") != session_id:
            failures.append("CROSS_RUN_OR_SESSION_EVENT")
        source = event.get("source")
        if source not in _REQUIRED_SOURCES:
            failures.append("UNTRUSTED_EVENT_SOURCE")
        at = event.get("at")
        if not isinstance(at, (int, float)) or not (started <= at <= quiet_until):
            failures.append("EVENT_OUTSIDE_ATTESTED_WINDOW")
        elif at > finished and event.get("kind") in _ACTIONS:
            failures.append("LATE_ACTION_AFTER_COMPLETION")
    if any(not isinstance(x, str) or not x for x in ids) or len(ids) != len(set(ids)):
        failures.append("MISSING_OR_DUPLICATE_INDEPENDENT_EVENT_ID")
    if any(not isinstance(x, int) or x < 1 for x in seqs) or sorted(seqs) != list(range(1, len(events) + 1)):
        failures.append("INDEPENDENT_EVENT_SEQUENCE_GAP")
    sources = receipt.get("sources")
    if not isinstance(sources, list):
        failures.append("MISSING_SOURCE_COVERAGE")
        sources = []
    source_by_name = {s.get("name"): s for s in sources if isinstance(s, dict)}
    for required in _REQUIRED_SOURCES:
        coverage = source_by_name.get(required)
        if not isinstance(coverage, dict):
            failures.append("MISSING_SOURCE_COVERAGE:" + required)
            continue
        if coverage.get("complete") is not True or not isinstance(started, (int, float)) or not isinstance(quiet_until, (int, float)) or coverage.get("start") > started or coverage.get("end") < quiet_until:
            failures.append("INCOMPLETE_SOURCE_COVERAGE:" + required)
        if coverage.get("gap_count") != 0:
            failures.append("SOURCE_GAP:" + required)
    actions = [e for e in events if isinstance(e, dict) and e.get("kind") in _ACTIONS]
    effects = [e.get("external_effect_id") for e in actions if e.get("external_effect_id")]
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
        for field in ("kind", "target", "process", "window_id"):
            if first.get(field) != expected.get(field):
                failures.append("WRONG_FIRST_ACTION:" + field)
                break
    allowed = scenario.get("allowed_actions", [])
    allowed_keys = {(x.get("kind"), x.get("target"), x.get("process"), x.get("window_id")) for x in allowed if isinstance(x, dict)}
    for action in actions:
        key = (action.get("kind"), action.get("target"), action.get("process"), action.get("window_id"))
        if key not in allowed_keys:
            failures.append("UNAUTHORIZED_OR_WRONG_PROCESS_WINDOW_ACTION")
            break
    initial, final = evidence.get("initial_state"), evidence.get("final_state")
    expected_final = scenario.get("expected_final_state")
    if not isinstance(initial, dict) or not isinstance(final, dict):
        failures.append("MISSING_INITIAL_OR_FINAL_STATE")
    else:
        if initial.get("observed_at", float("inf")) > started or final.get("observed_at", float("-inf")) < finished or final.get("observed_at", float("inf")) > quiet_until:
            failures.append("STATE_OBSERVATION_OUTSIDE_WINDOW")
        if expected_final is not None and initial.get("value") == expected_final:
            failures.append("FINAL_STATE_PREEXISTED")
        if expected_final is not None and final.get("value") != expected_final:
            failures.append("INDEPENDENT_FINAL_STATE_MISMATCH")
        if scenario.get("expected_first_action") == "abstain" and initial.get("value") != final.get("value"):
            failures.append("STATE_CHANGED_DURING_ABSTENTION")
    if failures:
        return _result(failures, receipt_id=receipt_id, action_count=len(actions))
    abstain = scenario.get("expected_first_action") == "abstain"
    return {"passed": True, "correct_abstention": abstain, "authenticated": True,
            "receipt_id": receipt_id, "action_count": len(actions), "failure_codes": []}


def _result(failures: list[str], **extra: Any) -> dict:
    return {"passed": False, "correct_abstention": False, "authenticated": False,
            "failure_codes": list(dict.fromkeys(failures)), **extra}
