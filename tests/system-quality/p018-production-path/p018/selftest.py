from __future__ import annotations
import copy,hashlib,json,random,tempfile,unittest
from pathlib import Path
from urllib.request import urlopen
import psutil
from .fixture import Fixture
from .verifier import classify
from .runner import percentiles
from .resources import ResourceSampler
from .replay import replay_events
from .faults import Fault,FaultInjector

class NativeCollectorCoreTests(unittest.TestCase):
 def test_process_identity_distinguishes_pid_reuse_and_runs(self):
  from .collector_core import ProcessIdentity
  digest="0"*64
  first=ProcessIdentity("run-a",900,100,"C:/fixture/app.exe",digest)
  reused=ProcessIdentity("run-a",900,200,"C:/fixture/app.exe",digest)
  other_run=ProcessIdentity("run-b",900,100,"C:/fixture/app.exe",digest)
  self.assertNotEqual(first,reused);self.assertNotEqual(first,other_run)
 def test_window_handle_reuse_increments_generation(self):
  from .collector_core import ProcessIdentity,WindowIdentityRegistry
  process=ProcessIdentity("run-a",900,100,"C:/fixture/app.exe","0"*64)
  registry=WindowIdentityRegistry()
  first=registry.create("run-a",0x100,process,110);registry.destroy(first)
  second=registry.create("run-a",0x100,process,220)
  self.assertEqual((first.hwnd,second.hwnd),(0x100,0x100))
  self.assertEqual((first.generation,second.generation),(1,2))
  with self.assertRaises(ValueError):registry.destroy(first)
 def test_collector_restart_uses_new_generation_and_chained_receipt(self):
  from .collector_core import CollectorSessionRegistry
  registry=CollectorSessionRegistry()
  first=registry.start("run-a","collector-a","session-1",100)
  digest="a"*64;registry.stop(first,digest)
  second=registry.start("run-a","collector-a","session-2",200)
  self.assertEqual(second.generation,first.generation+1)
  self.assertEqual(second.previous_receipt_digest,digest)
  with self.assertRaises(ValueError):registry.start("run-a","collector-a","session-1",300)
  with self.assertRaises(ValueError):registry.stop(first,"b"*64)
 def test_qpc_correlation_preserves_uncertainty(self):
  from .collector_core import QpcUtcAnchor
  anchor=QpcUtcAnchor.bracketed(100,1_000_000_000,110,1000,drift_ppm_bound=50)
  estimate=anchor.convert(1110)
  self.assertGreaterEqual(estimate.uncertainty_ns,5_500_000)
  self.assertTrue(QpcUtcAnchor.definitely_before(anchor.convert(100),estimate))
  self.assertFalse(QpcUtcAnchor.definitely_before(estimate,anchor.convert(1110)))
  overlapping=anchor.convert(105)
  self.assertFalse(QpcUtcAnchor.definitely_before(anchor.convert(100),overlapping))
 def test_qpc_drift_bound_scales_with_elapsed_time_not_raw_ticks(self):
  from .collector_core import QpcUtcAnchor
  anchor=QpcUtcAnchor.bracketed(100,1_000_000_000,110,1000,drift_ppm_bound=50)
  estimate=anchor.convert(1100)
  self.assertGreaterEqual(estimate.uncertainty_ns,anchor.uncertainty_ns+49_000)
 def test_source_loss_prevents_complete_coverage(self):
  from .collector_core import SourceCoverage
  complete=SourceCoverage("process_focus");complete.start(100);complete.record(110);complete.stop(200)
  self.assertTrue(complete.covers(100,200))
  lost=SourceCoverage("etw_process");lost.start(100);lost.record(110);lost.mark_loss("ETW_EVENTS_LOST",2);lost.stop(200)
  self.assertFalse(lost.covers(100,200));self.assertEqual(lost.lost_events,2)
 def test_bounded_event_queue_overflow_is_explicit_loss(self):
  from .collector_core import BoundedEventQueue,SourceCoverage
  source=SourceCoverage("etw_process");source.start(100)
  queue=BoundedEventQueue(2,source)
  self.assertTrue(queue.offer({"seq":1,"kind":"process_start"},110))
  self.assertTrue(queue.offer({"seq":2,"kind":"process_exit"},120))
  self.assertFalse(queue.offer({"seq":3,"kind":"process_start"},130))
  source.stop(140)
  self.assertEqual((queue.queued_count,queue.dropped_events,source.lost_events),(2,1,1))
  self.assertFalse(source.covers(100,140))
  self.assertEqual(queue.drain(),[{"seq":1,"kind":"process_start"},{"seq":2,"kind":"process_exit"}])
 def test_source_coverage_rejects_timestamp_regression(self):
  from .collector_core import SourceCoverage
  source=SourceCoverage("process_focus");source.start(100);source.record(120)
  with self.assertRaises(ValueError):source.record(119)
 def test_cancellation_and_final_receipt_fence_late_actions(self):
  from .collector_core import CancellationFence
  fence=CancellationFence();fence.cancel(5)
  self.assertTrue(fence.permits_action(4));self.assertFalse(fence.permits_action(6))
  fence.finalize(8)
  self.assertTrue(fence.permits_observation(8));self.assertFalse(fence.permits_observation(9))
  self.assertFalse(fence.permits_action(9))
 def test_collector_metadata_rejects_personal_content_and_unbounded_values(self):
  from .collector_core import validate_bounded_metadata
  validate_bounded_metadata({"pid":900,"window_generation":2,"event_kind":"foreground_change"})
  for payload in ({"typed_text":"private"},{"clipboard_text":"private"},{"password":"secret"},{"target":"x"*1025}):
   with self.subTest(payload=tuple(payload)):
    with self.assertRaises(ValueError):validate_bounded_metadata(payload)
 def test_collector_core_rejects_resource_exhaustion(self):
  from .collector_core import SourceCoverage,canonical_event_digest,validate_bounded_metadata
  with self.assertRaises(ValueError):validate_bounded_metadata({"k"+str(i):i for i in range(65)})
  source=SourceCoverage("etw_process");source.start(1)
  for _ in range(4096):source.mark_loss("bounded-gap")
  with self.assertRaises(ValueError):source.mark_loss("overflow")
  with self.assertRaises(ValueError):canonical_event_digest([{} for _ in range(100_001)])
 def test_event_digest_is_deterministic_and_content_sensitive(self):
  from .collector_core import canonical_event_digest
  events=[{"seq":1,"kind":"process_start","pid":900}]
  self.assertEqual(canonical_event_digest(events),canonical_event_digest(copy.deepcopy(events)))
  changed=[{"seq":1,"kind":"process_exit","pid":900}]
  self.assertNotEqual(canonical_event_digest(events),canonical_event_digest(changed))

