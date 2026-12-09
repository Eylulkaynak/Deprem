# Builds the app's icon set from one definition: HD PNGs for USS (Resources/LearningApp/Icons, Icons.uss)
# and path data for the Painter2D icons (Scripts/LearningIconPaths.cs). Add or change an icon in ICONS, then run:
#     python icons.py            (needs Pillow, PyMuPDF and numpy)
# Unity ignores this folder because its name ends with "~".
import math, re, os, sys, hashlib, io
import fitz
from PIL import Image

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUT = os.path.join(ROOT, "Resources", "LearningApp", "Icons")
SIZE = 256

# ---------- path helpers (SVG syntax in, absolute M/L/C/Z out) ----------
def circle(cx, cy, r):
    return f"M{cx-r} {cy} A{r} {r} 0 1 0 {cx+r} {cy} A{r} {r} 0 1 0 {cx-r} {cy} Z"
def rrect(x, y, w, h, r):
    return (f"M{x+r} {y} H{x+w-r} A{r} {r} 0 0 1 {x+w} {y+r} V{y+h-r} A{r} {r} 0 0 1 {x+w-r} {y+h} "
            f"H{x+r} A{r} {r} 0 0 1 {x} {y+h-r} V{y+r} A{r} {r} 0 0 1 {x+r} {y} Z")
def star(cx, cy, ro, ri, n=5):
    pts = []
    for i in range(n * 2):
        a = math.radians(i * 180 / n - 90); r = ro if i % 2 == 0 else ri
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return "M" + " L".join(f"{x:.3f} {y:.3f}" for x, y in pts) + " Z"
def gear(cx, cy, ro, ri, teeth=8, top=9.0, base=15.0):
    pts = []
    for k in range(teeth):
        t = k * 360 / teeth
        for r, a in ((ri, t - base), (ro, t - top), (ro, t + top), (ri, t + base)):
            pts.append((cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * r))
    return "M" + " L".join(f"{x:.3f} {y:.3f}" for x, y in pts) + " Z"

