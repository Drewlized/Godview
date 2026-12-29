import hashlib, urllib.request, urllib.parse, pathlib, tarfile, zipfile, concurrent.futures, threading
class Redirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        assert urllib.parse.urlsplit(newurl).scheme == 'https'
        print(tag.id, code, urllib.parse.urlsplit(newurl).hostname, flush=True)
        return super().redirect_request(req, fp, code, msg, headers, newurl)
tag=threading.local()
def audit(line):
    sha, size, ident, filename, url=line.split()
    tag.id=ident
    try:
        h=hashlib.sha256()
        with urllib.request.build_opener(Redirect).open(url,timeout=120) as resp, open(filename,'wb') as out:
            print(ident,resp.status,resp.headers.get('Content-Length'),flush=True)
            while chunk:=resp.read(1024*1024):
                out.write(chunk)
                h.update(chunk)
                if out.tell()>int(size)+1024*1024: break
        actual=pathlib.Path(filename).stat().st_size
        print(ident,actual,h.hexdigest(),flush=True)
        if actual!=int(size) or h.hexdigest()!=sha: return False
        if filename.endswith('.bz2'):
            with tarfile.open(filename,'r|bz2') as a:
                for entry in a:
                    if entry.isfile() and (entry.name.count('/')<=1 or entry.name.endswith('/en_dict')):
                        print(ident,entry.name,entry.size,flush=True)
        if filename.endswith('.zip'):
            with zipfile.ZipFile(filename) as a:
                print(ident,[n for n in a.namelist() if n.endswith('llama-server.exe')])
        return True
    except Exception as ex:
        print('FAILED',ident,type(ex).__name__,getattr(ex,'code',''),flush=True)
        return False
with concurrent.futures.ThreadPoolExecutor(4) as pool:
    results=list(pool.map(audit,[l for l in pathlib.Path('src/speech-models.txt').read_text().splitlines() if l and not l.startswith('#')]))
if len(results)!=8 or not all(results): raise SystemExit(1)
