from __future__ import annotations
import argparse, asyncio, json, os, platform, statistics, subprocess, sys, time
from datetime import datetime, timezone
from pathlib import Path
import psutil
from .evidence_io import atomic_json

REQUIRED_STAGES=("application_startup","desktop_capture","perception","audio_processing","speech_recognition","context_preparation","model_inference","orchestration","native_execution","independent_verification","speech_playback","interruption_and_quiescence")
METRIC_KEYS=("cold_start_ms","warm_start_ms","application_ready_ms","capture_to_context_ms","speech_to_understanding_ms",
 "time_to_first_model_output_ms","end_to_end_verified_action_ms","synthesis_to_first_packet_ms","interruption_latency_ms",
 "cancellation_to_quiescence_ms","process_cpu_pct_peak","system_cpu_pct_peak","gpu_util_peak_pct","ram_peak_bytes","system_ram_available_min_bytes","vram_peak_mib",
 "alloc_bytes","gc_gen0","gc_gen1","gc_gen2","frame_age_p95_ms","frames_dropped","audio_packets_dropped","wer","cer",
 "targeting_correct_rate","targeting_wrong_count","verification_latency_ms","queue_depth_peak","queue_wait_ms","measurement_overhead_ms_avg",
 "collector_overhead_ms","resource_recovery_ms","instrumentation_overhead_pct")

def percentiles(values):
    xs=sorted(float(x) for x in values if isinstance(x,(int,float)) and not isinstance(x,bool))
    if not xs:return {"n":0,"p50":None,"p95":None,"p99":None}
    def q(p):
        pos=(len(xs)-1)*p;lo=int(pos);hi=min(lo+1,len(xs)-1);f=pos-lo
        return round(xs[lo]*(1-f)+xs[hi]*f,3)
    return {"n":len(xs),"p50":q(.50),"p95":q(.95),"p99":q(.99),"max":round(xs[-1],3)}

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

async def _run_stage(stage,context,scheduled_perf=None):
    command=stage.get("command")
    if not isinstance(command,list) or not command:raise ValueError("Missing argv command for stage "+str(stage.get("name")))
    env=os.environ.copy()
    env.update({"GODVIEW_P018_CONDITION":context["condition"],"GODVIEW_P018_TRIAL":str(context["trial"]),
      "GODVIEW_P018_SEED":str(context["seed"]),"GODVIEW_P018_WORKLOAD_ID":context["workload_id"],
      "GODVIEW_P018_STAGE":stage["name"],"GODVIEW_P018_EXECUTION_MODE":context.get("execution_mode","concurrent_contention")})
    if context.get("upstream_artifact_ref"):
        env["GODVIEW_P018_UPSTREAM_ARTIFACT_REF"]=context["upstream_artifact_ref"]
    scheduled_perf=scheduled_perf if scheduled_perf is not None else time.perf_counter()
    spawn_start=time.perf_counter()
    start=time.perf_counter_ns()
    proc=await asyncio.create_subprocess_exec(*map(str,command),stdout=asyncio.subprocess.PIPE,
      stderr=asyncio.subprocess.PIPE,env=env)
    start_perf=time.perf_counter()
    spawn_ms=(start_perf-spawn_start)*1000
    queue_delay_ms=max(0,(spawn_start-scheduled_perf)*1000)
    try:
        stdout,stderr=await asyncio.wait_for(proc.communicate(),timeout=float(stage.get("timeout_seconds",120)))
        finished_perf=time.perf_counter()
        wall=(time.perf_counter_ns()-start)/1e6
        execution_wall_ms=(finished_perf-start_perf)*1000
        if proc.returncode!=0:raise RuntimeError(f'{stage["name"]} exited {proc.returncode}: {stderr.decode(errors="replace")[-1200:]}')
        lines=[x for x in stdout.decode(errors="replace").splitlines() if x.strip()]
        if not lines:raise RuntimeError(f'{stage["name"]} emitted no JSON metrics.')
        metrics=json.loads(lines[-1])
        if not isinstance(metrics,dict):raise RuntimeError(f'{stage["name"]} metrics must be a JSON object.')
        return {"stage":stage["name"],"wall_ms":round(wall,3),"queue_delay_ms":round(queue_delay_ms,3),
          "spawn_ms":round(spawn_ms,3),"execution_wall_ms":round(execution_wall_ms,3),
          "started_perf":start_perf,"finished_perf":finished_perf,"metrics":metrics,"return_code":proc.returncode}
    except BaseException:
        if proc.returncode is None:
            proc.kill()
            try:await asyncio.wait_for(proc.wait(),timeout=5)
            except Exception:pass
        raise

