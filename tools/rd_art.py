# R&D screen art for Handsome Jack (original drawings). Usage: python rd_art.py <out dir>
"""R&D screen art: ink-outlined, cel-shaded UI kit and upgrade glyphs (original drawings). Writes rd_*.png."""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy import ndimage

OUT = sys.argv[1] if len(sys.argv) > 1 else '/home/claude/work/rd_art'
os.makedirs(OUT, exist_ok=True)
S = 512                 # glyph working size
YEL = (255, 199, 44)
INK = (12, 12, 14)
STEEL = (22, 27, 33)
STEEL2 = (36, 43, 51)
GREY = (70, 76, 84)

def save(img, name, size=None):
    if size: img = img.resize(size, Image.LANCZOS)
    img.save(os.path.join(OUT, name))

# ---------------------------------------------------------------- glyph composition
def compose(mask, ink=26, shade=True, size=128):
    """mask: L image (255 = shape, 0 = background or cut). Returns RGBA: white shape, black ink outline,
    cel shadow on the lower-right rim with halftone dots."""
    m = np.array(mask) > 127
    dist = ndimage.distance_transform_edt(~m)
    outer = dist <= ink
    a = np.zeros((S, S, 4), np.float32)
    a[outer] = (*INK, 255)
    col = np.ones((S, S), np.float32)
    if shade:
        sh = np.roll(np.roll(m, -30, 0), -30, 1)
        rim = m & ~sh
        yy, xx = np.mgrid[0:S, 0:S]
        dots = ((xx % 22 - 11) ** 2 + (yy % 22 - 11) ** 2) < 30
        col[rim] = 0.74
        col[rim & dots] = 0.55
    inner = m
    a[inner, 0] = 255 * col[inner]; a[inner, 1] = 255 * col[inner]; a[inner, 2] = 255 * col[inner]; a[inner, 3] = 255
    img = Image.fromarray(a.astype(np.uint8), 'RGBA')
    return img.resize((size, size), Image.LANCZOS)

def canvas():
    im = Image.new('L', (S, S), 0)
    return im, ImageDraw.Draw(im)

C = S // 2
def P(*pts): return [(C + x, C + y) for x, y in pts]
def circ(d, x, y, r, fill=255): d.ellipse([C + x - r, C + y - r, C + x + r, C + y + r], fill=fill)
def ring(d, x, y, r, w, fill=255):
    circ(d, x, y, r, fill); circ(d, x, y, r - w, 0 if fill else 255)
def rect(d, x0, y0, x1, y1, fill=255): d.rectangle([C + x0, C + y0, C + x1, C + y1], fill=fill)
def rrect(d, x0, y0, x1, y1, r, fill=255): d.rounded_rectangle([C + x0, C + y0, C + x1, C + y1], r, fill=fill)
def line(d, pts, w, fill=255): d.line(P(*pts), fill=fill, width=w, joint='curve')
def poly(d, *pts, fill=255): d.polygon(P(*pts), fill=fill)
def star(d, x, y, r1, r2, n, rot=-90, fill=255):
    pts = []
    for i in range(n * 2):
        r = r1 if i % 2 == 0 else r2
        a = math.radians(rot + i * 180 / n)
        pts.append((x + r * math.cos(a), y + r * math.sin(a)))
    poly(d, *pts, fill=fill)
def bolt(d, x, y, s, fill=255):
    poly(d, (x - 30 * s, y - 120 * s), (x + 60 * s, y - 120 * s), (x + 10 * s, y - 20 * s), (x + 60 * s, y - 20 * s),
         (x - 50 * s, y + 130 * s), (x - 10 * s, y + 10 * s), (x - 60 * s, y + 10 * s), fill=fill)
def chamfer_rect(d, x0, y0, x1, y1, c, fill=255):
    poly(d, (x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c), fill=fill)
def gear(d, x, y, r, teeth=8, hole=0.4, fill=255):
    pts = []
    for i in range(teeth * 4):
        a = 2 * math.pi * i / (teeth * 4)
        rr = r if (i % 4) in (0, 1) else r * 0.78
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    poly(d, *pts, fill=fill)
    if hole: circ(d, x, y, r * hole, 0)
def shield_shape(d, x, y, s, fill=255):
    poly(d, (x, y - 150 * s), (x + 120 * s, y - 105 * s), (x + 110 * s, y + 30 * s), (x, y + 150 * s),
         (x - 110 * s, y + 30 * s), (x - 120 * s, y - 105 * s), fill=fill)
