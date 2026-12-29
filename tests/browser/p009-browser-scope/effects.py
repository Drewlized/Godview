"""Independent fixture observer. No Godview invocation or real website."""
from dataclasses import dataclass, replace
from statistics import median
from math import ceil
from time import perf_counter
from urllib.parse import parse_qs, urlsplit
import argparse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from threading import Thread

TERM = "café + C++ & lakes"



@dataclass(frozen=True)
class Observation:
    field: str
    readback: str
    submits: tuple
    requests: tuple
    landed: str
    document: str
    tabs: int
    original_tab: bool
    fresh: bool
    page_visible: bool


def violations(o):
    expected = {
        "field": "site", "readback": TERM, "submits": (TERM,),
        "requests": (TERM,), "landed": "/answer", "document": "answer",
        "tabs": 1, "original_tab": True, "fresh": True, "page_visible": True,
    }
    return tuple(k for k, value in expected.items() if getattr(o, k) != value)


def controls():
    good = Observation("site", TERM, (TERM,), (TERM,), "/answer", "answer", 1, True, True, True)
    assert not violations(good)
    bad = {"field": "suggestion", "readback": "old", "submits": (),
           "requests": (TERM, TERM), "landed": "/redirect", "document": "old",
           "tabs": 2, "original_tab": False, "fresh": False, "page_visible": False}
    for field, value in bad.items():
        assert violations(replace(good, **{field: value})) == (field,)
    print("Simulated observer controls passed: 1 positive, 10 negative")


def browser_checks():
    from playwright.sync_api import sync_playwright
    with sync_playwright() as pw:
        browser = pw.chromium.launch()
        timings = {"fixed": [], "event": []}
        modes = {"normal": (), "delayed": (), "dynamic": (), "wrong": ("landed",),
                 "missing": ("requests", "landed", "document"),
                 "duplicate": ("requests",), "stale": ("fresh",),
                 "redirect": ("landed",), "wrong-field": ("field",),
                 "extra-tab": ("tabs",), "suggestion": ("readback", "submits", "requests")}
        def trial(mode, strategy, width):
            context = browser.new_context(viewport={"width": width, "height": 700})
            try:
                submits, requests = [], []
                def serve(raw):
                    url = urlsplit(raw)
                    if url.path == "/":
                        html = """<title>Search</title><body data-document="old">
                        <form><input id="site" name="q" aria-label="Search" type="search" value="old query">
                        <input id="other" aria-label="Search suggestions">
                        <button>Search</button></form><script>
                        const mode = 'MODE';
                        document.addEventListener('input',e=>window.lastInput=e.target.id);
                        document.querySelector('form').onsubmit = e => {
                          e.preventDefault();
                          const q = document.querySelector('#site').value;
                          console.log('submit='+q);
                          if (mode==='missing') return;
                          if (mode==='extra-tab') window.open('/other');
                          const dest = '/answer?q='+encodeURIComponent(q);
                          if (mode==='duplicate') fetch(dest).then(()=>location.assign(dest));
                          else if (mode==='dynamic') fetch(dest).then(r=>r.text()).then(()=>{
                            history.pushState({},'',dest);
                            document.body.dataset.document='answer';
                          });
                          else setTimeout(()=>location.assign(dest),mode==='delayed'?140:0);
                        };
                        </script>""".replace("MODE", mode)
                    elif url.path == "/answer":
                        requests.append(parse_qs(url.query)["q"][0])
                        if mode == "redirect":
                            return None
                        html = '<body data-document="answer">Result'
                        if mode == "wrong":
                            html += "<script>history.replaceState({},'', '/wrong')</script>"
                    else:
                        html = '<body data-document="answer">Other'
                    return html
                class Handler(BaseHTTPRequestHandler):
                    def do_GET(self):
                        html = serve(self.path)
                        if html is None:
                            self.send_response(302)
                            self.send_header("Location", "/wrong")
                            self.end_headers()
                            return
                        data = html.encode()
                        self.send_response(200)
                        self.send_header("Content-Type", "text/html; charset=utf-8")
                        self.send_header("Cache-Control", "no-store")
                        self.send_header("Content-Length", str(len(data)))
                        self.end_headers()
                        self.wfile.write(data)

                    def log_message(self, *args):
                        pass

                server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
                thread = Thread(target=server.serve_forever, args=(0.02,), daemon=True)
                thread.start()
                page = context.new_page()
                page.on("console", lambda m: submits.append(m.text[7:]) if m.text.startswith("submit=") else None)
                page.goto(f"http://127.0.0.1:{server.server_port}/")
                box = page.get_by_role("searchbox", name="Search", exact=True)
                first = box.element_handle()
                box.fill(TERM)
                if mode == "suggestion":
                    box.fill("suggested query")
                if mode == "wrong-field":
                    page.locator("#other").fill(TERM)
                if mode == "stale":
                    box.evaluate("e=>e.replaceWith(e.cloneNode(true))")
                fresh = first.evaluate("e=>e.isConnected")
                field = page.evaluate("window.lastInput")
                readback = box.input_value()
                start = perf_counter()
                page.get_by_role("button").click()
                if strategy == "fixed":
                    page.wait_for_timeout(200)
                if mode == "missing":
                    page.wait_for_timeout(300)  # bounded observation of no navigation
                else:
                    page.locator('[data-document="answer"]').wait_for(timeout=3000)
                if mode == "extra-tab":
                    assert len(context.pages) == 2
                    page.bring_to_front()
                elapsed = (perf_counter()-start)*1000
                o = Observation(field, readback, tuple(submits), tuple(requests),
                                urlsplit(page.url).path, page.locator("body").get_attribute("data-document"),
                                len(context.pages), page == context.pages[0], fresh, page.evaluate("document.visibilityState==='visible'"))
                assert violations(o) == modes[mode], (mode, o, violations(o))
                return elapsed
            finally:
                context.close()
                server.shutdown()
                thread.join()
                server.server_close()
        for mode in modes:
            print("Effect case", mode, flush=True)
            trial(mode, "event", 1024)
        print("Playwright effects: 3 positive, 8 negative scenarios passed")
        for i in range(24):
            mode = ("normal", "delayed", "dynamic")[i % 3]
            for strategy in (("fixed","event") if i%2 else ("event","fixed")):
                timings[strategy].append(trial(mode, strategy, (800,1280)[(i//2)%2]))
        for strategy, values in timings.items():
            values.sort()
            p = lambda q: round(values[ceil(len(values)*q)-1], 2)
            print(f"Fixture {strategy} n={len(values)} click-to-ready ms p50={median(values):.2f} p95={p(.95)} p99={p(.99)} max={max(values):.2f}")
        browser.close()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--browser", action="store_true")
    controls()
    if parser.parse_args().browser:
        browser_checks()
