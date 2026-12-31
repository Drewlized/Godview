# Typed conversations with the real app and real windows on a disposable GitHub computer. Usage: conversation_real.py <program folder>
# The scratch build only adds a local hook for typing into GODVIEW, and leaves out its check for administrator windows.
import sys;sys.stdout.reconfigure(encoding="utf-8",errors="replace")
import os,json,time,subprocess,urllib.request,pathlib,ctypes,win32gui,win32con,win32process,win32api,psutil
APP=pathlib.Path(sys.argv[1]);PORT=8931;OUT=pathlib.Path("out").resolve();OUT.mkdir(exist_ok=True)
def hook(p,d=None):return json.load(urllib.request.urlopen(urllib.request.Request(f"http://127.0.0.1:{PORT}{p}",data=d),timeout=6))
def windows():
    out={}
    def f(h,_):
        if win32gui.IsWindowVisible(h) and (t:=win32gui.GetWindowText(h)):
            try:n=psutil.Process(win32process.GetWindowThreadProcessId(h)[1]).name().lower()
            except Exception:return
            out[h]=(n,t)
    win32gui.EnumWindows(f,None);return out
def of(n):return [h for h,w in windows().items() if w[0]==n]
def big(h):return win32gui.GetWindowPlacement(h)[1]==win32con.SW_SHOWMAXIMIZED
def small(h):return bool(win32gui.IsIconic(h))
def until(test,s=8):
    end=time.time()+s
    while time.time()<end:
        if v:=test():return v
        time.sleep(.1)
    return test()
bad=0
def check(ok,what):
    global bad;bad+=not ok;print(("PASS " if ok else "FAIL ")+what,flush=True)
def ask(text,wait=3):
    hook("/type",text.encode());time.sleep(.4);end=time.time()+20
    while time.time()<end and hook("/state?since=999999999")["view"]["busy"]:time.sleep(.1)
    time.sleep(wait);v=hook("/state?since=999999999")["view"]
    print(f'  "{text}" -> answer {v["answer"][:160]!r} pill {v["pill"][:100]!r} waiting card {v["review"]} | windows '+" / ".join(f"{n}: {t[:50]}" for n,t in windows().values() if n not in("explorer.exe","dreworbit.exe","godview.exe")),flush=True);return v
def keys(*codes):
    for c in codes:win32api.keybd_event(c,0,0,0)
    for c in codes[::-1]:win32api.keybd_event(c,0,2,0)
    time.sleep(.1)
def front(h):
    keys(win32con.VK_MENU);win32gui.SetForegroundWindow(h);time.sleep(.5)
def clean():
    for n in("notepad.exe","mspaint.exe","calc.exe","win32calc.exe","calculatorapp.exe"):
        for h in of(n):subprocess.run(["taskkill","/f","/im",n],capture_output=True)
    hook("/reset",b" ");time.sleep(1)
folder=pathlib.Path(os.environ["LOCALAPPDATA"])/"Godview";folder.mkdir(exist_ok=True)
(folder/"preferences.json").write_text(json.dumps(dict(Read=False,FollowUp=True,Top=True,Auto=True,Version=9,Model="2B",Profile="Gaming",Web=False)))
for h in windows():
    try:win32gui.ShowWindow(h,win32con.SW_MINIMIZE)
    except Exception:pass
app=subprocess.Popen([str(APP/"Godview.exe")],env=dict(os.environ,GODVIEW_TRIAL_PORT=str(PORT)),cwd=str(APP))
def ready():
    try:return hook("/state?since=0")["ready"]
    except Exception:return False
assert until(ready,60),"the app did not start"
time.sleep(2)
def section(t):print("== "+t,flush=True);clean()
def one(n,text):ask(text);w=until(lambda:of(n));check(bool(w),f"{text} opens a window");return w[0] if w else 0
try:
    section("a clean Notepad closes at once")
    if h:=one("notepad.exe","Open Notepad"):
        ask("make it bigger");check(big(h),"it is maximized");ask("close it");check(not win32gui.IsWindow(h),"it closed without a question")
    for n,text,dirty in(("notepad.exe","Open Notepad",lambda:[keys(ord(c)) for c in "KEEPME"]),("mspaint.exe","Open Paint",lambda:keys(win32con.VK_CONTROL,win32con.VK_SHIFT,ord("I")))):
        section(f"unsaved work in {n}")
        if h:=one(n,text):
            front(h);dirty();time.sleep(.5);print("  title",win32gui.GetWindowText(h));ask("close it")
            alive=win32gui.IsWindow(h);dialogs=[t for w,t in windows().values() if w==n];check(alive,"the window with unsaved work is still open");check(len(dialogs)>1 or not alive and False,"the app's own save question is open: "+" / ".join(dialogs))
            if n=="notepad.exe" and alive:
                # Cancel the question as a person would, then copy the text out.
                keys(win32con.VK_ESCAPE);time.sleep(.5);front(h);keys(win32con.VK_CONTROL,ord("A"));keys(win32con.VK_CONTROL,ord("C"));time.sleep(.4)
                got=subprocess.run(["powershell","-NoProfile","-Command","Get-Clipboard"],capture_output=True,text=True).stdout.strip();check("KEEPME" in got.upper(),"the typed word is still there: "+got[:40])
    section("said at once");ask("Open Notepad",0);ask("make it bigger");w=of("notepad.exe");print("  Notepad maximized:",[big(h) for h in w])
    section("minimize and undo")
    ask("Open Calculator",4);c=[h for h,(n,t) in windows().items() if t=="Calculator"];check(bool(c),"Open Calculator opens a window")
    if c:ask("minimize it");check(small(c[0]),"it is minimized");ask("undo that");check(not small(c[0]),"it is back")
    section("minimize, then bring it back")
    if h:=one("notepad.exe","Open Notepad"):
        ask("minimize it");check(small(h),"it is minimized");ask("bring it back");check(not small(h),"it is back")
    section("two Notepads: it means the one used last")
    if h:=one("notepad.exe","Open Notepad"):
        subprocess.Popen(["notepad.exe"]);until(lambda:len(of("notepad.exe"))>1);other=[x for x in of("notepad.exe") if x!=h]
        if other:front(h);front(other[0]);ask("maximize it");check(big(other[0]) and not big(h),"only the one used last is maximized")
    section("another window was brought to the front by hand")
    if h:=one("notepad.exe","Open Notepad"):
        subprocess.Popen(["mspaint.exe"]);p=(until(lambda:of("mspaint.exe")) or [0])[0]
        if p:
            front(p);v=ask("close it");text=(v["answer"]+" "+v["pill"]).lower();check(win32gui.IsWindow(h),"Notepad stays open");check(win32gui.IsWindow(p),"Paint is still open while it asks");check("paint" in text and (v["review"] or "?" in text),"it asks about Paint")
    section("undo right after opening")
    if h:=one("notepad.exe","Open Notepad"):
        v=ask("undo that");check(win32gui.IsWindow(h) and (v["review"] or "?" in v["answer"]+v["pill"]),"it asks before it closes the app again")
    clean()
finally:app.kill()
print(f"{bad} failed");sys.exit(bad>0)
