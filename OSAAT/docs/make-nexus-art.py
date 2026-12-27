"""Generate OSAAT Nexus art from the painted One Skill at a Time banner.

The wide header keeps the supplied banner artwork and title layout, cropped
to the Nexus header ratios. The 16:9 banner and thumbnail reuse the same
painting and title styling, with a short tagline and footer added for the
Nexus listing.

Run from the repository root or from this folder:
    python OSAAT/docs/make-nexus-art.py
"""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[2]
MOD = ROOT / "OSAAT"
SRC = MOD / "docs" / "banner-source.jpg"
OUT = ROOT / "dist" / "nexus"
OUT.mkdir(parents=True, exist_ok=True)

FONT_TITLE = "BOOKOSB.TTF"
FONT_SUB = "constanb.ttf"
FONT_SANS_BOLD = "segoeuib.ttf"
FONT_SANS = "segoeui.ttf"

GOLD_TOP = (255, 247, 206)
GOLD_BOTTOM = (219, 142, 24)
SUB_TOP = (255, 250, 224)
SUB_BOTTOM = (240, 186, 86)
CREAM = (250, 242, 222)
MUTED = (218, 194, 148)


def load_font(name: str, size: int) -> ImageFont.FreeTypeFont:
    for candidate in (name, "georgiab.ttf", "timesbd.ttf", "arialbd.ttf"):
        path = Path("C:/Windows/Fonts") / candidate
        if path.exists():
            try:
                return ImageFont.truetype(str(path), size)
            except Exception:
                pass
    return ImageFont.load_default()


def text_width(draw: ImageDraw.ImageDraw, text: str, font, tracking: int = 0) -> int:
    total = 0
    for i, ch in enumerate(text):
        box = draw.textbbox((0, 0), ch, font=font)
        total += box[2] - box[0]
        if i < len(text) - 1:
            total += tracking
    return total


def draw_tracked(draw: ImageDraw.ImageDraw, xy, text: str, font, fill, tracking: int = 0):
    x, y = xy
    for ch in text:
        box = draw.textbbox((0, 0), ch, font=font)
        draw.text((x - box[0], y), ch, font=font, fill=fill)
        x += (box[2] - box[0]) + tracking
    return x


def gradient_text_mask(size, mask, x0, y0, x1, y1, top, bottom):
    """Vertical two-colour gradient clipped to a text mask."""
    w, h = size
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    px = layer.load()
    span = max(1, y1 - y0)
    for y in range(max(0, y0), min(h, y1)):
        t = (y - y0) / span
        colour = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3)) + (255,)
        for x in range(max(0, x0), min(w, x1)):
            px[x, y] = colour
    layer.putalpha(mask)
    return layer