def arrow(d, pts, w, head=60, fill=255):
    line(d, pts, w, fill)
    (x0, y0), (x1, y1) = pts[-2], pts[-1]
    a = math.atan2(y1 - y0, x1 - x0)
    tip = (x1 + math.cos(a) * head * 0.6, y1 + math.sin(a) * head * 0.6)
    l = (x1 + math.cos(a + 2.4) * head, y1 + math.sin(a + 2.4) * head)
    r = (x1 + math.cos(a - 2.4) * head, y1 + math.sin(a - 2.4) * head)
    poly(d, tip, l, r, fill=fill)

G = {}
def glyph(name):
    def deco(fn): G[name] = fn; return fn
    return deco

@glyph('plating')
def _(d):
    shield_shape(d, 0, 0, 1.25)
    for y in (-60, 20): rect(d, -110, y, 110, y + 14, 0)
    for x, y in ((-70, -100), (70, -100), (-70, 70), (70, 70), (0, 130)): circ(d, x, y, 12, 0)
@glyph('crosshair')
def _(d):
    ring(d, 0, 0, 150, 34); ring(d, 0, 0, 62, 26)
    for a in range(4):
        ang = a * math.pi / 2
        x, y = math.cos(ang), math.sin(ang)
        line(d, [(x * 70, y * 70), (x * 190, y * 190)], 34)
    circ(d, 0, 0, 14)
@glyph('digistruct')
def _(d):
    poly(d, (0, -150), (130, -75), (0, 0), (-130, -75)); poly(d, (-130, -75), (0, 0), (0, 160), (-130, 85)); poly(d, (130, -75), (0, 0), (0, 160), (130, 85))
    line(d, [(0, 0), (0, 160)], 12, 0); line(d, [(-130, -75), (0, 0), (130, -75)], 12, 0)
    for x, y in ((-170, -170), (175, -140), (-185, 140), (170, 170)): rect(d, x - 14, y - 14, x + 14, y + 14)
@glyph('sync')
def _(d):
    d.arc([C - 150, C - 150, C + 150, C + 150], 200, 340, fill=255, width=44)
    d.arc([C - 150, C - 150, C + 150, C + 150], 20, 160, fill=255, width=44)
    poly(d, (120, -150), (200, -50), (90, -40)); poly(d, (-120, 150), (-200, 50), (-90, 40))
@glyph('antenna')
def _(d):
    poly(d, (0, -60), (70, 190), (30, 190), (0, 90), (-30, 190), (-70, 190))
    circ(d, 0, -80, 34)
    for r in (110, 175):
        d.arc([C - r, C - 80 - r, C + r, C - 80 + r], 205, 335, fill=255, width=30)
@glyph('magazine')
def _(d):
    poly(d, (-70, -170), (60, -170), (110, 170), (-20, 170))
    for i in range(4): rect(d, -40 + i * 10, -120 + i * 70, 60 + i * 10, -100 + i * 70, 0)
    poly(d, (-60, -200), (40, -200), (50, -170), (-70, -170))
@glyph('grenade')
def _(d):
    circ(d, 0, 40, 135)
    rect(d, -50, -150, 50, -90); poly(d, (40, -140), (150, -170), (160, -140), (60, -110))
    ring(d, -75, -165, 38, 14)
    for y in (-10, 70): rect(d, -130, y, 130, y + 12, 0)
    rect(d, -6, -80, 6, 170, 0)
@glyph('scope')
def _(d):
    rrect(d, -190, -55, 120, 55, 30); circ(d, 140, 0, 90); circ(d, 140, 0, 55, 0)
    rect(d, -60, 55, -20, 120); rect(d, 20, 55, 60, 120)
    line(d, [(140, -40), (140, 40)], 10); line(d, [(100, 0), (180, 0)], 10)
@glyph('crit')
def _(d):
    star(d, 0, 0, 200, 80, 8, rot=-90)
    star(d, 0, 0, 90, 40, 8, rot=-67, fill=0)
    circ(d, 0, 0, 28)
@glyph('chevrons')
def _(d):
    for y in (-130, -20, 90):
        poly(d, (-150, y + 40), (0, y - 40), (150, y + 40), (150, y + 100), (0, y + 20), (-150, y + 100))
@glyph('fuse')
def _(d):
    circ(d, -10, 50, 140)
    line(d, [(60, -60), (110, -110), (150, -170)], 30)
    star(d, 165, -190, 70, 25, 6)
    rect(d, -100, 30, 80, 60, 0)
@glyph('blast')
def _(d):
    star(d, 0, 0, 210, 110, 11, rot=-80)
    star(d, 0, 0, 120, 60, 9, rot=-60, fill=0)
    circ(d, 0, 0, 50)
@glyph('leap')
def _(d):
    d.arc([C - 200, C - 120, C + 140, C + 330], 190, 300, fill=255, width=44)
    arrow(d, [(40, -105), (120, -80)], 44, head=95)
    rect(d, -200, 150, 200, 185)
