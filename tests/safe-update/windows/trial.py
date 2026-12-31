# The real update step with the real programs in the real folders, also with updates that go wrong on purpose.
# trial.py <old program> <good update> <faulty update> <Models>. Only for a disposable GitHub runner.
import ctypes,hashlib,json,os,pathlib,shutil,subprocess,sys,threading,time
if os.environ.get("GITHUB_ACTIONS")!="true":sys.exit("Only for a disposable GitHub runner.")
sys.stdout.reconfigure(encoding="utf-8",errors="replace",line_buffering=True)
import numpy as np,psutil,sounddevice as sd,winreg
bad=0
def check(ok,what):
    global bad;bad+=not ok;print(("ok    " if ok else "FAIL  ")+what)
def ps(text):
    r=subprocess.run(["powershell","-NoProfile","-Command",text],capture_output=True,text=True)
    if r.returncode:print(r.stderr[:600])
    return r.stdout.strip()
def place(n):return pathlib.Path(ps(f"[Environment]::GetFolderPath('{n}','Create')"))
local,desk,menu,startup,roaming=(place(n) for n in ("LocalApplicationData","DesktopDirectory","Programs","Startup","ApplicationData"))
taskbar=roaming/r"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
programs=local/"Programs";was,now,work=programs/"Drew Orbit",programs/"Godview",programs/"Godview update"
WAS,NOW=was/"DrewOrbit.exe",now/"Godview.exe";old,new=local/"Drew Orbit",local/"Godview"
OLD,GOOD,FAULTY,MODELS=map(pathlib.Path,sys.argv[1:5]);NAMES=("DrewOrbit.exe","Godview.exe")
RUN=r"Software\Microsoft\Windows\CurrentVersion\Run";ONCE=RUN+"Once"
# A quiet room for the pretend microphone.
class Room:
    on=True;loud=.0012
    def __init__(s):
        r=np.random.default_rng(1);s.out=sd.OutputStream(samplerate=48000,channels=2,dtype="float32",callback=lambda o,n,t,x:o.__setitem__(slice(None),r.normal(0,s.loud,(n,2)) if s.on else 0));s.out.start()
room=Room()
def procs():return [p for p in psutil.process_iter(["name","exe"]) if p.info["name"] in NAMES]
def running():return sorted(p.info["name"] for p in procs())
def kill():
    for p in procs():
        try:p.kill();p.wait(5)
        except psutil.Error:pass
    time.sleep(.5)
def start(exe,wait=10):subprocess.Popen([str(exe)],cwd=exe.parent);time.sleep(wait)
def close(exe):
    subprocess.run([str(exe),"--quit"],cwd=exe.parent,timeout=30);end=time.time()+20
    while running() and time.time()<end:time.sleep(.25)
def values(key):
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER,key) as k:return {winreg.EnumValue(k,i)[0]:winreg.EnumValue(k,i)[1] for i in range(winreg.QueryInfoKey(k)[1])}
    except FileNotFoundError:return {}
def value(key,name,text):
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER,key) as k:winreg.SetValueEx(k,name,0,winreg.REG_SZ,text)
def ours(key):return {n:v for n,v in values(key).items() if "odview" in n+v or "rbit" in n+v}
PLACES=(desk,menu,startup,taskbar)
def links():
    rows=ps("$s=New-Object -ComObject WScript.Shell;foreach($d in "+",".join(f"'{d}'" for d in PLACES)+"){Get-ChildItem -LiteralPath $d -Filter *.lnk | ForEach-Object {$l=$s.CreateShortcut($_.FullName);(Split-Path $d -Leaf)+'|'+$_.Name+'|'+$l.TargetPath+'|'+$l.Arguments}}")
    return sorted(tuple(r.split("|")) for r in rows.splitlines() if "odview" in r or "rbit" in r)
def link(at,target,args=""):ps(f"$l=(New-Object -ComObject WScript.Shell).CreateShortcut('{at}');$l.TargetPath='{target}';$l.Arguments='{args}';$l.Save()")
hashes={}
def sha(f):
    st=f.stat();k=(st.st_ino,st.st_size,st.st_mtime_ns)
    if k not in hashes:hashes[k]=hashlib.sha256(f.read_bytes()).hexdigest()
    return hashes[k]
def shot(at,skip=()):return {str(f.relative_to(at)):sha(f) for f in at.rglob("*") if f.is_file() and f.relative_to(at).parts[0] not in skip} if at.exists() else None
def diff(a,b):a=a or {};b=b or {};return sorted(k for k in a.keys()|b.keys() if a.get(k)!=b.get(k))
def stage():
    try:return json.loads((work/"state.json").read_text("utf-8-sig"))["stage"]
    except FileNotFoundError:return None
