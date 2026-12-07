"""Generate Bigger Pastures Nexus art in the Feather Value detail style."""

from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
import pathlib
import random

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "dist" / "nexus"
OUT.mkdir(parents=True, exist_ok=True)
BG = ROOT / "MelvorTown" / "art" / "bg-tier1.png"

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_SEMI = r"C:\Windows\Fonts\segoeui.ttf"

GOLD = (232, 194, 106)
GOLD_SOFT = (201, 160, 86)
CREAM = (242, 236, 224)
MUTED = (196, 188, 176)
DIM = (150, 142, 130)
BORDER = (94, 69, 40)
BORDER_SOFT = (70, 53, 33)
PANEL = (18, 15, 11)
PANEL_2 = (28, 23, 17)


def font(path, size):
    return ImageFont.truetype(path, size)


def background(size, stars=160):
    w, h = size
    base = Image.open(BG).convert("L")
    scale = max(w / base.width, h / base.height)
    base = base.resize((int(base.width * scale) + 1, int(base.height * scale) + 1),
                       Image.LANCZOS)
    left = (base.width - w) // 2
    top = (base.height - h) // 2
    base = base.crop((left, top, left + w, top + h)).filter(
        ImageFilter.GaussianBlur(max(8, h // 80)))
    base = ImageOps.colorize(base, black=(5, 4, 3), white=(44, 33, 20)).convert("RGB")
    base = Image.blend(base, Image.new("RGB", size, (10, 8, 6)), 0.82)

    rad = Image.radial_gradient("L").resize((w, h), Image.LANCZOS)
    black = Image.new("RGB", size, (0, 0, 0))
    base = Image.composite(black, base, rad.point(lambda v: int(v * 0.68)))

    glow = Image.new("RGBA", size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    cx, cy = w // 2, int(h * 0.36)
    for r, a in [(int(h * 0.62), 18), (int(h * 0.38), 16), (int(h * 0.22), 12)]:
        gd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(196, 126, 58, a))
    glow = glow.filter(ImageFilter.GaussianBlur(max(10, h // 9)))
    base = Image.alpha_composite(base.convert("RGBA"), glow)

    detail = Image.new("RGBA", size, (0, 0, 0, 0))
    dd = ImageDraw.Draw(detail)
    random.seed(31)
    for _ in range(stars):
        x = random.randrange(w)
        y = random.randrange(h)
        a = random.randint(8, 52)
        r = random.choice([0, 0, 0, 1, 1, 2])
        dd.ellipse([x - r, y - r, x + r, y + r], fill=(242, 236, 224, a))
    return Image.alpha_composite(base, detail).convert("RGBA")


def draw_border(im, inset=24):
    d = ImageDraw.Draw(im)
    d.rectangle([inset, inset, im.width - inset - 1, im.height - inset - 1],
                outline=BORDER, width=max(1, inset // 12))


def overline(d, cx, y, size, text):
    f = font(FONT_SEMI, size)
    tw = d.textlength(text, font=f)
    d.text((cx, y), text, font=f, fill=GOLD_SOFT, anchor="ma")
    line_y = y + size * 0.55
    gap = size * 1.6
    diamond = max(2, int(size * 0.22))
    for x1, x2 in ((cx - tw / 2 - gap - size * 8, cx - tw / 2 - gap),
                   (cx + tw / 2 + gap, cx + tw / 2 + gap + size * 8)):
        d.line([x1, line_y, x2, line_y], fill=BORDER, width=max(1, size // 14))
    for x in (cx - tw / 2 - gap - diamond, cx + tw / 2 + gap + diamond):
        d.polygon([(x, line_y - diamond), (x + diamond, line_y),
                   (x, line_y + diamond), (x - diamond, line_y)],
                  outline=BORDER, width=max(1, size // 20))


def two_tone_title(d, cx, y, left, right, size, left_fill=CREAM, right_fill=GOLD):
    f = font(FONT_BOLD, size)
    tracking = -max(1, size // 50)
    total = sum(d.textlength(ch, font=f) + tracking for ch in left + right) - tracking
    x = cx - total / 2
    for ch in left:
        d.text((x, y), ch, font=f, fill=left_fill)
        x += d.textlength(ch, font=f) + tracking
    for ch in right:
        d.text((x, y), ch, font=f, fill=right_fill)
        x += d.textlength(ch, font=f) + tracking


def option_box(d, x, y, w, h, label, sub, highlighted=False, s=1.0):
    radius = int(12 * s)
    fill = (34, 27, 18) if highlighted else PANEL_2
    outline = GOLD if highlighted else BORDER_SOFT
    width = max(2, int(2 * s))
    d.rounded_rectangle([x, y, x + w, y + h], radius=radius, fill=fill,
                        outline=outline, width=width)

    label_font = font(FONT_BOLD, int(34 * s))
    sub_font = font(FONT_SEMI, int(15 * s))
    d.text((x + w / 2, y + h * 0.40), label, font=label_font,
           fill=GOLD if highlighted else CREAM, anchor="mm")
    if sub:
        d.text((x + w / 2, y + h * 0.74), sub, font=sub_font,
               fill=GOLD_SOFT if highlighted else DIM, anchor="mm")


def pill(d, x, y, w, h, text, kind, s=1.0):
    d.rounded_rectangle([x, y, x + w, y + h], radius=int(h / 2),
                        fill=PANEL_2, outline=BORDER_SOFT, width=max(1, int(1.5 * s)))

    cx, cy = x + int(26 * s), y + h / 2
    r = int(9 * s)
    if kind == "dot":
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD_SOFT,
                  width=max(2, int(2 * s)))
        d.ellipse([cx - r * 0.42, cy - r * 0.42, cx + r * 0.42, cy + r * 0.42],
                  fill=GOLD)
    elif kind == "square":
        d.rounded_rectangle([cx - r, cy - r, cx + r, cy + r], radius=int(3 * s),
                            outline=GOLD_SOFT, width=max(2, int(2 * s)))
        d.line([cx - r * 0.4, cy, cx + r * 0.4, cy], fill=GOLD_SOFT,
               width=max(2, int(2 * s)))
    else:
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD_SOFT,
                  width=max(2, int(2 * s)))
        d.line([cx - r * 0.5, cy, cx - r * 0.1, cy + r * 0.4, cx + r * 0.55, cy - r * 0.45],
               fill=GOLD, width=max(2, int(2 * s)), joint="curve")

    d.text((cx + int(20 * s), cy), text, font=font(FONT_SEMI, int(18 * s)),
           fill=MUTED, anchor="lm")


def feature_card(im, x, y, w, h, s=1.0, compact=False):
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([x, y, x + w, y + h], radius=int(16 * s),
                        fill=(*PANEL, 238), outline=BORDER, width=max(2, int(2 * s)))

    left = x + int(48 * s)
    d.text((left, y + h * 0.33), "Animal limit",
           font=font(FONT_BOLD, int((40 if not compact else 34) * s)),
           fill=CREAM, anchor="lm")
    d.text((left, y + h * 0.66), "Per Ranching enclosure",
           font=font(FONT_SEMI, int(20 * s)), fill=MUTED, anchor="lm")

    right = x + w - int(48 * s)
    d.text((right, y + h * 0.31), "2x to 5x",
           font=font(FONT_BOLD, int((58 if not compact else 48) * s)),
           fill=GOLD, anchor="rm")
    d.text((right, y + h * 0.66), "choose in Mod Viewer",
           font=font(FONT_SEMI, int(18 * s)), fill=GOLD_SOFT, anchor="rm")

    mid = x + int(w * 0.64)
    d.line([mid, y + h * 0.22, mid, y + h * 0.78], fill=BORDER_SOFT,
           width=max(1, int(1.5 * s)))


def draw_cow(d, cx, base, h, lw):
    w = h * 1.55
    left = cx - w / 2
    top = base - h
    body = (242, 236, 224)
    shade = (201, 176, 138)
    pink = (224, 150, 146)
    outline = (58, 40, 26)

    for fx in (0.29, 0.41, 0.63, 0.75):
        d.rounded_rectangle([left + fx * w, top + 0.60 * h,
                             left + (fx + 0.07) * w, top + 0.94 * h],
                            radius=h * 0.025, fill=body, outline=outline, width=lw)

    d.ellipse([left + 0.15 * w, top + 0.28 * h, left + 0.92 * w, top + 0.72 * h],
              fill=body, outline=outline, width=lw)
    d.ellipse([left + 0.00 * w, top + 0.18 * h, left + 0.30 * w, top + 0.56 * h],
              fill=body, outline=outline, width=lw)
    d.ellipse([left - 0.01 * w, top + 0.37 * h, left + 0.16 * w, top + 0.51 * h],
              fill=pink, outline=outline, width=lw)

    d.ellipse([left + 0.20 * w, top + 0.39 * h, left + 0.36 * w, top + 0.55 * h],
              fill=shade, outline=outline, width=lw)
    d.ellipse([left + 0.48 * w, top + 0.33 * h, left + 0.62 * w, top + 0.46 * h],
              fill=shade, outline=outline, width=lw)
    d.ellipse([left + 0.69 * w, top + 0.50 * h, left + 0.82 * w, top + 0.62 * h],
              fill=shade, outline=outline, width=lw)

    d.line([left + 0.06 * w, top + 0.21 * h, left + 0.13 * w, top + 0.10 * h],
           fill=outline, width=int(lw * 1.4))
    d.line([left + 0.22 * w, top + 0.18 * h, left + 0.18 * w, top + 0.07 * h],
           fill=outline, width=int(lw * 1.4))
    d.line([left + 0.90 * w, top + 0.38 * h, left + 0.97 * w, top + 0.50 * h,
            left + 0.93 * w, top + 0.58 * h],
           fill=outline, width=int(lw * 1.4), joint="curve")


def draw_pig(d, cx, base, h, lw):
    w = h * 1.35
    left = cx - w / 2
    top = base - h
    body = (226, 142, 140)
    dark = (190, 106, 106)
    outline = (70, 42, 30)

    for fx in (0.28, 0.40, 0.63, 0.75):
        d.rounded_rectangle([left + fx * w, top + 0.62 * h,
                             left + (fx + 0.08) * w, top + 0.94 * h],
                            radius=h * 0.025, fill=body, outline=outline, width=lw)

    d.ellipse([left + 0.14 * w, top + 0.32 * h, left + 0.92 * w, top + 0.78 * h],
              fill=body, outline=outline, width=lw)
    d.ellipse([left + 0.00 * w, top + 0.24 * h, left + 0.34 * w, top + 0.68 * h],
              fill=body, outline=outline, width=lw)
    d.ellipse([left - 0.02 * w, top + 0.46 * h, left + 0.15 * w, top + 0.60 * h],
              fill=dark, outline=outline, width=lw)

    d.polygon([(left + 0.08 * w, top + 0.28 * h),
               (left + 0.17 * w, top + 0.12 * h),
               (left + 0.25 * w, top + 0.30 * h)],
              fill=body, outline=outline)
    d.polygon([(left + 0.22 * w, top + 0.26 * h),
               (left + 0.33 * w, top + 0.13 * h),
               (left + 0.37 * w, top + 0.32 * h)],
              fill=body, outline=outline)

    d.ellipse([left + 0.03 * w, top + 0.32 * h, left + 0.08 * w, top + 0.38 * h],
              fill=outline)
    d.ellipse([left + 0.12 * w, top + 0.32 * h, left + 0.17 * w, top + 0.38 * h],
              fill=outline)
    d.arc([left + 0.88 * w, top + 0.32 * h, left + 1.00 * w, top + 0.48 * h],
          300, 120, fill=outline, width=int(lw * 1.4))


def draw_bee(d, cx, base, h, lw):
    w = h * 1.15
    left = cx - w / 2
    top = base - h
    gold = (232, 194, 106)
    dark = (70, 46, 28)
    wing = (242, 236, 224, 165)
    wing_edge = (94, 69, 40, 190)

    d.ellipse([left + 0.38 * w, top - 0.34 * h, left + 1.02 * w, top + 0.30 * h],
              fill=wing, outline=wing_edge, width=max(1, int(lw * 0.8)))
    d.ellipse([left + 0.66 * w, top - 0.28 * h, left + 1.30 * w, top + 0.34 * h],
              fill=wing, outline=wing_edge, width=max(1, int(lw * 0.8)))

    d.ellipse([left + 0.16 * w, top + 0.24 * h, left + 0.82 * w, top + 0.78 * h],
              fill=gold, outline=dark, width=lw)
    d.arc([left + 0.34 * w, top + 0.20 * h, left + 0.48 * w, top + 0.82 * h],
          250, 110, fill=dark, width=int(lw * 1.8))
    d.arc([left + 0.52 * w, top + 0.20 * h, left + 0.66 * w, top + 0.82 * h],
          250, 110, fill=dark, width=int(lw * 1.8))
    d.ellipse([left + 0.04 * w, top + 0.34 * h, left + 0.22 * w, top + 0.58 * h],
              fill=dark)
    d.line([left + 0.10 * w, top + 0.34 * h, left + 0.05 * w, top + 0.20 * h],
           fill=dark, width=int(lw * 1.2))
    d.line([left + 0.16 * w, top + 0.34 * h, left + 0.22 * w, top + 0.20 * h],
           fill=dark, width=int(lw * 1.2))


ANIMALS = ROOT / "BiggerPastures" / "docs" / "game-animals"


def game_animal(name):
    im = Image.open(ANIMALS / f"{name}.png").convert("RGBA")
    bbox = im.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox()
    return im.crop(bbox) if bbox else im


def fit(im, max_w, max_h):
    scale = min(max_w / im.width, max_h / im.height)
    return im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))),
                     Image.LANCZOS)


def animal_cluster(im, cx, baseline, height):
    height = max(20, int(height))

    def put(name, x, base, target_h):
        art = fit(game_animal(name), target_h * 1.8, target_h)
        im.alpha_composite(art, (int(x - art.width / 2), int(base - art.height)))

    # Back row, then the main herd, then the bees above.
    put("cow", cx - height * 1.95, baseline - height * 0.02, height * 0.52)
    put("sheep", cx - height * 1.15, baseline - height * 0.03, height * 0.46)
    put("sheep", cx + height * 0.55, baseline - height * 0.03, height * 0.46)
    put("pig", cx + height * 1.95, baseline - height * 0.02, height * 0.46)

    put("cow", cx - height * 1.45, baseline, height * 0.66)
    put("cow", cx - height * 0.65, baseline, height * 0.68)
    put("sheep", cx + height * 0.15, baseline, height * 0.60)
    put("pig", cx + height * 0.95, baseline, height * 0.54)
    put("pig", cx + height * 1.75, baseline, height * 0.54)

    put("bee", cx - height * 1.55, baseline - height * 0.72, height * 0.30)
    put("bee", cx - height * 0.75, baseline - height * 0.88, height * 0.28)
    put("bee", cx, baseline - height * 0.66, height * 0.26)
    put("bee", cx + height * 0.72, baseline - height * 0.86, height * 0.28)
    put("bee", cx + height * 1.45, baseline - height * 0.70, height * 0.26)


def build_card(w, h, compact=False, path=None):
    im = background((w, h))
    s = h / 720
    draw_border(im, max(12, int(18 * s)))
    d = ImageDraw.Draw(im)

    overline(d, w / 2, int(26 * s), int(14 * s), "MELVOR IDLE 2  |  RANCHING")
    two_tone_title(d, w / 2, int(48 * s), "Bigger ", "Pastures", int(78 * s))
    d.text((w / 2, int(140 * s)), "More animals in every Ranching enclosure.",
           font=font(FONT_SEMI, int(25 * s)), fill=MUTED, anchor="ma")

    card_x = int(120 * s)
    card_w = w - card_x * 2
    card_y = int(205 * s)
    card_h = int((150 if compact else 176) * s)
    feature_card(im, card_x, card_y, card_w, card_h, s, compact)
    animal_cluster(im, card_x + card_w * 0.44,
                   card_y + card_h - 12 * s, 84 * s)

    box_w = int(142 * s)
    box_h = int(84 * s)
    gap = int(26 * s)
    total = box_w * 4 + gap * 3
    start = (w - total) / 2
    box_y = card_y + card_h + int(44 * s)
    options = [("2x", "default", True), ("3x", "", False),
               ("4x", "", False), ("5x", "", False)]
    for i, (label, sub, highlight) in enumerate(options):
        option_box(d, start + i * (box_w + gap), box_y, box_w, box_h,
                   label, sub, highlight, s)

    chips_y = box_y + box_h + int(44 * s)
    chip_h = int(44 * s)
    chip_w = int(196 * s)
    chip_gap = int(18 * s)
    total_w = chip_w * 3 + chip_gap * 2
    chip_x = (w - total_w) / 2
    for i, (text, kind) in enumerate([("Default 2x", "dot"),
                                      ("Mod Viewer setting", "square"),
                                      ("Applies live", "check")]):
        pill(d, chip_x + i * (chip_w + chip_gap), chips_y, chip_w, chip_h,
             text, kind, s)

    footer_y = h - int(30 * s)
    d.text((int(34 * s), footer_y), "REQUIRES MELVOR MOD LOADER 0.2.0+",
           font=font(FONT_SEMI, int(13 * s)), fill=DIM, anchor="lm")
    d.text((w - int(34 * s), footer_y), "3AMLATTE",
           font=font(FONT_SEMI, int(13 * s)), fill=DIM, anchor="rm")

    if path:
        im.convert("RGB").save(path, quality=95)
    return im


def build_header(w=2800, h=800, path=None):
    im = background((w, h), stars=230)
    draw_border(im, 22)
    d = ImageDraw.Draw(im)

    overline(d, w / 2, 44, 24, "MELVOR IDLE 2  |  RANCHING")
    two_tone_title(d, w / 2, 78, "Bigger ", "Pastures", 128)
    d.text((w / 2, 252), "More animals in every Ranching enclosure. Choose 2x, 3x, 4x or 5x.",
           font=font(FONT_SEMI, 34), fill=MUTED, anchor="ma")

    card_x = 320
    card_w = w - card_x * 2
    feature_card(im, card_x, 322, card_w, 160, s=1.55, compact=True)
    animal_cluster(im, card_x + card_w * 0.44, 468, 110)

    box_w, box_h, gap = 230, 92, 28
    total = box_w * 4 + gap * 3
    start = (w - total) / 2
    box_y = 520
    options = [("2x", "default", True), ("3x", "", False),
               ("4x", "", False), ("5x", "", False)]
    for i, (label, sub, highlight) in enumerate(options):
        option_box(d, start + i * (box_w + gap), box_y, box_w, box_h,
                   label, sub, highlight, 1.55)

    if path:
        im.convert("RGB").save(path, quality=92)
    return im


card = build_card(1280, 720)
card.convert("RGB").save(OUT / "BiggerPastures-thumbnail.png")
card.resize((640, 360), Image.LANCZOS).convert("RGB").save(
    OUT / "BiggerPastures-thumbnail-640.jpg", quality=92)

banner = build_card(1920, 1080)
banner.convert("RGB").save(OUT / "BiggerPastures-banner.png")

header = build_header()
header.convert("RGB").save(OUT / "BiggerPastures-header-2800x800.jpg", quality=92)
header.resize((1400, 400), Image.LANCZOS).convert("RGB").save(
    OUT / "BiggerPastures-header-1400x400.png")

print("generated")
