# Types requests about the microphone into the real app and reads the level from Windows itself.
# Usage: trial.py <app folder built with GodviewLocal=true>. Only for a disposable GitHub runner with a virtual sound device.
import sys,os,time,subprocess,pathlib
if os.environ.get("GITHUB_ACTIONS")!="true":sys.exit("Only for a disposable GitHub runner.")
sys.stdout.reconfigure(encoding="utf-8",errors="replace",line_buffering=True)
import uiautomation as ui,psutil,level,lowtoken
app=pathlib.Path(sys.argv[1]).resolve();exe=str(app/"DrewOrbit.exe")
bad=0
def check(ok,what):
    global bad;bad+=not ok;print(("ok    " if ok else "FAIL  ")+what)
def near(a,b,by=1.0):return abs(a-b)<=by
def windows():return [w for w in ui.GetRootControl().GetChildren() if w.ProcessId==pid]
def find(id,seconds=10):
    end=time.time()+seconds
    while time.time()<end:
        for w in windows():
            c=w.Control(AutomationId=id,searchDepth=30)
            if c.Exists(0,0):return c
        time.sleep(.2)
def value(c):
    p=c.GetPattern(ui.PatternId.ValuePattern);return p.Value if p else ""
def words(id):
    c=find(id,.1)
    try:return value(c) or c.Name if c else ""
    except Exception:return ""
def dump():
    for w in windows():
        print("window",w.Name,w.BoundingRectangle)
        for c,d in ui.WalkControl(w,maxDepth=12):
            if c.Name or c.AutomationId:print("  "*d,c.ControlTypeName,repr(c.AutomationId),repr(c.Name[:90]),c.BoundingRectangle)
def say(text):
    lowtoken.start([exe,"--open"],str(app));time.sleep(1.2)
    box=find("Input")
    if not box:dump();sys.exit("The box to type in was not found.")
    box.SetFocus();box.SendKeys("{Ctrl}a",waitTime=.05);box.SendKeys(text,interval=.01,waitTime=.1)
    typed=value(box)
    if typed!=text:print("      in the box:",repr(typed))
    box.SendKeys("{Enter}",waitTime=.1);time.sleep(4)
    now=level.read();print(f"“{text}”: Windows has {now:.1f}% | {words('Answer')!r} | {words('CardText')!r}");return now
first=level.read();print(f"Before: {first:.1f}%");level.write(83.7);start=level.read();print(f"Set for the test: {start:.1f}%")
pid=lowtoken.start([exe],str(app));time.sleep(12)
try:
    print("process",pid,psutil.pid_exists(pid),"administrator:",lowtoken.elevated(pid),[w.Name for w in windows()])
    check(psutil.pid_exists(pid) and not lowtoken.elevated(pid),"the app runs, without administrator rights")
    check(near(level.read(),start,.2),"starting the app changes nothing")
    low=say("my microphone is too loud");check(low<start-10,"“my microphone is too loud” turns it down")
    check(near(say("put it back"),start,.2),"“put it back” gives exactly the level from before")
    check(near(say("set my microphone to 40 percent"),40),"a level that is asked for is set")
    level.write(70);check(near(say("put it back"),70),"a level somebody chose since is left alone")
    a=say("turn my microphone down");b=say("turn my microphone down");check(b<a<70,"twice is lower than once")
    say("put it back");
    check(near(level.read(),a,.2),"“put it back” takes back the last one")
    check(near(say("what time is it"),a,.2),"another request changes nothing")
    if bad:dump()
finally:
    for p in psutil.process_iter(["name"]):
        if p.info["name"]=="DrewOrbit.exe":
            try:p.kill()
            except psutil.Error:pass
    level.write(first)
print("PASS" if not bad else f"{bad} FAILED");sys.exit(bad)
