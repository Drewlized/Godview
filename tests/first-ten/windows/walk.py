# The first ten minutes of a new person with Godview, with a picture of each step. Only for a disposable GitHub runner.
# walk.py <the zip a person would download> <folder with spoken wav files>. The pictures go into the log as text; pictures.py takes them out.
import base64,ctypes,io,os,pathlib,subprocess,sys,threading,time,wave,zipfile
if os.environ.get("GITHUB_ACTIONS")!="true":sys.exit("Only for a disposable GitHub runner.")
sys.stdout.reconfigure(encoding="utf-8",errors="replace",line_buffering=True)
import numpy as np,psutil,sounddevice as sd,uiautomation as ui
from PIL import ImageGrab
ctypes.windll.shcore.SetProcessDpiAwareness(2)
ZIP,VOICE=map(pathlib.Path,sys.argv[1:3]);home=pathlib.Path(os.environ["USERPROFILE"]);downloads=home/"Downloads";downloads.mkdir(exist_ok=True)
began=time.time();count=0
def clock():return f"{int(time.time()-began)//60}:{int(time.time()-began)%60:02d}"
def picture(name):
    global count;count+=1
    m=io.BytesIO();ImageGrab.grab().convert("RGB").save(m,"JPEG",quality=62);t=base64.b64encode(m.getvalue()).decode()
    print(f"PICTURE {count:02d}-{name}");[print("P:"+t[i:i+4000]) for i in range(0,len(t),4000)];print("PICTURE-END")
def procs():return [p for p in psutil.process_iter(["name"]) if p.info["name"]=="Godview.exe"]
def windows():
    ids={p.pid for p in procs()};return [w for w in ui.GetRootControl().GetChildren() if w.ProcessId in ids]
def find(id,seconds=.1):
    end=time.time()+seconds
    while True:
        for w in windows():
            c=w.Control(AutomationId=id,searchDepth=30)
            if c.Exists(0,0) and c.BoundingRectangle.width()>0:return c
        if time.time()>=end:return None
        time.sleep(.2)
def words(id):
    c=find(id)
    try:
        if not c or c.IsOffscreen:return ""
        p=c.GetPattern(ui.PatternId.ValuePattern);return (p.Value if p else "") or c.Name
    except Exception:return ""
def seen():return {k:v for k,v in ((n,words(n)) for n in ("PillTitle","PillText","CardText","CardAction","Headline","Hint","Status","Question","Answer")) if v}
def answer_windows():
    """The words of an answer stand in windows that no picture can show, so that Godview never reads its own answer. Their places can be listed."""
    u=ctypes.windll.user32;got=[];ids={p.pid for p in procs()}
    def one(h,_):
        pid=ctypes.c_ulong();u.GetWindowThreadProcessId(ctypes.c_void_p(h),ctypes.byref(pid));mode=ctypes.c_ulong();r=(ctypes.c_long*4)()
        if pid.value in ids and u.IsWindowVisible(ctypes.c_void_p(h)):
            u.GetWindowDisplayAffinity(ctypes.c_void_p(h),ctypes.byref(mode));u.GetWindowRect(ctypes.c_void_p(h),r)
            if mode.value and r[2]-r[0]>60 and r[3]-r[1]<900:got.append(tuple(r))
        return 1
    u.EnumWindows(ctypes.WINFUNCTYPE(ctypes.c_int,ctypes.c_void_p,ctypes.c_void_p)(one),0);print("  words on the screen at",got)
def step(name,what):
    print(f"\n== {clock()} {what}");s=seen();print("  sees:",s);picture(name);return s
def click(c):
    r=c.BoundingRectangle;ui.Click(r.xcenter(),r.ycenter(),waitTime=0)
def load(name):
    with wave.open(str(VOICE/(name+".wav"))) as w:x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float32)/32768;r=w.getframerate()
    n=int(len(x)*48000/r);x=np.interp(np.arange(n)*r/48000,np.arange(len(x)),x);return (x/np.abs(x).max()*.35).astype(np.float32)
now=[np.zeros(0,np.float32)];noise=np.random.default_rng(1)
def fill(out,n,t,status):
    y=noise.normal(0,.0015,n).astype(np.float32);part=now[0][:n];now[0]=now[0][n:];y[:len(part)]+=part;out[:]=np.clip(y,-1,1)[:,None]
room=sd.OutputStream(samplerate=48000,channels=2,dtype="float32",callback=fill);room.start()
def front():
    w=ui.GetForegroundControl();return f"{w.Name[:60]!r}" if w else "nothing"
def request(name,text,wait=25,window=""):
    """Says it, then watches until nothing on Godview changes anymore."""
    t=time.time();before=seen();look=time.time()-t;x=load(name);print(f"\n== {clock()} says: {text} (one look takes {look:.1f} s)");now[0]=x;time.sleep(len(x)/48000);said=time.time();first=None;opened=None;last=before;still=time.time();states=[]
    while time.time()-said<wait and (time.time()-still<6 or first is None):
        if window and opened is None and ui.WindowControl(searchDepth=1,SubName=window).Exists(0,0):opened=time.time()-said;print(f"  {window} is open after {opened:.1f} s")
        s=seen()
        if s!=last:
            if first is None:first=time.time()-said
            if s.get("PillTitle")=="Speaking" and not any("Speaking" in x for x in states):picture("answers-"+name);time.sleep(1.5);answer_windows()
            states.append(f"{time.time()-said:.1f} s {s}");last=s;still=time.time()
        time.sleep(.25)
    print("  first change after",f"{first:.1f} s" if first else "never");[print("   ",s) for s in states[:14]];print("  in front:",front());picture("says-"+name);return last
