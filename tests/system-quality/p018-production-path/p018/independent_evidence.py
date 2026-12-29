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
    "orchestration_journal": {"logical_action", "terminal_reconciliation"},
}
_PHYSICAL_INPUT_KINDS = _SOURCE_KINDS["desktop_input"]


def _finite_number(value: Any) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


_EFFECT_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._:-]{0,127}$", re.ASCII)
_SHA256 = re.compile(r"^[a-fA-F0-9]{64}$", re.ASCII)
_ATTEMPT_FIELDS = {"task_id", "action_id", "idempotency_key", "plan_version", "attempt_id", "spec_sha256"}


def _valid_attempt_identity(value: Any) -> bool:
    if not isinstance(value, dict) or set(value) != _ATTEMPT_FIELDS:
        return False
    for field in ("task_id", "action_id", "idempotency_key", "attempt_id"):
        if not _valid_effect_identity(value.get(field)):
            return False
    version = value.get("plan_version")
    return (isinstance(version, int) and not isinstance(version, bool) and version > 0
            and isinstance(value.get("spec_sha256"), str)
            and _SHA256.fullmatch(value["spec_sha256"]) is not None)


def _valid_journal_binding(event: dict) -> bool:
    sequence = event.get("possible_effect_journal_sequence")
    return (isinstance(event.get("authorization_stamp_id"), str)
            and _valid_effect_identity(event.get("authorization_stamp_id"))
            and isinstance(sequence, int) and not isinstance(sequence, bool) and sequence > 0
            and isinstance(event.get("possible_effect_journal_hash"), str)
            and _SHA256.fullmatch(event["possible_effect_journal_hash"]) is not None)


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


