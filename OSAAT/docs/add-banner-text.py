"""Add the OSAAT / One Skill at a Time title to the painted gamemode banner."""
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "docs" / "banner-source.jpg"
OUT = ROOT / "docs" / "banner-titled.png"

img = Image.open(SRC).convert("RGBA")
W, H = img.size

def load_font(name, size):
    for candidate in (name, "georgiab.ttf", "constanb.ttf", "timesbd.ttf"):
        path = Path("C:/Windows/Fonts") / candidate
        if path.exists():
            return ImageFont.truetype(str(path), size)
    return ImageFont.load_default()

title = "OSAAT"
subtitle = "One Skill at a Time"
title_font = load_font("BOOKOSB.TTF", 176)
sub_font = load_font("constanb.ttf", 45)
sub_tracking = 5

scratch = ImageDraw.Draw(Image.new("L", (10, 10)))

def text_width(draw, text, font, tracking=0):
    total = 0
    for i, ch in enumerate(text):
        box = draw.textbbox((0, 0), ch, font=font)
        total += box[2] - box[0]
        if i < len(text) - 1:
            total += tracking
    return total

def draw_tracked(draw, xy, text, font, fill, tracking=0):
    x, y = xy
    for ch in text:
        box = draw.textbbox((0, 0), ch, font=font)
        draw.text((x - box[0], y), ch, font=font, fill=fill)
        x += (box[2] - box[0]) + tracking

title_w = text_width(scratch, title, title_font)
sub_w = text_width(scratch, subtitle, sub_font, sub_tracking)
print("title_w", title_w, "sub_w", sub_w, "image", W, H)

block_x = 95
block_w = max(title_w, sub_w)
title_x = block_x + (block_w - title_w) // 2
sub_x = block_x + (block_w - sub_w) // 2
title_y = 62
sub_y = title_y + 208

# Render both text lines into a crisp mask.
title_mask = Image.new("L", (W, H), 0)
draw_tracked(ImageDraw.Draw(title_mask), (title_x, title_y), title, title_font, 255)
sub_mask = Image.new("L", (W, H), 0)
draw_tracked(ImageDraw.Draw(sub_mask), (sub_x, sub_y), subtitle, sub_font, 255, sub_tracking)
mask = Image.new("L", (W, H), 0)
mask = Image.composite(Image.new("L", (W, H), 255), mask, title_mask)
mask.paste(255, (0, 0), sub_mask)

# Soft warm shadow behind the lettering so it reads over bright cloud edges.
shadow_mask = Image.new("L", (W, H), 0)
shadow_mask.paste(mask, (0, 6))
shadow_mask = shadow_mask.filter(ImageFilter.GaussianBlur(8))
shadow = Image.new("RGBA", (W, H), (30, 12, 2, 0))
shadow.putalpha(shadow_mask.point(lambda a: int(a * 0.82)))
img = Image.alpha_composite(img, shadow)

# Warm outer glow.
glow_mask = mask.filter(ImageFilter.GaussianBlur(14))
glow = Image.new("RGBA", (W, H), (255, 186, 64, 0))
glow.putalpha(glow_mask.point(lambda a: int(a * 0.42)))
img = Image.alpha_composite(img, glow)

# Dark umber outline.
outline_mask = mask.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(0.7))
outline = Image.new("RGBA", (W, H), (58, 26, 4, 0))
outline.putalpha(outline_mask.point(lambda a: int(a * 0.96)))
img = Image.alpha_composite(img, outline)

# Vertical gold gradient fill clipped to the text masks.
def gradient_text(x0, y0, x1, y1, top, bottom):
    h = max(1, y1 - y0)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = layer.load()
    for y in range(max(0, y0), min(H, y1)):
        t = (y - y0) / h
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3)) + (255,)
        for x in range(max(0, x0), min(W, x1)):
            px[x, y] = c
    return layer

title_fill = gradient_text(title_x - 10, title_y, title_x + title_w + 10, title_y + 190, (255, 247, 206), (219, 142, 24))
title_fill.putalpha(title_mask)
img = Image.alpha_composite(img, title_fill)

sub_fill = gradient_text(sub_x - 10, sub_y, sub_x + sub_w + 10, sub_y + 60, (255, 250, 224), (240, 186, 86))
sub_fill.putalpha(sub_mask)
img = Image.alpha_composite(img, sub_fill)

# Subtle top-edge sheen on the big title.
shifted = Image.new("L", (W, H), 0)
shifted.paste(title_mask, (0, -3))
sheen_mask = Image.eval(Image.composite(shifted, Image.new("L", (W, H), 0), shifted), lambda a: int(a * 0.18))
sheen = Image.new("RGBA", (W, H), (255, 255, 238, 0))
sheen.putalpha(sheen_mask)
img = Image.alpha_composite(img, sheen)

# Decorative thin rule with a diamond between title and subtitle on the left side.
deco = Image.new("RGBA", (W, H), (0, 0, 0, 0))
dd = ImageDraw.Draw(deco)
line_y = sub_y - 16
line_color = (255, 221, 145, 178)
dd.line([(sub_x, line_y), (sub_x + sub_w // 2 - 16, line_y)], fill=line_color, width=2)
dd.line([(sub_x + sub_w // 2 + 16, line_y), (sub_x + sub_w, line_y)], fill=line_color, width=2)
cd = sub_x + sub_w // 2
dd.polygon([(cd, line_y - 7), (cd + 7, line_y), (cd, line_y + 7), (cd - 7, line_y)], fill=(255, 232, 170, 225))
img = Image.alpha_composite(img, deco)

img.convert("RGB").save(OUT, "PNG")
print("wrote", OUT, img.size)

# Trim to a wide welcome-panel banner (keeps the title, peak and sun) with
# softly rounded corners, paired with the title-free fallback name.
art = ROOT / "art"
art.mkdir(parents=True, exist_ok=True)
crop_h = int(W / 3.75)
wide = img.convert("RGB").crop((0, 0, W, crop_h)).resize((1400, 374), Image.LANCZOS).convert("RGBA")
radius = 16
mask = Image.new("L", (1400 * 4, 374 * 4), 0)
ImageDraw.Draw(mask).rounded_rectangle([0, 0, 1400 * 4 - 1, 374 * 4 - 1], radius=radius * 4, fill=255)
wide.putalpha(mask.resize((1400, 374), Image.LANCZOS))
wide.save(art / "banner.png", "PNG")
print("wrote", art / "banner.png", wide.size)
