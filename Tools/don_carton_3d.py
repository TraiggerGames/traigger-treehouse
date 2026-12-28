"""Construye a «Don Cartón» en 3D (CC0): textura, malla, huesos y formas de la cara.

    python3 Tools/don_carton_3d.py      (necesita Pillow, NumPy y Blender; BLENDER=/ruta/a/blender si no está en el PATH)

Escribe Assets/Traigger/Resources/Skins3D/DonCarton3D. Sirve de ejemplo para tu propio modelo: los nombres de los huesos y de
las formas son los que busca Skin3DAvatar (docs/PIELES_3D.md). Metros; el personaje mira hacia -Y y su izquierda es +X.
"""
import math, os, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets/Traigger/Resources/Skins3D/DonCarton3D"
SIZE = 2048
# Zonas de la textura: x, y (desde arriba), ancho, alto, en píxeles.
REGION = dict(body=(8, 8, 640, 614), head=(664, 8, 760, 612), card=(8, 640, 600, 600), tube=(624, 640, 400, 600),
              bubble=(1040, 640, 400, 400), tape=(1040, 1056, 400, 184), tag=(8, 1256, 500, 330), inner=(1456, 640, 400, 600), edge=(1440, 8, 600, 60))
SWATCH = ["brown", "white", "pupil", "mouth", "tongue", "red", "blush", "lip", "tooth"]
GLOSS = dict(white=.93, pupil=.95, mouth=.35, tongue=.72, tooth=.85, red=.3, blush=.35, brown=.35, lip=.3)


