# City times, answered without a model and checked against Python's own time zones. Usage: city_times.py <program folder>
import sys;sys.stdout.reconfigure(encoding="utf-8",errors="replace")
import re,datetime,zoneinfo,os,json,time,subprocess,urllib.request,pathlib,tempfile,threading,http.server,win32gui,win32con,win32api,win32process,psutil
APP=pathlib.Path(sys.argv[1]);PORT=8931;PAGE=8123;opened=[];state={}
def hook(p,d=None):return json.load(urllib.request.urlopen(urllib.request.Request(f"http://127.0.0.1:{PORT}{p}",data=d),timeout=6))
def until(test,s=20):
    end=time.time()+s
    while time.time()<end:
        try:
            if v:=test():return v
        except Exception:pass
        time.sleep(.2)
def edge():
    out=[]
    def f(h,_):
        if win32gui.IsWindowVisible(h) and "Edge" in win32gui.GetWindowText(h) and psutil.Process(win32process.GetWindowThreadProcessId(h)[1]).name().lower()=="msedge.exe":out.append(h)
    win32gui.EnumWindows(f,None);return out
folder=pathlib.Path(os.environ["LOCALAPPDATA"])/("Godview" if (APP/"Godview.exe").exists() else "Drew Orbit");folder.mkdir(exist_ok=True)
(folder/"preferences.json").write_text(json.dumps(dict(Read=False,FollowUp=True,Top=True,Auto=True,Version=9,Model="2B",Profile="Gaming",Web=True)))
app=subprocess.Popen([str(next(APP/n for n in("Godview.exe","DrewOrbit.exe") if (APP/n).exists()))],env=dict(os.environ,GODVIEW_TRIAL_PORT=str(PORT)),cwd=str(APP))
assert until(lambda:hook("/state?since=0")["ready"],60),"the app did not start"
time.sleep(3);bad=0
def view():return hook("/state?since=999999999")["view"]
for words,zone in (("what time is it in Tokyo","Asia/Tokyo"),("what's the time in the central time zone","America/Chicago"),("what time is it in London","Europe/London"),("what time zone is Lisbon in",None),("what's playing",None)):
    hook("/reset",b" ");time.sleep(1);t=time.time();hook("/type",words.encode());time.sleep(.5)
    while time.time()-t<30 and view()["busy"] and not view()["review"]:time.sleep(.05)
    took=time.time()-t;time.sleep(.5);said=view()["answer"];print(f'  "{words}" -> {took:.1f} s, {said!r}',flush=True)
    if zone:
        now=datetime.datetime.now(zoneinfo.ZoneInfo(zone));near=[now+datetime.timedelta(minutes=m) for m in(-1,0,1)]
        ok=any(x.strftime("%H:%M") in said or re.search(rf"(?<!\d)0?{x.hour%12 or 12}:{x:%M}\s*{x:%p}",said,re.I) for x in near)
        bad+=not ok;print(("PASS " if ok else "FAIL ")+words+": the right time, "+now.strftime("%H:%M"),flush=True)
    ok="engine" not in said and "model" not in said.lower();bad+=not ok;print(("PASS " if ok else "FAIL ")+words+": answered without the model",flush=True)
app.kill();print(f"{bad} failed");sys.exit(bad>0)
