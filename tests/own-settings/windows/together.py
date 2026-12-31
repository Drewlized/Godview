# The first start, the settings panel and spoken settings in one run: real downloads, a pretend microphone and real clicks.
# Usage: together.py <app folder built with GodviewLocal=true> <folder with the spoken wav files>. Only for a disposable GitHub runner.
import json,pathlib,subprocess,sys,threading,time,wave
import numpy as np,psutil,sounddevice as sd,uiautomation as ui
import level,app as gv
from app import check,near,windows,find,words,dump,prefs,saved,stop,launch,say
VOICE=pathlib.Path(sys.argv[2]);RATE=48000
def sound(name):
    with wave.open(str(VOICE/(name+".wav"))) as w:
        x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float32)/32768;r=w.getframerate()
    n=int(len(x)*RATE/r);return np.interp(np.arange(n)*r/RATE,np.arange(len(x)),x)
# A quiet room all the time, and the voice on top of it, as a real microphone has it.
class Room:
    def __init__(s):
        s.now=np.zeros(0,np.float32);s.lock=threading.Lock();s.random=np.random.default_rng(1)
        s.out=sd.OutputStream(samplerate=RATE,channels=2,dtype="float32",callback=s.fill);s.out.start()
    def fill(s,out,n,t,status):
        with s.lock:x=s.now[:n];s.now=s.now[n:]
        y=s.random.normal(0,.0012,n).astype(np.float32);y[:len(x)]+=x;out[:]=np.clip(y,-1,1)[:,None]
    def play(s,x):
        with s.lock:s.now=np.concatenate([s.now,x.astype(np.float32)])
        while len(s.now):time.sleep(.1)
def story():return [words(n) for n in ("Question","Answer","PillText","CardText")]
def every():return json.loads(prefs.read_text("utf-8"))
def steps():
    """Only names of steps, never words."""
    f=prefs.parent/"voice-steps.log";print(f.read_text("utf-8","replace")[-6000:] if f.exists() else "no steps")
def bar():return words("PillTitle")
def speak(name,wait=6,loud=.35):
    x=sound(name);room.play(x/np.abs(x).max()*loud);time.sleep(wait)
    print(f"spoken {name}: bar {bar()!r} | {words('PillText')!r} | {words('CardText')!r} | level {level.read():.1f}%")
def named(name,kind=None,seconds=6,part=False):
    end=time.time()+seconds
    while time.time()<end:
        for w in windows():
            for c,_ in ui.WalkControl(w,maxDepth=14):
                if (name in c.Name if part else c.Name==name) and (kind is None or c.ControlTypeName==kind) and c.BoundingRectangle.width()>0:return c
        time.sleep(.2)
def click(c,what,wait=1.2):
    if not c:check(False,"can click "+what);return False
    r=c.BoundingRectangle;ui.Click(r.xcenter(),r.ycenter(),waitTime=0);time.sleep(wait);return True
def panel():return next((w for w in windows() if w.Name=="Godview settings"),None)
def until(test,seconds,step=1):
    end=time.time()+seconds
    while time.time()<end:
        if test():return True
        time.sleep(step)
    return bool(test())
def alive(when):
    if not psutil.pid_exists(gv.pid):
        check(False,"the app is still running "+when);print((time.sleep(6),subprocess.run(["powershell","-NoProfile","-Command","Get-WinEvent -FilterHashtable @{LogName='Application';Level=2} -MaxEvents 4 | ForEach-Object {$_.ProviderName;$_.Message}"],capture_output=True,text=True))[1].stdout[:5000]);return False
    return True
first=level.read();room=Room();models=gv.app/"LocalProfile"/"Godview"/"Models"
def files():return sorted((p.name,p.stat().st_size) for p in models.rglob("*") if p.is_file() and p.stat().st_size>20_000_000)
def ask():
    """A person closes the big menu again before talking to the bar."""
    c=find("Compact",1)
    if c and c.BoundingRectangle.width()>0:click(c,"small bar",1.5)
