from __future__ import annotations
import os, pathlib, sys, tempfile, time
import psutil
from .process_job import JobProcess

def main():
    if os.name!="nt":raise SystemExit("Windows Job Object smoke requires Windows.")
    with tempfile.TemporaryDirectory(prefix="p018-job-") as folder:
        pidfile=pathlib.Path(folder)/"child.pid"
        code=("import subprocess,sys,time,pathlib; "
              "p=subprocess.Popen([sys.executable,'-c','import time; time.sleep(60)']); "
              "pathlib.Path(sys.argv[1]).write_text(str(p.pid)); time.sleep(60)")
        parent=JobProcess.launch(sys.executable,["-c",code,str(pidfile)],cwd=folder)
        try:
            deadline=time.time()+10
            while time.time()<deadline and not pidfile.exists():time.sleep(.05)
            if not pidfile.exists():raise RuntimeError("Child process did not start inside the job.")
            child=int(pidfile.read_text())
            if not psutil.pid_exists(child):raise RuntimeError("Child exited before containment test.")
            parent.terminate_tree();parent.wait(5)
            deadline=time.time()+5
            while time.time()<deadline and psutil.pid_exists(child):time.sleep(.05)
            if psutil.pid_exists(child):raise RuntimeError("Job Object close did not terminate descendant.")
            print("PASS suspended launch, Job Object assignment and descendant kill-on-close")
        finally:parent.close()

if __name__=="__main__":main()
