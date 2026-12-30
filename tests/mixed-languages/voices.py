# Speaks every case with one made-up voice for all of its languages. Usage: voices.py <kokoro folder> <out folder>
import sys,pathlib,numpy as np,onnxruntime as ort,soxr,espeakng_loader
from phonemizer.backend import EspeakBackend
from phonemizer.backend.espeak.wrapper import EspeakWrapper
EspeakWrapper.set_library(espeakng_loader.get_library_path());EspeakWrapper.set_data_path(espeakng_loader.get_data_path())
k,out=map(pathlib.Path,sys.argv[1:3]);out.mkdir(exist_ok=True,parents=True)
model=ort.InferenceSession(str(next(k.glob("model*.onnx"))),providers=["CPUExecutionProvider"]);inputs=[i.name for i in model.get_inputs()]
styles=np.fromfile(k/"voices.bin",dtype=np.float32).reshape(-1,510,1,256)
tokens={l.rstrip("\n").rsplit(" ",1)[0]:int(l.rsplit(" ",1)[1]) for l in (k/"tokens.txt").read_text(encoding="utf-8").splitlines() if l.strip()}
codes=dict(en="en-us",es="es",fr="fr-fr",it="it",pt="pt-br");made={}
def say(lang,words,sid):
    if lang not in made:made[lang]=EspeakBackend(codes[lang],preserve_punctuation=True,with_stress=True)
    sounds=made[lang].phonemize([words])[0].strip();ids=[tokens[c] for c in sounds if c in tokens];lost=[c for c in sounds if c not in tokens]
    if lost:print("not spoken in",words,lost)
    return model.run(None,dict(zip(inputs,[np.array([[0,*ids,0]],dtype=np.int64),styles[sid,len(ids)],np.array([1.0],dtype=np.float32)])))[0].ravel()
def trim(x):
    loud=np.flatnonzero(np.abs(x)>.01);return x[max(0,loud[0]-600):loud[-1]+1200]
for line in (pathlib.Path(__file__).parent/"cases.tsv").read_text(encoding="utf-8").splitlines():
    if not line or line[0]=="#":continue
    name,parts,_=line.split("\t")
    for who,sid in dict(woman=28,man=29).items():
        sound=[trim(say(*part.split(":",1),sid)) for part in parts.split("|")]
        x=soxr.resample(np.concatenate(sound),24000,16000);x=x/np.abs(x).max()*.5
        np.concatenate([np.zeros(4800),x,np.zeros(6400)]).astype("<f4").tofile(out/f"{name}.{who}.f32")
        print(name,who,*[f"{len(s)/24000:.1f}s" for s in sound])
