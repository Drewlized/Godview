# The app's own speech models, checked by the app's own list. models.py <src folder> <Models folder>
import hashlib,pathlib,sys,tarfile,urllib.request
to=pathlib.Path(sys.argv[2])/"voice"
NAMES={"parakeet":("parakeet",{n:n for n in ("encoder.int8.onnx","encoder.int8.weights","decoder.int8.onnx","joiner.int8.onnx","tokens.txt")}),
 "zipformer-en":("stream",{"encoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx":"encoder.int8.onnx","decoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx":"decoder.int8.onnx","joiner-epoch-99-avg-1-chunk-16-left-128.onnx":"joiner.onnx","tokens.txt":"tokens.txt"})}
if (to/"done").exists():print("from the cache");sys.exit(0)
to.mkdir(parents=True,exist_ok=True)
for line in open(pathlib.Path(sys.argv[1])/"speech-models.txt",encoding="utf-8"):
    p=line.split()
    if line.startswith("#") or len(p) not in (5,8) or p[2] not in ("vad","tiny.en","parakeet","zipformer-en"):continue
    file=to/p[3];urllib.request.urlretrieve(p[4],file)
    assert hashlib.sha256(file.read_bytes()).hexdigest()==p[7 if len(p)==8 else 0],p[2] # Eight fields: the app takes only the end, this takes the whole file.
    if p[2] in NAMES:
        folder,names=NAMES[p[2]];(to/folder).mkdir(exist_ok=True)
        with tarfile.open(file) as t:
            for m in t:
                n=pathlib.PurePosixPath(m.name).name
                if m.isfile() and n in names:(to/folder/names[n]).write_bytes(t.extractfile(m).read())
        file.unlink()
(to/"done").write_text("");print(sorted((str(f.relative_to(to)),f.stat().st_size) for f in to.rglob("*") if f.is_file()))
