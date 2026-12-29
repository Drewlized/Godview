from __future__ import annotations
import argparse,json
from pathlib import Path
from .verifier import classify
def replay_events(events_path:Path,scenario:dict,final_url:str)->dict:
    events=[]
    for line in events_path.read_text(encoding="utf-8").splitlines():
        if line.strip():events.append(json.loads(line))
    return classify(scenario,events,final_url)
def main():
    ap=argparse.ArgumentParser(description="Deterministically replay a saved P0-18 event ledger through the independent verifier.")
    ap.add_argument("--events",required=True);ap.add_argument("--scenario",required=True);ap.add_argument("--final-url",required=True)
    ap.add_argument("--manifest",default=str(Path(__file__).resolve().parents[1]/"scenarios.json"))
    a=ap.parse_args();manifest=json.loads(Path(a.manifest).read_text(encoding="utf-8"))
    scenario=next((s for s in manifest["scenarios"] if s["id"]==a.scenario),None)
    if scenario is None:raise SystemExit("Unknown scenario ID: "+a.scenario)
    result=replay_events(Path(a.events),scenario,a.final_url)
    print(json.dumps(result,indent=2));return 0 if result["passed"] else 1
if __name__=="__main__":raise SystemExit(main())