def arc_to_cubics(x1, y1, rx, ry, phi, fa, fs, x2, y2):
    if rx == 0 or ry == 0 or (x1 == x2 and y1 == y2): return [("L", x2, y2)]
    phi = math.radians(phi); cp, sp = math.cos(phi), math.sin(phi)
    dx, dy = (x1 - x2) / 2, (y1 - y2) / 2
    x1p, y1p = cp * dx + sp * dy, -sp * dx + cp * dy
    rx, ry = abs(rx), abs(ry)
    lam = x1p ** 2 / rx ** 2 + y1p ** 2 / ry ** 2
    if lam > 1: s = math.sqrt(lam); rx *= s; ry *= s
    num = rx ** 2 * ry ** 2 - rx ** 2 * y1p ** 2 - ry ** 2 * x1p ** 2
    den = rx ** 2 * y1p ** 2 + ry ** 2 * x1p ** 2
    co = math.sqrt(max(0, num / den)) * (-1 if fa == fs else 1)
    cxp, cyp = co * rx * y1p / ry, -co * ry * x1p / rx
    cx, cy = cp * cxp - sp * cyp + (x1 + x2) / 2, sp * cxp + cp * cyp + (y1 + y2) / 2
    def ang(ux, uy, vx, vy):
        d = math.atan2(ux * vy - uy * vx, ux * vx + uy * vy); return d
    t1 = ang(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry)
    dt = ang((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry)
    if not fs and dt > 0: dt -= 2 * math.pi
    elif fs and dt < 0: dt += 2 * math.pi
    n = max(1, int(math.ceil(abs(dt) / (math.pi / 2) - 1e-9))); step = dt / n
    out = []; t = t1
    for _ in range(n):
        k = 4 / 3 * math.tan(step / 4)
        def pt(a): return (math.cos(a), math.sin(a))
        c1, s1 = pt(t); c2, s2 = pt(t + step)
        p1 = (c1 - k * s1, s1 + k * c1); p2 = (c2 + k * s2, s2 - k * c2); p3 = (c2, s2)
        def tr(p): return (cp * rx * p[0] - sp * ry * p[1] + cx, sp * rx * p[0] + cp * ry * p[1] + cy)
        a, b, c = tr(p1), tr(p2), tr(p3)
        out.append(("C", a[0], a[1], b[0], b[1], c[0], c[1])); t += step
    return out

def normalize(d):
    toks = re.findall(r"[MmLlHhVvCcSsQqAaZz]|-?\d*\.?\d+(?:e-?\d+)?", d)
    i = 0; cur = (0.0, 0.0); start = (0.0, 0.0); cmd = None; out = []; last_c2 = None
    def num():
        nonlocal i; v = float(toks[i]); i += 1; return v
    while i < len(toks):
        if re.match(r"[A-Za-z]", toks[i]): cmd = toks[i]; i += 1
        rel = cmd.islower(); c = cmd.upper(); ox, oy = cur if rel else (0, 0)
        if c == "Z": out.append(("Z",)); cur = start; last_c2 = None; continue
        if c == "M":
            x, y = num() + ox, num() + oy; out.append(("M", x, y)); cur = start = (x, y); cmd = "l" if rel else "L"; last_c2 = None
        elif c == "L": x, y = num() + ox, num() + oy; out.append(("L", x, y)); cur = (x, y); last_c2 = None
        elif c == "H": x = num() + ox; out.append(("L", x, cur[1])); cur = (x, cur[1]); last_c2 = None
        elif c == "V": y = num() + oy; out.append(("L", cur[0], y)); cur = (cur[0], y); last_c2 = None
        elif c == "C":
            v = [num() for _ in range(6)]; v = [v[k] + (ox if k % 2 == 0 else oy) for k in range(6)]
            out.append(("C", *v)); last_c2 = (v[2], v[3]); cur = (v[4], v[5])
        elif c == "S":
            v = [num() for _ in range(4)]; v = [v[k] + (ox if k % 2 == 0 else oy) for k in range(4)]
            c1 = (2 * cur[0] - last_c2[0], 2 * cur[1] - last_c2[1]) if last_c2 else cur
            out.append(("C", c1[0], c1[1], *v)); last_c2 = (v[0], v[1]); cur = (v[2], v[3])
        elif c == "Q":
            v = [num() for _ in range(4)]; v = [v[k] + (ox if k % 2 == 0 else oy) for k in range(4)]
            c1 = (cur[0] + 2 / 3 * (v[0] - cur[0]), cur[1] + 2 / 3 * (v[1] - cur[1]))
            c2 = (v[2] + 2 / 3 * (v[0] - v[2]), v[3] + 2 / 3 * (v[1] - v[3]))
            out.append(("C", c1[0], c1[1], c2[0], c2[1], v[2], v[3])); cur = (v[2], v[3]); last_c2 = None
        elif c == "A":
            rx, ry, phi, fa, fs = num(), num(), num(), int(num()), int(num()); x, y = num() + ox, num() + oy
            out += arc_to_cubics(cur[0], cur[1], rx, ry, phi, fa, fs, x, y); cur = (x, y); last_c2 = None
    return out

def fmt(v):
    s = f"{v:.2f}".rstrip("0").rstrip("."); return "0" if s == "-0" else s
def to_d(cmds): return " ".join(c[0] + " ".join(fmt(v) for v in c[1:]) for c in cmds)

# ---------- icon set: (mode, path) with mode S = stroke, F = fill ----------
S, F, H = "S", "F", "H"  # H: wide filled stroke, a halo behind outline icons
FLAME = "M12 21.5 C8.2 21.5 5.5 18.9 5.5 15.2 C5.5 12.6 6.9 10.8 8.3 9.2 C8.7 10.5 9.3 11.3 10.2 11.8 C10 8.3 11 5.2 13.8 2.8 C13.9 5.6 15.1 7.3 16.5 9.2 C17.7 10.8 18.5 12.6 18.5 15.2 C18.5 18.9 15.8 21.5 12 21.5 Z"
# Pointing hand used to show children where to tap.
HAND = "M9.5 15.2 V4.8 A1.5 1.5 0 0 1 12.5 4.8 V10.5 A1.5 1.5 0 0 1 15.5 10.5 V11.5 A1.5 1.5 0 0 1 18.5 11.5 V15 C18.5 18.6 16.2 21 12.8 21 H12 C9.9 21 8.6 20.1 7.4 18.4 L4.9 14.8 A1.5 1.5 0 0 1 7.3 13.1 L9.5 15.2 Z"
ICONS = {
    "education": [(S, "M2.5 9.5 L12 5 L21.5 9.5 L12 14 Z"), (S, "M6.5 11.7 V15.8 C6.5 17.4 9 18.8 12 18.8 C15 18.8 17.5 17.4 17.5 15.8 V11.7"), (S, "M21.5 9.5 V14.8")],
    "games": [(S, rrect(2, 7, 20, 11, 5.5)), (S, "M8 10.3 V14.7 M5.8 12.5 H10.2"), (F, circle(15.3, 14, 1.15)), (F, circle(18.1, 11.1, 1.15))],
    "family": [(S, circle(9, 8, 3.4)), (S, "M2.8 19.5 C2.8 16 5.5 13.8 9 13.8 C12.5 13.8 15.2 16 15.2 19.5"), (S, "M15.8 4.9 A3.4 3.4 0 0 1 15.8 11.1"), (S, "M17.8 14.2 C19.9 15 21.2 16.9 21.2 19.5")],
    "profile": [(S, circle(12, 8, 3.8)), (S, "M4.5 20 C4.5 16.2 7.8 13.8 12 13.8 C16.2 13.8 19.5 16.2 19.5 20")],
    "settings": [(S, gear(12, 12, 9.4, 7.0)), (S, circle(12, 12, 2.9))],
    "arrow": [(S, "M9 5 L16 12 L9 19")],
    "back": [(S, "M15 5 L8 12 L15 19")],
    "down": [(S, "M5 9 L12 16 L19 9")],
    "close": [(S, "M6 6 L18 18 M18 6 L6 18")],
    "check": [(S, "M4.5 12.5 L9.5 17.5 L19.5 6.5")],
    "lock": [(S, rrect(5, 10.5, 14, 10, 2.5)), (S, "M8 10.5 V7.8 A4 4 0 0 1 16 7.8 V10.5"), (S, "M12 14.5 V16.5")],
    "menu": [(S, "M4 7 H20 M4 12 H20 M4 17 H20")],
    "music": [(S, "M9 17.5 V5.8 L19.5 3.8 V15.5"), (S, circle(6.5, 17.5, 2.5)), (S, circle(17, 15.5, 2.5))],
    "volume": [(S, "M3.5 9.5 H7 L12 5.5 V18.5 L7 14.5 H3.5 Z"), (S, "M15.5 9.2 A4 4 0 0 1 15.5 14.8"), (S, "M18 6.5 A7.8 7.8 0 0 1 18 17.5")],
    "effects": [(S, "M10 4 C10.6 8.5 11.5 9.4 16 10 C11.5 10.6 10.6 11.5 10 16 C9.4 11.5 8.5 10.6 4 10 C8.5 9.4 9.4 8.5 10 4 Z"),
                (S, "M18 14 C18.3 16.3 18.7 16.7 21 17 C18.7 17.3 18.3 17.7 18 20 C17.7 17.7 17.3 17.3 15 17 C17.3 16.7 17.7 16.3 18 14 Z")],
    "bell": [(S, "M6 16.5 V11 A6 6 0 0 1 18 11 V16.5 L19.5 18.5 H4.5 Z"), (S, "M10 21 A2.2 2.2 0 0 0 14 21")],
    "clock": [(S, circle(12, 12, 8.5)), (S, "M12 7.5 V12 L15 14")],
    "pencil": [(S, "M4 20 L5 15.8 L16.2 4.6 A2.3 2.3 0 0 1 19.4 7.8 L8.2 19 Z"), (S, "M14 6.8 L17.2 10")],
    "narration": [(S, "M5 4.5 H19 A2 2 0 0 1 21 6.5 V14.5 A2 2 0 0 1 19 16.5 H12.5 L8 20.5 V16.5 H5 A2 2 0 0 1 3 14.5 V6.5 A2 2 0 0 1 5 4.5 Z"), (S, "M8.5 9.5 V11.5 M12 8 V13 M15.5 9.5 V11.5")],
    "info": [(S, circle(12, 12, 8.5)), (S, "M12 11 V16.5"), (F, circle(12, 7.7, 1.15))],
    "shield": [(S, "M12 3 L19.5 5.8 V11.2 C19.5 15.8 16.5 19.4 12 21 C7.5 19.4 4.5 15.8 4.5 11.2 V5.8 Z"), (S, "M8.8 12 L11.1 14.3 L15.3 9.7")],
    "trash": [(S, "M4.5 7 H19.5 M9.5 7 V4.5 H14.5 V7"), (S, "M6.5 7 L7.4 19.5 H16.6 L17.5 7"), (S, "M10 11 V16 M14 11 V16")],
    "reset": [(S, "M4 12 A8 8 0 1 0 12 4 C9.7 4 7.7 4.9 6.2 6.3 L4 8.5"), (S, "M4 4 V8.5 H8.5")],
    "plan": [(S, "M9 4.5 L3.5 6.5 V19.5 L9 17.5 L15 19.5 L20.5 17.5 V4.5 L15 6.5 Z"), (S, "M9 4.5 V17.5 M15 6.5 V19.5")],
    "cup": [(S, "M7.5 4 H16.5 V9.5 A4.5 4.5 0 0 1 7.5 9.5 Z"), (S, "M7.5 5.8 H4.5 V7 A3 3 0 0 0 7.5 10 M16.5 5.8 H19.5 V7 A3 3 0 0 1 16.5 10"), (S, "M12 14 V17 M8.5 20.5 H15.5 M9.5 20.5 V18.5 A1.5 1.5 0 0 1 11 17 H13 A1.5 1.5 0 0 1 14.5 18.5 V20.5")],
    "stars": [(S, star(12, 12.7, 9.3, 4.5))],
    "star-fill": [(F, star(12, 12.7, 9.3, 4.5)), (S, star(12, 12.7, 9.3, 4.5))],
    "streak": [(S, FLAME)],
    "streak-fill": [(F, FLAME), (S, FLAME)],
    "cup-fill": [(F, "M7.5 4 H16.5 V9.5 A4.5 4.5 0 0 1 7.5 9.5 Z"), (S, "M7.5 4 H16.5 V9.5 A4.5 4.5 0 0 1 7.5 9.5 Z"), (S, "M7.5 5.8 H4.5 V7 A3 3 0 0 0 7.5 10 M16.5 5.8 H19.5 V7 A3 3 0 0 1 16.5 10"), (S, "M12 14 V17 M8.5 20.5 H15.5 M9.5 20.5 V18.5 A1.5 1.5 0 0 1 11 17 H13 A1.5 1.5 0 0 1 14.5 18.5 V20.5")],
    "xp": [(S, "M13.5 2.5 L5 13.5 H11 L10.5 21.5 L19 10.5 H13 Z")],
    "medal": [(S, circle(12, 14.8, 5.4)), (S, "M8.9 10.2 L6.5 3.5 H17.5 L15.1 10.2"), (S, "M12 12.6 V17")],
    "home": [(S, "M4 10.8 L12 4 L20 10.8 V19 A1.5 1.5 0 0 1 18.5 20.5 H14.5 V14.5 H9.5 V20.5 H5.5 A1.5 1.5 0 0 1 4 19 Z")],
    "checklist": [(S, rrect(5, 4.5, 14, 16.5, 2)), (S, rrect(9, 2.8, 6, 3.4, 1)), (S, "M8.5 12 L10.5 14 L15 9.5 M8.5 17.2 H15.5")],
    "guide": [(S, "M6.5 3.5 H18.5 V20.5 H7 A2 2 0 0 1 5 18.5 V5 A1.5 1.5 0 0 1 6.5 3.5 Z"), (S, "M5 18.5 A2 2 0 0 1 7 16.5 H18.5"), (S, "M10 3.5 V9.5 L12 8 L14 9.5 V3.5")],
    "board": [(S, rrect(3.5, 11, 4.6, 9.5, 1)), (S, rrect(9.7, 4.5, 4.6, 16, 1)), (S, rrect(15.9, 14, 4.6, 6.5, 1))],
    "heart": [(F, "M12 20.5 C12 20.5 3.5 15.3 3.5 9.2 A4.4 4.4 0 0 1 12 7.3 A4.4 4.4 0 0 1 20.5 9.2 C20.5 15.3 12 20.5 12 20.5 Z"),
              (S, "M12 20.5 C12 20.5 3.5 15.3 3.5 9.2 A4.4 4.4 0 0 1 12 7.3 A4.4 4.4 0 0 1 20.5 9.2 C20.5 15.3 12 20.5 12 20.5 Z")],
    "play": [(S, circle(12, 12, 8.5)), (S, "M10 8.3 V15.7 L16 12 Z")],
    "mail": [(S, rrect(3, 5.5, 18, 13, 2.5)), (S, "M3.6 7.5 L12 13.5 L20.4 7.5")],
    "swap": [(S, "M4 8 H19 M15.5 4.5 L19 8 L15.5 11.5"), (S, "M20 16 H5 M8.5 12.5 L5 16 L8.5 19.5")],
    "list": [(S, "M9 6.5 H20 M9 12 H20 M9 17.5 H20"), (F, circle(4.8, 6.5, 1.2)), (F, circle(4.8, 12, 1.2)), (F, circle(4.8, 17.5, 1.2))],
    "mistakes": [(S, circle(12, 12, 8.5)), (S, "M9.2 9.5 A2.9 2.9 0 1 1 12 12.6 V14"), (F, circle(12, 17, 1.15))],
    "link": [(S, "M10 14 A4 4 0 0 0 15.7 14 L19 10.7 A4 4 0 0 0 13.3 5 L12 6.3"), (S, "M14 10 A4 4 0 0 0 8.3 10 L5 13.3 A4 4 0 0 0 10.7 19 L12 17.7")],
    "globe": [(S, circle(12, 12, 8.5)), (S, "M3.5 12 H20.5"), (S, "M12 3.5 C9.2 6 9.2 18 12 20.5 C14.8 18 14.8 6 12 3.5")],
    "plus": [(S, "M12 5 V19 M5 12 H19")],
    "eye": [(S, "M2.5 12 C5 7.5 8.3 5.5 12 5.5 C15.7 5.5 19 7.5 21.5 12 C19 16.5 15.7 18.5 12 18.5 C8.3 18.5 5 16.5 2.5 12 Z"), (S, circle(12, 12, 3))],
    "doc": [(S, "M7 3.5 H14 L18.5 8 V19 A1.5 1.5 0 0 1 17 20.5 H7 A1.5 1.5 0 0 1 5.5 19 V5 A1.5 1.5 0 0 1 7 3.5 Z"), (S, "M14 3.5 V8 H18.5 M9 12.5 H15 M9 16 H15")],
    "play-fill": [(F, "M8 5.2 C8 4.4 8.9 3.9 9.6 4.3 L19 10.9 C19.7 11.4 19.7 12.6 19 13.1 L9.6 19.7 C8.9 20.1 8 19.6 8 18.8 Z")],
    "hand": [(S, HAND), (S, "M12.5 10.5 V13 M15.5 11.5 V13.5")],
    "hand-fill": [(H, HAND)],
    "stop-fill": [(F, "M8.5 7 H15.5 A1.5 1.5 0 0 1 17 8.5 V15.5 A1.5 1.5 0 0 1 15.5 17 H8.5 A1.5 1.5 0 0 1 7 15.5 V8.5 A1.5 1.5 0 0 1 8.5 7 Z")],
}

def svg(parts, color="#ffffff", width=2.0):
    body = ""
    for mode, d in parts:
        d = to_d(normalize(d))
        if mode == F: body += f'<path d="{d}" fill="{color}" stroke="none"/>'
        elif mode == H: body += f'<path d="{d}" fill="{color}" stroke="{color}" stroke-width="{width * 2.6}" stroke-linejoin="round"/>'
        else: body += f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{width}" stroke-linecap="round" stroke-linejoin="round"/>'
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="24" height="24">{body}</svg>'

def render(markup, size=SIZE, mono=True):
    page = fitz.open(stream=markup.encode(), filetype="svg")[0]
    pix = page.get_pixmap(matrix=fitz.Matrix(size / 24, size / 24), alpha=True)
    im = Image.frombytes("RGBA", (pix.width, pix.height), pix.samples)
    r, g, b, a = im.split()
    if mono:
        white = Image.new("L", im.size, 255); return Image.merge("RGBA", (white, white, white, a))
    # un-premultiply colour
    import numpy as np
    arr = np.asarray(im).astype("float32"); al = arr[..., 3:4]
    rgb = np.where(al > 0, np.clip(arr[..., :3] * 255.0 / np.maximum(al, 1), 0, 255), 0)
    return Image.fromarray(np.concatenate([rgb, al], axis=-1).astype("uint8"), "RGBA")

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 512
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""
def guid_for(name): return hashlib.md5(("deprem-imo-icon:" + name).encode()).hexdigest()
def write_meta(path, name):
    if not os.path.exists(path + ".meta"):
        io.open(path + ".meta", "w", encoding="utf-8", newline="\n").write(META.format(guid=guid_for(name)))

def main():
    os.makedirs(OUT, exist_ok=True)
    folder_meta = OUT + ".meta"
    if not os.path.exists(folder_meta):
        io.open(folder_meta, "w", newline="\n").write(
            f"fileFormatVersion: 2\nguid: {guid_for('folder')}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    for name, parts in ICONS.items():
        path = os.path.join(OUT, name + ".png"); render(svg(parts)).save(path); write_meta(path, name)
    star_d = to_d(normalize(star(12, 12.6, 9.6, 4.7)))
    gold = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="24" height="24">'
            f'<path d="{star_d}" fill="#ffb21e" stroke="#f0820f" stroke-width="1.7" stroke-linejoin="round"/>'
            f'<path d="{to_d(normalize("M8.3 10.2 C9.2 9.9 10 9.3 10.6 8.2"))}" fill="none" stroke="#ffe19a" stroke-width="1.1" stroke-linecap="round"/></svg>')
    art = os.path.join(ROOT, "Resources", "LearningApp", "Art", "icon-star.png")
    render(gold, 256, mono=False).save(art)
    # USS classes
    lines = ["/* Assets/LearningApp/Editor/Icons~/icons.py üretir: tek tip, HD ve renklendirilebilir ikon seti. */",
             ".ui-icon { width: 24px; height: 24px; flex-shrink: 0; -unity-background-scale-mode: scale-to-fit; -unity-background-image-tint-color: var(--accent); }"]
    for name in ICONS: lines.append(f'.icon-{name} {{ background-image: url("Icons/{name}.png"); }}')
    uss = os.path.join(ROOT, "Resources", "LearningApp", "Icons.uss")
    io.open(uss, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    if not os.path.exists(uss + ".meta"):
        ref = io.open(os.path.join(ROOT, "Resources", "LearningApp", "Online.uss.meta"), encoding="utf-8").read()
        io.open(uss + ".meta", "w", encoding="utf-8", newline="\n").write(re.sub(r"guid: \w+", "guid: " + guid_for("uss"), ref))
    # C# path data for Painter2D
    cs = ["// Assets/LearningApp/Editor/Icons~/icons.py üretir. Elle düzenleme: ikon setini betikte değiştir.", "using System.Collections.Generic;", "",
          "namespace Deprem.Learning", "{", "    internal static class LearningIconPaths", "    {",
          "        // Her parça S (çizgi) ya da F (dolgu) ile başlar; komutlar mutlak M, L, C, Z.",
          "        public static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>", "        {"]
    for name, parts in ICONS.items():
        items = ", ".join('"' + mode + " " + to_d(normalize(d)) + '"' for mode, d in parts)
        cs.append(f'            ["{name}"] = new[] {{ {items} }},')
    cs += ["        };", "    }", "}", ""]
    io.open(os.path.join(ROOT, "Scripts", "LearningIconPaths.cs"), "w", encoding="utf-8", newline="\n").write("\n".join(cs))
    # preview sheet
    names = list(ICONS); cols = 10; cell = 96
    sheet = Image.new("RGBA", (cols * cell, ((len(names) + cols - 1) // cols) * cell), (29, 51, 114, 255))
    for k, name in enumerate(names):
        im = render(svg(ICONS[name]), 72); sheet.alpha_composite(im, ((k % cols) * cell + 12, (k // cols) * cell + 12))
    sheet.save(os.path.join(os.path.dirname(os.path.abspath(__file__)), "icons-preview.png"))
    print(len(names), "icons")

if __name__ == "__main__": main()