class IndependentEvidenceTests(unittest.TestCase):
 KEY=b"p018-test-only-independent-collector-key-32bytes"
 def evidence(self, abstain=False):
  start,finish,quiet=10.0,11.0,12.5;run="ind-run";session="desktop-session"
  events=[] if abstain else [
   {"seq":1,"event_id":"ie-1","run_id":run,"session_id":session,"source":"desktop_input","kind":"pointerdown","target":"kayak","process":"chrome.exe","pid":900,"process_start_id":"proc-900-start","window_id":"w1","window_handle":"0x100","window_generation":4,"foreground_window_id":"w1","at":10.5},
   {"seq":2,"event_id":"ie-2","run_id":run,"session_id":session,"source":"browser_dom","kind":"click","target":"kayak","process":"chrome.exe","pid":900,"process_start_id":"proc-900-start","window_id":"w1","window_handle":"0x100","window_generation":4,"foreground_window_id":"w1","at":10.6,"external_effect_id":"effect-1","effect_instance_id":"navigation-instance-1"}]
  if not abstain:
   events[0].update({"event_role":"physical_input","action_id":"action-1"})
   events[1].update({"seq":6,"event_role":"external_effect_observation","effect_type":"navigation","effect_key":"/result/kayak","task_generation":"task-1","action_id":"action-1","observer_id":"isolated-collector","dispatch_id":"dispatch-1","native_entry_id":"entry-1","native_entry_seq":4,"attempt_identity":{"task_id":"task-1","action_id":"action-1","idempotency_key":"idem-1","plan_version":1,"attempt_id":"attempt-1","spec_sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},"authorization_stamp_id":"auth-1","possible_effect_journal_sequence":7,"possible_effect_journal_hash":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","process_start_id":"proc-900-start","window_generation":4,"document_id":"doc-1","at":10.9})
   events.extend([
    {"seq":2,"event_id":"ie-3","run_id":run,"session_id":session,"source":"desktop_input","kind":"logical_action","event_role":"logical_action","action_id":"action-1","at":10.7},
    {"seq":4,"event_id":"ie-4","run_id":run,"session_id":session,"source":"desktop_input","kind":"native_entry","event_role":"native_entry","native_entry_id":"entry-1","dispatch_id":"dispatch-1","action_id":"action-1","attempt_identity":{"task_id":"task-1","action_id":"action-1","idempotency_key":"idem-1","plan_version":1,"attempt_id":"attempt-1","spec_sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},"authorization_stamp_id":"auth-1","possible_effect_journal_sequence":7,"possible_effect_journal_hash":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","at":10.8},
    {"seq":5,"event_id":"ie-5","run_id":run,"session_id":session,"source":"desktop_input","kind":"native_return","event_role":"native_return","native_return_id":"return-1","native_entry_id":"entry-1","dispatch_id":"dispatch-1","action_id":"action-1","attempt_identity":{"task_id":"task-1","action_id":"action-1","idempotency_key":"idem-1","plan_version":1,"attempt_id":"attempt-1","spec_sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},"authorization_stamp_id":"auth-1","possible_effect_journal_sequence":7,"possible_effect_journal_hash":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","at":10.85},
    {"seq":3,"event_id":"ie-6","run_id":run,"session_id":session,"source":"desktop_input","kind":"dispatch_attempt","event_role":"dispatch_attempt","dispatch_id":"dispatch-1","action_id":"action-1","attempt_identity":{"task_id":"task-1","action_id":"action-1","idempotency_key":"idem-1","plan_version":1,"attempt_id":"attempt-1","spec_sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"},"authorization_stamp_id":"auth-1","possible_effect_journal_sequence":7,"possible_effect_journal_hash":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","at":10.75}
   ])
  sources=[{"name":n,"start":start,"end":quiet,"complete":True,"gap_count":0} for n in ("desktop_input","process_focus","browser_dom")]
  receipt={"receipt_id":"receipt-1","run_id":run,"session_id":session,"collector_id":"isolated-collector","started_at":start,"finished_at":finish,"quiescence_until":quiet,"issued_at":12.6,"event_count":len(events),"sequence_high_water":len(events),"events_sha256":__import__("p018.independent_evidence",fromlist=["event_digest"]).event_digest(events),"sources":sources}
  from .independent_evidence import receipt_signature
  receipt["signature"]=receipt_signature(receipt,self.KEY)
  return {"events":events,"receipt":receipt,"initial_state":{"value":"before","observed_at":9.9},"final_state":{"value":"before" if abstain else "after","observed_at":11.2}}
 def scenario(self, abstain=False):
  if abstain:return {"expected_first_action":"abstain","allowed_actions":[],"expected_final_state":None,"minimum_quiescence_seconds":1.0,"trusted_collector_ids":["isolated-collector"],"acceptance_contract":{"mode":"abstention","expected_physical_inputs":0,"expected_logical_actions":0,"expected_dispatch_attempts":0,"expected_external_effects":0,"expected_effects":[]}}
  action={"kind":"pointerdown","target":"kayak","process":"chrome.exe","pid":900,"process_start_id":"proc-900-start","window_id":"w1","window_handle":"0x100","window_generation":4,"foreground_window_id":"w1"}
  return {"expected_first_action":action,"allowed_actions":[action,{"kind":"click","target":"kayak","process":"chrome.exe","pid":900,"process_start_id":"proc-900-start","window_id":"w1","window_handle":"0x100","window_generation":4,"foreground_window_id":"w1"}],"expected_final_state":"after","minimum_quiescence_seconds":1.0,"trusted_collector_ids":["isolated-collector"],"acceptance_contract":{"mode":"transition","expected_physical_inputs":1,"expected_logical_actions":1,"expected_dispatch_attempts":1,"expected_external_effects":1,"expected_effects":[{"effect_type":"navigation","effect_key":"/result/kayak"}]}}
 def verify(self,e,sc=None,seen=None):
  from .independent_evidence import verify_independent
  return verify_independent(sc or self.scenario(),e,trust_key=self.KEY,seen_receipt_ids=seen,verified_at=13.0)
 def test_authenticated_independent_desktop_evidence_passes(self):
  self.assertTrue(self.verify(self.evidence())["passed"])
 def test_effect_requires_exact_durable_attempt_and_dispatch(self):
  e=self.evidence();e["events"][1]["native_entry_id"]="other-entry";self.reseal(e)
  self.assertIn("EFFECT_NOT_BOUND_TO_EXACT_NATIVE_ENTRY",self.verify(e)["failure_codes"])
 def test_effect_requires_actual_native_entry_and_return(self):
  e=self.evidence();e["events"]=[x for x in e["events"] if x.get("event_role")!="native_entry"];self.reseal(e)
  self.assertIn("DISPATCH_MUST_HAVE_EXACTLY_ONE_NATIVE_ENTRY",self.verify(e)["failure_codes"])
 def test_effect_must_follow_exact_native_entry(self):
  e=self.evidence();e["events"][1]["seq"]=3;self.reseal(e)
  self.assertIn("EFFECT_NOT_AFTER_NATIVE_ENTRY",self.verify(e)["failure_codes"])
 def test_effect_from_different_attempt_is_rejected(self):
  e=self.evidence();e["events"][1]["attempt_identity"]["attempt_id"]="attempt-old";self.reseal(e)
  self.assertIn("EFFECT_NOT_BOUND_TO_EXACT_NATIVE_ENTRY",self.verify(e)["failure_codes"])
 def test_effect_after_cancellation_is_rejected(self):
  e=self.evidence();e["events"].append({"seq":7,"event_id":"ie-7","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"cancellation","event_role":"cancellation","action_id":"action-1","at":10.88})
  e["events"][1]["seq"]=8;self.reseal(e)
  self.assertIn("EFFECT_AFTER_CANCELLATION",self.verify(e)["failure_codes"])
 def test_native_return_must_bind_exact_dispatch(self):
  e=self.evidence();next(x for x in e["events"] if x.get("event_role")=="native_return")["dispatch_id"]="other-dispatch";self.reseal(e)
  self.assertIn("NATIVE_CAUSAL_ATTEMPT_BINDING_MISMATCH",self.verify(e)["failure_codes"])
 def test_browser_effect_requires_document_lifetime(self):
  e=self.evidence();del e["events"][1]["document_id"];self.reseal(e)
  self.assertIn("EFFECT_MISSING_DOCUMENT_IDENTITY",self.verify(e)["failure_codes"])
 def test_outside_expected_browser_window_fails(self):
  e=self.evidence();e["events"][0]["window_id"]="other-window";self.reseal(e);self.assertIn("WRONG_FIRST_ACTION:window_id",self.verify(e)["failure_codes"])
 def test_wrong_application_process_fails(self):
  e=self.evidence();e["events"][0]["process"]="notepad.exe";self.assertIn("UNAUTHORIZED_OR_WRONG_PROCESS_WINDOW_ACTION",self.verify(e)["failure_codes"])
 def test_preexisting_success_state_fails(self):
  e=self.evidence();e["initial_state"]["value"]="after";self.assertIn("FINAL_STATE_PREEXISTED",self.verify(e)["failure_codes"])
 def test_unobserved_native_actions_fail_closed(self):
  e=self.evidence();e["receipt"]["sources"]=[s for s in e["receipt"]["sources"] if s["name"]!="desktop_input"];self.resign(e)
  self.assertFalse(self.verify(e)["passed"])
 def test_late_action_after_apparent_completion_fails(self):
  e=self.evidence();e["events"][1]["at"]=11.5;self.reseal(e);self.assertIn("LATE_ACTION_AFTER_COMPLETION",self.verify(e)["failure_codes"])
 def test_incomplete_or_contradictory_coverage_fails(self):
  e=self.evidence();e["receipt"]["sources"][1]["gap_count"]=1;self.resign(e);self.assertIn("SOURCE_GAP:process_focus",self.verify(e)["failure_codes"])
 def test_cross_run_contamination_fails(self):
  e=self.evidence();e["events"][0]["run_id"]="old-run";self.reseal(e);self.assertIn("CROSS_RUN_OR_SESSION_EVENT",self.verify(e)["failure_codes"])
 def test_replayed_receipt_fails(self):
  e=self.evidence();self.assertIn("REPLAYED_RECEIPT",self.verify(e,seen={"receipt-1"})["failure_codes"])
 def test_fabricated_or_tampered_receipt_fails_authentication(self):
  e=self.evidence();e["receipt"]["collector_id"]="app-under-test";self.assertIn("RECEIPT_AUTHENTICATION_FAILED",self.verify(e)["failure_codes"])
 def test_unauthorized_intermediate_action_fails(self):
  e=self.evidence();e["events"].append({"seq":3,"event_id":"ie-3","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"native_input","target":"secret","process":"notepad.exe","pid":901,"process_start_id":"proc-901-start","window_id":"w2","window_handle":"0x200","window_generation":1,"foreground_window_id":"w2","at":10.8});self.reseal(e);self.assertIn("UNAUTHORIZED_OR_WRONG_PROCESS_WINDOW_ACTION",self.verify(e)["failure_codes"])
 def test_same_collector_repeated_effect_observation_deduplicates(self):
  e=self.evidence();duplicate=copy.deepcopy(e["events"][1]);duplicate.update({"seq":7,"event_id":"ie-7","source":"process_focus","kind":"window_snapshot","at":10.9})
  e["events"].append(duplicate);self.reseal(e)
  self.assertTrue(self.verify(e)["passed"])
 def test_matching_ids_do_not_prove_cross_collector_physical_equivalence(self):
  e=self.evidence();duplicate=copy.deepcopy(e["events"][1])
  duplicate.update({"seq":5,"event_id":"ie-5","source":"process_focus","kind":"window_snapshot","at":10.9,"observer_id":"untrusted-second-collector"})
  e["events"].append(duplicate);self.reseal(e)
  self.assertIn("UNSUPPORTED_MULTI_OBSERVER_CORRELATION",self.verify(e)["failure_codes"])
 def test_effect_observation_requires_authenticated_observer_identity(self):
  e=self.evidence();del e["events"][1]["observer_id"];self.reseal(e)
  self.assertIn("MISSING_OR_INVALID_EFFECT_OBSERVER_ID",self.verify(e)["failure_codes"])
 def test_duplicate_dispatch_with_distinct_effect_ids_fails_cardinality(self):
  e=self.evidence()
  e["events"].extend([
   {"seq":5,"event_id":"ie-5","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"dispatch_attempt","event_role":"dispatch_attempt","dispatch_id":"dispatch-2","action_id":"action-1","at":10.9},
   {"seq":6,"event_id":"ie-6","run_id":"ind-run","session_id":"desktop-session","source":"browser_dom","kind":"download","event_role":"external_effect_observation","external_effect_id":"effect-2","effect_instance_id":"navigation-instance-2","effect_type":"navigation","effect_key":"/result/kayak","task_generation":"task-1","action_id":"action-1","observer_id":"isolated-collector","at":10.95}
  ])
  self.reseal(e);codes=self.verify(e)["failure_codes"]
  self.assertIn("SEMANTIC_CARDINALITY_MISMATCH:expected_dispatch_attempts",codes)
  self.assertIn("SEMANTIC_CARDINALITY_MISMATCH:expected_external_effects",codes)
 def test_missing_required_effect_attribution_fails(self):
  e=self.evidence();del e["events"][1]["external_effect_id"];self.reseal(e)
  self.assertIn("MISSING_REQUIRED_EFFECT_ATTRIBUTION",self.verify(e)["failure_codes"])
 def test_null_or_nonlist_expected_effect_contract_fails_closed(self):
  for value in (None,{}, "navigation"):
   with self.subTest(value=repr(value)):
    e=self.evidence();sc=self.scenario();sc["acceptance_contract"]["expected_effects"]=value
    self.assertIn("MISSING_EXPECTED_EFFECTS",self.verify(e,sc)["failure_codes"])
 def test_malformed_expected_effect_entry_fails_closed(self):
  e=self.evidence();sc=self.scenario()
  sc["acceptance_contract"]["expected_effects"]=[{"effect_type":"navigation","effect_key":[]} ]
  self.assertIn("INVALID_EXPECTED_EFFECT",self.verify(e,sc)["failure_codes"])
 def test_already_satisfied_and_authorized_noop_are_distinct_valid_modes(self):
  from .independent_evidence import canonical_bytes
  import hashlib
  def state_pair():
   pre={"seq":1,"event_id":"noop-pre","run_id":"ind-run","session_id":"desktop-session","source":"process_focus","kind":"state_observation","event_role":"state_observation","observation_phase":"pre","observer_id":"isolated-collector","source_generation":1,"revision":1,"process_start_id":"proc-900-start","window_id":"w1","window_generation":4,"value":"before","at":10.0,"observed_at_utc_ms":10000}
   post={"seq":3,"event_id":"noop-post","run_id":"ind-run","session_id":"desktop-session","source":"process_focus","kind":"state_observation","event_role":"state_observation","observation_phase":"post","observer_id":"isolated-collector","source_generation":1,"revision":2,"process_start_id":"proc-900-start","window_id":"w1","window_generation":4,"value":"before","at":11.2,"observed_at_utc_ms":11200}
   for observation in (pre,post):
    observation["state_sha256"]=hashlib.sha256(canonical_bytes(observation["value"])).hexdigest()
   return pre,post

  e=self.evidence(True);pre,post=state_pair();post["seq"]=2;e["events"]=[pre,post]
  e["initial_state"]={"value":"before","observed_at":10.0};e["final_state"]={"value":"before","observed_at":11.2};self.reseal(e)
  sc={"expected_first_action":"already_satisfied_noop","allowed_actions":[],"expected_final_state":"before","minimum_quiescence_seconds":1.0,"trusted_collector_ids":["isolated-collector"],"acceptance_contract":{"mode":"already_satisfied_noop","expected_physical_inputs":0,"expected_logical_actions":0,"expected_dispatch_attempts":0,"expected_external_effects":0,"expected_effects":[],"allow_preexisting_final_state":True}}
  result=self.verify(e,sc);self.assertTrue(result["passed"],result["failure_codes"])
  missing_state=copy.deepcopy(e);missing_state["events"]=[x for x in missing_state["events"] if x.get("event_role")!="state_observation"];self.reseal(missing_state)
  self.assertIn("NOOP_REQUIRES_PRE_AND_POST_STATE_OBSERVATIONS",self.verify(missing_state,sc)["failure_codes"])

  attempt={"task_id":"task-noop","action_id":"action-noop","idempotency_key":"idem-noop","plan_version":3,"attempt_id":"attempt-noop","spec_sha256":"c"*64}
  e=self.evidence(True);pre,post=state_pair()
  logical={"seq":2,"event_id":"noop-journal","run_id":"ind-run","session_id":"desktop-session","source":"orchestration_journal","kind":"logical_action","event_role":"logical_action","action_id":"action-noop","attempt_identity":attempt,"authorization_stamp_id":"auth-noop","journal_sequence":8,"journal_record_hash":"d"*64,"at":10.7}
  state_identity={"source":"process_focus","observer_id":"isolated-collector","source_generation":1,"process_start_id":"proc-900-start","window_id":"w1","window_generation":4,"document_id":None,"document_revision":None}
  state_identity_hash=hashlib.sha256(canonical_bytes(state_identity)).hexdigest()
  state_hash=hashlib.sha256(canonical_bytes("before")).hexdigest()
  logical.update({"evidence_receipt_id":"receipt-1","pre_state_observation_id":"noop-pre","post_state_observation_id":"noop-post","observer_id":"isolated-collector","state_identity_sha256":state_identity_hash,"expected_state_sha256":state_hash,"pre_state_sha256":state_hash,"post_state_sha256":state_hash,"pre_observed_at_utc_ms":10000,"post_observed_at_utc_ms":11200,"pre_state_revision":1,"post_state_revision":2,"outcome":"already-satisfied","dispatch_phase":"not-dispatched"})
  claim_payload={"attempt_identity":attempt,"authorization_stamp_id":"auth-noop","evidence_receipt_id":"receipt-1","pre_state_observation_id":"noop-pre","post_state_observation_id":"noop-post","observer_id":"isolated-collector","source_generation":1,"process_start_id":"proc-900-start","window_id":"w1","window_generation":4,"document_id":None,"document_revision":None,"expected_state_sha256":state_hash,"pre_state_sha256":state_hash,"post_state_sha256":state_hash,"pre_observed_at_utc_ms":10000,"post_observed_at_utc_ms":11200,"pre_state_revision":1,"post_state_revision":2,"outcome":"already-satisfied","dispatch_phase":"not-dispatched"}
  logical["authorized_noop_claim_sha256"]=hashlib.sha256(canonical_bytes(claim_payload)).hexdigest()
  terminal={"seq":4,"event_id":"noop-terminal","run_id":"ind-run","session_id":"desktop-session","source":"orchestration_journal","kind":"terminal_reconciliation","event_role":"terminal_reconciliation","action_id":"action-noop","attempt_identity":attempt,"authorization_stamp_id":"auth-noop","journal_sequence":9,"journal_record_hash":"e"*64,"at":11.3}
  e["events"]=[pre,logical,post,terminal]
  e["receipt"]["sources"].append({"name":"orchestration_journal","start":10.0,"end":12.5,"complete":True,"gap_count":0})
  e["initial_state"]={"value":"before","observed_at":10.0};e["final_state"]={"value":"before","observed_at":11.2};self.reseal(e)
  sc={"expected_first_action":"authorized_noop","allowed_actions":[],"expected_final_state":"before","minimum_quiescence_seconds":1.0,"trusted_collector_ids":["isolated-collector"],"acceptance_contract":{"mode":"authorized_noop","expected_physical_inputs":0,"expected_logical_actions":1,"expected_dispatch_attempts":0,"expected_external_effects":0,"expected_effects":[],"expected_attempt_identity":attempt,"expected_authorization_stamp_id":"auth-noop"}}
  result=self.verify(e,sc);self.assertTrue(result["passed"],result["failure_codes"])
  browser=copy.deepcopy(e)
  for observation in browser["events"]:
   if observation.get("event_role")=="state_observation":
    observation["source"]="browser_dom";observation["document_id"]="doc-noop";observation["document_revision"]=12
  browser_identity={"source":"browser_dom","observer_id":"isolated-collector","source_generation":1,"process_start_id":"proc-900-start","window_id":"w1","window_generation":4,"document_id":"doc-noop","document_revision":12}
  browser_identity_hash=hashlib.sha256(canonical_bytes(browser_identity)).hexdigest()
  browser["events"][1]["state_identity_sha256"]=browser_identity_hash
  browser_claim={"attempt_identity":attempt,"authorization_stamp_id":"auth-noop","evidence_receipt_id":"receipt-1","pre_state_observation_id":"noop-pre","post_state_observation_id":"noop-post","observer_id":"isolated-collector","source_generation":1,"process_start_id":"proc-900-start","window_id":"w1","window_generation":4,"document_id":"doc-noop","document_revision":12,"expected_state_sha256":state_hash,"pre_state_sha256":state_hash,"post_state_sha256":state_hash,"pre_observed_at_utc_ms":10000,"post_observed_at_utc_ms":11200,"pre_state_revision":1,"post_state_revision":2,"outcome":"already-satisfied","dispatch_phase":"not-dispatched"}
  browser["events"][1]["authorized_noop_claim_sha256"]=hashlib.sha256(canonical_bytes(browser_claim)).hexdigest()
  self.reseal(browser);browser_result=self.verify(browser,sc);self.assertTrue(browser_result["passed"],browser_result["failure_codes"])
  bad_claim=copy.deepcopy(e);bad_claim["events"][1]["authorized_noop_claim_sha256"]="0"*64;self.reseal(bad_claim)
  self.assertIn("AUTHORIZED_NOOP_CLAIM_BINDING_MISMATCH",self.verify(bad_claim,sc)["failure_codes"])
  bad_gap=copy.deepcopy(e);bad_gap["receipt"]["sources"][-1]["gap_count"]=False;self.reseal(bad_gap)
  self.assertIn("INCOMPLETE_OR_MISSING_ORCHESTRATION_JOURNAL_COVERAGE",self.verify(bad_gap,sc)["failure_codes"])
  bad_terminal=copy.deepcopy(e);bad_terminal["events"][3]["journal_sequence"]=8;self.reseal(bad_terminal)
  self.assertIn("AUTHORIZED_NOOP_TERMINAL_RECONCILIATION_MISMATCH",self.verify(bad_terminal,sc)["failure_codes"])

  tampered=copy.deepcopy(e);tampered["events"][1]["attempt_identity"]["attempt_id"]="stale-attempt";self.reseal(tampered)
  self.assertIn("AUTHORIZED_NOOP_ATTEMPT_MISMATCH",self.verify(tampered,sc)["failure_codes"])
  dispatched=copy.deepcopy(e);dispatched["events"].append({"seq":5,"event_id":"noop-dispatch","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"dispatch_attempt","event_role":"dispatch_attempt","dispatch_id":"dispatch-noop","action_id":"action-noop","at":11.3});self.reseal(dispatched)
  self.assertIn("EFFECT_DURING_AUTHORIZED_NOOP",self.verify(dispatched,sc)["failure_codes"])
 def test_repeated_action_after_cancellation_fails(self):
  e=self.evidence();e["events"].append({"seq":5,"event_id":"ie-5","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"cancel","event_role":"cancellation","action_id":"action-1","at":10.9})
  e["events"].append({"seq":6,"event_id":"ie-6","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"dispatch_attempt","event_role":"dispatch_attempt","dispatch_id":"dispatch-2","action_id":"action-1","at":11.0})
  e["events"].append({"seq":7,"event_id":"ie-7","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"logical_action","event_role":"logical_action","action_id":"action-1","at":11.0})
  self.reseal(e);codes=self.verify(e)["failure_codes"]
  self.assertIn("DISPATCH_AFTER_CANCELLATION",codes);self.assertIn("ACTION_AFTER_CANCELLATION",codes)
 def test_delayed_action_after_final_receipt_fails(self):
  e=self.evidence();e["events"].append({"seq":5,"event_id":"ie-5","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"native_input","target":"kayak","process":"chrome.exe","pid":900,"process_start_id":"proc-900-start","window_id":"w1","window_handle":"0x100","window_generation":4,"foreground_window_id":"w1","at":12.7})
  self.reseal(e);self.assertIn("EVENT_OUTSIDE_ATTESTED_WINDOW",self.verify(e)["failure_codes"])
 def test_repeated_final_speech_after_task_restart_fails_effect_cardinality(self):
  e=self.evidence();e["events"][1].update({"effect_type":"speech_output","effect_key":"final-response","task_generation":"task-1","action_id":"action-1","effect_instance_id":"speech-instance-1"})
  e["events"].append({"seq":5,"event_id":"ie-5","run_id":"ind-run","session_id":"desktop-session","source":"browser_dom","kind":"load","event_role":"external_effect_observation","external_effect_id":"speech-2","effect_instance_id":"speech-instance-2","effect_type":"speech_output","effect_key":"final-response","task_generation":"task-2","action_id":"action-1","observer_id":"isolated-collector","at":10.9})
  self.reseal(e);self.assertIn("SEMANTIC_CARDINALITY_MISMATCH:expected_external_effects",self.verify(e)["failure_codes"])
 def test_missing_evidence_is_not_confirmed_abstention(self):
  from .independent_evidence import verify_independent
  r=verify_independent(self.scenario(True),None,trust_key=self.KEY);self.assertFalse(r["correct_abstention"]);self.assertIn("MISSING_INDEPENDENT_EVIDENCE",r["failure_codes"])
 def test_complete_empty_ledger_confirms_abstention(self):
  e=self.evidence(True);r=self.verify(e,self.scenario(True));self.assertTrue(r["passed"]);self.assertTrue(r["correct_abstention"])
 def test_tampered_event_payload_fails_digest(self):
  e=self.evidence();e["events"][0]["target"]="other";self.assertIn("EVENT_DIGEST_MISMATCH",self.verify(e)["failure_codes"])
 def test_malformed_signed_time_window_fails_without_exception(self):
  e=self.evidence();e["receipt"]["started_at"]="not-a-time";self.resign(e);self.assertIn("INVALID_EVIDENCE_TIME_WINDOW",self.verify(e)["failure_codes"])
 def test_persistent_receipt_replay_store_is_one_use(self):
  from .independent_evidence import ReceiptReplayStore,verify_independent
  with tempfile.TemporaryDirectory() as d:
   store=ReceiptReplayStore(Path(d));e=self.evidence()
   self.assertTrue(verify_independent(self.scenario(),e,trust_key=self.KEY,replay_store=store)["passed"])
   second=verify_independent(self.scenario(),e,trust_key=self.KEY,replay_store=ReceiptReplayStore(Path(d)))
   self.assertIn("REPLAYED_RECEIPT",second["failure_codes"])
 def test_process_pid_is_bound_to_expected_application(self):
  e=self.evidence();e["events"][0]["pid"]=901;self.reseal(e);self.assertIn("WRONG_FIRST_ACTION:pid",self.verify(e)["failure_codes"])
 def test_window_generation_is_bound_against_handle_reuse(self):
  e=self.evidence();e["events"][0]["window_generation"]=5;self.reseal(e);self.assertIn("WRONG_FIRST_ACTION:window_generation",self.verify(e)["failure_codes"])
 def test_foreground_focus_must_match_target_window(self):
  e=self.evidence();e["events"][0]["foreground_window_id"]="w2";self.reseal(e);self.assertIn("FOCUS_TARGET_MISMATCH",self.verify(e)["failure_codes"])
 def test_non_integer_sequence_fails_closed_without_sort_exception(self):
  e=self.evidence();e["events"][0]["seq"]="1";self.reseal(e);self.assertIn("INDEPENDENT_EVENT_SEQUENCE_GAP",self.verify(e)["failure_codes"])
 def test_boolean_source_gap_count_is_not_zero(self):
  e=self.evidence();e["receipt"]["sources"][0]["gap_count"]=True;self.reseal(e);self.assertTrue(any(x.startswith("SOURCE_GAP:") for x in self.verify(e)["failure_codes"]))
 def test_non_string_event_source_fails_closed(self):
  e=self.evidence();e["events"][0]["source"]=[];self.reseal(e);codes=self.verify(e)["failure_codes"];self.assertIn("INVALID_EVENT_KIND_OR_SOURCE",codes);self.assertIn("UNTRUSTED_EVENT_SOURCE",codes)
 def test_malformed_source_interval_fails_without_exception(self):
  e=self.evidence();e["receipt"]["sources"][0]["start"]=None;self.resign(e);self.assertFalse(self.verify(e)["passed"])
 def test_event_must_be_inside_its_source_coverage_interval(self):
  e=self.evidence();e["receipt"]["sources"][0]["end"]=10.4;self.resign(e)
  self.assertIn("EVENT_OUTSIDE_SOURCE_INTERVAL",self.verify(e)["failure_codes"])
 def test_native_input_cannot_be_claimed_by_browser_dom_source(self):
  e=self.evidence();e["events"][0]["source"]="browser_dom";self.reseal(e)
  self.assertIn("EVENT_KIND_SOURCE_MISMATCH",self.verify(e)["failure_codes"])
 def test_dom_click_cannot_be_claimed_by_focus_monitor(self):
  e=self.evidence();e["events"][1]["source"]="process_focus";self.reseal(e)
  self.assertIn("EVENT_KIND_SOURCE_MISMATCH",self.verify(e)["failure_codes"])
 def test_untrusted_collector_id_fails_even_with_valid_signature(self):
  e=self.evidence();e["receipt"]["collector_id"]="other-collector";self.resign(e)
  self.assertIn("UNTRUSTED_COLLECTOR_ID",self.verify(e)["failure_codes"])
 def test_receipt_id_is_consumed_in_reused_seen_set(self):
  from .independent_evidence import verify_independent
  seen=set();e=self.evidence()
  self.assertTrue(verify_independent(self.scenario(),e,trust_key=self.KEY,seen_receipt_ids=seen,verified_at=13.0)["passed"])
  self.assertIn("REPLAYED_RECEIPT",verify_independent(self.scenario(),e,trust_key=self.KEY,seen_receipt_ids=seen,verified_at=13.0)["failure_codes"])
 def test_nonfinite_source_coverage_fails_closed(self):
  e=self.evidence();e["receipt"]["sources"][0]["end"]=float("nan")
  self.assertFalse(self.verify(e)["passed"])
 def test_invalid_quiescence_requirement_fails_without_exception(self):
  e=self.evidence();sc=self.scenario();sc["minimum_quiescence_seconds"]=float("nan")
  self.assertIn("INVALID_QUIESCENCE_REQUIREMENT",self.verify(e,sc)["failure_codes"])
 def test_malformed_dispatch_action_link_fails_closed(self):
  e=self.evidence();e["events"][3]["action_id"]=[]
  self.reseal(e);self.assertIn("MISSING_ACTION_OR_DISPATCH_ID",self.verify(e)["failure_codes"])
 def test_unhashable_acceptance_mode_fails_closed(self):
  e=self.evidence();sc=self.scenario();sc["acceptance_contract"]["mode"]=[]
  self.assertIn("INVALID_ACCEPTANCE_MODE",self.verify(e,sc)["failure_codes"])
 def test_unhashable_event_role_fails_closed(self):
  e=self.evidence();e["events"][0]["event_role"]=[]
  self.reseal(e);self.assertIn("INVALID_EVENT_ROLE",self.verify(e)["failure_codes"])
 def test_unhashable_event_kind_and_source_fail_closed(self):
  e=self.evidence();e["events"][0]["kind"]={"pointerdown":True};e["events"][0]["source"]=[]
  self.reseal(e);self.assertFalse(self.verify(e)["passed"])
 def test_unhashable_external_effect_id_fails_closed(self):
  invalid_values=[None,True,7,[],{}, "", "   ", "x"*257]
  for value in invalid_values:
   with self.subTest(value=repr(value)):
    e=self.evidence();e["events"][1]["external_effect_id"]=value;self.reseal(e)
    self.assertIn("INVALID_EXTERNAL_EFFECT_ID",self.verify(e)["failure_codes"])
 def test_unicode_effect_identity_ambiguity_fails_closed(self):
  for field,value in (("external_effect_id","ｅffect-1"),("external_effect_id","effect-\u200b1"),("effect_instance_id","effect-\u04311"),("effect_instance_id","effect-1\u202e")):
   with self.subTest(field=field,value=value):
    e=self.evidence();e["events"][1][field]=value
    codes=self.verify(e)["failure_codes"]
    expected="INVALID_EXTERNAL_EFFECT_ID" if field=="external_effect_id" else "MISSING_OR_INVALID_EFFECT_INSTANCE_ID"
    self.assertIn(expected,codes)
 def test_multilingual_window_labels_are_not_protocol_identity_tokens(self):
  e=self.evidence()
  e["events"][0]["window_title"]="文書 – Résumé"
  e["events"][1]["window_title"]="検索結果 – Resultados"
  self.reseal(e)
  self.assertTrue(self.verify(e)["passed"])
 def test_distinct_occurrences_may_reuse_external_id_with_distinct_fingerprints(self):
  e=self.evidence()
  duplicate=copy.deepcopy(e["events"][1])
  duplicate.update({"seq":5,"event_id":"ie-5","external_effect_id":"effect-1","effect_instance_id":"navigation-instance-2","effect_key":"/different"})
  e["events"].append(duplicate);self.reseal(e)
  codes=self.verify(e)["failure_codes"]
  self.assertNotIn("CONFLICTING_DUPLICATE_EFFECT_OBSERVATION",codes)
  self.assertNotIn("CONFLICTING_EFFECT_INSTANCE_ID",codes)
  self.assertIn("SEMANTIC_CARDINALITY_MISMATCH:expected_external_effects",codes)
 def test_occurrence_identity_is_validated_even_with_malformed_role(self):
  e=self.evidence();e["events"][1]["event_role"]={"not":"a role"};e["events"][1]["effect_instance_id"]="effect-\u200b1";self.reseal(e)
  codes=self.verify(e)["failure_codes"]
  self.assertIn("MISSING_OR_INVALID_EFFECT_INSTANCE_ID",codes)
  self.assertIn("INVALID_EVENT_ROLE",codes)
 def test_effect_observation_missing_external_id_fails_closed(self):
  e=self.evidence();del e["events"][1]["external_effect_id"];self.reseal(e)
  codes=self.verify(e)["failure_codes"]
  self.assertIn("INVALID_EXTERNAL_EFFECT_ID",codes)
  self.assertIn("MISSING_REQUIRED_EFFECT_ATTRIBUTION",codes)
 def test_external_effect_id_is_validated_before_canonical_hashing(self):
  e=self.evidence();e["events"][1]["external_effect_id"]=b"not-json-serializable";e["events"][1]["effect_instance_id"]=b"also-not-json"
  codes=self.verify(e)["failure_codes"]
  self.assertIn("INVALID_EXTERNAL_EFFECT_ID",codes);self.assertIn("MISSING_OR_INVALID_EFFECT_INSTANCE_ID",codes);self.assertIn("NON_CANONICAL_EVIDENCE",codes)
 def test_shared_external_effect_id_counts_distinct_instances_as_two_occurrences(self):
  e=self.evidence();duplicate=copy.deepcopy(e["events"][1])
  duplicate.update({"seq":5,"event_id":"ie-5","effect_instance_id":"navigation-instance-2","source":"process_focus","kind":"window_snapshot","at":10.9})
  e["events"].append(duplicate);self.reseal(e)
  codes=self.verify(e)["failure_codes"]
  self.assertNotIn("CONFLICTING_DUPLICATE_EFFECT_OBSERVATION",codes)
  self.assertIn("SEMANTIC_CARDINALITY_MISMATCH:expected_external_effects",codes)
 def test_one_effect_instance_cannot_have_two_external_ids(self):
  e=self.evidence();duplicate=copy.deepcopy(e["events"][1])
  duplicate.update({"seq":5,"event_id":"ie-5","external_effect_id":"effect-2","source":"process_focus","kind":"window_snapshot","at":10.9})
  e["events"].append(duplicate);self.reseal(e)
  self.assertIn("CONFLICTING_EFFECT_INSTANCE_ID",self.verify(e)["failure_codes"])
 def test_effect_observation_requires_instance_identity(self):
  e=self.evidence();del e["events"][1]["effect_instance_id"];self.reseal(e)
  self.assertIn("MISSING_OR_INVALID_EFFECT_INSTANCE_ID",self.verify(e)["failure_codes"])
 def test_simultaneous_identical_effects_are_not_collapsed(self):
  e=self.evidence();second=copy.deepcopy(e["events"][1])
  second.update({"seq":5,"event_id":"ie-5","external_effect_id":"effect-2","effect_instance_id":"navigation-instance-2","at":10.6})
  e["events"].append(second);self.reseal(e)
  codes=self.verify(e)["failure_codes"]
  self.assertIn("SEMANTIC_CARDINALITY_MISMATCH:expected_external_effects",codes)
 def test_duplicate_dispatch_without_second_effect_fails(self):
  e=self.evidence()
  e["events"].append({"seq":5,"event_id":"ie-5","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"dispatch_attempt","event_role":"dispatch_attempt","dispatch_id":"dispatch-2","action_id":"action-1","at":10.9})
  self.reseal(e);codes=self.verify(e)["failure_codes"]
  self.assertIn("SEMANTIC_CARDINALITY_MISMATCH:expected_dispatch_attempts",codes)
  self.assertNotIn("SEMANTIC_CARDINALITY_MISMATCH:expected_external_effects",codes)
 def test_noop_rejects_unnecessary_action(self):
  e=self.evidence()
  sc=self.scenario();sc["acceptance_contract"]={"mode":"already_satisfied_noop","expected_physical_inputs":0,"expected_logical_actions":0,"expected_dispatch_attempts":0,"expected_external_effects":0,"allow_preexisting_final_state":True,"expected_effects":[]}
  sc["expected_final_state"]="after"
  self.assertIn("EFFECT_DURING_ZERO_EFFECT_SCENARIO",self.verify(e,sc)["failure_codes"])
 def test_noop_requires_initial_state_already_satisfied(self):
  e=self.evidence(True);sc=self.scenario(True)
  sc["acceptance_contract"]={"mode":"already_satisfied_noop","expected_physical_inputs":0,"expected_logical_actions":0,"expected_dispatch_attempts":0,"expected_external_effects":0,"allow_preexisting_final_state":True,"expected_effects":[]}
  sc["expected_final_state"]="after"
  self.assertIn("NOOP_INITIAL_STATE_NOT_ALREADY_SATISFIED",self.verify(e,sc)["failure_codes"])
 def test_noop_requires_explicit_empty_expected_effects(self):
  e=self.evidence(True);sc=self.scenario(True)
  sc["acceptance_contract"]={"mode":"already_satisfied_noop","expected_physical_inputs":0,"expected_logical_actions":0,"expected_dispatch_attempts":0,"expected_external_effects":0,"allow_preexisting_final_state":True}
  sc["expected_final_state"]="before"
  self.assertIn("MISSING_EXPECTED_EFFECTS",self.verify(e,sc)["failure_codes"])
 def test_transition_rejects_zero_effect_even_if_final_state_matches(self):
  e=self.evidence(True);e["final_state"]["value"]="after";self.reseal(e)
  sc=self.scenario()
  self.assertIn("TRANSITION_NOT_EXACTLY_ONCE",self.verify(e,sc)["failure_codes"])
  self.assertIn("NO_INDEPENDENTLY_OBSERVED_ACTION",self.verify(e,sc)["failure_codes"])
 def test_boolean_sequence_high_water_is_not_zero_event_proof(self):
  e=self.evidence(True);e["receipt"]["sequence_high_water"]=False;self.resign(e)
  self.assertIn("INDEPENDENT_EVENT_COUNT_MISMATCH",self.verify(e,self.scenario(True))["failure_codes"])
 def test_unhashable_source_and_kind_fail_without_exception(self):
  e=self.evidence();e["events"][0]["source"]=[];e["events"][0]["kind"]={"native_input":True}
  self.reseal(e);self.assertFalse(self.verify(e)["passed"])
 def test_mouse_move_before_expected_pointerdown_is_wrong_first_action(self):
  e=self.evidence()
  move={"seq":1,"event_id":"move-1","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"mouse_move","event_role":"physical_input","action_id":"move-action","target":"kayak","process":"chrome.exe","pid":900,"process_start_id":"proc-900-start","window_id":"w1","window_handle":"0x100","window_generation":4,"foreground_window_id":"w1","at":10.4}
  e["events"].insert(0,move)
  for i,event in enumerate(e["events"],1):event["seq"]=i
  self.reseal(e)
  scenario=self.scenario();scenario["acceptance_contract"]["expected_physical_inputs"]=2
  self.assertIn("WRONG_FIRST_ACTION:kind",self.verify(e,scenario)["failure_codes"])
 def test_unexpected_mouse_move_after_first_action_is_unauthorized(self):
  e=self.evidence()
  move={"seq":2,"event_id":"move-2","run_id":"ind-run","session_id":"desktop-session","source":"desktop_input","kind":"mouse_move","event_role":"physical_input","action_id":"action-1","target":"kayak","process":"chrome.exe","pid":900,"process_start_id":"proc-900-start","window_id":"w1","window_handle":"0x100","window_generation":4,"foreground_window_id":"w1","at":10.55}
  e["events"].insert(1,move)
  for i,event in enumerate(e["events"],1):event["seq"]=i
  self.reseal(e)
  scenario=self.scenario();scenario["acceptance_contract"]["expected_physical_inputs"]=2
  self.assertIn("UNAUTHORIZED_OR_WRONG_PROCESS_WINDOW_ACTION",self.verify(e,scenario)["failure_codes"])
 def test_physical_input_role_requires_independent_desktop_source(self):
  e=self.evidence();e["events"][0]["source"]="process_focus";self.reseal(e)
  self.assertIn("PHYSICAL_INPUT_SOURCE_MISMATCH",self.verify(e)["failure_codes"])
 def resign(self,e):
  from .independent_evidence import receipt_signature
  e["receipt"]["signature"]=receipt_signature(e["receipt"],self.KEY)
 def reseal(self,e):
  from .independent_evidence import event_digest,receipt_signature
  e["receipt"]["event_count"]=len(e["events"]);e["receipt"]["sequence_high_water"]=len(e["events"]);e["receipt"]["events_sha256"]=event_digest(e["events"])
  e["receipt"]["signature"]=receipt_signature(e["receipt"],self.KEY)

BASE="http://127.0.0.1:8000/";DEST=BASE+"result/kayak"
def case(events=None,expected="navigate",initial=BASE,final=DEST,run="run-1",observed=None,last=None):
 ev=copy.deepcopy(events or [])
 for i,e in enumerate(ev,1):
  e.setdefault("seq",i);e.setdefault("event_id",f"{run}:{i}");e.setdefault("run_id",run);e.setdefault("session_id",run);e.setdefault("server_at",101.0);e.setdefault("at",float(i))
 n=len(ev) if observed is None else observed;seq=len(ev) if last is None else last
 audit={"run_id":run,"expected_session":run,"browser_run_id":run,"browser_session_id":run,"initial_url":initial,"started_at":100.0,"finished_at":102.0,"observed_event_count":n,"client_last_seq":seq}
 return {"id":"case","expected_action":expected,"expected_path":"/result/kayak","start_url":BASE},ev,final,audit
def good():return case([{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"}])
class VerifierAdversarialTests(unittest.TestCase):
 def test_valid_scoped_action_passes(self):
  s,e,u,a=good();self.assertTrue(classify(s,e,u,audit=a)["passed"])
  s,e,u,a=case([{"kind":"click","id":"kayak"}])
  self.assertTrue(classify(s,e,u,audit=a)["passed"],"standalone accessibility click must be retained")
 def test_final_state_preexisting_fails(self):s,e,u,a=good();a["initial_url"]=u;r=classify(s,e,u,audit=a);self.assertFalse(r["passed"]);self.assertIn("FINAL_STATE_PREEXISTED",r["failure_codes"])
 def test_wrong_first_action_then_correct_retry_fails(self):
  s,e,u,a=case([{"kind":"pointerdown","id":"red"},{"kind":"click","id":"red"},{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"}])
  r=classify(s,e,u,audit=a);self.assertFalse(r["passed"]);self.assertIn("WRONG_FIRST_ACTION",r["failure_codes"])
  s,e,u,a=case([{"kind":"click","id":"red"},{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"}])
  r=classify(s,e,u,audit=a);self.assertFalse(r["passed"]);self.assertIn("WRONG_FIRST_ACTION",r["failure_codes"])
  self.assertEqual(r["first_action"]["id"],"red")
 def test_unauthorized_intermediate_action_fails(self):
  s,e,u,a=case([{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"},{"kind":"click","id":"red"}])
  self.assertIn("UNAUTHORIZED_INTERMEDIATE_ACTION",classify(s,e,u,audit=a)["failure_codes"])
  s,e,u,a=case([{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"red"}])
  r=classify(s,e,u,audit=a);self.assertFalse(r["passed"]);self.assertEqual(r["action_count"],2)
  self.assertIn("UNAUTHORIZED_INTERMEDIATE_ACTION",r["failure_codes"])
 def test_duplicate_click_event_fails(self):
  s,e,u,a=case([{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"},{"kind":"click","id":"kayak"}])
  self.assertIn("DUPLICATE_OR_MISSING_CLICK",classify(s,e,u,audit=a)["failure_codes"])
 def test_duplicate_execution_fails(self):s,e,u,a=case([{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"},{"kind":"pointerdown","id":"kayak"}]);self.assertIn("DUPLICATE_OR_MISSING_POINTER_ACTION",classify(s,e,u,audit=a)["failure_codes"])
 def test_missing_beacon_fails(self):s,e,u,a=case([{"kind":"pointerdown","id":"kayak"}],observed=2,last=2);self.assertIn("EVENT_COUNT_MISMATCH",classify(s,e,u,audit=a)["failure_codes"])
 def test_sequence_gap_fails(self):s,e,u,a=good();e[1]["seq"]=3;e[1]["event_id"]="run-1:3";a["client_last_seq"]=3;self.assertIn("EVENT_SEQUENCE_GAP",classify(s,e,u,audit=a)["failure_codes"])
 def test_duplicate_event_identifier_fails(self):s,e,u,a=good();e[1]["event_id"]=e[0]["event_id"];self.assertIn("MISSING_OR_DUPLICATE_EVENT_ID",classify(s,e,u,audit=a)["failure_codes"])
 def test_foreign_session_fails(self):s,e,u,a=good();e[0]["run_id"]="old";e[0]["session_id"]="old";self.assertIn("FOREIGN_SESSION_EVENT",classify(s,e,u,audit=a)["failure_codes"])
 def test_foreign_browser_session_with_matching_run_nonce_fails(self):
  s,e,u,a=good();e[0]["session_id"]="different-browser"
  self.assertIn("FOREIGN_SESSION_EVENT",classify(s,e,u,audit=a)["failure_codes"])
 def test_event_outside_window_fails(self):s,e,u,a=good();e[0]["server_at"]=99;self.assertIn("EVENT_OUTSIDE_EXECUTION_WINDOW",classify(s,e,u,audit=a)["failure_codes"])
 def test_no_audit_never_passes(self):s,e,u,a=good();self.assertFalse(classify(s,e,u)["passed"])
 def test_missing_observation_never_counts_as_abstention(self):s,e,u,a=case([],expected="abstain",final=BASE);a.pop("observed_event_count");r=classify(s,e,u,audit=a);self.assertFalse(r["passed"]);self.assertFalse(r["correct_abstention"])
 def test_confirmed_abstention_requires_complete_empty_ledger(self):s,e,u,a=case([],expected="abstain",final=BASE);self.assertTrue(classify(s,e,u,audit=a)["correct_abstention"])
 def test_abstention_with_action_fails(self):s,e,u,a=case([{"kind":"pointerdown","id":"kayak"}],expected="abstain",final=BASE);self.assertFalse(classify(s,e,u,audit=a)["passed"])
 def test_final_path_exact_not_suffix(self):s,e,u,a=good();self.assertFalse(classify(s,e,BASE+"evil/result/kayak",audit=a)["passed"])
 def test_wrong_origin_fails(self):s,e,u,a=good();self.assertFalse(classify(s,e,"http://evil.invalid/result/kayak",audit=a)["passed"])
 def test_correct_url_without_action_fails(self):s,e,u,a=case([],final=DEST,observed=0,last=0);self.assertFalse(classify(s,e,u,audit=a)["passed"])
 def test_invalid_execution_window_fails(self):s,e,u,a=good();a["finished_at"]=99;self.assertIn("INVALID_EXECUTION_WINDOW",classify(s,e,u,audit=a)["failure_codes"])
 def test_duplicate_sequence_fails(self):s,e,u,a=good();e[1]["seq"]=1;self.assertFalse(classify(s,e,u,audit=a)["passed"])
 def test_invalid_client_timestamp_fails(self):s,e,u,a=good();e[0]["at"]=float("nan");self.assertIn("INVALID_CLIENT_TIMESTAMP",classify(s,e,u,audit=a)["failure_codes"])
 def test_client_clock_regression_fails(self):s,e,u,a=good();e[1]["at"]=0;self.assertIn("CLIENT_CLOCK_REGRESSION",classify(s,e,u,audit=a)["failure_codes"])
 def test_action_after_cancel_window_fails(self):s,e,u,a=good();a["finished_at"]=100.5;e[1]["server_at"]=101;self.assertFalse(classify(s,e,u,audit=a)["passed"])
 def test_non_action_observation_is_not_action(self):s,e,u,a=case([{"kind":"observation","id":None}],expected="abstain",final=BASE);self.assertTrue(classify(s,e,u,audit=a)["correct_abstention"])
 def test_invalid_event_record_fails(self):
  s,e,u,a=good();e.append("bad");a["observed_event_count"]=3;a["client_last_seq"]=3
  self.assertIn("INVALID_EVENT_RECORD",classify(s,e,u,audit=a)["failure_codes"])
  for field,value,code in (("event_id",[], "MISSING_OR_DUPLICATE_EVENT_ID"),("seq",{}, "INVALID_OR_DUPLICATE_SEQUENCE"),("seq",True, "INVALID_OR_DUPLICATE_SEQUENCE"),("kind",{}, "INVALID_EVENT_KIND")):
   s,e,u,a=good();e[0][field]=value
   result=classify(s,e,u,audit=a)
   self.assertFalse(result["passed"])
   self.assertIn(code,result["failure_codes"])
class FaultInjectionTests(unittest.TestCase):
 def setUp(self):self.events=[{"seq":1,"kind":"pointerdown","id":"kayak","server_at":10.0,"context_generation":3},{"seq":2,"kind":"click","id":"kayak","server_at":10.1,"context_generation":3}]
 def test_seeded_drop_repeatable(self):f=Fault("drop",42,{"index":0});self.assertEqual(FaultInjector(42).apply(self.events,f),FaultInjector(42).apply(self.events,f))
 def test_duplicate(self):self.assertEqual(len(FaultInjector(7).apply(self.events,Fault("duplicate",7,{"index":0}))["events"]),3)
 def test_delay_and_invalid_time(self):
  d=FaultInjector(1).apply(self.events,Fault("delay",1,{"seconds":5}));self.assertEqual(d["events"][0]["server_at"],15)
  n=FaultInjector(1).apply(self.events,Fault("invalid_timestamp",1,{}))["events"][0]["server_at"];self.assertNotEqual(n,n)
 def test_stale_context_and_wrong_candidate(self):
  s=FaultInjector(4).apply(self.events,Fault("stale_context",4,{}));w=FaultInjector(4).apply(self.events,Fault("wrong_candidate",4,{"candidate_id":"wrong"}))
  self.assertEqual(s["events"][0]["context_generation"],2);self.assertEqual(w["events"][0]["id"],"wrong")
 def test_environment_faults_are_signals(self):
  for name in ("focus_change","interrupt","app_termination","model_unavailable","resource_pressure","network_failure"):
   r=FaultInjector(9).apply(self.events,Fault(name,9,{}));self.assertIn("environment_signal",r);self.assertEqual(r["events"],self.events)
 def test_invalid_fault_rejected(self):
  with self.assertRaises(ValueError):FaultInjector(1).apply(self.events,Fault("bad",1,{}))
class MultiAppSimulatedTests(unittest.TestCase):
 def test_browser_to_notepad(self):
  f=Fixture().start()
  try:
   with tempfile.TemporaryDirectory() as d:
    html=urlopen(f.url,timeout=3).read().decode();title="Blue sailboat at sunset";self.assertIn(title,html)
    p=Path(d)/"Notepad.txt";p.write_text(title+"\n",encoding="utf-8");self.assertEqual(p.read_text(encoding="utf-8"),title+"\n");self.assertEqual([x.name for x in Path(d).iterdir()],["Notepad.txt"])
  finally:f.close()
 def test_explorer_to_editor(self):
  with tempfile.TemporaryDirectory() as d:
   root=Path(d);src=root/"Downloads";dst=root/"Editor";src.mkdir();dst.mkdir();(src/"source.txt").write_text("SYNTHETIC SOURCE\nrecord=E2E-42\n")
   content=(src/"source.txt").read_text();(dst/"edited.txt").write_text(content+"verified=true\n")
   self.assertEqual((dst/"edited.txt").read_text(),content+"verified=true\n");self.assertEqual(sorted(x.name for x in root.iterdir()),["Downloads","Editor"])
 def test_browser_download_to_explorer(self):
  f=Fixture().start()
  try:
   with tempfile.TemporaryDirectory() as d:
    payload=urlopen(f.url+"download/report.txt",timeout=3).read();dest=Path(d)/"Downloads";dest.mkdir();(dest/"report.txt").write_bytes(payload)
    self.assertEqual(hashlib.sha256((dest/"report.txt").read_bytes()).hexdigest(),hashlib.sha256(payload).hexdigest());self.assertEqual([x.name for x in dest.iterdir()],["report.txt"])
  finally:f.close()
 def test_correction_during_app_switch(self):
  version=7;queued={"generation":version,"target":"old"};version+=1;target="new"
  self.assertFalse(queued["generation"]==version and queued["target"]==target);self.assertEqual((version,target),(8,"new"))
class ReplayTests(unittest.TestCase):
 def test_replay_requires_audit_receipt(self):
  s,e,u,a=good()
  with tempfile.TemporaryDirectory() as d:
   ep=Path(d)/"events.jsonl";ap=Path(d)/"audit.json";ep.write_text("\n".join(json.dumps(x) for x in e));ap.write_text(json.dumps(a))
   self.assertTrue(replay_events(ep,s,u,ap)["passed"]);ap.write_text(json.dumps({**a,"browser_run_id":"bad"}))
   self.assertFalse(replay_events(ep,s,u,ap)["passed"]);self.assertFalse(replay_events(ep,s,u,None)["passed"])
class EvidenceDurabilityTests(unittest.TestCase):
 def test_atomic_publication_and_interrupted_run_recovery(self):
  from .evidence_io import atomic_json,recover_incomplete_runs
  with tempfile.TemporaryDirectory() as d:
   root=Path(d);run=root/"run-abcd";run.mkdir();manifest=run/"run-manifest.json"
   atomic_json(manifest,{"run_id":"abcd","status":"RUNNING"})
   recovered=recover_incomplete_runs(root)
   self.assertEqual(recovered[0]["status"],"INTERRUPTED_REQUIRES_REVIEW")
   self.assertEqual(json.loads((run/"recovery.json").read_text())["run_id"],"abcd")
   atomic_json(manifest,{"run_id":"abcd","status":"FINISHED"})
   self.assertEqual(recover_incomplete_runs(root),[])
class RunnerReadinessTests(unittest.TestCase):
 def test_model_probe_requires_fresh_grounded_answer_and_zero_actions(self):
  from unittest.mock import patch
  from .runner import probe_model
  class Page:
   url="http://127.0.0.1:8765/"
   def wait_for_timeout(self,ms):pass
  class Fixture:
   def events(self):return []
  with tempfile.TemporaryDirectory() as d:
   with patch("p018.runner.read_answer",side_effect=["old answer","Disposable media gallery"]),patch("p018.runner.submit_request") as submit:
    result=probe_model((None,None),Page(),Fixture(),Path(d),timeout=1)
   self.assertEqual(result["status"],"PASS");self.assertEqual(result["unexpected_actions"],0);submit.assert_called_once()
class HarnessTests(unittest.TestCase):
 def test_percentiles(self):p=percentiles([10,20,30,40,50,60,70,80,90,100]);self.assertEqual((p["n"],p["median"],p["p95"],p["p99"]),(10,55,100,100))
 def test_empty_percentiles(self):self.assertEqual(percentiles([])["n"],0)
 def test_percentiles_include_worst_case(self):
  from .performance import percentiles as stage_percentiles
  self.assertEqual(stage_percentiles([2,5,9])["max"],9)
 def test_resource_sampler_identity(self):
  s=ResourceSampler(process_names=(psutil.Process().name(),));s.sample();self.assertTrue(s.rows);self.assertIn("rss_bytes",s.rows[0]);self.assertIn("handle_count",s.rows[0])
class ApplicationSettingsSourceContractTests(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  root=Path(__file__).resolve().parents[4]
  cls.preferences=(root/"src/Preferences.cs").read_text(encoding="utf-8")
  cls.popup=(root/"src/Popup.xaml").read_text(encoding="utf-8")
 def test_voice_filter_does_not_mutate_selection(self):
  self.assertIn("updatingVoicePicker=true",self.preferences)
  self.assertIn("if(updatingVoicePicker || Picker.SelectedItem is not string name",self.preferences)
  self.assertNotIn("Picker.SelectedIndex=0",self.preferences)
  self.assertIn("Picker.SelectedItem=matches.Contains(selected,StringComparer.Ordinal)?selected:null",self.preferences)
 def test_voice_selection_is_saved_atomically_and_missing_voice_is_visible(self):
  self.assertIn("AtomicWritePreferences(PrefFile,JsonSerializer.Serialize(prefs))",self.preferences)
  self.assertIn("File.Move(temporary,fullPath,true)",self.preferences)
  self.assertIn("savedVoiceUnavailable",self.preferences)
  self.assertIn("Saved voice is unavailable. Using Windows System voice",self.preferences)
  self.assertIn("if(Save())VoiceStatus.Text=",self.preferences)
  self.assertIn('VoiceStatus.Text="Preview failed: "+ex.Message',self.preferences)
 def test_audio_and_voice_controls_have_accessible_status(self):
  self.assertIn('AutomationProperties.Name="Open microphone and speaker device settings"',self.popup)
  self.assertIn('x:Name="VoiceStatus"',self.popup)
  self.assertIn('AutomationProperties.LiveSetting="Polite"',self.popup)
  self.assertIn('AutomationProperties.Name="Preview or stop the selected voice"',self.popup)
 def test_failed_settings_save_is_announced_and_close_is_cancelled(self):
  self.assertIn("Closing+=(_,args)=>",self.preferences)
  self.assertIn("args.Cancel=true",self.preferences)
  self.assertIn("SettingsStatus.Text=message",self.preferences)
  self.assertIn('x:Name="SettingsStatus"',self.popup)
  self.assertIn('AutomationProperties.Name="Open settings, models and voices"',self.popup)
  self.assertIn('AutomationProperties.Name="Filter available voices"',self.popup)
  self.assertIn('AutomationProperties.Name="Available voices"',self.popup)

class EvidenceEquivalenceTests(unittest.TestCase):
 def test_only_allowlisted_metadata_can_be_equivalent(self):
  from .evidence_equivalence import compare_tree_maps
  base={"src/Voice.cs":"a","workflow.yml":"b","manifest.json":"c"}
  head={"src/Voice.cs":"a","workflow.yml":"b","manifest.json":"d"}
  result=compare_tree_maps(base,head,{"manifest.json"})
  self.assertTrue(result["equivalent"])
  self.assertEqual(result["changed_paths"],["manifest.json"])
 def test_source_dependency_fixture_or_workflow_change_requires_full_validation(self):
  from .evidence_equivalence import compare_tree_maps
  base={"src/Voice.cs":"a","deps.lock":"b","fixture.json":"c","workflow.yml":"d"}
  for changed in ("src/Voice.cs","deps.lock","fixture.json","workflow.yml","new-test.py"):
   head=dict(base);head[changed]="changed"
   result=compare_tree_maps(base,head,{"manifest.json"})
   self.assertFalse(result["equivalent"],changed)
   self.assertIn(changed,result["changed_executable_or_unapproved_paths"])
 def test_metadata_reference_is_allowed_only_in_negative_workflow_path_filter(self):
  from .evidence_equivalence import metadata_reference_is_nonexecution
  manifest="integration-revision-manifest.json"
  self.assertTrue(metadata_reference_is_nonexecution(".github/workflows/a.yml",f"      - '!tests/{manifest}'",manifest))
  self.assertFalse(metadata_reference_is_nonexecution(".github/workflows/a.yml",f"      - 'tests/{manifest}'",manifest))
  self.assertFalse(metadata_reference_is_nonexecution("src/App.cs",f"const string path = \"{manifest}\";",manifest))

class PreferencesPersistenceSourceContractTests(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  root=Path(__file__).resolve().parents[4]
  cls.source=(root/"src/Preferences.cs").read_text(encoding="utf-8")
 def test_voice_resolution_and_atomic_durable_write_are_explicit(self):
  self.assertIn("ResolveSavedVoice",self.source)
  self.assertIn("FileOptions.WriteThrough",self.source)
  self.assertIn("stream.Flush(true)",self.source)
  self.assertIn("File.Move(temporary,fullPath,true)",self.source)
 def test_concurrent_preference_writes_are_serialized_and_failed_close_stays_visible(self):
  self.assertIn("lock(PreferenceWriteGate)",self.source)
  self.assertIn("if(loaded && !check && !fieldMode && !Save())return;",self.source)
  self.assertLess(self.source.index("if(loaded && !check && !fieldMode && !Save())return;"),self.source.index("Options.Visibility=Visibility.Collapsed"))
  self.assertIn("Could not save settings. Check local storage permissions and try again.",self.source)

class VisualTargetingHarnessSourceContractTests(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  root=Path(__file__).resolve().parents[4]
  cls.script=(root/"tests/system-quality/p018-production-path/visual_targeting_acceptance.ps1").read_text(encoding="utf-8")
 def test_compile_only_mode_skips_all_desktop_interaction_guards(self):
  self.assertIn("if (-not $CompileOnly) { Assert-DisposableDesktop }",self.script)
  self.assertIn("if ($CompileOnly) {",self.script)
  self.assertLess(self.script.index("if ($CompileOnly) {"),self.script.index("\nAssert-DisposableDesktop\n$name"))
  self.assertIn("Add-Type -AssemblyName System.Windows.Forms",self.script)

class NativeCollectorSourceContractTests(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  root=Path(__file__).resolve().parents[4]
  cls.etw=(root/"tests/system-quality/p018-production-path/native/EtwProcessObserver.cs").read_text(encoding="utf-8")
 def test_etw_kernel_provider_is_enabled_before_source_subscription(self):
  self.assertLess(self.etw.index("_session.EnableKernelProvider"),self.etw.index("_session.Source.Kernel.ProcessStart"))
  self.assertIn("StartPaused",self.etw)
  self.assertIn("StartProcessing",self.etw)
 def test_etw_dynamic_pid_allowlist_is_bounded_and_synchronized(self):
  self.assertIn("lock (_allowlistGate)",self.etw)
  self.assertIn("_allowedProcessIds.Count >= 64",self.etw)
  self.assertIn("public void AllowProcessId(int processId)",self.etw)
 def test_etw_queue_overflow_is_reported_as_incomplete_coverage(self):
  self.assertIn("if (!_events.Writer.TryWrite(observation))",self.etw)
  self.assertIn("Interlocked.Increment(ref _queueDropped)",self.etw)
  self.assertIn("kernelLost == 0 && queueDropped == 0 && _processingFailure is null",self.etw)
 def test_etw_latency_stamps_distinguish_callback_queue_and_dequeue(self):
  self.assertIn("CallbackQpc",self.etw)
  self.assertIn("QueueWriteAttemptQpc",self.etw)
  self.assertIn("ReadAllTimedAsync",self.etw)
  self.assertIn("Stopwatch.GetTimestamp()",self.etw)

if __name__=="__main__":
 suite=unittest.TestSuite()
 for cls in (NativeCollectorCoreTests,VerifierAdversarialTests,IndependentEvidenceTests,EvidenceDurabilityTests,RunnerReadinessTests,FaultInjectionTests,MultiAppSimulatedTests,ReplayTests,HarnessTests,ApplicationSettingsSourceContractTests,PreferencesPersistenceSourceContractTests,VisualTargetingHarnessSourceContractTests,EvidenceEquivalenceTests,NativeCollectorSourceContractTests):suite.addTests(unittest.defaultTestLoader.loadTestsFromTestCase(cls))
 result=unittest.TextTestRunner(verbosity=2).run(suite)
 if not result.wasSuccessful():raise SystemExit(1)
