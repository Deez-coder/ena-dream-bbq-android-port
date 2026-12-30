# The app icon from ENA_Icon.png (drawn by alpha, privatealpha on Discord): the layers of Android's adaptive icon in unity/Assets/Icon, and a picture of how phones cut it.
# Usage: python tools/icon.py [preview.png] [background colours to compare, e.g. 7d2e32]
import sys, math, os
from PIL import Image, ImageDraw, ImageFont
here = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
BACK = 'ffbb00'      # the yellow of the megaphones in the game's menu
S = 432              # 108 dp at the finest density; phones show at least the middle circle of 66 dp, at most 72 dp
src = Image.open(os.path.join(here, 'ENA_Icon.png')).convert('RGBA'); a = src.getchannel('A'); src = src.crop(a.getbbox())
def around(im):      # smallest circle around the drawing (good enough: walk towards the farthest point)
    a = im.getchannel('A').resize((im.width // 4, im.height // 4)); p = a.load(); pts = []
    for y in range(a.height):
        xs = [x for x in range(a.width) if p[x, y] > 127]
        if xs: pts += [(xs[0], y), (xs[-1], y)]
    x, y = a.width / 2, a.height / 2; step = 1.0
    for _ in range(4000):
        fx, fy = max(pts, key=lambda q: (q[0] - x) ** 2 + (q[1] - y) ** 2); x += (fx - x) * step * .1; y += (fy - y) * step * .1; step *= .998
    return x * 4, y * 4, 4 * max(math.dist(q, (x, y)) for q in pts)
cx, cy, r = around(src); scale = (S * 66 / 108 / 2) / r; big = src.resize((round(src.width * scale), round(src.height * scale)), Image.LANCZOS)
front = Image.new('RGBA', (S, S)); front.alpha_composite(big, (round(S / 2 - cx * scale), round(S / 2 - cy * scale)))
rgb = lambda h: tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)
out = os.path.join(here, 'unity/Assets/Icon'); os.makedirs(out, exist_ok=True)
front.save(out + '/front.png'); Image.new('RGBA', (S, S), rgb(BACK)).save(out + '/back.png')
def cut(shape, back, n=288):      # what a launcher shows: the middle 72 of 108 dp, in its shape
    im = Image.new('RGBA', (S, S), rgb(back)); im.alpha_composite(front); im = im.crop((72, 72, 360, 360)); m = Image.new('L', (n * 4, n * 4)); d = ImageDraw.Draw(m); N = n * 4 - 1
    if shape == 'circle': d.ellipse((0, 0, N, N), fill=255)
    elif shape == 'squircle': d.polygon([(N / 2 * (1 + math.copysign(abs(math.cos(t)) ** .5, math.cos(t))), N / 2 * (1 + math.copysign(abs(math.sin(t)) ** .5, math.sin(t)))) for t in [i * math.pi / 360 for i in range(720)]], fill=255)
    else: d.rounded_rectangle((0, 0, N, N), n * 4 * .2, fill=255)
    im.putalpha(m.resize((n, n), Image.LANCZOS)); return im
cut('squircle', BACK).save(out + '/old.png'); cut('circle', BACK).save(out + '/round.png')      # for the old kinds of icon
if len(sys.argv) > 1:
    cols = sys.argv[2:] or [BACK]; pv = Image.new('RGBA', (3 * 320 + 160, 320 * len(cols)), (32, 36, 48, 255)); d = ImageDraw.Draw(pv)
    for j, c in enumerate(cols):
        for i, s in enumerate(('squircle', 'circle', 'square')): pv.alpha_composite(cut(s, c), (16 + i * 320, 16 + j * 320))
        small = cut('squircle', c).resize((96, 96), Image.LANCZOS); pv.alpha_composite(small, (990, 60 + j * 320)); d.text((990, 170 + j * 320), c, fill='white')
    pv.save(sys.argv[1])
