# The ROG Ally's Command Center and Armoury Crate buttons as Kenney-style button pictures (64 x 64, white disc, the mark cut out).
# Shapes traced from Armoury Crate SE's own button pictures (Settings > Shortcuts & Key Binding > XBOX Experience).
# One path, nonzero fill: the disc runs one way, every cut-out the other way, a white piece inside a cut-out the disc's way.
# Run: python dev/ally-buttons/make.py   (writes command.svg and armoury.svg next to it)
import math, os

DISC = 'M56 32 Q56 42 48.95 48.95 42 56 32 56 22.05 56 15 48.95 8 42 8 32 8 22.05 15 15 22.05 8 32 8 42 8 48.95 15 56 22.05 56 32'
DISC_PTS = [(56, 32), (48.95, 48.95), (32, 56), (15, 48.95), (8, 32), (15, 15), (32, 8), (48.95, 15)]

def area(p): return sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p))) / 2
DISC_SIGN = 1 if area(DISC_PTS) > 0 else -1

def way(p, white):   # white pieces turn like the disc, cut-outs the other way
    want = DISC_SIGN if white else -DISC_SIGN
    return p if (1 if area(p) > 0 else -1) == want else p[::-1]

def inset(p, d):     # the polygon moved in by d on every side (convex shapes)
    n = len(p); s = 1 if area(p) > 0 else -1; lines = []
    for i in range(n):
        (x1, y1), (x2, y2) = p[i], p[(i + 1) % n]
        dx, dy = x2 - x1, y2 - y1; L = math.hypot(dx, dy)
        nx, ny = -dy / L * s, dx / L * s          # inward normal
        e = d[i] if isinstance(d, (list, tuple)) else d   # d: one width, or one per side (side i: from point i to point i+1)
        lines.append(((x1 + nx * e, y1 + ny * e), (dx, dy)))
    out = []
    for i in range(n):
        (a, u), (b, v) = lines[i - 1], lines[i]
        den = u[0] * v[1] - u[1] * v[0]
        t = ((b[0] - a[0]) * v[1] - (b[1] - a[1]) * v[0]) / den
        out.append((a[0] + u[0] * t, a[1] + u[1] * t))
    return out

def strip(a, b, w):  # a bar from a to b, w wide
    dx, dy = b[0] - a[0], b[1] - a[1]; L = math.hypot(dx, dy); nx, ny = -dy / L * w / 2, dx / L * w / 2
    return [(a[0] + nx, a[1] + ny), (b[0] + nx, b[1] + ny), (b[0] - nx, b[1] - ny), (a[0] - nx, a[1] - ny)]

def poly(p): return 'M' + ' L'.join(f'{x:.2f} {y:.2f}'.replace('.00', '') for x, y in p)

def frame(p, w): return [way(p, False), way(inset(p, w), True)]   # the frame cut out, its inside white

def svg(parts):
    d = DISC + ' ' + ' '.join(poly(p) for p in parts)
    return f'<svg width="64" height="64" xmlns="http://www.w3.org/2000/svg">\n  <path stroke="none" fill="#FFFFFF" d="{d}"/>\n</svg>\n'

FW = 2.4   # frame line

# Command Center: the frame opens to the right (short left side, tall right side); inside, a play triangle drawn as an outline
# whose bottom side is a double line, and past its tip, after a gap, a small solid arrowhead
cc = frame([(22, 21.5), (42, 17.3), (42, 46.7), (22, 41.5)], FW)
A, C, B = (26.6, 23.6), (35.3, 30.9), (26.6, 38.4)                              # top-left, tip, bottom-left
cc += [way([A, C, B], False), way(inset([A, C, B], [1.9, 3.0, 2.2]), True)]     # sides: top 1.9, bottom 3.0 (it holds the slit), left 2.2
bx, by = C[0] - B[0], C[1] - B[1]; bl = math.hypot(bx, by); nx, ny = by / bl, -bx / bl   # along the bottom side, and in toward the middle
def on_bottom(t, off): return (B[0] + bx * t + nx * off, B[1] + by * t + ny * off)
cc += [way([on_bottom(0.16, 1.05), on_bottom(0.8, 1.05), on_bottom(0.8, 1.75), on_bottom(0.16, 1.75)], True)]   # the slit in the bottom side
cc += [way([(36.2, 28.6), (39.0, 31.0), (36.2, 33.4)], False)]                  # the arrowhead

# Armoury Crate: the frame opens to the left (tall left side, short right side); inside, a hexagon cut in three around a triangle (pinwheel)
ac = frame([(21.3, 18), (42.7, 23.4), (42.7, 43.6), (21.3, 46.4)], FW)
cx, cy, r = 31.6, 32.6, 6.6
hexa = [(cx + r * math.cos(math.radians(a)), cy + r * math.sin(math.radians(a))) for a in (-90, -30, 30, 90, 150, 210)]
ac += [way(hexa, False)]
T, BL, BR = (cx + 0.7, cy - 4.1), (cx - 4.6, cy + 2.0), (cx + 1.4, cy + 2.0)    # the middle triangle: its right side nearly upright, its bottom level
ac += [way([T, BL, BR], True)]                                                  # (white)
def to_edge(a, b):  # from b on, along a -> b, to just past the hexagon's edge (not into the frame)
    dx, dy = b[0] - a[0], b[1] - a[1]; L0 = math.hypot(dx, dy); dx, dy = dx / L0, dy / L0; best = 99
    for i in range(6):
        (x1, y1), (x2, y2) = hexa[i], hexa[(i + 1) % 6]; ex, ey = x2 - x1, y2 - y1
        den = dx * ey - dy * ex
        if abs(den) < 1e-9: continue
        t = ((x1 - b[0]) * ey - (y1 - b[1]) * ex) / den; s = ((x1 - b[0]) * dy - (y1 - b[1]) * dx) / den
        if t > 0 and 0 <= s <= 1: best = min(best, t)
    return (b[0] + dx * (best + 0.4), b[1] + dy * (best + 0.4))
for a, b in ((BR, T), (T, BL), (BL, BR)):   # up from the top corner, down-left from the left one, right from the bottom-right one
    ac += [way(strip(b, to_edge(a, b), 1.1), True)]                             # the three cuts, each going on from a corner to the edge

here = os.path.dirname(os.path.abspath(__file__))
open(os.path.join(here, 'command.svg'), 'w', newline='\n').write(svg(cc))
open(os.path.join(here, 'armoury.svg'), 'w', newline='\n').write(svg(ac))
print('ok')
