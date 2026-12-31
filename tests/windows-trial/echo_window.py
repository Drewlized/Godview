# Opens the sound check of the real app on a disposable GitHub computer with a pretend sound card, plays made-up talk, and waits for its report.
# The pretend card gives its own output back as the microphone, so no person is heard. Usage: echo_window.py <program folder> <made-up voice folder>
import sys;sys.stdout.reconfigure(encoding="utf-8",errors="replace")
import os,time,subprocess,pathlib,winsound,wave,numpy as np,win32gui,win32con,win32api,win32process,sherpa_onnx
from PIL import ImageGrab
APP=pathlib.Path(sys.argv[1]).resolve();V=pathlib.Path(sys.argv[2]);OUT=pathlib.Path("out").resolve();OUT.mkdir(exist_ok=True);bad=0
exe=next(APP/n for n in("Godview.exe","DrewOrbit.exe") if (APP/n).exists())
def check(ok,what):
    global bad;bad+=not ok;print(("PASS " if ok else "FAIL ")+what,flush=True)
v=sherpa_onnx.OfflineTts(sherpa_onnx.OfflineTtsConfig(model=sherpa_onnx.OfflineTtsModelConfig(vits=sherpa_onnx.OfflineTtsVitsModelConfig(model=str(next(V.glob("*.onnx"))),tokens=str(V/"tokens.txt"),data_dir=str(V/"espeak-ng-data")),num_threads=4)))
talk=["The river was high that spring, and the ferry could only cross in the early morning.","My brother sold his bicycle and bought a small boat, which nobody in the family understood.","We walked along the shore until the lights of the village came on.","Later that week the baker opened his shop again, and the whole street smelled of fresh bread.","Nobody remembered who had planted the old tree in front of the school."]
parts=[np.asarray(v.generate(t,sid=i*7+3).samples,np.float32) for i,t in enumerate(talk*2)];rate=v.sample_rate
sound=np.concatenate([np.concatenate([p,np.zeros(rate//6,np.float32)]) for p in parts]);sound=sound/np.abs(sound).max()*.6
with wave.open("talk.wav","wb") as w:w.setnchannels(1);w.setsampwidth(2);w.setframerate(rate);w.writeframes((sound*32767).astype("<i2").tobytes())
print(f"talk {len(sound)/rate:.0f} s")
reports=[pathlib.Path(os.environ["LOCALAPPDATA"])/f/"echo-check.txt" for f in("Godview","Drew Orbit")]
def find():
    r=pathlib.Path(os.environ["LOCALAPPDATA"]).rglob("echo-check.txt");return list(r)
def window(pid):
    got=[]
    def f(h,_):
        if win32gui.IsWindowVisible(h) and win32process.GetWindowThreadProcessId(h)[1]==pid and win32gui.GetWindowText(h):got.append(h)
    win32gui.EnumWindows(f,None);return got[0] if got else 0
def until(t,s):
    end=time.time()+s
    while time.time()<end:
        if r:=t():return r
        time.sleep(.2)
def key(h,k):
    # A click on the title bar gives the window the keyboard, as a person would. Alt would open the window menu, and Escape then only closes that.
    l,t,r,_=win32gui.GetWindowRect(h);win32api.SetCursorPos(((l+r)//2,t+14))
    win32api.mouse_event(2,0,0,0,0);win32api.mouse_event(4,0,0,0,0)
    time.sleep(.3);win32api.keybd_event(k,0,0,0);time.sleep(.05);win32api.keybd_event(k,0,2,0)
def shot(n):
    try:ImageGrab.grab().save(OUT/(n+".png"))
    except Exception as e:print("  no picture",e)
def says(h):
    # What the window shows, so that the log can be read without the pictures.
    try:
        import uiautomation as ui
        c=ui.ControlFromHandle(h);return " / ".join(x.Name.replace("\n"," ") for x in c.GetChildren() if x.Name)[:400]
    except Exception as e:return "?"+type(e).__name__
def start():return subprocess.Popen([str(exe),"--echo-check"],cwd=str(APP))
print("== it opens, and Escape closes it")
a=start();h=until(lambda:window(a.pid),40);check(bool(h),"the window opens: "+(win32gui.GetWindowText(h) if h else "none"))
if h:
    time.sleep(12);shot("1-open");print("  says:",says(h));check(a.poll() is None,"it is still open after 12 seconds");key(h,win32con.VK_ESCAPE)
    if a.poll() is None:time.sleep(3)
    if a.poll() is None:print("  in front:",win32gui.GetWindowText(win32gui.GetForegroundWindow()),"| again");key(h,win32con.VK_ESCAPE)
    try:a.wait(20);check(a.returncode==0,f"Escape closes it, exit {a.returncode}")
    except subprocess.TimeoutExpired:check(False,"Escape closes it");a.kill()
check(not find(),"a check that was closed saves no report")
print("== a whole check with talk from this computer, no headphones")
winsound.PlaySound("talk.wav",winsound.SND_FILENAME|winsound.SND_ASYNC|winsound.SND_LOOP)
b=start();h=until(lambda:window(b.pid),40);t=time.time();check(bool(h),"the window opens")
for n in range(5):
    if b.poll() is None:time.sleep(18);shot(f"2-{n}-{time.time()-t:.0f}s");print(f"  {time.time()-t:.0f} s says:",says(h),flush=True)
# The question about headphones comes after about a minute. Space means none, and Space before it is ignored.
end=time.time()+90
while time.time()<end and not find() and b.poll() is None:key(h,win32con.VK_SPACE);time.sleep(4)
shot("3-end");print("  at the end says:",says(h));r=find();check(bool(r),"the report is saved")
if r:print("\n".join("  | "+l for l in r[0].read_text(encoding="utf-8-sig").splitlines()))
if b.poll() is None:
    key(h,win32con.VK_ESCAPE)
    try:b.wait(20)
    except subprocess.TimeoutExpired:b.kill()
check(b.returncode==0,f"it ends by itself after Escape, exit {b.returncode}");winsound.PlaySound(None,0)
print(f"{bad} failed");sys.exit(bad>0)
