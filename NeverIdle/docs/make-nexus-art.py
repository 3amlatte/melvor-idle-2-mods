"""Generate Never Idle Nexus art in the dark-gold Unlimited Offline style."""

from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
import pathlib
import random

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "dist" / "nexus"
OUT.mkdir(parents=True, exist_ok=True)

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_SEMI = r"C:\Windows\Fonts\segoeui.ttf"

GOLD = (232, 194, 106)
GOLD_SOFT = (201, 160, 86)
CREAM = (242, 236, 224)
MUTED = (196, 188, 176)
DIM = (150, 142, 130)
BORDER = (94, 69, 40)
BORDER_SOFT = (70, 53, 33)
PANEL = (18, 15, 11, 238)
PANEL_2 = (28, 23, 17)


def font(path, size):
    return ImageFont.truetype(path, size)


def background(size):
    w, h = size
    base = Image.new("RGB", size, (8, 7, 6))

    rad = Image.radial_gradient("L").resize((w, h), Image.LANCZOS)
    glow = ImageOps.invert(rad).point(lambda v: int(v * 0.62))
    warm = Image.new("RGB", size, (48, 35, 20))
    base = Image.composite(warm, base, glow)

    vignette = rad.point(lambda v: int(v * 0.58))
    base = Image.composite(Image.new("RGB", size, (2, 2, 2)), base, vignette)

    # Very light grain so the flat background does not band.
    random.seed(9)
    grain = Image.effect_noise((w, h), 11).convert("L")
    base = Image.blend(base, Image.merge("RGB", (grain, grain, grain)), 0.025)
    return base.convert("RGBA")


