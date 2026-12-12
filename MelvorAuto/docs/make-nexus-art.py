"""Generate Melvor Auto Nexus art in the dark-gold Unlimited Offline style."""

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


def feature_card(im, x, y, w, h, s=1.0):
    d = ImageDraw.Draw(im)
    d.rounded_rectangle(
        [x, y, x + w, y + h],
        radius=int(16 * s),
        fill=PANEL,
        outline=BORDER,
        width=max(2, int(2 * s)),
    )

    d.text((x + int(w * 0.05), y + h * 0.14), "WHAT IT HANDLES",
           font=font(FONT_SEMI, int(14 * s)), fill=GOLD_SOFT, anchor="lm")

    items = [
        ("Bone burial", "bones buried as they reach the bank"),
        ("Auto opener", "chests opened as they arrive"),
        ("Free farming", "plant, harvest, water, compost"),
        ("Grain mill", "stocked and restarted from the bank"),
        ("Auto ranching", "enclosures repaired, animals petted"),
        ("Gear upgrades", "weapons and armour, best stance"),
    ]

    col_w = w * 0.47
    first_x = x + int(w * 0.05)
    row_h = h * 0.25
    for i, (title, sub) in enumerate(items):
        col = i % 2
        row = i // 2
        cx = first_x + col * col_w
        cy = y + h * 0.29 + row * row_h

        r = int(5 * s)
        d.polygon(
            [(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)],
            fill=GOLD,
        )
        d.text((cx + int(22 * s), cy - int(9 * s)), title,
               font=font(FONT_BOLD, int(20 * s)), fill=CREAM, anchor="lm")
        d.text((cx + int(22 * s), cy + int(14 * s)), sub,
               font=font(FONT_SEMI, int(13 * s)), fill=MUTED, anchor="lm")


def build_card(w, h, path=None):
    im = background((w, h))
    s = h / 720
    draw_border(im, max(12, int(18 * s)))
    d = ImageDraw.Draw(im)

    overline(d, w / 2, int(26 * s), int(14 * s),
             "MELVOR IDLE 2  |  AUTOMATION")
    two_tone_title(d, w / 2, int(48 * s), "Melvor ", "Auto", int(78 * s))
    d.text(
        (w / 2, int(140 * s)),
        "The repetitive parts of Melvor, handled without the clicks.",
        font=font(FONT_SEMI, int(24 * s)),
        fill=MUTED,
        anchor="ma",
    )

    card_x = int(120 * s)
    card_w = w - card_x * 2
    card_y = int(190 * s)
    card_h = int(268 * s)
    feature_card(im, card_x, card_y, card_w, card_h, s)

    chip_h = int(44 * s)
    chip_w = int(268 * s)
    chip_gap = int(18 * s)
    total_w = chip_w * 3 + chip_gap * 2
    chip_x = (w - total_w) / 2
    chips_y = card_y + card_h + int(36 * s)
    for i, (text, kind) in enumerate([
        ("Mod Viewer or F3", "dot"),
        ("Runs on character load", "check"),
        ("Nothing new in the save", "dot"),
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

    overline(d, w / 2, 40, 24, "MELVOR IDLE 2  |  AUTOMATION")
    two_tone_title(d, w / 2, 70, "Melvor ", "Auto", 128)
    d.text(
        (w / 2, 246),
        "The repetitive parts of Melvor, handled without the clicks.",
        font=font(FONT_SEMI, 34),
        fill=MUTED,
        anchor="ma",
    )

    card_x = 320
    card_w = w - card_x * 2
    feature_card(im, card_x, 300, card_w, 300, 1.55)

    chip_h = 58
    chip_w = 380
    chip_gap = 24
    total_w = chip_w * 3 + chip_gap * 2
    chip_x = (w - total_w) / 2
    chips_y = 650
    for i, (text, kind) in enumerate([
        ("Mod Viewer or F3", "dot"),
        ("Runs on character load", "check"),
        ("Nothing new in the save", "dot"),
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
card.convert("RGB").save(OUT / "MelvorAuto-thumbnail.png")
card.resize((640, 360), Image.LANCZOS).convert("RGB").save(
    OUT / "MelvorAuto-thumbnail-640.jpg", quality=92)

banner = build_card(1920, 1080)
banner.convert("RGB").save(OUT / "MelvorAuto-banner.png")

header = build_header()
header.convert("RGB").save(OUT / "MelvorAuto-header-2800x800.jpg", quality=92)
header.resize((1400, 400), Image.LANCZOS).convert("RGB").save(
    OUT / "MelvorAuto-header-1400x400.png")

print("generated Melvor Auto art")