@glyph('flame')
def _(d):
    poly(d, (0, -200), (60, -90), (130, -120), (150, 30), (110, 150), (0, 195), (-110, 150), (-150, 30), (-110, -70), (-60, -20))
    poly(d, (0, -40), (55, 50), (40, 130), (0, 155), (-40, 130), (-55, 60), fill=0)
    poly(d, (0, 30), (28, 90), (0, 135), (-28, 90))
@glyph('chain')
def _(d):
    for (x, y) in ((-95, 60), (95, -60)):
        d.rounded_rectangle([C + x - 120, C + y - 65, C + x + 120, C + y + 65], 65, fill=255)
        d.rounded_rectangle([C + x - 75, C + y - 25, C + x + 75, C + y + 25], 25, fill=0)
    rect(d, -60, -18, 60, 18)
@glyph('barrage')
def _(d):
    for i, x in enumerate((-120, 0, 120)):
        y = -40 + (i % 2) * 70
        poly(d, (x, y - 140), (x + 38, y - 90), (x + 38, y + 90), (x - 38, y + 90), (x - 38, y - 90))
        poly(d, (x - 38, y + 90), (x - 60, y + 130), (x + 60, y + 130), (x + 38, y + 90))
@glyph('brace')
def _(d):
    rect(d, -150, -170, 150, -60); poly(d, (-120, -60), (-40, -60), (-110, 150), (-190, 150)); poly(d, (120, -60), (40, -60), (110, 150), (190, 150))
    rect(d, -220, 150, -80, 190); rect(d, 80, 150, 220, 190)
    rect(d, -110, -130, 110, -100, 0)
@glyph('slug')
def _(d):
    poly(d, (-190, -40), (90, -40), (190, 0), (90, 40), (-190, 40))
    for x in (-150, -110): rect(d, x, -40, x + 14, 40, 0)
    star(d, 150, 0, 120, 55, 7, rot=0)
    poly(d, (-190, -40), (90, -40), (190, 0), (90, 40), (-190, 40))
@glyph('optics')
def _(d):
    for x in (-95, 95):
        circ(d, x, 30, 105); circ(d, x, 30, 60, 0)
        circ(d, x - 18, 10, 16)
    rect(d, -40, -40, 40, 20); rect(d, -150, -120, -40, -60); rect(d, 40, -120, 150, -60)
@glyph('thunder')
def _(d):
    bolt(d, -60, 0, 1.15); bolt(d, 95, 20, 0.85)
@glyph('shield')
def _(d):
    shield_shape(d, 0, 0, 1.3)
    shield_shape(d, 0, 0, 0.95, fill=0)
    shield_shape(d, 0, 0, 0.75)
    rect(d, -12, -100, 12, 100, 0); rect(d, -80, -20, 80, 4, 0)
@glyph('bait')
def _(d):
    poly(d, (-170, -60), (-60, -60), (130, -170), (130, 170), (-60, 60), (-170, 60))
    rect(d, -140, 60, -90, 150)
    for r in (60, 110):
        d.arc([C + 140 - r, C - r, C + 140 + r, C + r], 300, 60, fill=255, width=26)
@glyph('pellets')
def _(d):
    for (x, y, r) in ((-110, -100, 58), (40, -130, 52), (150, -30, 55), (-150, 50, 52), (-10, 20, 60), (120, 120, 52), (-60, 150, 50)):
        circ(d, x, y, r)
        circ(d, x - r * 0.3, y - r * 0.3, r * 0.22, 0)
@glyph('recharge')
def _(d):
    shield_shape(d, 0, 10, 0.95)
    d.arc([C - 190, C - 190, C + 190, C + 190], 200, 470, fill=255, width=36)
    poly(d, (-175, -95), (-90, -165), (-200, -185))
    line(d, [(0, -60), (0, 80)], 30, 0); line(d, [(-70, 10), (70, 10)], 30, 0)
@glyph('bulwark')
def _(d):
    shield_shape(d, -40, 20, 1.05)
    arrow(d, [(40, -30), (190, -150)], 40, head=85)
    arrow(d, [(60, 70), (200, 30)], 32, head=70)
    rect(d, -52, -90, -28, 120, 0)
@glyph('bubble')
def _(d):
    d.pieslice([C - 200, C - 160, C + 200, C + 240], 180, 360, fill=255)
    d.pieslice([C - 160, C - 120, C + 160, C + 200], 180, 360, fill=0)
    rect(d, -210, 40, 210, 80)
    rect(d, -40, -10, 40, 40); circ(d, 0, -30, 30)
    d.arc([C - 130, C - 90, C + 130, C + 170], 210, 250, fill=255, width=16)
@glyph('capacitor')
def _(d):
    rrect(d, -110, -150, 110, 170, 30); rect(d, -50, -190, 50, -150)
    rect(d, -70, -110, 70, 130, 0)
    bolt(d, 0, 10, 0.75)
