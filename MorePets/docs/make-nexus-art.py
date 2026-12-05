from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
import pathlib
import random

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT / "dist" / "nexus"
OUT.mkdir(parents=True, exist_ok=True)
DOCS = ROOT / "MorePets" / "docs"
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

SKILL_DIR = ROOT / "MorePets" / "skillpets"
ICON_DIR = ROOT / "MorePets" / "icons"

PETS = [
    ("Shooty", "Astrology", SKILL_DIR / "astrologypet.png"),
    ("Jinx", "Magic", SKILL_DIR / "magicpet.png"),
    ("Pip", "Prayer", SKILL_DIR / "prayerpet.png"),
    ("Aaron", "Defence", SKILL_DIR / "defencepet.png"),
    ("Sparrow", "Ranged", SKILL_DIR / "rangedpet.png"),
    ("Arya", "Slayer", SKILL_DIR / "slayerpet.png"),
    ("Toby", "Hitpoints", SKILL_DIR / "hitpointspet.png"),
]

# Mixed line-up for the Nexus thumbnail and header: four skill pets and four
# dungeon boss pets, alternating so both sides of the mod are represented.
FEATURED = [
    ("Shooty", "Astrology", SKILL_DIR / "astrologypet.png"),
    ("Eraxi", "Dungeon Boss", ICON_DIR / "Eraxi.png"),
    ("Jinx", "Magic", SKILL_DIR / "magicpet.png"),
    ("KBD", "Dungeon Boss", ICON_DIR / "KingBlackDragon.png"),
    ("Pip", "Prayer", SKILL_DIR / "prayerpet.png"),
    ("Morgis", "Dungeon Boss", ICON_DIR / "Morgis.png"),
    ("Toby", "Hitpoints", SKILL_DIR / "hitpointspet.png"),
    ("Kraken", "Dungeon Boss", ICON_DIR / "Kraken.png"),
]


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


def load_pet(path):
    im = Image.open(path).convert("RGBA")
    bbox = im.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox()
    return im.crop(bbox) if bbox else im


def fit(im, max_w, max_h):
    scale = min(max_w / im.width, max_h / im.height)
    return im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)


def medallion(im, pet, cx, cy, diameter, ring=GOLD, panel=PANEL):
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

    art = fit(pet, r * 1.45, r * 1.45)
    im.alpha_composite(art, (int(cx - art.width / 2), int(cy - art.height / 2)))


def chips(d, cx, y, size, items):
    f = font(FONT_SEMI, size)
    text = "   •   ".join(items)
    d.text((cx, y), text, font=f, fill=DIM, anchor="ma")


def build_card(w, h, labels=False, path=None):
    im = background((w, h))
    s = h / 720
    draw_border(im, max(12, int(18 * s)))
    d = ImageDraw.Draw(im)

    overline(d, w / 2, int(30 * s), int(15 * s), "MELVOR IDLE 2  •  PETS")
    two_tone_title(d, w / 2, int(52 * s), "More ", "Pets", int(86 * s))
    d.text((w / 2, int(150 * s)), "Dungeon boss pets and custom art for the missing skill pets.",
           font=font(FONT_SEMI, int(24 * s)), fill=MUTED, anchor="ma")

    if labels:
        dsize = int(140 * s)
        layouts = [(FEATURED, int(330 * s))]
    else:
        dsize = int(190 * s)
        layouts = [(FEATURED[:4], int(295 * s)), (FEATURED[4:], int(500 * s))]

    for row, cy in layouts:
        if labels:
            margin = max(int(70 * s), int(dsize / 2 + 26 * s))
            spacing = (w - margin * 2) / (len(row) - 1)
            centres = [margin + spacing * i for i in range(len(row))]
        else:
            spacing = 300 * s
            start = (w - spacing * (len(row) - 1)) / 2
            centres = [start + spacing * i for i in range(len(row))]

        for (name, skill, pet_path), cx in zip(row, centres):
            medallion(im, load_pet(pet_path), cx, cy, dsize)
            if labels:
                d.text((cx, cy + dsize * 0.66), name, font=font(FONT_BOLD, int(20 * s)),
                       fill=CREAM, anchor="ma")
                d.text((cx, cy + dsize * 0.66 + int(25 * s)), skill, font=font(FONT_SEMI, int(16 * s)),
                       fill=MUTED, anchor="ma")

    if labels:
        d.text((w / 2, int(560 * s)), "Includes matching silhouettes for unowned pets.",
               font=font(FONT_SEMI, int(17 * s)), fill=GOLD_SOFT, anchor="ma")

    chips(d, w / 2, int((h / s - 42) * s), int(14 * s),
          ["12 BOSS PETS", "7 SKILL PETS", "PERMANENT BONUSES"])

    if path:
        im.convert("RGB").save(path, quality=95)
    return im


