#!/usr/bin/env python3
"""Draws UI Suite's simple window frames (window26.png and on) into Suite/Frames.

Each frame is a 96 x 96 RGBA picture with a clear middle. The middle third (32..64) of each side stretches with
the window; the corners stay as drawn. The WindowFrame entry for each is
(name, file, 96, 96, 32, 64, 32, 64, edge). Needs Pillow:  python3 make_simple_frames.py
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

SIZE = 96
OUT = Path(__file__).resolve().parent / "Frames"


def rounded(draw, inset, radius, colour, width):
    draw.rounded_rectangle((inset, inset, SIZE - 1 - inset, SIZE - 1 - inset), radius=radius, outline=colour, width=width)


def corners(draw, colour, length, width, inset):
    a, b = inset, SIZE - 1 - inset
    for (x, y, dx, dy) in ((a, a, 1, 1), (b, a, -1, 1), (a, b, 1, -1), (b, b, -1, -1)):
        draw.line((x, y, x + dx * length, y), fill=colour, width=width)
        draw.line((x, y, x, y + dy * length), fill=colour, width=width)


def thin(colour):
    im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    rounded(d, 3, 6, colour, 2)
    rounded(d, 6, 4, colour[:3] + (90,), 1)
    return im


def double(colour):
    im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rectangle((2, 2, SIZE - 3, SIZE - 3), outline=colour, width=2)
    d.rectangle((7, 7, SIZE - 8, SIZE - 8), outline=colour[:3] + (170,), width=1)
    corners(d, colour, 14, 3, 1)
    return im


def glow(colour):
    base = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(base)
    rounded(d, 6, 8, colour, 3)
    halo = base.filter(ImageFilter.GaussianBlur(3.5))
    im = Image.alpha_composite(halo, halo)
    im = Image.alpha_composite(im, base)
    d = ImageDraw.Draw(im)
    rounded(d, 7, 7, (255, 255, 255, 150), 1)
    return im


def bevel(light, dark):
    im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for i in range(5):
        k = 1 - i / 6
        lc = tuple(int(c * k) for c in light[:3]) + (235,)
        dc = tuple(int(c * k) for c in dark[:3]) + (235,)
        a, b = i + 1, SIZE - 2 - i
        d.line((a, a, b, a), fill=lc)
        d.line((a, a, a, b), fill=lc)
        d.line((a, b, b, b), fill=dc)
        d.line((b, a, b, b), fill=dc)
    return im


def brackets(colour):
    im = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rectangle((4, 4, SIZE - 5, SIZE - 5), outline=colour[:3] + (110,), width=1)
    corners(d, colour, 22, 3, 2)
    return im


# (name, file, picture, edge): the WindowFrame lines are printed for WindowFrame.cs.
FRAMES = [
    ("Thin gold", "window26.png", lambda: thin((226, 186, 92, 255)), 8),
    ("Thin silver", "window27.png", lambda: thin((210, 218, 228, 255)), 8),
    ("Double cyan", "window28.png", lambda: double((96, 214, 236, 255)), 10),
    ("Double gold", "window29.png", lambda: double((232, 190, 96, 255)), 10),
    ("Glow blue", "window30.png", lambda: glow((80, 160, 255, 255)), 14),
    ("Glow magenta", "window31.png", lambda: glow((235, 90, 220, 255)), 14),
    ("Bevel steel", "window32.png", lambda: bevel((205, 214, 226, 255), (70, 76, 88, 255)), 8),
    ("Bevel bronze", "window33.png", lambda: bevel((222, 170, 112, 255), (92, 58, 30, 255)), 8),
    ("Brackets white", "window34.png", lambda: brackets((245, 245, 245, 255)), 10),
    ("Brackets green", "window35.png", lambda: brackets((110, 232, 140, 255)), 10),
]


def main():
    OUT.mkdir(exist_ok=True)
    for name, file, make, edge in FRAMES:
        im = make()
        # A clear middle, as the other frames have.
        clear = Image.new("RGBA", (SIZE - 2 * (edge + 4), SIZE - 2 * (edge + 4)), (0, 0, 0, 0))
        im.paste(clear, (edge + 4, edge + 4))
        im.save(OUT / file, optimize=True)
        print(f'        new("{name}", "{file}", {SIZE}, {SIZE}, 32, 64, 32, 64, {edge}),')


if __name__ == "__main__":
    main()
