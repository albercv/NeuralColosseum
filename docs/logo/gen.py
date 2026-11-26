"""Coliseo Neuronal logo: python3 -I gen.py <outdir>. Writes emblem.svg (transparent) and icon.svg (macOS squircle)."""
import math, sys, os
out = sys.argv[1]

CX, R = 300, 262
def X(t): return CX + R * math.sin(t)
def YB(t): return 392 + 30 * math.cos(t)          # ground line: centre nearer, so lower
TIERS = [(-66, 66, 104), (-66, 66, 96), (-66, 40, 88)]   # (from deg, to deg, height); top tier ruined on the right
ATTIC = (-66, 22, 50)
CORNICE = 9
COLS = [-55, -36.6, -18.3, 0, 18.3, 36.6, 55]

BREAK = [(-7, 0), (-5, .34), (-3.5, .22), (-2, .58), (0, .66)]  # (deg back from the end, share of the height lost)
def band(a, b, lift, h, steps=48, broken=False):
    end = b - 7 if broken else b
    ra, re = math.radians(a), math.radians(end)
    ts = [ra + (re - ra) * i / steps for i in range(steps + 1)]
    top = ["%.1f,%.1f" % (X(t), YB(t) - lift - h) for t in ts]
    if broken:
        top += ["%.1f,%.1f" % (X(math.radians(b + d)), YB(math.radians(b + d)) - lift - h * (1 - f)) for d, f in BREAK[1:]]
        ts.append(math.radians(b))
    bot = ["%.1f,%.1f" % (X(t), YB(t) - lift) for t in reversed(ts)]
    return " ".join(top + bot)

def arch(t, lift, h):
    c = math.cos(t); w = 40 * c; x = X(t); yb = YB(t) - lift - 7; top = yb - (h - 22); r = w / 2
    return "M%.1f,%.1f L%.1f,%.1f A%.1f,%.1f 0 0 1 %.1f,%.1f L%.1f,%.1f Z" % (x - r, yb, x - r, top + r, r, r, x + r, top + r, x + r, yb), (x, top + r + (h - 22 - r) * 0.42), c

def emblem():
    s = []; stone = []
    lift = 0; nodes = []
    s.append('<ellipse cx="300" cy="%.1f" rx="300" ry="30" fill="url(#floor)"/>' % (YB(0) + 6))
    for ti, (a, b, h) in enumerate(TIERS):
        broken = b < 66
        stone.append(band(a, b, lift, h, broken=broken))
        s.append('<polygon points="%s" fill="url(#stone)"/>' % stone[-1])
        layer = []
        for d in COLS:
            if not (a + 6 <= d <= b - 6): continue
            p, n, c = arch(math.radians(d), lift, h)
            s.append('<path d="%s" fill="#0b0e15"/>' % p)
            layer.append((n, c, d))
        nodes.append(layer)
        cb = b if not broken else b - 7  # a broken floor keeps its ledge only where the wall still stands
        s.append('<polygon points="%s" fill="#7a5a2c"/>' % band(a, cb, lift + h, CORNICE)); stone.append(band(a, cb, lift + h, CORNICE))
        lift += h + CORNICE
    a, b, h = ATTIC
    stone.append(band(a, b, lift, h, broken=True))
    s.append('<polygon points="%s" fill="url(#stone)"/>' % stone[-1])
    for d in COLS:
        if a + 6 <= d <= b - 6:
            t = math.radians(d); c = math.cos(t); x = X(t); y = YB(t) - lift - h / 2
            s.append('<rect x="%.1f" y="%.1f" width="%.1f" height="%.1f" rx="2" fill="#0b0e15"/>' % (x - 7 * c, y - 9, 14 * c, 18))
    # side shading for the curve, only on the stone
    s.append('<clipPath id="stoneclip">%s</clipPath>' % "".join('<polygon points="%s"/>' % p for p in stone))
    s.append('<rect x="0" y="0" width="600" height="440" fill="url(#edge)" clip-path="url(#stoneclip)"/>')
    # the three floors are three layers of a network: each neuron talks to the ones above it
    edges = []
    for lo, hi in zip(nodes, nodes[1:]):
        for (p, c, d) in lo:
            for (q, c2, d2) in hi:
                if abs(d - d2) < 20:
                    edges.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f"/>' % (p[0], p[1], q[0], q[1]))
    s.append('<g stroke="#79e3ff" stroke-width="2.6" stroke-linecap="round" opacity="0.62" filter="url(#glow)">%s</g>' % "".join(edges))
    dots = ['<circle cx="%.1f" cy="%.1f" r="%.1f"/>' % (p[0], p[1], 8.5 * c) for layer in nodes for (p, c, d) in layer]
    s.append('<g fill="#c9f5ff" filter="url(#glow)">%s</g>' % "".join(dots))
    return "\n".join(s)

DEFS = '''<defs>
 <linearGradient id="stone" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f4dca6"/><stop offset="1" stop-color="#c0934f"/></linearGradient>
 <linearGradient id="edge" gradientUnits="userSpaceOnUse" x1="60" y1="0" x2="540" y2="0"><stop offset="0" stop-color="#000" stop-opacity="0.5"/><stop offset="0.3" stop-color="#000" stop-opacity="0"/><stop offset="0.7" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity="0.55"/></linearGradient>
 <radialGradient id="floor"><stop offset="0" stop-color="#000" stop-opacity="0.55"/><stop offset="1" stop-color="#000" stop-opacity="0"/></radialGradient>
 <radialGradient id="halo" cx="0.5" cy="0.45" r="0.5"><stop offset="0" stop-color="#4fd2ff" stop-opacity="0.28"/><stop offset="1" stop-color="#4fd2ff" stop-opacity="0"/></radialGradient>
 <linearGradient id="bg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#232a3a"/><stop offset="1" stop-color="#0c0f16"/></linearGradient>
 <filter id="glow" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="3.2" result="b"/><feMerge><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
 <filter id="shadow" x="-20%" y="-20%" width="140%" height="150%"><feDropShadow dx="0" dy="12" stdDeviation="14" flood-color="#000" flood-opacity="0.45"/></filter>
</defs>'''

body = emblem()
open(os.path.join(out, "emblem.svg"), "w").write(
    '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 600 440" width="600" height="440">%s\n<ellipse cx="300" cy="200" rx="300" ry="200" fill="url(#halo)"/>\n%s</svg>' % (DEFS, body))
# macOS icon grid: 824 squircle centred on a 1024 canvas
icon = '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024" width="1024" height="1024">%s
<g filter="url(#shadow)"><rect x="100" y="100" width="824" height="824" rx="185" fill="url(#bg)"/></g>
<rect x="101.5" y="101.5" width="821" height="821" rx="184" fill="none" stroke="#c3a16a" stroke-opacity="0.35" stroke-width="3"/>
<ellipse cx="512" cy="430" rx="360" ry="300" fill="url(#halo)"/>
<g transform="translate(142,250) scale(1.233)">%s</g></svg>''' % (DEFS, body)
open(os.path.join(out, "icon.svg"), "w").write(icon)
