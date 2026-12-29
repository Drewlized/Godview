"""Serve only the synthetic gallery and local video destinations."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import re


class Gallery(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path != "/" and not re.fullmatch(r"/watch/[a-z0-9]{1,16}", self.path):
            self.send_error(404)
            return
        body = Path(__file__).with_name("cards.html").read_bytes()
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *args):
        pass


def server():
    return ThreadingHTTPServer(("127.0.0.1", 0), Gallery)


if __name__ == "__main__":
    with server() as http:
        print(f"http://127.0.0.1:{http.server_port}/", flush=True)
        try:
            http.serve_forever()
        except KeyboardInterrupt:
            pass