def update(package,*args,script=None,**env):
    script=script or package/"Update.ps1";began=time.time()
    r=subprocess.run(["powershell.exe","-NoProfile","-ExecutionPolicy","Bypass","-File",str(script),*args],capture_output=True,text=True,errors="replace",env={**os.environ,**env},timeout=600)
    print("\n".join("      | "+l for l in (r.stdout+r.stderr).strip().splitlines()[:30]));print(f"      {time.time()-began:.0f} s, result {r.returncode}, stage {stage()}");return r.returncode
def again():
    """What Windows does after the next sign-in."""
    todo=ours(ONCE);print("      Windows would start:",len(todo));kill()
    for n,v in todo.items():
        r=subprocess.run(v,capture_output=True,text=True,errors="replace",timeout=600);print("\n".join("      | "+l for l in (r.stdout+r.stderr).strip().splitlines()[:30]))
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER,ONCE,0,winreg.KEY_ALL_ACCESS) as k:
            try:winreg.DeleteValue(k,n)
            except FileNotFoundError:pass
    return len(todo)
def fresh():
    """A PC with the version from before the new name, used for a while."""
    kill()
    for d in (was,now,work,old,new,local/"DrewOrbit"):shutil.rmtree(d,ignore_errors=True)
    for d in PLACES:
        d.mkdir(parents=True,exist_ok=True)
        for f in d.glob("*.lnk"):
            if "odview" in f.name or "rbit" in f.name:f.unlink()
    for key in (RUN,ONCE):
        for n in ours(key):
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER,key,0,winreg.KEY_ALL_ACCESS) as k:winreg.DeleteValue(k,n)
    programs.mkdir(parents=True,exist_ok=True);shutil.copytree(OLD,was);shutil.copytree(settings,old) if settings.exists() else None
    voice=old/"Models"/"voice"
    for f in MODELS.rglob("*"):
        if f.is_file():
            # Part of the models beside the program, as older installs have it.
            to=(was/"voice"/f.relative_to(MODELS/"voice")) if "stream" in f.parts else old/"Models"/f.relative_to(MODELS)
            to.parent.mkdir(parents=True,exist_ok=True);os.link(f,to)
    link(desk/"Drew Orbit.lnk",WAS);link(desk/"Talk to Orbit.lnk",WAS,"--talk");link(menu/"Talk to Orbit.lnk",WAS,"--talk");link(taskbar/"Drew Orbit.lnk",WAS);link(desk/"Orbit notes.lnk",r"C:\Windows\notepad.exe")
    link(startup/"Drew Orbit.lnk",WAS,"--tray");value(RUN,"Drew Orbit",f'"{WAS}" --tray')
def loudness(x):(local/"DrewOrbit").mkdir(exist_ok=True);(local/"DrewOrbit"/"audio.json").write_text(json.dumps({"Mic":"","Speakers":"","Gain":x}),"utf-8")
settings=pathlib.Path(os.environ["TEMP"])/"settings-kept"
MODELS=shutil.copytree(MODELS,local/"models-kept"/"Models",dirs_exist_ok=True) # The same drive as the app, for second names.
class Before:
    """Everything that must be the same again."""
    def __init__(s):s.program,s.old,s.new,s.sound,s.links,s.run=shot(was),shot(old),shot(new),shot(local/"DrewOrbit"),links(),ours(RUN)
    def same(s,ran=False):
        n=Before();d=[k for k in diff(s.old,n.old) if not(ran and "Models" not in k)] # The old version runs again and may write its own settings.
        check(not diff(s.program,n.program) and s.links==n.links and s.run==n.run,"program, shortcuts and start entry are the same as before "+str(diff(s.program,n.program)[:3]) );check(not d and not diff(s.new,n.new) and not(ran is False and diff(s.sound,n.sound)),"settings and models too "+str(d[:4])+str(diff(s.new,n.new)[:4]))
        if s.links!=n.links:print(s.links,n.links,sep="\n")
        if s.run!=n.run:print(s.run,n.run)
        check(not ours(ONCE),"nothing is left to do at the next Windows start")
