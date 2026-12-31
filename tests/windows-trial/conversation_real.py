# Typed conversations with the real app and real windows on a disposable GitHub computer. Usage: conversation_real.py <program folder>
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
def shot(name):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().save(OUT/(name+".png"))
    except Exception as e:print("  no picture",e)
def draw(h):
    l,t,r,b=win32gui.GetWindowRect(h);x,y=l+(r-l)//4,t+(b-t)//2
    win32api.SetCursorPos((x,y));time.sleep(.2);win32api.mouse_event(2,0,0,0,0)
    for i in range(20):win32api.SetCursorPos((x+5*i,y+3*i));time.sleep(.02)
    win32api.mouse_event(4,0,0,0,0);time.sleep(.3)
def clean():
    for n in("notepad.exe","mspaint.exe","calc.exe","win32calc.exe","calculatorapp.exe"):
        for h in of(n):subprocess.run(["taskkill","/f","/im",n],capture_output=True)
    hook("/reset",b" ");time.sleep(1)
folder=pathlib.Path(os.environ["LOCALAPPDATA"])/("Godview" if NEW else "Drew Orbit");folder.mkdir(exist_ok=True)
(folder/"preferences.json").write_text(json.dumps(dict(Read=False,FollowUp=True,Top=True,Auto=True,Version=9,Model="2B",Profile="Gaming",Web=False)))
for h in windows():
    try:win32gui.ShowWindow(h,win32con.SW_MINIMIZE)
    except Exception:pass
app=subprocess.Popen([str(APP/("Godview.exe" if NEW else "DrewOrbit.exe"))],env=dict(os.environ,GODVIEW_TRIAL_PORT=str(PORT)),cwd=str(APP))
def ready():
    try:return hook("/state?since=0")["ready"]
    except Exception:return False