def _gpu_sample():
    try:
        out=subprocess.check_output(["nvidia-smi","--query-gpu=utilization.gpu,memory.used","--format=csv,noheader,nounits"],text=True,stderr=subprocess.DEVNULL,timeout=2)
        values=[]
        for line in out.splitlines():
            util,mem=[x.strip() for x in line.split(",")[:2]]
            values.append({"utilization_pct":float(util),"vram_used_mib":float(mem)})
        return values
    except Exception:return None

async def _resource_sampler(stop,rows):
    root=psutil.Process();last_gpu=0.0
    while not stop.is_set():
        sample_start=time.perf_counter_ns()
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
        now=time.perf_counter();gpu=None
        if now-last_gpu>=1.0:gpu=_gpu_sample();last_gpu=now
        rows.append({"at":now,"processes":live,
          "cpu_pct":sum(x["cpu_pct"] for x in live),"system_cpu_pct":psutil.cpu_percent(None),
          "ram_available_bytes":psutil.virtual_memory().available,
          "rss_bytes":sum(x["rss_bytes"] for x in live),
          "threads":sum(x["threads"] for x in live),"handles":sum(x["handles"] or 0 for x in live),"gpu":gpu,
          "sample_overhead_ms":(time.perf_counter_ns()-sample_start)/1e6})
        try:await asyncio.wait_for(stop.wait(),timeout=.1)
        except asyncio.TimeoutError:pass

