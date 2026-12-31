# An update from the version with the old name, and going back, with the real programs in the real folders.
# Usage: trial.py <old program> <new program> [<old test copy> <new test copy>]. Only for a disposable GitHub runner.
import hashlib,json,os,pathlib,shutil,subprocess,sys,time
if os.environ.get("GITHUB_ACTIONS")!="true":sys.exit("Only for a disposable GitHub runner.")
sys.stdout.reconfigure(encoding="utf-8",errors="replace",line_buffering=True)
import psutil,uiautomation as ui
bad=0
def check(ok,what):
    global bad;bad+=not ok;print(("ok    " if ok else "FAIL  ")+what)
def ps(text):
    r=subprocess.run(["powershell","-NoProfile","-Command",text],capture_output=True,text=True)
    if r.returncode:print(r.stderr[:600])
    return r.stdout.strip()
def place(name):return pathlib.Path(ps(f"[Environment]::GetFolderPath('{name}','Create')"))
local,desk,menu=place("LocalApplicationData"),place("DesktopDirectory"),place("Programs")
old,new,programs=local/"Drew Orbit",local/"Godview",local/"Programs"
was,now=programs/"Drew Orbit",programs/"Godview"
WAS,NOW=was/"DrewOrbit.exe",now/"Godview.exe"
def running():return sorted(p.info["name"] for p in psutil.process_iter(["name"]) if p.info["name"] in ("DrewOrbit.exe","Godview.exe"))
def start(exe,*args,wait=12):
    p=subprocess.Popen([str(exe),*args],cwd=exe.parent);time.sleep(wait);return p
def close(exe):
    """As the person does it: Quit. It saves the settings."""
    subprocess.run([str(exe),"--quit"],cwd=exe.parent,timeout=30)
    for _ in range(40):
        if not running():return
        time.sleep(.25)
    print("      had to be stopped:",running())
    for p in psutil.process_iter(["name"]):
        if p.info["name"] in ("DrewOrbit.exe","Godview.exe"):p.kill()
    time.sleep(1)
def shot(at):return {str(f.relative_to(at)):(f.stat().st_mtime_ns,hashlib.sha256(f.read_bytes()).hexdigest()) for f in at.rglob("*") if f.is_file()}
def changed(a,b):return sorted(k for k in a.keys()|b.keys() if a.get(k)!=b.get(k))
def saved(at,name):return json.loads((at/"preferences.json").read_text("utf-8")).get(name)
def put(at,name,value):
    f=at/"preferences.json";d=json.loads(f.read_text("utf-8"));d[name]=value;f.write_text(json.dumps(d),"utf-8")
def links():
    rows=ps("$s=New-Object -ComObject WScript.Shell;foreach($d in "+",".join(f"'{d}'" for d in (desk,menu))+"){Get-ChildItem -LiteralPath $d -Filter *.lnk | ForEach-Object {$l=$s.CreateShortcut($_.FullName);(Split-Path $d -Leaf)+'|'+$_.Name+'|'+$l.TargetPath+'|'+$l.Arguments}}")
    return sorted(tuple(r.split("|")) for r in rows.splitlines() if "odview" in r or "rbit" in r)
def link(at,target,args=""):ps(f"$l=(New-Object -ComObject WScript.Shell).CreateShortcut('{at}');$l.TargetPath='{target}';$l.Arguments='{args}';$l.Save()")
def titles():
    ids={p.pid for p in psutil.process_iter(["name"]) if p.info["name"] in ("DrewOrbit.exe","Godview.exe")}
    return [w.Name for w in ui.GetRootControl().GetChildren() if w.ProcessId in ids]
