"""
Ramadan look (made here, drawn by code, no outside pictures): run  python dev/ramadan-art.py
  payload/ES-DE/ES-DE/themes/linear-plus-es-de/assets/images/ramadan.png  a see-through layer over the games screen's oasis (oasis-bg.jpg, 3840x2160):
      the full moon becomes a golden crescent, lanterns hang from the top, strings of warm lights between them
  .../assets/images/season-none.png and season.png  nothing (1x1 see-through): the layer outside Ramadan (season.ps1 / Season.cs
      copy one of them to season.png in ES-DE's theme folder before ES-DE opens)
  (both into the theme's two copies: payload/ES-DE/... is the one Make-Payload.ps1 packs, Tools/GameLauncher/esde-theme the one updates bring)
  payload/Tools/GameLauncher/icons/ramadan-lantern.png  one lantern on its string, for the start screen's top corners
  <temp>/ramadan-preview.png  the games screen's background with the layer on it (to look at; not shipped)
Everything is drawn at twice the size and made smaller, so the edges stay smooth on a 4K screen.
Needs Pillow and numpy.
"""
import math, os, tempfile
from PIL import Image, ImageDraw, ImageFilter
import numpy as np

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GL = os.path.join(REPO, 'payload', 'Tools', 'GameLauncher')
IMG = os.path.join(GL, 'esde-theme', 'assets', 'images')
IMG2 = os.path.join(REPO, 'payload', 'ES-DE', 'ES-DE', 'themes', 'linear-plus-es-de', 'assets', 'images')
W, H, S = 3840, 2160, 2          # the screen, and the drawing scale
GOLD, GOLD_D = (214, 168, 84), (150, 108, 46)
GLASS_IN, GLASS_OUT = (255, 214, 120), (236, 140, 44)


