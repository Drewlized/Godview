# Speaks every case with one made-up voice for all of its languages. Usage: voices.py <kokoro folder> <out folder>
import sys,pathlib,numpy as np,sherpa_onnx as so,soxr
k,out=map(pathlib.Path,sys.argv[1:3]);out.mkdir(exist_ok=True,parents=True)
m=next(k.glob("model*.onnx"));made={}
def engine(lang):
    if lang not in made:
        # Every word goes to the pronunciation rules of its own language, so the word list is empty but for one.
        words=out/"words.txt";words.write_text("zzzz z\n")
        made[lang]=so.OfflineTts(so.OfflineTtsConfig(model=so.OfflineTtsModelConfig(kokoro=so.OfflineTtsKokoroModelConfig(model=str(m),voices=str(k/"voices.bin"),tokens=str(k/"tokens.txt"),data_dir=str(k/"espeak-ng-data"),lexicon=str(k/"lexicon-us-en.txt") if lang=="en" else str(words),lang="" if lang=="en" else {"pt":"pt-br","fr":"fr-fr"}.get(lang,lang)),num_threads=2)))
    return made[lang]
def trim(x):
    loud=np.flatnonzero(np.abs(x)>.01);return x[max(0,loud[0]-800):loud[-1]+1600] if len(loud) else x
for line in (pathlib.Path(__file__).parent/"cases.tsv").read_text(encoding="utf-8").splitlines():
    if not line or line[0]=="#":continue
    name,parts,_=line.split("\t")
    for who,sid in dict(woman=28,man=29).items():
        sound=[]
        for part in parts.split("|"):
            lang,words=part.split(":",1);r=engine(lang).generate(words,sid=sid,speed=1.0)
            sound.append(trim(np.asarray(r.samples,dtype=np.float32)))
        x=soxr.resample(np.concatenate(sound),r.sample_rate,16000);x=x/np.abs(x).max()*.5
        np.concatenate([np.zeros(4800),x,np.zeros(6400)]).astype("<f4").tofile(out/f"{name}.{who}.f32")
print("spoken")
