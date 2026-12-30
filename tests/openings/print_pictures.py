# Prints every picture, made small, as text: "@P name part/parts base64".
import sys,io,base64,pathlib
from PIL import Image
total=0
for f in sorted(pathlib.Path(sys.argv[1]).rglob("*")):
    print("file",f.name,f.stat().st_size if f.is_file() else "")
    if f.suffix.lower() not in(".png",".jpg",".bmp"):continue
    i=Image.open(f).convert("RGB");i.thumbnail((960,960));b=io.BytesIO();i.save(b,"JPEG",quality=72)
    t=base64.b64encode(b.getvalue()).decode();total+=len(t)
    if total>12_000_000:print("the rest is too large for the log");break
    n=[t[k:k+6000] for k in range(0,len(t),6000)]
    for k,x in enumerate(n):print(f"@P {f.stem.replace(' ','_')} {k+1}/{len(n)} {x}")
