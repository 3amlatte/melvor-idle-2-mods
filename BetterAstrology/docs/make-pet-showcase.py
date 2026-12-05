from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
import pathlib
import random

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "BetterAstrology" / "docs" / "pet-showcase.png"
PET = ROOT / "BetterAstrology" / "pet.png"
BG = ROOT / "MelvorTown" / "art" / "bg-tier1.png"

FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
FONT_SEMI = r"C:\Windows\Fonts\segoeui.ttf"

GOLD = (232, 194, 106)
CREAM = (242, 236, 224)
MUTED = (196, 188, 176)
DIM = (150, 142, 130)
BORDER = (94, 69, 40)
PANEL = (18, 16, 12)


def font(path, size):
    return ImageFont.truetype(path, size)


def background(size, stars=150):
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


im = background((1000, 360))
d = ImageDraw.Draw(im)

panel = (34, 28, 966, 332)
d.rounded_rectangle(panel, radius=14, fill=(*PANEL, 245), outline=BORDER, width=2)

# Owl pet inside a soft gold ring.
owl = Image.open(PET).convert("RGBA")
owl.thumbnail((214, 214), Image.LANCZOS)
cx, cy = 180, 180
d.ellipse([cx - 118, cy - 118, cx + 118, cy + 118], fill=(12, 11, 9, 255),
          outline=GOLD, width=2)
d.ellipse([cx - 105, cy - 105, cx + 105, cy + 105], outline=(94, 69, 40), width=1)
im.alpha_composite(owl, (cx - owl.width // 2, cy - owl.height // 2))

# Text block.
x = 335
d.text((x, 66), "Custom Astrology pet icon", font=font(FONT_BOLD, 44), fill=CREAM)
d.text((x, 122), "The included owl art appears in the next-unlock ETA row",
       font=font(FONT_SEMI, 22), fill=MUTED)
d.text((x, 152), "when the game's Shooty graphic is missing.",
       font=font(FONT_SEMI, 22), fill=MUTED)

bullets = [
    ("On by default", "Turn it off in settings to use the Astrology icon."),
    ("Replaceable", "Replace pet.png with your own PNG."),
    ("Cross-platform", "Works on Windows and macOS."),
]
y = 202
for title, body in bullets:
    d.ellipse([x, y + 7, x + 9, y + 16], fill=GOLD)
    d.text((x + 22, y), title, font=font(FONT_BOLD, 19), fill=GOLD)
    d.text((x + 185, y + 1), body, font=font(FONT_SEMI, 17), fill=MUTED)
    y += 36

d.text((x, 306), "Better Astrology", font=font(FONT_SEMI, 14), fill=DIM)

im.convert("RGB").save(OUT)
print(OUT)


