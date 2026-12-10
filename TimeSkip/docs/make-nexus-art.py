"""Generate Time Skip Nexus art in the same detail-card style as the other 3am mods."""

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
    d.rounded_rectangle([x, y, x + w, y + h], radius=radius, fill=fill,
                        outline=outline, width=max(2, int(2 * s)))
    d.text((x + w / 2, y + h * 0.40), label, font=font(FONT_BOLD, int(34 * s)),
           fill=GOLD if highlighted else CREAM, anchor="mm")
    if sub:
        d.text((x + w / 2, y + h * 0.74), sub, font=font(FONT_SEMI, int(15 * s)),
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


def hourglass(im, cx, cy, h, s=1.0):
    w = h * 0.62
    left = cx - w / 2
    top = cy - h / 2
    layer = Image.new("RGBA", (int(w * 4), int(h * 4)), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    u = 4

    def p(x, y):
        return (x * w * u, y * h * u)

    # Soft glow behind the glass.
    gx, gy = w * u / 2, h * u / 2
    for r, a in [(w * u * 0.75, 35), (w * u * 0.5, 28)]:
        d.ellipse([gx - r, gy - r, gx + r, gy + r], fill=(232, 194, 106, a))

    # Frame and sand.
    d.polygon([p(0.05, 0.03), p(0.95, 0.03), p(0.95, 0.12), p(0.05, 0.12)],
              fill=(*GOLD, 235), outline=(*BORDER, 255))
    d.polygon([p(0.05, 0.88), p(0.95, 0.88), p(0.95, 0.97), p(0.05, 0.97)],
              fill=(*GOLD, 235), outline=(*BORDER, 255))
    d.polygon([p(0.16, 0.12), p(0.84, 0.12), p(0.53, 0.47), p(0.47, 0.47)],
              outline=(*GOLD_SOFT, 220), width=max(2, int(2 * s * u)))
    d.polygon([p(0.47, 0.53), p(0.53, 0.53), p(0.84, 0.88), p(0.16, 0.88)],
              outline=(*GOLD_SOFT, 220), width=max(2, int(2 * s * u)))
    d.polygon([p(0.24, 0.17), p(0.76, 0.17), p(0.52, 0.45), p(0.48, 0.45)],
              fill=(*GOLD, 190))
    d.polygon([p(0.50, 0.60), p(0.58, 0.80), p(0.42, 0.80)],
              fill=(*GOLD, 210))

    # Few grains falling.
    gd = ImageDraw.Draw(layer)
    for i, frac in enumerate((0.56, 0.64, 0.73)):
        r = max(1, int(1.4 * s * u))
        gx2 = w * u * (0.50 + (i - 1) * 0.05)
        gy2 = h * u * frac
        gd.ellipse([gx2 - r, gy2 - r, gx2 + r, gy2 + r], fill=(*GOLD, 210))

    layer = layer.resize((int(w), int(h)), Image.LANCZOS)
    im.alpha_composite(layer, (int(cx - w / 2), int(cy - h / 2)))


def feature_card(im, x, y, w, h, s=1.0):
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([x, y, x + w, y + h], radius=int(16 * s),
                        fill=(18, 15, 11, 238), outline=BORDER, width=max(2, int(2 * s)))

    left = x + int(48 * s)
    d.text((left, y + h * 0.24), "Offline skip",
           font=font(FONT_BOLD, int(40 * s)), fill=CREAM, anchor="lm")
    d.text((left, y + h * 0.44), "Choose 1 hour to 7 days",
           font=font(FONT_SEMI, int(20 * s)), fill=MUTED, anchor="lm")

    right = x + w - int(48 * s)
    d.text((right, y + h * 0.22), "1h to 7d",
           font=font(FONT_BOLD, int(58 * s)), fill=GOLD, anchor="rm")
    d.text((right, y + h * 0.44), "then keep playing",
           font=font(FONT_SEMI, int(18 * s)), fill=GOLD_SOFT, anchor="rm")

    divider = x + int(w * 0.62)
    d.line([divider, y + h * 0.14, divider, y + h * 0.50], fill=BORDER_SOFT,
           width=max(1, int(1.5 * s)))

    hourglass(im, x + w * 0.44, y + h - int(52 * s), int(120 * s), s)


def build_card(w, h, path=None):
    im = background((w, h))
    s = h / 720
    draw_border(im, max(12, int(18 * s)))
    d = ImageDraw.Draw(im)

    overline(d, w / 2, int(26 * s), int(14 * s), "MELVOR IDLE 2  |  OFFLINE")
    two_tone_title(d, w / 2, int(48 * s), "Time ", "Skip", int(78 * s))
    d.text((w / 2, int(140 * s)), "Jump forward without waiting.",
           font=font(FONT_SEMI, int(25 * s)), fill=MUTED, anchor="ma")

    card_x = int(120 * s)
    card_w = w - card_x * 2
    card_y = int(205 * s)
    card_h = int(230 * s)
    feature_card(im, card_x, card_y, card_w, card_h, s)

    box_w = int(142 * s)
    box_h = int(84 * s)
    gap = int(26 * s)
    total = box_w * 4 + gap * 3
    start = (w - total) / 2
    box_y = card_y + card_h + int(44 * s)
    options = [("1h", "quick", False), ("6h", "half day", False),
               ("24h", "default", True), ("7d", "full week", False)]
    for i, (label, sub, highlight) in enumerate(options):
        option_box(d, start + i * (box_w + gap), box_y, box_w, box_h,
                   label, sub, highlight, s)

    chips_y = box_y + box_h + int(44 * s)
    chip_h = int(44 * s)
    chip_w = int(240 * s)
    chip_gap = int(18 * s)
    total_w = chip_w * 3 + chip_gap * 2
    chip_x = (w - total_w) / 2
    for i, (text, kind) in enumerate([("Simulates offline progress", "dot"),
                                      ("Normal offline summary", "square"),
                                      ("F4 or Mod Viewer", "check")]):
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

    overline(d, w / 2, 44, 24, "MELVOR IDLE 2  |  OFFLINE")
    two_tone_title(d, w / 2, 78, "Time ", "Skip", 128)
    d.text((w / 2, 252), "Jump forward without waiting. Choose 1 hour up to 7 days.",
           font=font(FONT_SEMI, 34), fill=MUTED, anchor="ma")

    card_x = 320
    card_w = w - card_x * 2
    feature_card(im, card_x, 310, card_w, 270, 1.55)

    box_w, box_h, gap = 230, 92, 28
    total = box_w * 4 + gap * 3
    start = (w - total) / 2
    box_y = 620
    options = [("1h", "quick", False), ("6h", "half day", False),
               ("24h", "default", True), ("7d", "full week", False)]
    for i, (label, sub, highlight) in enumerate(options):
        option_box(d, start + i * (box_w + gap), box_y, box_w, box_h,
                   label, sub, highlight, 1.55)

    if path:
        im.convert("RGB").save(path, quality=92)
    return im


card = build_card(1280, 720)
card.convert("RGB").save(OUT / "TimeSkip-thumbnail.png")
card.resize((640, 360), Image.LANCZOS).convert("RGB").save(
    OUT / "TimeSkip-thumbnail-640.jpg", quality=92)

banner = build_card(1920, 1080)
banner.convert("RGB").save(OUT / "TimeSkip-banner.png")

header = build_header()
header.convert("RGB").save(OUT / "TimeSkip-header-2800x800.jpg", quality=92)
header.resize((1400, 400), Image.LANCZOS).convert("RGB").save(
    OUT / "TimeSkip-header-1400x400.png")

print("generated")
