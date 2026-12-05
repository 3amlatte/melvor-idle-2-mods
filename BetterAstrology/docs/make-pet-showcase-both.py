from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
import pathlib
import random

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "BetterAstrology" / "docs" / "pet-showcase.png"
FLAT = ROOT / "BetterAstrology" / "pet.png"
STORY = ROOT / "BetterAstrology" / "pet-storybook.png"
BG = ROOT / "MelvorTown" / "art" / "bg-tier1.png"

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_SEMI = r"C:\Windows\Fonts\segoeui.ttf"

GOLD = (232, 194, 106)
CREAM = (242, 236, 224)
MUTED = (196, 188, 176)
DIM = (150, 142, 130)
BORDER = (94, 69, 40)
PANEL = (18, 16, 12)

W, H = 1200, 420


def font(path, size):
    return ImageFont.truetype(path, size)


def background(size, stars=170):
    w, h = size
    base = Image.open(BG).convert("L")
    scale = max(w / base.width, h / base.height)
    base = base.resize((int(base.width * scale) + 1, int(base.height * scale) + 1), Image.LANCZOS)
    left = (base.width - w) // 2
    top = (base.height - h) // 2
    base = base.crop((left, top, left + w, top + h)).filter(ImageFilter.GaussianBlur(9))
    base = ImageOps.colorize(base, black=(5, 4, 3), white=(42, 34, 22)).convert("RGB")
    base = Image.blend(base, Image.new("RGB", size, (10, 9, 7)), 0.66)

    rad = Image.radial_gradient("L").resize((w, h), Image.LANCZOS)
    black = Image.new("RGB", size, (0, 0, 0))
    base = Image.composite(black, base, rad.point(lambda v: int(v * 0.58)))

    detail = Image.new("RGBA", size, (0, 0, 0, 0))
    dd = ImageDraw.Draw(detail)
    random.seed(11)
    for _ in range(stars):
        x = random.randrange(w)
        y = random.randrange(h)
        a = random.randint(18, 80)
        r = random.choice([0, 0, 0, 1, 1])
        dd.ellipse([x - r, y - r, x + r, y + r], fill=(242, 236, 224, a))
    return Image.alpha_composite(base.convert("RGBA"), detail)


im = background((W, H))
d = ImageDraw.Draw(im)

panel = (30, 22, W - 30, H - 22)
d.rounded_rectangle(panel, radius=14, fill=(*PANEL, 245), outline=BORDER, width=2)

# Two owl portraits.
for cx, path, label in (
    (175, FLAT, "Flat - default"),
    (445, STORY, "Storybook"),
):
    owl = Image.open(path).convert("RGBA")
    owl.thumbnail((200, 200), Image.LANCZOS)
    cy = 180
    d.ellipse([cx - 112, cy - 112, cx + 112, cy + 112], fill=(12, 11, 9, 255),
              outline=GOLD, width=2)
    d.ellipse([cx - 100, cy - 100, cx + 100, cy + 100], outline=(94, 69, 40), width=1)
    im.alpha_composite(owl, (cx - owl.width // 2, cy - owl.height // 2))
    tw = d.textlength(label, font=font(FONT_BOLD, 19))
    d.text((cx - tw / 2, 310), label, font=font(FONT_BOLD, 19), fill=GOLD)

# Text block.
x = 625
d.text((x, 58), "Two Astrology pet styles", font=font(FONT_BOLD, 40), fill=CREAM)
d.text((x, 110), "Choose either one in the Pet art setting.", font=font(FONT_SEMI, 21), fill=MUTED)

bullets = [
    ("Flat", "Default. Matches the game's pet style."),
    ("Storybook", "The original detailed owl art."),
    ("Game icon", "Use the game's own icon instead."),
]
y = 166
for title, body in bullets:
    d.ellipse([x, y + 8, x + 9, y + 17], fill=GOLD)
    d.text((x + 22, y), title, font=font(FONT_BOLD, 20), fill=GOLD)
    d.text((x + 142, y + 1), body, font=font(FONT_SEMI, 18), fill=MUTED)
    y += 44

d.text((x, 340), "Better Astrology", font=font(FONT_SEMI, 14), fill=DIM)

im.convert("RGB").save(OUT)
print(OUT)
