# Lists what a hosted runner offers: session, displays, apps, sound devices. No personal data exists there.
import ctypes, os, subprocess, time, winreg, shutil, platform
import win32gui, win32process, psutil
os.makedirs("out",exist_ok=True)
u=ctypes.windll.user32
print("platform",platform.platform(),"cpu",os.cpu_count(),"ram",round(psutil.virtual_memory().total/2**30,1))
sid=ctypes.c_uint();ctypes.windll.kernel32.ProcessIdToSessionId(os.getpid(),ctypes.byref(sid))
print("session",sid.value,"metrics",u.GetSystemMetrics(0),u.GetSystemMetrics(1),"monitors",u.GetSystemMetrics(80))
print("waveOut",ctypes.windll.winmm.waveOutGetNumDevs(),"waveIn",ctypes.windll.winmm.waveInGetNumDevs())
print("explorer",[p.pid for p in psutil.process_iter(["name"]) if p.info["name"].lower()=="explorer.exe"])
def tops():
    out=[]
    def f(h,_):
        if win32gui.IsWindowVisible(h) and win32gui.GetWindowText(h):
            pid=win32process.GetWindowThreadProcessId(h)[1]
            try:n=psutil.Process(pid).name()
            except Exception:n="?"
            out.append((h,win32gui.GetWindowText(h)[:70],win32gui.GetClassName(h),n,win32gui.GetWindowRect(h)))
    win32gui.EnumWindows(f,None);return out
for t in tops():print("before",t)
def shot(n):
    try:
        from PIL import ImageGrab;ImageGrab.grab(all_screens=True).save(f"out/{n}.png")
    except Exception as e:print("shot",n,repr(e))
shot("0-start")
for n in ("notepad.exe","mspaint.exe","calc.exe","write.exe","wt.exe","code.cmd","chrome.exe","msedge.exe","firefox.exe","winword.exe","cmd.exe"):print("which",n,shutil.which(n))
for p in (r"C:\Program Files\Google\Chrome\Application\chrome.exe",r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",r"C:\Program Files\Mozilla Firefox\firefox.exe"):print(os.path.exists(p),p)
for name,cmd in (("notepad",["notepad.exe"]),("paint",["cmd","/c","start","mspaint.exe"]),("calc",["cmd","/c","start","calc.exe"]),("explorer",["explorer.exe","C:\\Windows"]),("settings",["cmd","/c","start","ms-settings:display"]),("edge",["cmd","/c","start","msedge","--no-first-run","about:blank"]),("chrome",[r"C:\Program Files\Google\Chrome\Application\chrome.exe","--no-first-run","--no-default-browser-check","about:blank"])):
    b={t[0] for t in tops()}
    try:subprocess.Popen(cmd)
    except Exception as e:print(name,"FAILED",e);continue
    time.sleep(7)
    new=[t for t in tops() if t[0] not in b]
    print("opened",name,new,"foreground",win32gui.GetWindowText(win32gui.GetForegroundWindow()));shot(name)
r=subprocess.run(["powershell","-NoProfile","-Command","Get-StartApps | Select -Expand Name; (Get-CimInstance Win32_VideoController).Name; Get-Service Audiosrv,AudioEndpointBuilder | ft Name,Status"],capture_output=True,text=True)
print(r.stdout[-5000:])
