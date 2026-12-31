# Speaks whole dictations into the running app and reads what stands in Notepad and in a web text box.
# Usage: speak.py <app folder> <sound folder>. Only for a disposable GitHub runner.
import sys,os,json,time,re,pathlib,subprocess,threading,http.server,urllib.request,urllib.parse,ctypes
import win32gui,win32con,win32api,psutil
if os.environ.get("GITHUB_ACTIONS")!="true":sys.exit("Only for a disposable GitHub runner.")
sys.stdout.reconfigure(encoding="utf-8",errors="replace",line_buffering=True)
APP,SOUND=map(pathlib.Path,sys.argv[1:3]);HOOK,WEB=47811,47812;u=ctypes.windll.user32;k=ctypes.windll.kernel32;k.GetTickCount64.restype=ctypes.c_uint64
def get(url,data=None,timeout=8):
    with urllib.request.build_opener(urllib.request.ProxyHandler({})).open(urllib.request.Request(url,data=data),timeout=timeout) as r:return r.read()
def hook(p,data=None):return json.loads(get(f"http://127.0.0.1:{HOOK}{p}",data))
page={"text":"","sent":0}
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self,*a):pass
    def do_POST(self):
        b=json.loads(self.rfile.read(int(self.headers["Content-Length"])));page.update(b) if b["n"]>page.get("n",0) else None;self.send_response(204);self.end_headers()
    def do_GET(self):
        b="""<!doctype html><meta charset=utf-8><title>Dictation page</title><form><textarea id=t aria-label=Message autofocus style='width:95%;height:420px;font:16px sans-serif'></textarea><button>Send</button></form><script>
const t=document.getElementById('t');let sent=0,n=0;let busy=false,more=false;const tell=async()=>{more=true;if(busy)return;busy=true;while(more){more=false;try{await fetch('/',{method:'POST',body:JSON.stringify({text:t.value,sent,n:++n})})}catch(e){more=true;await new Promise(r=>setTimeout(r,100))}}busy=false};t.focus();t.addEventListener('input',tell);
addEventListener('submit',e=>{e.preventDefault();sent++;tell()});addEventListener('keydown',e=>{if(e.key=='F8'){e.preventDefault();t.value='';t.focus();tell()}if(e.key=='Enter'&&!e.shiftKey){sent++;tell()}})</script>""".encode()
        self.send_response(200);self.send_header("Content-Type","text/html");self.send_header("Content-Length",str(len(b)));self.end_headers();self.wfile.write(b)
http.server.ThreadingHTTPServer.request_queue_size=64
threading.Thread(target=http.server.ThreadingHTTPServer(("127.0.0.1",WEB),H).serve_forever,daemon=True).start()
def find(test,s=20):
    end=time.time()+s
    while time.time()<end:
        out=[];win32gui.EnumWindows(lambda h,_:out.append(h) if win32gui.IsWindowVisible(h) and test(win32gui.GetWindowText(h),win32gui.GetClassName(h)) else None,None)
        if out:return out[0]
        time.sleep(.2)
    return 0
def front(h):
    for _ in range(15):
        if win32gui.GetForegroundWindow()==h:return True
        try:win32api.keybd_event(0x87,0,0,0);win32api.keybd_event(0x87,0,2,0);win32gui.SetForegroundWindow(h)
        except Exception:pass
        time.sleep(.1)
    return False
def kill(*n):
    for p in psutil.process_iter(["name"]):
        if (p.info["name"] or "").lower() in n:
            try:p.kill()
            except Exception:pass
def plain(t):return re.sub(r"[.:](?!\w)|[^\w'$%@.:]+"," ",t.lower().replace("’","'")).split()
def exact(t):return t.replace("\n"," ⏎ ").split()
def dist(a,b):
    d=list(range(len(b)+1))
    for i,x in enumerate(a,1):
        p,d[0]=d[0],i
        for j,y in enumerate(b,1):p,d[j]=d[j],min(d[j]+1,d[j-1]+1,p+(x!=y))
    return d[-1]
