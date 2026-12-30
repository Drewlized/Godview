# One picture job inside GIMP 3. This text never changes: the job comes as JSON in GODVIEW_JOB and is checked again here.
# It reads "in.<type>" and writes "out.<type>", "before.png", "after.png" and "facts.json" in one private folder.
import json, os, re, textwrap, traceback
import gi
gi.require_version('Gimp', '3.0')
gi.require_version('Gegl', '0.4')
from gi.repository import Gimp, Gegl, Gio

KINDS = ('RemoveBackground', 'CropSquare', 'CropWide', 'ResizeWidth', 'RotateLeft', 'RotateRight', 'RotateHalf', 'FlipSideways',
         'FlipUpsideDown', 'Brighter', 'Darker', 'MoreContrast', 'LessContrast', 'BlackAndWhite', 'Blur', 'Sharpen',
         'TitleTop', 'TitleBottom', 'SaveAs')
TYPES = ('png', 'jpg', 'webp')
LARGEST = 100_000_000


class Refused(Exception):
    pass


def file(folder, name):
    return Gio.File.new_for_path(os.path.join(folder, name))


def load(where):
    image = Gimp.file_load(Gimp.RunMode.NONINTERACTIVE, where)
    if image is None:
        raise Refused('unreadable')
    if len(image.get_layers()) != 1:
        raise Refused('frames')
    if image.get_width() * image.get_height() > LARGEST:
        raise Refused('large')
    image.undo_disable()
    # A phone notes in the file which way is up. The new file has the picture itself turned.
    image.policy_rotate(False)
    if image.get_base_type() != Gimp.ImageBaseType.RGB:
        image.convert_rgb()
    if image.get_color_profile() is not None:
        image.convert_color_profile(Gimp.ColorProfile.new_rgb_srgb(), Gimp.ColorRenderingIntent.RELATIVE_COLORIMETRIC, True)
    return image, image.get_layers()[0]


def export(image, where, kind):
    call = Gimp.get_pdb().lookup_procedure({'png': 'file-png-export', 'jpg': 'file-jpeg-export', 'webp': 'file-webp-export'}[kind])
    config = call.create_config()
    known = {p.name for p in call.get_arguments()}
    values = {'run-mode': Gimp.RunMode.NONINTERACTIVE, 'image': image, 'file': where, 'include-thumbnail': False}
    values.update({'jpg': {'quality': 0.93}, 'webp': {'quality': 93.0}, 'png': {'compression': 6}}[kind])
    for name, value in values.items():
        if name in known:
            config.set_property(name, value)
    if call.run(config).index(0) != Gimp.PDBStatusType.SUCCESS:
        raise RuntimeError('export')


def eight_bits(image):
    if image.get_precision() != Gimp.Precision.U8_NON_LINEAR:
        image.convert_precision(Gimp.Precision.U8_NON_LINEAR)


def small(image, where):
    copy = image.duplicate()
    w, h = copy.get_width(), copy.get_height()
    if max(w, h) > 1024:
        copy.scale(max(1, round(w * 1024 / max(w, h))), max(1, round(h * 1024 / max(w, h))))
    eight_bits(copy)
    export(copy, where, 'png')
    copy.delete()


def effect(layer, name, **values):
    f = Gimp.DrawableFilter.new(layer, name, '')
    config = f.get_config()
    for key, value in values.items():
        config.set_property(key.replace('_', '-'), value)
    f.update()
    layer.merge_filter(f)


