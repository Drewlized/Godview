from __future__ import annotations
import copy,random
from dataclasses import dataclass
@dataclass(frozen=True)
class Fault:
 name:str
 seed:int
 parameters:dict
class FaultInjector:
 SUPPORTED={"delay","drop","duplicate","invalid_timestamp","stale_context","wrong_candidate","focus_change","interrupt","app_termination","model_unavailable","resource_pressure","network_failure"}
 def __init__(self,seed:int):self.seed=seed
 def apply(self,events,fault:Fault):
  if fault.name not in self.SUPPORTED:raise ValueError("unsupported fault: "+fault.name)
  if fault.seed!=self.seed:raise ValueError("fault seed does not match injector seed")
  rng=random.Random(self.seed);out=copy.deepcopy(list(events));p=fault.parameters
  if fault.name=="delay":
   for e in out:e["server_at"]=float(e.get("server_at",0))+float(p.get("seconds",1.0))
  elif fault.name=="drop":
   if out:out.pop(int(p.get("index",rng.randrange(len(out))))%len(out))
  elif fault.name=="duplicate":
   if out:
    i=int(p.get("index",0))%len(out);out.insert(i+1,copy.deepcopy(out[i]))
  elif fault.name=="invalid_timestamp":
   if out:out[int(p.get("index",0))%len(out)]["server_at"]=float("nan")
  elif fault.name=="stale_context":
   for e in out:e["context_generation"]=max(0,int(e.get("context_generation",1))-1)
  elif fault.name=="wrong_candidate":
   if out:
    e=next((x for x in out if x.get("kind")=="pointerdown"),out[0]);e["id"]=p.get("candidate_id","wrong-target")
  signals={"focus_change":"FOCUS_CHANGED","interrupt":"REQUEST_INTERRUPTED","app_termination":"APPLICATION_TERMINATED","model_unavailable":"MODEL_UNAVAILABLE","resource_pressure":"RESOURCE_PRESSURE","network_failure":"NETWORK_UNAVAILABLE"}
  state={"injected":fault.name,"seed":self.seed,"parameters":copy.deepcopy(p),"events":out}
  if fault.name in signals:state["environment_signal"]=signals[fault.name]
  return state