def lantern(cx, top, h, layer, glow):
    """a fanous: ring, dome, a tapered glass body in three panels, a base and a point. cx, top, h in drawing pixels"""
    d, g = ImageDraw.Draw(layer), ImageDraw.Draw(glow)
    w = h * 0.46
    lw = max(2, int(h * 0.012))
    # ring and dome
    r = h * 0.045
    d.ellipse([cx - r, top, cx + r, top + 2 * r], outline=GOLD, width=lw)
    y = top + 2 * r
    d.pieslice([cx - w * 0.24, y, cx + w * 0.24, y + h * 0.2], 180, 360, fill=GOLD)
    y += h * 0.1
    d.rectangle([cx - w * 0.32, y, cx + w * 0.32, y + h * 0.035], fill=GOLD_D)
    y += h * 0.035
    # body: narrow at the top, widest a third down, narrow again at the bottom
    y_mid, y_bot = y + h * 0.26, y + h * 0.56
    top_w, mid_w, bot_w = w * 0.30, w * 0.5, w * 0.24
    body = [(cx - top_w, y), (cx + top_w, y), (cx + mid_w, y_mid), (cx + bot_w, y_bot), (cx - bot_w, y_bot), (cx - mid_w, y_mid)]
    # the glass: warm, brighter in the middle (rows of colour clipped to the body's shape)
    mask = Image.new('L', layer.size, 0); ImageDraw.Draw(mask).polygon(body, fill=255)
    fill = Image.new('RGBA', layer.size, (0, 0, 0, 0)); fd = ImageDraw.Draw(fill)
    for yy in range(int(y), int(y_bot) + 1):
        t = abs((yy - (y + y_bot) / 2) / ((y_bot - y) / 2))
        c = tuple(int(GLASS_IN[i] * (1 - t) + GLASS_OUT[i] * t) for i in range(3))
        fd.line([(cx - mid_w - 2, yy), (cx + mid_w + 2, yy)], fill=c + (255,))
    layer.paste(fill, (0, 0), mask)
    g.polygon(body, fill=(255, 190, 90, 255))
    # the frame: its outline, the panels' lines, a band at the widest part
    d.line(body + [body[0]], fill=GOLD, width=lw, joint='curve')
    for k in (-1, 1):
        d.line([(cx + k * top_w * 0.36, y), (cx + k * mid_w * 0.36, y_mid), (cx + k * bot_w * 0.36, y_bot)], fill=GOLD_D, width=max(2, lw // 2), joint='curve')
    d.line([(cx - mid_w, y_mid), (cx + mid_w, y_mid)], fill=GOLD, width=lw)
    # a small arch in the middle panel
    d.arc([cx - top_w * 0.3, y + h * 0.06, cx + top_w * 0.3, y + h * 0.16], 180, 360, fill=GOLD_D, width=max(2, lw // 2))
    # base and point
    d.rectangle([cx - bot_w * 1.15, y_bot, cx + bot_w * 1.15, y_bot + h * 0.035], fill=GOLD_D)
    yb = y_bot + h * 0.035
    d.polygon([(cx - bot_w * 0.8, yb), (cx + bot_w * 0.8, yb), (cx, yb + h * 0.14)], fill=GOLD)
    d.ellipse([cx - h * 0.018, yb + h * 0.13, cx + h * 0.018, yb + h * 0.166], fill=GOLD)


def string_lights(p0, p1, sag, n, layer, glow):
    """a hanging string between two points with n small warm bulbs"""
    d, g = ImageDraw.Draw(layer), ImageDraw.Draw(glow)
    pts = []
    for i in range(101):
        t = i / 100
        pts.append((p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t + sag * 4 * t * (1 - t)))
    d.line(pts, fill=GOLD_D + (230,), width=3 * S, joint='curve')
    for k in range(1, n + 1):
        t = k / (n + 1)
        x = p0[0] + (p1[0] - p0[0]) * t; y = p0[1] + (p1[1] - p0[1]) * t + sag * 4 * t * (1 - t)
        r = 7 * S
        d.ellipse([x - r, y + 2 * S, x + r, y + 2 * S + 2 * r], fill=(255, 210, 120, 255))
        g.ellipse([x - 3 * r, y - 2 * r, x + 3 * r, y + 4 * r], fill=(255, 190, 90, 200))


def main():
    bg = Image.open(os.path.join(IMG, 'oasis-bg.jpg')).convert('RGB')
    assert bg.size == (W, H)
    a = np.asarray(bg).astype(float)
    big = (W * S, H * S)
    layer = Image.new('RGBA', big, (0, 0, 0, 0))
    glow = Image.new('RGBA', big, (0, 0, 0, 0))

    # 1. the full moon goes: its disk painted with the sky just beside it, row by row (left and right edge colours blended)
    mx, my, mr = 2615, 715, 382
    sky = Image.new('RGBA', (W, H), (0, 0, 0, 0)); sp = sky.load()
    for yy in range(my - mr - 4, my + mr + 5):
        if not 0 <= yy < H: continue
        half = math.sqrt(max(0, (mr + 4) ** 2 - (yy - my) ** 2))
        x0, x1 = int(mx - half) - 6, int(mx + half) + 6
        cl, cr = a[yy, max(0, x0 - 8):x0].mean(0), a[yy, x1:min(W, x1 + 8)].mean(0)
        for xx in range(x0, x1 + 1):
            t = (xx - x0) / max(1, x1 - x0)
            c = cl * (1 - t) + cr * t
            dist = math.hypot(xx - mx, yy - my)
            al = 255 if dist <= mr else max(0, int(255 * (1 - (dist - mr) / 5)))
            if al: sp[xx, yy] = (int(c[0]), int(c[1]), int(c[2]), al)
    sky = sky.filter(ImageFilter.GaussianBlur(1.2)).resize(big, Image.LANCZOS)
    layer.alpha_composite(sky)

    # 2. a golden crescent where the moon was (lit at the lower right, like the first night's), with a soft glow and a small star
    cres = Image.new('L', big, 0); cd = ImageDraw.Draw(cres)
    R = 300 * S; cx, cy = mx * S, my * S
    cd.ellipse([cx - R, cy - R, cx + R, cy + R], fill=255)
    ox, oy, r2 = cx - 0.42 * R, cy - 0.30 * R, 0.86 * R
    cd.ellipse([ox - r2, oy - r2, ox + r2, oy + r2], fill=0)
    gl = Image.new('RGBA', big, (255, 214, 140, 0)); gl.putalpha(cres.filter(ImageFilter.GaussianBlur(70 * S)).point(lambda v: int(v * 0.75)))
    layer.alpha_composite(gl)
    moon = Image.new('RGBA', big, (248, 228, 172, 0)); moon.putalpha(cres)
    layer.alpha_composite(moon)
    sd = ImageDraw.Draw(layer)
    sx, sy, sr = (mx - 250) * S, (my - 40) * S, 46 * S
    star = [(sx + (sr if k % 2 == 0 else sr * 0.38) * math.cos(math.pi / 4 * k - math.pi / 2), sy + (sr if k % 2 == 0 else sr * 0.38) * math.sin(math.pi / 4 * k - math.pi / 2)) for k in range(8)]
    sd.polygon(star, fill=(248, 228, 172, 255))

    # 3. lanterns hanging from the top (none in the middle, where the systems are), and strings of lights between them
    hang = [(250, 330, 470), (560, 140, 380), (880, 400, 330), (3050, 110, 320), (3350, 300, 420), (3640, 80, 360)]   # x, string length, lantern height
    lights = Image.new('RGBA', big, (0, 0, 0, 0)); lglow = Image.new('RGBA', big, (0, 0, 0, 0))
    string_lights((0, 40 * S), (1180 * S, 60 * S), 120 * S, 9, lights, lglow)
    string_lights((2860 * S, 60 * S), (W * S, 30 * S), 110 * S, 8, lights, lglow)
    layer.alpha_composite(lglow.filter(ImageFilter.GaussianBlur(10 * S)))
    layer.alpha_composite(lights)
    lan = Image.new('RGBA', big, (0, 0, 0, 0)); lglow2 = Image.new('RGBA', big, (0, 0, 0, 0))
    ld = ImageDraw.Draw(lan)
    for x, length, h in hang:
        ld.line([(x * S, 0), (x * S, length * S)], fill=GOLD_D + (255,), width=3 * S)
        lantern(x * S, length * S, h * S, lan, lglow2)
    soft = lglow2.filter(ImageFilter.GaussianBlur(60 * S)); soft.putalpha(soft.getchannel('A').point(lambda v: int(v * 0.55)))
    layer.alpha_composite(soft)
    layer.alpha_composite(lan)

    out = layer.resize((W, H), Image.LANCZOS)
    for d in (IMG, IMG2):
        out.save(os.path.join(d, 'ramadan.png'), optimize=True)
        for n in ('season-none.png', 'season.png'): Image.new('RGBA', (1, 1), (0, 0, 0, 0)).save(os.path.join(d, n))
    prev = bg.convert('RGBA'); prev.alpha_composite(out); prev.convert('RGB').save(os.path.join(tempfile.gettempdir(), 'ramadan-preview.png'))

    # the start screen's lantern: one on its string, 2x the size it is shown at (crisp on 4K)
    one = Image.new('RGBA', (360 * S * 2, 1100 * S * 2), (0, 0, 0, 0)); og = Image.new('RGBA', one.size, (0, 0, 0, 0))
    ImageDraw.Draw(one).line([(one.width / 2, 0), (one.width / 2, 300 * S * 2)], fill=GOLD_D + (255,), width=3 * S * 2)
    lantern(one.width / 2, 300 * S * 2, 760 * S * 2, one, og)
    soft = og.filter(ImageFilter.GaussianBlur(50 * S * 2)); soft.putalpha(soft.getchannel('A').point(lambda v: int(v * 0.55)))
    res = Image.new('RGBA', one.size, (0, 0, 0, 0)); res.alpha_composite(soft); res.alpha_composite(one)
    res = res.resize((360 * 2, 1100 * 2), Image.LANCZOS)
    res.save(os.path.join(GL, 'icons', 'ramadan-lantern.png'), optimize=True)
    print('ramadan.png', os.path.getsize(os.path.join(IMG, 'ramadan.png')), 'lantern', res.size)


if __name__ == '__main__':
    main()
