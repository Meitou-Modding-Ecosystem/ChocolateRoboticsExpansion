"""Draws the limb chips' inventory icons: python tools/make-chip-icons.py (needs Pillow).

Each is a circuit board with gold pins and a coloured die that carries the chip's sign, 100 x 100 px (2 x 2 cells), saved as
ChocolateRoboticsExpansion/items/icons/cre_chip_<name>.png.
Also draws the soft dot of the Shock Palm's sparks, items/particles/cre_shock_palm.png.
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

SCALE = 4
SIZE = 100 * SCALE
SIGNS = {
    "shock": ((58, 140, 255), [[(54, 30), (38, 53), (49, 53), (44, 71), (63, 46), (51, 46), (58, 30)]]),
    "overclock": ((255, 120, 40), [[(34, 33), (49, 50), (34, 67), (43, 67), (58, 50), (43, 33)], [(50, 33), (65, 50), (50, 67), (59, 67), (74, 50), (59, 33)]]),
    "frame": ((150, 165, 175), [[(50, 29), (68, 36), (66, 55), (50, 71), (34, 55), (32, 36)]]),
    "skill": ((190, 90, 255), [[(50, 28), (55, 44), (72, 44), (58, 54), (63, 71), (50, 60), (37, 71), (42, 54), (28, 44), (45, 44)]]),
}


def box(draw, rect, fill, outline=None, radius=3):
    draw.rounded_rectangle([v * SCALE for v in rect], radius * SCALE, fill=fill, outline=outline, width=SCALE)


out = Path(__file__).parent.parent / "ChocolateRoboticsExpansion/items/icons"
for name, (colour, signs) in SIGNS.items():
    icon = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(icon)
    for k in range(6):
        at = 19 + k * 11
        for pin in ((at, 5, at + 6, 95), (5, at, 95, at + 6)):
            box(draw, pin, (196, 160, 84, 255), (110, 84, 36, 255), 1)
    box(draw, (11, 11, 89, 89), (30, 44, 40, 255), (12, 18, 17, 255), 5)
    for k in range(4):
        at = 17 + k * 4
        draw.line([(at * SCALE, 15 * SCALE), (at * SCALE, (26 + 3 * k) * SCALE)], (92, 122, 104, 255), SCALE)
        draw.line([((100 - at) * SCALE, 85 * SCALE), ((100 - at) * SCALE, (74 - 3 * k) * SCALE)], (92, 122, 104, 255), SCALE)
    box(draw, (22, 22, 78, 78), (20, 22, 26, 255), (70, 76, 84, 255), 4)
    glow = Image.new("RGBA", icon.size, (0, 0, 0, 0))
    for sign in signs:
        ImageDraw.Draw(glow).polygon([(x * SCALE, y * SCALE) for x, y in sign], fill=(*colour, 255))
    icon = Image.alpha_composite(icon, glow.filter(ImageFilter.GaussianBlur(4 * SCALE)))
    icon = Image.alpha_composite(icon, glow)
    icon.resize((100, 100), Image.LANCZOS).save(out / f"cre_chip_{name}.png")

dot = Image.new("RGB", (64, 64))
for y in range(64):
    for x in range(64):
        near = max(0, 1 - ((x - 31.5) ** 2 + (y - 31.5) ** 2) ** 0.5 / 31)
        dot.putpixel((x, y), (round(255 * near ** 2.5),) * 3)
dot.save(out.parent / "particles/cre_shock_palm.png")
