from __future__ import annotations
import argparse, asyncio, json, os, platform, statistics, subprocess, sys, time
from pathlib import Path
import psutil
from .evidence_io import atomic_json

REQUIRED_STAGES=("desktop_capture","ocr","speech_recognition","model_inference","reasoning","native_execution","speech_playback","interruption")
METRIC_KEYS=("cold_start_ms","warm_start_ms","capture_to_context_ms","speech_to_understanding_ms",
 "time_to_first_model_output_ms","end_to_end_verified_action_ms","interruption_latency_ms",
 "alloc_bytes","gc_gen0","gc_gen1","gc_gen2","queue_depth_max","dropped_observations","resource_recovery_ms")

def percentiles(values):
    xs=sorted(float(x) for x in values if isinstance(x,(int,float)) and not isinstance(x,bool))
    if not xs:return {"n":0,"p50":None,"p95":None,"p99":None}
    def q(p):
        pos=(len(xs)-1)*p;lo=int(pos);hi=min(lo+1,len(xs)-1);f=pos-lo
        return round(xs[lo]*(1-f)+xs[hi]*f,3)
    return {"n":len(xs),"p50":q(.50),"p95":q(.95),"p99":q(.99)}

def counterbalanced_orders(conditions,repetitions):
    if not conditions or len(set(conditions))!=len(conditions):raise ValueError("Conditions must be unique and nonempty.")
    return [conditions[i%len(conditions):]+conditions[:i%len(conditions)] for i in range(repetitions)]

def hardware_snapshot():
    vm=psutil.virtual_memory()
    gpu={"status":"UNAVAILABLE","samples":[]}
    try:
        out=subprocess.check_output(["nvidia-smi","--query-gpu=utilization.gpu,memory.used","--format=csv,noheader,nounits"],text=True,stderr=subprocess.DEVNULL,timeout=2)
        rows=[]
        for line in out.splitlines():
            a,b=[x.strip() for x in line.split(",")[:2]];rows.append({"utilization_pct":float(a),"vram_used_mib":float(b)})
        gpu={"status":"AVAILABLE","samples":rows}
    except Exception as e:gpu={"status":"UNAVAILABLE","reason":type(e).__name__,"samples":[]}
    return {"platform":platform.platform(),"python":sys.version,"processor":platform.processor(),
      "cpu_count":psutil.cpu_count(),"ram_total_bytes":vm.total,"gpu":gpu}

async def _run_stage(stage,context):
    command=stage.get("command")
    if not isinstance(command,list) or not command:raise ValueError("Missing argv command for stage "+str(stage.get("name")))
    env=os.environ.copy()
    env.update({"GODVIEW_P018_CONDITION":context["condition"],"GODVIEW_P018_TRIAL":str(context["trial"]),
      "GODVIEW_P018_SEED":str(context["seed"]),"GODVIEW_P018_WORKLOAD_ID":context["workload_id"],
      "GODVIEW_P018_STAGE":stage["name"]})
    start=time.perf_counter_ns()
    proc=await asyncio.create_subprocess_exec(*map(str,command),stdout=asyncio.subprocess.PIPE,
      stderr=asyncio.subprocess.PIPE,env=env)
    try:
        stdout,stderr=await asyncio.wait_for(proc.communicate(),timeout=float(stage.get("timeout_seconds",120)))
        wall=(time.perf_counter_ns()-start)/1e6
        if proc.returncode!=0:raise RuntimeError(f'{stage["name"]} exited {proc.returncode}: {stderr.decode(errors="replace")[-1200:]}')
        lines=[x for x in stdout.decode(errors="replace").splitlines() if x.strip()]
        if not lines:raise RuntimeError(f'{stage["name"]} emitted no JSON metrics.')
        metrics=json.loads(lines[-1])
        if not isinstance(metrics,dict):raise RuntimeError(f'{stage["name"]} metrics must be a JSON object.')
        return {"stage":stage["name"],"wall_ms":round(wall,3),"metrics":metrics,"return_code":proc.returncode}
    except BaseException:
        if proc.returncode is None:
            proc.kill()
            try:await asyncio.wait_for(proc.wait(),timeout=5)
            except Exception:pass
        raise

async def _resource_sampler(stop,rows):
    root=psutil.Process()
    while not stop.is_set():
        members=[root]
        try:members += root.children(recursive=True)
        except (psutil.Error, OSError):pass
        live=[]
        for p in members:
            try:
                with p.oneshot():
                    live.append({"pid":p.pid,"cpu_pct":p.cpu_percent(None),"rss_bytes":p.memory_info().rss,
                      "threads":p.num_threads(),"handles":getattr(p,"num_handles",lambda:None)()})
            except (psutil.Error,OSError):continue
        rows.append({"at":time.perf_counter(),"processes":live,
          "cpu_pct":sum(x["cpu_pct"] for x in live),"rss_bytes":sum(x["rss_bytes"] for x in live),
          "threads":sum(x["threads"] for x in live),"handles":sum(x["handles"] or 0 for x in live)})
        try:await asyncio.wait_for(stop.wait(),timeout=.1)
        except asyncio.TimeoutError:pass

