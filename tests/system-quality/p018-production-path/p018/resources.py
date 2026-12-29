from __future__ import annotations
import json,time,threading
from pathlib import Path
import psutil
class ResourceSampler:
    """Process RSS/working-set/CPU/thread/handle samples; GPU VRAM needs a provider adapter."""
    def __init__(self,process_names=("dreworbit.exe","chrome.exe"),interval=1.0):
        self.names={x.lower() for x in process_names};self.interval=interval;self.rows=[];self.stop_event=threading.Event();self.thread=None
    def sample(self):
        now=time.time()
        for p in psutil.process_iter(["pid","name","memory_info","cpu_percent","num_threads"]):
            try:
                if (p.info.get("name") or "").lower() not in self.names:continue
                mi=p.info.get("memory_info")
                try:handles=p.num_handles()
                except (AttributeError,NotImplementedError,psutil.AccessDenied,psutil.NoSuchProcess):handles=None
                self.rows.append({"utc":now,"pid":p.info["pid"],"name":p.info["name"],
                    "rss_bytes":mi.rss if mi else None,"working_set_bytes":getattr(mi,"wset",None) if mi else None,
                    "handle_count":handles,"cpu_percent":p.info.get("cpu_percent"),"threads":p.info.get("num_threads")})
            except (psutil.NoSuchProcess,psutil.AccessDenied):pass
    def _loop(self):
        while not self.stop_event.is_set():self.sample();self.stop_event.wait(self.interval)
    def start(self):
        self.sample();self.thread=threading.Thread(target=self._loop,daemon=True);self.thread.start()
    def close(self,path:Path):
        self.stop_event.set()
        if self.thread:self.thread.join(timeout=3)
        path.write_text(json.dumps(self.rows,indent=2),encoding="utf-8")
