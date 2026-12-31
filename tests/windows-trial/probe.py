import sys,os,time,subprocess,ctypes,psutil,win32gui,win32process
sys.stdout.reconfigure(encoding="utf-8");sys.path.insert(0,os.path.dirname(__file__))
import lowtoken as L
from PIL import ImageGrab
os.makedirs("out",exist_ok=True)
def tops():
    out=[]
    def f(h,_):
        if win32gui.IsWindowVisible(h) and win32gui.GetWindowText(h):
            pid=win32process.GetWindowThreadProcessId(h)[1]
            try:n=psutil.Process(pid).name()
            except Exception:n="?"
            out.append((h,win32gui.GetWindowText(h)[:50],win32gui.GetClassName(h),n,"ELEVATED" if L.elevated(pid) else L.elevated(pid)))
    win32gui.EnumWindows(f,None);return out
for t in tops():print("before",t)
for p in psutil.process_iter(["name"]):
    if p.info["name"].lower()=="explorer.exe":p.kill()
time.sleep(1)
for p in psutil.process_iter(["name"]):
    if p.info["name"].lower()=="explorer.exe":print("shell came back",p.pid,L.elevated(p.pid));p.kill()
print("low explorer",L.start("explorer.exe"));time.sleep(6)
for p in psutil.process_iter(["name"]):
    if p.info["name"].lower() in("explorer.exe","sihost.exe","runtimebroker.exe","startmenuexperiencehost.exe"):print(p.info["name"],p.pid,"elevated",L.elevated(p.pid))
for t in tops():print("after",t)
C=r"C:\Program Files\Google\Chrome\Application\chrome.exe"
for name,cmd in (("notepad","notepad.exe"),("paint","mspaint.exe"),("calc","cmd /c start calc.exe"),("explorer","explorer.exe C:\\Windows"),("settings","cmd /c start ms-settings:display"),("bluetooth","cmd /c start ms-settings:bluetooth"),("edge","cmd /c start msedge --no-first-run about:blank"),("chrome",f'"{C}" --no-first-run --no-default-browser-check about:blank')):
    b={t[0] for t in tops()}
    try:L.start(cmd)
    except Exception as e:print(name,"FAILED",e);continue
    time.sleep(5);new=[t for t in tops() if t[0] not in b]
    fg=win32gui.GetForegroundWindow();print("opened",name,new,"| front:",win32gui.GetWindowText(fg));ImageGrab.grab().save(f"out/{name}.png")
for p in psutil.process_iter(["name"]):
    if p.info["name"].lower() in("systemsettings.exe","applicationframehost.exe"):print(p.info["name"],"elevated",L.elevated(p.pid))
class DM(ctypes.Structure):_fields_=[("n",ctypes.c_wchar*32),("a",ctypes.c_ushort*4),("fields",ctypes.c_uint),("b",ctypes.c_byte*16),("c",ctypes.c_short*5),("form",ctypes.c_wchar*32),("lp",ctypes.c_ushort),("bpp",ctypes.c_uint),("w",ctypes.c_uint),("h",ctypes.c_uint),("rest",ctypes.c_uint*10)]
d=DM();d.a[2]=ctypes.sizeof(d);i=0;modes=set()
while ctypes.windll.user32.EnumDisplaySettingsW(None,i,ctypes.byref(d)):modes.add((d.w,d.h));i+=1
print("modes",sorted(modes));ctypes.windll.user32.EnumDisplaySettingsW(None,-1,ctypes.byref(d));d.w,d.h=1920,1080;d.fields=0x180000
print("set 1920x1080 ->",ctypes.windll.user32.ChangeDisplaySettingsW(ctypes.byref(d),0));ImageGrab.grab().save("out/big.png");print(ImageGrab.grab().size)