async def run_trial(config,condition,trial,seed):
    context={"condition":condition,"trial":trial,"seed":seed,"workload_id":config["workload_id"],"execution_mode":config.get("execution_mode","concurrent_contention")}
    mode=config.get("execution_mode","concurrent_contention")
    allowed=("concurrent_contention","sequential_pipeline","bounded_concurrent","adaptive_scheduling")
    if mode not in allowed:
        raise ValueError("execution_mode must be concurrent_contention, sequential_pipeline, bounded_concurrent or adaptive_scheduling")
    samples=[];stop=asyncio.Event();sampler=asyncio.create_task(_resource_sampler(stop,samples))
    started=time.perf_counter()
    results=[]
    adaptive_history=[]
    queue_depth_peak=0
    try:
        if mode=="sequential_pipeline":
            for stage in config["stages"]:
                scheduled=time.perf_counter()
                stage_result=await _run_stage(stage,context,scheduled)
                artifact_ref=stage_result["metrics"].get("artifact_ref")
                if not isinstance(artifact_ref,str) or not artifact_ref or len(artifact_ref)>512 or not artifact_ref.isprintable():
                    raise RuntimeError(f"{stage['name']} did not publish a bounded upstream artifact_ref.")
                results.append(stage_result)
                context["upstream_artifact_ref"]=artifact_ref
        elif mode in ("concurrent_contention","bounded_concurrent"):
            limit=len(config["stages"]) if mode=="concurrent_contention" else int(config.get("max_concurrency",4))
            if mode=="bounded_concurrent":queue_depth_peak=max(0,len(config["stages"])-limit)
            if limit<1 or limit>len(config["stages"]):raise ValueError("max_concurrency must be between one and the stage count.")
            semaphore=asyncio.Semaphore(limit)
            async def bounded(stage,scheduled):
                async with semaphore:
                    return await _run_stage(stage,context,scheduled)
            scheduled=time.perf_counter()
            tasks=[asyncio.create_task(bounded(stage,scheduled)) for stage in config["stages"]]
            try:
                results=await asyncio.gather(*tasks)
            except BaseException:
                for task in tasks:task.cancel()
                await asyncio.gather(*tasks,return_exceptions=True)
                raise
        else:
            stages=config["stages"]
            by_name={stage["name"]:stage for stage in stages}
            if len(by_name)!=len(stages):raise ValueError("Adaptive stage names must be unique.")
            for stage in stages:
                deps=stage.get("depends_on",[])
                if not isinstance(deps,list) or any(dep not in by_name or dep==stage["name"] for dep in deps):
                    raise ValueError(f"Invalid dependencies for {stage['name']}.")
            max_limit=int(config.get("max_concurrency",4))
            if max_limit<1 or max_limit>len(stages):raise ValueError("Adaptive max_concurrency must be between one and stage count.")
            limit=max(1,min(max_limit,int(config.get("initial_concurrency",1))))
            high_cpu=float(config.get("adaptive_cpu_high_pct",85))
            low_cpu=float(config.get("adaptive_cpu_low_pct",65))
            high_mem=float(config.get("adaptive_memory_high_pct",90))
            low_mem=float(config.get("adaptive_memory_low_pct",80))
            interval=float(config.get("adaptive_interval_seconds",0.25))
            if interval<=0 or not (0<=low_cpu<=high_cpu<=100) or not (0<=low_mem<=high_mem<=100):
                raise ValueError("Invalid adaptive controller thresholds.")
            controller_stop=asyncio.Event()
            async def controller():
                nonlocal limit
                while not controller_stop.is_set():
                    cpu=psutil.cpu_percent(interval=None)
                    memory=psutil.virtual_memory().percent
                    if cpu>=high_cpu or memory>=high_mem:limit=max(1,limit-1)
                    elif cpu<=low_cpu and memory<=low_mem:limit=min(max_limit,limit+1)
                    adaptive_history.append({"at":time.perf_counter(),"limit":limit,"cpu_pct":cpu,"memory_pct":memory})
                    try:await asyncio.wait_for(controller_stop.wait(),timeout=interval)
                    except asyncio.TimeoutError:pass
            controller_task=asyncio.create_task(controller())
            pending=dict(by_name);completed={};running={}
            try:
                while pending or running:
                    ready=[stage for name,stage in pending.items() if all(dep in completed for dep in stage.get("depends_on",[]))]
                    while ready and len(running)<limit:
                        stage=ready.pop(0);name=stage["name"];scheduled=time.perf_counter()
                        local_context=dict(context)
                        dependencies=stage.get("depends_on",[])
                        if dependencies:
                            refs={dep:completed[dep]["metrics"].get("artifact_ref") for dep in dependencies}
                            if any(not isinstance(value,str) or not value for value in refs.values()):
                                raise RuntimeError(f"{name} dependency did not publish an artifact_ref.")
                            local_context["upstream_artifact_ref"]=json.dumps(refs,sort_keys=True)
                        task=asyncio.create_task(_run_stage(stage,local_context,scheduled))
                        running[task]=name;pending.pop(name);queue_depth_peak=max(queue_depth_peak,len(pending))
                    if not running and pending:
                        raise RuntimeError("Adaptive stage graph contains a dependency cycle or missing dependency.")
                    if running:
                        done,_=await asyncio.wait(running,return_when=asyncio.FIRST_COMPLETED)
                        for task in done:
                            name=running.pop(task);completed[name]=task.result()
                results=[completed[stage["name"]] for stage in stages]
            except BaseException:
                for task in running:task.cancel()
                await asyncio.gather(*running,return_exceptions=True)
                raise
            finally:
                controller_stop.set();await controller_task
    finally:
        stop.set();await sampler
    elapsed=(time.perf_counter()-started)*1000
    def peak(k):return max((r[k] for r in samples),default=0)
    timeline=[]
    for item in results:timeline.extend([(item["started_perf"],1),(item["finished_perf"],-1)])
    active=concurrency_peak=0
    for _,delta in sorted(timeline,key=lambda x:(x[0],-x[1])):
        active+=delta;concurrency_peak=max(concurrency_peak,active)
    gpu_rows=[g for row in samples for g in (row.get("gpu") or [])]
    resource={"process_cpu_pct_peak":max((r["cpu_pct"] for r in samples),default=0),
      "system_cpu_pct_peak":max((r["system_cpu_pct"] for r in samples),default=0),
      "ram_peak_bytes":peak("rss_bytes"),"system_ram_available_min_bytes":min((r["ram_available_bytes"] for r in samples),default=None),
      "threads_peak":peak("threads"),"handles_peak":peak("handles"),
      "gpu_util_peak_pct":max((g["utilization_pct"] for g in gpu_rows),default=None),
      "vram_peak_mib":max((g["vram_used_mib"] for g in gpu_rows),default=None),
      "concurrency_peak":concurrency_peak,"queue_depth_peak":queue_depth_peak,"sample_count":len(samples),
      "measurement_overhead_ms_avg":round(statistics.mean((r["sample_overhead_ms"] for r in samples)),3) if samples else None,
      "adaptive_limit_history":adaptive_history}
    metrics={}
    for result in results:metrics[result["stage"]]=result["metrics"]
    flattened={}
    for result in results:
        for k,v in result["metrics"].items():
            if isinstance(v,(int,float)) and not isinstance(v,bool):flattened.setdefault(k,[]).append(v)
    for k,vals in flattened.items():metrics.setdefault("aggregates",{})[k]=sum(vals)
    return {"condition":condition,"trial":trial,"seed":seed,"elapsed_ms":round(elapsed,3),
      "stage_results":results,"stage_metrics":metrics,"resource":resource,"concurrency_peak":concurrency_peak,
      "queue_depth_peak":queue_depth_peak,"adaptive_limit_history":adaptive_history}

