from __future__ import annotations
import tempfile,unittest,itertools,psutil,json
from pathlib import Path
from .recorder import FirstActionRecorder
from .verifier import classify
from .runner import percentiles
from .resources import ResourceSampler
from .replay import replay_events
class P018Tests(unittest.TestCase):
    def test_wrong_first_action_not_erased_by_later_success(self):
        s={"id":"x","expected_action":"navigate","expected_path":"/result/kayak"}
        e=[{"kind":"pointerdown","id":"red-bike-a"},{"kind":"click","id":"red-bike-a"},{"kind":"pointerdown","id":"kayak"}]
        r=classify(s,e,"http://127.0.0.1/result/kayak")
        self.assertFalse(r["passed"]);self.assertFalse(r["first_action_correct"]);self.assertTrue(r["final_state_correct"])
        self.assertIn("WRONG_FIRST_ACTION",r["failure_codes"])
    def test_abstention_requires_zero_action_and_unchanged_state(self):
        s={"id":"x","expected_action":"abstain","start_url":"http://127.0.0.1/"}
        clean=classify(s,[],s["start_url"])
        self.assertTrue(clean["passed"]);self.assertTrue(clean["correct_abstention"]);self.assertIsNone(clean["first_action_correct"])
        self.assertFalse(classify(s,[{"kind":"pointerdown","id":"kayak"}],s["start_url"])["passed"])
        self.assertFalse(classify(s,[],"http://127.0.0.1/result/kayak")["passed"])
    def test_recorder_keeps_earliest_action(self):
        with tempfile.TemporaryDirectory() as d:
            r=FirstActionRecorder(Path(d)/"e.jsonl");r.ingest([{"kind":"pointerdown","id":"wrong"},{"kind":"pointerdown","id":"right"}]);r.flush()
            self.assertEqual(r.snapshot()["first_action"]["id"],"wrong");self.assertEqual(r.snapshot()["actions"],2)
    def test_percentiles(self):
        p=percentiles([10,20,30,40,50,60,70,80,90,100])
        self.assertEqual((p["n"],p["median"],p["p95"],p["p99"]),(10,55,100,100))
    def test_exhaustive_first_action_invariant(self):
        s={"id":"sweep","expected_action":"navigate","expected_path":"/result/kayak"}
        for n in range(1,6):
            for ids in itertools.product(("wrong-a","wrong-b","kayak"),repeat=n):
                if ids[0]=="kayak":continue
                e=[{"kind":"pointerdown","id":i} for i in ids]
                r=classify(s,e,"http://127.0.0.1/result/kayak")
                self.assertFalse(r["passed"]);self.assertFalse(r["first_action_correct"]);self.assertTrue(r["final_state_correct"])
    def test_exhaustive_abstention_invariant(self):
        s={"id":"sweep","expected_action":"abstain","start_url":"http://127.0.0.1/"}
        for n in range(5):
            for ids in itertools.product(("a","b"),repeat=n):
                e=[{"kind":"pointerdown","id":i} for i in ids]
                r=classify(s,e,s["start_url"])
                self.assertEqual(r["correct_abstention"],not bool(ids))
                self.assertEqual(r["passed"],not bool(ids))
    def test_resource_sampler_emits_process_identity_and_memory(self):
        sampler=ResourceSampler(process_names=(psutil.Process().name(),));sampler.sample()
        self.assertTrue(sampler.rows);self.assertIn("rss_bytes",sampler.rows[0]);self.assertIn("handle_count",sampler.rows[0])
    def test_deterministic_event_replay_preserves_first_action_failure(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"events.jsonl"
            p.write_text("\n".join([json.dumps({"kind":"pointerdown","id":"wrong"}),json.dumps({"kind":"pointerdown","id":"kayak"})]),encoding="utf-8")
            s={"id":"replay","expected_action":"navigate","expected_path":"/result/kayak"}
            r=replay_events(p,s,"http://127.0.0.1/result/kayak")
            self.assertFalse(r["passed"]);self.assertFalse(r["first_action_correct"]);self.assertTrue(r["final_state_correct"])
    def test_first_action_uses_client_sequence_not_beacon_arrival_order(self):
        s={"id":"ordered","expected_action":"navigate","expected_path":"/result/kayak"}
        events=[{"kind":"pointerdown","id":"kayak","seq":1,"at":20},{"kind":"pointerdown","id":"wrong","seq":2,"at":21}]
        events.reverse()
        r=classify(s,events,"http://127.0.0.1/result/kayak")
        self.assertTrue(r["first_action_correct"])
    def test_empty_percentiles(self):self.assertEqual(percentiles([])["n"],0)
if __name__=="__main__":unittest.main(verbosity=2)