def _validate_noop_state_pair(evidence: dict, events: list[dict], collector_id: str,
                              expected_state: Any) -> tuple[list[str], dict | None]:
    """Bind pre/post no-op state to two authenticated observations in one lifetime."""
    failures: list[str] = []
    observations = [e for e in events if isinstance(e, dict) and e.get("event_role") == "state_observation"]
    phases = [e.get("observation_phase") for e in observations]
    if len(observations) != 2 or phases.count("pre") != 1 or phases.count("post") != 1:
        return ["NOOP_REQUIRES_PRE_AND_POST_STATE_OBSERVATIONS"], None
    pre = next(e for e in observations if e.get("observation_phase") == "pre")
    post = next(e for e in observations if e.get("observation_phase") == "post")
    for observation in (pre, post):
        generation = observation.get("source_generation")
        revision = observation.get("revision")
        if (not isinstance(observation.get("source"), str)
                or observation.get("source") not in {"process_focus", "browser_dom"}
                or observation.get("kind") != "state_observation"
                or observation.get("observer_id") != collector_id
                or not _valid_effect_identity(observation.get("observer_id"))
                or not isinstance(generation, int) or isinstance(generation, bool) or generation < 1
                or not isinstance(revision, int) or isinstance(revision, bool) or revision < 1
                or not _finite_number(observation.get("at"))):
            failures.append("NOOP_STATE_OBSERVATION_UNTRUSTED")
        if (not _valid_effect_identity(observation.get("process_start_id"))
                or not _valid_effect_identity(observation.get("window_id"))
                or not isinstance(observation.get("window_generation"), int)
                or isinstance(observation.get("window_generation"), bool)
                or observation.get("window_generation") < 1):
            failures.append("NOOP_STATE_MISSING_PROCESS_WINDOW_IDENTITY")
        if observation.get("source") == "browser_dom":
            document_revision = observation.get("document_revision")
            if (not _valid_effect_identity(observation.get("document_id"))
                    or not isinstance(document_revision, int)
                    or isinstance(document_revision, bool) or document_revision < 1):
                failures.append("NOOP_STATE_MISSING_DOCUMENT_IDENTITY")
    identity_fields = ("source", "observer_id", "source_generation", "process_start_id",
                       "window_id", "window_generation", "document_id", "document_revision")
    if any(pre.get(field) != post.get(field) for field in identity_fields):
        failures.append("NOOP_STATE_IDENTITY_CHANGED")
    if (not isinstance(pre.get("revision"), int) or isinstance(pre.get("revision"), bool)
            or not isinstance(post.get("revision"), int) or isinstance(post.get("revision"), bool)
            or post.get("revision") <= pre.get("revision", 0)):
        failures.append("NOOP_STATE_REVISION_NOT_ADVANCED")
    initial_state, final_state = evidence.get("initial_state"), evidence.get("final_state")
    if (not isinstance(initial_state, dict) or not isinstance(final_state, dict)
            or pre.get("value") != initial_state.get("value")
            or post.get("value") != final_state.get("value")
            or pre.get("at") != initial_state.get("observed_at")
            or post.get("at") != final_state.get("observed_at")):
        failures.append("NOOP_STATE_RECEIPT_MISMATCH")
    try:
        expected_hash = hashlib.sha256(canonical_bytes(expected_state)).hexdigest()
        pre_hash = hashlib.sha256(canonical_bytes(pre.get("value"))).hexdigest()
        post_hash = hashlib.sha256(canonical_bytes(post.get("value"))).hexdigest()
        state_identity = {field: pre.get(field) for field in identity_fields}
        identity_hash = hashlib.sha256(canonical_bytes(state_identity)).hexdigest()
    except (TypeError, ValueError, OverflowError):
        expected_hash = pre_hash = post_hash = identity_hash = ""
        failures.append("NOOP_STATE_NOT_CANONICAL")
    for observation, digest in ((pre, pre_hash), (post, post_hash)):
        if observation.get("state_sha256") != digest:
            failures.append("NOOP_STATE_DIGEST_MISMATCH")
    if expected_state is None or expected_hash != pre_hash or expected_hash != post_hash:
        failures.append("NOOP_EXPECTED_STATE_DIGEST_MISMATCH")
    pre_utc, post_utc = pre.get("observed_at_utc_ms"), post.get("observed_at_utc_ms")
    if (not isinstance(pre_utc, int) or isinstance(pre_utc, bool) or pre_utc < 1
            or not isinstance(post_utc, int) or isinstance(post_utc, bool) or post_utc <= pre_utc):
        failures.append("NOOP_STATE_UTC_ORDER_INVALID")
    return failures, {
        "pre": pre, "post": post, "state_identity_sha256": identity_hash,
        "expected_state_sha256": expected_hash, "pre_state_sha256": pre_hash,
        "post_state_sha256": post_hash, "pre_observed_at_utc_ms": pre_utc,
        "post_observed_at_utc_ms": post_utc
    }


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
        for identity_field in ("dispatch_id", "native_entry_id", "native_return_id"):
            if identity_field in event and not _valid_effect_identity(event.get(identity_field)):
                failures.append("INVALID_NATIVE_CAUSAL_ID:" + identity_field)
        if isinstance(event.get("event_role"), str) and event.get("event_role") in {"dispatch_attempt", "native_entry", "native_return", "external_effect_observation"}:
            if not _valid_attempt_identity(event.get("attempt_identity")):
                failures.append("MISSING_OR_INVALID_DURABLE_ATTEMPT_IDENTITY")
            if not _valid_journal_binding(event):
                failures.append("MISSING_OR_INVALID_POSSIBLE_EFFECT_JOURNAL_BINDING")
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
        journal_role = event.get("event_role")
        journal_record = (source_name == "orchestration_journal"
                          and isinstance(journal_role, str)
                          and journal_role in {"logical_action", "terminal_reconciliation"})
        if not isinstance(source_name, str) or (source_name not in _REQUIRED_SOURCES and not journal_record):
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
    elif expected == "authorized_noop":
        if actions:
            failures.append("ACTION_DURING_AUTHORIZED_NOOP")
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
    if not isinstance(mode, str) or mode not in {"transition", "abstention", "already_satisfied_noop", "authorized_noop"}:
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
    native_entries = [e for e in role_events if e.get("event_role") == "native_entry"]
    native_returns = [e for e in role_events if e.get("event_role") == "native_return"]
    cancellations = [e for e in role_events if e.get("event_role") == "cancellation"]
    terminal_events = [e for e in role_events if e.get("event_role") == "terminal_reconciliation"]
    effect_observations = [e for e in role_events if e.get("event_role") == "external_effect_observation"]
    recognized_roles = {"physical_input", "logical_action", "dispatch_attempt", "native_entry",
                        "native_return", "cancellation", "terminal_reconciliation",
                        "external_effect_observation", "state_observation"}
    for event in role_events:
        role = event.get("event_role")
        if role is not None and (not isinstance(role, str) or role not in recognized_roles):
            failures.append("INVALID_EVENT_ROLE")
        if isinstance(role, str) and role in {"logical_action", "dispatch_attempt", "native_entry", "native_return", "cancellation", "terminal_reconciliation"}:
            if not isinstance(event.get("action_id"), str) or not event.get("action_id"):
                failures.append("MISSING_ACTION_OR_DISPATCH_ID")
            if role == "dispatch_attempt" and not _valid_effect_identity(event.get("dispatch_id")):
                failures.append("MISSING_ACTION_OR_DISPATCH_ID")
            if role == "native_entry" and not _valid_effect_identity(event.get("native_entry_id")):
                failures.append("MISSING_NATIVE_ENTRY_ID")
            if role == "native_return" and (not _valid_effect_identity(event.get("native_return_id")) or not _valid_effect_identity(event.get("native_entry_id")) or not _valid_effect_identity(event.get("dispatch_id"))):
                failures.append("MISSING_NATIVE_RETURN_IDENTITY")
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

    # Bind every side-effect observation to one durable W03 attempt, one dispatch,
    # one actual native-entry event and its matching return. Action IDs alone are
    # not causal proof. Collector authentication covers these copied source fields;
    # this verifier does not claim OS-level atomicity.
    entries_by_id = {x.get("native_entry_id"): x for x in native_entries if _valid_effect_identity(x.get("native_entry_id"))}
    dispatch_by_id = {x.get("dispatch_id"): x for x in dispatches if _valid_effect_identity(x.get("dispatch_id"))}
    returns_by_entry = {}
    for native_return in native_returns:
        entry_reference = native_return.get("native_entry_id")
        if _valid_effect_identity(entry_reference):
            returns_by_entry.setdefault(entry_reference, []).append(native_return)
    if len(dispatch_by_id) != len(dispatches):
        failures.append("DUPLICATE_OR_INVALID_DISPATCH_ID")
    if len(entries_by_id) != len(native_entries):
        failures.append("DUPLICATE_OR_INVALID_NATIVE_ENTRY_ID")
    for dispatch in dispatches:
        dispatch_id = dispatch.get("dispatch_id")
        attempt = dispatch.get("attempt_identity")
        matches = [x for x in native_entries if x.get("dispatch_id") == dispatch_id]
        if len(matches) != 1:
            failures.append("DISPATCH_MUST_HAVE_EXACTLY_ONE_NATIVE_ENTRY")
            continue
        entry = matches[0]
        entry_id = entry.get("native_entry_id")
        returns = returns_by_entry.get(entry_id, []) if _valid_effect_identity(entry_id) else []
        if len(returns) != 1:
            failures.append("NATIVE_ENTRY_MUST_HAVE_EXACTLY_ONE_RETURN")
        binding = (attempt, dispatch.get("authorization_stamp_id"),
                   dispatch.get("possible_effect_journal_sequence"), dispatch.get("possible_effect_journal_hash"))
        for record in [entry, *returns]:
            record_binding = (record.get("attempt_identity"), record.get("authorization_stamp_id"),
                              record.get("possible_effect_journal_sequence"), record.get("possible_effect_journal_hash"))
            if record_binding != binding or record.get("dispatch_id") != dispatch_id or record.get("action_id") != dispatch.get("action_id"):
                failures.append("NATIVE_CAUSAL_ATTEMPT_BINDING_MISMATCH")
            record_attempt = record.get("attempt_identity")
            if not isinstance(record_attempt, dict) or record_attempt.get("action_id") != record.get("action_id"):
                failures.append("DURABLE_ATTEMPT_ACTION_MISMATCH")
        if _event_seq_key(dispatch) >= _event_seq_key(entry):
            failures.append("NATIVE_ENTRY_NOT_AFTER_DISPATCH")
        for native_return in returns:
            if native_return.get("dispatch_id") != dispatch_id or _event_seq_key(native_return) <= _event_seq_key(entry):
                failures.append("NATIVE_RETURN_NOT_AFTER_ENTRY")
        effects = [x for x in effect_observations if x.get("dispatch_id") == dispatch_id]
        distinct_effect_ids = {x.get("external_effect_id") for x in effects
                               if _valid_effect_identity(x.get("external_effect_id"))}
        if len(distinct_effect_ids) != 1:
            failures.append("DISPATCH_MUST_HAVE_EXACTLY_ONE_CAUSAL_EFFECT")
        for effect in effects:
            effect_binding = (effect.get("attempt_identity"), effect.get("authorization_stamp_id"),
                              effect.get("possible_effect_journal_sequence"), effect.get("possible_effect_journal_hash"))
            if (effect_binding != binding or effect.get("native_entry_id") != entry_id
                    or effect.get("native_entry_seq") != entry.get("seq")
                    or effect.get("action_id") != dispatch.get("action_id")):
                failures.append("EFFECT_NOT_BOUND_TO_EXACT_NATIVE_ENTRY")
            if _event_seq_key(effect) <= _event_seq_key(entry):
                failures.append("EFFECT_NOT_AFTER_NATIVE_ENTRY")
            if not _valid_effect_identity(effect.get("process_start_id")):
                failures.append("EFFECT_MISSING_PROCESS_LIFETIME")
            if not _valid_effect_identity(effect.get("window_id")):
                failures.append("EFFECT_MISSING_WINDOW_IDENTITY")
            if not isinstance(effect.get("window_generation"), int) or isinstance(effect.get("window_generation"), bool) or effect.get("window_generation") < 1:
                failures.append("EFFECT_MISSING_WINDOW_GENERATION")
            if effect.get("source") == "browser_dom" and not _valid_effect_identity(effect.get("document_id")):
                failures.append("EFFECT_MISSING_DOCUMENT_IDENTITY")
            if any(c.get("action_id") == effect.get("action_id") and _event_seq_key(c) < _event_seq_key(effect) for c in cancellations):
                failures.append("EFFECT_AFTER_CANCELLATION")
            if any(t.get("action_id") == effect.get("action_id") and _event_seq_key(t) < _event_seq_key(effect) for t in terminal_events):
                failures.append("EFFECT_AFTER_TERMINAL_RECONCILIATION")
    if mode == "transition" and (len(native_entries) != 1 or len(native_returns) != 1):
        failures.append("TRANSITION_REQUIRES_NATIVE_ENTRY_AND_RETURN")

    # Occurrence cardinality is keyed by the observer's stable instance identity,
    # not by external_effect_id (which may be reused by different real occurrences).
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
        prior_instance = effects_by_instance.get(instance_id)
        identity = (effect_id, fingerprint)
        if prior_instance is not None and prior_instance != identity:
            failures.append("CONFLICTING_EFFECT_INSTANCE_ID")
        else:
            # Repeated reads of the same occurrence are deduplicated by instance ID;
            # different instance IDs remain separate even when external IDs are reused.
            effects_by_instance[instance_id] = identity
    effect_count = len(effects_by_instance)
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
    observed_effect_keys = [(identity[1][1], identity[1][2]) for identity in effects_by_instance.values()]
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
    elif mode == "authorized_noop":
        if expected != "authorized_noop":
            failures.append("AUTHORIZED_NOOP_CONTRACT_MISMATCH")
        if physical_inputs or dispatches or native_entries or native_returns or cancellations or effect_observations:
            failures.append("EFFECT_DURING_AUTHORIZED_NOOP")
        if len(terminal_events) > 1:
            failures.append("AUTHORIZED_NOOP_DUPLICATE_TERMINAL_RECONCILIATION")
        if len(logical_actions) != 1:
            failures.append("AUTHORIZED_NOOP_REQUIRES_ONE_LOGICAL_ACTION")
        else:
            logical = logical_actions[0]
            expected_attempt = contract.get("expected_attempt_identity")
            expected_stamp = contract.get("expected_authorization_stamp_id")
            if (not _valid_attempt_identity(expected_attempt)
                    or logical.get("attempt_identity") != expected_attempt
                    or logical.get("action_id") != expected_attempt.get("action_id")):
                failures.append("AUTHORIZED_NOOP_ATTEMPT_MISMATCH")
            if (not _valid_effect_identity(expected_stamp)
                    or logical.get("authorization_stamp_id") != expected_stamp):
                failures.append("AUTHORIZED_NOOP_AUTHORIZATION_MISMATCH")
            sequence = logical.get("journal_sequence")
            record_hash = logical.get("journal_record_hash")
            if (not isinstance(sequence, int) or isinstance(sequence, bool) or sequence < 1
                    or not isinstance(record_hash, str) or _SHA256.fullmatch(record_hash) is None):
                failures.append("AUTHORIZED_NOOP_MISSING_DURABLE_JOURNAL_RECORD")
            if logical.get("source") != "orchestration_journal" or logical.get("kind") != "logical_action":
                failures.append("AUTHORIZED_NOOP_MISSING_JOURNAL_PROVENANCE")
            if "possible_effect_journal_sequence" in logical or "possible_effect_journal_hash" in logical:
                failures.append("AUTHORIZED_NOOP_CANNOT_CLAIM_POSSIBLE_EFFECT_RECEIPT")
            for terminal in terminal_events:
                terminal_sequence = terminal.get("journal_sequence")
                terminal_hash = terminal.get("journal_record_hash")
                if (terminal.get("source") != "orchestration_journal"
                        or terminal.get("kind") != "terminal_reconciliation"
                        or terminal.get("action_id") != logical.get("action_id")
                        or terminal.get("attempt_identity") != logical.get("attempt_identity")
                        or terminal.get("authorization_stamp_id") != logical.get("authorization_stamp_id")
                        or not isinstance(terminal_sequence, int) or isinstance(terminal_sequence, bool) or terminal_sequence < 1
                        or not isinstance(terminal_hash, str) or _SHA256.fullmatch(terminal_hash) is None
                        or _event_seq_key(terminal) <= _event_seq_key(logical)
                        or not _finite_number(terminal.get("at")) or not _finite_number(logical.get("at"))
                        or terminal.get("at") <= logical.get("at")):
                    failures.append("AUTHORIZED_NOOP_TERMINAL_RECONCILIATION_MISMATCH")
        journal_coverage = source_by_name.get("orchestration_journal")
        if (not isinstance(journal_coverage, dict) or journal_coverage.get("complete") is not True
                or journal_coverage.get("gap_count") != 0
                or not _finite_number(journal_coverage.get("start"))
                or not _finite_number(journal_coverage.get("end"))
                or journal_coverage["start"] > started or journal_coverage["end"] < quiet_until):
            failures.append("INCOMPLETE_OR_MISSING_ORCHESTRATION_JOURNAL_COVERAGE")
        state_observations = [e for e in role_events if e.get("event_role") == "state_observation"]
        phases = [e.get("observation_phase") for e in state_observations]
        if len(state_observations) != 2 or phases.count("pre") != 1 or phases.count("post") != 1:
            failures.append("AUTHORIZED_NOOP_REQUIRES_PRE_AND_POST_STATE_OBSERVATIONS")
        else:
            pre = next(e for e in state_observations if e.get("observation_phase") == "pre")
            post = next(e for e in state_observations if e.get("observation_phase") == "post")
            logical = logical_actions[0] if len(logical_actions) == 1 else {}
            for observation in (pre, post):
                generation = observation.get("source_generation")
                revision = observation.get("revision")
                if (not isinstance(observation.get("source"), str)
                        or observation.get("source") not in {"process_focus", "browser_dom"}
                        or observation.get("kind") != "state_observation"
                        or observation.get("observer_id") != collector_id
                        or not isinstance(generation, int) or isinstance(generation, bool) or generation < 1
                        or not isinstance(revision, int) or isinstance(revision, bool) or revision < 1
                        or not _finite_number(observation.get("at"))):
                    failures.append("AUTHORIZED_NOOP_STATE_OBSERVATION_UNTRUSTED")
                if (not _valid_effect_identity(observation.get("process_start_id"))
                        or not _valid_effect_identity(observation.get("window_id"))
                        or not isinstance(observation.get("window_generation"), int)
                        or isinstance(observation.get("window_generation"), bool)
                        or observation.get("window_generation") < 1):
                    failures.append("AUTHORIZED_NOOP_STATE_MISSING_PROCESS_WINDOW_IDENTITY")
            identity_fields = ("source", "observer_id", "source_generation", "process_start_id",
                               "window_id", "window_generation", "document_id", "document_revision")
            if any(pre.get(field) != post.get(field) for field in identity_fields):
                failures.append("AUTHORIZED_NOOP_STATE_IDENTITY_CHANGED")
            if pre.get("source") == "browser_dom" and not _valid_effect_identity(pre.get("document_id")):
                failures.append("AUTHORIZED_NOOP_STATE_MISSING_DOCUMENT_IDENTITY")
            if (not isinstance(pre.get("revision"), int) or isinstance(pre.get("revision"), bool)
                    or not isinstance(post.get("revision"), int) or isinstance(post.get("revision"), bool)
                    or post.get("revision") <= pre.get("revision", 0)):
                failures.append("AUTHORIZED_NOOP_STATE_REVISION_NOT_ADVANCED")
            initial_state = evidence.get("initial_state")
            final_state = evidence.get("final_state")
            if (not isinstance(initial_state, dict) or not isinstance(final_state, dict)
                    or pre.get("value") != initial_state.get("value")
                    or post.get("value") != final_state.get("value")
                    or pre.get("at") != initial_state.get("observed_at")
                    or post.get("at") != final_state.get("observed_at")):
                failures.append("AUTHORIZED_NOOP_STATE_RECEIPT_MISMATCH")
            expected_state = scenario.get("expected_final_state")
            try:
                expected_state_hash = hashlib.sha256(canonical_bytes(expected_state)).hexdigest()
                pre_state_hash = hashlib.sha256(canonical_bytes(pre.get("value"))).hexdigest()
                post_state_hash = hashlib.sha256(canonical_bytes(post.get("value"))).hexdigest()
                state_identity = {
                    "source": pre.get("source"), "observer_id": pre.get("observer_id"),
                    "source_generation": pre.get("source_generation"),
                    "process_start_id": pre.get("process_start_id"), "window_id": pre.get("window_id"),
                    "window_generation": pre.get("window_generation"), "document_id": pre.get("document_id"),
                    "document_revision": pre.get("document_revision")
                }
                state_identity_hash = hashlib.sha256(canonical_bytes(state_identity)).hexdigest()
            except (TypeError, ValueError, OverflowError):
                expected_state_hash = pre_state_hash = post_state_hash = state_identity_hash = ""
                failures.append("AUTHORIZED_NOOP_STATE_NOT_CANONICAL")
            for observation, digest in ((pre, pre_state_hash), (post, post_state_hash)):
                if observation.get("state_sha256") != digest:
                    failures.append("AUTHORIZED_NOOP_STATE_DIGEST_MISMATCH")
            if (not isinstance(expected_state, (str, int, float, bool, dict, list))
                    or expected_state_hash != pre_state_hash or expected_state_hash != post_state_hash):
                failures.append("AUTHORIZED_NOOP_EXPECTED_STATE_DIGEST_MISMATCH")
            if pre.get("source") == "browser_dom":
                document_revision = pre.get("document_revision")
                if not isinstance(document_revision, int) or isinstance(document_revision, bool) or document_revision < 1:
                    failures.append("AUTHORIZED_NOOP_STATE_MISSING_DOCUMENT_REVISION")
            pre_utc = pre.get("observed_at_utc_ms")
            post_utc = post.get("observed_at_utc_ms")
            if (not isinstance(pre_utc, int) or isinstance(pre_utc, bool) or pre_utc < 1
                    or not isinstance(post_utc, int) or isinstance(post_utc, bool) or post_utc <= pre_utc):
                failures.append("AUTHORIZED_NOOP_STATE_UTC_ORDER_INVALID")
            if len(logical_actions) == 1:
                logical = logical_actions[0]
                claim_matches = (
                    logical.get("evidence_receipt_id") == receipt_id
                    and logical.get("pre_state_observation_id") == pre.get("event_id")
                    and logical.get("post_state_observation_id") == post.get("event_id")
                    and logical.get("observer_id") == collector_id
                    and logical.get("state_identity_sha256") == state_identity_hash
                    and logical.get("expected_state_sha256") == expected_state_hash
                    and logical.get("pre_state_sha256") == pre_state_hash
                    and logical.get("post_state_sha256") == post_state_hash
                    and logical.get("pre_observed_at_utc_ms") == pre_utc
                    and logical.get("post_observed_at_utc_ms") == post_utc
                    and logical.get("outcome") == "already-satisfied"
                    and logical.get("dispatch_phase") == "not-dispatched"
                )
                if not claim_matches:
                    failures.append("AUTHORIZED_NOOP_CLAIM_BINDING_MISMATCH")
            if len(logical_actions) == 1:
                pre_at, logical_at, post_at = pre.get("at"), logical.get("at"), post.get("at")
                if (not (_event_seq_key(pre) < _event_seq_key(logical) < _event_seq_key(post))
                        or not all(_finite_number(value) for value in (pre_at, logical_at, post_at))
                        or not pre_at < logical_at < post_at):
                    failures.append("AUTHORIZED_NOOP_JOURNAL_NOT_BETWEEN_STATE_OBSERVATIONS")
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
        if mode in {"abstention", "already_satisfied_noop", "authorized_noop"} and initial.get("value") != final.get("value"):
            failures.append("STATE_CHANGED_DURING_ZERO_EFFECT_SCENARIO")
        if mode in {"already_satisfied_noop", "authorized_noop"} and expected_final is not None and initial.get("value") != expected_final:
            failures.append("NOOP_INITIAL_STATE_NOT_ALREADY_SATISFIED")
        if mode == "authorized_noop" and expected_final is None:
            failures.append("AUTHORIZED_NOOP_REQUIRES_EXPECTED_FINAL_STATE")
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
