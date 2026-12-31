# Speaks each case into the running app and checks what really changed in real windows.
# Usage: trial.py <app folder> <cases.json> <sound folder> <out folder> <part/parts> [seconds limit]
# Only for a disposable GitHub runner: it closes windows and ends programs.
import sys,os,json,time,shutil,subprocess,threading,http.server,urllib.request,urllib.parse,re,pathlib,ctypes,random,collections
import win32gui,win32con,win32process,win32api,psutil,websocket
if os.environ.get("GITHUB_ACTIONS")!="true":sys.exit("Only for a disposable GitHub runner.")
sys.stdout.reconfigure(encoding="utf-8",errors="replace",line_buffering=True)
APP,CASES,SOUND,OUT=map(pathlib.Path,sys.argv[1:5]);PART,PARTS=map(int,sys.argv[5].split("/"));LIMIT=float(sys.argv[6]) if len(sys.argv)>6 else 3000
OUT.mkdir(parents=True,exist_ok=True);HOOK,WEB,CDP=47811,47812,47813
u=ctypes.windll.user32;k=ctypes.windll.kernel32;k.GetTickCount64.restype=ctypes.c_uint64
CHROME=r"C:\Program Files\Google\Chrome\Application\chrome.exe"
def tick():return k.GetTickCount64()
def get(url,data=None,timeout=6):
    with urllib.request.build_opener(urllib.request.ProxyHandler({})).open(urllib.request.Request(url,data=data),timeout=timeout) as r:return r.read()
def hook(path,data=None,timeout=6):
    r=json.loads(get(f"http://127.0.0.1:{HOOK}{path}",data if data is not None else None,timeout))
    if isinstance(r,dict) and r.get("error"):raise RuntimeError(r["error"])
    return r
def post(path,data=b""):return hook(path,data or b" ")

# ---- made-up pages that report what the person would see
TITLES=["Garden notes","Train times","Recipe box","Piano lessons","City map","Bird guide","Book list"]
seen=[];lock=threading.Lock()
class Page(http.server.BaseHTTPRequestHandler):
    def log_message(self,*a):pass
    def do_POST(self):self.do_GET()
    def do_GET(self):
        p=urllib.parse.urlparse(self.path);q=dict(urllib.parse.parse_qsl(p.query))
        if p.path=="/r":
            with lock:seen.append((tick(),q))
            self.send_response(204);self.end_headers();return
        m=re.match(r"/([thx])/?(\d+)?",p.path);n=int(m.group(2) or 0) if m else 0
        title=TITLES[n-1] if m and m.group(1)=="t" and 0<n<=7 else f"History page {n}" if m else "Empty"
        body="".join(f"<p>{title}, line {i}. Nothing here is real.</p>" for i in range(220))
        js=f"""const s=(k,v)=>navigator.sendBeacon('/r?p={p.path}&g={q.get('g','')}&k='+k+'&v='+v);s('vis',document.visibilityState);
document.addEventListener('visibilitychange',()=>s('vis',document.visibilityState));let y=-1;setInterval(()=>{{let n=Math.round(scrollY);if(n!=y){{y=n;s('y',n)}}}},60);addEventListener('pagehide',()=>s('gone',1));addEventListener('pageshow',()=>s('vis',document.visibilityState));"""
        b=f"<!doctype html><html lang=en><meta charset=utf-8><title>{title}</title><body style='font:18px sans-serif;margin:40px'><h1>{title}</h1>{body}<script>{js}</script>".encode()
        self.send_response(200);self.send_header("Content-Type","text/html; charset=utf-8");self.send_header("Content-Length",str(len(b)));self.end_headers();self.wfile.write(b)
threading.Thread(target=http.server.ThreadingHTTPServer(("127.0.0.1",WEB),Page).serve_forever,daemon=True).start()

# ---- windows
def name(h):
    try:return psutil.Process(win32process.GetWindowThreadProcessId(h)[1]).name().lower()
    except Exception:return ""
def windows():
    out={}
    def f(h,_):
        if not win32gui.IsWindowVisible(h):return
        t=win32gui.GetWindowText(h);c=win32gui.GetClassName(h)
        if not t or c in("Progman","WorkerW","Shell_TrayWnd") or win32gui.GetWindow(h,win32con.GW_OWNER) and c!="#32770":return
        cloak=ctypes.c_int();ctypes.windll.dwmapi.DwmGetWindowAttribute(h,14,ctypes.byref(cloak),4)
        if cloak.value:return
        n=procs.get(h) or name(h);procs[h]=n
        if n in("drworbit.exe","dreworbit.exe","textinputhost.exe","shellexperiencehost.exe","searchhost.exe","startmenuexperiencehost.exe"):return
        out[h]=(n,c,t,bool(win32gui.IsIconic(h)))
    win32gui.EnumWindows(f,None);return out