# ---------------------------------------------------------------- textura: color, relieve y brillo
def texture():
    sys.path.insert(0, str(ROOT / "Tools"))
    import random
    import numpy as np
    from PIL import Image, ImageFilter
    from don_carton import Piece
    rng = np.random.default_rng(4); OUT.mkdir(parents=True, exist_ok=True)
    color = np.zeros((SIZE, SIZE, 3)); height = np.zeros((SIZE, SIZE)); gloss = np.full((SIZE, SIZE), .18)
    def noise(h, w, size):                      # manchas suaves
        n = Image.fromarray((rng.random((max(2, h // size + 2), max(2, w // size + 2))) * 255).astype("uint8")); return np.asarray(n.resize((w, h), Image.BICUBIC)) / 255 - .5
    def kraft(h, w, base, waves=34):            # papel kraft: manchas, fibras y las ondas de dentro que se adivinan
        x = np.linspace(0, waves * 2 * math.pi, w)[None, :]; wave = np.sin(x) * .5
        tone = 1 + noise(h, w, 90) * .10 + noise(h, w, 9) * .05 + (rng.random((h, w)) - .5) * .05 + wave * .018
        fib = Image.new("L", (w, h), 128)
        from PIL import ImageDraw
        d = ImageDraw.Draw(fib); r = random.Random(w * h)
        for _ in range(w * h // 700):
            a, b, l = r.randrange(w), r.randrange(h), r.randrange(4, 22); d.line((a, b, a + l, b + r.randrange(-3, 4)), fill=r.choice((96, 112, 150, 168)))
        f = np.asarray(fib.filter(ImageFilter.GaussianBlur(.6))) / 255 - .5
        return np.array(base)[None, None] / 255 * (tone + f * .16)[..., None], wave * .55 + f * 1.6 + noise(h, w, 60) * 5
    def put(name, c, z, g=.18):
        x, y, w, h = REGION[name]; m = 6
        pad = lambda a: np.pad(a, ((m, m), (m, m)) + ((0, 0),) * (a.ndim - 2), mode="edge")
        sl = (slice(y - m, y + h + m), slice(x - m, x + w + m)); color[sl] = pad(c); height[sl] = pad(z); gloss[sl] = pad(np.broadcast_to(np.asarray(g, float), (h, w)))
    def stamp(name, piece):                     # lo impreso o pegado encima: imagen RGBA de la zona
        x, y, w, h = REGION[name]; a = np.asarray(piece.im.resize((w, h), Image.LANCZOS)) / 255.; return a[..., :3], a[..., 3:]
    CARDBOARD, DARK, LIGHT, TAPE = (197, 150, 102), (138, 98, 62), (212, 168, 118), (222, 186, 112); INKED = (58, 42, 34, 255)

    x, y, w, h = REGION["body"]; c, z = kraft(h, w, CARDBOARD)
    p = Piece(0, 0, 1.2, 1.15); p.poly([(.18, .12), (.96, .12), (.96, .52), (.18, .52)], (244, 240, 230, 255), 0); label = stamp("body", p)[1][..., 0]
    rnd = random.Random(8); q = .23
    while q < .89:
        k = rnd.choice((.010, .016, .026)); p.poly([(q, .23), (q + k, .23), (q + k, .48), (q, .48)], INKED, 0); q += k + rnd.choice((.012, .020))
    p.text(.57, .175, "0 000000 000000", .07, INKED); p.text(.55, .76, "VTUBER", .19, INKED); p.text(.55, .61, "GENÉRICO - 1 UD.", .088, INKED)
    a, m = stamp("body", p); worn = np.clip(.93 + noise(h, w, 5) * .5, 0, 1)[..., None]; put("body", c * (1 - m * worn) + a * m * worn, z * (1 - label * .8) + label * 5, .18 + label * .3)

    x, y, w, h = REGION["head"]; c, z = kraft(h, w, CARDBOARD); p = Piece(0, 0, 1.2, .966)
    for ax in (.98, 1.08):
        p.poly([(ax - .016, .77), (ax + .016, .77), (ax + .016, .85), (ax + .04, .85), (ax, .92), (ax - .04, .85), (ax - .016, .85)], (176, 52, 40, 255), 0)
    a, m = stamp("head", p); worn = np.clip(.88 + noise(h, w, 5) * .7, 0, 1)[..., None]; put("head", c * (1 - m * worn) + a * m * worn, z)
    for n, base in (("card", CARDBOARD), ("inner", DARK)):
        x, y, w, h = REGION[n]; put(n, *kraft(h, w, base))
    x, y, w, h = REGION["tube"]; c, z = kraft(h, w, LIGHT, 6); v, u = np.mgrid[0:h, 0:w]; seam = ((v / h * 7 + u / w * 1) % 1)      # tubo enrollado en espiral
    groove = np.exp(-((seam - .5) / .035) ** 2); put("tube", c * (1 - groove * .38)[..., None], z - groove * 9)
    x, y, w, h = REGION["bubble"]; v, u = np.mgrid[0:h, 0:w]; n = 9; cy = v / h * n; row = np.floor(cy); cx = u / w * n + (row % 2) * .5
    r = np.hypot((cx % 1) - .5, (cy % 1) - .5) / .44; dome = np.sqrt(np.clip(1 - r * r, 0, 1))
    put("bubble", np.array((178, 212, 226))[None, None] / 255 * (.88 + dome * .20)[..., None], dome * 17, .55 + (dome > 0) * .37)
    x, y, w, h = REGION["tape"]; wr = noise(h, w, 26) * 4 + noise(h, w, 7); put("tape", np.array(TAPE)[None, None] / 255 * (1 + wr * .022)[..., None], wr * 1.6, .74)
    x, y, w, h = REGION["edge"]; v, u = np.mgrid[0:h, 0:w]; t = v / h; mid = .5 + .30 * np.sin(u / w * 2 * math.pi * 26)     # canto: dos tapas y la onda en medio
    paper = np.maximum(np.maximum(t < .16, t > .84), np.abs(t - mid) < .13).astype(float); k, z = kraft(h, w, LIGHT, 1)
    put("edge", k * (.36 + .64 * paper)[..., None], paper * 8)
    x, y, w, h = REGION["tag"]; c, z = kraft(h, w, (242, 234, 212), 1); p = Piece(0, 0, .75, .495); p.dot(.09, .2475, .042, .042, (150, 116, 70, 255)); p.dot(.09, .2475, .024, .024, (40, 30, 26, 255)); p.text(.43, .2475, "0 €", .27, (182, 44, 44, 255))
    a, m = stamp("tag", p); put("tag", c * (1 - m) + a * m, z * .5)
    dyes = dict(brown=(84, 56, 38), white=(250, 250, 248), pupil=(16, 15, 18), mouth=(96, 30, 34), tongue=(226, 104, 112), red=(186, 44, 48), blush=(232, 122, 112), lip=(112, 72, 44), tooth=(250, 246, 234))
    for i, n in enumerate(SWATCH):
        b = (slice(1800, 1910), slice(8 + i * 120, 118 + i * 120)); color[b] = np.array(dyes[n]) / 255; gloss[b] = GLOSS[n]
    blur = sum(np.roll(height, (i, j), (0, 1)) * k for i, j, k in ((0, 0, .4), (0, 1, .15), (0, -1, .15), (1, 0, .15), (-1, 0, .15)))
    dx = (np.roll(blur, -1, 1) - np.roll(blur, 1, 1)) * .16; dy = (np.roll(blur, -1, 0) - np.roll(blur, 1, 0)) * .16
    nrm = np.dstack((-dx, dy, np.ones_like(dx))); nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    save = lambda a, n, mode: Image.fromarray((np.clip(a, 0, 1) * 255).round().astype("uint8"), mode).save(OUT / f"DonCarton3D_{n}.png", optimize=True)
    save(color, "color", "RGB"); save(nrm * .5 + .5, "normal", "RGB")
    save(np.dstack((np.zeros_like(gloss), np.ones_like(gloss), np.zeros_like(gloss), gloss)), "mask", "RGBA")
    (OUT / "instalado.txt").write_text("Indica a la app que este modelo está en esta copia del proyecto.\n")


# ---------------------------------------------------------------- malla
HEAD = dict(w=.36, d=.27, z0=.89, z1=1.18); FRONT = -HEAD["d"] / 2; ROUND = .012
EYE_X, EYE_Z, EYE_R, DOME = .066, 1.078, .037, .017
BALL = (EYE_R ** 2 + DOME ** 2) / (2 * DOME)    # radio de la esfera de la que sale cada ojo saltón
MOUTH_Z = .968
SMOOTH = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, (x - a) / (b - a))))
PARTS = ["Head", "Body", "Arms", "Legs"]


class Mesh:
    """Vértices con su peso, su normal (si se sabe) y, si son de la cara, una función que dice dónde están en cada forma."""
    def __init__(s): s.co, s.w, s.faces, s.uv, s.move, s.part, s.normal, s.shade, s.now = [], [], [], [], {}, [], {}, {}, "Body"

    def v(s, p, w, move=None, normal=None, shade=None):
        i = len(s.co); s.co.append(tuple(p)); s.w.append(w if isinstance(w, dict) else {w: 1})
        if move: s.move[i] = move
        if normal: s.normal[i] = tuple(normal)
        if shade is not None: s.shade[i] = shade     # sombra fija; si no, se calcula
        return i

    def f(s, ids, uv):
        if isinstance(uv, str):                 # color liso: un poco de recorrido para que haya tangentes
            i = SWATCH.index(uv); uv = [((8 + i * 120 + 55 + 140 * (s.co[k][0] - s.co[ids[0]][0])) / SIZE, 1 - (1855 - 140 * (s.co[k][2] - s.co[ids[0]][2] + s.co[k][1] - s.co[ids[0]][1])) / SIZE) for k in ids]
        s.faces.append(tuple(ids)); s.uv.append(uv); s.part.append(s.now)

    @staticmethod
    def at(region, a, b):                       # a, b de 0 a 1, con b hacia arriba
        x, y, w, h = REGION[region]; return ((x + a * w) / SIZE, 1 - (y + (1 - b) * h) / SIZE)

    def grid(s, rows, uv, closed=False, flip=False):
        """rows: filas de vértices; uv(a, b) o un color."""
        n, m = len(rows), len(rows[0])
        for j in range(n - 1):
            for i in range(m if closed else m - 1):
                k = (i + 1) % m; ids = [rows[j][i], rows[j][k], rows[j + 1][k], rows[j + 1][i]]
                t = uv if isinstance(uv, str) else [uv(i / m, j / (n - 1)), uv((i + 1) / m, j / (n - 1)), uv((i + 1) / m, (j + 1) / (n - 1)), uv(i / m, (j + 1) / (n - 1))] if closed else [uv(a / (m - 1), b / (n - 1)) for a, b in ((i, j), (k, j), (k, j + 1), (i, j + 1))]
                if flip: ids = ids[::-1]; t = t if isinstance(t, str) else t[::-1]
                s.f(ids, t)

    def box(s, c, size, w, front="card", side="card", turn=None, r=.006, skip=(), hollow=False, ends=None, top=None):
        """Caja de cartón con los cantos redondeados."""
        half = [v / 2 for v in size]; r = min(r, min(half) * .95)
        # Eje de cada cara: normal, horizontal y vertical vistos desde fuera.
        for name, (N, U, V) in dict(front=((0, -1, 0), (1, 0, 0), (0, 0, 1)), back=((0, 1, 0), (-1, 0, 0), (0, 0, 1)), left=((1, 0, 0), (0, 1, 0), (0, 0, 1)),
                                    right=((-1, 0, 0), (0, -1, 0), (0, 0, 1)), top=((0, 0, 1), (1, 0, 0), (0, 1, 0)), bottom=((0, 0, -1), (1, 0, 0), (0, -1, 0))).items():
            if name in skip: continue
            hu, hv = (sum(abs(A[i]) * half[i] for i in range(3)) for A in (U, V)); hn = sum(abs(N[i]) * half[i] for i in range(3))
            def steps(h):
                flat = max(h - r, 0); k = max(2, min(10, round(flat / .02))); b = [math.tan(a * math.pi / 180) for a in (45, 30, 15)]
                return [(-flat, -t) for t in b] + [(-flat + 2 * flat * i / k, 0) for i in range(k + 1)] + [(flat, t) for t in b[::-1]]
            rows = []; su, sv = steps(hu), steps(hv)
            for v, tv in sv:
                row = []
                for u, tu in su:
                    d = [N[i] + U[i] * tu + V[i] * tv for i in range(3)]; l = math.sqrt(sum(a * a for a in d)); d = [a / l for a in d]
                    p = [N[i] * (hn - r) + U[i] * u + V[i] * v + d[i] * r for i in range(3)]
                    if turn: p, d = turn(p), turn(d)
                    row.append(s.v([c[i] + p[i] for i in range(3)], w, None, d))
                rows.append(row)
            region = front if name == "front" else (ends if ends and name in ("left", "right", "front", "back") else top if top and name in ("top", "bottom") else side)
            if ends and name == "front": region = ends
            U0 = lambda i, st, h: (st[i][0] + math.copysign(r, st[i][1]) * min(1, abs(st[i][1])) * .8 * (st[i][1] != 0) + h) / (2 * h)
            for j in range(len(sv) - 1):
                for i in range(len(su) - 1):
                    if hollow and name == "front" and su[i][1] == su[i + 1][1] == 0 and sv[j][1] == sv[j + 1][1] == 0: continue
                    s.f([rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]], [s.at(region, min(1, max(0, U0(a, su, hu))), min(1, max(0, U0(b, sv, hv)))) for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))])

    def tube(s, pts, r, weights, region=None, color=None, n=18, squash=(1, 1), move=None, shade=None, caps=True):
        """Tubo por una lista de puntos. r y weights pueden cambiar en cada punto."""
        from mathutils import Vector
        pts = [Vector(p) for p in pts]; rings = []; m = len(pts); side = None
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized()
            side = (side - t * side.dot(t)).normalized() if side else (t.cross(Vector((0, 0, 1))) if abs(t.z) < .9 else t.cross(Vector((0, 1, 0)))).normalized()
            up = t.cross(side); rr = r[i] if isinstance(r, list) else r; row = []
            for k in range(n):
                a = 2 * math.pi * k / n; o = side * (math.cos(a) * rr * squash[0]) + up * (math.sin(a) * rr * squash[1])
                row.append(s.v(p + o, weights[i] if isinstance(weights, list) else weights, (lambda shape, i=i, o=o: tuple(Vector(move(i, shape)) + o)) if move else None, None, shade))
            rings.append(row)
        uv = color or (lambda a, b: s.at(region, a, b)); s.grid(rings, uv, True)
        if caps:
            for row, i, flip in ((rings[0], 0, True), (rings[-1], m - 1, False)):
                c = s.v(pts[i], weights[i] if isinstance(weights, list) else weights, (lambda shape, i=i: tuple(move(i, shape))) if move else None, None, shade)
                for k in range(n):
                    ids = [c, row[k], row[(k + 1) % n]]; s.f(ids[::-1] if flip else ids, color or [s.at(region, .5, .5), s.at(region, .55, .5), s.at(region, .5, .55)])


