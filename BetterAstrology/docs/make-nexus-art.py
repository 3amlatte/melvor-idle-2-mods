from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
import math
import pathlib
import random

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "dist" / "nexus"
OUT.mkdir(parents=True, exist_ok=True)
BG = ROOT / "MelvorTown" / "art" / "bg-tier1.png"
PET = ROOT / "BetterAstrology" / "pet.png"

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_SEMI = r"C:\Windows\Fonts\segoeui.ttf"

GOLD = (232, 194, 106)
GOLD_SOFT = (201, 160, 86)
CREAM = (242, 236, 224)
MUTED = (196, 188, 176)
DIM = (150, 142, 130)
BORDER = (94, 69, 40)
PANEL = (20, 17, 12)


def font(path, size):
    return ImageFont.truetype(path, size)


def tracked_width(draw, text, f, tracking=0):
    return sum(draw.textlength(ch, font=f) for ch in text) + tracking * max(0, len(text) - 1)


def draw_tracked(draw, xy, text, f, fill, tracking=0, anchor_center=False):
    x, y = xy
    total = tracked_width(draw, text, f, tracking)
    if anchor_center:
        x -= total / 2
    for ch in text:
        draw.text((x, y), ch, font=f, fill=fill)
        x += draw.textlength(ch, font=f) + tracking
    return total


def background(size, stars=150):
    w, h = size
    base = Image.open(BG).convert("L")
    scale = max(w / base.width, h / base.height)
    base = base.resize((int(base.width * scale) + 1, int(base.height * scale) + 1), Image.LANCZOS)
    left = (base.width - w) // 2
    top = (base.height - h) // 2
    base = base.crop((left, top, left + w, top + h)).filter(ImageFilter.GaussianBlur(9))
    base = ImageOps.colorize(base, black=(5, 4, 3), white=(42, 34, 22)).convert("RGB")
    base = Image.blend(base, Image.new("RGB", size, (10, 9, 7)), 0.62)

    rad = Image.radial_gradient("L").resize((w, h), Image.LANCZOS)
    black = Image.new("RGB", size, (0, 0, 0))
    base = Image.composite(black, base, rad.point(lambda v: int(v * 0.62)))

    glow = Image.new("RGBA", size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    cx, cy = w // 2, int(h * 0.52)
    for r, a in [(int(h * 0.62), 18), (int(h * 0.42), 20), (int(h * 0.28), 16)]:
        gd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(232, 194, 106, a))
    glow = glow.filter(ImageFilter.GaussianBlur(int(h * 0.08)))
    base = Image.alpha_composite(base.convert("RGBA"), glow)

    detail = Image.new("RGBA", size, (0, 0, 0, 0))
    dd = ImageDraw.Draw(detail)
    for r, a in [(int(h * 0.30), 13), (int(h * 0.44), 10), (int(h * 0.58), 8), (int(h * 0.74), 6)]:
        dd.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(232, 194, 106, a), width=1)

    random.seed(7)
    for _ in range(stars):
        x = random.randrange(w)
        y = random.randrange(h)
        a = random.randint(18, 95)
        r = random.choice([0, 0, 0, 1, 1, 2])
        dd.ellipse([x - r, y - r, x + r, y + r], fill=(242, 236, 224, a))

    return Image.alpha_composite(base, detail).convert("RGB")


def draw_border(im, inset=28):
    d = ImageDraw.Draw(im)
    d.rectangle([inset, inset, im.width - inset - 1, im.height - inset - 1], outline=BORDER, width=1)


def draw_overline(im, y, scale=1.0, text="MELVOR IDLE 2  •  ASTROLOGY"):
    d = ImageDraw.Draw(im)
    f = font(FONT_SEMI, int(19 * scale))
    tracking = int(4 * scale)
    tw = tracked_width(d, text, f, tracking)
    cx = im.width / 2
    draw_tracked(d, (cx, y), text, f, GOLD_SOFT, tracking, anchor_center=True)
    line_y = y + int(11 * scale)
    gap = int(26 * scale)
    lx2 = cx - tw / 2 - gap
    lx1 = lx2 - int(150 * scale)
    rx1 = cx + tw / 2 + gap
    rx2 = rx1 + int(150 * scale)
    d.line([lx1, line_y, lx2, line_y], fill=(120, 94, 54), width=max(1, int(scale)))
    d.line([rx1, line_y, rx2, line_y], fill=(120, 94, 54), width=max(1, int(scale)))
    for x in (lx2, rx1):
        s = int(3 * scale)
        d.polygon([(x, line_y - s), (x + s, line_y), (x, line_y + s), (x - s, line_y)], fill=GOLD_SOFT)