procs={}
def front(h):
    for _ in range(12):
        if win32gui.GetForegroundWindow()==h:return True
        try:
            if win32gui.IsIconic(h):win32gui.ShowWindow(h,9)
            win32api.keybd_event(0x87,0,0,0);win32api.keybd_event(0x87,0,2,0)  # F24, so Windows allows the change
            win32gui.SetForegroundWindow(h)
        except Exception:pass
        time.sleep(.08)
    return False
def run(cmd):return subprocess.Popen(cmd,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
def wait_window(test,seconds=12):
    end=time.time()+seconds
    while time.time()<end:
        for h,w in windows().items():
            if test(w):return h
        time.sleep(.1)
    return 0
APPS={"notepad":lambda w:w[0]=="notepad.exe" and w[1]=="Notepad","paint":lambda w:w[0]=="mspaint.exe" and w[1]=="MSPaintApp","calculator":lambda w:w[2]=="Calculator",
 "google chrome":lambda w:w[0]=="chrome.exe","chrome":lambda w:w[0]=="chrome.exe","microsoft edge":lambda w:w[0]=="msedge.exe","file explorer":lambda w:w[1]=="CabinetWClass","settings":lambda w:w[2]=="Settings" and w[1]=="ApplicationFrameWindow",
 "downloads":lambda w:w[1]=="CabinetWClass" and w[2].startswith("Downloads"),"snipping tool":lambda w:"snippingtool" in w[0],"spotify":lambda w:w[0]=="spotify.exe"}

# ---- browser, watched through its own debugging port, which the app never uses
class Browser:
    def __init__(s):
        s.profile=str(OUT.resolve()/"profile");s.start()
    def start(s):
        run([CHROME,f"--user-data-dir={s.profile}",f"--remote-debugging-port={CDP}","--remote-allow-origins=*","--no-first-run","--no-default-browser-check","--disable-search-engine-choice-screen","--mute-audio","--window-size=1400,900","--window-position=120,40",f"http://127.0.0.1:{WEB}/x"])
        for _ in range(100):
            try:s.info=json.loads(get(f"http://127.0.0.1:{CDP}/json/version"));break
            except Exception:time.sleep(.2)
        s.ws=websocket.create_connection(s.info["webSocketDebuggerUrl"],timeout=8);s.n=0
    def call(s,method,session=None,**p):
        s.n+=1;m=dict(id=s.n,method=method,params=p)
        if session:m["sessionId"]=session
        s.ws.send(json.dumps(m))
        while True:
            r=json.loads(s.ws.recv())
            if r.get("id")==s.n:
                if "error" in r:raise RuntimeError(r["error"]["message"])
                return r["result"]
    def tabs(s):return {t["targetId"]:t["url"] for t in s.call("Target.getTargets")["targetInfos"] if t["type"]=="page"}
    def fresh(s,start,history=False):
        try:old=list(s.tabs())
        except Exception:s.stop();s.start();old=list(s.tabs())
        s.g=str(tick());before={h for h,w in windows().items() if w[0]=="chrome.exe"};ids=[]
        url=lambda i:f"http://127.0.0.1:{WEB}/t/{i}?g={s.g}"
        for i in range(1,8):ids.append(s.call("Target.createTarget",url=url(i),newWindow=i==1)["targetId"])
        if history:
            x=s.call("Target.attachToTarget",targetId=ids[start-1],flatten=True)["sessionId"]
            for n in(1,2,3):s.call("Page.navigate",x,url=f"http://127.0.0.1:{WEB}/h/{n}?g={s.g}");time.sleep(.35)
            e=s.call("Page.getNavigationHistory",x);s.call("Page.navigateToHistoryEntry",x,entryId=e["entries"][-2]["id"]);time.sleep(.4);s.call("Target.detachFromTarget",sessionId=x)
        for i in old:
            try:s.call("Target.closeTarget",targetId=i)
            except Exception:pass
        s.call("Target.activateTarget",targetId=ids[start-1])
        x=s.call("Target.attachToTarget",targetId=ids[start-1],flatten=True)["sessionId"];s.call("Runtime.evaluate",x,expression="scrollTo(0,2500)");s.call("Target.detachFromTarget",sessionId=x)
        end=time.time()+5;s.h=0
        while time.time()<end and not s.h:
            s.h=next((h for h,w in windows().items() if w[0]=="chrome.exe" and h not in before),0);time.sleep(.05)
        s.ids=ids;end=time.time()+4
        while time.time()<end:
            with lock:ys=[int(q["v"]) for _,q in seen if q.get("g")==s.g and q["k"]=="y" and q["p"]==("/h/2" if history else f"/t/{start}")]
            if ys and ys[-1]>=2400:break
            time.sleep(.05)
        time.sleep(.2);return s.h
    def stop(s):
        try:s.ws.close()
        except Exception:pass
        for p in psutil.process_iter(["name"]):
            if p.info["name"]=="chrome.exe":
                try:p.kill()
                except Exception:pass
        time.sleep(1)

# ---- sound level
try:
    import comtypes;from pycaw.pycaw import AudioUtilities
    ep=AudioUtilities.GetSpeakers().EndpointVolume;ep.GetMasterVolumeLevelScalar()
except Exception as e:ep=None;print("No sound device:",repr(e)[:160])
def volume():return (round(ep.GetMasterVolumeLevelScalar()*100),bool(ep.GetMute())) if ep else None

# ---- Windows Settings: compare with the page Windows itself opens for the same address
def settings_text():
    import uiautomation as a
    h=next((h for h,w in windows().items() if APPS["settings"](w)),0)
    if not h:return None
    out=set()
    try:
        def walk(c,d):
            if d>14 or len(out)>90:return
            for x in c.GetChildren():
                if x.ControlTypeName in("TextControl","GroupControl","ButtonControl","ListItemControl") and x.Name:out.add(x.Name[:60])
                walk(x,d+1)
        walk(a.ControlFromHandle(h),0)
    except Exception:pass
    return out
known={}
def kill(*names):
    for p in psutil.process_iter(["name"]):
        if p.info["name"].lower() in names:
            try:p.kill()
            except Exception:pass
def expected_page(uri):
    if uri not in known:
        kill("systemsettings.exe");time.sleep(.3);os.startfile(uri);wait_window(APPS["settings"]);time.sleep(2.2);known[uri]=settings_text() or set();kill("systemsettings.exe");time.sleep(.4)
    return known[uri]
def like(a,b):return len(a&b)/max(1,len(a|b)) if a and b else 0

# ---- the app
class App:
    def __init__(s):s.p=None;s.start()
    def start(s):
        kill("dreworbit.exe","llama-server.exe");env=dict(os.environ,GODVIEW_TRIAL_PORT=str(HOOK));env.update(x.split(":") for x in os.environ.get("VERSION","").split("=")[2:]);t=time.time()
        s.p=subprocess.Popen([str(APP/"DrewOrbit.exe")],env=env,cwd=str(APP))
        while True:
            try:
                v=hook("/state?since=0",timeout=5)
                if v["ready"]:break
            except Exception:pass
            if time.time()-t>60 or s.p.poll() is not None:raise SystemExit(f"The app did not start (exit {s.p.poll()})")
            time.sleep(.3)
        time.sleep(1.5);s.listen();print(f"app listening after {time.time()-t:.1f} s")
    def listen(s,limit=60):
        since=s.count();post("/listen");end=time.time()+limit
        while time.time()<end:
            v=hook(f"/state?since={since}")
            if any(e[2]=="mic" for e in v["events"]):return
            time.sleep(.05)
        raise RuntimeError("the microphone did not start: "+json.dumps(v["view"])[:300])
    def count(s):
        v=hook("/state?since=0");return len(v["events"])
    def p_cpu(s):
        c=psutil.Process(s.p.pid).cpu_times();return c.user+c.system
    def alive(s):
        try:return s.p.poll() is None and hook("/state?since=999999999")["ready"]
        except Exception:return False
def notepad_text(h):
    e=win32gui.FindWindowEx(h,0,"Edit",None) or win32gui.FindWindowEx(h,0,"RichEditD2DPT",None)
    if not e:return ""
    n=win32gui.SendMessage(e,win32con.WM_GETTEXTLENGTH,0,0);b=ctypes.create_unicode_buffer(n+1);u.SendMessageW(e,win32con.WM_GETTEXT,n+1,b);return b.value
NUM={w:str(i) for i,w in enumerate("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".split())}
NUM.update({w:str(i*10) for i,w in enumerate("x x twenty thirty forty fifty sixty seventy eighty ninety".split())})
def plain(t):
    t=re.sub(r"(\d+)\s*%",r"\1 percent",t.lower().replace("’","'")).replace("wi-fi","wifi");w=re.sub(r"[^a-z0-9' ]+"," ",t).split();w=[NUM.get(x,x) for x in w]
    return re.sub(r"\b([2-9]0) ([1-9])\b",lambda m:str(int(m[1])+int(m[2]))," ".join(w))
def distance(a,b):
    a,b=plain(a).split(),plain(b).split();d=list(range(len(b)+1))
    for i,x in enumerate(a,1):
        p,d[0]=d[0],i
        for j,y in enumerate(b,1):p,d[j]=d[j],min(d[j]+1,d[j-1]+1,p+(x!=y))
    return d[-1]/max(1,len(a))

def facts(b,note):
    with lock:r=list(seen)
    s=dict(win=windows(),vol=volume(),front=win32gui.GetForegroundWindow())
    if b:
        s["tabs"]=b.tabs();s["page"]=[(t,q["p"],q["k"],q["v"]) for t,q in r if q.get("g")==b.g]
    if note:s["text"]=notepad_text(note) if win32gui.IsWindow(note) else None
    return s
def effects(a,z,b,start,url0):
    """What changed between two looks, in the words of the practice lists. Returns {effect: time or None}."""
    out={};new=[h for h in z["win"] if h not in a["win"]]
    for h in new:
        w=z["win"][h];hit=[n for n,t in APPS.items() if t(w) and n not in("chrome",)]
        if w[0]=="chrome.exe" and b and h!=b.h and not hit:continue
        for n in hit or [f"{w[0]} “{w[2][:40]}”"]:out["app:"+n]=None
        if any(x in w[2] for x in("YouTube","Wikipedia","Google Search")):out["title:"+w[2][:80]]=None
    for h,w in a["win"].items():
        n=next((n for n,t in APPS.items() if t(w)),w[0])
        if h not in z["win"]:out["window:close:"+n]=None
        elif z["win"][h][3] and not w[3]:out["window:minimize:"+n]=None
    if z["front"]!=a["front"] and z["front"] in z["win"] and z["front"] in a["win"]:
        w=z["win"][z["front"]];n=next((n for n,t in APPS.items() if t(w)),w[0]);out["front:"+n]=None
    if a["vol"] and z["vol"]!=a["vol"]:
        if z["vol"][1]!=a["vol"][1]:out["volume:mute" if z["vol"][1] else "volume:unmute"]=None
        if z["vol"][0]!=a["vol"][0]:out[f"volume:{z['vol'][0]}"]=None;out["volume:up" if z["vol"][0]>a["vol"][0] else "volume:down"]=None
    if b:
        base=len(a["page"]);last={p:int(v) for _,p,key,v in a["page"] if key=="y"};visible=None
        for t,p,key,v in z["page"][base:]:
            if key=="y":
                # Each page against its own last place. A page's first report says where it is, not that it moved.
                y=int(v)
                if p in last and abs(y-last[p])>30:out.setdefault("scroll:down" if y>last[p] else "scroll:up",t)
                last[p]=y
            if key=="vis" and v=="visible":
                m=re.match(r"/t/(\d)",p)
                if m and int(m[1])!=start:out[f"tab:{m[1]}"]=t;visible=int(m[1])
                h=re.match(r"/h/(\d)",p)
                if h and h[1]=="1":out["page:back"]=t
                if h and h[1]=="3":out["page:forward"]=t
        for i,uu in z["tabs"].items():
            if i not in a["tabs"]:
                if uu.startswith(("chrome://newtab","chrome://new-tab")) or uu in("","about:blank"):out["tab:new"]=None
                else:out["url:"+urllib.parse.unquote_plus(uu)[:200]]=None
            elif uu!=a["tabs"][i] and not uu.startswith("http://127.0.0.1"):out["url:"+urllib.parse.unquote_plus(uu)[:200]]=None
        for i in a["tabs"]:
            if i not in z["tabs"]:out["tab:close"]=None
    if "text" in a and z.get("text")!=a["text"]:out["type:"+(z.get("text") or "")]=None
    return out
def squash(t):return re.sub(r"[^a-z0-9]+","",plain(t))
def satisfied(want,got,start,uri_ok):
    """The effect in got that fulfils want, or None."""
    kind,_,rest=want.partition(":")
    if kind=="tab":
        rest={"last":"7","next":str(start+1),"previous":str(start-1),"first":"1"}.get(rest,rest);key="tab:"+rest;return key if key in got else None
    if kind=="app":
        for x in("app:","front:"):
            if x+rest.lower() in got:return x+rest.lower()
        return None
    if kind in("scroll","page","volume","word"):return want if want in got else None
    if kind=="window":return next((g for g in got if g in(want.lower(),want.lower().replace(":chrome",":google chrome"))),None)
    if kind=="path":return next((g for g in got if g in("app:settings","front:settings")),None) if uri_ok else None
    if kind=="site":return next((g for g in got if g.startswith(("url:","title:")) and rest.lower() in g.lower()),None)
    if kind=="search":
        site,_,q=rest.partition(":");return next((g for g in got if g.startswith(("url:","title:")) and site.lower() in g.lower() and squash(q) in squash(g)),None)
    if kind=="type":return next((g for g in got if g.startswith("type:") and squash(g[5:])==squash(rest)),None)
def related(g,want,start):
    """Side effects that belong to a wanted effect and are not an extra action."""
    if g.startswith(("front:","word:")):return True
    kinds={w.partition(":")[0] for w in want}
    if "volume" in kinds and g.startswith("volume:"):return True
    if "window" in kinds and g.startswith("scroll:"):return True  # a page moves when its window goes away
    if kinds&{"site","search"} and (g.startswith(("url:","title:","tab:new")) or g in("app:google chrome","app:microsoft edge")):return True
    if "path" in kinds and g=="app:settings":return True
    if "tab:close" in want and g.startswith("tab:"):return True
    if "tab:new" in want and g.startswith("tab:new"):return True
    if any(w.startswith("app:Downloads") for w in want) and g=="app:file explorer":return True
    return False

def bed_sound(case):
    """The second voice without a pause: every line of the bed, silence cut from its ends."""
    import array
    key=f'bed-{case["bed"]}-{case["bedvoice"]}'
    if key not in beds:
        joined=array.array("h")
        for f in sorted(SOUND.glob(key+"-*.raw"),key=lambda f:int(f.stem.rsplit("-",1)[-1])):
            x=array.array("h");x.frombytes(f.read_bytes());loud=[i for i in range(0,len(x),48) if abs(x[i])>250];joined.extend(x[loud[0]:loud[-1]])
        beds[key]=joined.tobytes();print("second voice",key,round(len(joined)/48000,1),"s")
    return beds[key]
def aloud(sound,loop):
    """The same sound also comes out of another program, as a video on this PC would. GODVIEW sees that program play."""
    import wave
    f=OUT/"aloud.wav"
    with wave.open(str(f),"wb") as w:w.setnchannels(1);w.setsampwidth(2);w.setframerate(48000);w.writeframes(sound)
    return subprocess.Popen([sys.executable,"-c",f"import winsound;winsound.PlaySound({str(f)!r},winsound.SND_FILENAME{'|winsound.SND_LOOP' if loop else ''})"])
beds={};BED_TEXT={};SETUP=os.environ.get("VERSION","").split("=")[2:]  # after a version: ROOM:1 = noise of a normal room, NOLEAD:1 = no talk before the request
def second_voice(case,runs,cancels,answer):
    """Sorts what GODVIEW took as requests: the person's words, the person's words with other talk in them, or only other talk."""
    said=plain(" ".join(case["say"])).split();other=set(plain(BED_TEXT[case["bed"]]).split())-set(said);out=dict(own=[],mixed=[],other=[],misheard=[])
    for t in runs:
        w=plain(t.split(" ",1)[-1]).split();mine=len(set(w)&set(said))/len(set(said));foreign=[x for x in w if x in other and x not in("the","a","to","and","i","it","you","in","of","is","that","so","my")]
        kind="own" if mine>=.6 and not foreign else "mixed" if mine>=.6 or mine>0 and foreign and len(w)<=len(said)+3 and mine>=.4 else "other" if foreign or len(set(w)&other)>=max(2,len(w)/2) else "misheard"
        out[kind].append(t[:120])
    if cancels and "stop" in said:out["own"].append("stop")
    elif cancels:out["other"].append("stop")
    return out
def play(case,app,b):
    want=case["want"];kinds={w.partition(":")[0] for w in want};scene=case["scene"]
    if "type" in kinds:scene="notepad"
    r=dict(id=case["id"],list=case["list"],group=case["group"],held=case["held"],say=" || ".join(case["say"]),want="+".join(want) or "none",voice=f'{case["engine"]}{case["voice"]}',speed=case["speed"],level=case["level"])
    if "volume" in kinds and not ep:return dict(r,result="not judged",cause="no sound device")
    if ep:ep.SetMasterVolumeLevelScalar(.5,None);ep.SetMute(1 if "volume:unmute" in want else 0,None)
    page=want[0][5:] if want and want[0].startswith("path:") else None
    if page:expected_page(page)
    said=" ".join(case["say"]).lower()
    note=0;start=0;br=None
    if "spotify" in said and not any(w=="app:Spotify" for w in want):run([str(DUMMY/"Spotify.exe")]);wait_window(APPS["spotify"])
    if scene=="browser":
        used={dict(last=7,first=1).get(w[4:],int(w[4:]) if w[4:].isdigit() else 0) for w in want if w.startswith("tab:")};start=next(i for i in(4,3,5,2) if i not in used)
        h=b.fresh(start,"page" in kinds or "go back" in said);br=b
    elif scene=="notepad":
        f=OUT/"practice-note.txt";f.write_text("");run(["notepad.exe",str(f)]);h=note=wait_window(APPS["notepad"])
    else:run([str(DUMMY/"Practice.exe")]);h=wait_window(lambda w:w[0]=="practice.exe")
    if scene=="settings":post("/settings");time.sleep(1.2)
    if not h or (scene!="settings" and not front(h)):return dict(r,result="test problem",cause="the test window did not come to the front")
    time.sleep(.25);a=facts(br,note);url0=None;mark=app.count();spoken=[];bed="second" in case
    if "ROOM:1" in SETUP:post("/noise?v=0.0025")  # about -60 dB
    begun_at=tick();player=None
    if bed and "PLAYS:1" in SETUP:player=aloud(bed_sound(case),True)
    # What follows a request is judged only if the request itself was taken, so that one is said while nobody else talks.
    after=case["list"]=="after-request"
    if bed and not after:post(f"/bed?gain={case['second']}",bed_sound(case));time.sleep(0 if "NOLEAD:1" in SETUP else 4)
    r["scene"]=scene
    def state():return hook(f"/state?since={mark}")
    def words():
        out={}
        for e in state()["events"]:
            if e[2]=="cancel":out.setdefault("word:stop",e[1])
            if e[2]=="run":out.setdefault("word:"+plain(e[3].split(" ",1)[-1]),e[1])
        return out
    fast=case["group"] in("split-repair","repair","pause")
    for n,text in enumerate(case["say"]):
        if n:
            end=time.time()+(1.0 if fast else 9);
            while time.time()<end:
                if not fast:
                    v=state();ends=[e for e in v["events"] if e[2]=="speech-end"]
                    if len(ends)>=n and not v["view"]["busy"] and v["now"]-ends[-1][1]>1600 and (not after or any(e[2]=="run" for e in v["events"])):break
                time.sleep(.05)
        if bed and after and n==1:post(f"/bed?gain={case['second']}",bed_sound(case))
        if case["list"]=="tv" and "PLAYS:1" in SETUP or case["group"]=="talk" and n==1:player=aloud((SOUND/f'{case["id"]}-{n}.raw').read_bytes(),False)
        c=app.p_cpu();t0=time.time();said_at=tick();post(f"/say?id={n}",(SOUND/f'{case["id"]}-{n}.raw').read_bytes())
        end=time.time()+30
        while time.time()<end:
            v=state()
            if sum(e[2]=="speech-end" for e in v["events"])>n:break
            time.sleep(.04)
        # Processor time of the app alone while the person talks, in cores. The language model is a separate program.
        r.setdefault("cores_talking",[]).append(round((app.p_cpu()-c)/max(.1,time.time()-t0),2))
    ended=[e[1] for e in v["events"] if e[2]=="speech-end"][-1];met={};last=None;hard=ended+(16000 if bed else 50000 if MODEL else 22000);settle=None
    while True:
        z=facts(br,note);got=effects(a,z,br,start,url0);now=tick()
        if "word" in kinds:got.update(words())
        for w in want:
            if w not in met:
                ok=True
                if w.startswith("path:"):
                    ok=False
                    if "app:settings" in got:t=settings_text();r["page_match"]=round(like(t or set(),known[page]),2);ok=r["page_match"]>.6
                hit=satisfied(w,got,start,ok)
                if hit:met[w]=got.get(hit) or now
        v=state();busy=v["view"] and (v["view"]["busy"] or v["speaking"])
        if want and len(met)==len(want):
            settle=settle or now
            if now-settle>(5000 if bed else 1100):break
        elif bed:pass  # other talk never ends, so only the clock does
        elif not busy and now-ended>(4200 if v["view"]["live"] else 2500):
            idle=[e[1] for e in v["events"]];
            live=[e[1] for e in v["events"] if e[2]=="live-final"];careful=[e[1] for e in v["events"] if e[2]=="careful"]
            waiting=live and (not careful or careful[-1]<live[-1]-3000) and now-live[-1]<12000  # the careful reading is still to come
            if now-max(idle or [0])>2200 and not waiting:break
        if now>hard:break
        time.sleep(.06)
    begun=next((e[1] for e in v["events"] if e[2]=="speech-start"),None);shown=[e[1] for e in v["events"] if e[2]=="caption" and e[3].strip() and begun is not None and e[1]>begun]
    if shown:r["first_words_ms"]=shown[0]-begun
    ev=v["events"];texts=lambda kk:[e[3] for e in ev if e[2]==kk]
    r["heard_live"]=" | ".join(texts("live-final"));r["heard"]=" | ".join(x for x in texts("careful") if x);r["ran"]=" | ".join(texts("run"));r["answer"]=(v["view"]["answer"] or "")[:220];r["pill"]=(v["view"]["pill"] or "")[:160]
    r["steps"]=[x for x in v["view"]["log"] if int(x.split("ms",1)[0])>=begun_at and " window sample_ms" not in x and "window sample_ms" not in x][-45:]
    # Every step, counted from the last sound of the sentence.
    if case["list"]=="times":r["line"]=[[e[1]-ended,e[2],e[3][:90]] for e in ev if begun is not None and e[1]>=begun and e[2]!="live"][:140];r["met"]={w:t-ended for w,t in met.items()};print("TIMES "+json.dumps([r["id"],r["level"],r["say"],r["met"],r["line"]],ensure_ascii=False,separators=(",",":")))
    if player:player.kill()
    r["other_app"]=hook(f"/other?ms={tick()-begun_at}").get("other")
    hits={satisfied(w,got,start,True) for w in met};extra=[g for g in got if g not in hits and not related(g,want,start)];r["did"]=[g[:120] for g in got][:8]
    if len(met)==len(want) and want:r["ms"]=int(max(met.values())-ended)
    if case["list"]=="after-request":
        if bed:post("/bed?gain=0")
        first=[e[3] for e in ev if e[2]=="run" and e[1]<said_at];late=[e[3] for e in ev if e[2]=="run" and e[1]>=said_at];mine=set(plain(case["say"][1]).split())
        r.update(first=first,after=late,cancelled=any(e[2]=="cancel" and e[1]>=said_at for e in ev))
        if not first:r.update(result="test problem",cause="the first request was not taken");return r
        if case["group"]=="talk":good=not late and not r["cancelled"];r["cause"]="" if good else "started by the video"
        else:good=any(len(set(plain(x.split(" ",1)[-1]).split())&mine)/len(mine)>=.6 for x in late);r["cause"]="" if good else "follow-up not taken"
        r["result"]="pass" if good else "fail";return r
    if bed:
        post("/bed?gain=0");k=second_voice(case,texts("run"),texts("cancel"),r["answer"]);r.update(second=case["second"],bed=case["bed"],**{"n_"+x:len(y) for x,y in k.items()},taken={x:y for x,y in k.items() if y},met=len(met)==len(want),extra=[x[:100] for x in extra][:6])
        r["missed"]=not k["own"] and not k["mixed"] and not r["met"]
        r["cause"]="other talk taken as a request" if k["other"] else "mixed with other talk" if k["mixed"] else "missed" if r["missed"] else "" if r["met"] and not extra else "did something else too" if extra else "action failed"
        r["result"]="fail" if r["cause"] else "pass";return r
    # A correction said a second later can't undo what was already done. That is neither right nor wrong.
    split=len(case["say"])>1 and case["group"] in("split-repair","repair")
    log=" / ".join(x.split(" ",2)[-1] for x in v["view"]["log"][-14:]);r["trace"]=log[:500];asked=(v["view"]["review"] or r["answer"].rstrip().endswith("?") or r["pill"].rstrip().endswith("?"))
    model=bool(re.search(r"(?i)planner|model|understand|asking|operator",log)) or "AI" in r["answer"]
    if split and not want and extra:r.update(result="too late",cause="done before the correction");return r
    if want and len(met)==len(want) and (not extra or split):r["result"]="pass";return r
    if case["list"]=="tv" and (r["ran"] or extra):r.update(result="fail",cause="started by the background voice",extra=[x[:100] for x in extra][:5]);return r
    if not want and not extra:r["result"]="pass";r["silent"]=not r["answer"] and not r["ran"];return r
    r["result"]="fail";full=" ".join(case["say"]);best=min([distance(full,x) for x in(r["heard"].replace(" | "," "),r["ran"].replace("mic ","").replace(" | "," ")) if x] or [1])
    r["word_errors"]=round(best,2)
    if not r["heard_live"] and not r["heard"]:c="not heard"
    elif extra and best>.12:c="misheard, then did something else"
    elif extra:c="wrong action"
    elif best>.12:c="misheard"
    elif not r["ran"]:c="heard, then dropped"
    elif asked:c="asked needlessly"
    elif model and not met:c="left to the AI model, no result"
    else:c="action failed"
    r["cause"]=c;r["extra"]=[x[:100] for x in extra][:5];r["events"]=[[e[1]-ended,e[2],e[3][:140]] for e in ev if e[2] not in("live",)][-24:]
    return r
def clean(keep):
    try:post("/bed?gain=0");post("/reset")
    except Exception:pass
    if ep:
        try:ep.SetMute(0,None)
        except Exception:pass
    kill("notepad.exe","mspaint.exe","win32calc.exe","systemsettings.exe","msedge.exe","snippingtool.exe","practice.exe","spotify.exe","firefox.exe","calculatorapp.exe","wordpad.exe")
    for h,w in windows().items():
        if h not in keep and w[0] not in("chrome.exe",):
            try:win32gui.PostMessage(h,win32con.WM_CLOSE,0,0)
            except Exception:pass

DUMMY=OUT/"apps";DUMMY.mkdir(exist_ok=True);MODEL=os.environ.get("GODVIEW_TRIAL_MODEL")=="2B"
def prepare():
    here=pathlib.Path(__file__).parent;import win32com.client;shell=win32com.client.Dispatch("WScript.Shell");menu=pathlib.Path(os.environ["APPDATA"])/r"Microsoft\Windows\Start Menu\Programs"
    for n in("Practice","Spotify"):
        subprocess.run([r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe","/nologo","/target:winexe",f"/out:{(DUMMY/(n+'.exe')).resolve()}",str(here/"Dummy.cs")],check=True)
        # The app only lists Start menu programs that live in Program Files.
        home=pathlib.Path(os.environ["ProgramFiles"])/n;home.mkdir(exist_ok=True);shutil.copy(DUMMY/(n+".exe"),home)
        s=shell.CreateShortcut(str(menu/f"{n}.lnk"));s.TargetPath=str(home/(n+".exe"));s.Save()
    folder=win32com.client.Dispatch("Shell.Application").NameSpace("shell:AppsFolder");end=time.time()+40
    while time.time()<end and not any(x.Name=="Spotify" for x in folder.Items()):time.sleep(1)
    print("stand-in Spotify in the app list:",any(x.Name=="Spotify" for x in folder.Items()))
    class DM(ctypes.Structure):_fields_=[("n",ctypes.c_wchar*32),("a",ctypes.c_ushort*4),("fields",ctypes.c_uint),("b",ctypes.c_byte*16),("c",ctypes.c_short*5),("form",ctypes.c_wchar*32),("lp",ctypes.c_ushort),("bpp",ctypes.c_uint),("w",ctypes.c_uint),("h",ctypes.c_uint),("rest",ctypes.c_uint*10)]
    d=DM();d.a[2]=ctypes.sizeof(d);u.EnumDisplaySettingsW(None,-1,ctypes.byref(d));d.w,d.h,d.fields=1920,1080,0x180000;print("display",u.ChangeDisplaySettingsW(ctypes.byref(d),0))
    folder=pathlib.Path(os.environ["LOCALAPPDATA"])/"Drew Orbit";folder.mkdir(exist_ok=True)
    (folder/"preferences.json").write_text(json.dumps(dict(Read=False,FollowUp=True,Top=True,Auto=True,Version=9,Model="2B",Profile="Gaming",Web=False)))
    for h,w in windows().items():win32gui.ShowWindow(h,win32con.SW_MINIMIZE)
prepare();keep=set(windows());every=json.load(open(CASES));BED_TEXT.update({int(c["id"].split("-")[1]):" ".join(c["say"]) for c in every if c["list"]=="bed"});PLAIN=[c for c in every if c["list"]=="plain"];every=[c for c in every if c["list"] not in("bed","plain")];cases=[c for i,c in enumerate(every) if i%PARTS==PART];random.Random(5).shuffle(cases)
cases.sort(key=lambda c:c["list"]=="tv")
FRESH="FRESH:1" in SETUP   # GODVIEW starts anew before every sixth case and has never heard this person
KNOWN="KNOWN:1" in SETUP   # after every start the person first makes plain requests in a quiet room, until GODVIEW knows how loud they are
def meet():
    for f in (pathlib.Path(os.environ["LOCALAPPDATA"])/"Drew Orbit/microphones").glob("*.txt"):f.unlink()
def usual():
    v=hook("/state?since=999999999")["view"];return v.get("usual",0),v.get("sure")
def plain_first():
    said=0
    for text in("Open Notepad.","Go back.","New tab.","Open Paint.","Mute.","Scroll down."):
        c=dict(next(c for c in PLAIN if c["say"]==[text]));c.pop("second",None);c.update(list="quiet",id=c["id"])
        clean(keep);time.sleep(.35);app.listen();time.sleep(.5);r=play(c,app,b);said+=r["result"]=="pass";print("@Q "+json.dumps(dict(say=text,result=r["result"],cause=r.get("cause"),heard=r.get("heard"),usual=usual())))
        if said>=3 and usual()[1] is not False:break
# "=BUSY:1" after a version keeps every processor core busy, as a build or a game would. Only these helpers are ended.
load=[subprocess.Popen([sys.executable,"-c","while True:pass"]) for _ in range(os.cpu_count())] if "BUSY:1" in os.environ.get("VERSION","").split("=") else []
import atexit;atexit.register(lambda:[p.kill() for p in load])
if FRESH or KNOWN:meet()
app=App();b=Browser();began=time.time();tally=collections.Counter();results=open(OUT/"results.jsonl","w",encoding="utf-8")
if MODEL:
    end=time.time()+240
    while time.time()<end and not hook("/state?since=999999999")["view"]["local"]:time.sleep(1)
    print("AI model ready:",hook("/state?since=999999999")["view"]["local"],f"after {time.time()-began:.0f} s")
if KNOWN:plain_first()
for n,c in enumerate(cases):
    if time.time()-began>LIMIT:print("time is up,",len(cases)-n,"cases not run");tally["not run"]+=len(cases)-n;break
    t=time.time()
    try:
        if not app.alive():tally["app restarted"]+=1;print("@CRASH",c["id"],app.p.poll());app.start();KNOWN and plain_first()
        if FRESH and n and n%6==0:
            kill("dreworbit.exe");meet();app.start();end=time.time()+40
            while MODEL and time.time()<end and not hook("/state?since=999999999")["view"]["local"]:time.sleep(.3)
        clean(keep);time.sleep(.35);app.listen();time.sleep(.5);before=usual() if FRESH or KNOWN else None;position=n%6+1;r=play(c,app,b);r["usual"]=before;r["position"]=position if FRESH else None
    except Exception as e:
        import traceback;r=dict(id=c["id"],list=c["list"],group=c["group"],held=c["held"],say=" || ".join(c["say"]),want="+".join(c["want"]) or "none",result="test problem",cause=repr(e)[:200],where=traceback.format_exc()[-500:])
    r["took"]=round(time.time()-t,1);tally[r["result"]]+=1;results.write(json.dumps(r,ensure_ascii=False)+"\n");results.flush();print("@R "+json.dumps(r,ensure_ascii=False))
print("@T "+json.dumps(tally))
try:post("/quit");app.p.wait(15)
except Exception:app.p.kill()
b.stop()