def big(file,size):file.parent.mkdir(parents=True,exist_ok=True);file.write_bytes(os.urandom(1<<20)*(size>>20))
def names(file):return subprocess.run(["fsutil","hardlink","list",str(file)],capture_output=True,text=True).stdout.split("\n")
try:
    print("== a PC with the old version")
    programs.mkdir(parents=True,exist_ok=True);shutil.copytree(sys.argv[1],was)
    start(WAS);check(running()==["DrewOrbit.exe"],"it runs");close(WAS)
    check((old/"preferences.json").exists(),"it keeps its settings in the old folder");print(sorted(p.name for p in old.iterdir()))
    put(old,"Read",False);big(old/"Models"/"engine"/"made-up-9B.gguf",200<<20);big(old/"Models"/"voice"/"made-up.onnx",20<<20)
    for name,text in (("Models/voice/tokens.txt","a 1"),("speaker-test.dat","voice"),("Backups/2026-12-01/preferences.json","{}"),("Updates/staging/package.zip","x")):
        f=old/name;f.parent.mkdir(parents=True,exist_ok=True);f.write_text(text)
    audio=local/"DrewOrbit"/"audio.json"
    if not audio.exists():audio.parent.mkdir(exist_ok=True);audio.write_text("{}")
    link(desk/"Drew Orbit.lnk",WAS);link(desk/"Talk to Orbit.lnk",WAS,"--talk");link(menu/"Talk to Orbit.lnk",WAS,"--talk");link(desk/"Orbit notes.lnk",r"C:\Windows\notepad.exe")
    before,sound,had=shot(old),audio.read_bytes(),links();free=shutil.disk_usage(local).free
    print("== the update: a new folder beside the old one");shutil.copytree(sys.argv[2],now);program=sum(f.stat().st_size for f in now.rglob("*") if f.is_file())
    began=time.time();start(NOW)
    check(running()==["Godview.exe"],"the new version runs");print("titles",titles());check(not any("rbit" in t for t in titles()),"no window has the old name")
    check((new/"About this folder.txt").exists() and saved(new,"Read")==False,"the settings are here")
    check((new/"speaker-test.dat").read_text()=="voice" and (new/"audio.json").exists(),"voice and sound settings too")
    check(len([n for n in names(new/"Models"/"engine"/"made-up-9B.gguf") if n.strip()])==2 and (new/"Models"/"voice"/"tokens.txt").exists(),"the large models are the same files under two names")
    used=free-shutil.disk_usage(local).free-program;print(f"      disk used by the move: {used>>20} MB");check(used<100<<20,"no second copy of 220 MB")
    got=links();print(got)
    check([x[1:] for x in got if x[2].lower()==str(NOW).lower()]==[("Godview.lnk",str(NOW),""),("Talk to Godview.lnk",str(NOW),"--talk"),("Talk to Godview.lnk",str(NOW),"--talk")] and len(got)==4,"three shortcuts have the new name, and another one stayed")
    p=start(WAS,wait=6);check(p.poll() is not None and running()==["Godview.exe"],"the old version doesn't start beside it")
    close(NOW);check(changed(before,shot(old))==[] and audio.read_bytes()==sound,"nothing in the old folders changed: "+str(changed(before,shot(old))[:5]))
    print("== going back");put(new,"Read",True)
    kept=new/"Old shortcuts"
    for x in (desk,menu):
        for f in x.glob("*Godview.lnk"):f.unlink()
        for f in (kept/x.name).glob("*.lnk"):shutil.move(str(f),x/f.name)
    check(links()==had,"the kept shortcuts can be put back")
    start(WAS);check(running()==["DrewOrbit.exe"],"the old version runs again")
    p=start(NOW,wait=6);check(p.poll() is not None and running()==["DrewOrbit.exe"],"the new version doesn't start beside it")
    close(WAS);check(saved(old,"Read")==False and (old/"Models"/"engine"/"made-up-9B.gguf").stat().st_size==200<<20,"with its own settings and models")
    print("== forward again");start(NOW);close(NOW);check(saved(new,"Read")==True,"the new version kept its own settings");check(len(links())==4 and sum(str(NOW).lower()==x[2].lower() for x in links())==3,"and the shortcuts are new again")
    print("== the new files put over the old ones, in the old folder")
    for f in (*desk.glob("*Godview.lnk"),*menu.glob("*Godview.lnk")):f.unlink()
    link(desk/"Drew Orbit.lnk",WAS);shutil.copytree(sys.argv[2],was,dirs_exist_ok=True);here=was/"Godview.exe"
    start(here);check(running()==["Godview.exe"],"it runs there too");print(links());check(any(x[1]=="Godview.lnk" and x[2].lower()==str(here).lower() for x in links()),"and the shortcut follows it");close(here)
    if len(sys.argv)>4:
        print("== the test copy: its own folder, settings and shortcut");copy=desk/"Made-up test copy";TEST,HERE=copy/"DrewOrbit.exe",copy/"Godview.exe"
        real=shot(new);shutil.copytree(sys.argv[3],copy);start(TEST);close(TEST);kept=copy/"LocalProfile"/"Drew Orbit";check((kept/"preferences.json").exists(),"the old test copy keeps its own settings");put(kept,"Read",False)
        link(desk/"Open Godview Test.lnk",TEST);shutil.copytree(sys.argv[4],copy,dirs_exist_ok=True);start(HERE);check(running()==["Godview.exe"],"the new test copy runs")
        x=[l for l in links() if l[1]=="Open Godview Test.lnk"];print(x);check(len(x)==1 and x[0][2].lower()==str(HERE).lower(),"\"Open Godview Test\" opens the new one")
        p=start(TEST,wait=6);check(p.poll() is not None and running()==["Godview.exe"],"the old one doesn't start beside it");close(HERE)
        check(saved(copy/"LocalProfile"/"Godview","Read")==False and changed(real,shot(new))==[],"its settings came along, and those of the installed one are untouched")
    print("== a new PC")
    for x in (old,new,local/"DrewOrbit"):shutil.rmtree(x)
    start(NOW);close(NOW);check((new/"preferences.json").exists() and not old.exists() and not (local/"DrewOrbit").exists(),"no folder has the old name")
except Exception:
    import traceback;traceback.print_exc();bad+=1
finally:
    for p in psutil.process_iter(["name"]):
        if p.info["name"] in ("DrewOrbit.exe","Godview.exe"):p.kill()
print("PASS" if not bad else f"{bad} FAILED");sys.exit(bad)
