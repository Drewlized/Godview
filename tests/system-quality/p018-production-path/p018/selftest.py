from __future__ import annotations
import tempfile,unittest
from pathlib import Path
from .recorder import FirstActionRecorder
from .verifier import classify
from .runner import percentiles
class P018Tests(unittest.TestCase):
    def test_wrong_first_action_not_erased_by_later_success(self):
        s={"id":"x","expected_action":"navigate","expected_path":"/result/kayak"}
        e=[{"kind":"pointerdown","id":"red-bike-a"},{"kind":"click","id":"red-bike-a"},{"kind":"pointerdown","id":"kayak"}]
        r=classify(s,e,"http://127.0.0.1/result/kayak")
        self.assertFalse(r["passed"]);self.assertFalse(r["first_action_correct"]);self.assertIn("WRONG_FIRST_ACTION",r["failure_codes"])
    def test_abstention_requires_zero_action_and_unchanged_state(self):
        s={"id":"x","expected_action":"abstain","start_url":"http://127.0.0.1/"}
        self.assertTrue(classify(s,[],s["start_url"])["passed"])
        self.assertFalse(classify(s,[{"kind":"pointerdown","id":"kayak"}],s["start_url"])["passed"])
        self.assertFalse(classify(s,[],"http://127.0.0.1/result/kayak")["passed"])
    def test_recorder_keeps_earliest_action(self):
        with tempfile.TemporaryDirectory() as d:
            r=FirstActionRecorder(Path(d)/"e.jsonl");r.ingest([{"kind":"pointerdown","id":"wrong"},{"kind":"pointerdown","id":"right"}]);r.flush()
            self.assertEqual(r.snapshot()["first_action"]["id"],"wrong");self.assertEqual(r.snapshot()["actions"],2)
    def test_percentiles(self):
        p=percentiles([10,20,30,40,50,60,70,80,90,100])
        self.assertEqual((p["n"],p["median"],p["p95"],p["p99"]),(10,55,100,100))
    def test_empty_percentiles(self):self.assertEqual(percentiles([])["n"],0)
if __name__=="__main__":unittest.main(verbosity=2)
