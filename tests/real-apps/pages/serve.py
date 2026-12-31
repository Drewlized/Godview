# Gives the made-up pages out on this computer only. Chrome is told that their real addresses are here.
import http.server,os,ssl,subprocess
here=os.path.dirname(os.path.abspath(__file__));tmp=os.environ["RUNNER_TEMP"]
subprocess.run(["openssl","req","-x509","-newkey","rsa:2048","-nodes","-days","2","-subj","/CN=test","-keyout",tmp+"/k.pem","-out",tmp+"/c.pem"],check=True)
class H(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        host=self.headers.get("Host","")
        name=next((n for n in("spotify","discord","steam")if n in host),None)
        body=open(os.path.join(here,name+".html"),"rb").read() if name and "favicon" not in self.path else b""
        self.send_response(200 if body else 404);self.send_header("Content-Type","text/html; charset=utf-8");self.send_header("Content-Length",str(len(body)));self.end_headers();self.wfile.write(body)
    def log_message(self,*a):pass
s=http.server.ThreadingHTTPServer(("127.0.0.1",8443),H);c=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER);c.load_cert_chain(tmp+"/c.pem",tmp+"/k.pem");s.socket=c.wrap_socket(s.socket,server_side=True);s.serve_forever()