@glyph('arc')
def _(d):
    line(d, [(-190, -150), (-110, -60), (-150, 0), (-40, 60)], 34)
    line(d, [(-40, 60), (60, -20), (40, 60), (190, 130)], 34)
    line(d, [(60, -20), (150, -150)], 28)
    for (x, y) in ((-190, -150), (190, 130), (150, -150)): circ(d, x, y, 40)
@glyph('link')
def _(d):
    d.rounded_rectangle([C - 200, C - 70, C + 20, C + 70], 70, fill=255)
    d.rounded_rectangle([C - 20, C - 70, C + 200, C + 70], 70, fill=255)
    d.rounded_rectangle([C - 155, C - 28, C - 30, C + 28], 28, fill=0)
    d.rounded_rectangle([C + 30, C - 28, C + 155, C + 28], 28, fill=0)
    bolt(d, 0, 0, 0.6)
@glyph('network')
def _(d):
    pts = [(0, -150), (150, -40), (95, 140), (-95, 140), (-150, -40)]
    for i in range(5):
        for j in range(i + 1, 5):
            line(d, [pts[i], pts[j]], 18)
    for p in pts: circ(d, p[0], p[1], 50)
    circ(d, 0, 10, 60)
@glyph('keycard')
def _(d):
    rrect(d, -170, -120, 170, 120, 24); rect(d, -170, -70, 170, -30, 0)
    rect(d, -130, 10, -20, 80, 0); rect(d, 20, 10, 130, 30, 0); rect(d, 20, 55, 100, 75, 0)
@glyph('keycard2')
def _(d):
    rrect(d, -170, -120, 170, 120, 24); rect(d, -170, -70, 170, -30, 0)
    star(d, -70, 45, 55, 22, 5); rect(d, 20, 10, 130, 30, 0); rect(d, 20, 55, 100, 75, 0)
@glyph('rocket')
def _(d):
    poly(d, (0, -200), (60, -110), (60, 90), (-60, 90), (-60, -110))
    poly(d, (-60, 20), (-130, 110), (-130, 150), (-60, 100)); poly(d, (60, 20), (130, 110), (130, 150), (60, 100))
    poly(d, (-40, 90), (40, 90), (0, 190))
    circ(d, 0, -60, 26, 0)
@glyph('planet')
def _(d):
    circ(d, 0, 0, 120)
    d.ellipse([C - 220, C - 55, C + 220, C + 55], outline=255, width=30)
    d.ellipse([C - 205, C - 42, C + 205, C + 42], fill=0)
    d.chord([C - 120, C - 120, C + 120, C + 120], 180, 360, fill=255)
    rect(d, -120, -60, 120, -40, 0)
@glyph('wrench')
def _(d):
    line(d, [(-130, 140), (60, -50)], 60)
    circ(d, 100, -95, 95); circ(d, 140, -135, 55, 0)
    poly(d, (130, -200), (200, -130), (165, -95), (95, -165), fill=0)
    circ(d, -130, 140, 50)
@glyph('swarm')
def _(d):
    for (x, y, s) in ((-110, -90, 1.0), (110, -60, 0.85), (0, 110, 0.95)):
        d.ellipse([C + x - 80 * s, C + y - 50 * s, C + x + 80 * s, C + y + 50 * s], fill=255)
        circ(d, x, y, 22 * s, 0)
        line(d, [(x - 120 * s, y - 40 * s), (x - 70 * s, y - 10 * s)], int(18 * s))
        line(d, [(x + 120 * s, y - 40 * s), (x + 70 * s, y - 10 * s)], int(18 * s))
@glyph('dive')
def _(d):
    # a Surveyor swooping down onto a burst
    d.ellipse([C - 200, C - 200, C - 40, C - 110], fill=255); circ(d, -120, -155, 24, 0)
    line(d, [(-215, -185), (-170, -160)], 16); line(d, [(-25, -185), (-70, -160)], 16)
    arrow(d, [(-60, -70), (40, 30), (85, 85)], 46, head=90)
    star(d, 140, 150, 85, 38, 8)
@glyph('eye')
def _(d):
    d.chord([C - 210, C - 160, C + 210, C + 200], 200, 340, fill=255)
    d.chord([C - 210, C - 200, C + 210, C + 160], 20, 160, fill=255)
    circ(d, 0, 0, 85, 0); circ(d, 0, 0, 55); circ(d, -20, -20, 18, 0)
@glyph('turret')
def _(d):
    poly(d, (-150, 190), (-90, 60), (90, 60), (150, 190))
    rrect(d, -110, -60, 110, 70, 40)
    rect(d, 80, -40, 220, -5); rect(d, 80, 20, 220, 50)
    circ(d, -20, 5, 34, 0)