def overlay_title(
    img: Image.Image,
    block_x: int,
    title_y: int,
    title_size: int,
    sub_size: int,
    tracking: int,
    rule_gap: int,
    center_width: int | None = None,
) -> Image.Image:
    """Draw the OSAAT title + subtitle with the same styling as the source banner."""
    W, H = img.size
    title = "OSAAT"
    subtitle = "One Skill at a Time"
    title_font = load_font(FONT_TITLE, title_size)
    sub_font = load_font(FONT_SUB, sub_size)
    scratch = ImageDraw.Draw(Image.new("L", (10, 10)))

    title_w = text_width(scratch, title, title_font)
    sub_w = text_width(scratch, subtitle, sub_font, tracking)
    if center_width is not None:
        title_x = block_x + (center_width - title_w) // 2
        sub_x = block_x + (center_width - sub_w) // 2
    else:
        block_w = max(title_w, sub_w)
        title_x = block_x + (block_w - title_w) // 2
        sub_x = block_x + (block_w - sub_w) // 2
    sub_y = title_y + int(round(title_size * 1.18))

    title_mask = Image.new("L", (W, H), 0)
    draw_tracked(ImageDraw.Draw(title_mask), (title_x, title_y), title,
                 title_font, 255)
    sub_mask = Image.new("L", (W, H), 0)
    draw_tracked(ImageDraw.Draw(sub_mask), (sub_x, sub_y), subtitle,
                 sub_font, 255, tracking)
    mask = title_mask.copy()
    mask.paste(255, (0, 0), sub_mask)

    # Soft dark shadow behind the lettering so it reads over cloud edges.
    shadow_mask = Image.new("L", (W, H), 0)
    shadow_mask.paste(mask, (0, max(2, title_size // 26)))
    shadow_mask = shadow_mask.filter(ImageFilter.GaussianBlur(max(3, title_size / 22)))
    shadow = Image.new("RGBA", (W, H), (30, 12, 2, 0))
    shadow.putalpha(shadow_mask.point(lambda a: int(a * 0.82)))
    img = Image.alpha_composite(img, shadow)

    # Warm outer glow.
    glow_mask = mask.filter(ImageFilter.GaussianBlur(max(4, title_size / 12)))
    glow = Image.new("RGBA", (W, H), (255, 186, 64, 0))
    glow.putalpha(glow_mask.point(lambda a: int(a * 0.42)))
    img = Image.alpha_composite(img, glow)

    # Dark umber outline.
    outline_px = max(3, int(round(title_size / 20)))
    if outline_px % 2 == 0:
        outline_px += 1  # MaxFilter needs an odd size
    outline_mask = mask.filter(ImageFilter.MaxFilter(outline_px)).filter(
        ImageFilter.GaussianBlur(0.7)
    )
    outline = Image.new("RGBA", (W, H), (58, 26, 4, 0))
    outline.putalpha(outline_mask.point(lambda a: int(a * 0.96)))
    img = Image.alpha_composite(img, outline)

    title_fill = gradient_text_mask(
        (W, H), title_mask, title_x - 10, title_y,
        title_x + title_w + 10, title_y + int(title_size * 1.08),
        GOLD_TOP, GOLD_BOTTOM,
    )
    img = Image.alpha_composite(img, title_fill)

    sub_fill = gradient_text_mask(
        (W, H), sub_mask, sub_x - 10, sub_y,
        sub_x + sub_w + 10, sub_y + int(sub_size * 1.32),
        SUB_TOP, SUB_BOTTOM,
    )
    img = Image.alpha_composite(img, sub_fill)

    # Subtle top-edge sheen on the big title.
    shifted = Image.new("L", (W, H), 0)
    shifted.paste(title_mask, (0, -max(1, title_size // 50)))
    sheen_mask = Image.eval(shifted, lambda a: int(a * 0.18))
    sheen = Image.new("RGBA", (W, H), (255, 255, 238, 0))
    sheen.putalpha(sheen_mask)
    img = Image.alpha_composite(img, sheen)

    # Thin centre rule with a diamond between title and subtitle.
    deco = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    dd = ImageDraw.Draw(deco)
    line_y = sub_y - rule_gap
    line_color = (255, 221, 145, 185)
    half_gap = max(10, rule_gap * 1)
    diamond = max(4, rule_gap // 2)
    centre = sub_x + sub_w // 2
    dd.line([(sub_x, line_y), (centre - half_gap, line_y)], fill=line_color, width=2)
    dd.line([(centre + half_gap, line_y), (sub_x + sub_w, line_y)], fill=line_color, width=2)
    dd.polygon([
        (centre, line_y - diamond), (centre + diamond, line_y),
        (centre, line_y + diamond), (centre - diamond, line_y),
    ], fill=(255, 232, 170, 230))
    img = Image.alpha_composite(img, deco)
    return img


def add_text_shadow(img: Image.Image, xy, text, font, fill, tracking=0,
                    anchor="la", shadow_offset=(0, 4), blur=4, shadow_alpha=190):
    W, H = img.size
    mask = Image.new("L", (W, H), 0)
    md = ImageDraw.Draw(mask)
    if tracking:
        # tracking is only used with left anchors
        draw_tracked(md, xy, text, font, 255, tracking)
    else:
        md.text(xy, text, font=font, fill=255, anchor=anchor)
    shadow_mask = Image.new("L", (W, H), 0)
    shadow_mask.paste(mask, shadow_offset)
    shadow_mask = shadow_mask.filter(ImageFilter.GaussianBlur(blur))
    shadow = Image.new("RGBA", (W, H), (24, 10, 2, 0))
    shadow.putalpha(shadow_mask.point(lambda a: int(a * shadow_alpha / 255)))
    img = Image.alpha_composite(img, shadow)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    if tracking:
        draw_tracked(ld, xy, text, font, fill, tracking)
    else:
        ld.text(xy, text, font=font, fill=fill, anchor=anchor)
    return Image.alpha_composite(img, layer)


def build_header():
    source = Image.open(SRC).convert("RGB")
    W, H = source.size
    # Keep the supplied top-cropped banner composition at the 3.5:1 header ratio.
    crop_h = int(round(W / 3.5))
    scale = 2800 / W
    img = source.crop((0, 0, W, crop_h)).resize((2800, 800), Image.LANCZOS).convert("RGBA")
    img = overlay_title(
        img,
        block_x=int(round(95 * scale)),
        title_y=int(round(62 * scale)),
        title_size=int(round(176 * scale)),
        sub_size=int(round(45 * scale)),
        tracking=int(round(5 * scale)),
        rule_gap=int(round(16 * scale)),
    )

    header = img.convert("RGB")
    header.save(OUT / "OSAAT-header-2800x800.jpg", quality=94)
    header.resize((1400, 400), Image.LANCZOS).save(
        OUT / "OSAAT-header-1400x400.png", "PNG"
    )


def build_banner():
    source = Image.open(SRC).convert("RGB")
    W, H = source.size
    # The source painting is exactly 2:1. Scale to 1080 high and trim the
    # sides equally to 16:9, keeping the sun peak, road and left sky intact.
    scaled_w = int(round(W * 1080 / H))
    painting = source.resize((scaled_w, 1080), Image.LANCZOS)
    left = (scaled_w - 1920) // 2
    img = painting.crop((left, 0, left + 1920, 1080)).convert("RGBA")

    # Darken the bottom gently so the tagline and footer read cleanly.
    grad = Image.new("RGBA", img.size, (0, 0, 0, 0))
    gp = grad.load()
    start_y = 760
    for y in range(start_y, 1080):
        t = (y - start_y) / (1080 - start_y)
        a = int(168 * (t ** 1.35))
        for x in range(img.width):
            gp[x, y] = (18, 9, 3, a)
    img = Image.alpha_composite(img, grad)

    # Overline above the wordmark.
    img = add_text_shadow(
        img, (132, 76), "MELVOR IDLE 2  ·  GAME MODE",
        load_font(FONT_SANS_BOLD, 27), (255, 224, 158, 238),
        tracking=4, shadow_offset=(0, 3), blur=4, shadow_alpha=210,
    )

    img = overlay_title(
        img,
        block_x=124,
        title_y=122,
        title_size=224,
        sub_size=56,
        tracking=7,
        rule_gap=22,
    )

    # Short tagline and footer.
    img = add_text_shadow(
        img, (132, 906), "Choose one skill. Train it to 99. Choose the next.",
        load_font(FONT_SUB, 44), CREAM + (245,),
        shadow_offset=(0, 4), blur=5, shadow_alpha=220,
    )
    footer_font = load_font(FONT_SANS, 20)
    img = add_text_shadow(
        img, (132, 1028), "REQUIRES MELVOR MOD LOADER 0.2.0+",
        footer_font, MUTED + (230,), shadow_offset=(0, 2), blur=3,
    )
    img = add_text_shadow(
        img, (1788, 1028), "THREEAMLATTE",
        footer_font, MUTED + (230,), anchor="ra", shadow_offset=(0, 2), blur=3,
    )

    banner = img.convert("RGB")
    banner.save(OUT / "OSAAT-banner.png", "PNG")


def draw_border(img: Image.Image, inset: int = 14, color=(132, 96, 50, 220),
                width: int = 2) -> Image.Image:
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rounded_rectangle(
        [inset, inset, img.width - inset - 1, img.height - inset - 1],
        radius=18, outline=color, width=width,
    )
    return Image.alpha_composite(img, layer)


def draw_diamond(d: ImageDraw.ImageDraw, cx: float, cy: float, r: float, fill):
    d.polygon(
        [(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)],
        fill=fill,
    )


def build_thumbnail():
    """Dedicated 16:9 thumbnail: centred emblem/title over a darkened painting."""
    W, H = 1280, 720
    source = Image.open(SRC).convert("RGB")
    # Full painting scaled to 1080 high, trimmed to 16:9, then fitted to the card.
    scaled = source.resize((2160, 1080), Image.LANCZOS).crop((120, 0, 2040, 1080))
    fitted = scaled.resize((W, H), Image.LANCZOS)
    bg = fitted.convert("RGBA")

    # Dark warm veil so the gold title and cream chips stay readable.
    veil = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    vp = veil.load()
    for y in range(H):
        t = y / H
        a = int(138 + 62 * t)
        for x in range(W):
            vp[x, y] = (13, 7, 3, min(220, a))
    bg = Image.alpha_composite(bg, veil)
    blurred = bg.filter(ImageFilter.GaussianBlur(1.2))
    img = Image.blend(bg, blurred, 0.55)

    # Emblem + overline.
    emblem = Image.open(MOD / "art" / "save-icon.png").convert("RGBA").resize(
        (92, 92), Image.LANCZOS
    )
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).ellipse(
        [W // 2 - 48, 32, W // 2 + 48, 128], fill=(0, 0, 0, 170)
    )
    img = Image.alpha_composite(img, shadow.filter(ImageFilter.GaussianBlur(10)))
    img.alpha_composite(emblem, (W // 2 - 46, 34))
    img = add_text_shadow(
        img, (W // 2, 142), "MELVOR IDLE 2  ·  GAME MODE",
        load_font(FONT_SANS_BOLD, 22), (255, 221, 156, 240),
        tracking=4, anchor="ma", shadow_offset=(0, 2), blur=4, shadow_alpha=200,
    )

    img = overlay_title(
        img,
        block_x=0,
        title_y=188,
        title_size=182,
        sub_size=48,
        tracking=6,
        rule_gap=18,
        center_width=W,
    )

    # Three compact feature chips.
    chips = ["One skill at a time", "Upgrade materials added to shop", "2.5x shop sell prices"]
    chip_font = load_font(FONT_SANS_BOLD, 22)
    scratch = ImageDraw.Draw(Image.new("L", (10, 10)))
    widths = [int(text_width(scratch, text, chip_font)) + 76 for text in chips]
    gap = 20
    x = (W - (sum(widths) + gap * (len(chips) - 1))) // 2
    y = 528
    for text, chip_w in zip(chips, widths):
        layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        ld = ImageDraw.Draw(layer)
        ld.rounded_rectangle(
            [x, y, x + chip_w, y + 54], radius=27,
            fill=(20, 12, 6, 228), outline=(132, 96, 50, 240), width=2,
        )
        draw_diamond(ld, x + 30, y + 27, 6, GOLD_TOP)
        ld.text((x + 48, y + 27), text, font=chip_font,
                fill=CREAM + (248,), anchor="lm")
        img = Image.alpha_composite(img, layer)
        x += chip_w + gap

    footer_font = load_font(FONT_SANS, 16)
    img = add_text_shadow(
        img, (48, 676), "REQUIRES MELVOR MOD LOADER 0.2.0+",
        footer_font, (218, 192, 146, 235),
        shadow_offset=(0, 1), blur=2, shadow_alpha=160,
    )
    img = add_text_shadow(
        img, (W - 48, 676), "THREEAMLATTE",
        footer_font, (218, 192, 146, 235), anchor="ra",
        shadow_offset=(0, 1), blur=2, shadow_alpha=160,
    )
    img = draw_border(img, 14, color=(132, 96, 50, 220), width=2)

    thumb = img.convert("RGB")
    thumb.save(OUT / "OSAAT-thumbnail.png", "PNG")
    thumb.resize((640, 360), Image.LANCZOS).save(
        OUT / "OSAAT-thumbnail-640.jpg", quality=93
    )


build_header()
build_banner()
build_thumbnail()
print("generated OSAAT Nexus art")
