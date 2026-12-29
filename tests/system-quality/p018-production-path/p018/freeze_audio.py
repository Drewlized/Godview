from __future__ import annotations
import argparse,hashlib,json,math,pathlib,random,struct,subprocess,wave

EXPECTED_ESPEAK="eSpeak NG text-to-speech: 1.51"
EXPECTED_FFMPEG="ffmpeg version 6.1.1-3ubuntu5"

def sha(path):
    h=hashlib.sha256()
    with open(path,"rb") as f:
        for block in iter(lambda:f.read(1024*1024),b""):h.update(block)
    return h.hexdigest()

def main():
    p=argparse.ArgumentParser()
    p.add_argument("source",type=pathlib.Path);p.add_argument("output",type=pathlib.Path)
    a=p.parse_args()
    if a.output.exists():raise SystemExit("Refusing to overwrite existing held-out audio directory.")
    a.output.mkdir(parents=True)
    cases=json.loads(a.source.read_text(encoding="utf-8"))["cases"]
    espeak=subprocess.check_output(["espeak-ng","--version"],text=True).strip()
    ffmpeg=subprocess.check_output(["ffmpeg","-version"],text=True).splitlines()[0]
    if not espeak.startswith(EXPECTED_ESPEAK):raise RuntimeError("Unexpected eSpeak version: "+espeak)
    if not ffmpeg.startswith(EXPECTED_FFMPEG):raise RuntimeError("Unexpected FFmpeg version: "+ffmpeg)
    rows=[]
    for case in cases:
        voices=["en-us","en-gb"] if case["language"]=="en" else ["es","es-419"]
        for voice in voices:
            for speed in (135,190):
                stem=f'{case["id"]}-{voice}-{speed}'
                temp=a.output/"temp.wav"
                subprocess.run(["espeak-ng","-v",voice,"-s",str(speed),"-w",str(temp),case["text"]],check=True)
                raw=subprocess.check_output(["ffmpeg","-v","error","-i",str(temp),"-ac","1","-ar","16000","-f","s16le","-"])
                temp.unlink()
                samples=[v[0] for v in struct.iter_unpack("<h",raw)]
                rms=math.sqrt(sum(v*v for v in samples)/max(1,len(samples)))
                for snr in (None,10,20):
                    rng=random.Random(stem+str(snr))
                    noise=rms/(10**(snr/20)) if snr is not None else 0
                    data=[0]*3200+[max(-32768,min(32767,round(v+rng.gauss(0,noise)))) for v in samples]+[0]*4800
                    name=stem+("-clean" if snr is None else f"-snr{snr}")+".wav"
                    path=a.output/name
                    with wave.open(str(path),"wb") as w:
                        w.setparams((1,2,16000,0,"NONE","not compressed"))
                        w.writeframes(struct.pack("<"+"h"*len(data),*data))
                    rows.append({**case,"voice":voice,"speed":speed,"target_snr_db":snr,"file":name,"frames":len(data),"sha256":sha(path)})
    manifest={"provenance":"synthetic held-out audio; evaluation only; not part of Worker 02 frozen corpus and not for threshold tuning",
              "source_sha256":sha(a.source),"espeak":espeak,"ffmpeg":ffmpeg,"cases":rows}
    (a.output/"manifest.json").write_text(json.dumps(manifest,indent=2,ensure_ascii=False)+"\n",encoding="utf-8")
    print(json.dumps({"heldout_cases":len(cases),"audio_files":len(rows),"manifest_sha256":sha(a.output/"manifest.json"),"source_sha256":manifest["source_sha256"]},indent=2))

if __name__=="__main__":main()