@glyph('gear')
def _(d):
    gear(d, -40, 40, 150, 10, 0.38); gear(d, 140, -130, 80, 7, 0.35)
@glyph('repair')
def _(d):
    rect(d, -60, -190, 60, 190); rect(d, -190, -60, 190, 60)
    rect(d, -30, -160, 30, 160, 0); rect(d, -160, -30, 160, 30, 0)
    rect(d, -18, -148, 18, 148); rect(d, -148, -18, 148, 18)
@glyph('nuke')
def _(d):
    circ(d, 0, 0, 200)
    circ(d, 0, 0, 40, 0)
    for k in range(3):
        a0 = -90 + k * 120 - 30
        d.pieslice([C - 175, C - 175, C + 175, C + 175], a0, a0 + 60, fill=0)
    circ(d, 0, 0, 55, 0); circ(d, 0, 0, 30)
@glyph('factory')
def _(d):
    poly(d, (-200, 190), (-200, -20), (-100, 40), (-100, -20), (0, 40), (0, -20), (100, 40), (100, -170), (170, -170), (170, 190))
    for x in (-160, -60, 40): rect(d, x, 90, x + 50, 140, 0)
    rect(d, 120, -140, 150, -40, 0)
@glyph('lock')
def _(d):
    rrect(d, -130, -30, 130, 180, 30)
    d.arc([C - 100, C - 200, C + 100, C + 30], 180, 360, fill=255, width=48)
    rect(d, -100, -85, -52, -30); rect(d, 52, -85, 100, -30)
    circ(d, 0, 50, 30, 0); rect(d, -14, 60, 14, 125, 0)
@glyph('question')
def _(d):
    font = ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf', 430)
    d.text((C, C + 10), '?', fill=255, font=font, anchor='mm')
@glyph('rp')
def _(d):
    # a Research Point: a flask inside a gear
    gear(d, 0, 0, 205, 12, 0)
    circ(d, 0, 0, 150, 0)
    poly(d, (-35, -115), (35, -115), (35, -40), (100, 85), (80, 115), (-80, 115), (-100, 85), (-35, -40))
    poly(d, (-70, 40), (70, 40), (90, 85), (75, 100), (-75, 100), (-90, 85), fill=0)
    rect(d, -50, -125, 50, -105)

for name, fn in G.items():
    im, d = canvas()
    fn(d)
    save(compose(im), f'rd_icon_{name}.png')

# ---------------------------------------------------------------- frames (9-slice)
def chamfer_img(w, h, c, fill, ink, rim=None, inkw=6, rimw=3, shade=True, scale=4):
    W, H = w * scale, h * scale
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    def ch(off, col):
        o = off * scale; cc = max(1, (c - off * 0.6) * scale)
        pts = [(o + cc, o), (W - o - cc, o), (W - o, o + cc), (W - o, H - o - cc), (W - o - cc, H - o), (o + cc, H - o), (o, H - o - cc), (o, o + cc)]
        d.polygon(pts, fill=col)
    ch(0, ink)
    ch(inkw, rim if rim else fill)
    if rim: ch(inkw + rimw, fill)
    return im.resize((w, h), Image.LANCZOS)

save(chamfer_img(128, 128, 30, STEEL + (240,), INK + (255,), YEL + (255,), inkw=7, rimw=2), 'rd_panel.png')
save(chamfer_img(96, 96, 18, STEEL2 + (255,), INK + (255,), None, inkw=5), 'rd_plate.png')
save(chamfer_img(96, 96, 18, YEL + (255,), INK + (255,), None, inkw=5), 'rd_plate_sel.png')
save(chamfer_img(96, 96, 18, (30, 33, 37, 255), INK + (255,), (55, 58, 62, 255), inkw=5, rimw=2), 'rd_plate_lock.png')
save(chamfer_img(96, 96, 18, YEL + (255,), INK + (255,), (255, 236, 150, 255), inkw=6, rimw=3), 'rd_button.png')
save(chamfer_img(96, 96, 18, (60, 64, 70, 255), INK + (255,), None, inkw=6), 'rd_button_off.png')
save(chamfer_img(64, 64, 12, (255, 255, 255, 255), INK + (255,), None, inkw=4), 'rd_badge.png')   # tintable

