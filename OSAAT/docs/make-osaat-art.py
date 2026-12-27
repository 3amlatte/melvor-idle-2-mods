from PIL import Image, ImageDraw, ImageFont, ImageFilter
from pathlib import Path
import math, random

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "art"
OUT.mkdir(parents=True, exist_ok=True)

GOLD = (232, 196, 108)
GOLD_BRIGHT = (255, 232, 170)
GOLD_DARK = (158, 116, 54)
MUTED = (184, 168, 134)
DARK = (13, 17, 25)


def font(name, size):
    for f in (name, "georgiab.ttf", "georgia.ttf", "timesbd.ttf", "arialbd.ttf"):
        p = Path("C:/Windows/Fonts") / f
        if p.exists():
            try:
                return ImageFont.truetype(str(p), size)
            except Exception:
                pass
    return ImageFont.load_default()


def gradient_text(img, xy, text, fnt, top, bottom):
    mask = Image.new("L", img.size, 0)
    md = ImageDraw.Draw(mask)
    md.text(xy, text, font=fnt, fill=255, stroke_width=0)
    bbox = mask.getbbox()
    if not bbox:
        return
    grad = Image.new("RGBA", img.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    x0, y0, x1, y1 = bbox
    for y in range(y0, y1 + 1):
        t = (y - y0) / max(1, y1 - y0)
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3)) + (255,)
        gd.line([(x0, y), (x1, y)], fill=c)
    img.paste(grad, (0, 0), mask)


def star(d, cx, cy, r, fill):
    pts = []
    for i in range(8):
        a = math.radians(-90 + i * 45)
        rr = r if i % 2 == 0 else r * 0.32
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    d.polygon(pts, fill=fill)


def build_logo():
    W, H = 760, 170
    S = 3
    w, h = W * S, H * S
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))

    # Emblem: bronze ring with an hourglass / "one" sigil.
    cx, cy, r = 92 * S, 84 * S, 70 * S
    d = ImageDraw.Draw(img)
    shadow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).ellipse([cx - r, cy - r + 5 * S, cx + r, cy + r + 5 * S], fill=(0, 0, 0, 160))
    img = Image.alpha_composite(img, shadow.filter(ImageFilter.GaussianBlur(5 * S)))
    d = ImageDraw.Draw(img)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(24, 20, 16, 255), outline=(232, 196, 108, 255), width=5 * S)
    d.ellipse([cx - r + 10 * S, cy - r + 10 * S, cx + r - 10 * S, cy + r - 10 * S],
              outline=(150, 116, 62, 220), width=2 * S)
    # Hourglass
    top, bot = cy - 38 * S, cy + 38 * S
    d.polygon([(cx - 26 * S, top - 12 * S), (cx + 26 * S, top - 12 * S), (cx + 4 * S, cy), (cx - 4 * S, cy)],
              fill=(232, 196, 108, 255))
    d.polygon([(cx - 4 * S, cy), (cx + 4 * S, cy), (cx + 26 * S, bot + 12 * S), (cx - 26 * S, bot + 12 * S)],
              fill=(232, 196, 108, 255))
    d.rectangle([cx - 32 * S, top - 18 * S, cx + 32 * S, top - 10 * S], fill=(255, 232, 170, 255))
    d.rectangle([cx - 32 * S, bot + 10 * S, cx + 32 * S, bot + 18 * S], fill=(255, 232, 170, 255))
    # Sand glint
    d.polygon([(cx, cy + 6 * S), (cx + 10 * S, cy + 20 * S), (cx - 10 * S, cy + 20 * S)], fill=(60, 44, 24, 255))
    star(d, cx + 48 * S, cy - 50 * S, 8 * S, (255, 232, 170, 255))
    star(d, cx - 50 * S, cy + 44 * S, 6 * S, (232, 196, 108, 220))

    # Main wordmark
    word_font = font("georgiab.ttf", 104 * S)
    tx, ty = 180 * S, 10 * S
    # shadow
    sh = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(sh).text((tx + 3 * S, ty + 5 * S), "OSAAT", font=word_font, fill=(0, 0, 0, 190))
    img = Image.alpha_composite(img, sh.filter(ImageFilter.GaussianBlur(2 * S)))
    gradient_text(img, (tx, ty), "OSAAT", word_font, GOLD_BRIGHT, GOLD_DARK)
    d = ImageDraw.Draw(img)
    # thin outline/highlight
    d.text((tx, ty), "OSAAT", font=word_font, fill=None, stroke_width=1 * S, stroke_fill=(72, 52, 26, 200))

    # Subtitle spaced
    sub_font = font("georgiab.ttf", 21 * S)
    text = "ONE SKILL AT A TIME"
    x = 186 * S
    y = 132 * S
    for ch in text:
        d.text((x, y), ch, font=sub_font, fill=(196, 174, 128, 255))
        x += d.textlength(ch, font=sub_font) + 5 * S
    # underline ornament
    d.line([(186 * S, 158 * S), (420 * S, 158 * S)], fill=(150, 116, 62, 200), width=2 * S)
    star(d, 432 * S, 158 * S, 6 * S, (232, 196, 108, 230))

    img = img.resize((W, H), Image.LANCZOS)
    img.save(OUT / "logo.png")


build_logo()
print("generated OSAAT art")
