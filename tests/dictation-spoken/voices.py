# Speaks the made-up dictations with made-up voices. Usage: voices.py <dictations.txt> <kokoro folder> <out>
import sys,re,json,pathlib,numpy as np,sherpa_onnx as so,soxr
k=pathlib.Path(sys.argv[2]);out=pathlib.Path(sys.argv[3]);out.mkdir(parents=True,exist_ok=True)
tts=so.OfflineTts(so.OfflineTtsConfig(model=so.OfflineTtsModelConfig(kokoro=so.OfflineTtsKokoroModelConfig(model=str(next(k.glob("model*.onnx"))),voices=str(k/"voices.bin"),tokens=str(k/"tokens.txt"),data_dir=str(k/"espeak-ng-data"),lexicon=str(k/"lexicon-us-en.txt")),num_threads=4)))
def say(t,v):
    r=tts.generate(t,sid=v,speed=1.0);x=soxr.resample(np.asarray(r.samples,dtype=np.float64),r.sample_rate,48000)
    i=np.flatnonzero(np.abs(x)>.01);x=x[max(0,i[0]-2400):i[-1]+2400];return x*.09/np.sqrt(np.mean(x[np.abs(x)>np.abs(x).max()*.05]**2))
def line(t,v):
    parts=[]
    for p in re.findall(r"[^…/]+|[…/]",t):
        p=p.strip()
        if p:parts.append(np.zeros(33600 if p=="…" else 19200) if p in "…/" else say(p,v))
    return np.concatenate(parts+[np.zeros(9600)])
def save(name,x):(np.clip(x,-.98,.98)*32767).astype("<i2").tofile(out/f"{name}.raw")
VOICES=[3,16,21,26,2,11,24,9];cases=[]
lines=[l.split("|||") for l in open(sys.argv[1],encoding="utf-8") if "|||" in l and l[0]!="#"]
for i,(t,want) in enumerate(lines):
    v=VOICES[i%8];save(f"text{i}",line(t,v));cases.append(dict(id=f"text{i}",voice=v,want=want.strip().replace("\\n","\n")))
for name,t in dict(start="Start dictating.",stop="Stop writing.",answer="Answer him that I'm coming at six.",seven="No, I meant at seven.",down="Write this down.",note="Open Paint.",send="Send it.").items():
    for v in (3,16):save(f"{name}-{v}",line(t,v))
json.dump(cases,open(out/"cases.json","w"))
print(len(cases),"dictations")