def draw_section_label(im, y, scale=1.0, text="IN THE GAME'S ASTROLOGY MENU"):
    d = ImageDraw.Draw(im)
    f = font(FONT_SEMI, int(16 * scale))
    tracking = int(3 * scale)
    tw = tracked_width(d, text, f, tracking)
    cx = im.width / 2
    draw_tracked(d, (cx, y), text, f, GOLD_SOFT, tracking, anchor_center=True)
    line_y = y + int(9 * scale)
    gap = int(22 * scale)
    lx2 = cx - tw / 2 - gap
    lx1 = lx2 - int(95 * scale)
    rx1 = cx + tw / 2 + gap
    rx2 = rx1 + int(95 * scale)
    d.line([lx1, line_y, lx2, line_y], fill=(96, 76, 50), width=max(1, int(scale)))
    d.line([rx1, line_y, rx2, line_y], fill=(96, 76, 50), width=max(1, int(scale)))


def draw_title(im, y, size, scale=1.0, left="Better ", right="Astrology"):
    d = ImageDraw.Draw(im)
    f = font(FONT_BOLD, int(size))
    tracking = int(-2 * scale)
    total = tracked_width(d, left + right, f, tracking)
    x = im.width / 2 - total / 2

    glow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gx = x
    for ch in left + right:
        gd.text((gx, y), ch, font=f, fill=(232, 194, 106, 58))
        gx += gd.textlength(ch, font=f) + tracking
    glow = glow.filter(ImageFilter.GaussianBlur(int(16 * scale)))
    im.alpha_composite(glow)

    d = ImageDraw.Draw(im)
    x1 = x
    for ch in left:
        d.text((x1, y), ch, font=f, fill=CREAM)
        x1 += d.textlength(ch, font=f) + tracking
    for ch in right:
        d.text((x1, y), ch, font=f, fill=GOLD)
        x1 += d.textlength(ch, font=f) + tracking


def draw_subtitle(im, y, text, size, scale=1.0, color=MUTED):
    d = ImageDraw.Draw(im)
    f = font(FONT_SEMI, int(size))
    draw_tracked(d, (im.width / 2, y), text, f, color, 0, anchor_center=True)


def rounded_panel(im, box, radius, fill, outline, width=2):
    layer = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)
    im.alpha_composite(layer)


# Deedree-like constellation: a canopy ring with a trunk descending from it.
CONSTELLATION_RING = [
    (50, 7), (62, 9), (73, 15), (82, 25), (87, 37), (86, 50), (81, 62), (72, 73),
    (60, 82), (48, 86), (36, 82), (25, 73), (17, 62), (13, 50), (14, 38), (19, 26),
    (28, 16), (39, 10),
]
CONSTELLATION_TRUNK = [(50, 76), (50, 86), (50, 96), (50, 104)]
CONSTELLATION_BRANCHES = [
    (50, 76, 42, 82), (50, 76, 58, 82), (50, 86, 44, 92), (50, 86, 56, 92),
]


