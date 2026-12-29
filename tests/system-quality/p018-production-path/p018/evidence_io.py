from __future__ import annotations
import json, os, tempfile, time
from pathlib import Path

def atomic_write(path: Path, payload: bytes) -> None:
    path=Path(path);path.parent.mkdir(parents=True,exist_ok=True)
    fd,tmp=tempfile.mkstemp(prefix=path.name+".",suffix=".tmp",dir=str(path.parent))
    try:
        with os.fdopen(fd,"wb") as stream:
            stream.write(payload);stream.flush();os.fsync(stream.fileno())
        os.replace(tmp,path)
    finally:
        try:
            if os.path.exists(tmp):os.unlink(tmp)
        except OSError:pass

def atomic_json(path: Path, value) -> None:
    atomic_write(Path(path),json.dumps(value,ensure_ascii=False,indent=2,allow_nan=False).encode("utf-8"))

def recover_incomplete_runs(root: Path) -> list[dict]:
    recovered=[]
    for manifest in Path(root).glob("run-*/run-manifest.json"):
        try:
            data=json.loads(manifest.read_text(encoding="utf-8"))
            if data.get("status")!="RUNNING":continue
            record={"run_id":data.get("run_id"),"status":"INTERRUPTED_REQUIRES_REVIEW",
                    "detected_at":time.time(),"reason":"Prior runner exited before publishing a terminal manifest."}
            atomic_json(manifest.parent/"recovery.json",record);recovered.append(record)
        except (OSError,ValueError,TypeError):
            recovered.append({"manifest":str(manifest),"status":"UNREADABLE_REQUIRES_REVIEW"})
    return recovered
