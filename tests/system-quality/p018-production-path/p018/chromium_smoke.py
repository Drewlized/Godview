from __future__ import annotations
import time,unittest
from playwright.sync_api import sync_playwright
from .fixture import Fixture
from .verifier import classify
class ChromiumSmoke(unittest.TestCase):
 def test_chromium_run_scoped_ledger_and_verifier(self):
  f=Fixture().start();p=sync_playwright().start();b=None
  try:
   b=p.chromium.launch(headless=True);page=b.new_page();page.goto(f.url,wait_until="domcontentloaded")
   self.assertEqual(page.locator("a.card").count(),4);initial=page.url;started=time.time()
   page.locator('a[data-id="kayak"]').click();page.wait_for_url("**/result/kayak",timeout=5000)
   deadline=time.time()+3;events=[]
   while time.time()<deadline:
    events=f.events()
    if len(events)>=2:break
    page.wait_for_timeout(50)
   audit=f.audit(page,initial,started,time.time())
   r=classify({"id":"chromium-smoke","expected_action":"navigate","expected_path":"/result/kayak"},events,page.url,audit=audit)
   self.assertTrue(r["passed"],r["failure_codes"]);self.assertEqual(r["first_action"]["id"],"kayak")
  finally:
   if b:b.close()
   p.stop();f.close()
if __name__=="__main__":unittest.main(verbosity=2)