def draw_constellation(im, box, scale=1.0):
    x0, y0, size = box
    cx = x0 + size / 2
    cy = y0 + size / 2

    halo = Image.new("RGBA", im.size, (0, 0, 0, 0))
    hd = ImageDraw.Draw(halo)
    r = size * 0.52
    hd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(232, 194, 106, 16))
    hd.ellipse([cx - r * 0.7, cy - r * 0.7, cx + r * 0.7, cy + r * 0.7], fill=(232, 194, 106, 22))
    halo = halo.filter(ImageFilter.GaussianBlur(size * 0.10))
    im.alpha_composite(halo)

    def pt(p):
        return (x0 + p[0] / 100 * size, y0 + p[1] / 100 * size)

    glow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    line_w = max(1, int(1.2 * scale))
    for i, p in enumerate(CONSTELLATION_RING):
        q = CONSTELLATION_RING[(i + 1) % len(CONSTELLATION_RING)]
        gd.line([pt(p), pt(q)], fill=(232, 194, 106, 100), width=line_w)
    for i in range(len(CONSTELLATION_TRUNK) - 1):
        gd.line([pt(CONSTELLATION_TRUNK[i]), pt(CONSTELLATION_TRUNK[i + 1])],
                fill=(232, 194, 106, 90), width=line_w)
    for x1, y1, x2, y2 in CONSTELLATION_BRANCHES:
        gd.line([pt((x1, y1)), pt((x2, y2))], fill=(232, 194, 106, 75), width=line_w)
    glow = glow.filter(ImageFilter.GaussianBlur(max(1, int(3 * scale))))
    im.alpha_composite(glow)

    d = ImageDraw.Draw(im)
    for i, p in enumerate(CONSTELLATION_RING):
        q = CONSTELLATION_RING[(i + 1) % len(CONSTELLATION_RING)]
        d.line([pt(p), pt(q)], fill=(232, 194, 106, 170), width=line_w)
    for i in range(len(CONSTELLATION_TRUNK) - 1):
        d.line([pt(CONSTELLATION_TRUNK[i]), pt(CONSTELLATION_TRUNK[i + 1])],
               fill=(232, 194, 106, 150), width=line_w)
    for x1, y1, x2, y2 in CONSTELLATION_BRANCHES:
        d.line([pt((x1, y1)), pt((x2, y2))], fill=(232, 194, 106, 130), width=line_w)

    all_points = CONSTELLATION_RING + CONSTELLATION_TRUNK
    for index, p in enumerate(all_points):
        px, py = pt(p)
        if index == 0:
            radius = 4.6 * scale
        elif index < len(CONSTELLATION_RING):
            radius = 3.2 * scale
        else:
            radius = 2.8 * scale
        d.ellipse([px - radius * 2.6, py - radius * 2.6, px + radius * 2.6, py + radius * 2.6],
                  fill=(232, 194, 106, 26))
        d.ellipse([px - radius, py - radius, px + radius, py + radius], fill=CREAM)
        arm = radius * 2.4
        d.line([px - arm, py, px + arm, py], fill=(242, 236, 224, 170), width=max(1, int(scale)))
        d.line([px, py - arm, px, py + arm], fill=(242, 236, 224, 170), width=max(1, int(scale)))


def draw_pet(im, box, scale=1.0):
    x0, y0, size = box
    cx = x0 + size / 2
    cy = y0 + size / 2
    radius = size / 2

    glow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([cx - radius, cy - radius, cx + radius, cy + radius],
               fill=(232, 194, 106, 26))
    glow = glow.filter(ImageFilter.GaussianBlur(max(2, int(size * 0.06))))
    im.alpha_composite(glow)

    d = ImageDraw.Draw(im)
    d.ellipse([cx - radius, cy - radius, cx + radius, cy + radius],
              fill=(18, 16, 12, 255), outline=BORDER, width=max(1, int(2 * scale)))
    inner = radius * 0.90
    d.ellipse([cx - inner, cy - inner, cx + inner, cy + inner],
              outline=(74, 58, 36), width=max(1, int(scale)))

    pet = Image.open(PET).convert("RGBA")
    target = int(size * 0.86)
    pet.thumbnail((target, target), Image.LANCZOS)
    px = int(cx - pet.width / 2)
    py = int(cy - pet.height / 2)
    im.alpha_composite(pet, (px, py))


