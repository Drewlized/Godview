from __future__ import annotations
import json,unittest
from urllib.request import urlopen,Request
from .fixture import Fixture
class FixtureSmoke(unittest.TestCase):
 def test_gallery_and_scoped_ledger(self):
  f=Fixture().start()
  try:
   with urlopen(f.url,timeout=3) as r:html=r.read().decode()
   self.assertIn("Blue sailboat at sunset",html);self.assertEqual(html.count("Red bicycle on a city street"),2)
   e={"run_id":f.run_id,"session_id":f.run_id,"event_id":f.run_id+":1","seq":1,"kind":"pointerdown","id":"kayak","at":1}
   req=Request(f.url+"event",data=json.dumps(e).encode(),headers={"Content-Type":"application/json"},method="POST")
   with urlopen(req,timeout=3) as r:self.assertEqual(r.status,204)
   self.assertEqual(f.events()[0]["id"],"kayak");self.assertEqual(f.events()[0]["run_id"],f.run_id)
  finally:f.close()
if __name__=="__main__":unittest.main(verbosity=2)