def _summarize(rows):
    metrics={}
    for row in rows:
        metrics.setdefault("end_to_end_wall_ms",[]).append(row["elapsed_ms"])
        metrics.setdefault("process_cpu_pct_peak",[]).append(row["resource"]["process_cpu_pct_peak"])
        metrics.setdefault("system_cpu_pct_peak",[]).append(row["resource"]["system_cpu_pct_peak"])
        metrics.setdefault("ram_peak_bytes",[]).append(row["resource"]["ram_peak_bytes"])
        if row["resource"]["system_ram_available_min_bytes"] is not None:metrics.setdefault("system_ram_available_min_bytes",[]).append(row["resource"]["system_ram_available_min_bytes"])
        if row["resource"]["measurement_overhead_ms_avg"] is not None:metrics.setdefault("measurement_overhead_ms_avg",[]).append(row["resource"]["measurement_overhead_ms_avg"])
        metrics.setdefault("queue_depth_peak",[]).append(row["resource"]["queue_depth_peak"])
        metrics.setdefault("threads_peak",[]).append(row["resource"]["threads_peak"])
        metrics.setdefault("handles_peak",[]).append(row["resource"]["handles_peak"])
        metrics.setdefault("concurrency_peak",[]).append(row["concurrency_peak"])
        if row["resource"]["gpu_util_peak_pct"] is not None:metrics.setdefault("gpu_util_peak_pct",[]).append(row["resource"]["gpu_util_peak_pct"])
        if row["resource"]["vram_peak_mib"] is not None:metrics.setdefault("vram_peak_mib",[]).append(row["resource"]["vram_peak_mib"])
        for stage in row["stage_results"]:
            metrics.setdefault(stage["stage"]+".wall_ms",[]).append(stage["wall_ms"])
            metrics.setdefault(stage["stage"]+".queue_delay_ms",[]).append(stage["queue_delay_ms"])
            metrics.setdefault(stage["stage"]+".spawn_ms",[]).append(stage["spawn_ms"])
            metrics.setdefault(stage["stage"]+".execution_wall_ms",[]).append(stage["execution_wall_ms"])
            for k,v in stage["metrics"].items():
                if isinstance(v,(int,float)) and not isinstance(v,bool):metrics.setdefault(k,[]).append(v)
    return {k:percentiles(v) for k,v in metrics.items()}