env=dict(os.environ,GODVIEW_TRIAL_PORT=str(HOOK));app=subprocess.Popen([str(APP/"DrewOrbit.exe")],env=env,cwd=str(APP))
for _ in range(200):
    try:
        if hook("/state?since=0")["ready"]:break
    except Exception:pass
    time.sleep(.3)
time.sleep(2);hook("/listen",b" ")
for _ in range(200):
    if any("can hear after" in x for x in hook("/state?since=0")["view"]["log"]):break
    time.sleep(.3)
print("listening",hook("/state?since=0")["view"]["log"][-3:])
def count():return len(hook("/state?since=0")["events"])
def say(name,wait=1.2):
    mark=count();hook("/say?id="+name,(SOUND/f"{name}.raw").read_bytes())
    while True:
        v=hook(f"/state?since={mark}")
        if any(e[2]=="speech-end" for e in v["events"]):break
        time.sleep(.05)
    time.sleep(wait)
def log(n=8):return " / ".join(x.split(" ",2)[-1] for x in hook("/state?since=0")["view"]["log"][-n:])
def lines():
    for l in hook("/state?since=0")["view"]["log"]:
        if l not in kept:kept.append(l)
    return kept
kept=[]
def seen(what):return sum("dictated writing "+what in l for l in lines())
def wait(what,old,s):
    end=time.time()+s
    while time.time()<end and seen(what)==old:time.sleep(.1)
def settled(read):
    was,since,end=read(),time.time(),time.time()+20
    while time.time()<end and time.time()-since<2:
        time.sleep(.2);now=read()
        if now!=was:was,since=now,time.time()
    return was
def note():
    kill("notepad.exe");gone=time.time()+8
    while time.time()<gone and find(lambda t,c:c=="Notepad",0.1):time.sleep(.1)
    f=pathlib.Path("practice-note.txt").resolve();f.write_text("");subprocess.Popen(["notepad.exe",str(f)]);h=find(lambda t,c:c=="Notepad");time.sleep(.6);front(h);e=win32gui.FindWindowEx(h,0,"Edit",None)
    def read():
        n=win32gui.SendMessage(e,win32con.WM_GETTEXTLENGTH,0,0);b=ctypes.create_unicode_buffer(n+1);u.SendMessageW(e,win32con.WM_GETTEXT,n+1,b);return b.value.replace("\r\n","\n")
    return h,read
subprocess.Popen([r"C:\Program Files\Google\Chrome\Application\chrome.exe",f"--user-data-dir={pathlib.Path('profile').resolve()}","--no-first-run","--no-default-browser-check","--disable-search-engine-choice-screen","--window-size=980,700",f"http://127.0.0.1:{WEB}/"])
chrome=find(lambda t,c:t.startswith("Dictation page"),40);time.sleep(4)
def web():
    front(chrome);time.sleep(.3);win32api.keybd_event(0x77,0,0,0);win32api.keybd_event(0x77,0,2,0);time.sleep(.6);page["text"]="";return chrome,lambda:page["text"]
cases=json.load(open(SOUND/"cases.json"));good=bad=0;totals={}
def check(ok,name,seen=""):
    global good,bad
    if ok:good+=1
    else:bad+=1
    print(("PASS " if ok else "FAIL ")+name+(" · "+seen if seen else ""))