try:
    print("== a new PC");launch(15)
    check("speech files" in words("CardText") and "AI" in words("CardText"),"it says what is missing: "+words("CardText"))
    began=time.time();click(find("CardAction"),"Get them",3)
    check("Setting up" in bar(),"one click starts it: "+bar())
    seen=[]
    while time.time()-began<900:
        b=bar()
        if b and (not seen or seen[-1]!=b) and (not seen or b.split(":")[0]!=seen[-1].split(":")[0]):seen.append(b);print(f"  {time.time()-began:.0f} s: {b} | {words('PillText')}")
        if "Setting up" not in b and any(n=="model-4B.gguf" for n,_ in files()) and not list(models.rglob("*.partial")) and time.time()-began>20:break
        time.sleep(1)
    have=files();print(have)
    check(any(n=="model-4B.gguf" for n,_ in have) and any("encoder" in n for n,_ in have),"speech files and the everyday AI are here")
    check(not any("27B" in n for n,_ in have) and not list(models.rglob("*.partial")),"nothing very large, and nothing half done")
    time.sleep(8);print("bar",bar(),"|",words("PillText"),"|",words("CardText"))

    print("== talking");say("stop reading things out loud");check(saved("Read")==False,"reading aloud is off");ask()
    click(find("PillMic"),"the microphone",10);print("bar",bar(),"|",words("PillText"))
    if "unavailable" in words("Answer") or "waveIn" in words("CardText") or "microphone" in words("CardText"):print("in Windows:",subprocess.run(["reg","query",r"HKCU\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone","/s"],capture_output=True,text=True).stdout[:1500])
    speak("quieter");check(saved("VoiceLoudness")==80,"spoken: talk quieter")
    speak("back");check(saved("VoiceLoudness")==100,"spoken: put it back")

    print("== the panel, while it listens");speak("settings");heard=story()
    if not panel():print("heard:",heard,"| windows:",[w.Name for w in ui.GetRootControl().GetChildren()][:8]);subprocess.run(["taskkill","/IM","SystemSettings.exe","/F"],capture_output=True);time.sleep(2);speak("settings",9)
    check(bool(panel()),"spoken: open your settings")
    was=saved("Design");speak("orb");check(saved("Design")!=was,f"spoken while the panel is open: show me the next orb, {was} to {saved('Design')}");orb=saved("Design")
    if not panel():print("      the panel closed");click(named("Settings","ButtonControl"),"the settings button")
    r=panel() and panel().BoundingRectangle;print("panel at",r)
    click(named("Voice",part=True,kind="ButtonControl"),"Voice");click(named("Read replies aloud","CheckBoxControl"),"Read replies aloud");check(saved("Read")==True,"clicked: read replies aloud")
    click(named("Read replies aloud","CheckBoxControl"),"it again");check(saved("Read")==False,"and off again")
    s=named("Talking volume","SliderControl")
    if s:
        q=s.BoundingRectangle;ui.Click(q.left+q.width()//2,q.ycenter(),waitTime=0);time.sleep(2.5)
    check(40<=saved("VoiceLoudness")<=70,f"clicked: talking volume in the middle, {saved('VoiceLoudness')}%")
    click(named("Back","ButtonControl"),"Back");click(named("More",part=True,kind="ButtonControl"),"More")
    big=named("Very large AI for hard questions","CheckBoxControl");click(big,"very large AI");check(saved("LargeAi")==True,"clicked: the very large AI is allowed")
    click(big,"it again");check(saved("LargeAi")==False and not any("27B" in n for n,_ in files()),"and not any more, and nothing was downloaded")
    print("in front:",ui.GetForegroundControl().Name);ui.SendKeys("{Esc}");time.sleep(4);alive("after Esc");check(not panel(),"Esc closes the panel");check("Listening" in bar(),"and it still listens: "+bar())

    if "Listening" not in bar():
        dump();steps();sys.exit("Without a working microphone the rest says nothing.")
    print("== questions that need a click")
    speak("micloud");check(level.read()<first-20,f"spoken: my microphone is too loud, {level.read():.1f}%")
    speak("back");check(near(level.read(),first,.2),f"put it back gives the level from before: {level.read():.1f}%")
    speak("micloud");low=level.read();speak("louder");check(near(level.read(),low,.2) and bool(named("Set it","ButtonControl",2)),"making it louder by voice gets a question")
    speak("yes",4);check(near(level.read(),low,.2),"a spoken yes changes nothing")
    click(named("Set it","ButtonControl",3),"Set it",2);print("after the click:",story());check(level.read()>low+3,f"the click does: {level.read():.1f}%");level.write(first);time.sleep(1)
    print("== a question while the settings are open")
    level.write(60);speak("settings");check(bool(panel()),"the settings are open");speak("louder",7);q=named("Set it","ButtonControl",3)
    check(not panel() and bool(q) and near(level.read(),60,.5),"they close before the question, and nothing changed yet");click(q,"Set it",2);check(level.read()>63,f"the button can be pressed: {level.read():.1f}%")
    say("set my microphone to 2 percent");check(level.read()>60 and "may not hear you" in words("CardText"),"almost off needs a click too: "+words("CardText"));level.write(first);time.sleep(1)

    time.sleep(8);check("No sound" not in bar(),"a quiet room is no problem: "+bar())
    print("== a microphone that is too loud");c=find("CardClose",1);c and c.BoundingRectangle.width()>0 and click(c,"close the question");before=story()[3];x=sound("long");room.play(np.clip(x/np.abs(x).max()*6,-1,1))
    # Those words are a request too. While its answer is open, the bar alone says it. The card comes once the answer is closed.
    until(lambda:len(story()[3])>20 and story()[3]!=before,150);print("the answer to it:",story());check(until(lambda:"too loud" in bar(),20),"the bar says it while the answer is open: "+bar())
    c=find("CardClose",1)
    if c and c.BoundingRectangle.width()>0 and "too loud" not in words("CardText"):click(c,"close the answer")
    loud=until(lambda:"too loud" in words("CardText"),170);check(loud,"it says so: "+words("CardText"))
    if loud:
        check(near(level.read(),first,.5),"and changes nothing by itself");click(find("CardAction"),"Turn it down",2);check(level.read()<first-20,f"the click turns it down: {level.read():.1f}%")
        speak("back");check(near(level.read(),first,.2),f"and back again: {level.read():.1f}%")

    print("== every setting by talking, and undo that")
    old=saved("VoiceLoudness");speak("quieter");new=saved("VoiceLoudness");speak("undo",5);check(new<old==saved("VoiceLoudness"),f"spoken: {old} to {new}, undo that: {saved('VoiceLoudness')}")
    def size():
        ask();time.sleep(1)
        w=next((w for w in windows() if w.Name.startswith("Godview") and "settings" not in w.Name),None);r=w and w.BoundingRectangle;return (r.width(),r.height()) if r else (0,0)
    big=size();say("make the bar smaller");time.sleep(2);small=size();check(saved("BarScale")==.85 and .8<small[0]/max(1,big[0])<.9,f"the bar is smaller: {big} to {small}")
    c=find("PillMic");check(bool(c) and c.BoundingRectangle.width()>0,"its buttons are still there");say("undo that");time.sleep(2);check(saved("BarScale")==1 and size()==big,f"undo that: as before, {size()}")
    say("make the bar bigger");time.sleep(2);check(saved("BarScale")==1.2 and size()[0]>big[0],f"and bigger: {size()}");say("undo that");time.sleep(1)
    for text,key,to in (("use the jellyfish","Design",13),("use the dock bar shape","MiniStyle",2),("turn off the particles","Dust",False),("turn off the orb glow","Glow",False),("less motion","Slow",True),("make the mouse slower","PointerPace",None),
        ("I want the glow","ListenGlow",True),("use the rose palette","Colors",10),("use the copper theme","Skin",3),("make your corners rounder","Corners",None),("talk faster","Rate",None),("don't keep the bar on top","Top",False),("turn off do less on battery","SaveBattery",False),("talk when I'm on a call","QuietCalls",False)):
        old=saved(key);say(text);new=saved(key);ok=new!=old if to is None else new==to;say("undo that");check(ok and saved(key)==old or key=="PointerPace" and ok and saved(key) in (old,"Instant"),f"{text}: {old} to {new}, undo that: {saved(key)}")
    old=every().get("Opening");say("stop playing sounds");new=every().get("Opening");say("undo that");check(new and new["Sound"] is False and every()["Opening"]["Sound"] is True,f"stop playing sounds, and undo that")
    old=every().get("Floating");say("make your answers red");new=every().get("Floating");say("undo that");check((new or {}).get("Color")=="red" and (every().get("Floating") or {}).get("Color","")==((old or {}).get("Color","")),"answers in red, and undo that")
    was=every()
    for text in ("why did you turn off the glow","my friend said use the jellyfish","I think a smaller bar is nice","should I turn off the particles","don't change your voice"):say(text)
    now=every();check({k:now[k] for k in now if k not in ("Read",)}=={k:was.get(k) for k in now if k not in ("Read",)},"talk about settings changed nothing: "+str([k for k in now if now[k]!=was.get(k)]));ask()
    print("== Esc with the microphone off")
    click(find("PillMic"),"the microphone",3);print("bar",bar());click(named("Settings","ButtonControl"),"the settings button",2);check(bool(panel()),"the panel opens")
    ui.SendKeys("{Esc}");time.sleep(1.5);check(not panel() and alive("after Esc") and bar()!="","Esc closes only the panel: "+bar())
    print("== another app, and the list of voices")
    other=subprocess.Popen(["notepad.exe"]);time.sleep(4);click(named("Settings","ButtonControl"),"the settings button",2);click(named("Voice",part=True,kind="ButtonControl"),"Voice")
    box=named("Voice","ComboBoxControl");click(box,"the list of voices",1.5);items=[c for w in ui.GetRootControl().GetChildren() if w.ProcessId==gv.pid for c,_ in ui.WalkControl(w,maxDepth=14) if c.ControlTypeName=="ListItemControl" and c.BoundingRectangle.width()>0]
    check(len(items)>1 and bool(panel()),f"the list opens with {len(items)} voices and the panel stays")
    if len(items)>1:click(items[1],"the second voice",1.5);check(bool(panel()),"choosing keeps the panel open")
    pad=next((w for w in ui.GetRootControl().GetChildren() if "Notepad" in w.Name),None)
    if pad:
        q=pad.BoundingRectangle;ui.Click(q.left+60,q.bottom-60,waitTime=0);time.sleep(1.5);check(not panel() and alive("after a click elsewhere"),"a click in Notepad closes the panel")
    else:check(False,"Notepad is here")
    subprocess.run(["taskkill","/PID",str(other.pid),"/T","/F"],capture_output=True)
    print("== another AI than the one in use")
    say("use the small AI");card=named("Get it","ButtonControl",3);check(saved("Profile")=="Balanced" and bool(card),"the small AI is offered, and the everyday one stays")
    if card:
        click(card,"Get it",2);ask();began=time.time();kept=True;seen=""
        while time.time()-began<240 and saved("Profile")!="Gaming":
            kept=kept and (saved("Profile")=="Balanced");b=f"{bar()} | {words('PillText')} | {words('CardText')}"
            if b.split(":")[0]!=seen.split(":")[0]:print(f"  {time.time()-began:.0f} s: {b}")
            seen=b;time.sleep(1)
        print("  last:",seen,"|",files(),[(p.name,p.stat().st_size) for p in models.rglob("*.partial")]);dump() if saved("Profile")!="Gaming" else None
        check(kept and saved("Profile")=="Gaming" and any(n=="model-2B.gguf" for n,_ in files()),f"it changes when the download is done, after {time.time()-began:.0f} s")
        time.sleep(3);print("bar",bar());say("put it back");until(lambda:saved("Profile")=="Balanced",15);check(saved("Profile")=="Balanced","put it back: the everyday AI again")
    print("== the everyday AI");say("why is the sky blue");until(lambda:len(words("Answer"))>40,150);print("answer after up to 150 s:",repr(words("Answer")[:200]))
    print("== the next start");stop();launch(15);print("bar",bar(),"|",words("PillText"),"|",repr(words("CardText")))
    check("files" not in words("CardText") and saved("Design")==orb and saved("Read")==False,"nothing is asked again, and the settings are kept")
    if gv.bad:dump();steps()
finally:
    stop();level.write(first)
print("PASS" if not gv.bad else f"{gv.bad} FAILED");sys.exit(gv.bad)