def face(m, q, w, fn, shade=None):              # vértice de la cara: fn(q, forma) -> x, z, cuánto sobresale
    def move(shape): x, z, d = fn(q, shape); return (x, FRONT - d, z)
    return m.v(move(None), w, move, None, shade)


# La boca cambia de contorno: medio ancho, apertura del labio de arriba y del de abajo, y altura de las comisuras.
REST = dict(w=.040, up=0, low=0, corner=.009)
MOUTH = {
    "vrc.v_aa": dict(w=.037, up=.008, low=.038, corner=.006), "vrc.v_oh": dict(w=.024, up=.012, low=.030, corner=0),
    "vrc.v_ou": dict(w=.014, up=.008, low=.014, corner=0), "vrc.v_e": dict(w=.044, up=.008, low=.022), "vrc.v_ih": dict(w=.046, up=.006, low=.012),
    "vrc.v_ff": dict(w=.036, up=.004, low=.003), "vrc.v_ss": dict(w=.046, up=.005, low=.006), "vrc.v_ch": dict(w=.022, up=.010, low=.012, corner=0),
    "vrc.v_th": dict(w=.034, up=.004, low=.010), "vrc.v_dd": dict(w=.036, up=.007, low=.014), "vrc.v_kk": dict(w=.036, up=.006, low=.018),
    "vrc.v_nn": dict(w=.036, up=.005, low=.008), "vrc.v_rr": dict(w=.026, up=.008, low=.012, corner=.003), "vrc.v_pp": dict(w=.034, corner=.004),
    "vrc.v_sil": dict(w=.0402), "HappyMouth": dict(w=.048, corner=.022), "SadMouth": dict(w=.038, corner=-.012),
    "Traigger_SmileL": dict(cL=.015, wL=.009), "Traigger_SmileR": dict(cR=.015, wR=.009), "Traigger_FrownL": dict(cL=-.019), "Traigger_FrownR": dict(cR=-.019),
    "Traigger_JawSide": dict(jaw=.012), "Traigger_JawForward": dict(e=.004, z=-.004), "Traigger_LipSide": dict(x=.018),
    "Traigger_LipUpper": dict(up=.004), "Traigger_LipLower": dict(z=.007, corner=.002), "Traigger_CornerL": dict(wL=.013), "Traigger_CornerR": dict(wR=.013),
    "Traigger_PressL": dict(cL=-.007, wL=.004), "Traigger_PressR": dict(cR=-.007, wR=.004), "Traigger_UpperL": dict(uL=.011), "Traigger_UpperR": dict(uR=.011),
    "Traigger_LowerL": dict(lL=.012), "Traigger_LowerR": dict(lR=.012), "Traigger_RollUpper": dict(thinU=.8), "Traigger_RollLower": dict(thinD=.8),
    "Traigger_Purse": dict(w=.016, corner=0, e=.007), "Traigger_NoseL": dict(uL=.004), "Traigger_NoseR": dict(uR=.004),
}