import platform;print("computer:",platform.processor(),os.cpu_count(),psutil.cpu_freq())
x=time.time();sum(i*i for i in range(6000000));print(f"speed: {time.time()-x:.2f} s for a fixed sum, {psutil.cpu_percent(1)} % busy")
for where,make in [x for x in (("Notepad",note),("Web text box",web)) if os.environ.get("ONLY","") in ("",x[0])]:
    for c in cases:
        try:
            v=3 if c["voice"]%2 else 16;h,read=make();mark=count();b0,e0=seen("began"),seen("ended");say(f"start-{v}",0);wait("began",b0,20);time.sleep(.5)
            if seen("began")==b0:check(False,f"{where}, {c['id']}: starts",log(20));hook("/reset",b" ");hook("/listen",b" ");continue
            m=count();t0=k.GetTickCount64();hook("/say?id=x",(SOUND/f"{c['id']}.raw").read_bytes());first=0;grew=[];last="";start=0
            while True:
                s=hook(f"/state?since={m}");now=read();t=k.GetTickCount64()
                begun=[e[1] for e in s["events"] if e[2]=="speech-start"];ended=[e[1] for e in s["events"] if e[2]=="speech-end"]
                if begun and not start:start=begun[0]
                if now!=last:
                    if now and not first:first=t-start
                    grew.append(t);last=now
                if ended:break
                time.sleep(.08)
            t1=time.time();say(f"stop-{v}",0);wait("ended",e0,60);print(f"   finished {time.time()-t1:.1f} s after the last word");got=settled(read).rstrip("\n");a=plain(c["want"]);e=dist(a,plain(got));x=dist(exact(c["want"]),exact(got));n=totals.setdefault(where,[0,0,0,0]);n[0]+=e;n[1]+=len(a);n[2]+=x;n[3]+=len(exact(c["want"]))
            gaps=[(b-a)/1000 for a,b in zip(grew,grew[1:])];r=[z[3] for z in hook(f"/state?since={mark}")["events"] if z[2]=="run"]
            print(f"DICTATED {where}, {c['id']}: {e} of {len(a)} words wrong, {x} with marks and capitals, first letters after {first/1000:.1f} s, longest wait {max(gaps or [0]):.1f} s, run as requests: {[q for q in r[1:]]}")
            print("   "+got.replace("\n","⏎"))
            for z in hook(f"/state?since={mark}")["events"]:
                if os.environ.get("LONG") and z[2] in ("read","live-final"):print("   "+z[2]+":",z[3])
                if z[2]=="lock":print("   kept what stands there:",z[3].replace("\n","⏎"))
            check(e<=len(a)*.1 and len(r)==1,f"{where}, {c['id']}");check(seen("ended")>e0,f"{where}, {c['id']}: stops")
        except Exception as ex:check(False,f"{where}, {c['id']}",repr(ex)[:300])
check(page["sent"]==0,"nothing was sent on the page",str(page["sent"]))
if os.environ.get("LONG"):
    for w,(e,n,x,m) in totals.items():print(f"TOTAL {w}: {e} of {n} words wrong ({100*e/n:.1f} %), {x} of {m} with marks and capitals ({100*x/m:.1f} %)")
    print(f"{good} passed, {bad} failed");kill("dreworbit.exe","chrome.exe","notepad.exe");sys.exit(1 if bad else 0)
h,read=note();b0=seen("began");mark=count();say("answer-3",0);wait("began",b0,20);time.sleep(2);one=read();say("seven-3",8);two=read();print("requests:",[z[3] for z in hook(f"/state?since={mark}")["events"] if z[2] in("run","careful","live-final")]);check(one in("I'm coming at six.","I am coming at six.") and two==one.replace("six","seven"),"answer him that I'm coming at six; no, I meant at seven",f"[{one}] [{two}] "+log())
h,read=note();b0,e0=seen("began"),seen("ended");say("down-3",0);wait("began",b0,20);say("text7",0);time.sleep(1.5);front(chrome);wait("ended",e0,20);time.sleep(1);had=read();check("The old house" in had and seen("ended")>e0,"stops when another window comes in front",log())
hook("/reset",b" ");hook("/listen",b" ");time.sleep(2)
h,read=note();b0,e0=seen("began"),seen("ended");say("start-3",0);wait("began",b0,20);say("stop-3",0);wait("ended",e0,20);say("note-3",4);check(find(lambda t,c:c=="MSPaintApp",8)!=0 and read()=="","after stop writing, a request works again",log(20))
for w,(e,n,x,m) in totals.items():print(f"TOTAL {w}: {e} of {n} words wrong ({100*e/n:.1f} %), {x} of {m} with marks and capitals ({100*x/m:.1f} %)")
ev=hook("/state?since=0")["events"];check(not any(e[2]=="crash" for e in ev),"no crash");print("steps:",log(60)[:3000])
print(f"{good} passed, {bad} failed");kill("dreworbit.exe","chrome.exe","notepad.exe","mspaint.exe");sys.exit(1 if bad else 0)
