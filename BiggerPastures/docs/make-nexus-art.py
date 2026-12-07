"""Generate Bigger Pastures Nexus art using the More Pets banner style."""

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
PANEL = (18, 15, 11)

PIG = ROOT / "MorePets" / "skillpets" / "hitpointspet.png"   # Toby, a pig
GOAT = ROOT / "MorePets" / "skillpets" / "prayerpet.png"      # Pip, a goat

STEPS = [(2, PIG), (3, GOAT), (4, PIG), (5, GOAT)]


def font(path, size):
    return ImageFont.truetype(path, size)


def background(size, stars=140):
    w, h = size
    base = Image.open(BG).convert("L")
    scale = max(w / base.width, h / base.height)
    base = base.resize((int(base.width * scale) + 1, int(base.height * scale) + 1), Image.LANCZOS)
    left = (base.width - w) // 2
    top = (base.height - h) // 2
    base = base.crop((left, top, left + w, top + h)).filter(ImageFilter.GaussianBlur(max(6, h // 90)))
    base = ImageOps.colorize(base, black=(6, 5, 4), white=(48, 36, 22)).convert("RGB")
    base = Image.blend(base, Image.new("RGB", size, (12, 10, 8)), 0.66)

    rad = Image.radial_gradient("L").resize((w, h), Image.LANCZOS)
    black = Image.new("RGB", size, (0, 0, 0))
    base = Image.composite(black, base, rad.point(lambda v: int(v * 0.58)))

    glow = Image.new("RGBA", size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    cx, cy = w // 2, int(h * 0.56)
    for r, a in [(int(h * 0.72), 16), (int(h * 0.48), 18), (int(h * 0.30), 14)]:
        gd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(214, 142, 70, a))
    glow = glow.filter(ImageFilter.GaussianBlur(max(8, h // 12)))
    base = Image.alpha_composite(base.convert("RGBA"), glow)

    detail = Image.new("RGBA", size, (0, 0, 0, 0))
    dd = ImageDraw.Draw(detail)
    random.seed(23)
    for _ in range(stars):
        x = random.randrange(w)
        y = random.randrange(h)
        a = random.randint(12, 70)
        r = random.choice([0, 0, 0, 1, 1, 2])
        dd.ellipse([x - r, y - r, x + r, y + r], fill=(242, 236, 224, a))
    return Image.alpha_composite(base, detail).convert("RGBA")


def draw_border(im, inset=24):
    d = ImageDraw.Draw(im)
    d.rectangle([inset, inset, im.width - inset - 1, im.height - inset - 1],
                outline=BORDER, width=max(1, inset // 12))


def two_tone_title(d, cx, y, left, right, size, left_fill=CREAM, right_fill=GOLD):
    f = font(FONT_BOLD, size)
    tracking = -max(1, size // 45)
    total = sum(d.textlength(ch, font=f) + tracking for ch in left + right) - tracking
    x = cx - total / 2
    for ch in left:
        d.text((x, y), ch, font=f, fill=left_fill)
        x += d.textlength(ch, font=f) + tracking
    for ch in right:
        d.text((x, y), ch, font=f, fill=right_fill)
        x += d.textlength(ch, font=f) + tracking


def overline(d, cx, y, size, text):
    f = font(FONT_SEMI, size)
    tw = d.textlength(text, font=f)
    d.text((cx, y), text, font=f, fill=GOLD_SOFT, anchor="ma")
    line_y = y + size * 0.55
    gap = size * 1.5
    for x1, x2 in ((cx - tw / 2 - gap - size * 6, cx - tw / 2 - gap),
                   (cx + tw / 2 + gap, cx + tw / 2 + gap + size * 6)):
        d.line([x1, line_y, x2, line_y], fill=(105, 80, 48), width=max(1, size // 14))


def load_art(path):
    im = Image.open(path).convert("RGBA")
    bbox = im.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox()
    return im.crop(bbox) if bbox else im


def fit(im, max_w, max_h):
    scale = min(max_w / im.width, max_h / im.height)
    return im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)


def animal_slots(count, r):
    if count <= 2:
        return [(-0.34 * r, 0.08 * r), (0.34 * r, 0.08 * r)][:count]
    if count == 3:
        return [(0, -0.34 * r), (-0.40 * r, 0.20 * r), (0.40 * r, 0.20 * r)]
    if count == 4:
        return [(-0.34 * r, -0.30 * r), (0.34 * r, -0.30 * r),
                (-0.34 * r, 0.28 * r), (0.34 * r, 0.28 * r)]
    return [(-0.40 * r, -0.34 * r), (0.40 * r, -0.34 * r), (0, 0.04 * r),
            (-0.46 * r, 0.40 * r), (0.46 * r, 0.40 * r)]


def animal_medallion(im, count, art_path, cx, cy, diameter, ring=GOLD, panel=PANEL):
    d = ImageDraw.Draw(im)
    r = diameter / 2

    glow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([cx - r * 1.08, cy - r * 1.08, cx + r * 1.08, cy + r * 1.08], fill=(232, 194, 106, 30))
    glow = glow.filter(ImageFilter.GaussianBlur(max(2, int(r * 0.16))))
    im.alpha_composite(glow)

    d = ImageDraw.Draw(im)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(*panel, 246), outline=BORDER,
              width=max(2, int(r * 0.025)))
    d.ellipse([cx - r * 0.92, cy - r * 0.92, cx + r * 0.92, cy + r * 0.92],
              outline=(*ring, 105), width=max(1, int(r * 0.014)))

    art = load_art(art_path)
    size = r * (0.68 if count <= 3 else 0.56)
    small = fit(art, size, size)
    for dx, dy in animal_slots(count, r):
        im.alpha_composite(small, (int(cx + dx - small.width / 2),
                                   int(cy + dy - small.height / 2)))


def chips(d, cx, y, size, items):
    f = font(FONT_SEMI, size)
    d.text((cx, y), "   -   ".join(items), font=f, fill=DIM, anchor="ma")


def build_card(w, h, path=None):
    im = background((w, h))
    s = h / 720
    draw_border(im, max(12, int(18 * s)))
    d = ImageDraw.Draw(im)

    overline(d, w / 2, int(28 * s), int(15 * s), "MELVOR IDLE 2  |  RANCHING")
    two_tone_title(d, w / 2, int(50 * s), "Bigger ", "Pastures", int(80 * s))
    d.text((w / 2, int(145 * s)), "More animals in every Ranching enclosure.",
           font=font(FONT_SEMI, int(25 * s)), fill=MUTED, anchor="ma")

    dsize = int(180 * s)
    cy = int(340 * s)
    margin = int(185 * s)
    spacing = (w - margin * 2) / (len(STEPS) - 1)
    for i, (count, art_path) in enumerate(STEPS):
        cx = margin + spacing * i
        animal_medallion(im, count, art_path, cx, cy, dsize)
        label = f"{count}x" + (" default" if count == 2 else "")
        d.text((cx, cy + dsize * 0.66), label,
               font=font(FONT_BOLD, int(24 * s)), fill=CREAM if count == 2 else GOLD,
               anchor="ma")

    d.text((w / 2, int(575 * s)), "Pick your pasture size in Mod Viewer.",
           font=font(FONT_SEMI, int(18 * s)), fill=GOLD_SOFT, anchor="ma")

    chips(d, w / 2, int(640 * s), int(14 * s),
          ["2x TO 5x ANIMALS", "DEFAULT 2x", "NO SAVE CHANGES"])

    if path:
        im.convert("RGB").save(path, quality=95)
    return im


def build_header(w=2800, h=800, path=None):
    im = background((w, h), stars=220)
    draw_border(im, 22)
    d = ImageDraw.Draw(im)

    overline(d, w / 2, 48, 26, "MELVOR IDLE 2  |  RANCHING")
    two_tone_title(d, w / 2, 84, "Bigger ", "Pastures", 142)
    d.text((w / 2, 285), "More animals in every Ranching enclosure. Choose 2x, 3x, 4x or 5x.",
           font=font(FONT_SEMI, 38), fill=MUTED, anchor="ma")

    dsize = 240
    cy = 565
    margin = 600
    spacing = (w - margin * 2) / (len(STEPS) - 1)
    for i, (count, art_path) in enumerate(STEPS):
        cx = margin + spacing * i
        animal_medallion(im, count, art_path, cx, cy, dsize)
        d.text((cx, cy + dsize * 0.66), f"{count}x",
               font=font(FONT_BOLD, 34), fill=GOLD, anchor="ma")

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
