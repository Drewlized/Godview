# pictures.py <log> <folder>: the pictures of walk.py as files.
import base64,pathlib,re,sys
to=pathlib.Path(sys.argv[2]);to.mkdir(parents=True,exist_ok=True);name=None;parts=[]
for l in open(sys.argv[1],encoding="utf-8",errors="replace"):
    l=re.sub(r"^\d{4}-\S+Z ","",l.lstrip("\ufeff")).rstrip("\r\n")
    if l.startswith("PICTURE-END"):(to/(name+".jpg")).write_bytes(base64.b64decode("".join(parts)));name=None
    elif l.startswith("PICTURE "):name=re.sub(r"[^a-z0-9-]","",l[8:]);parts=[]
    elif name and l.startswith("P:"):parts.append(l[2:])
print(len(list(to.glob("*.jpg"))),"pictures")