def lips(a, shape, out=0):
    """Punto del borde de la boca en el ángulo a (0 = comisura izquierda del personaje); out: metros hacia fuera."""
    g = dict(REST, **MOUTH.get(shape, {})); u, s = math.cos(a), math.sin(a); L = SMOOTH(-.5, .5, u); R = 1 - L
    w = g["w"] + g.get("wL", 0) * L + g.get("wR", 0) * R; lift = g["corner"] + g.get("cL", 0) * L + g.get("cR", 0) * R
    up = g["up"] + g.get("uL", 0) * L + g.get("uR", 0) * R; low = g["low"] + g.get("lL", 0) * L + g.get("lR", 0) * R
    x = u * w + g.get("x", 0) + g.get("jaw", 0) * (.35 + max(0, -s)); z = MOUTH_Z + g.get("z", 0) + lift * (u * u - .4) + (up if s > 0 else low) * s
    roll = -.006 * (g.get("thinU", 0) if s > 0 else g.get("thinD", 0)) * abs(s)
    return x + out * u, z + out * s + roll * s * .4, g.get("e", 0) + roll


def puff(x, z, shape):                          # el cartón se abomba al inflar los carrillos
    return .016 * math.exp(-(((abs(x) - .125) / .042) ** 2 + ((z - .988) / .042) ** 2)) if shape == "Traigger_Puff" else 0


def front(m):
    """El frente de la caja, con la boca recortada de verdad."""
    from math import atan2, cos, sin, pi
    w, z0, z1 = HEAD["w"] / 2 - ROUND, HEAD["z0"] + ROUND, HEAD["z1"] - ROUND
    corners = [atan2(z - MOUTH_Z, x) % (2 * pi) for x in (-w, w) for z in (z0, z1)]; ang = sorted([2 * pi * i / 64 for i in range(64) if min(abs(2 * pi * i / 64 - c) for c in corners) > .02] + corners)
    def limit(a):
        k = min([w / abs(cos(a)) if abs(cos(a)) > 1e-6 else 9, ((z1 if sin(a) > 0 else z0) - MOUTH_Z) / sin(a) if abs(sin(a)) > 1e-6 else 9]); return k * cos(a), MOUTH_Z + k * sin(a)
    ts = [0, .05, .11, .18, .26, .35, .45, .56, .68, .80, .90, 1]
    def fn(q, shape):
        a, t = q; x, z, e = lips(a, shape, .002); bx, bz = limit(a); x, z = x + (bx - x) * t, z + (bz - z) * t; return x, z, e * (1 - t) ** 3 + puff(x, z, shape)
    rows = [[face(m, (a, t), "Head", fn) for a in ang] for t in ts]
    for r in rows:
        for i in r: m.normal[i] = (0, -1, 0)
    uv = lambda i: m.at("head", (m.co[i][0] + HEAD["w"] / 2) / HEAD["w"], (m.co[i][2] - HEAD["z0"]) / (HEAD["z1"] - HEAD["z0"]))
    for j in range(len(ts) - 1):
        for i in range(len(ang)):
            k = (i + 1) % len(ang); ids = [rows[j][i], rows[j + 1][i], rows[j + 1][k], rows[j][k]]; m.f(ids, [uv(q) for q in ids])