def draw_alert_badge(im, cx, cy, radius, scale=1.0):
    layer = Image.new("RGBA", im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse([cx - radius * 1.6, cy - radius * 1.6, cx + radius * 1.6, cy + radius * 1.6],
              fill=(232, 194, 106, 20))
    layer = layer.filter(ImageFilter.GaussianBlur(radius * 0.7))
    im.alpha_composite(layer)

    d = ImageDraw.Draw(im)
    d.ellipse([cx - radius, cy - radius, cx + radius, cy + radius],
              fill=(26, 22, 15, 255), outline=GOLD, width=max(1, int(2 * scale)))
    f = font(FONT_BOLD, int(radius * 1.45))
    tw = d.textlength("!", font=f)
    d.text((cx - tw / 2, cy - radius * 1.05), "!", font=f, fill=GOLD)


def draw_card(im, y, scale=1.0):
    w = im.width
    card_w = int(w * 0.92)
    card_h = int(300 * scale)
    x0 = (w - card_w) // 2
    y0 = y
    rounded_panel(im, [x0, y0, x0 + card_w, y0 + card_h], int(18 * scale), (*PANEL, 244), BORDER,
                  max(2, int(2 * scale)))
    d = ImageDraw.Draw(im)
    d.line([x0 + 18, y0 + 1, x0 + card_w - 18, y0 + 1], fill=(92, 76, 52), width=1)

    graphic_size = int(250 * scale)
    gx = x0 + int(45 * scale)
    gy = y0 + (card_h - graphic_size) // 2
    draw_pet(im, (gx, gy, graphic_size), scale)
    draw_alert_badge(im, gx + graphic_size - int(10 * scale), gy + int(12 * scale), int(19 * scale), scale)

    tx = x0 + int(340 * scale)
    d = ImageDraw.Draw(im)
    d.text((tx, y0 + int(30 * scale)), "Knowledge", font=font(FONT_SEMI, int(22 * scale)), fill=DIM)
    d.text((tx, y0 + int(56 * scale)), "184,930", font=font(FONT_BOLD, int(76 * scale)), fill=CREAM)
    d.text((tx, y0 + int(150 * scale)), "combined across every constellation",
           font=font(FONT_SEMI, int(22 * scale)), fill=MUTED)
    d.text((tx, y0 + int(196 * scale)), "Sighting x5", font=font(FONT_SEMI, int(23 * scale)), fill=GOLD)

    div_x = x0 + int(card_w * 0.62)
    d.line([div_x, y0 + int(38 * scale), div_x, y0 + card_h - int(38 * scale)],
           fill=(74, 58, 36), width=max(1, int(scale)))

    right = x0 + card_w - int(50 * scale)
    f_label = font(FONT_SEMI, int(18 * scale))
    label = "NEXT UNLOCK"
    lw = tracked_width(d, label, f_label, int(2.5 * scale))
    draw_tracked(d, (right - lw, y0 + int(35 * scale)), label, f_label, GOLD_SOFT,
                 int(2.5 * scale), anchor_center=False)
    f_eta = font(FONT_BOLD, int(66 * scale))
    eta = "2h 7m"
    ew = d.textlength(eta, font=f_eta)
    d.text((right - ew, y0 + int(64 * scale)), eta, font=f_eta, fill=CREAM)
    f_points = font(FONT_SEMI, int(24 * scale))
    points = "7 points to spend"
    pw = d.textlength(points, font=f_points)
    d.text((right - pw, y0 + int(156 * scale)), points, font=f_points, fill=MUTED)
    f_note = font(FONT_SEMI, int(19 * scale))
    note = "shared across all constellations"
    nw = d.textlength(note, font=f_note)
    d.text((right - nw, y0 + int(195 * scale)), note, font=f_note, fill=DIM)


def draw_chip(im, cx, y, text, icon, scale=1.0):
    d = ImageDraw.Draw(im)
    f = font(FONT_SEMI, int(23 * scale))
    tw = d.textlength(text, font=f)
    pad_x = int(47 * scale)
    chip_w = tw + pad_x * 2
    chip_h = int(46 * scale)
    x0 = cx - chip_w / 2
    y0 = y
    rounded_panel(im, [x0, y0, x0 + chip_w, y0 + chip_h], int(23 * scale), (16, 14, 10, 220),
                  (74, 58, 36), 1)

    d = ImageDraw.Draw(im)
    ccx = x0 + int(24 * scale)
    ccy = y0 + chip_h / 2
    r = int(11 * scale)
    d.ellipse([ccx - r, ccy - r, ccx + r, ccy + r], outline=GOLD_SOFT, width=max(1, int(scale)))
    if icon == "star":
        s = int(6 * scale)
        d.polygon([(ccx, ccy - s), (ccx + int(2 * scale), ccy - int(2 * scale)),
                   (ccx + s, ccy), (ccx + int(2 * scale), ccy + int(2 * scale)),
                   (ccx, ccy + s), (ccx - int(2 * scale), ccy + int(2 * scale)),
                   (ccx - s, ccy), (ccx - int(2 * scale), ccy - int(2 * scale))], fill=GOLD)
    elif icon == "clock":
        d.ellipse([ccx - int(6 * scale), ccy - int(6 * scale), ccx + int(6 * scale), ccy + int(6 * scale)],
                  outline=GOLD, width=max(1, int(scale)))
        d.line([ccx, ccy, ccx, ccy - int(4 * scale)], fill=GOLD, width=max(1, int(scale)))
        d.line([ccx, ccy, ccx + int(3 * scale), ccy + int(2 * scale)], fill=GOLD, width=max(1, int(scale)))
    elif icon == "alert":
        d.ellipse([ccx - int(7 * scale), ccy - int(7 * scale), ccx + int(7 * scale), ccy + int(7 * scale)],
                  outline=GOLD, width=max(1, int(scale)))
        f2 = font(FONT_BOLD, int(12 * scale))
        tw2 = d.textlength("!", font=f2)
        d.text((ccx - tw2 / 2, ccy - int(8 * scale)), "!", font=f2, fill=GOLD)
    else:
        d.line([ccx - int(5 * scale), ccy, ccx, ccy + int(5 * scale), ccx + int(6 * scale), ccy - int(6 * scale)],
               fill=GOLD, width=max(1, int(2 * scale)))
    d.text((x0 + pad_x, y0 + (chip_h - int(23 * scale)) / 2 - int(2 * scale)), text, font=f, fill=MUTED)


def footer(im, scale=1.0):
    d = ImageDraw.Draw(im)
    f = font(FONT_SEMI, int(15 * scale))
    tracking = int(2 * scale)
    left = "REQUIRES MELVOR MOD LOADER 0.2.0+"
    right = "THREEAMLATTE"
    draw_tracked(d, (int(48 * scale), im.height - int(52 * scale)), left, f, (134, 126, 113), tracking)
    rw = tracked_width(d, right, f, tracking)
    draw_tracked(d, (im.width - int(48 * scale) - rw, im.height - int(52 * scale)), right, f,
                 (134, 126, 113), tracking)


def build_banner(size, path):
    w, h = size
    im = background(size).convert("RGBA")
    s = w / 1920.0
    draw_border(im, int(28 * s))
    draw_overline(im, int(96 * s), s)
    draw_title(im, int(148 * s), int(150 * s), s)
    draw_subtitle(im, int(334 * s),
                  "One knowledge pool. Shared unlock points. GP drops, ETAs and a custom pet.",
                  int(32 * s), s)
    draw_section_label(im, int(438 * s), s)
    draw_card(im, int(470 * s), s)
    chips = [
        ("Combined knowledge", "star"),
        ("Random GP drops", "check"),
        ("Custom pet icon", "check"),
        ("Multipliers x1-10", "star"),
        ("Constellation colours", "star"),
    ]
    gap = int(300 * s)
    start = w / 2 - gap * 2
    for i, (txt, ic) in enumerate(chips):
        draw_chip(im, start + i * gap, int(858 * s), txt, ic, s)
    footer(im, s)
    im.convert("RGB").save(path, quality=95)
    return im


def build_header(path):
    w, h = 1400, 400
    im = background((w, h)).convert("RGBA")
    draw_border(im, 14)
    draw_overline(im, 34, 0.88)
    draw_title(im, 54, 78, 0.92)
    draw_subtitle(im, 151,
                  "One knowledge pool. Shared unlocks. GP drops, ETAs and a custom pet.",
                  20, 0.9)

    d = ImageDraw.Draw(im)
    card_w, card_h = 1040, 105
    x0 = (w - card_w) // 2
    y0 = 198
    rounded_panel(im, [x0, y0, x0 + card_w, y0 + card_h], 12, (*PANEL, 244), BORDER, 1)

    graphic_size = 72
    gx = x0 + 20
    gy = y0 + (card_h - graphic_size) // 2
    draw_pet(im, (gx, gy, graphic_size), 0.42)
    draw_alert_badge(im, gx + graphic_size - 2, gy + 4, 9, 0.45)

    d = ImageDraw.Draw(im)
    d.text((x0 + 112, y0 + 16), "Knowledge", font=font(FONT_SEMI, 12), fill=DIM)
    d.text((x0 + 112, y0 + 37), "184,930 combined", font=font(FONT_BOLD, 24), fill=CREAM)
    d.text((x0 + 112, y0 + 72), "7 points to spend", font=font(FONT_SEMI, 12), fill=MUTED)

    f = font(FONT_BOLD, 42)
    eta = "2h 7m"
    ew = d.textlength(eta, font=f)
    d.text((x0 + card_w - 28 - ew, y0 + 23), eta, font=f, fill=GOLD)
    f2 = font(FONT_SEMI, 12)
    sub = "next unlock"
    sw = d.textlength(sub, font=f2)
    d.text((x0 + card_w - 28 - sw, y0 + 72), sub, font=f2, fill=DIM)

    draw_subtitle(im, 318,
                  "RANDOM GP DROPS  ·  CUSTOM PET ICON  ·  CONSTELLATION COLOURS",
                  13, 0.9, GOLD_SOFT)

    footer(im, 0.8)
    im.convert("RGB").save(path, quality=95)
    return im


banner = build_banner((1920, 1080), OUT / "BetterAstrology-banner.png")
thumb = banner.resize((1280, 720), Image.LANCZOS).convert("RGB")
thumb.save(OUT / "BetterAstrology-thumbnail.png")
thumb.resize((640, 360), Image.LANCZOS).save(OUT / "BetterAstrology-thumbnail-640.jpg", quality=92)
header = build_header(OUT / "BetterAstrology-header-1400x400.png")
header.resize((2800, 800), Image.LANCZOS).convert("RGB").save(OUT / "BetterAstrology-header-2800x800.jpg",
                                                             quality=92)
print("generated")
