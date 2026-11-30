from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "dist" / "nexus"
OUT.mkdir(parents=True, exist_ok=True)
ICON = ROOT / "FeatherValue" / "docs" / "feathers.webp"
BG = ROOT / "MelvorTown" / "art" / "bg-tier1.png"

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


def background(size):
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
    return Image.alpha_composite(base.convert("RGBA"), glow).convert("RGB")


def draw_border(im, inset=28):
    d = ImageDraw.Draw(im)
    d.rectangle([inset, inset, im.width - inset - 1, im.height - inset - 1], outline=BORDER, width=1)


def draw_overline(im, y, scale=1.0, text="MELVOR IDLE 2  |  BANK"):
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


def draw_title(im, y, size, scale=1.0):
    d = ImageDraw.Draw(im)
    f = font(FONT_BOLD, int(size))
    tracking = int(-2 * scale)
    left = "Feather "
    right = "Value"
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


def draw_card(im, y, scale=1.0):
    w = im.width
    card_w = int(w * 0.74)
    card_h = int(230 * scale)
    x0 = (w - card_w) // 2
    y0 = y
    rounded_panel(im, [x0, y0, x0 + card_w, y0 + card_h], int(18 * scale), (*PANEL, 244), BORDER, max(2, int(2 * scale)))
    d = ImageDraw.Draw(im)
    d.line([x0 + 18, y0 + 1, x0 + card_w - 18, y0 + 1], fill=(92, 76, 52), width=1)

    icon = Image.open(ICON).convert("RGBA")
    isz = int(150 * scale)
    icon = icon.resize((isz, isz), Image.LANCZOS)
    icon = icon.filter(ImageFilter.UnsharpMask(radius=1.0, percent=55, threshold=0))
    ix = x0 + int(44 * scale)
    iy = y0 + (card_h - isz) // 2
    im.alpha_composite(icon, (ix, iy))

    d = ImageDraw.Draw(im)
    tx = ix + isz + int(34 * scale)
    f_name = font(FONT_BOLD, int(55 * scale))
    d.text((tx, y0 + int(57 * scale)), "Feathers", font=f_name, fill=CREAM)
    f_label = font(FONT_SEMI, int(23 * scale))
    d.text((tx, y0 + int(124 * scale)), "Bank sale price", font=f_label, fill=DIM)

    price = "4 GP"
    f_price = font(FONT_BOLD, int(84 * scale))
    pw = d.textlength(price, font=f_price)
    px = x0 + card_w - int(48 * scale) - pw
    py = y0 + int(58 * scale)
    d.text((px, py), price, font=f_price, fill=GOLD)
    f_each = font(FONT_SEMI, int(22 * scale))
    ew = d.textlength("each", font=f_each)
    d.text((x0 + card_w - int(48 * scale) - ew, y0 + int(150 * scale)), "each", font=f_each, fill=DIM)


def draw_chip(im, cx, y, text, icon, scale=1.0):
    d = ImageDraw.Draw(im)
    f = font(FONT_SEMI, int(23 * scale))
    tw = d.textlength(text, font=f)
    pad_x = int(47 * scale)
    chip_w = tw + pad_x * 2
    chip_h = int(46 * scale)
    x0 = cx - chip_w / 2
    y0 = y
    rounded_panel(im, [x0, y0, x0 + chip_w, y0 + chip_h], int(23 * scale), (16, 14, 10, 220), (74, 58, 36), 1)

    d = ImageDraw.Draw(im)
    ccx = x0 + int(24 * scale)
    ccy = y0 + chip_h / 2
    r = int(11 * scale)
    d.ellipse([ccx - r, ccy - r, ccx + r, ccy + r], outline=GOLD_SOFT, width=max(1, int(scale)))
    if icon == "coin":
        d.ellipse([ccx - int(5 * scale), ccy - int(5 * scale), ccx + int(5 * scale), ccy + int(5 * scale)], fill=GOLD, outline=None)
    elif icon == "gear":
        d.line([ccx - int(6 * scale), ccy, ccx + int(6 * scale), ccy], fill=GOLD, width=max(1, int(scale)))
        d.line([ccx, ccy - int(6 * scale), ccx, ccy + int(6 * scale)], fill=GOLD, width=max(1, int(scale)))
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
    draw_tracked(d, (int(48 * scale), im.height - int(41 * scale)), left, f, (134, 126, 113), tracking)
    rw = tracked_width(d, right, f, tracking)
    draw_tracked(d, (im.width - int(48 * scale) - rw, im.height - int(41 * scale)), right, f, (134, 126, 113), tracking)