def mouth(m):
    N = 48; ang = [2 * math.pi * i / N for i in range(N)]
    # Labio: un cordón redondeado alrededor del hueco.
    K = 8; rows = [[face(m, (a, 2 * math.pi * k / K), "Head", lambda q, s: (lambda p: (p[0], p[1], p[2] + .0036 * math.cos(q[1]) + .0008))(lips(q[0], s, .0030 + .0034 * math.sin(q[1])))) for a in ang] for k in range(K + 1)]
    m.grid(rows, "lip", True, flip=True)
    # Cavidad con fondo.
    depth = [(0, 1, .55), (-.012, .99, .42), (-.028, .95, .28), (-.045, .85, .16), (-.055, .6, .10), (-.057, 0, .08)]
    def cave(q, s):
        a, (d, k, _) = q; x, z, e = lips(a, s, .001); cx = lips(math.pi / 2, s)[0]; cz = (lips(math.pi / 2, s)[1] + lips(-math.pi / 2, s)[1]) / 2; return cx + (x - cx) * k, cz + (z - cz) * k, d + e
    m.grid([[face(m, (a, r), "Head", cave, r[2]) for a in ang] for r in depth], "mouth", True, flip=False)
    # Dientes de arriba y lengua: crecen con la apertura.
    cols = [math.pi * (.10 + .80 * i / 20) for i in range(21)]
    def span(a, s): xu, zu, e = lips(a, s); return xu, zu, lips(-a, s)[1], e
    def teeth(q, s):
        a, k = q; x, zu, zd, e = span(a, s); h = min(.0105, .34 * (zu - zd)) * (1 - .25 * abs(math.cos(a))); back = .010 * math.cos(a) ** 2
        z, d = {0: (zu + .0015, -.004), 1: (zu - h * .8, -.0035), 2: (zu - h, -.0055), 3: (zu - h, -.011), 4: (zu + .0015, -.012)}[k]; return x * .97, z, d - back + e
    m.grid([[face(m, (a, k), "Head", teeth, .9) for a in cols] for k in range(5)], "tooth", flip=False)
    def tongue(q, s):
        a, t = q; x, zu, zd, e = span(a, s); cx = span(math.pi / 2, s)[0]; g = math.sin((a - cols[0]) / (cols[-1] - cols[0]) * math.pi)
        return cx + (x - cx) * .80, zd - .001 + (zu - zd) * .46 * math.sqrt(max(0, g)) * math.sin(math.pi * min(1, .12 + .62 * t)), -.007 - .040 * t + e
    m.grid([[face(m, (a, t / 8), "Head", tongue, .85) for a in cols] for t in range(9)], "tongue", flip=True)
    # Lengua fuera: en reposo está escondida detrás del fondo de la boca.
    rows, n = 14, 16
    def out(q, s):
        t, f = q; r = math.sqrt(max(0, 1 - max(0, (t - .62) / .38) ** 2)) if t < 1 else 0; u, v = math.cos(f), math.sin(f)
        x, z, d = u * .014 * r, MOUTH_Z - .004 * t + v * .002 * r, -.100 + .01 * t
        if s and s.startswith("Traigger_"): return x, z, d
        if s == "TraiggerTongueOut":
            c = -.034 + .062 * SMOOTH(0, .55, t) + .004 * t; drop = -.006 - .046 * SMOOTH(.28, 1, t) * t; thick = .0062 * r * (1 - .35 * u * u)
            bend = SMOOTH(.25, .75, t); x, z, d = u * .021 * r, MOUTH_Z + drop + v * thick * (1 - bend) - .002, c + v * thick * bend
        elif s == "TraiggerTongueTip": z -= .020 * SMOOTH(.4, 1, t)
        elif s == "TraiggerTongueLeft": x += .014 * t * t
        elif s == "TraiggerTongueRight": x -= .014 * t * t
        return x, z, d
    m.grid([[face(m, (j / rows, 2 * math.pi * k / n), "Head", out, .95) for k in range(n)] for j in range(rows + 1)], "tongue", True, flip=False)


def eyes(m):
    for side, n in ((1, "L"), (-1, "R")): eye(m, side, n)


def eye(m, side, n):
    """Ojo saltón de manualidades: aro, cúpula y una pupila que gira sobre ella."""
    cx = side * EYE_X; N = 36
    def lid(x, z, shape):                       # párpado: recorta o aplasta el ojo; el último valor es cuánto relieve queda
        u, v = x - cx, z - EYE_Z; k = u / EYE_R; inner = -side * k; keep = 1
        if shape == "Blink_" + n: v = -.006 - .010 * (1 - k * k); keep = 0
        elif shape == "HappyBlink_" + n: v = -.006 + .016 * (1 - k * k); keep = 0
        elif shape == "HappyEye_" + n: v = max(v, -.017 + .012 * (1 - k * k))
        elif shape == "AngryEye_" + n: v = min(v, .013 - .015 * inner)
        elif shape == "SadEye_" + n: v = min(v, .013 + .013 * inner)
        elif shape == "FearEye_" + n: u, v = u * 1.12, v * 1.14
        return cx + u, EYE_Z + v, keep
    ang = [2 * math.pi * i / N for i in range(N)]; K = 8
    def rim(q, s):                              # aro de cartón
        a, b = q; x, z, _ = lid(cx + (EYE_R + .0015) * math.cos(a), EYE_Z + (EYE_R + .0015) * math.sin(a), s); o = .0040 * math.sin(b)
        return x + o * math.cos(a), z + o * math.sin(a), .0045 * math.cos(b) + .001
    m.grid([[face(m, (a, 2 * math.pi * k / K), "Head", rim) for a in ang] for k in range(K + 1)], "brown", True, flip=True)
    def cap(radius, spread, color, w, ox, oz, small=1):   # casquete de esfera
        top = math.asin(spread / radius); base = BALL - DOME
        def fn(q, s):
            t, a = q; k = small if s == "FearEye_" + n else 1; r = radius * math.sin(top * t * k); d = radius * math.cos(top * t * k)
            v = [r * math.cos(a), r * math.sin(a), d]
            for i, o in ((0, ox), (1, oz)): c, e = math.cos(o), math.sin(o); v[i], v[2] = v[i] * c + v[2] * e, v[2] * c - v[i] * e
            x, z, keep = lid(cx + v[0], EYE_Z + v[1], s); return x, z, (v[2] - base) * keep - (1 - keep) * .001
        rows = [[face(m, (t / 7, a), w, fn, 1) for a in ang] for t in range(8)]; m.grid(rows, color, True, flip=True)
    gx, gz = (.08, -.09) if side < 0 else (-.12, .06)      # cada ojo, un poco a su aire
    cap(BALL, EYE_R, "white", "Head", 0, 0); cap(BALL + .0013, .0195, "pupil", "Eye." + n, gx, gz, .8); cap(BALL + .0022, .0058, "white", "Eye." + n, gx - .15, gz + .17)


