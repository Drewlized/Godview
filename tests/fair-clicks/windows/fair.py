# The honest click test. The requests were written before anybody looked at how Godview clicks. The page or the program itself says
# whether it happened, never Godview.   fair.py check|godview <requests.json> <part>/<parts> [Godview.exe] [seconds for one request]
#   check    does each request the way a person would, without Godview: is it possible, and does the proof see it?
#   godview  types each request into Godview's own box and then looks at the page.
import base64,ctypes,io,json,os,pathlib,re,subprocess,sys,time,urllib.request
if os.environ.get("GITHUB_ACTIONS")!="true":sys.exit("Only for a disposable GitHub runner.")
sys.stdout.reconfigure(encoding="utf-8",errors="replace",line_buffering=True)
import psutil,uiautomation as ui,websocket
from PIL import ImageGrab
ctypes.windll.shcore.SetProcessDpiAwareness(2);ui.SetGlobalSearchTimeout(1)
MODE,FILE,PART=sys.argv[1:4];GOD=sys.argv[4] if len(sys.argv)>4 else "";LIMIT=int(sys.argv[5]) if len(sys.argv)>5 else 75
ONLY=[x for x in os.environ.get("FAIR_ONLY","").split(",") if x];ENDS=time.time()+60*float(os.environ.get("FAIR_MINUTES","14"))
a,b=map(int,PART.split("/"));every=json.load(open(FILE,encoding="utf-8"));every=[i for i in every if not ONLY or i["id"] in ONLY]
mine=[i for n,i in enumerate(every) if n%b==a-1]
user=ctypes.windll.user32;tmp=pathlib.Path(os.environ["TEMP"])
def picture(name):
    m=io.BytesIO();ImageGrab.grab().convert("RGB").resize((1280,720)).save(m,"JPEG",quality=45);t=base64.b64encode(m.getvalue()).decode()
    print(f"PICTURE {name}");[print("P:"+t[i:i+4000]) for i in range(0,len(t),4000)];print("PICTURE-END")
