# Plays a distorted voice on the pretend microphone and says how it arrives. Nothing is kept.
import sys,wave,numpy as np,sounddevice as sd
with wave.open(sys.argv[1]) as w:x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float32);r=w.getframerate()
n=int(len(x)*48000/r);x=np.interp(np.arange(n)*r/48000,np.arange(len(x)),x);x=np.clip(x/np.abs(x).max()*6,-1,1).astype(np.float32)[:48000*6]
def longest(m):
    best=run=0
    for v in m:run=run+1 if v else 0;best=max(best,run)
    return best
for i,a in enumerate(sd.query_hostapis()):print(i,a["name"],a["default_input_device"],a["default_output_device"])
for loud in (1,.98,.9):
    for rate in (16000,48000):
        got=[]
        with sd.InputStream(samplerate=rate,channels=1,dtype="int16",callback=lambda d,*_:got.append(d[:,0].copy())):
            sd.play((x*loud)[:,None].repeat(2,1),48000);sd.wait()
        y=np.abs(np.concatenate(got).astype(int));top=y.max();size=rate//25
        packets=[y[k:k+size] for k in range(0,len(y)-size,size)];spoken=[p for p in packets if p.max()>=1600]
        now=sum(longest(p>=32700)>=4 for p in spoken);flat=sum(p.max()>=8000 and longest(p>=p.max()-2)>=4 for p in spoken)
        print(f"played {loud}: rate {rate}, highest {top}, packets with a voice {len(spoken)}, at the very top {now}, flat anywhere {flat}, commonest high value {np.bincount(y[y>8000]).argmax() if (y>8000).any() else 0}")
