from __future__ import annotations
import json
from pathlib import Path
from .evidence_io import atomic_write
class FirstActionRecorder:
    """Append-only event ledger; client sequence determines first observed action."""
    def __init__(self,path:Path):self.path=path;self.first=None;self.all=[]
    def ingest(self,events):
        ordered=sorted(events,key=lambda e:(e.get("seq",10**18),e.get("at",10**18),e.get("server_at",10**18)))
        for e in ordered:
            self.all.append(e)
            if self.first is None and e.get("kind") in {"pointerdown","click","submit","navigate"}:self.first=e
    def flush(self):
        self.path.parent.mkdir(parents=True,exist_ok=True)
        payload="".join(json.dumps(e,ensure_ascii=False)+"\n" for e in self.all).encode("utf-8")
        atomic_write(self.path,payload)
    def snapshot(self):
        physical=[e for e in self.all if e.get("kind")=="pointerdown"]
        if not physical:physical=[e for e in self.all if e.get("kind") in {"click","submit","navigate"}]
        return {"first_action":self.first,"actions":len(physical)}