# ---------- the browser, read through its own developer port
class Wall(Exception):pass
class Browser:
    def __init__(s,name):
        s.name=name;s.port=9333 if name=="chrome" else 9334
        at=[pathlib.Path(os.environ.get(v,"C:/x"))/p for v in("ProgramFiles","ProgramFiles(x86)") for p in({"chrome":["Google/Chrome/Application/chrome.exe"],"edge":["Microsoft/Edge/Application/msedge.exe"]}[name])]
        s.exe=next(str(p) for p in at if p.exists());s.start()
    def start(s):
        s.p=subprocess.Popen([s.exe,f"--remote-debugging-port={s.port}",f"--user-data-dir={tmp/('fair-'+s.name)}","--remote-allow-origins=*","--no-first-run","--no-default-browser-check","--start-maximized","about:blank"])
        for _ in range(60):
            try:s.tabs();break
            except OSError:time.sleep(.5)
        time.sleep(2)
    def tabs(s):return [t for t in json.load(urllib.request.urlopen(f"http://127.0.0.1:{s.port}/json",timeout=5)) if t["type"]=="page" and not t["url"].startswith(("devtools:","chrome-extension:","edge:","chrome:"))]
    def open(s,url):
        # A tab of its own for each request, the old ones go.
        old=s.tabs();q=urllib.request.Request(f"http://127.0.0.1:{s.port}/json/new?about:blank",method="PUT");t=json.load(urllib.request.urlopen(q,timeout=10));s.id=t["id"]
        for o in old:urllib.request.urlopen(f"http://127.0.0.1:{s.port}/json/close/{o['id']}",timeout=5).read()
        s.n=0;s.ws=websocket.create_connection(t["webSocketDebuggerUrl"],timeout=20,suppress_origin=True);s.send("Page.navigate",url=url);end=time.time()+25
        while time.time()<end:
            try:
                if s.js("location.href!='about:blank' && document.readyState")=="complete":break
            except Exception:pass
            time.sleep(.4)
        time.sleep(1.5)
        # A site that turns GitHub's computers away is no fault of anybody's click.
        w=s.js("document.title+' '+(document.body?document.body.innerText:'').slice(0,600)") or ""
        if re.search(r"too many requests|not a bot|unusual traffic|access denied|verify you are human|just a moment",w,re.I):raise Wall("the site turned this computer away")
    def send(s,method,**p):
        s.n+=1;s.ws.send(json.dumps({"id":s.n,"method":method,"params":p}))
        while True:
            r=json.loads(s.ws.recv())
            if r.get("id")==s.n:
                if "error" in r:raise RuntimeError(r["error"].get("message"))
                return r["result"]
    def raw(s,code,value):
        r=s.send("Runtime.evaluate",expression=code,awaitPromise=True,userGesture=True,returnByValue=value)
        if "exceptionDetails" in r:raise RuntimeError((r["exceptionDetails"].get("exception",{}).get("description") or "error")[:160])
        return r["result"]
    def js(s,code):return s.raw(code,True).get("value")
    def press_element(s,code):
        r=s.raw(code,False)
        if r.get("subtype")=="node":s.send("Runtime.callFunctionOn",objectId=r["objectId"],functionDeclaration="function(){this.scrollIntoView({block:'center'});this.click()}",userGesture=True)
        elif r.get("subtype")=="null":raise RuntimeError("nothing there: "+code[:90])
    def key(s,k):
        p={"Enter":dict(key="Enter",code="Enter",windowsVirtualKeyCode=13,text="\r")}.get(k) or dict(key=k,code="Key"+k.upper(),windowsVirtualKeyCode=ord(k.upper()),text=k)
        s.send("Input.dispatchKeyEvent",type="keyDown",**p);p.pop("text",None);s.send("Input.dispatchKeyEvent",type="keyUp",**p)
    def do(s,line):
        verb,_,x=line.partition(":")
        if verb=="css":s.press_element(f"document.querySelector({json.dumps(x)})")
        elif verb=="css-deep":s.press_element("(function f(r){let e=r.querySelector(%s);if(e)return e;for(const n of r.querySelectorAll('*'))if(n.shadowRoot&&(e=f(n.shadowRoot)))return e;return null})(document)"%json.dumps(x))
        elif verb=="text":s.press_element("[...document.querySelectorAll('a,button,input')].find(e=>(e.innerText||e.value||'').trim()==%s)||null"%json.dumps(x))
        elif verb=="js":s.press_element(x)
        elif verb=="press":s.key(x)
        elif verb=="wait":time.sleep(float(x))
        elif verb=="until":
            for _ in range(40):
                try:
                    if s.js(f"!!({x})"):return
                except RuntimeError:pass
                time.sleep(.5)
            raise RuntimeError("never came: "+x[:90])
        elif verb in("keys","type"):
            sel,text,*enter=x.split("|");q=json.dumps(sel)
            s.raw(f"(e=>{{e.focus();e.select&&e.select()}})([...document.querySelectorAll({q})].find(e=>e.offsetParent)||document.querySelector({q}))",False);time.sleep(.3);s.send("Input.insertText",text=text);time.sleep(.5)
            if s.js("(document.activeElement.value||document.activeElement.innerText||'').trim()")!=text:raise RuntimeError("the words are not in the box")
            if enter:s.key("Enter")
        else:raise RuntimeError("unknown "+verb)
    def prepare(s,i):
        s.open(i["page"])
        for l in re.split(r"(?<!\|)\|(?=(?:js|until|wait|type|css):)",i["prep"]) if i["prep"] else []:s.do(l)
    def proof(s,i):
        verb,_,x=i["proof"].partition(":")
        if verb=="url":return any(re.search(x,t["url"]) for t in s.tabs() if t["url"]!="about:blank")
        try:return bool(s.js(x))
        except RuntimeError as e:return False
        except Exception:
            s.again();return False
    def again(s):
        for t in s.tabs():
            if t["id"]==s.id:s.n=0;s.ws=websocket.create_connection(t["webSocketDebuggerUrl"],timeout=20,suppress_origin=True)
    def state(s):
        try:return sorted(t["url"][:110] for t in s.tabs())
        except Exception as e:return [type(e).__name__]
    def window(s):
        ids={p.pid for p in psutil.process_iter(["name"]) if p.info["name"]==pathlib.Path(s.exe).name}
        return next((w for w in ui.GetRootControl().GetChildren() if w.ProcessId in ids and w.ClassName.startswith("Chrome_WidgetWin") and w.Name),None)
    def front(s):s.send("Page.bringToFront");front(s.window())