async def run_benchmark(config,out,smoke=False):
    required=("source_commit","workload_id","model_id","model_hash","runtime")
    missing=[k for k in required if not config.get(k)]
    if not smoke:
        required_measurement=("baseline_revision","candidate_revision","application_revision","hardware")
        missing.extend(k for k in required_measurement if not config.get(k))
    if missing:raise ValueError("Reproducibility metadata missing: "+",".join(missing))
    names={s.get("name") for s in config.get("stages",[])}
    missing_stages=set(REQUIRED_STAGES)-names
    if missing_stages:raise ValueError("Whole-system stages missing: "+",".join(sorted(missing_stages)))
    count=int(config.get("sample_count",20))
    minimum_samples=int(config.get("minimum_samples",20))
    if minimum_samples<1:raise ValueError("minimum_samples must be positive.")
    if count<minimum_samples and not smoke:raise ValueError(f"At least {minimum_samples} paired samples per condition are required.")
    started_utc=datetime.now(timezone.utc).isoformat()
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
                comparison[metric]={"baseline":base,"candidate":cand,"improvement_pct":{
                  q:round((base[q]-cand[q])/base[q]*100,2) if base[q] not in (None,0) and cand[q] is not None else None
                  for q in ("p50","p95","p99","max")}}
    observed_metrics=sorted(
      {k for rows in results.values() for row in rows for stage in row["stage_results"] for k,v in stage["metrics"].items() if isinstance(v,(int,float)) and not isinstance(v,bool)}
      | {k for rows in results.values() for row in rows for k,v in row["resource"].items() if isinstance(v,(int,float)) and not isinstance(v,bool)}
    )
    ended_utc=datetime.now(timezone.utc).isoformat()
    metadata={**{k:config[k] for k in required},"baseline_revision":config.get("baseline_revision"),
      "candidate_revision":config.get("candidate_revision"),"application_revision":config.get("application_revision"),
      "runtime_settings":config.get("runtime_settings",{}),"hardware_declared":config.get("hardware",{}),
      "hardware_observed":hardware_snapshot(),"os_build":platform.platform(),
      "model_versions":config.get("model_versions",{}),"voice_catalog_revision":config.get("voice_catalog_revision"),
      "audio_fixture_sha256":config.get("audio_fixture_sha256"),"visual_fixture_sha256":config.get("visual_fixture_sha256"),
      "display_topology":config.get("display_topology"),"resolution_scale":config.get("resolution_scale"),
      "power_plan":config.get("power_plan")}
    output={"schema_version":1,"classification":"COMPONENT_HARNESS_ONLY" if smoke else "ADAPTER_MEASUREMENT",
      "production_measurement":False,"execution_mode":config.get("execution_mode","concurrent_contention"),
      "measurement_metric_keys":list(METRIC_KEYS),"observed_metric_keys":observed_metrics,
      "missing_metric_keys":[k for k in METRIC_KEYS if k not in observed_metrics],
      "metadata":metadata,"started_utc":started_utc,"ended_utc":ended_utc,
      "minimum_samples_per_condition":minimum_samples,"sample_count_per_condition":count,
      "counterbalanced_schedule":schedule,"results":results,
      "summary":summary,"comparison_candidate_vs_baseline":comparison,
      "required_stage_names":list(REQUIRED_STAGES),"limitations":["Results are only as representative as the supplied stage adapters.",
      "Synthetic smoke adapters validate the harness, not Godview performance.",
      "Whole-system improvement requires the same frozen workload, model hash, runtime and hardware across conditions.",
      "Use sequential_pipeline for end-to-end pipeline latency, bounded_concurrent for controlled contention, concurrent_contention for maximum fan-out stress, and adaptive_scheduling for resource-responsive DAG execution; these answer different questions.",
      "Missing metric keys are reported, not synthesized; adapter coverage must be reviewed before interpreting results."]}
    atomic_json(Path(out),output)
    return output

def main():
    p=argparse.ArgumentParser();p.add_argument("config",type=Path);p.add_argument("--out",type=Path,required=True)
    a=p.parse_args();config=json.loads(a.config.read_text(encoding="utf-8"))
    result=asyncio.run(run_benchmark(config,a.out,smoke=False))
    print(json.dumps({"sample_count_per_condition":result["sample_count_per_condition"],"out":str(a.out)},indent=2))

if __name__=="__main__":main()
