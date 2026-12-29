"""Optional fixture-only smoke tests. Does not execute Godview or Windows UIA.
Requires Python + playwright + Chromium. Set CHROMIUM_PATH to system executable,
or install the Playwright browser using `python -m playwright install chromium`.
"""
import functools
import http.server
import os
from pathlib import Path
import threading
from playwright.sync_api import sync_playwright, expect

ROOT = Path(__file__).resolve().parent

class QuietHandler(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass


def main():
    with http.server.ThreadingHTTPServer(('127.0.0.1', 0), functools.partial(QuietHandler, directory=str(ROOT))) as server:
        thread = threading.Thread(target=server.serve_forever, daemon=True)
        thread.start()
        try:
            url = f'http://127.0.0.1:{server.server_port}/fixture.html'
            with sync_playwright() as p:
                opts = {'headless': True}
                if os.environ.get('CHROMIUM_PATH'):
                    opts['executable_path'] = os.environ['CHROMIUM_PATH']
                browser = p.chromium.launch(**opts)
                print('Chromium', browser.version)
                page = browser.new_page(viewport={'width': 1280, 'height': 800})
                errors = []
                page.on('pageerror', lambda error: errors.append(str(error)))
                def ready(layout='page'):
                    page.goto(url + '?layout=' + layout)
                    expect(page.locator('#status')).to_contain_text('Ready')
                def position(id):
                    return page.locator('#' + id).evaluate('(e) => e.scrollTop')
                def move(id, amount=550):
                    page.locator('#' + id).evaluate('(e, y) => e.scrollTo({top:y,behavior:"instant"})', amount)
                    page.wait_for_function(f'document.getElementById("{id}").scrollTop === {amount}')
                def race(kind, on_scroll=True):
                    page.select_option('#race', kind)
                    page.fill('#delay', '250')
                    page.click('#arm' if on_scroll else '#timer')
                ready()
                page.evaluate('window.scrollTo(0, 500)')
                page.wait_for_function('window.scrollY === 500')
                print('PASS document movement')
                ready('split')
                move('a')
                assert position('a') == 550 and position('b') == 0
                move('b', 300)
                assert position('a') == 550 and position('b') == 300
                print('PASS independent pane offsets')
                ready('single'); race('navigate'); move('a')
                page.wait_for_url('**/*page=B*')
                expect(page.locator('#status')).to_contain_text('Document B')
                assert position('a') == 0
                print('PASS navigation changes document and resets pane')
                ready('single'); race('replace'); move('a')
                expect(page.locator('#a')).to_have_attribute('aria-label', 'Replacement pane')
                assert position('a') == 0
                print('PASS pane replacement resets new target')
                ready('single'); race('cover'); move('a')
                expect(page.locator('#cover')).to_be_visible()
                assert position('cover') == 0
                move('cover', 300)
                assert position('a') == 550
                print('PASS modal offset isolated from underlying pane')
                ready('single'); move('a'); initial=page.locator('#a').evaluate('(e)=>e.scrollHeight')
                race('append', False)
                page.wait_for_function('n=>document.getElementById("a").scrollHeight>n', arg=initial)
                assert position('a') == 550
                print('PASS feed range changes without offset movement')
                ready('single'); move('a'); page.click('#reset')
                expect(page.locator('#status')).to_contain_text('Reset')
                assert position('a') == 0
                print('PASS reset clears scroll position')
                ready('late-resume'); move('a',100)
                expect(page.locator('#status')).to_contain_text('Late scripted movement',timeout=5000)
                page.wait_for_function('document.getElementById("a").scrollTop === 280')
                assert page.evaluate('lateFired === 1 && lateAt-lateStart >= 1400')
                assert page.evaluate('window.scrollY') == 0
                print('PASS late resumed movement after quiet interval (fixture only)')
                ready('late-repeat'); move('a',100)
                page.wait_for_function('lateFired === 2 && document.getElementById("a").scrollTop === 440',timeout=7000)
                assert page.evaluate('lateAt-lateStart >= 2500 && window.scrollY === 0')
                print('PASS two separated resumed movements (fixture only)')
                ready('late-horizontal')
                page.locator('#a').evaluate('(e)=>e.scrollTo({left:100,behavior:"instant"})')
                page.wait_for_function('lateFired === 1 && document.getElementById("a").scrollLeft === 280',timeout=5000)
                assert position('a') == 0 and page.evaluate('window.scrollY === 0 && window.scrollX === 0')
                print('PASS late horizontal motion preserves vertical offsets (fixture only)')
                ready('split'); page.select_option('#layout', 'page')
                page.evaluate('window.scrollTo(0, 500)')
                page.wait_for_function('window.scrollY === 500')
                print('PASS switching back to document layout')
                assert not errors, errors
                print('PASS no uncaught page errors')
                browser.close()
        finally:
            server.shutdown()
            thread.join()

if __name__ == '__main__':
    main()