def trouble():
    for w in windows():print("  window",repr(w.Name),w.BoundingRectangle)
try:
    ctypes.windll.user32.keybd_event(0x5B,0,0,0);ctypes.windll.user32.keybd_event(0x4D,0,0,0);ctypes.windll.user32.keybd_event(0x4D,0,2,0);ctypes.windll.user32.keybd_event(0x5B,0,2,0);time.sleep(2)
    print("screen",ui.GetScreenSize());size=ZIP.stat().st_size/1e6;to=downloads/"Godview"
    print(f"== {clock()} the download: {size:.0f} MB")
    t=time.time()
    with zipfile.ZipFile(ZIP) as z:z.extractall(to)
    files=[f for f in to.rglob("*") if f.is_file()];top=[f for f in to.iterdir()];exes=[f.name for f in to.glob("*.exe")]
    print(f"  unpacked: {len(files)} files, {len(top)} in the first folder, {sum(f.stat().st_size for f in files)/1e6:.0f} MB, {time.time()-t:.0f} s. Programs in it: {exes}")
    subprocess.Popen(["explorer.exe",str(to)]);time.sleep(6);step("the-folder","opens the folder")
    exe=to/"Godview.exe"
    with open(str(exe)+":Zone.Identifier","w") as z:z.write("[ZoneTransfer]\r\nZoneId=3\r\n")
    began=time.time();print("\n(the clock starts again here, at the double click)");threading.Thread(target=lambda:os.startfile(str(exe)),daemon=True).start()
    for i in range(10):
        time.sleep(1)
        if procs():break
    if not procs():
        step("windows-asks","nothing started: Windows asks about it");print("  windows:",[w.Name for w in ui.GetRootControl().GetChildren()][:12]);os.remove(str(exe)+":Zone.Identifier");subprocess.run(["taskkill","/IM","smartscreen.exe","/F"],capture_output=True);subprocess.Popen([str(exe)],cwd=to);time.sleep(1)
    time.sleep(1);step("start-1","first second");time.sleep(3);step("start-2","a little later");time.sleep(8);s=step("start-3","it is quiet now");trouble()
    print("\n== what a person tries before reading anything");box=find("Input",1)
    print("  a place to type is there:",bool(box))
    c=find("CardAction",5);t=time.time()
    if c:click(c)
    time.sleep(4);step("getting-ready","after the click on the card's button")
    while time.time()-t<400 and "my voice" in words("PillTitle"):time.sleep(1)
    print(f"  the voice files took {time.time()-t:.0f} s");time.sleep(1);step("voice-ready","the voice is ready")
    c=find("PillMic",5)
    if c:click(c)
    time.sleep(4);step("listening","after the click on the microphone")
    request("can","What can you do?");request("capital","What is the capital of France?",40)
    request("notepad","Open Notepad.");request("type","Type hello, this is my first note.");request("weather","What's the weather like today?",40)
    time.sleep(20);step("pause","twenty seconds later, nobody talks")
    while time.time()-began<540 and "my AI" in words("PillTitle"):time.sleep(2)
    step("ai-ready","the AI is there, or time is up")
    def later(name,limit,what):
        t=time.time()
        while time.time()-t<limit and "Speaking" not in words("PillTitle"):time.sleep(1)
        print(f"  {what} came after {time.time()-t:.0f} s" if "Speaking" in words("PillTitle") else f"  {what} didn't come in {limit} s");time.sleep(1);answer_windows();step(name,what);time.sleep(12)
    request("capital","What is the capital of France?",8);request("paint","Open Paint.",25,"Paint");picture("still-thinking");later("late-capital",150,"the capital")
    request("screen","What's on my screen?",12);request("close","Close it.",25);print("  Paint is gone:",not ui.WindowControl(searchDepth=1,SubName="Paint").Exists(0,0));picture("still-looking");later("late-screen",420,"the answer about the screen")
    request("screen","What's on my screen?",12);request("stop","Stop.",15);step("stopped","after stop")
    print("\n== wants it out of the way");c=find("PillMic",2)
    if c:click(c)
    time.sleep(3);step("mic-off","the microphone is off");time.sleep(5)
    ui.SendKeys("{Esc}");time.sleep(3);step("escape","after Esc");trouble()
    print("  still runs:",len(procs()));desk=home/"Desktop";print("  on the desktop:",[f.name for f in desk.glob("*")] if desk.exists() else "-")
    subprocess.Popen([str(exe)],cwd=to);time.sleep(6);step("again","starts it a second time")
finally:
    for p in procs():
        try:p.kill()
        except psutil.Error:pass
local=pathlib.Path(subprocess.run(["powershell","-NoProfile","-Command","[Environment]::GetFolderPath('LocalApplicationData')"],capture_output=True,text=True).stdout.strip());log=next(iter([*local.glob("*/voice-steps.log"),*downloads.rglob("voice-steps.log")]),None)
print("\n== the steps");print(log.read_text("utf-8",errors="replace")[-9000:] if log else "no log")
print("DONE",count,"pictures")