def draw_border(im, inset=24):
    d = ImageDraw.Draw(im)
    d.rectangle(
        [inset, inset, im.width - inset - 1, im.height - inset - 1],
        outline=BORDER,
        width=max(1, inset // 12),
    )


def overline(d, cx, y, size, text):
    f = font(FONT_SEMI, size)
    tw = d.textlength(text, font=f)
    d.text((cx, y), text, font=f, fill=GOLD_SOFT, anchor="ma")
    line_y = y + size * 0.55
    gap = size * 1.6
    diamond = max(2, int(size * 0.22))
    for x1, x2 in (
        (cx - tw / 2 - gap - size * 8, cx - tw / 2 - gap),
        (cx + tw / 2 + gap, cx + tw / 2 + gap + size * 8),
    ):
        d.line([x1, line_y, x2, line_y], fill=BORDER, width=max(1, size // 14))
    for x in (cx - tw / 2 - gap - diamond, cx + tw / 2 + gap + diamond):
        d.polygon(
            [(x, line_y - diamond), (x + diamond, line_y),
             (x, line_y + diamond), (x - diamond, line_y)],
            outline=BORDER,
            width=max(1, size // 20),
        )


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


def pill(d, x, y, w, h, text, kind, s=1.0):
    d.rounded_rectangle(
        [x, y, x + w, y + h],
        radius=int(h / 2),
        fill=PANEL_2,
        outline=BORDER_SOFT,
        width=max(1, int(1.5 * s)),
    )
    cx, cy = x + int(26 * s), y + h / 2
    r = int(9 * s)
    if kind == "dot":
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD_SOFT,
                  width=max(2, int(2 * s)))
        d.ellipse([cx - r * 0.42, cy - r * 0.42, cx + r * 0.42, cy + r * 0.42],
                  fill=GOLD)
    else:
        d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD_SOFT,
                  width=max(2, int(2 * s)))
        d.line(
            [cx - r * 0.5, cy, cx - r * 0.1, cy + r * 0.4,
             cx + r * 0.55, cy - r * 0.45],
            fill=GOLD,
            width=max(2, int(2 * s)),
            joint="curve",
        )
    d.text((cx + int(20 * s), cy), text, font=font(FONT_SEMI, int(18 * s)),
           fill=MUTED, anchor="lm")


def loop_arrow(d, cx, cy, radius, s=1.0):
    """A gold circular arrow that reads as 'starts again'."""
    import math

    start, sweep, steps = 145.0, 285.0, 96
    points = []
    for i in range(steps + 1):
        a = math.radians(start + sweep * i / steps)
        points.append((cx + radius * math.cos(a), cy + radius * math.sin(a)))

    width = max(3, int(6 * s))
    d.line(points, fill=GOLD, width=width, joint="curve")

    # Arrowhead at the end of the arc, kept tight to the stroke.
    (px, py), (ex, ey) = points[-2], points[-1]
    angle = math.atan2(ey - py, ex - px)
    length = radius * 0.42
    half = radius * 0.21
    tip = (ex + math.cos(angle) * length * 0.72,
           ey + math.sin(angle) * length * 0.72)
    left = (ex - math.cos(angle) * length * 0.28 - math.sin(angle) * half,
            ey - math.sin(angle) * length * 0.28 + math.cos(angle) * half)
    right = (ex - math.cos(angle) * length * 0.28 + math.sin(angle) * half,
             ey - math.sin(angle) * length * 0.28 - math.cos(angle) * half)
    d.polygon([tip, left, right], fill=GOLD)


def feature_card(im, x, y, w, h, s=1.0):
    d = ImageDraw.Draw(im)
    d.rounded_rectangle(
        [x, y, x + w, y + h],
        radius=int(16 * s),
        fill=PANEL,
        outline=BORDER,
        width=max(2, int(2 * s)),
    )

    left = x + int(w * 0.055)
    d.text((left, y + h * 0.18), "SKILL  ·  LOCATION  ·  ACTIVITY",
           font=font(FONT_SEMI, int(14 * s)), fill=GOLD_SOFT, anchor="lm")
    d.text((left, y + h * 0.40), "Woodcutting",
           font=font(FONT_BOLD, int(40 * s)), fill=CREAM, anchor="lm")
    d.text((left, y + h * 0.59), "Category  ·  Trees",
           font=font(FONT_SEMI, int(20 * s)), fill=MUTED, anchor="lm")
    d.text((left, y + h * 0.76), "Ambervine Bush  ·  Lv 32",
           font=font(FONT_SEMI, int(18 * s)), fill=GOLD_SOFT, anchor="lm")

    divider = x + int(w * 0.64)
    d.line([divider, y + h * 0.18, divider, y + h * 0.82],
           fill=BORDER_SOFT, width=max(1, int(1.5 * s)))

    icon_cx = (divider + x + w) / 2
    loop_arrow(d, icon_cx, y + h * 0.44, int(44 * s), s)
    d.text((icon_cx, y + h * 0.72), "Starts again automatically",
           font=font(FONT_SEMI, int(16 * s)), fill=MUTED, anchor="ma")
    d.text((icon_cx, y + h * 0.85), "even before offline",
           font=font(FONT_SEMI, int(15 * s)), fill=GOLD_SOFT, anchor="ma")


def build_card(w, h, path=None):
    im = background((w, h))
    s = h / 720
    draw_border(im, max(12, int(18 * s)))
    d = ImageDraw.Draw(im)

    overline(d, w / 2, int(26 * s), int(14 * s),
             "MELVOR IDLE 2  |  ALWAYS TRAINING")
    two_tone_title(d, w / 2, int(48 * s), "Never ", "Idle", int(78 * s))
    d.text(
        (w / 2, int(140 * s)),
        "Your chosen activity starts again whenever the character goes idle.",
        font=font(FONT_SEMI, int(24 * s)),
        fill=MUTED,
        anchor="ma",
    )

    card_x = int(120 * s)
    card_w = w - card_x * 2
    card_y = int(195 * s)
    card_h = int(245 * s)
    feature_card(im, card_x, card_y, card_w, card_h, s)

    chip_h = int(44 * s)
    chip_w = int(260 * s)
    chip_gap = int(18 * s)
    total_w = chip_w * 3 + chip_gap * 2
    chip_x = (w - total_w) / 2
    chips_y = card_y + card_h + int(42 * s)
    for i, (text, kind) in enumerate([
        ("Any skill or activity", "dot"),
        ("Starts before offline", "check"),
        ("Mod Viewer or F4", "dot"),
    ]):
        pill(d, chip_x + i * (chip_w + chip_gap), chips_y, chip_w, chip_h,
             text, kind, s)

    footer_y = h - int(30 * s)
    d.text((int(34 * s), footer_y), "REQUIRES MELVOR MOD LOADER 0.2.0+",
           font=font(FONT_SEMI, int(13 * s)), fill=DIM, anchor="lm")
    d.text((w - int(34 * s), footer_y), "THREEAMLATTE",
           font=font(FONT_SEMI, int(13 * s)), fill=DIM, anchor="rm")

    if path:
        im.convert("RGB").save(path, quality=95)
    return im


def build_header(w=2800, h=800, path=None):
    im = background((w, h))
    draw_border(im, 22)
    d = ImageDraw.Draw(im)

    overline(d, w / 2, 40, 24, "MELVOR IDLE 2  |  ALWAYS TRAINING")
    two_tone_title(d, w / 2, 70, "Never ", "Idle", 128)
    d.text(
        (w / 2, 246),
        "Your chosen activity starts again whenever the character goes idle.",
        font=font(FONT_SEMI, 34),
        fill=MUTED,
        anchor="ma",
    )

    card_x = 320
    card_w = w - card_x * 2
    feature_card(im, card_x, 305, card_w, 300, 1.55)

    chip_h = 58
    chip_w = 360
    chip_gap = 24
    total_w = chip_w * 3 + chip_gap * 2
    chip_x = (w - total_w) / 2
    chips_y = 646
    for i, (text, kind) in enumerate([
        ("Any skill or activity", "dot"),
        ("Starts before offline", "check"),
        ("Mod Viewer or F4", "dot"),
    ]):
        pill(d, chip_x + i * (chip_w + chip_gap), chips_y, chip_w, chip_h,
             text, kind, 1.3)

    footer_y = h - 30
    d.text((34, footer_y), "REQUIRES MELVOR MOD LOADER 0.2.0+",
           font=font(FONT_SEMI, 15), fill=DIM, anchor="lm")
    d.text((w - 34, footer_y), "THREEAMLATTE",
           font=font(FONT_SEMI, 15), fill=DIM, anchor="rm")

    if path:
        im.convert("RGB").save(path, quality=92)
    return im


card = build_card(1280, 720)
card.convert("RGB").save(OUT / "NeverIdle-thumbnail.png")
card.resize((640, 360), Image.LANCZOS).convert("RGB").save(
    OUT / "NeverIdle-thumbnail-640.jpg", quality=92)

banner = build_card(1920, 1080)
banner.convert("RGB").save(OUT / "NeverIdle-banner.png")

header = build_header()
header.convert("RGB").save(OUT / "NeverIdle-header-2800x800.jpg", quality=92)
header.resize((1400, 400), Image.LANCZOS).convert("RGB").save(
    OUT / "NeverIdle-header-1400x400.png")

print("generated Never Idle art")
