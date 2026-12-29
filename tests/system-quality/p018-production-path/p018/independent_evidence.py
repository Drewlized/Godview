from __future__ import annotations
"""Fail-closed contract for independently authenticated desktop execution evidence."""
import hashlib
import hmac
import json, os, math, re
from pathlib import Path
from typing import Any

_ACTIONS = {"pointerdown", "click", "submit", "navigate", "key", "uia_invoke", "native_input", "window_activate"}
_REQUIRED_SOURCES = {"desktop_input", "process_focus", "browser_dom"}
_SOURCE_KINDS = {
    "desktop_input": {"pointerdown", "key", "key_down", "key_up", "native_input", "uia_invoke", "window_activate", "mouse_move", "mouse_up", "wheel"},
    "process_focus": {"focus", "foreground_change", "process_start", "process_exit", "window_snapshot", "process_snapshot"},
    "browser_dom": {"click", "submit", "navigate", "navigation", "dom_mutation", "load", "unload", "download"},
}
_PHYSICAL_INPUT_KINDS = _SOURCE_KINDS["desktop_input"]


def _finite_number(value: Any) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


_EFFECT_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$", re.ASCII)


def _valid_effect_identity(value: Any) -> bool:
    # Opaque identifiers are protocol tokens, not display text. Restrict them
    # to a canonical ASCII alphabet to reject NFC/NFKC, bidi, homoglyph and
    # invisible-character ambiguity before serialization or attribution.
    return isinstance(value, str) and _EFFECT_ID.fullmatch(value) is not None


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
    # Validate all effect/occurrence/observer identities before canonical
    # serialization, event hashing, role classification or any map lookup.
    for event in events:
        if not isinstance(event, dict):
            continue
        is_effect_observation = event.get("event_role") == "external_effect_observation"
        if "external_effect_id" in event or is_effect_observation:
            if not _valid_effect_identity(event.get("external_effect_id")):
                failures.append("INVALID_EXTERNAL_EFFECT_ID")
        if "effect_instance_id" in event or is_effect_observation:
            if not _valid_effect_identity(event.get("effect_instance_id")):
                failures.append("MISSING_OR_INVALID_EFFECT_INSTANCE_ID")
        if "observer_id" in event or is_effect_observation:
            if not _valid_effect_identity(event.get("observer_id")):
                failures.append("MISSING_OR_INVALID_EFFECT_OBSERVER_ID")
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
            if at > finished and ((isinstance(event.get("kind"), str) and event.get("kind") in _ACTIONS) or (isinstance(event.get("event_role"), str) and event.get("event_role") in {"physical_input", "logical_action", "dispatch_attempt"})):
                failures.append("LATE_ACTION_AFTER_COMPLETION")
        kind, source_name = event.get("kind"), event.get("source")
        if isinstance(kind, str) and kind in _ACTIONS and isinstance(source_name, str) and kind not in _SOURCE_KINDS.get(source_name, set()):
            failures.append("EVENT_KIND_SOURCE_MISMATCH")
        if isinstance(kind, str) and kind in _PHYSICAL_INPUT_KINDS and source_name != "desktop_input":
            failures.append("EVENT_KIND_SOURCE_MISMATCH")
        if event.get("event_role") == "physical_input":
            if source_name != "desktop_input":
                failures.append("PHYSICAL_INPUT_SOURCE_MISMATCH")
            if not isinstance(kind, str) or kind not in _PHYSICAL_INPUT_KINDS:
                failures.append("INVALID_PHYSICAL_INPUT_KIND")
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
    actions = sorted((e for e in events if isinstance(e, dict) and isinstance(e.get("kind"), str)
                      and (e.get("kind") in _ACTIONS or e.get("kind") in _PHYSICAL_INPUT_KINDS or e.get("event_role") == "physical_input")),
                     key=_event_seq_key)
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

    contract = scenario.get("acceptance_contract")
    if not isinstance(contract, dict):
        failures.append("MISSING_ACCEPTANCE_CONTRACT")
        contract = {}
    mode = contract.get("mode")
    if not isinstance(mode, str) or mode not in {"transition", "abstention", "already_satisfied_noop"}:
        failures.append("INVALID_ACCEPTANCE_MODE")
        mode = None
    count_fields = ("expected_physical_inputs", "expected_logical_actions",
                    "expected_dispatch_attempts", "expected_external_effects")
    expected_counts = {}
    for field in count_fields:
        value = contract.get(field)
        if not isinstance(value, int) or isinstance(value, bool) or value < 0:
            failures.append("INVALID_ACCEPTANCE_COUNT:" + field)
        else:
            expected_counts[field] = value

    role_events = [e for e in events if isinstance(e, dict)]
    physical_inputs = [e for e in role_events if e.get("event_role") == "physical_input"]
    logical_actions = [e for e in role_events if e.get("event_role") == "logical_action"]
    dispatches = [e for e in role_events if e.get("event_role") == "dispatch_attempt"]
    cancellations = [e for e in role_events if e.get("event_role") == "cancellation"]
    effect_observations = [e for e in role_events if e.get("event_role") == "external_effect_observation"]
    recognized_roles = {"physical_input", "logical_action", "dispatch_attempt",
                        "cancellation", "external_effect_observation", "state_observation"}
    for event in role_events:
        role = event.get("event_role")
        if role is not None and (not isinstance(role, str) or role not in recognized_roles):
            failures.append("INVALID_EVENT_ROLE")
        if isinstance(role, str) and role in {"logical_action", "dispatch_attempt", "cancellation"}:
            if not isinstance(event.get("action_id"), str) or not event.get("action_id"):
                failures.append("MISSING_ACTION_OR_DISPATCH_ID")
            if role == "dispatch_attempt" and (not isinstance(event.get("dispatch_id"), str) or not event.get("dispatch_id")):
                failures.append("MISSING_ACTION_OR_DISPATCH_ID")
        if role == "physical_input" and (not isinstance(event.get("action_id"), str) or not event.get("action_id")):
            failures.append("PHYSICAL_INPUT_MISSING_ACTION_ATTRIBUTION")
    for dispatch in dispatches:
        action_id = dispatch.get("action_id")
        if any(c.get("action_id") == action_id and _event_seq_key(c) < _event_seq_key(dispatch) for c in cancellations):
            failures.append("DISPATCH_AFTER_CANCELLATION")
    for action in logical_actions:
        action_id = action.get("action_id")
        if any(c.get("action_id") == action_id and _event_seq_key(c) < _event_seq_key(action) for c in cancellations):
            failures.append("ACTION_AFTER_CANCELLATION")

    effects_by_id = {}
    effects_by_instance = {}
    for observation in effect_observations:
        if "external_effect_id" not in observation:
            failures.append("MISSING_REQUIRED_EFFECT_ATTRIBUTION")
            continue
        effect_id = observation.get("external_effect_id")
        if not _valid_effect_identity(effect_id):
            failures.append("INVALID_EXTERNAL_EFFECT_ID")
            continue
        instance_id = observation.get("effect_instance_id")
        if not _valid_effect_identity(instance_id):
            failures.append("MISSING_OR_INVALID_EFFECT_INSTANCE_ID")
            continue
        observer_id = observation.get("observer_id")
        if not _valid_effect_identity(observer_id):
            failures.append("MISSING_OR_INVALID_EFFECT_OBSERVER_ID")
            continue
        if observer_id != collector_id:
            # A single-collector HMAC receipt cannot authenticate a second
            # observer. Matching opaque IDs are not physical-correlation proof.
            failures.append("UNSUPPORTED_MULTI_OBSERVER_CORRELATION")
            continue
        fingerprint = (instance_id, observation.get("effect_type"), observation.get("effect_key"),
                       observation.get("task_generation"), observation.get("action_id"))
        if (not isinstance(fingerprint[1], str) or not fingerprint[1]
                or not isinstance(fingerprint[2], str) or not fingerprint[2]
                or not isinstance(fingerprint[3], str) or not fingerprint[3]):
            failures.append("INCOMPLETE_EFFECT_IDENTITY")
            continue
        if not isinstance(fingerprint[4], str) or not fingerprint[4]:
            failures.append("MISSING_EFFECT_ACTION_ATTRIBUTION")
            continue
        prior = effects_by_id.get(effect_id)
        if prior is not None and prior != fingerprint:
            failures.append("CONFLICTING_DUPLICATE_EFFECT_OBSERVATION")
        else:
            # The instance ID must also agree across collectors; this distinguishes
            # two real effects that accidentally reuse one external_effect_id.
            prior_instance = effects_by_instance.get(instance_id)
            identity = (effect_id, fingerprint)
            if prior_instance is not None and prior_instance != identity:
                failures.append("CONFLICTING_EFFECT_INSTANCE_ID")
            else:
                effects_by_id[effect_id] = fingerprint
                effects_by_instance[instance_id] = identity
    effect_count = len(effects_by_id)
    expected_effects = contract.get("expected_effects")
    if not isinstance(expected_effects, list):
        failures.append("MISSING_EXPECTED_EFFECTS")
        expected_effects = []
    expected_effect_keys = []
    for expected_effect in expected_effects:
        if (not isinstance(expected_effect, dict)
                or not isinstance(expected_effect.get("effect_type"), str)
                or not expected_effect.get("effect_type")
                or not isinstance(expected_effect.get("effect_key"), str)
                or not expected_effect.get("effect_key")):
            failures.append("INVALID_EXPECTED_EFFECT")
        else:
            expected_effect_keys.append((expected_effect["effect_type"], expected_effect["effect_key"]))
    observed_effect_keys = [(fingerprint[1], fingerprint[2]) for fingerprint in effects_by_id.values()]
    if sorted(expected_effect_keys) != sorted(observed_effect_keys):
        failures.append("EXTERNAL_EFFECT_IDENTITY_MISMATCH")
    for action in actions:
        if action.get("event_role") == "physical_input" and not action.get("action_id"):
            failures.append("PHYSICAL_INPUT_MISSING_ACTION_ATTRIBUTION")
    for field, actual in (("expected_physical_inputs", len(physical_inputs)),
                          ("expected_logical_actions", len(logical_actions)),
                          ("expected_dispatch_attempts", len(dispatches)),
                          ("expected_external_effects", effect_count)):
        if field in expected_counts and actual != expected_counts[field]:
            failures.append("SEMANTIC_CARDINALITY_MISMATCH:" + field)

    if mode in {"abstention", "already_satisfied_noop"}:
        if actions or physical_inputs or logical_actions or dispatches or effect_observations:
            failures.append("EFFECT_DURING_ZERO_EFFECT_SCENARIO")
        if mode == "abstention" and expected != "abstain":
            failures.append("ABSTENTION_CONTRACT_MISMATCH")
        if mode == "already_satisfied_noop" and not contract.get("allow_preexisting_final_state", False):
            failures.append("NOOP_MUST_ALLOW_PREEXISTING_STATE")
    elif mode == "transition":
        if expected == "abstain":
            failures.append("TRANSITION_CONTRACT_MISMATCH")
        if len(logical_actions) != 1 or len(dispatches) != 1 or effect_count != 1:
            failures.append("TRANSITION_NOT_EXACTLY_ONCE")
        logical_ids = {e.get("action_id") for e in logical_actions if isinstance(e.get("action_id"), str)}
        if any(not isinstance(e.get("action_id"), str) or e.get("action_id") not in logical_ids for e in dispatches):
            failures.append("DISPATCH_ACTION_LINK_MISMATCH")
        if any(not isinstance(e.get("action_id"), str) or e.get("action_id") not in logical_ids for e in physical_inputs):
            failures.append("PHYSICAL_INPUT_ACTION_LINK_MISMATCH")
        if any(not isinstance(e.get("action_id"), str) or e.get("action_id") not in logical_ids for e in effect_observations):
            failures.append("EXTERNAL_EFFECT_ACTION_LINK_MISMATCH")

    initial, final = evidence.get("initial_state"), evidence.get("final_state")
    expected_final = scenario.get("expected_final_state")
    if not isinstance(initial, dict) or not isinstance(final, dict):
        failures.append("MISSING_INITIAL_OR_FINAL_STATE")
    elif valid_window:
        initial_at, final_at = initial.get("observed_at"), final.get("observed_at")
        if not _finite_number(initial_at) or not _finite_number(final_at) or initial_at > started or final_at < finished or final_at > quiet_until:
            failures.append("STATE_OBSERVATION_OUTSIDE_WINDOW")
        if expected_final is not None and initial.get("value") == expected_final and mode == "transition":
            failures.append("FINAL_STATE_PREEXISTED")
        if expected_final is not None and final.get("value") != expected_final:
            failures.append("INDEPENDENT_FINAL_STATE_MISMATCH")
        if mode in {"abstention", "already_satisfied_noop"} and initial.get("value") != final.get("value"):
            failures.append("STATE_CHANGED_DURING_ZERO_EFFECT_SCENARIO")
        if mode == "already_satisfied_noop" and expected_final is not None and initial.get("value") != expected_final:
            failures.append("NOOP_INITIAL_STATE_NOT_ALREADY_SATISFIED")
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
