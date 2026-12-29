from __future__ import annotations
import argparse,json
from pathlib import Path
from .verifier import classify
def replay_events(events_path:Path,scenario:dict,final_url:str,audit_path:Path|None=None):
 events=[json.loads(x) for x in events_path.read_text(encoding="utf-8").splitlines() if x.strip()]
 audit=json.loads(audit_path.read_text(encoding="utf-8")) if audit_path else None
 return classify(scenario,events,final_url,audit=audit)
def main():
 ap=argparse.ArgumentParser(description="Replay a saved action ledger with its audit receipt.")
 ap.add_argument("--events",required=True);ap.add_argument("--audit",required=True);ap.add_argument("--scenario",required=True);ap.add_argument("--final-url",required=True)
 ap.add_argument("--manifest",default=str(Path(__file__).resolve().parents[1]/"scenarios.json"))
 a=ap.parse_args();manifest=json.loads(Path(a.manifest).read_text(encoding="utf-8"));s=next((x for x in manifest["scenarios"] if x["id"]==a.scenario),None)
 if s is None:raise SystemExit("Unknown scenario ID: "+a.scenario)
 r=replay_events(Path(a.events),s,a.final_url,Path(a.audit));print(json.dumps(r,indent=2));return 0 if r["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