def front(w):
    if not w:return
    for _ in range(5):
        user.keybd_event(0x87,0,0,0);user.keybd_event(0x87,0,2,0);user.SetForegroundWindow(ctypes.c_void_p(w.NativeWindowHandle));time.sleep(.3)
        if user.GetForegroundWindow()==w.NativeWindowHandle:break
    r=w.BoundingRectangle;user.SetCursorPos(r.xcenter(),r.bottom-60)
# ---------- ordinary programs, read through Windows' own list of controls
START={"notepad":"notepad.exe","calc":"calc.exe","mspaint":"mspaint.exe","charmap":"charmap.exe","7zFM":r"C:\Program Files\7-Zip\7zFM.exe"}
PROC={"calc":("win32calc.exe","calc.exe","CalculatorApp.exe")}
class Program:
    def __init__(s,name):s.app=name
    def procs(s):return [p for p in psutil.process_iter(["name"]) if p.info["name"].lower() in [x.lower() for x in PROC.get(s.app,(pathlib.Path(START[s.app]).name,))]]
    def wins(s):
        ids={p.pid for p in s.procs()};return [w for w in ui.GetRootControl().GetChildren() if w.ProcessId in ids]
    def all(s,depth=14):
        for w in s.wins():
            for c,d in ui.WalkControl(w,True,depth):yield c
    def named(s,name,kinds=()):
        for c in s.all():
            if re.fullmatch(name,c.Name or "",re.I) and (not kinds or c.ControlTypeName in kinds):return c
        raise RuntimeError("no control "+name)
    def tap(s,c):
        r=c.BoundingRectangle
        if r.width()<1:raise RuntimeError("no place on the screen: "+(c.Name or ""))
        ui.Click(r.xcenter(),r.ycenter(),waitTime=.4)
    def do(s,line):
        verb,_,x=line.partition(":")
        if verb in("keys","type"):s.focus();ui.SendKeys(x,interval=.03,waitTime=.4)
        elif verb=="menu":
            for n,p in enumerate(x.split(">")):s.tap(s.named(re.escape(p)+r"(\.\.\.)?(\s.*)?",("MenuItemControl",)));time.sleep(.4)
        elif verb=="button":s.tap(s.named(re.escape(x),("ButtonControl",)))
        elif verb=="spot":
            g=ImageGrab.grab().convert("RGB");want=tuple(map(int,x.split(",")));r=s.wins()[0].BoundingRectangle
            at=next(((h,v) for v in range(max(0,r.top),min(g.height,r.bottom),3) for h in range(max(0,r.left),min(g.width,r.right),3) if g.getpixel((h,v))==want),None)
            if not at:raise RuntimeError("no such spot")
            ui.Click(at[0]+3,at[1]+3,waitTime=.4)
        elif verb=="any":s.tap(s.named(x))
        elif verb=="wait":time.sleep(float(x))
        else:raise RuntimeError("unknown "+verb)
    def focus(s):
        w=s.wins();front(w[0] if w else None)
    def prepare(s,i):
        for p in s.procs():p.kill()
        time.sleep(.6);subprocess.Popen([START[s.app]]+i.get("args",[]));end=time.time()+15
        while not s.wins() and time.time()<end:time.sleep(.3)
        time.sleep(1.5);s.focus()
        for l in i["prep"].split(";") if i["prep"] else []:s.do(l)
    def toggled(s,c):
        for id,attr in((ui.PatternId.TogglePattern,"ToggleState"),(ui.PatternId.SelectionItemPattern,"IsSelected")):
            try:
                p=c.GetPattern(id)
                if p:return bool(getattr(p,attr))
            except Exception:pass
        try:return bool(c.GetLegacyIAccessiblePattern().State&0x12)
        except Exception:return False
    def value(s,c):
        for id in(ui.PatternId.ValuePattern,ui.PatternId.TextPattern):
            try:
                p=c.GetPattern(id)
                if p:return p.Value if id==ui.PatternId.ValuePattern else p.DocumentRange.GetText(-1)
            except Exception:pass
        return ""
    def edits(s):return [s.value(c) for c in s.all() if c.ControlTypeName in("EditControl","DocumentControl")]
    def proof(s,i):
        verb,_,x=i["proof"].partition(":")
        try:
            if verb=="window":return any(re.fullmatch(x,c.Name or "") for c in s.all(3) if c.ControlTypeName=="WindowControl")
            if verb=="line":return any("\n" in v or "\r" in v for v in s.edits())
            if verb=="edit":return any(re.search(x,v) for v in s.edits())
            if verb=="marked":
                for c in s.all():
                    if c.ControlTypeName in("EditControl","DocumentControl"):
                        q=c.GetPattern(ui.PatternId.TextPattern)
                        if q and any(x==g.GetText(-1).strip() for g in q.GetSelection()):return True
                return False
            if verb=="shows":return any((c.Name or "").strip()==x for c in s.all() if c.ControlTypeName=="TextControl")
            if verb=="has":return any(re.fullmatch(x,c.Name or "") for c in s.all())
            if verb=="on":return s.toggled(s.named(x))
            if verb=="pixels":
                name,rgb=x.rsplit("|",1);r=s.named(name).BoundingRectangle;g=ImageGrab.grab((r.left,r.top,r.right,r.bottom)).convert("RGB");want=tuple(map(int,rgb.split(",")));return sum(1 for p in g.getdata() if p==want)>60
            if verb=="address":return any(v.rstrip("\\").lower()==x.lower() for v in [s.value(c) for c in s.all() if c.ControlTypeName in("EditControl","ComboBoxControl")])
        except RuntimeError:return False
        raise RuntimeError("unknown proof "+verb)
    def state(s):return [w.Name for w in s.wins()]
    def front(s):s.focus()
    def tree(s):
        for c in s.all():
            if c.Name:print("    tree",c.ControlTypeName[:-7],repr(c.Name[:50]),repr(s.value(c)[:30]) if c.ControlTypeName in("EditControl","ComboBoxControl") else "","ON" if c.ControlTypeName in("ButtonControl","CheckBoxControl","TabItemControl","ListItemControl") and s.toggled(c) else "")
