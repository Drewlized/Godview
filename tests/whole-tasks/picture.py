"""Draws a made-up window from its list of controls. Usage: picture.py <window.json> <out.jpg>"""
import json
import sys

from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"


def font(size, bold=False):
    try:
        return ImageFont.truetype(BOLD if bold else FONT, size)
    except OSError:
        return ImageFont.load_default()


def main(source, target):
    with open(source, encoding="utf-8") as f:
        w = json.load(f)
    image = Image.new("RGB", (w["width"], w["height"]), "white")
    d = ImageDraw.Draw(image)
    plain, small, bold = font(14), font(12), font(15, True)
    if w["browser"]:
        d.rectangle([0, 0, w["width"], 36], fill="#dee1e6")
        d.rectangle([0, 36, w["width"], 78], fill="#f1f3f4")
        d.line([0, 78, w["width"], 78], fill="#c8c8c8")
    else:
        d.rectangle([0, 0, w["width"], 34], fill="#2b2b2b")
        d.text((14, 9), w["title"], font=plain, fill="white")
        d.text((w["width"] - 96, 8), "—    ☐    ✕", font=plain, fill="white")
    for t in w["texts"]:
        d.text((t["x"], t["y"]), t["text"], font=plain, fill="#202020")
    for c in w["items"]:
        x, y, cw, ch = c["x"], c["y"], c["w"], c["h"]
        box = [x, y, x + cw, y + ch]
        kind, label = c["kind"], c["label"]
        if kind == "Button" and c["toggle"]:
            # A switch: a pill with its knob left or right, and the name beside it.
            d.rounded_rectangle([x, y + 6, x + 38, y + 24], 9, fill="#1a73e8" if c["on"] else "#b0b0b0")
            knob = x + 28 if c["on"] else x + 10
            d.ellipse([knob - 7, y + 8, knob + 7, y + 22], fill="white")
            d.text((x + 46, y + 7), label + (": On" if c["on"] else ": Off"), font=plain, fill="#202020")
        elif kind in ("Button", "SplitButton"):
            d.rounded_rectangle(box, 5, fill="#e8eaed", outline="#9aa0a6")
            shown = label if cw >= 40 else {"Back": "←", "Forward": "→", "Reload": "⟳", "New Tab": "+", "Chrome": "⋮", "Bookmark this tab": "☆"}.get(label, label[:1])
            width = d.textlength(shown, font=plain)
            d.text((x + (cw - width) / 2, y + 7), shown, font=plain, fill="#202020")
        elif kind == "Hyperlink":
            d.text((x, y + 7), label, font=plain, fill="#1a0dab")
            d.line([x, y + 24, x + d.textlength(label, font=plain), y + 24], fill="#1a0dab")
        elif kind in ("Edit", "ComboBox"):
            d.rounded_rectangle(box, 4, fill="white", outline="#1a73e8" if c["focused"] else "#80868b", width=2 if c["focused"] else 1)
            if c["value"]:
                d.text((x + 8, y + 7), c["value"], font=plain, fill="#202020")
            else:
                d.text((x + 8, y + 7), label, font=plain, fill="#9aa0a6")
            if c["focused"]:
                at = x + 9 + d.textlength(c["value"], font=plain)
                d.line([at, y + 6, at, y + ch - 6], fill="#202020")
            if kind == "ComboBox":
                d.text((x + cw - 20, y + 7), "▾", font=plain, fill="#202020")
        elif kind in ("CheckBox", "RadioButton"):
            d.rectangle([x, y + 6, x + 16, y + 22], fill="#1a73e8" if c["on"] else "white", outline="#5f6368")
            if c["on"]:
                d.line([x + 3, y + 14, x + 7, y + 18, x + 13, y + 9], fill="white", width=2)
            d.text((x + 24, y + 7), label, font=plain, fill="#202020")
        elif kind == "TabItem":
            if c["chrome"]:
                d.rounded_rectangle([x, y, x + cw, y + ch + 2], 6, fill="white")
                d.text((x + 10, y + 6), label[:28], font=small, fill="#202020")
            else:
                d.text((x + 8, y + 7), label, font=bold if c["selected"] else plain, fill="#1a73e8" if c["selected"] else "#202020")
                if c["selected"]:
                    d.line([x, y + ch, x + cw, y + ch], fill="#1a73e8", width=3)
        elif kind in ("ListItem", "TreeItem", "MenuItem", "DataItem"):
            if c["selected"]:
                d.rectangle(box, fill="#d2e3fc")
            elif kind == "MenuItem":
                d.rectangle(box, fill="#f8f9fa", outline="#dadce0")
            d.text((x + 8, y + 7), label, font=plain, fill="#202020")
        else:
            d.rectangle(box, outline="#bdbdbd")
            d.text((x + 6, y + 7), label, font=plain, fill="#202020")
    image.save(target, "JPEG", quality=85)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
