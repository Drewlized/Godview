"""Generate synthetic evaluation audio; never access a microphone."""
import argparse, hashlib, json, pathlib, random, subprocess, wave, struct, math
p=argparse.ArgumentParser()
p.add_argument("output",type=pathlib.Path)
a=p.parse_args()
a.output.mkdir(parents=True,exist_ok=False)
source=pathlib.Path(__file__).with_name("holdout.json")
cases=json.loads(source.read_text())["cases"]
version=subprocess.check_output(["espeak-ng","--version"],text=True).strip()
ffmpeg=subprocess.check_output(["ffmpeg","-version"],text=True).splitlines()[0]
rows=[]
for case in cases:
    voices=["en-us","en-gb"] if case["language"]=="en" else ["es","es-419"]
    for voice in voices:
        for speed in (135,190):
            stem=f'{case["id"]}-{voice}-{speed}'
            temp=a.output/"temp.wav"
            if case["text"]:
                subprocess.run(["espeak-ng","-v",voice,"-s",str(speed),"-w",str(temp),case["text"]],check=True)
                raw=subprocess.check_output(["ffmpeg","-v","error","-i",str(temp),"-ac","1","-ar","16000","-f","s16le","-"])
                temp.unlink()
                samples=[v[0] for v in struct.iter_unpack("<h",raw)]
            else:
                samples=[0]*16000
            for snr in (None,10,20):
                rng=random.Random(stem+str(snr))
                rms=math.sqrt(sum(v*v for v in samples)/max(1,len(samples)))
                noise=rms/(10**(snr/20)) if snr is not None else 0
                data=[0]*3200+[max(-32768,min(32767,round(v+rng.gauss(0,noise)))) for v in samples]+[0]*4800
                path=a.output/(stem+("-clean" if snr is None else f"-snr{snr}")+".wav")
                with wave.open(str(path),"wb") as w:
                    w.setparams((1,2,16000,0,"NONE","not compressed"))
                    w.writeframes(struct.pack("<"+"h"*len(data),*data))
                rows.append(dict(case,voice=voice,speed=speed,target_snr_db=snr,file=path.name,frames=len(data),sha256=hashlib.sha256(path.read_bytes()).hexdigest()))
(a.output/"manifest.json").write_text(json.dumps(dict(provenance="synthetic only; evaluation only; no tuning",source_sha256=hashlib.sha256(source.read_bytes()).hexdigest(),espeak=version,ffmpeg=ffmpeg,cases=rows),ensure_ascii=False,indent=2)+"\n")
print("Generated",len(rows),"synthetic evaluation files")