def build_banner(size, path):
    w, h = size
    im = background(size).convert("RGBA")
    s = w / 1920.0
    draw_border(im, int(28 * s))
    draw_overline(im, int(96 * s), s)
    draw_title(im, int(148 * s), int(150 * s), s)
    draw_subtitle(im, int(334 * s), "Feathers sell for 4 GP - the demo price.", int(34 * s), s)
    draw_card(im, int(430 * s), s)
    chips = [("Default 4 GP", "coin"), ("Mod Viewer setting", "gear"), ("Applies live", "check")]
    gap = int(330 * s)
    start = w / 2 - gap
    for i, (txt, ic) in enumerate(chips):
        draw_chip(im, start + i * gap, int(760 * s), txt, ic, s)
    footer(im, s)
    im.convert("RGB").save(path, quality=95)
    return im


def build_header(path):
    w, h = 1400, 400
    im = background((w, h)).convert("RGBA")
    draw_border(im, 14)
    draw_overline(im, 34, 0.88)
    draw_title(im, 56, 78, 0.92)
    draw_subtitle(im, 152, "Feathers sell for 4 GP - the demo price.", 20, 0.9)

    d = ImageDraw.Draw(im)
    card_w, card_h = 1040, 105
    x0 = (w - card_w) // 2
    y0 = 198
    rounded_panel(im, [x0, y0, x0 + card_w, y0 + card_h], 12, (*PANEL, 244), BORDER, 1)
    icon = Image.open(ICON).convert("RGBA").resize((72, 72), Image.LANCZOS)
    icon = icon.filter(ImageFilter.UnsharpMask(radius=1.0, percent=55, threshold=0))
    im.alpha_composite(icon, (x0 + 22, y0 + (card_h - 72) // 2))
    d = ImageDraw.Draw(im)
    d.text((x0 + 112, y0 + 21), "Feathers", font=font(FONT_BOLD, 27), fill=CREAM)
    d.text((x0 + 112, y0 + 57), "Bank sale price", font=font(FONT_SEMI, 13), fill=DIM)
    price = "4 GP"
    f = font(FONT_BOLD, 42)
    pw = d.textlength(price, font=f)
    d.text((x0 + card_w - 28 - pw, y0 + 27), price, font=f, fill=GOLD)
    d.text((x0 + card_w - 28 - d.textlength("each", font=font(FONT_SEMI, 13)), y0 + 76), "each",
           font=font(FONT_SEMI, 13), fill=DIM)
    footer(im, 0.8)
    im.convert("RGB").save(path, quality=95)
    return im


banner = build_banner((1920, 1080), OUT / "FeatherValue-banner.png")
thumb = banner.resize((1280, 720), Image.LANCZOS).convert("RGB")
thumb.save(OUT / "FeatherValue-thumbnail.png")
thumb.resize((640, 360), Image.LANCZOS).save(OUT / "FeatherValue-thumbnail-640.jpg", quality=92)
header = build_header(OUT / "FeatherValue-header-1400x400.png")
header.resize((2800, 800), Image.LANCZOS).convert("RGB").save(OUT / "FeatherValue-header-2800x800.jpg", quality=92)
print("generated")
