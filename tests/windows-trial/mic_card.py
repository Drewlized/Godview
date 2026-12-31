# The card for a microphone that is set too low, in the real app on a disposable GitHub computer. Usage: mic_card.py <program folder> <made-up voice folder>
# The talk comes in through the test build's own microphone, so nobody is heard and nothing is played. The level that changes is Windows' own one,
# on a pretend sound card. Speech files must be installed.
import sys;sys.stdout.reconfigure(encoding="utf-8",errors="replace")
import os,json,time,subprocess,urllib.request,pathlib,numpy as np,sherpa_onnx,win32api,win32gui,win32process,uiautomation as ui
from comtypes import CLSCTX_ALL,CoInitialize
from pycaw.pycaw import AudioUtilities,IAudioEndpointVolume
APP=pathlib.Path(sys.argv[1]).resolve();V=pathlib.Path(sys.argv[2]);PORT=8931;OUT=pathlib.Path("out").resolve();OUT.mkdir(exist_ok=True);bad=0
def hook(p,d=None):return json.load(urllib.request.urlopen(urllib.request.Request(f"http://127.0.0.1:{PORT}{p}",data=d),timeout=8))
def check(ok,what):
    global bad;bad+=not ok;print(("PASS " if ok else "FAIL ")+what,flush=True)
def until(t,s):
    end=time.time()+s
    while time.time()<end:
        if r:=t():return r
        time.sleep(.3)
    return t()
CoInitialize();mic=AudioUtilities.GetMicrophone().Activate(IAudioEndpointVolume._iid_,CLSCTX_ALL,None).QueryInterface(IAudioEndpointVolume)
def level(v=None):
    if v is not None:mic.SetMasterVolumeLevelScalar(v/100,None);time.sleep(.3)
    return round(mic.GetMasterVolumeLevelScalar()*100)
v=sherpa_onnx.OfflineTts(sherpa_onnx.OfflineTtsConfig(model=sherpa_onnx.OfflineTtsModelConfig(vits=sherpa_onnx.OfflineTtsVitsModelConfig(model=str(next(V.glob("*.onnx"))),tokens=str(V/"tokens.txt"),data_dir=str(V/"espeak-ng-data")),num_threads=4)))
parts=[]
for i,t in enumerate(["The river was high that spring, and the ferry could only cross in the early morning.","My brother sold his bicycle and bought a small boat, which nobody in the family understood.","We walked along the old wall until the rain stopped, and then we sat down for lunch."]*3):
    x=np.asarray(v.generate(t,sid=79,speed=1).samples,np.float64);parts+=[x,np.zeros(v.sample_rate)]
x=np.concatenate(parts);x=np.interp(np.arange(int(len(x)*48000/v.sample_rate))*v.sample_rate/48000,np.arange(len(x)),x);x/=np.sqrt(np.mean(x[np.abs(x)>np.abs(x).max()*.05]**2))
def talk(steps):hook("/say?id=talk",(np.clip(x*steps,-32000,32000)).astype("<i2").tobytes())
folder=pathlib.Path(os.environ["LOCALAPPDATA"])/"Godview";folder.mkdir(exist_ok=True)
(folder/"preferences.json").write_text(json.dumps(dict(Read=False,FollowUp=True,Top=True,Auto=True,Version=9,Model="2B",Profile="Gaming",Web=False)))
WORDS="microphone is set too low"
class App:
    def __enter__(s):
        s.p=subprocess.Popen([str(APP/"Godview.exe")],env=dict(os.environ,GODVIEW_TRIAL_PORT=str(PORT)),cwd=str(APP))
        def ready():
            try:return hook("/state?since=0")["ready"]
            except Exception:return False
        assert until(ready,60),"the app did not start"
        time.sleep(3);hook("/noise?v=0.00001");hook("/listen",b" ");s.n=0
        print("  listening:",until(lambda:hook("/state?since=999999999")["view"]["live"],30),"mode",hook("/state?since=999999999")["view"]["mode"]);time.sleep(6);return s
    def __exit__(s,*a):
        try:s.p.kill();s.p.wait(15)
        except Exception:pass
        time.sleep(2)
    def said(s):
        # Everything the bar said since the last call.
        e=hook(f"/state?since={s.n}")["events"];s.n+=len(e);return [f"{k}: {t}" for _,_,k,t in e if k in("caption","card","run","crash","live-final")]
def shot(n):
    try:
        from PIL import ImageGrab
        ImageGrab.grab().save(OUT/(n+".png"))
    except Exception as e:print("  no picture",e)
def press(a,name):
    # A real click on the button, found by its name in GODVIEW's own windows.
    for w in ui.GetRootControl().GetChildren():
        if w.ProcessId!=a.p.pid:continue
        b=w.ButtonControl(searchDepth=14,Name=name)
        if b.Exists(1,.2):
            r=b.BoundingRectangle;win32api.SetCursorPos(((r.left+r.right)//2,(r.top+r.bottom)//2));time.sleep(.2)
            win32api.mouse_event(2,0,0,0,0);win32api.mouse_event(4,0,0,0,0);return True
    return False
def wait_words(a,seconds):
    got=[];end=time.time()+seconds
    while time.time()<end:
        got+=a.said()
        if any(WORDS in g for g in got):break
        time.sleep(.4)
    return got
print("microphone in Windows:",level(30),"percent")
print("== talk that is far too soft")
with App() as a:
    t=time.time();talk(7);got=wait_words(a,50);shot("1-card");print("  said:",got[-8:])
    check(any(WORDS in g for g in got),f"it says that the microphone is set too low, after {time.time()-t:.0f} s");check(level()==30,"nothing changed by itself")
    check(press(a,"Turn it up"),"the button Turn it up is there");until(lambda:level()==80,8);check(level()==80,f"the press sets Windows' level to 80, now {level()}");time.sleep(1);shot("2-up");print("  said:",a.said())
    hook("/type","put it back".encode());until(lambda:level()==30,10);check(level()==30,f"put it back gives 30 again, now {level()}");print("  said:",a.said())
    hook("/reset",b" ");time.sleep(1);hook("/listen",b" ");time.sleep(5);talk(7);got=wait_words(a,45);check(not any(WORDS in g for g in got),"it says it only once for one microphone");print("  said:",got[-5:])
print("== the same talk at a usual level")
with App() as a:
    talk(1600);got=wait_words(a,45);check(not any(WORDS in g for g in got),"nothing about the level");check(any(g.startswith("live-final") for g in got),"and the words arrive");print("  said:",got[-4:]);check(level()==30,"the level stays")
print("== a quiet room without talk")
with App() as a:
    got=wait_words(a,35);check(not any(WORDS in g for g in got),"nothing about the level");print("  said:",got[-4:])
print("== too soft although Windows' level is high")
level(95)
with App() as a:
    talk(7);got=wait_words(a,50);check(any(WORDS in g for g in got),"it says it");check(press(a,"Turn it up"),"the button is there");time.sleep(6);shot("3-page");print("  said:",a.said())
    names=[win32gui.GetWindowText(h) for h in range(0)];found=[w.Name for w in ui.GetRootControl().GetChildren()];check(any("Settings" in n for n in found),f"Windows' sound page opens: {found[:8]}");check(level()==95,"the level stays")
print(f"{bad} failed");sys.exit(bad>0)