# ---------- Godview, used like a person who types
class Godview:
    def procs(s):return [p for p in psutil.process_iter(["name"]) if p.info["name"]=="Godview.exe"]
    def windows(s):
        ids={p.pid for p in s.procs()};return [w for w in ui.GetRootControl().GetChildren() if w.ProcessId in ids]
    def find(s,id):
        for w in s.windows():
            c=w.Control(AutomationId=id,searchDepth=30)
            if c.Exists(0,0) and c.BoundingRectangle.width()>0:return c
    def seen(s):
        out={}
        for n in("PillTitle","PillText","CardTitle","CardText","CardAction","Status","Question"):
            try:
                c=s.find(n)
                if c and not c.IsOffscreen:
                    p=c.GetPattern(ui.PatternId.ValuePattern);v=(p.Value if p else "") or c.Name
                    if v:out[n]=v[:160]
            except Exception:pass
        return out
    def call(s,what):subprocess.Popen([GOD,what],cwd=str(pathlib.Path(GOD).parent))
    def begin(s):
        subprocess.Popen([GOD],cwd=str(pathlib.Path(GOD).parent));time.sleep(12);print("start",s.seen());c=s.find("CardAction")
        if c:r=c.BoundingRectangle;ui.Click(r.xcenter(),r.ycenter(),waitTime=0)
        end=time.time()+150;last=None
        while time.time()<end:
            w=s.seen()
            if w!=last:print("  ",w);last=w;same=time.time()
            if time.time()-same>25 and not re.search(r"my (voice|AI)|checking|getting",str(w),re.I):break
            time.sleep(1)
        picture("start")
    def ask(s,text):
        s.call("--open");end=time.time()+8;c=None
        while time.time()<end:
            c=s.find("Input")
            if c and c.HasKeyboardFocus:break
            time.sleep(.2)
        if not c:raise RuntimeError("Godview's box didn't open")
        if not c.HasKeyboardFocus:c.SetFocus()
        c.GetValuePattern().SetValue(text);time.sleep(.2);user.keybd_event(13,0,0,0);user.keybd_event(13,0,2,0)
    def busy(s):
        t=0
        for p in psutil.process_iter(["name"]):
            if p.info["name"] in("Godview.exe","llama-server.exe"):
                try:t+=sum(p.cpu_times()[:2])
                except psutil.Error:pass
        return t
