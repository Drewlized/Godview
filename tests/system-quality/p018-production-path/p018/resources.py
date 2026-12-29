from __future__ import annotations
import json,time,threading
from pathlib import Path
import psutil
class ResourceSampler:
    """Process RSS/CPU/thread samples; GPU/VRAM requires a separate ETW/vendor adapter."""
    def __init__(self,names=("dreworbit.exe","chrome.exe"),interval=1.0):
        self.names={x.lower() for x in names};self.interval=interval;self.rows=[];self.stop_event=threading.Event();self.thread=None
    def sample(self):
        now=time.time()
        for p in psutil.process_iter(["pid","name","memory_info","cpu_percent","num_threads"]):
            try:
                if (p.info.get("name") or "").lower() not in self.names:continue
                mi=p.info.get("memory_info")
                self.rows.append({"utc":now,"pid":p.info["pid"],"name":p.info["name"],"rss_bytes":mi.rss if mi else None,"cpu_percent":p.info.get("cpu_percent"),"threads":p.info.get("num_threads")})
            except (psutil.NoSuchProcess,psutil.AccessDenied):pass
    def _loop(self):
        while not self.stop_event.is_set():self.sample();self.stop_event.wait(self.interval)
    def start(self):
        self.sample();self.thread=threading.Thread(target=self._loop,daemon=True);self.thread.start()
    def close(self,path:Path):
        self.stop_event.set()
        if self.thread:self.thread.join(timeout=3)
        path.write_text(json.dumps(self.rows,indent=2),encoding="utf-8")