async def run_trial(config,condition,trial,seed):
    context={"condition":condition,"trial":trial,"seed":seed,"workload_id":config["workload_id"]}
    samples=[];stop=asyncio.Event();sampler=asyncio.create_task(_resource_sampler(stop,samples))
    started=time.perf_counter()
    try:
        results=await asyncio.gather(*[_run_stage(s,context) for s in config["stages"]])
    finally:
        stop.set();await sampler
    elapsed=(time.perf_counter()-started)*1000
    def peak(k):return max((r[k] for r in samples),default=0)
    resource={"cpu_pct_peak":max((r["cpu_pct"] for r in samples),default=0),
      "rss_peak_bytes":peak("rss_bytes"),"threads_peak":peak("threads"),"handles_peak":peak("handles"),
      "sample_count":len(samples)}
    metrics={}
    for result in results:
        metrics[result["stage"]]=result["metrics"]
    flattened={}
    for result in results:
        for k,v in result["metrics"].items():
            if isinstance(v,(int,float)) and not isinstance(v,bool):flattened.setdefault(k,[]).append(v)
    for k,vals in flattened.items():metrics.setdefault("aggregates",{})[k]=sum(vals)
    return {"condition":condition,"trial":trial,"seed":seed,"elapsed_ms":round(elapsed,3),
      "stage_results":results,"stage_metrics":metrics,"resource":resource}

def _summarize(rows):
    metrics={}
    for row in rows:
        metrics.setdefault("end_to_end_wall_ms",[]).append(row["elapsed_ms"])
        metrics.setdefault("cpu_pct_peak",[]).append(row["resource"]["cpu_pct_peak"])
        metrics.setdefault("rss_peak_bytes",[]).append(row["resource"]["rss_peak_bytes"])
        metrics.setdefault("threads_peak",[]).append(row["resource"]["threads_peak"])
        metrics.setdefault("handles_peak",[]).append(row["resource"]["handles_peak"])
        for stage in row["stage_results"]:
            metrics.setdefault(stage["stage"]+".wall_ms",[]).append(stage["wall_ms"])
            for k,v in stage["metrics"].items():
                if isinstance(v,(int,float)) and not isinstance(v,bool):metrics.setdefault(k,[]).append(v)
    return {k:percentiles(v) for k,v in metrics.items()}

async def run_benchmark(config,out,smoke=False):
    required=("source_commit","workload_id","model_id","model_hash","runtime")
    missing=[k for k in required if not config.get(k)]
    if missing:raise ValueError("Reproducibility metadata missing: "+",".join(missing))
    names={s.get("name") for s in config.get("stages",[])}
    missing_stages=set(REQUIRED_STAGES)-names
    if missing_stages:raise ValueError("Whole-system stages missing: "+",".join(sorted(missing_stages)))
    count=int(config.get("sample_count",20))
    if count<20 and not smoke:raise ValueError("At least 20 paired samples per condition are required.")
    conditions=config.get("conditions",["baseline","candidate"])
    orders=counterbalanced_orders(conditions,count)
    results={c:[] for c in conditions};schedule=[]
    for i,order in enumerate(orders):
        seed=int(config.get("seed",1000))+i
        schedule.append({"pair":i,"order":order,"seed":seed})
        for condition in order:
            results[condition].append(await run_trial(config,condition,i,seed))
    summary={c:_summarize(rows) for c,rows in results.items()}
    comparison={}
    if "baseline" in summary and "candidate" in summary:
        for metric,base in summary["baseline"].items():
            cand=summary["candidate"].get(metric)
            if cand and base["p50"] not in (None,0) and cand["p50"] is not None:
                comparison[metric]={"baseline_p50":base["p50"],"candidate_p50":cand["p50"],
                  "p50_improvement_pct":round((base["p50"]-cand["p50"])/base["p50"]*100,2)}
    output={"schema_version":1,"classification":"COMPONENT_HARNESS_ONLY" if smoke else "ADAPTER_MEASUREMENT",
      "production_measurement":False,"metadata":{**{k:config[k] for k in required},"runtime_settings":config.get("runtime_settings",{}),
      "hardware_declared":config.get("hardware",{}),"hardware_observed":hardware_snapshot()},
      "sample_count_per_condition":count,"counterbalanced_schedule":schedule,"results":results,
      "summary":summary,"comparison_candidate_vs_baseline":comparison,
      "required_stage_names":list(REQUIRED_STAGES),"limitations":["Results are only as representative as the supplied stage adapters.",
      "Synthetic smoke adapters validate the harness, not Godview performance.",
      "Whole-system improvement requires the same frozen workload, model hash, runtime and hardware across conditions."]}
    atomic_json(Path(out),output)
    return output

def main():
    p=argparse.ArgumentParser();p.add_argument("config",type=Path);p.add_argument("--out",type=Path,required=True)
    a=p.parse_args();config=json.loads(a.config.read_text(encoding="utf-8"))
    result=asyncio.run(run_benchmark(config,a.out,smoke=False))
    print(json.dumps({"sample_count_per_condition":result["sample_count_per_condition"],"out":str(a.out)},indent=2))

if __name__=="__main__":main()
