# Starts GODVIEW again and again on a disposable GitHub computer. Usage: start_again.py <program folder>
import sys,os,time,subprocess,pathlib,psutil,win32gui,win32process
sys.stdout.reconfigure(encoding="utf-8",errors="replace")
APP=pathlib.Path(sys.argv[1]).resolve();EXE=APP/"Godview.exe"
if os.environ.get("RUNNER_ENVIRONMENT")!="github-hosted":sys.exit("Only for a disposable GitHub computer.")
SET=pathlib.Path(os.environ["LOCALAPPDATA"])/"Godview"/"preferences.json";bad=0
def check(ok,what):
    global bad;bad+=not ok;print(("PASS " if ok else "FAIL ")+what,flush=True)
def shown(pid):
    out=[]
    def f(h,_):
        if win32gui.IsWindowVisible(h) and win32process.GetWindowThreadProcessId(h)[1]==pid:
            a,b,c,d=win32gui.GetWindowRect(h);out.append((c-a)*(d-b)>900)
    win32gui.EnumWindows(f,None);return any(out)
def start(what):
    t=time.time();p=subprocess.Popen([str(EXE)],cwd=str(APP))
    while time.time()-t<30 and p.poll() is None and not shown(p.pid):time.sleep(.05)
    took=time.time()-t;ok=p.poll() is None and shown(p.pid);time.sleep(4)
    check(ok and p.poll() is None,f"{what}: a window after {took:.2f} s, still running after 4 s (exit {p.poll()})");return p
def end(p):
    try:
        for c in psutil.Process(p.pid).children(recursive=True):c.kill()
    except psutil.Error:pass
    p.kill() if p.poll() is None else None
    try:p.wait(10)
    except subprocess.TimeoutExpired:pass
    time.sleep(.5)
p=start("first start, nothing saved")
if "one" in sys.argv[2:]:end(p);print(f"{bad} failed");sys.exit(bad>0)
q=subprocess.Popen([str(EXE)],cwd=str(APP))
try:q.wait(20)
except subprocess.TimeoutExpired:pass
check(q.poll() is not None and p.poll() is None,"a second start while it runs ends by itself, and the first one stays")
if q.poll() is None:end(q)
end(p)
for n in range(1,6):end(start(f"start again after a hard end, {n} of 5"))
SET.parent.mkdir(parents=True,exist_ok=True)
for name,data in(("empty",b""),("cut off",b'{"Opening":{"Sta'),("not text",bytes(range(256)))):
    SET.write_bytes(data);end(start(f"settings file {name}"))
end(start("start after the damaged settings"))
print(f"{bad} failed");sys.exit(bad>0)
