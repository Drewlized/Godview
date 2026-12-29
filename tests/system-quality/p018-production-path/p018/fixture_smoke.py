from __future__ import annotations
import unittest
from urllib.request import urlopen,Request
from .fixture import Fixture
class FixtureSmoke(unittest.TestCase):
    def test_gallery_and_append_only_ledger(self):
        f=Fixture().start()
        try:
            with urlopen(f.url,timeout=3) as r:html=r.read().decode()
            self.assertIn("Blue sailboat at sunset",html);self.assertEqual(html.count("Red bicycle on a city street"),2)
            req=Request(f.url+"event",data=b'{"kind":"pointerdown","id":"kayak"}',headers={"Content-Type":"application/json"},method="POST")
            with urlopen(req,timeout=3) as r:self.assertEqual(r.status,204)
            self.assertEqual(f.events()[0]["id"],"kayak")
        finally:f.close()
if __name__=="__main__":unittest.main(verbosity=2)