def brows(m):
    for side, n in ((1, "L"), (-1, "R")): brow(m, side, n)


def brow(m, side, n):
    def move(i, shape):
        t = i / 12; x = .034 + .064 * t; z = 1.139 + (.010 * math.sin(math.pi * t) if side < 0 else .008 * t)
        if shape == "Traigger_Brow" + n: z += .013
        elif shape == "Traigger_BrowInner": z += .012 * (1 - SMOOTH(0, 1, t))
        elif shape == "Traigger_BrowTilt" + n: z += .014 * (t - .5)
        return (side * x, FRONT - .003, z)
    m.tube([move(i, None) for i in range(13)], [.0052 * min(1, .45 + 2.4 * min(i, 12 - i) / 12) * (1 - .25 * i / 12) for i in range(13)], "Head", None, "brown", 12, (1, 1), move)


def cheeks(m):
    for side, n in ((1, "L"), (-1, "R")): cheek(m, side, n)


def cheek(m, side, n):                          # pompones aplastados
    def fn(q, s):
        t, a = q; k = 1; dz = e = 0
        if s == "Traigger_Puff": k, e = 1.35, .015
        elif s == "Traigger_CheekLift" + n: dz = .012
        elif s == "Traigger_Nose" + n: dz = .007
        r = math.sin(t * math.pi / 2); return side * .134 + r * k * .026 * math.cos(a), .994 + dz + r * k * .019 * math.sin(a), .0085 * k * math.cos(t * math.pi / 2) - .001 + e
    m.grid([[face(m, (j / 6, 2 * math.pi * i / 28), "Head", fn, 1) for i in range(28)] for j in range(7)], "blush", True, flip=True)


def bend(a, b, t): return {a: 1} if t <= 0 else {b: 1} if t >= 1 else {a: 1 - t, b: t}


