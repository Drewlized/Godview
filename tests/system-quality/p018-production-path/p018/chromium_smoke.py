from __future__ import annotations
import time,unittest
from playwright.sync_api import sync_playwright
from .fixture import Fixture
class ChromiumSmoke(unittest.TestCase):
    def test_chromium_observes_first_pointer_action(self):
        fixture=Fixture().start();p=sync_playwright().start();browser=None
        try:
            browser=p.chromium.launch(headless=True);page=browser.new_page();page.goto(fixture.url,wait_until="domcontentloaded")
            self.assertEqual(page.locator("a.card").count(),4)
            page.locator('a[data-id="kayak"]').click()
            page.wait_for_url("**/result/kayak",timeout=5000)
            self.assertTrue(page.url.endswith("/result/kayak"))
            deadline=time.time()+3;events=[]
            while time.time()<deadline:
                events=fixture.events()
                if any(x.get("kind")=="pointerdown" for x in events):break
                page.wait_for_timeout(50)
            first=next(x for x in events if x.get("kind")=="pointerdown")
            self.assertEqual(first["id"],"kayak")
        finally:
            if browser:browser.close()
            p.stop();fixture.close()
if __name__=="__main__":unittest.main(verbosity=2)
