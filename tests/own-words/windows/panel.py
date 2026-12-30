# The new settings in the real app: opens the pages with clicks, chooses an orb and a switch, and asks for the same in typed words.
# Usage: panel.py <app folder built with GodviewLocal=true> <folder for pictures of the panel>. Only for a disposable GitHub runner.
import sys,time,json,pathlib
import numpy as np,uiautomation as ui
from PIL import ImageGrab
import app as gv
from app import check,windows,find,words,dump,saved,stop,launch,value
out=pathlib.Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=True)
def floating(name):return (saved("Floating") or {}).get(name)
def panel():return next((w for w in windows() if w.Name=="Godview settings"),None)
def named(name,kind=None,seconds=5,part=False):
    end=time.time()+seconds
    while time.time()<end:
        for w in windows():
            for c,_ in ui.WalkControl(w,maxDepth=16):
                if (name in c.Name if part else c.Name==name) and (kind is None or c.ControlTypeName==kind) and c.BoundingRectangle.width()>0:return c
        time.sleep(.2)
def click(c,what,wait=1):
    if not c:check(False,"can click "+what);dump();return
    r=c.BoundingRectangle;ui.Click(r.xcenter(),r.ycenter(),waitTime=0);time.sleep(wait)
def picture(name):
    p=panel()
    if not p:check(False,"the panel is open for "+name);return None
    r=p.BoundingRectangle;im=ImageGrab.grab((r.left,r.top,r.right,r.bottom));im.save(out/(name+".png"));return np.asarray(im.convert("RGB")).astype(int)
def lively(c):
    r=c.BoundingRectangle;a=np.asarray(ImageGrab.grab((r.left+6,r.top+6,r.right-6,r.top+(r.height()*65//100))).convert("RGB")).astype(int)
    return int((a.max(axis=2)>70).sum()),a
def say(text,wait=2.5):
    gv.start("--open");time.sleep(1.2);box=find("Input")
    if not box:dump();sys.exit("The box to type in was not found.")
    box.SetFocus();box.SendKeys("{Ctrl}a",waitTime=.05);box.SendKeys(text,interval=.01,waitTime=.1);box.SendKeys("{Enter}",waitTime=.1);time.sleep(wait)
    print(f"“{text}”: {words('Answer')!r} | {words('CardText')!r}")
def settings():
    if not panel():
        c=named("Settings","ButtonControl",6)
        click(c,"the settings button",1.5)
try:
    launch(14);print("bar",words("PillTitle"),"|",words("CardText"));say("turn off following windows animations");say("turn off less motion")
    settings();check(bool(panel()),"the settings open");picture("1-front")
    click(named("Look",part=True,kind="ButtonControl"),"Look");picture("2-look")
    click(named("Orb",part=True,kind="ButtonControl"),"Orb",4);picture("3-orbs")
    first=["The eye","Jellyfish","Star cloud","Swarm"];seen={}
    for n in first:
        c=named("Orb, "+n);seen[n]=lively(c) if c else (0,None);print("  orb",n,"bright points",seen[n][0])
    check(all(v[0]>60 for v in seen.values()),"every orb in view has a picture")
    check(all(np.abs(seen[a][1]-seen[b][1]).mean()>.5 for a,b in (("The eye","Jellyfish"),("Star cloud","Swarm")) if seen[a][1] is not None and seen[a][1].shape==seen[b][1].shape),"and they differ")
    k=named("Orb, Star cloud");r=k.BoundingRectangle;ui.MoveTo(r.xcenter(),r.ycenter(),waitTime=0);time.sleep(1.2);a=lively(k)[1];time.sleep(.7);b=lively(k)[1];g=named("Orb, Swarm");c=lively(g)[1];time.sleep(.7);d=lively(g)[1]
    check(np.abs(a-b).mean()>.2,"the one under the mouse moves");check(np.abs(c-d).mean()<.05,"the others stand still")
    click(k,"Star cloud");check(saved("Design")==14,"a click chooses and saves the orb");picture("4-chosen")
    click(named("Back"),"Back");click(named("Back"),"Back");click(named("New abilities",part=True,kind="ButtonControl"),"New abilities");picture("5-new-abilities")
    sw=named("Edit text by talking",part=True,kind="CheckBoxControl") or named("Edit text by talking",part=True,kind="ButtonControl")
    was=sw.GetTogglePattern().ToggleState;click(sw,"Edit text by talking");check(named("Edit text by talking",part=True,kind=sw.ControlTypeName).GetTogglePattern().ToggleState!=was,"a switch turns with a click")
    click(sw,"it again");click(named("Back"),"Back");click(named("Answers",part=True,kind="ButtonControl"),"Answers",2);picture("6-answers")
    click(named("Answer style, Ink"),"Ink");check(floating("Look")=="Ink","the answer style is saved")
    click(named("Back"),"Back");click(named("Voice",part=True,kind="ButtonControl"),"Voice",2);picture("7-voice")
    ui.SendKeys("{Esc}");time.sleep(1);check(not panel(),"Esc closes the settings")
    say("change the orb to nova");check(saved("Design")==7,"in words: another orb")
    say("put it back");check(saved("Design")==14,"and back")
    say("set talking volume to fifty percent");check(saved("VoiceLoudness")==50,"in words: talking volume")
    say("make the answer size bigger");check(floating("Size")==1.3,"in words: the size of the answers")
    say("turn on longer jobs");check("Turn on" in words("CardAction") or bool(named("Turn on")),"a new ability asks first")
    click(named("Turn on"),"Turn on",1.5);settings();click(named("New abilities",part=True,kind="ButtonControl"),"New abilities")
    c=named("Drag, draw",part=True,kind=sw.ControlTypeName);check(bool(c) and c.GetTogglePattern().ToggleState==1,"and the click turned it on");picture("8-on")
finally:stop()
print("all passed" if not gv.bad else f"{gv.bad} FAILED");sys.exit(1 if gv.bad else 0)
