"""Draws the made-up pictures and writes truth.json: the text that was drawn in each. Usage: draw.py <folder> --eighth"""
import sys, os, json, runpy
from PIL import ImageDraw, Image
now, truth = [], {}
kind = ImageDraw.ImageDraw; text, save = kind.text, Image.Image.save
def write(self, at, s, *a, **k): now.append(str(s)); return text(self, at, s, *a, **k)
def keep(self, to, *a, **k): truth[os.path.basename(str(to))] = list(now); now.clear(); return save(self, to, *a, **k)
kind.text, Image.Image.save = write, keep
try: runpy.run_path(os.path.join(os.path.dirname(__file__), "../../screen-tricks/pictures.py"), run_name="__main__")
except SystemExit: pass
json.dump(truth, open(os.path.join(sys.argv[1], "truth.json"), "w"))