def updated():
    check(running()==["Godview.exe"],"the new version runs: "+str(running()));got=links();print("     ",got)
    check(sorted(x[1:] for x in got if x[2].lower()==str(NOW).lower())==sorted([("Godview.lnk",str(NOW),""),("Talk to Godview.lnk",str(NOW),"--talk"),("Talk to Godview.lnk",str(NOW),"--talk"),("Drew Orbit.lnk",str(NOW),""),("Godview.lnk",str(NOW),"--tray")]) and len(got)==6,"desktop, Start menu, start folder and the pinned one open the new version, another one stayed")
    r=ours(RUN);print("     ",r);check(list(r)==["Godview"] and r["Godview"]==f'"{NOW}" --tray',"the entry that starts with Windows too");check(not ours(ONCE),"nothing is left to do at the next Windows start")
def failed(b,code,wanted,ran=False):check(code==1 and stage()==wanted,f"it says that it didn't work, {wanted}");b.same(ran)
only=set(filter(None,os.environ.get("ONLY","").split(",")))
def part(n,title):
    if only and n not in only:return False
    print(f"\n== {n}. {title}");kill();room.on=True;room.loud=.0012;return True
try:
    fresh();start(WAS,14);check(running()==["DrewOrbit.exe"],"the old version runs");close(WAS)
    p=json.loads((old/"preferences.json").read_text("utf-8"));p["Read"]=False;(old/"preferences.json").write_text(json.dumps(p),"utf-8")
    for n in ("shown-jobs.bin","routines.txt","memory-v2.bin","vocabulary.bin","speaker.dat"):
        if not (old/n).exists():(old/n).write_bytes(b"made up "+n.encode())
    (old/"Backups").mkdir(exist_ok=True);(old/"Backups"/"x.txt").write_text("x");print("     ",sorted(f.name for f in old.iterdir()))
    shutil.copytree(old,settings,ignore=shutil.ignore_patterns("Models"))
    old_exe=lambda:Before()
    if part("look","only looking"):
        fresh();b=Before();check(update(GOOD,"-Check")==0,"it would work");b.same()
    if part("good","a good update while the old version is open"):
        fresh();b=Before();start(WAS,10);check(update(GOOD)==0 and stage()=="done","it is done");updated()
        check(not diff(b.program,shot(was)),"the old program is still there")
        keep=next(work.glob("backup *"));check(not diff({k:v for k,v in b.program.items() if not k.startswith("voice")},shot(keep/"program")) and (keep/"settings"/"shown-jobs.bin").exists() and len(list((keep/"shortcuts").iterdir()))==5,"and in the backup, with settings and shortcuts")
        check(json.loads((new/"preferences.json").read_text("utf-8")).get("Read") is False and all((new/n).read_bytes()==(settings/n).read_bytes() for n in ("shown-jobs.bin","routines.txt")),"settings and taught jobs came along")
        check((new/"Models"/"voice"/"parakeet"/"encoder.int8.weights").exists() and (now/"voice"/"stream"/"encoder.int8.onnx").exists(),"models too, also those beside the program")
        check(os.stat(now/"voice"/"stream"/"encoder.int8.onnx").st_nlink>=3,"without a second copy on the disk")
        print("\n== again. the next update, Godview over Godview");(new/"shown-jobs.bin").write_bytes(b"newer job");m=shot(new/"Models")
        check(update(GOOD)==0 and stage()=="done","it is done");updated();check((new/"shown-jobs.bin").read_bytes()==b"newer job" and not diff(m,shot(new/"Models")),"settings, jobs and models stayed")
        print("\n== back. going back from that one because the person wants it");close(NOW);(new/"routines.txt").write_bytes(b"made after it")
        check(update(GOOD,"-GoBack",script=work/"Update.ps1")==0 and stage()=="returned","it went back");check((new/"routines.txt").read_bytes()==(settings/"routines.txt").read_bytes() and any(f.read_bytes()==b"made after it" for f in (work/"not kept").rglob("routines.txt")),"the settings are those from before, the newer ones are kept aside")
        updated() if running() else (start(NOW),updated())
        print("\n== locked. Godview over Godview while a file is held");kill();b=Before();hold=ctypes.WinDLL("kernel32",use_last_error=True).CreateFileW;hold.restype=ctypes.c_void_p
        h=hold(str(now/"catalog.tsv"),0x80000000,1,None,3,0,None);c=update(GOOD);ctypes.windll.kernel32.CloseHandle(ctypes.c_void_p(h));check(running()==[],"it was closed before, so it stays closed");failed(b,c,"returned")
        print("\n== crash over Godview");b=Before();c=update(FAULTY,GODVIEW_TEST_FAULT="crash");failed(b,c,"returned")
    if part("back","going back from the first update because the person wants it"):
        fresh();b=Before();start(WAS,8);update(GOOD);check(update(GOOD,"-GoBack",script=work/"Update.ps1")==0 and stage()=="returned","it went back");time.sleep(6);check(running()==["DrewOrbit.exe"],"the old version runs");close(WAS);b.same(True)
        check(update(GOOD)==0,"and forward again works");updated()
    for fault,title in (("crash","it crashes after its start"),("later","it closes a few seconds after it said that all is well"),("deaf","it doesn't understand speech"),("hang","its window hangs")):
        if part(fault,title):
            fresh();b=Before();start(WAS,8);c=update(FAULTY,GODVIEW_TEST_FAULT=fault);time.sleep(6);check(running()==["DrewOrbit.exe"],"the old version runs again");close(WAS);failed(b,c,"returned",True)
    if part("cannot","it can't start at all"):
        fresh();b=Before();broken=programs/"broken";shutil.copytree(FAULTY,broken);(broken/"package"/"Godview.dll").write_bytes(b"nothing")
        lines=[l if not l.endswith("  Godview.dll") else hashlib.sha256(b"nothing").hexdigest()+"  Godview.dll" for l in (broken/"files.sha256").read_text("utf-8").splitlines()];(broken/"files.sha256").write_text("\n".join(lines),"utf-8")
        failed(b,update(broken),"nothing");shutil.rmtree(broken)
    if part("damaged","one file of the update is damaged"):
        fresh();b=Before();broken=programs/"broken";shutil.copytree(GOOD,broken);f=broken/"package"/"catalog.tsv";x=bytearray(f.read_bytes());x[100]^=1;f.write_bytes(x);failed(b,update(broken),"nothing");shutil.rmtree(broken)
    if part("silent","the microphone is switched off"):
        fresh();b=Before();room.on=False;time.sleep(1);failed(b,update(GOOD),"nothing");room.on=True
        print("      also with Godview's own loudness all the way up");fresh();loudness(4);b=Before();room.on=False;time.sleep(1);failed(b,update(GOOD),"nothing");room.on=True
    if part("low","a quiet microphone, turned down in Godview too"):
        fresh();loudness(.25);room.loud=.000125;time.sleep(1);check(update(GOOD)==0 and stage()=="done","it is done");updated();check(json.loads((new/"audio.json").read_text("utf-8"))["Gain"]==.25,"and it stays turned down")
    if part("still","a microphone that removes all noise, and nobody talks after the update"):
        fresh();still=threading.Event()
        def watch():
            while not still.is_set():
                if stage() in ("switching","trial"):room.on=False;return
                time.sleep(.05)
        w=threading.Thread(target=watch);w.start();c=update(GOOD);still.set();w.join();log=(work/"update.log").read_text("utf-8-sig",errors="replace")
        check(not room.on and "It was quiet just now" in log,"it was silent after the update");check(c==0 and stage()=="done","the good update stays");updated()
    if part("files","a speech model is missing"):
        fresh();(was/"voice"/"stream"/"encoder.int8.onnx").unlink();b=Before();failed(b,update(GOOD),"nothing")
    if part("full","too little space"):
        fresh();b=Before();c=update(GOOD,GODVIEW_UPDATE_FREE="300000000");check(c==1 and stage() is None,"it doesn't begin");b.same()
    if part("busy","the old version doesn't answer"):
        fresh();b=Before();start(WAS,8);p=procs()[0];p.suspend();c=update(GOOD);p.resume();time.sleep(2);check(c==1 and stage()=="nothing","it doesn't close it by force");kill();b.same(True)
    for at in ("preparing","switching","trial"):
        if part("cut-"+at,"the power goes at: "+at):
            fresh();b=Before();update(GOOD,GODVIEW_UPDATE_CUT=at);check(stage()==at,"cut off there");check(again()==1,"Windows starts it once more")
            if at=="trial":updated();check(stage()=="done","the new version was good, so it stays")
            else:kill();check(stage()==("returned" if at=="switching" else "nothing"),"nothing half done is left");b.same()
    if part("cut-back","the power goes while it goes back"):
        fresh();b=Before();update(FAULTY,GODVIEW_TEST_FAULT="deaf",GODVIEW_UPDATE_CUT="back");check(stage()=="back","cut off there");check(again()==1,"Windows starts it once more");check(stage()=="returned","it went on going back");b.same()
except Exception:
    import traceback;traceback.print_exc();bad+=1
finally:kill()
print("PASS" if not bad else f"{bad} FAILED");os._exit(min(bad,99))
