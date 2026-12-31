# Three requests that must act at once, on a long page in Edge. The page tells how far it is scrolled and how big it is. Usage: page_words.py <program folder>
import sys;sys.stdout.reconfigure(encoding="utf-8",errors="replace")
import os,json,time,subprocess,urllib.request,pathlib,tempfile,threading,http.server,win32gui,win32con,win32api,win32process,psutil
APP=pathlib.Path(sys.argv[1]);PORT=8931;PAGE=8123;opened=[];state={}
class H(http.server.BaseHTTPRequestHandler):
    def do_GET(s):
        if s.path.startswith("/state?"):
            y,z=s.path[7:].split(",");state.update(y=float(y),zoom=float(z));body=""
        else:body="<title>Long page</title><h1>Long page</h1>"+"".join(f"<p>Line {n} about rain jackets.</p>" for n in range(400))+"<script>scrollTo(0,3000);setInterval(()=>fetch('/state?'+scrollY+','+devicePixelRatio),200)</script>"
        s.send_response(200);s.send_header("Content-Type","text/html");s.end_headers();s.wfile.write(body.encode())
    def log_message(s,*a):pass
threading.Thread(target=http.server.ThreadingHTTPServer(("127.0.0.1",PAGE),H).serve_forever,daemon=True).start()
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
folder=pathlib.Path(os.environ["LOCALAPPDATA"])/"Godview";folder.mkdir(exist_ok=True)
(folder/"preferences.json").write_text(json.dumps(dict(Read=False,FollowUp=True,Top=True,Auto=True,Version=9,Model="2B",Profile="Gaming",Web=True)))
exe=next(p for p in (r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",r"C:\Program Files\Microsoft\Edge\Application\msedge.exe") if os.path.exists(p))
subprocess.Popen([exe,"--no-first-run","--no-default-browser-check","--start-maximized","--force-renderer-accessibility","--user-data-dir="+tempfile.mkdtemp(),f"http://127.0.0.1:{PAGE}/"])
h=until(edge,40)[0]
app=subprocess.Popen([str(next(APP.glob("Godview.exe")))],env=dict(os.environ,GODVIEW_TRIAL_PORT=str(PORT)),cwd=str(APP))
assert until(lambda:hook("/state?since=0")["ready"],60),"the app did not start"
time.sleep(3);bad=0
def view():return hook("/state?since=999999999")["view"]
def titles():
    out=[]
    win32gui.EnumWindows(lambda x,_:out.append(win32gui.GetWindowText(x)) if win32gui.IsWindowVisible(x) else None,None);return out
for words,done in (("scroll down to the bigger picture",lambda o:state["y"]>o["y"]+20),("go up to the video",lambda o:state["y"]<o["y"]-20),("a little higher on the page",lambda o:state["y"]<o["y"]-20),("make the page bigger",lambda o:state["zoom"]>o["zoom"]+.05)):
    hook("/reset",b" ");win32api.keybd_event(win32con.VK_MENU,0,0,0);win32api.keybd_event(win32con.VK_MENU,0,2,0)
    try:win32gui.SetForegroundWindow(h)
    except Exception as e:print("  front:",e)
    time.sleep(1.5);old=dict(state);t=time.time();hook("/type",words.encode());did=until(lambda:done(old),20);took=time.time()-t;v=view()
    print(f'  "{words}" -> {"after %.1f s"%took if did else "nothing"}, before {old}, now {state}, answer {v["answer"][:150]!r}, asks {v["review"]}',flush=True)
    for ok,name in ((bool(did),words+": it is done"),("volume" not in v["answer"].lower() and (abs(state["zoom"]-old["zoom"])<.01 or "bigger" in words and "page" in words),words+": no volume, no zoom unless asked"),(not v["review"],words+": no question")):bad+=not ok;print(("PASS " if ok else "FAIL ")+name,flush=True)
app.kill();print(f"{bad} failed");sys.exit(bad>0)
