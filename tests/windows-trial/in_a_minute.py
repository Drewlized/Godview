# Waiting requests whose time comes, the first requests after a start, and open settings, in the real app on a disposable GitHub computer. Usage: in_a_minute.py <program folder>
# The scratch build only adds a local hook for typing into GODVIEW, and leaves out its check for administrator windows.
import sys;sys.stdout.reconfigure(encoding="utf-8",errors="replace")
import os,json,time,subprocess,urllib.request,pathlib,ctypes,win32gui,win32con,win32process,win32api,psutil
APP=pathlib.Path(sys.argv[1]);NEW=(APP/"Godview.exe").exists();PORT=8931;OUT=pathlib.Path("out").resolve();OUT.mkdir(exist_ok=True)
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
    for n in("notepad.exe","mspaint.exe","calc.exe","win32calc.exe","calculatorapp.exe","firefox.exe"):
        for h in of(n):subprocess.run(["taskkill","/f","/im",n],capture_output=True)
    hook("/reset",b" ");time.sleep(1)
folder=pathlib.Path(os.environ["LOCALAPPDATA"])/("Godview" if NEW else "Drew Orbit");folder.mkdir(exist_ok=True)
(folder/"preferences.json").write_text(json.dumps(dict(Read=False,FollowUp=True,Top=True,Auto=True,Version=9,Model="2B",Profile="Gaming",Web=False)))
for h in windows():
    try:win32gui.ShowWindow(h,win32con.SW_MINIMIZE)
    except Exception:pass
if "apps" not in sys.argv:from pycaw.pycaw import AudioUtilities
def muted():
    try:return bool(AudioUtilities.GetSpeakers().EndpointVolume.GetMute())
    except AttributeError:
        from comtypes import CLSCTX_ALL;from ctypes import cast,POINTER;from pycaw.pycaw import IAudioEndpointVolume
        return bool(cast(AudioUtilities.GetSpeakers().Activate(IAudioEndpointVolume._iid_,CLSCTX_ALL,None),POINTER(IAudioEndpointVolume)).GetMute())
def ready():
    try:return hook("/state?since=0")["ready"]
    except Exception:return False
def start():
    global app
    app=subprocess.Popen([str(APP/("Godview.exe" if NEW else "DrewOrbit.exe"))],env=dict(os.environ,GODVIEW_TRIAL_PORT=str(PORT)),cwd=str(APP));t=time.time()
    assert until(ready,60),"the app did not start";return time.time()-t
def view():return hook("/state?since=999999999")["view"]
def section(t):print("== "+t,flush=True)
def timed(text):
    old=view()["answer"];t=time.time();hook("/type",text.encode())
    while time.time()-t<30:
        v=view()
        if not v["busy"] and v["answer"] and (v["answer"]!=old or time.time()-t>5):break
        time.sleep(.03)
    s=time.time()-t;print(f"  {text!r}: {s:.2f} s, answer {v['answer'][:110]!r}",flush=True);return s
try:
    section("the first requests after a start")
    for n in range(3):
        print(f"  start {n+1}: ready after {start():.1f} s",flush=True)
        for i,q in enumerate(("What time is it?","Open Notepad","Turn on word wrap in Notepad","What is 12 times 12?")):
            s=timed(q)
            if i<2:check(s<3,f"start {n+1}, request {i+1} is answered within 3 seconds ({s:.2f})")
        clean();app.kill();app.wait();time.sleep(1)
    start();time.sleep(2);clean()
    section("waiting requests, the app runs until the time has come")
    if "apps" not in sys.argv:
        print("  sound is off before:",muted())
        ask("mute in one minute",1);check(not muted(),"nothing is muted yet");t=time.time()
        ok=until(muted,90);print(f"  {time.time()-t:.0f} s later: {view()['answer'][:140]!r} / {view()['pill'][:120]!r}, steps {view()['log'][-8:]}",flush=True)
        check(bool(ok) and time.time()-t>45,"mute in one minute: the sound is off when the time has come, not before")
        if ok:ask("unmute",1);check(not muted(),"unmute brings it back")
    ask("open Firefox in one minute",1);check(not of("firefox.exe"),"Firefox isn't open yet");t=time.time()
    ok=until(lambda:of("firefox.exe"),90);print(f"  {time.time()-t:.0f} s later: {view()['answer'][:140]!r} / {view()['pill'][:120]!r}, steps {view()['log'][-8:]}",flush=True)
    check(bool(ok) and time.time()-t>45,"open Firefox in one minute: Firefox opens when the time has come, not before")
    time.sleep(3);check(len(of("firefox.exe"))==1,f"one Firefox ({len(of('firefox.exe'))})");clean()
    ask("open Firefox in one minute",1);ask("cancel that",1);time.sleep(75);check(not of("firefox.exe"),"a request that was taken back doesn't run")
    if view().get("panel") is not None:
        section("the settings stay open")
        ask("open your settings",1);check(view()["panel"],"the settings are open")
        for q in("talk faster","make your answers bigger"):
            ask(q,1);check(view()["panel"],f"still open after {q!r}")
        ask("open Notepad",2);check(not view()["panel"],"another request closes them");clean()
except Exception:
    import traceback;traceback.print_exc();bad+=1
finally:app.kill()
print(f"{bad} failed");sys.exit(bad>0)