assert until(ready,60),"the app did not start"
time.sleep(2)
def section(t):print("== "+t,flush=True);clean()
def one(n,text):ask(text);w=until(lambda:of(n));check(bool(w),f"{text} opens a window");return w[0] if w else 0
def by_click(h):
    # A click on a spot that really shows this window: GODVIEW's bar can lie over its title.
    l,t,r,b=win32gui.GetWindowRect(h);w=win32api.GetSystemMetrics(0);e=win32api.GetSystemMetrics(1)
    for y in (t+12,b-12,(t+b)//2):
        for i in (3,5,7,2,8):
            x=l+(r-l)*i//10
            if 0<x<w and 0<y<e and win32gui.GetAncestor(win32gui.WindowFromPoint((x,y)),2)==h:
                win32api.SetCursorPos((x,y));time.sleep(.1);win32api.mouse_event(2,0,0,0,0);win32api.mouse_event(4,0,0,0,0);time.sleep(.6);return
    print("  no free spot to click")
def front_cases(n):
    for i in range(n):
        section(f"brought to the front by hand, {i+1}, "+("mouse" if i%2 else "Alt"))
        h=one("notepad.exe","Open Notepad")
        if not h:continue
        subprocess.Popen(["mspaint.exe"]);p=(until(lambda:of("mspaint.exe")) or [0])[0]
        if not p:check(False,"Paint opens");continue
        time.sleep(1);print("  in front before:",windows().get(win32gui.GetForegroundWindow()));(by_click if i%2 else front)(p)
        f=win32gui.GetForegroundWindow();print("  in front:",windows().get(f),"is Paint:",f==p)
        if f!=p:print("NOT TESTED Paint did not come to the front");continue
        v=ask("close it");text=(v["answer"]+" "+v["pill"]).lower();check(win32gui.IsWindow(h),"Notepad stays open");check("paint" in text,"it is about Paint")
def talk_cases():
    from comtypes import CLSCTX_ALL
    from ctypes import cast,POINTER
    from pycaw.pycaw import AudioUtilities,IAudioEndpointVolume
    d=AudioUtilities.GetSpeakers();vol=d.EndpointVolume if hasattr(d,"EndpointVolume") else cast(d.Activate(IAudioEndpointVolume._iid_,CLSCTX_ALL,None),POINTER(IAudioEndpointVolume))
    vol.SetMute(0,None);web=("chrome.exe","msedge.exe","firefox.exe","iexplore.exe")
    def pages():return {h for h,(n,t) in windows().items() if n in web}
    def level():return round(vol.GetMasterVolumeLevelScalar()*100)
    one("notepad.exe","Open Notepad")
    for text,kind in(("I turned the volume up","told"),("I turned the volume down yesterday","told"),("news about my divorce","own"),("find my lost phone","own"),("it was a long day","talk"),("I had a long day","talk"),("how deep is the ocean","talk"),("turn the volume down 20 percent","down"),("find a recipe for chicken soup","web")):
        section(text);vol.SetMasterVolumeLevelScalar(.5,None);old=pages();seen={h:t for h,t in windows().items()};v=ask(text,4);now=level();new=pages()-old
        print(f"  volume 50 -> {now}, new pages {[windows()[h][1] for h in new]}, steps {v.get('log',[])[-6:]}")
        if kind=="down":check(now==30,"20 percent lower")
        else:check(now==50,"the volume is unchanged")
        if kind=="web":check(bool(new),"a page opens")
        else:check(not new,"no page opens")
        if kind!="web":check(bool(v["answer"] or v["pill"]),"there is an answer")
        for h in new:win32gui.PostMessage(h,win32con.WM_CLOSE,0,0)
        time.sleep(1)
if "talk" in sys.argv:
    try:talk_cases();clean()
    finally:app.kill()
    print(f"{bad} failed");sys.exit(bad>0)
if len(sys.argv)>2:
    try:front_cases(int(sys.argv[2]));clean()
    finally:app.kill()
    print(f"{bad} failed");sys.exit(bad>0)
try:
    section("a clean Notepad closes at once")
    if h:=one("notepad.exe","Open Notepad"):
        ask("make it bigger");check(big(h),"it is maximized");ask("close it");check(not win32gui.IsWindow(h),"it closed without a question")
    for n,text in(("notepad.exe","Open Notepad"),("mspaint.exe","Open Paint")):
        section(f"unsaved work in {n}")
        if not(h:=one(n,text)):continue
        front(h)
        if n=="notepad.exe":[keys(ord(c)) for c in "KEEPME"]
        else:draw(h)
        time.sleep(.5);shot(n+"-made")
        def questions():return [w for w,(x,_) in windows().items() if x==n and w!=h]
        def typed():
            e=win32gui.FindWindowEx(h,0,"Edit",None);size=win32gui.SendMessage(e,win32con.WM_GETTEXTLENGTH,0,0)+1;b=ctypes.create_unicode_buffer(size)
            ctypes.windll.user32.SendMessageW(ctypes.c_void_p(e),win32con.WM_GETTEXT,size,b);return b.value
        # First without GODVIEW: the window's own X has to ask, or there is no unsaved work and the case proves nothing.
        win32gui.PostMessage(h,win32con.WM_CLOSE,0,0);q=until(questions,4)
        if not q:print("NOT TESTED the app has no unsaved work, its own X asks nothing: "+win32gui.GetWindowText(h) if win32gui.IsWindow(h) else "NOT TESTED its own X closed it");bad+=1;continue
        win32gui.PostMessage(q[0],win32con.WM_CLOSE,0,0);until(lambda:not questions(),4);check(not questions() and win32gui.IsWindow(h),"the app's own X asked, and cancel keeps the window")
        front(h);v=ask("close it");shot(n+"-asked");check(win32gui.IsWindow(h),"the window with unsaved work is still open");q=questions();check(bool(q),"the app's own save question is open")
        if q:win32gui.PostMessage(q[0],win32con.WM_CLOSE,0,0);until(lambda:not questions(),4)
        check(win32gui.IsWindow(h),"cancel keeps the window")
        if n=="notepad.exe":check("EEPME" in typed().upper(),"the typed word is still there: "+typed()[:40])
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