def build():
    m = Mesh()
    for side, n in ((1, "L"), (-1, "R")):
        x = side * .078; m.now = "Legs"         # cajitas por zapatos y tubos de embalaje
        m.box((x, -.020, .040), (.118, .160, .080), "Foot." + n, r=.007); m.box((x, -.020, .0405), (.026, .1625, .0825), "Foot." + n, "tape", "tape", r=.007)
        pts, ws = [], []
        for i in range(23):
            z = .47 - i * .018; pts.append((x, 0, z))
            ws.append(bend("Upper Leg." + n, "Lower Leg." + n, (.290 - z) / .08) if z > .16 else bend("Lower Leg." + n, "Foot." + n, (.10 - z) / .04))
        m.tube(pts, .031, ws, "tube")
        m.now = "Head"                          # solapas laterales: las orejas
        lean = lambda p: (p[0], p[1] * math.cos(.5) - p[2] * math.sin(.5), p[1] * math.sin(.5) + p[2] * math.cos(.5))
        roll = lambda p, side=side: (p[0] * math.cos(.72) - side * p[2] * math.sin(.72), p[1], side * p[0] * math.sin(.72) + p[2] * math.cos(.72))
        turn = lambda p, roll=roll, lean=lean: roll(lean(p))
        for k, bone in ((0, "Ear1."), (1, "Ear2.")):
            d = .034 + k * .068; m.box((side * (.176 + d * math.cos(.72)), .004, 1.176 + d * math.sin(.72)), (.070, .19, .011), bone + n, "edge", "card", turn, r=.0022, ends="edge", top="card")
        m.now = "Arms"                          # tubos y manoplas de papel de burbujas
        pts, ws = [], []
        for i in range(24):
            a = .140 + i * .0128; pts.append((side * a, 0, .800)); ws.append(bend("Upper Arm." + n, "Lower Arm." + n, (a - .265) / .07) if a < .37 else bend("Lower Arm." + n, "Hand." + n, (a - .420) / .03))
        m.tube(pts, .027, ws, "tube")
        def ball(points, radii, weights, squash=(1, 1)): m.tube([(side * p[0], p[1], p[2]) for p in points], radii, weights, "bubble", None, 18, squash)
        ball([(.424, 0, .800), (.433, 0, .800), (.442, 0, .800)], [.031, .034, .031], "Hand." + n)      # puño
        prof = [(0, .55), (.10, .80), (.30, .98), (.55, 1), (.8, .92), (.94, .66), (1, .25)]
        ball([(.436 + .072 * t, 0, .800) for t, _ in prof], [.044 * r for _, r in prof], "Hand." + n, (1, .72))
        for name, y, l in (("Index", -.027, .050), ("Middle", 0, .057), ("Little", .027, .046)):
            t = [0, .15, .3, .42, .54, .66, .82, .95, 1]; r = [.8, 1, 1, .97, .97, 1, .9, .6, .25]
            ball([(.488 + l * a, y, .800) for a in t], [.0158 * k for k in r], [bend(name + " Proximal." + n, name + " Intermediate." + n, (a - .35) / .25) for a in t])
        t = [0, .25, .5, .75, .93, 1]; r = [.8, 1, 1, .92, .6, .25]
        ball([(.450 + .028 * a, -.026 - .044 * a, .798 - .012 * a) for a in t], [.0165 * k for k in r], [bend("Thumb Proximal." + n, "Thumb Intermediate." + n, (a - .35) / .3) for a in t])
    m.now = "Body"
    m.box((0, 0, .480), (.262, .165, .150), "Hips", r=.010); m.box((0, 0, .532), (.267, .170, .026), "Hips", "tape", "tape", r=.004)
    m.box((0, 0, .700), (.320, .200, .306), "Chest", "body", r=.010); m.box((0, 0, .832), (.050, .2045, .046), "Chest", "tape", "tape", r=.004)
    m.tube([(0, 0, .84 + i * .012) for i in range(6)], .040, [bend("Chest", "Neck", i / 2) if i < 3 else bend("Neck", "Head", (i - 3) / 2) for i in range(6)], "tube", caps=False)
    m.now = "Head"
    W, D, Z0, Z1 = HEAD["w"], HEAD["d"], HEAD["z0"], HEAD["z1"]
    m.box((0, 0, (Z0 + Z1) / 2), (W, D, Z1 - Z0), "Head", "head", r=ROUND, skip=("top",), hollow=True); front(m)
    # La caja está abierta por arriba: canto ondulado, paredes de dentro y fondo.
    k = ROUND * (1 - math.sqrt(.5)); outer = (W / 2 - k, D / 2 - k); inner = (W / 2 - .013, D / 2 - .013); z = Z1 - k
    ring = lambda q, z, shade=None: [m.v((x * q[0], y * q[1], z), "Head", None, None, shade) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    a, b = ring(outer, z), ring(inner, z)
    for i in range(4): q = (i + 1) % 4; m.f([a[i], a[q], b[q], b[i]], [m.at("edge", *c) for c in ((0, 0), (.6, 0), (.6, 1), (0, 1))])
    for i in range(4):
        q = (i + 1) % 4; c = [(-1, -1), (1, -1), (1, 1), (-1, 1)]; P = lambda j, h, s: m.v((c[j][0] * inner[0], c[j][1] * inner[1], h), "Head", None, None, s)
        m.f([P(i, z, .8), P(q, z, .8), P(q, z - .09, .25), P(i, z - .09, .25)], [m.at("inner", *t) for t in ((0, 1), (1, 1), (1, .5), (0, .5))])
    m.f(ring(inner, z - .09, .22), [m.at("inner", *t) for t in ((0, 0), (1, 0), (1, 1), (0, 1))])
    back = lambda p: (p[0], p[1] * math.cos(-.30) - p[2] * math.sin(-.30), p[1] * math.sin(-.30) + p[2] * math.cos(-.30))
    m.box((0, .146, 1.214), (.318, .011, .088), "Head", "inner", "card", back, r=.0022, top="edge")
    # Flequillo de cinta de embalar y su mechón rebelde.
    m.box((-.035, FRONT + .010, 1.1665), (.080, .025, .032), "Head", "tape", "tape", r=.004)
    c = [(-.030 + .105 * SMOOTH(0, 1, t), -.112 - .022 * math.sin(3 * t), 1.172 + .108 * math.sin(math.pi * min(1, t * .80))) for t in (i / 20 for i in range(21))]
    m.tube(c, .014, [bend("HairBase021.L", "HairBase022.L", (i - 6) / 7) for i in range(21)], "tape", None, 14, (1, .42))
    first = len(m.faces); eyes(m); m.eyes = range(first, len(m.faces)); brows(m); cheeks(m); mouth(m)
    # Cola: cordel rojo con la etiqueta del precio.
    m.now = "Body"; tail = TAIL; pts, ws = [], []
    for i in range(6):
        for k in range(4):
            t = k / 4; pts.append(tuple(tail[i][j] * (1 - t) + tail[i + 1][j] * t for j in range(3)))
            ws.append(bend(f"Tail{i}", f"Tail{i+1}", .5 + t) if t < .5 and i else bend(f"Tail{i+1}", f"Tail{i+2}", t - .5) if i < 5 else {"Tail6": 1})
    pts.append(tail[6]); ws.append({"Tail6": 1}); m.tube(pts, .0048, ws, None, "red", 10)
    x, y, z = tail[6]; m.box((x + .062, y, z - .012), (.150, .010, .099), "Tail6", "tag", "tag", r=.003)
    return m


TAIL = [(0, .080, .500), (.050, .115, .470), (.105, .135, .440), (.165, .140, .420), (.225, .135, .415), (.285, .125, .425), (.335, .115, .445)]


def bones():
    B = [("Hips", None, (0, 0, .455)), ("Spine", "Hips", (0, 0, .545)), ("Chest", "Spine", (0, 0, .640)), ("Neck", "Chest", (0, 0, .850)), ("Head", "Neck", (0, 0, .895)),
         ("HairBase021.L", "Head", (-.030, -.112, 1.176)), ("HairBase022.L", "HairBase021.L", (.005, -.130, 1.250))]
    for i in range(6): B.append((f"Tail{i+1}", f"Tail{i}" if i else "Hips", TAIL[i]))
    for s, n in ((1, ".L"), (-1, ".R")):
        def add(name, parent, *p): B.append((name + n, parent if parent in ("Head", "Chest", "Hips") else parent + n, (s * p[0], p[1], p[2])))
        add("Ear1", "Head", .178, .01, 1.180); add("Ear2", "Ear1", .227, .01, 1.224); add("Eye", "Head", EYE_X, FRONT + BALL - DOME, EYE_Z)
        add("Shoulder", "Chest", .060, 0, .800); add("Upper Arm", "Shoulder", .165, 0, .800); add("Lower Arm", "Upper Arm", .300, 0, .800); add("Hand", "Lower Arm", .432, 0, .800)
        for f, y in (("Index", -.026), ("Middle", 0), ("Little", .026)): add(f + " Proximal", "Hand", .490, y, .800); add(f + " Intermediate", f + " Proximal", .515, y, .800)
        add("Thumb Proximal", "Hand", .450, -.026, .798); add("Thumb Intermediate", "Thumb Proximal", .464, -.048, .792)
        add("Upper Leg", "Hips", .078, 0, .440); add("Lower Leg", "Upper Leg", .078, 0, .250); add("Foot", "Lower Leg", .078, 0, .080)
    return B


SHAPES = (["Blink_L", "Blink_R", "HappyBlink_L", "HappyBlink_R"] + [e + "Eye_" + s for e in ("Happy", "Angry", "Fear", "Sad") for s in "LR"] + list(MOUTH) +
          ["Traigger_" + n for n in ("BrowL", "BrowR", "BrowInner", "BrowTiltL", "BrowTiltR", "Puff", "CheekLiftL", "CheekLiftR")] +
          ["TraiggerTongueOut", "TraiggerTongueTip", "TraiggerTongueLeft", "TraiggerTongueRight"])


def occlusion(m):
    """Sombra de contacto por vértice: cuánto cielo tapan las piezas que siempre están cerca (los brazos no cuentan, ni los ojos: al
    guiñar quedaría la mancha)."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons(m.co, [f for i, (f, p) in enumerate(zip(m.faces, m.part)) if p != "Arms" and i not in m.eyes]); normal = [Vector(m.normal.get(i, (0, 0, 0))) for i in range(len(m.co))]
    for f in m.faces:
        a, b, c = (Vector(m.co[f[i]]) for i in (0, 1, 2)); n = (b - a).cross(c - a)
        for v in f:
            if v not in m.normal: normal[v] += n
    rays = [Vector((math.cos(i * 2.39996) * math.sqrt(1 - z * z), math.sin(i * 2.39996) * math.sqrt(1 - z * z), z)) for i in range(64) for z in [1 - (2 * i + 1) / 64]]
    out = []; arms = {v for f, p in zip(m.faces, m.part) if p == "Arms" for v in f}
    for i, p in enumerate(m.co):
        if i in m.shade or i in arms or normal[i].length < 1e-12: out.append(m.shade.get(i, 1)); continue
        n = normal[i].normalized(); hit = tot = 0
        for r in rays:
            k = r.dot(n)
            if k < .15: continue
            tot += k; h = tree.ray_cast(Vector(p) + n * .0015, r, .16)
            if h[0]: hit += k * (1 - h[3] / .16)
        out.append(max(.25, 1 - 1.15 * hit / tot))
    return out


def blender():
    import bpy
    from mathutils import Vector
    bpy.ops.wm.read_factory_settings(use_empty=True); link = bpy.context.scene.collection.objects.link
    arm = bpy.data.armatures.new("Esqueleto"); rig = bpy.data.objects.new("Don Carton Rig", arm); link(rig)
    bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode="EDIT"); B = bones(); at = {n: Vector(p) for n, _, p in B}
    for n, parent, p in B:
        b = arm.edit_bones.new(n); b.head = p; kids = [at[k] for k, q, _ in B if q == n and k.split(".")[0].split("0")[0] not in ("Ear1", "Eye", "Shoulder", "Upper Leg", "HairBase")]
        d = (kids[0] - b.head) if kids else ((b.head - at[parent]) if parent else Vector((0, 0, .05))); b.tail = b.head + d.normalized() * max(.02, min(.12, d.length))
        if parent: b.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    m = build(); shade = occlusion(m); total = 0
    mat = bpy.data.materials.new("Carton")
    for part in PARTS:                          # una malla por zona; solo la cabeza lleva formas
        polys = [i for i, p in enumerate(m.part) if p == part]; used = sorted({v for i in polys for v in m.faces[i]}); new = {v: k for k, v in enumerate(used)}; total += len(used)
        mesh = bpy.data.meshes.new(part); mesh.from_pydata([m.co[v] for v in used], [], [[new[v] for v in m.faces[i]] for i in polys])
        body = bpy.data.objects.new("DonCarton " + part, mesh); link(body); mesh.uv_layers.new(name="UV"); mesh.color_attributes.new("Sombra", "BYTE_COLOR", "CORNER")
        # Crear una capa puede mover las demás en memoria: se rellenan de una vez cuando ya están todas.
        mesh.polygons.foreach_set("use_smooth", [True] * len(polys))
        mesh.uv_layers[0].data.foreach_set("uv", [x for i in polys for c in m.uv[i] for x in c])
        mesh.color_attributes[0].data.foreach_set("color", [x for i in polys for v in m.faces[i] for x in (shade[v],) * 3 + (1,)])
        mesh.normals_split_custom_set_from_vertices([m.normal.get(v) or tuple(mesh.vertices[k].normal) for k, v in enumerate(used)])
        names = {n for v in used for n in m.w[v]}
        for n, _, _ in B:
            if n in names: body.vertex_groups.new(name=n)
        for k, v in enumerate(used):
            for n, x in m.w[v].items(): body.vertex_groups[n].add([k], x, "REPLACE")
        if part == "Head":
            body.shape_key_add(name="Basis")
            for name in SHAPES:
                key = body.shape_key_add(name=name, from_mix=False); most = 0
                for v, move in m.move.items(): p = Vector(move(name)); most = max(most, (p - Vector(m.co[v])).length); key.data[new[v]].co = p
                assert most > 1e-4, name + " no mueve nada"
        mesh.materials.append(mat); body.parent = rig; body.modifiers.new("Esqueleto", "ARMATURE").object = rig
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=str(OUT / "DonCarton3D.fbx"), use_selection=True, apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False,
                             mesh_smooth_type="FACE", object_types={"ARMATURE", "MESH"}, primary_bone_axis="Y", secondary_bone_axis="X", colors_type="LINEAR")
    print("DON_CARTON_3D", total, "vértices,", len(B), "huesos,", len(SHAPES), "formas")


if __name__ == "__main__":
    try: import bpy
    except ImportError: bpy = None
    if bpy: blender()
    else:
        texture(); app = os.environ.get("BLENDER") or shutil.which("blender") or "/Applications/Blender.app/Contents/MacOS/Blender"
        sys.exit(subprocess.run([app, "-b", "--factory-startup", "--python-exit-code", "1", "--python", __file__]).returncode)