def crop(image, layer, across, down):
    w, h = image.get_width(), image.get_height()
    nw, nh = min(w, h * across // down), min(h, w * down // across)
    if nw < 1 or nh < 1:
        raise Refused('small')
    image.crop(nw, nh, (w - nw) // 2, (h - nh) // 2)


def remove_background(image, layer):
    """Only for an even background: nearly the whole edge of the picture has to have one colour."""
    w, h = image.get_width(), image.get_height()
    if w < 16 or h < 16:
        raise Refused('small')
    if not layer.has_alpha():
        layer.add_alpha()
    data = layer.get_buffer()
    points = []

    def strip(x, y, sw, sh):
        raw = bytes(data.get(Gegl.Rectangle.new(x, y, sw, sh), 1.0, "R'G'B'A u8", Gegl.AbyssPolicy.CLAMP))
        count = sw * sh
        for i in range(0, count, max(1, count // 400)):
            points.append((x + i % sw, y + i // sw, raw[4 * i:4 * i + 4]))
    inset = max(1, min(w, h) // 200)
    strip(0, inset, w, 1), strip(0, h - 1 - inset, w, 1), strip(inset, 0, 1, h), strip(w - 1 - inset, 0, 1, h)
    if sum(p[2][3] < 128 for p in points) > len(points) * 0.3:
        raise Refused('already')
    colour = [sorted(p[2][c] for p in points)[len(points) // 2] for c in range(3)]
    near = [p for p in points if max(abs(p[2][c] - colour[c]) for c in range(3)) <= 20]
    # A person may stand on the bottom edge. More than that is a scene, not an even background.
    if len(near) < len(points) * 0.75:
        raise Refused('uneven')
    Gimp.context_set_antialias(True)
    Gimp.context_set_feather(False)
    Gimp.context_set_sample_merged(False)
    Gimp.context_set_sample_transparent(False)
    Gimp.context_set_sample_criterion(Gimp.SelectCriterion.COMPOSITE)
    Gimp.context_set_sample_threshold(0.11)
    Gimp.Selection.none(image)
    seeds = 0
    for x, y, _ in near:
        if Gimp.Selection.value(image, x, y) < 128:
            image.select_contiguous_color(Gimp.ChannelOps.ADD, layer, x, y)
            seeds += 1
            if seeds >= 40:
                break
    flood = Gimp.Selection.save(image)
    # The outermost pixels are a mix with the old background. Taking its colour out leaves no pale or dark rim.
    Gimp.Selection.grow(image, 2)
    image.select_item(Gimp.ChannelOps.SUBTRACT, flood)
    if not Gimp.Selection.is_empty(image):
        old = Gegl.Color.new('black')
        old.set_rgba(*(_linear(c / 255) for c in colour), 1.0)
        effect(layer, 'gegl:color-to-alpha', color=old, transparency_threshold=0.0, opacity_threshold=0.6)
    image.select_item(Gimp.ChannelOps.REPLACE, flood)
    layer.edit_clear()
    Gimp.Selection.none(image)
    image.remove_channel(flood)


def _linear(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def title(image, layer, text, top):
    """White letters on a dark band across the picture, so they can be read on anything."""
    w, h = image.get_width(), image.get_height()
    if w < 64 or h < 64:
        raise Refused('small')
    font = next((f for f in (Gimp.Font.get_by_name(n) for n in ('Segoe UI Bold', 'Sans-serif Bold', 'DejaVu Sans Bold', 'Sans-serif')) if f), None) or Gimp.context_get_font()
    best, size = None, 0.0
    for lines in range(1, 5):
        wrapped = textwrap.wrap(text, max(1, -(-len(text) // lines)) + (0 if lines == 1 else 4), break_long_words=False)
        trial = Gimp.TextLayer.new(image, '\n'.join(wrapped), font, 100.0, Gimp.Unit.pixel())
        fits = min(h * 0.09, w * 0.12, 90.0 * w / max(1, trial.get_width()), 26.0 * h / max(1, trial.get_height()))
        trial.delete()
        if fits > size * 1.3:
            best, size = '\n'.join(wrapped), fits
    if size < 8:
        raise Refused('small')
    words = Gimp.TextLayer.new(image, best, font, size, Gimp.Unit.pixel())
    image.insert_layer(words, None, 0)
    words.set_justification(Gimp.TextJustification.CENTER)
    words.set_color(Gegl.Color.new('white'))
    gap = max(3, round(size * 0.4))
    tall = words.get_height() + 2 * gap
    y = 0 if top else h - tall
    # Mixed in linear light, so 85 percent still lets the picture through and is dark enough even on white.
    band = Gimp.Layer.new(image, 'band', w, tall, Gimp.ImageType.RGBA_IMAGE, 85.0, Gimp.LayerMode.NORMAL)
    image.insert_layer(band, None, 1)
    band.set_offsets(0, y)
    Gimp.context_set_foreground(Gegl.Color.new('black'))
    band.fill(Gimp.FillType.FOREGROUND)
    words.set_offsets((w - words.get_width()) // 2, y + gap)
    image.merge_visible_layers(Gimp.MergeType.CLIP_TO_IMAGE)
    return {'bandTop': y / h, 'bandTall': tall / h}


def change(image, layer, kind, amount, text):
    w, h = image.get_width(), image.get_height()
    long = max(w, h)
    share = (amount or 30) / 100
    if kind == 'RemoveBackground':
        remove_background(image, layer)
    elif kind == 'CropSquare':
        crop(image, layer, 1, 1)
    elif kind == 'CropWide':
        crop(image, layer, 16, 9)
    elif kind == 'ResizeWidth':
        tall = max(1, round(h * amount / w))
        if amount * tall > LARGEST:
            raise Refused('large')
        Gimp.context_set_interpolation(Gimp.InterpolationType.NOHALO if amount < w else Gimp.InterpolationType.CUBIC)
        image.scale(int(amount), tall)
    elif kind == 'RotateLeft':
        image.rotate(Gimp.RotationType.DEGREES270)
    elif kind == 'RotateRight':
        image.rotate(Gimp.RotationType.DEGREES90)
    elif kind == 'RotateHalf':
        image.rotate(Gimp.RotationType.DEGREES180)
    elif kind == 'FlipSideways':
        image.flip(Gimp.OrientationType.HORIZONTAL)
    elif kind == 'FlipUpsideDown':
        image.flip(Gimp.OrientationType.VERTICAL)
    elif kind in ('Brighter', 'Darker'):
        # The middle tones move. Black stays black and white stays white, so nothing burns out.
        gamma = 1 + 1.5 * share
        layer.levels(Gimp.HistogramChannel.VALUE, 0.0, 1.0, True, gamma if kind == 'Brighter' else 1 / gamma, 0.0, 1.0, True)
    elif kind == 'MoreContrast':
        # A soft S: shadows a little deeper, lights a little lighter, and the ends stay where they are.
        bend = 0.2 * share
        layer.curves_spline(Gimp.HistogramChannel.VALUE, [0.0, 0.0, 0.25, 0.25 - bend, 0.75, 0.75 + bend, 1.0, 1.0])
    elif kind == 'LessContrast':
        layer.levels(Gimp.HistogramChannel.VALUE, 0.0, 1.0, True, 1.0, 0.4 * share, 1 - 0.4 * share, True)
    elif kind == 'BlackAndWhite':
        layer.desaturate(Gimp.DesaturateMode.LUMINANCE)
    elif kind == 'Blur':
        r = max(1.0, long * 0.02 * share)
        effect(layer, 'gegl:gaussian-blur', std_dev_x=r, std_dev_y=r)
    elif kind == 'Sharpen':
        effect(layer, 'gegl:unsharp-mask', std_dev=max(1.0, long * 0.001), scale=2.5 * share)
    elif kind in ('TitleTop', 'TitleBottom'):
        return title(image, layer, text, kind == 'TitleTop')
    return {}


def main():
    job = json.loads(os.environ['GODVIEW_JOB'])
    folder, kind, source, to = os.path.abspath(job['folder']), job['kind'], job['source'], job['format']
    amount, text = float(job['amount']), str(job['text'])
    facts = {'problem': 'failed'}
    try:
        if kind not in KINDS or to not in TYPES or source not in TYPES + ('gif', 'bmp'):
            raise ValueError('job')
        if not (amount == 0 or (16 <= amount <= 10000 if kind == 'ResizeWidth' else 1 <= amount <= 100)) or (kind == 'ResizeWidth' and amount == 0):
            raise ValueError('amount')
        if len(text) > 120 or re.search(r'[\x00-\x1f\x7f]', text) or (kind.startswith('Title') and not text.strip()):
            raise ValueError('text')
        image, layer = load(file(folder, 'in.' + source))
        small(image, file(folder, 'before.png'))
        facts = {'problem': '', 'fromWidth': image.get_width(), 'fromHeight': image.get_height()}
        facts.update(change(image, layer, kind, amount, text))
        layer = image.get_layers()[0]
        layer.resize_to_image_size()
        if to == 'jpg' and layer.has_alpha():
            Gimp.context_set_background(Gegl.Color.new('white'))
            image.flatten()
        # Eight bits a channel is what every other program expects.
        eight_bits(image)
        facts['width'], facts['height'] = image.get_width(), image.get_height()
        export(image, file(folder, 'out.' + to), to)
        image.delete()
        # What gets looked at is the finished file, read back.
        done, _ = load(file(folder, 'out.' + to))
        small(done, file(folder, 'after.png'))
    except Refused as why:
        facts = {'problem': str(why)}
    except Exception:
        facts = {'problem': 'failed', 'detail': traceback.format_exc()[-1500:]}
    with open(os.path.join(folder, 'facts.json'), 'x', encoding='utf-8') as out:
        json.dump(facts, out)


main()
