"""Generate *-silhouette.png files for the custom base-skill pet art.

Put the colour images in MorePets/skillpets as <skill>pet.png, then run:
    python MorePets/make-silhouettes.py
"""

from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent / "skillpets"

for p in sorted(ROOT.glob("*pet.png")):
    if p.stem.endswith("-silhouette"):
        continue

    image = Image.open(p).convert("RGBA")
    silhouette = Image.new("RGBA", image.size, (26, 18, 11, 0))
    silhouette.putalpha(image.getchannel("A"))
    out = p.with_name(p.stem + "-silhouette.png")
    silhouette.save(out)
    print(f"wrote {out.name}")
