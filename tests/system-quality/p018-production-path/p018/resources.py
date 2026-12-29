from __future__ import annotations
import json,time,threading,shutil,subprocess,csv,io
from pathlib import Path
import psutil
class ResourceSampler:
    """Process RSS/working-set/CPU/thread/handle samples; NVIDIA GPU metrics when nvidia-smi exists."""
    def __init__(self,process_names=("dreworbit.exe","chrome.exe"),interval=1.0):
        self.names={x.lower() for x in process_names};self.interval=interval;self.rows=[];self.gpu_rows=[];self.gpu_status="UNAVAILABLE";self.stop_event=threading.Event();self.thread=None
    def sample(self):
        now=time.time()
        for p in psutil.process_iter(["pid","name","memory_info","cpu_percent","num_threads"]):
            try:
                if (p.info.get("name") or "").lower() not in self.names:continue
                mi=p.info.get("memory_info")
                try:handles=p.num_handles()
                except (AttributeError,NotImplementedError,psutil.AccessDenied,psutil.NoSuchProcess):handles=None
                self.rows.append({"utc":now,"pid":p.info["pid"],"name":p.info["name"],"rss_bytes":mi.rss if mi else None,"working_set_bytes":getattr(mi,"wset",None) if mi else None,"handle_count":handles,"cpu_percent":p.info.get("cpu_percent"),"threads":p.info.get("num_threads")})
            except (psutil.NoSuchProcess,psutil.AccessDenied):pass
    def sample_gpu(self):
        exe=shutil.which("nvidia-smi")
        if not exe:self.gpu_status="UNAVAILABLE_NO_NVIDIA_SMI";return
        try:
            r=subprocess.run([exe,"--query-gpu=timestamp,index,utilization.gpu,memory.used,memory.total","--format=csv,noheader,nounits"],capture_output=True,text=True,timeout=3,check=True)
            self.gpu_status="AVAILABLE"
            for row in csv.reader(io.StringIO(r.stdout)):
                if len(row)>=5:self.gpu_rows.append({"sampled_utc":time.time(),"timestamp":row[0].strip(),"index":row[1].strip(),"gpu_util_percent":float(row[2]),"vram_used_mib":float(row[3]),"vram_total_mib":float(row[4])})
        except Exception as e:self.gpu_status="ERROR:"+type(e).__name__
    def _loop(self):
        while not self.stop_event.is_set():self.sample();self.sample_gpu();self.stop_event.wait(self.interval)
    def start(self):
        self.sample();self.sample_gpu();self.thread=threading.Thread(target=self._loop,daemon=True);self.thread.start()
    def close(self,path:Path):
        self.stop_event.set()
        if self.thread:self.thread.join(timeout=3)
        path.write_text(json.dumps({"process_samples":self.rows,"gpu_status":self.gpu_status,"gpu_samples":self.gpu_rows},indent=2),encoding="utf-8")