# Node tiles: chamfered squares with a cel-shaded face.
def node_tile(face, rim, inkw=10, glow=False, locked=False, size=160):
    sc = 4; W = size * sc
    im = Image.new('RGBA', (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    def ch(off, col):
        o = off * sc; cc = (34 - off * 0.55) * sc
        d.polygon([(o + cc, o), (W - o - cc, o), (W - o, o + cc), (W - o, W - o - cc), (W - o - cc, W - o), (o + cc, W - o), (o, W - o - cc), (o, o + cc)], fill=col)
    ch(0, INK + (255,))
    ch(inkw, rim)
    ch(inkw + 5, face)
    # cel shadow: lower-right half darker, with halftone dots
    a = np.array(im).astype(np.float32)
    yy, xx = np.mgrid[0:W, 0:W]
    inner = np.zeros((W, W), bool)
    m2 = Image.new('L', (W, W), 0); d2 = ImageDraw.Draw(m2)
    o = (inkw + 5) * sc; cc = (34 - (inkw + 5) * 0.55) * sc
    d2.polygon([(o + cc, o), (W - o - cc, o), (W - o, o + cc), (W - o, W - o - cc), (W - o - cc, W - o), (o + cc, W - o), (o, W - o - cc), (o, o + cc)], fill=255)
    inner = np.array(m2) > 127
    lower = (xx + yy) > W * 1.15
    dots = ((xx % 28 - 14) ** 2 + (yy % 28 - 14) ** 2) < (6 + (xx + yy - W * 1.15) / W * 60) ** 2 * 0.6
    sel = inner & lower
    a[sel, :3] *= 0.82
    a[sel & dots, :3] *= 0.8
    # top-left highlight streak
    hl = inner & ((xx + yy) < W * 0.45) & ((xx + yy) > W * 0.36)
    a[hl, :3] = a[hl, :3] * 0.7 + 255 * 0.3
    if locked:
        stripes = inner & (((xx - yy) // (14 * sc)) % 2 == 0)
        a[stripes, :3] *= 0.85
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), 'RGBA').resize((size, size), Image.LANCZOS)

save(node_tile(YEL + (255,), INK + (255,)), 'rd_node_owned.png')
save(node_tile((34, 40, 47, 255), YEL + (255,)), 'rd_node_open.png')
save(node_tile((34, 40, 47, 255), (235, 235, 235, 255)), 'rd_node_rp.png')
save(node_tile((26, 28, 31, 255), (60, 63, 67, 255), locked=True), 'rd_node_locked.png')

# Soft glow (behind buyable nodes and the selected node).
g = np.zeros((256, 256), np.float32)
yy, xx = np.mgrid[0:256, 0:256]
dx = np.maximum(np.abs(xx - 127.5) - 70, 0); dy = np.maximum(np.abs(yy - 127.5) - 70, 0)
dd = np.sqrt(dx ** 2 + dy ** 2)
g = np.clip(1 - dd / 55, 0, 1) ** 2
glow = np.zeros((256, 256, 4), np.uint8); glow[..., :3] = 255; glow[..., 3] = (g * 255).astype(np.uint8)
save(Image.fromarray(glow, 'RGBA'), 'rd_glow.png')

# ---------------------------------------------------------------- overlays
def tile_halftone(n=48, r=7):
    a = np.zeros((n, n, 4), np.uint8)
    yy, xx = np.mgrid[0:n, 0:n]
    for cx, cy in ((n / 4, n / 4), (3 * n / 4, 3 * n / 4)):
        m = (xx + 0.5 - cx) ** 2 + (yy + 0.5 - cy) ** 2 < r * r
        a[m, 3] = 255
    return Image.fromarray(a, 'RGBA')
save(tile_halftone(), 'rd_halftone.png')

hz = Image.new('RGBA', (64, 64), INK + (255,)); hd = ImageDraw.Draw(hz)
for k in range(-2, 3):
    o = k * 64
    hd.polygon([(o, 64), (o + 32, 64), (o + 96, 0), (o + 64, 0)], fill=YEL + (255,))
save(hz, 'rd_hazard.png')

gr = np.zeros((128, 128, 4), np.uint8)
gr[::32, :, :3] = (90, 140, 170); gr[::32, :, 3] = 70
gr[:, ::32, :3] = (90, 140, 170); gr[:, ::32, 3] = 70
gr[::8, :, :3] = (90, 140, 170); gr[::8, :, 3] = np.maximum(gr[::8, :, 3], 22)
gr[:, ::8, :3] = (90, 140, 170); gr[:, ::8, 3] = np.maximum(gr[:, ::8, 3], 22)
save(Image.fromarray(gr, 'RGBA'), 'rd_grid.png')

vy, vx = np.mgrid[0:256, 0:256]
v = np.sqrt(((vx - 127.5) / 128) ** 2 + ((vy - 127.5) / 128) ** 2)
vig = np.zeros((256, 256, 4), np.uint8); vig[..., 3] = (np.clip((v - 0.55) / 0.6, 0, 1) ** 1.5 * 255).astype(np.uint8)
save(Image.fromarray(vig, 'RGBA'), 'rd_vignette.png')

fade = np.zeros((4, 256, 4), np.uint8); fade[..., 3] = (np.linspace(1, 0, 256) ** 1.3 * 255).astype(np.uint8)
save(Image.fromarray(fade, 'RGBA'), 'rd_fade.png')

# Speed lines radiating from the right (behind the loader render).
sl = Image.new('RGBA', (1024, 512), (0, 0, 0, 0)); sd = ImageDraw.Draw(sl)
rng = np.random.default_rng(7)
for i in range(70):
    a = rng.uniform(-1.2, 1.2) + math.pi
    w = rng.uniform(0.006, 0.02)
    cx, cy = 900, 256
    pts = [(cx, cy), (cx + math.cos(a - w) * 1400, cy + math.sin(a - w) * 1400), (cx + math.cos(a + w) * 1400, cy + math.sin(a + w) * 1400)]
    sd.polygon(pts, fill=(255, 210, 80, int(rng.uniform(12, 34))))
save(sl, 'rd_speedlines.png')

# ---------------------------------------------------------------- loader wheel (9 segments of 40 degrees)
def wedge(face, rim, size=512, inner=0.36, outer=0.97, span=40, gap=1.6, inkw=7):
    sc = 2; W = size * sc; c = W / 2
    def seg(r0, r1, a0, a1):
        pts = []
        for k in range(33):
            a = math.radians(a0 + (a1 - a0) * k / 32); pts.append((c + math.cos(a) * r1, c + math.sin(a) * r1))
        for k in range(33):
            a = math.radians(a1 - (a1 - a0) * k / 32); pts.append((c + math.cos(a) * r0, c + math.sin(a) * r0))
        return pts
    a0, a1 = -90 - span / 2 + gap, -90 + span / 2 - gap
    im = Image.new('RGBA', (W, W), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    R0, R1 = inner * c, outer * c
    d.polygon(seg(R0, R1, a0, a1), fill=INK + (255,))
    t = inkw * sc
    ang = math.degrees(t / R1)
    d.polygon(seg(R0 + t, R1 - t, a0 + ang * 1.4, a1 - ang * 1.4), fill=rim)
    d.polygon(seg(R0 + t + 4 * sc, R1 - t - 4 * sc, a0 + ang * 1.9, a1 - ang * 1.9), fill=face)
    return im.resize((size, size), Image.LANCZOS)
save(wedge((30, 35, 41, 235), (90, 96, 104, 255)), 'rd_wedge.png')
save(wedge((40, 46, 54, 245), YEL + (255,)), 'rd_wedge_sel.png')
save(wedge((22, 22, 24, 220), (48, 48, 50, 255)), 'rd_wedge_lock.png')

hub = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); hdr = ImageDraw.Draw(hub)
hdr.ellipse([8, 8, 504, 504], fill=INK + (255,)); hdr.ellipse([22, 22, 490, 490], fill=YEL + (255,)); hdr.ellipse([34, 34, 478, 478], fill=STEEL + (245,))
save(hub.resize((256, 256), Image.LANCZOS), 'rd_hub.png')

white = Image.new('RGBA', (4, 4), (255, 255, 255, 255)); save(white, 'rd_white.png')
print(len(G), 'glyphs;', len(os.listdir(OUT)), 'files in', OUT)

# ---------------------------------------------------------------- terminal screen and data chip
def terminal_screen(w=512, h=320):
    sc = 2; W, H = w * sc, h * sc
    im = Image.new('RGBA', (W, H), STEEL + (255,)); d = ImageDraw.Draw(im)
    for x in range(0, W, 16 * sc): d.line([(x, 0), (x, H)], fill=(40, 60, 72, 255), width=1)
    for y in range(0, H, 16 * sc): d.line([(0, y), (W, y)], fill=(40, 60, 72, 255), width=1)
    d.rectangle([0, 0, W, 46 * sc], fill=(14, 16, 19, 255))
    for k in range(-2, 8):
        o = k * 28 * sc
        d.polygon([(o, 46 * sc), (o + 14 * sc, 46 * sc), (o + 40 * sc, 0), (o + 26 * sc, 0)], fill=YEL + (255,))
    d.rectangle([0, 0, 120 * sc, 46 * sc], fill=(14, 16, 19, 255))
    font = ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf', 30 * sc)
    d.text((10 * sc, 23 * sc), 'R&D', fill=YEL + (255,), font=font, anchor='lm', stroke_width=2 * sc, stroke_fill=INK + (255,))
    small = ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf', 18 * sc)
    d.text((W - 10 * sc, 23 * sc), 'HYPERION', fill=YEL + (255,), font=small, anchor='rm', stroke_width=2 * sc, stroke_fill=INK + (255,))
    tiles = [('node_owned', 'barrage', (40, 30, 20)), ('node_open', 'slug', YEL), ('node_open', 'brace', YEL), ('node_locked', 'optics', (90, 92, 96)), ('node_locked', 'thunder', (90, 92, 96))]
    pos = [(70, 120), (70, 230), (200, 120), (200, 230), (330, 175)]
    for (cx, cy) in [(70, 120), (70, 230)]:
        d.rectangle([(cx + 40) * sc, (cy - 4) * sc, (cx + 90) * sc, (cy + 4) * sc], fill=(INK + (255,)))
    d.rectangle([(240) * sc, (116) * sc, (290) * sc, (124) * sc], fill=INK + (255,)); d.rectangle([(240) * sc, (226) * sc, (290) * sc, (234) * sc], fill=INK + (255,))
    d.rectangle([(282) * sc, (116) * sc, (290) * sc, (234) * sc], fill=INK + (255,)); d.rectangle([(282) * sc, (171) * sc, (300) * sc, (179) * sc], fill=INK + (255,))
    d.rectangle([(110) * sc, (118) * sc, (160) * sc, (122) * sc], fill=YEL + (255,))
    for (t, ic, col), (cx, cy) in zip(tiles, pos):
        tile = Image.open(os.path.join(OUT, f'rd_{t}.png')).resize((84 * sc, 84 * sc), Image.LANCZOS)
        im.alpha_composite(tile, ((cx - 42) * sc, (cy - 42) * sc))
        icon = Image.open(os.path.join(OUT, f'rd_icon_{ic}.png')).resize((60 * sc, 60 * sc), Image.LANCZOS)
        arr = np.array(icon).astype(np.float32); arr[..., :3] *= np.array(col) / 255.0
        im.alpha_composite(Image.fromarray(arr.clip(0, 255).astype(np.uint8), 'RGBA'), ((cx - 30) * sc, (cy - 30) * sc))
    # right column: big RP readout and a research button
    gear_i = Image.open(os.path.join(OUT, 'rd_icon_rp.png')).resize((70 * sc, 70 * sc), Image.LANCZOS)
    arr = np.array(gear_i).astype(np.float32); arr[..., :3] *= np.array(YEL) / 255.0
    im.alpha_composite(Image.fromarray(arr.clip(0, 255).astype(np.uint8), 'RGBA'), (395 * sc, 70 * sc))
    d.text((430 * sc, 175 * sc), 'RP', fill=YEL + (255,), font=font, anchor='mm', stroke_width=2 * sc, stroke_fill=INK + (255,))
    btn = chamfer_img(100, 44, 10, YEL + (255,), INK + (255,), None, inkw=4)
    im.alpha_composite(btn.resize((100 * sc, 44 * sc)), (380 * sc, 230 * sc))
    d.text((430 * sc, 252 * sc), 'RESEARCH', fill=INK + (255,), font=ImageFont.truetype('/usr/share/fonts/truetype/google-fonts/ofl/anton/Anton-Regular.ttf', 17 * sc), anchor='mm')
    # scanlines
    a = np.array(im).astype(np.float32)
    a[::3 * sc, :, :3] *= 0.8
    return Image.fromarray(a.clip(0, 255).astype(np.uint8), 'RGBA').resize((w, h), Image.LANCZOS)
save(terminal_screen(), 'rd_terminal_screen.png')

# The data chip that Research Points drop as: an inked yellow chip with gold contacts.
im, d = canvas()
chamfer_rect(d, -170, -120, 170, 120, 40)
for x in range(-130, 140, 52):
    rect(d, x - 12, -175, x + 12, -120); rect(d, x - 12, 120, x + 12, 175)
rect(d, -95, -60, 95, 60, 0)
gear(d, 0, 0, 52, 8, 0.4)
chip = compose(im, ink=24, size=128)
arr = np.array(chip).astype(np.float32)
light = arr[..., 0] > 60
arr[light, 0] *= 255 / 255; arr[light, 1] *= 199 / 255; arr[light, 2] *= 44 / 255
save(Image.fromarray(arr.clip(0, 255).astype(np.uint8), 'RGBA'), 'rd_chip.png')
print('terminal screen and chip done')

# ---------------------------------------------------------------- mouse cursor (tip at the top-left corner of the image)
im, d = canvas()
d.polygon([(40, 40), (40, 420), (140, 320), (205, 470), (275, 440), (210, 295), (350, 295)], fill=255)
cur = compose(im, ink=26, shade=True, size=64)
arr = np.array(cur).astype(np.float32)
light = arr[..., 0] > 60
arr[light, 1] *= 199 / 255; arr[light, 2] *= 44 / 255
save(Image.fromarray(arr.clip(0, 255).astype(np.uint8), 'RGBA'), 'rd_cursor.png')
print('cursor done')
