from __future__ import annotations
import asyncio,json,platform,sys,tempfile
from pathlib import Path
from .performance import REQUIRED_STAGES,counterbalanced_orders,run_benchmark

def main():
    assert counterbalanced_orders(["baseline","candidate"],4)==[["baseline","candidate"],["candidate","baseline"],["baseline","candidate"],["candidate","baseline"]]
    stages=[]
    code="import json,time; time.sleep(.015); print(json.dumps({'capture_to_context_ms':3.0,'speech_to_understanding_ms':4.0,'time_to_first_model_output_ms':5.0,'end_to_end_verified_action_ms':8.0,'interruption_latency_ms':2.0,'alloc_bytes':128,'gc_gen0':1,'gc_gen1':0,'gc_gen2':0,'queue_depth_max':1,'dropped_observations':0,'resource_recovery_ms':4.0,'artifact_ref':'synthetic-'+__import__('os').environ['GODVIEW_P018_STAGE'],'seen_upstream':__import__('os').environ.get('GODVIEW_P018_UPSTREAM_ARTIFACT_REF','')}))"
    for name in REQUIRED_STAGES:stages.append({"name":name,"command":[sys.executable,"-c",code],"timeout_seconds":5})
    config={"source_commit":"synthetic-smoke","baseline_revision":"synthetic-base","candidate_revision":"synthetic-candidate",
      "application_revision":"synthetic-app","workload_id":"p018-performance-smoke","model_id":"synthetic","model_hash":"none",
      "runtime":{"python":sys.version},"runtime_settings":{"cache":"synthetic"},"hardware":{"kind":"CI-host"},
      "conditions":["baseline","candidate"],"sample_count":2,"seed":42,"stages":stages}
    with tempfile.TemporaryDirectory() as d:
        out=Path(d)/"result.json";r=asyncio.run(run_benchmark(config,out,smoke=True))
        assert r["sample_count_per_condition"]==2 and len(r["results"]["baseline"])==2
        assert r["results"]["baseline"][0]["stage_results"][0]["metrics"]["end_to_end_verified_action_ms"]==8.0
        assert r["results"]["baseline"][0]["concurrency_peak"]==len(REQUIRED_STAGES)
        assert r["summary"]["baseline"]["end_to_end_wall_ms"]["max"] is not None
        pipeline={**config,"execution_mode":"sequential_pipeline"}
        pipeline_out=Path(d)/"pipeline.json";p=asyncio.run(run_benchmark(pipeline,pipeline_out,smoke=True))
        row=p["results"]["baseline"][0]
        assert p["execution_mode"]=="sequential_pipeline" and row["concurrency_peak"]==1
        starts=[x["started_perf"] for x in row["stage_results"]]
        finishes=[x["finished_perf"] for x in row["stage_results"]]
        assert all(finishes[i] <= starts[i+1] for i in range(len(starts)-1))
        assert all("queue_delay_ms" in x and "spawn_ms" in x for x in row["stage_results"])
        for i,stage_result in enumerate(row["stage_results"]):
            expected_upstream="" if i==0 else row["stage_results"][i-1]["metrics"]["artifact_ref"]
            assert stage_result["metrics"]["seen_upstream"]==expected_upstream
        bounded={**config,"execution_mode":"bounded_concurrent","max_concurrency":3}
        bounded_out=Path(d)/"bounded.json";b=asyncio.run(run_benchmark(bounded,bounded_out,smoke=True))
        bounded_row=b["results"]["baseline"][0]
        assert bounded_row["concurrency_peak"]<=3 and bounded_row["queue_depth_peak"]>=len(REQUIRED_STAGES)-3
        adaptive={**config,"execution_mode":"adaptive_scheduling","max_concurrency":3,"initial_concurrency":1,
          "adaptive_interval_seconds":0.005,"adaptive_cpu_low_pct":100,"adaptive_cpu_high_pct":100,
          "adaptive_memory_low_pct":100,"adaptive_memory_high_pct":100}
        adaptive_out=Path(d)/"adaptive.json";a=asyncio.run(run_benchmark(adaptive,adaptive_out,smoke=True))
        adaptive_row=a["results"]["baseline"][0]
        assert adaptive_row["concurrency_peak"]<=3 and adaptive_row["adaptive_limit_history"]
        assert len(adaptive_row["stage_results"])==len(REQUIRED_STAGES)
    print("PASS sequential, bounded-concurrent, adaptive and full-contention 12-stage harness smoke")
if __name__=="__main__":main()
