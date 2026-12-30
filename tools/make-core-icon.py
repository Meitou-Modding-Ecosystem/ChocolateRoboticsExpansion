"""Makes the power core's inventory icon from its concept picture: python tools/make-core-icon.py <picture.png> (needs Pillow).

The plain background is cut away from the picture's corners inward, then the picture is cropped and fitted, centred, into the item's footprint
(2 x 3 cells at 50 px a cell) and saved as ChocolateRoboticsExpansion/items/icons/cre_core_power_core.png.
"""
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

SIZE = (100, 150)
MARGIN = 0.04
TOLERANCE = 40
KEY = (255, 0, 255)

art = Image.open(sys.argv[1]).convert("RGB")
cut = art.copy()
for corner in ((0, 0), (art.width - 1, 0), (0, art.height - 1), (art.width - 1, art.height - 1)):
    ImageDraw.floodfill(cut, corner, KEY, thresh=TOLERANCE)
mask = ImageChops.difference(cut, Image.new("RGB", art.size, KEY)).convert("L").point(lambda v: 255 if v else 0)
mask = mask.filter(ImageFilter.MinFilter(9))
art.putalpha(mask)
art = art.crop(mask.getbbox())
scale = min(SIZE[0] * (1 - 2 * MARGIN) / art.width, SIZE[1] * (1 - 2 * MARGIN) / art.height)
art = art.resize((round(art.width * scale), round(art.height * scale)), Image.LANCZOS)
icon = Image.new("RGBA", SIZE, (0, 0, 0, 0))
icon.paste(art, ((SIZE[0] - art.width) // 2, (SIZE[1] - art.height) // 2))
out = Path(__file__).parent.parent / "ChocolateRoboticsExpansion/items/icons/cre_core_power_core.png"
icon.save(out)
