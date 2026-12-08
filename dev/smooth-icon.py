"""
Cleans a traced device icon (dev/device-icons.ps1 draws the PNG from it): one SVG path, holes by even-odd.
The trace follows pixels, so its edges are stairs: every outline is walked again at an even step, averaged
over its neighbours (round, soft corners instead of sharp ones), and simplified. Slivers left by seams in the
drawing (thin lines at the top edge) go; slots thinner than the icon can show become small rounded slots.
  python dev/smooth-icon.py <in.svg> <out.svg>
"""
import math, re, sys

src = open(sys.argv[1], encoding="utf-8").read()
d = re.search(r'\sd="([^"]+)"', src).group(1)
head = src[:src.index("<path")]

def loops_of(d):
    out = []
    for part in re.findall(r"M[^M]+", d):
        nums = [float(v) for v in re.findall(r"-?\d+(?:\.\d+)?", part)]
        pts = list(zip(nums[0::2], nums[1::2]))
        if len(pts) >= 3: out.append(pts)
    return out

def area(p): return 0.5 * sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p)))
def box(p):
    xs, ys = [q[0] for q in p], [q[1] for q in p]
    return min(xs), min(ys), max(xs), max(ys)

def resample(p, step):
    ring = p + [p[0]]; per = sum(math.dist(ring[i], ring[i + 1]) for i in range(len(p)))
    n = max(8, int(per / step)); step = per / n; out = []; seg = 0; t = 0.0
    a, b = ring[0], ring[1]; L = math.dist(a, b)
    for k in range(n):
        target = k * step
        while t + L < target and seg < len(p) - 1:
            t += L; seg += 1; a, b = ring[seg], ring[seg + 1]; L = math.dist(a, b)
        u = 0 if L == 0 else (target - t) / L
        out.append((a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u))
    return out

def smooth(p, w):
    n = len(p); h = w // 2
    return [(sum(p[(i + j) % n][0] for j in range(-h, h + 1)) / (2 * h + 1), sum(p[(i + j) % n][1] for j in range(-h, h + 1)) / (2 * h + 1)) for i in range(n)]

def rdp(p, eps):
    if len(p) < 3: return p
    a, b = p[0], p[-1]; L = math.dist(a, b) or 1; dmax, idx = 0, 0
    for i in range(1, len(p) - 1):
        dd = abs((b[0] - a[0]) * (a[1] - p[i][1]) - (a[0] - p[i][0]) * (b[1] - a[1])) / L
        if dd > dmax: dmax, idx = dd, i
    if dmax > eps: return rdp(p[: idx + 1], eps)[:-1] + rdp(p[idx:], eps)
    return [a, b]

def pill(x0, y0, x1, y1, t):
    """a rounded slot along the long side of the box, t thick"""
    if x1 - x0 >= y1 - y0:
        cy = (y0 + y1) / 2; y0, y1 = cy - t / 2, cy + t / 2
    else:
        cx = (x0 + x1) / 2; x0, x1 = cx - t / 2, cx + t / 2
    r = t / 2; pts = []
    for cx, cy, a0 in ((x1 - r, y0 + r, -90), (x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180)) if x1 - x0 >= y1 - y0 else \
                      ((x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180), (x1 - r, y0 + r, 270)):
        for k in range(7): a = math.radians(a0 + k * 15); pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts

body = None; out = []
for p in loops_of(d):
    x0, y0, x1, y1 = box(p); w, h = x1 - x0, y1 - y0; A = abs(area(p))
    if body is None: body = (x0, y0, x1, y1)   # the first loop: the body's outline
    elif y0 < body[1] + 6 and min(w, h) < 3.5 and max(w, h) > 8: continue   # a seam along the top edge (shoulder buttons in the drawing)
    elif min(w, h) < 1.2 and max(w, h) < 12: out.append(pill(x0, y0, x1, y1, 1.3)); continue   # a slot thinner than the icon shows
    per = sum(math.dist(p[i], p[(i + 1) % len(p)]) for i in range(len(p)))
    big = per > 60
    q = smooth(resample(p, 0.35), 9 if big else 5)
    m = len(q) // 2   # (a closed ring: simplified in two halves, each with its own two ends)
    q = rdp(q[: m + 1], 0.08)[:-1] + rdp(q[m:] + [q[0]], 0.08)[:-1]
    out.append(q)

# the screen (the biggest hole) a little smaller: in the menu's badge the picture is ~40 px wide, and the thin frame
# around a full-size screen disappears there (the device then looks like two separate halves)
holes = sorted(range(1, len(out)), key=lambda i: -abs(area(out[i])))
if holes:
    s = out[holes[0]]; x0, y0, x1, y1 = box(s); cx, cy = (x0 + x1) / 2, (y0 + y1) / 2; inset = 4.5
    fx, fy = (x1 - x0 - 2 * inset) / (x1 - x0), (y1 - y0 - 2 * inset) / (y1 - y0)
    out[holes[0]] = [(cx + (x - cx) * fx, cy + (y - cy) * fy) for x, y in s]

path = "".join("M" + "L".join(f"{x:.2f} {y:.2f}" for x, y in q) + "Z" for q in out)
open(sys.argv[2], "w", encoding="utf-8", newline="\n").write(head + f'<path fill="#FAFAFA" fill-rule="evenodd" d="{path}"/>\n</svg>\n')
print(f"{len(out)} outlines, {len(path)} characters")
