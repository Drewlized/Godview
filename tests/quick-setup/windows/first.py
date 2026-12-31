# From the first start to the first spoken command that works, with real downloads, a pretend microphone and real clicks.
# Usage: first.py <app folder built with GodviewLocal=true> <folder with the spoken wav files>. Only for a disposable GitHub runner.
# It needs the files of tests/own-settings/windows.
import pathlib,sys,time,wave
here=pathlib.Path(__file__).resolve().parents[2];sys.path.insert(0,str(here/"own-settings"/"windows"))
import numpy as np,sounddevice as sd,uiautomation as ui
import app as gv
from app import check,find,words,saved,launch,stop
with wave.open(str(pathlib.Path(sys.argv[2])/"quieter.wav")) as w:
    x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float32)/32768;r=w.getframerate()
n=int(len(x)*48000/r);x=np.interp(np.arange(n)*r/48000,np.arange(len(x)),x);x=(x/np.abs(x).max()*.35).astype(np.float32)
now=[np.zeros(0,np.float32)];noise=np.random.default_rng(1)
def fill(out,n,t,status):
    y=noise.normal(0,.0012,n).astype(np.float32);part=now[0][:n];now[0]=now[0][n:];y[:len(part)]+=part;out[:]=np.clip(y,-1,1)[:,None]
room=sd.OutputStream(samplerate=48000,channels=2,dtype="float32",callback=fill);room.start()
def click(name):
    c=find(name,5)
    if not c:check(False,"can click "+name);return
    b=c.BoundingRectangle;ui.Click(b.xcenter(),b.ycenter(),waitTime=0)
def kept(name):
    try:return saved(name)
    except FileNotFoundError:return None # Nothing was changed yet.
try:
    launch(12);check("speech files" in words("CardText"),"it says what is missing: "+words("CardText"))
    began=time.time();clock=lambda:f"{time.time()-began:.0f} s"
    click("CardAction");stages=[]
    while time.time()-began<600:
        line=words("PillText");kind="unpacking" if "unpacking" in line else "other"
        if not stages or stages[-1]!=kind:stages.append(kind);print("  ",clock(),words("PillTitle"),"|",line)
        if time.time()-began>3 and "Setting up my voice" not in words("PillTitle"):break
        time.sleep(.3)
    ready=time.time()-began;print("  ",clock(),words("PillTitle"),"|",words("CardText"))
    click("PillMic")
    time.sleep(1);print("  ",clock(),"the bar says",words("PillTitle"))
    for turn in range(3):
        asked=time.time();now[0]=x
        while time.time()-asked<12 and kept("VoiceLoudness")!=80:time.sleep(.1)
        if kept("VoiceLoudness")==80:break
    check(kept("VoiceLoudness")==80,f"the first spoken command works, at try {turn+1}")
    print(f"RESULT voice ready after {ready:.0f} s, first spoken command done after {time.time()-began:.0f} s, 2 clicks")
finally:stop()
sys.exit(gv.bad)
