"""The icon of Trout-ulator: a brown trout, slender, on the light rounded square of Eel-ditor's and Pho-tuna's icons.
It rises from corner to corner, so that so long a fish is not small.

Usage: py tools/make_icon.py     (needs Pillow; writes src/TroutUlator.App/Assets/app.ico and app-256.png)
"""
import pathlib
from PIL import Image, ImageDraw

S, SS, TILT = 1024, 3, 30
out = pathlib.Path(__file__).resolve().parent.parent / "src/TroutUlator.App/Assets"
fish = Image.new("RGBA", (S * SS, S * SS), (0, 0, 0, 0))
d = ImageDraw.Draw(fish)


def at(x, y):
    return x * SS, y * SS


def curve(*points, n=40):
    """Bezier curves one after another: each begins where the last ended, with three points of its own."""
    line, p0 = [], points[0]
    for i in range(1, len(points), 3):
        p1, p2, p3 = points[i:i + 3]
        line += [at(*((1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t * t * c + t ** 3 * e
                      for a, b, c, e in zip(p0, p1, p2, p3))) for t in (k / n for k in range(n + 1))]
        p0 = p3
    return line


def dot(x, y, r, fill):
    d.ellipse([at(x - r, y - r), at(x + r, y + r)], fill=fill)


OLIVE, GOLD, BELLY = (104, 92, 46, 255), (190, 148, 62, 255), (240, 217, 158, 255)
FIN, DARK, RED = (168, 118, 52, 255), (44, 36, 24, 255), (206, 62, 40, 255)

# The head is at the left, the axis at y = 512. Fins first, the body covers their roots.
d.polygon(curve((880, 484), (925, 462), (965, 430), (992, 398), (980, 470), (980, 554), (992, 626), (965, 594), (925, 562), (880, 540)), fill=FIN)  # broad, hardly forked
d.polygon(curve((452, 420), (470, 372), (490, 345), (512, 326), (560, 345), (592, 385), (606, 432)), fill=FIN)  # back
d.polygon(curve((744, 462), (760, 432), (782, 420), (800, 424), (800, 440), (796, 458), (786, 474)), fill=RED)  # the adipose fin: the mark of the salmon family
d.polygon(curve((300, 585), (330, 640), (372, 668), (414, 672), (408, 640), (390, 606), (366, 588)), fill=FIN)  # chest
d.polygon(curve((540, 600), (560, 648), (592, 676), (630, 684), (628, 650), (616, 612), (600, 590)), fill=FIN)  # belly
d.polygon(curve((710, 566), (722, 618), (748, 646), (784, 656), (786, 620), (780, 580), (768, 552)), fill=FIN)  # behind it

back = curve((36, 520), (90, 452), (230, 404), (440, 404), (640, 404), (780, 462), (890, 480))
under = curve((890, 544), (780, 562), (640, 616), (440, 616), (250, 616), (100, 590), (36, 520))
d.polygon(back + under, fill=GOLD)
d.polygon(back + curve((890, 502), (740, 496), (600, 486), (440, 486), (280, 486), (130, 494), (36, 520)), fill=OLIVE)
d.polygon(under + curve((36, 520), (120, 560), (280, 572), (440, 572), (620, 572), (760, 546), (890, 530)), fill=BELLY)

# The mouth reaches behind the eye, as an old trout's does; the gill cover; the eye.
d.line(curve((44, 526), (90, 540), (130, 546), (176, 546)), fill=DARK, width=9 * SS, joint="curve")
d.line(curve((244, 432), (282, 470), (284, 550), (246, 594)), fill=DARK, width=9 * SS, joint="curve")
dot(146, 486, 25, (250, 240, 205, 255))
dot(146, 486, 14, DARK)

# Dark spots on the back, red ones with a light ring along the side.
for x, y, r in [(318, 440, 13), (372, 466, 14), (424, 434, 14), (476, 468, 14), (530, 438, 13), (584, 470, 14), (636, 452, 12), (690, 478, 12), (746, 488, 11)]:
    dot(x, y, r, DARK)
for x, y in [(340, 522), (430, 528), (520, 526), (610, 526), (700, 522), (784, 516)]:
    dot(x, y, 19, BELLY)
    dot(x, y, 12, RED)

fish = fish.rotate(-TILT, Image.BICUBIC, center=at(512, 512))
img = Image.new("RGBA", (S * SS, S * SS), (0, 0, 0, 0))
ImageDraw.Draw(img).rounded_rectangle([SS * 8, SS * 8, SS * (S - 8), SS * (S - 8)], SS * 200, fill=(226, 236, 243, 255))
img.alpha_composite(fish)

img = img.resize((S, S), Image.LANCZOS)
img.resize((256, 256), Image.LANCZOS).save(out / "app-256.png")
img.save(out / "app.ico", sizes=[(s, s) for s in (16, 20, 24, 32, 40, 48, 64, 128, 256)])