def build_header(w=2800, h=800, path=None):
    im = background((w, h), stars=220)
    draw_border(im, 22)
    d = ImageDraw.Draw(im)
    overline(d, w / 2, 54, 26, "MELVOR IDLE 2  •  PETS")
    two_tone_title(d, w / 2, 92, "More ", "Pets", 150)
    d.text((w / 2, 300), "Dungeon boss pets and custom art for the missing skill pets.",
           font=font(FONT_SEMI, 38), fill=MUTED, anchor="ma")

    dsize = 280
    cy = 580
    margin = 220
    spacing = (w - margin * 2) / (len(FEATURED) - 1)
    for i, (_, _, pet_path) in enumerate(FEATURED):
        medallion(im, load_pet(pet_path), margin + spacing * i, cy, dsize)

    if path:
        im.convert("RGB").save(path, quality=95)
    return im


def build_showcase(w=1600, h=720, path=None):
    im = background((w, h), stars=180)
    draw_border(im, 20)
    d = ImageDraw.Draw(im)

    overline(d, w / 2, 34, 16, "MELVOR IDLE 2  •  MORE PETS")
    two_tone_title(d, w / 2, 56, "Custom ", "skill pet art", 64)
    d.text((w / 2, 150),
           "The base-game skill pets whose official art is missing, drawn in the game's flat pet style.",
           font=font(FONT_SEMI, 21), fill=MUTED, anchor="ma")

    dsize = 174
    cy = 330
    margin = 120
    spacing = (w - margin * 2) / (len(PETS) - 1)
    for i, (name, skill, file) in enumerate(PETS):
        cx = margin + spacing * i
        medallion(im, load_pet(file), cx, cy, dsize)
        d.text((cx, 442), name, font=font(FONT_BOLD, 21), fill=CREAM, anchor="ma")
        d.text((cx, 470), skill, font=font(FONT_SEMI, 16), fill=MUTED, anchor="ma")

    d.text((w / 2, 556), "Astrology also includes a Storybook style.",
           font=font(FONT_SEMI, 18), fill=GOLD_SOFT, anchor="ma")
    d.text((w / 2, 588),
           "Custom art is used only while the game has no official art for that pet.",
           font=font(FONT_SEMI, 16), fill=DIM, anchor="ma")
    d.text((w / 2, 646), "MORE PETS", font=font(FONT_SEMI, 13), fill=DIM, anchor="ma")

    if path:
        im.convert("RGB").save(path)
    return im


card = build_card(1280, 720, labels=False)
card.convert("RGB").save(OUT / "MorePets-thumbnail.png")
card.resize((640, 360), Image.LANCZOS).convert("RGB").save(OUT / "MorePets-thumbnail-640.jpg", quality=92)

banner = build_card(1920, 1080, labels=True)
banner.convert("RGB").save(OUT / "MorePets-banner.png")

header = build_header()
header.convert("RGB").save(OUT / "MorePets-header-2800x800.jpg", quality=92)
header.resize((1400, 400), Image.LANCZOS).convert("RGB").save(OUT / "MorePets-header-1400x400.png")

showcase = build_showcase()
showcase.convert("RGB").save(DOCS / "skill-pets-showcase.png")
print("generated")
