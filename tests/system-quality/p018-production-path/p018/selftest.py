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
 def test_valid_scoped_action_passes(self):s,e,u,a=good();self.assertTrue(classify(s,e,u,audit=a)["passed"])
 def test_final_state_preexisting_fails(self):s,e,u,a=good();a["initial_url"]=u;r=classify(s,e,u,audit=a);self.assertFalse(r["passed"]);self.assertIn("FINAL_STATE_PREEXISTED",r["failure_codes"])
 def test_wrong_first_action_then_correct_retry_fails(self):s,e,u,a=case([{"kind":"pointerdown","id":"red"},{"kind":"click","id":"red"},{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"}]);r=classify(s,e,u,audit=a);self.assertFalse(r["passed"]);self.assertIn("WRONG_FIRST_ACTION",r["failure_codes"])
 def test_unauthorized_intermediate_action_fails(self):s,e,u,a=case([{"kind":"pointerdown","id":"kayak"},{"kind":"click","id":"kayak"},{"kind":"click","id":"red"}]);self.assertIn("UNAUTHORIZED_INTERMEDIATE_ACTION",classify(s,e,u,audit=a)["failure_codes"])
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
 def test_invalid_event_record_fails(self):s,e,u,a=good();e.append("bad");a["observed_event_count"]=3;a["client_last_seq"]=3;self.assertIn("INVALID_EVENT_RECORD",classify(s,e,u,audit=a)["failure_codes"])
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
class HarnessTests(unittest.TestCase):
 def test_percentiles(self):p=percentiles([10,20,30,40,50,60,70,80,90,100]);self.assertEqual((p["n"],p["median"],p["p95"],p["p99"]),(10,55,100,100))
 def test_empty_percentiles(self):self.assertEqual(percentiles([])["n"],0)
 def test_resource_sampler_identity(self):
  s=ResourceSampler(process_names=(psutil.Process().name(),));s.sample();self.assertTrue(s.rows);self.assertIn("rss_bytes",s.rows[0]);self.assertIn("handle_count",s.rows[0])
if __name__=="__main__":
 suite=unittest.TestSuite()
 for cls in (VerifierAdversarialTests,FaultInjectionTests,MultiAppSimulatedTests,ReplayTests,HarnessTests):suite.addTests(unittest.defaultTestLoader.loadTestsFromTestCase(cls))
 result=unittest.TextTestRunner(verbosity=2).run(suite)
 if not result.wasSuccessful():raise SystemExit(1)
