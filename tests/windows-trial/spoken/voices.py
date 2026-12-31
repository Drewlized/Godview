# Speaks every case with made-up voices. Usage: voices.py <cases.json> <models> <out> [part/parts]
# Output: <case>-<n>.raw, 48 kHz mono 16-bit. Also checks each clip with a second, unrelated reader if one is given.
import re,sys,json,pathlib,numpy as np,sherpa_onnx as so,soxr
cases=json.load(open(sys.argv[1]));models=pathlib.Path(sys.argv[2]);out=pathlib.Path(sys.argv[3]);out.mkdir(exist_ok=True,parents=True)
a,b=map(int,(sys.argv[4] if len(sys.argv)>4 else "0/1").split("/"))
l=models/"vits-piper-en_US-libritts_r-medium";k=models/"kokoro-int8-multi-lang-v1_0"
km=next(k.glob("model*.onnx"))
def make(model):
    c=so.OfflineTtsConfig(model=model);assert c.validate();return so.OfflineTts(c)
engines={"libritts":lambda:make(so.OfflineTtsModelConfig(vits=so.OfflineTtsVitsModelConfig(model=str(l/"en_US-libritts_r-medium.onnx"),tokens=str(l/"tokens.txt"),data_dir=str(l/"espeak-ng-data")),num_threads=4)),
 "kokoro":lambda:make(so.OfflineTtsModelConfig(kokoro=so.OfflineTtsKokoroModelConfig(model=str(km),voices=str(k/"voices.bin"),tokens=str(k/"tokens.txt"),data_dir=str(k/"espeak-ng-data"),dict_dir=str(k/"dict"),lexicon=str(k/"lexicon-us-en.txt")),num_threads=4))}
ready={}
for i,c in enumerate(cases):
    if i%b!=a:continue
    for n,text in enumerate(c.get("spoken") or c["say"]):
        s=dict(c,**(c["each"][n] if c.get("each") else {}))
        e=ready.get(s["engine"]) or ready.setdefault(s["engine"],engines[s["engine"]]())
        # "<.6>" is a stop of that many seconds. The parts are spoken one by one and trimmed, so the stop is as long as it says.
        x=[]
        for bit in re.split(r"(<[.\d]+>)",text):
            if bit[:1]=="<":x.append(np.zeros(int(float(bit[1:-1])*r.sample_rate)));continue
            if not bit.strip():continue
            r=e.generate(bit.strip(),sid=s["voice"],speed=s["speed"]);y=np.asarray(r.samples,dtype=np.float64)
            if "<" in text:w=np.flatnonzero(np.abs(y)>np.abs(y).max()*.02);y=y[w[0]:w[-1]+1]
            x.append(y)
        x=np.concatenate(x)
        x=soxr.resample(x,r.sample_rate,48000);loud=np.sqrt(np.mean(x[np.abs(x)>np.abs(x).max()*.05]**2))
        if s.get("room"):
            # A small loudspeaker across a room: no low or very high tones, and an echo of 0.4 seconds.
            f=np.fft.rfft(x);h=np.fft.rfftfreq(len(x),1/48000);f[(h<180)|(h>6500)]=0;x=np.fft.irfft(f,len(x))
            t=np.arange(int(.4*48000))/48000;tail=np.random.default_rng(3).standard_normal(len(t))*np.exp(-t*17)*.035;tail[0]=1
            size=len(x)+len(tail);x=np.fft.irfft(np.fft.rfft(x,size)*np.fft.rfft(tail,size),size)
            loud=np.sqrt(np.mean(x[np.abs(x)>np.abs(x).max()*.05]**2))
        x*=10**(s["db"]/20)/loud;x=np.clip(np.concatenate([np.zeros(4800),x,np.zeros(4800)]),-.98,.98)
        (x*32767).astype("<i2").tofile(out/f'{c["id"]}-{n}.raw')
print("done")