def outcome(i,where,god):
    before=where.state();god.ask(i["say"]);t=time.time();last=None;done=None;calm=time.time();cpu=god.busy();log=[]
    while time.time()-t<LIMIT:
        if where.proof(i):
            done=time.time()-t;time.sleep(2)
            if where.proof(i):break
            done=None;log.append("it was right for a moment only")
        w=god.seen();c=god.busy()
        if w!=last:log.append(f"{time.time()-t:.0f} s {w}");last=w;calm=time.time()
        if c-cpu>.8:calm=time.time()
        cpu=c
        if time.time()-calm>14:break
        time.sleep(1)
    took=time.time()-t;after=where.state();thinks=took>=LIMIT and not done
    kind="DONE" if done else "THINKING" if thinks and after==before else "OTHER" if after!=before else "NOTHING"
    print(f"RESULT {i['id']} {i['k']} {kind} {done or took:.0f}s | {i['say']} | {i.get('page',i.get('app'))} | {getattr(where,'name','program')}")
    for l in log[-7:]:print("     ",l)
    if not done:
        if after!=before:print("      went to",after)
        picture(i["id"])
    god.call("--hide");time.sleep(1.5)
    return kind
def main():
    user.keybd_event(0x5B,0,0,0);user.keybd_event(0x4D,0,0,0);user.keybd_event(0x4D,0,2,0);user.keybd_event(0x5B,0,2,0);time.sleep(1)
    print("screen",ui.GetScreenSize(),"requests",len(mine));god=None;score={};browsers={}
    if MODE=="godview":god=Godview();god.begin()
    for i in mine:
        if time.time()>ENDS-LIMIT*(MODE=="godview"):print(f"RESULT {i['id']} {i['k']} NOTIME 0s | {i['say']}");continue
        try:
            if "page" in i:
                name="chrome" if int(i["id"][1:])%2 else "edge"
                if name not in browsers:browsers[name]=Browser(name)
                where=browsers[name]
            else:where=Program(i["app"])
            for attempt in(1,2,3):
                try:where.prepare(i);break
                except Exception as e:
                    if attempt==3:raise
                    if isinstance(e,Wall):time.sleep(15);continue
                    if "page" in i:browsers[name]=where=where if where.p.poll() is None else Browser(name)
            time.sleep(.5)
            if where.proof(i):raise RuntimeError("the proof is already true before")
            if MODE=="check":
                where.do(i["how"]);end=time.time()+15;ok=False
                while not ok and time.time()<end:time.sleep(.5);ok=where.proof(i)
                kind="OK" if ok else "BAD";print(f"CHECK {i['id']} {kind} | {i['say']} | {where.state()}")
                if not ok:
                    if "page" not in i:where.tree()
                    picture(i["id"])
            else:where.front();time.sleep(.5);kind=outcome(i,where,god)
        except Exception as e:
            kind="BROKEN";print(f"{'CHECK' if MODE=='check' else 'RESULT'} {i['id']} BROKEN | {i['say']} | {type(e).__name__} {str(e)[:200]}")
            try:
                picture(i["id"])
                if "page" not in i:where.tree()
            except Exception:pass
        finally:
            if "page" not in i:
                for p in Program(i["app"]).procs():p.kill()
        score[kind]=score.get(kind,0)+1
    print("SCORE",MODE,PART,score)
try:main()
finally:
    for p in psutil.process_iter(["name"]):
        if p.info["name"] in("Godview.exe","chrome.exe","msedge.exe") and p.username().split("\\")[-1].lower()==os.environ.get("USERNAME","").lower():
            try:p.kill()
            except psutil.Error:pass
