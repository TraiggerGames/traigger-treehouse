"""Dibuja a «Don Cartón», el personaje genérico libre (CC0), y crea su paquete.

    python3 Tools/don_carton.py        (necesita Pillow)

Escribe Examples/DonCarton, Examples/DonCarton.traigger y la copia que va dentro de la app
(Assets/Traigger/Resources/Characters/DonCarton.bytes). Todas las medidas están en unidades del
personaje: suelo en y=0, centro en x=0, y hacia arriba (docs/PAQUETES_DE_PERSONAJE.md).
"""
import json, math, random, shutil, zipfile
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Examples/DonCarton"
PPU, SS = 256, 3                       # píxeles por unidad y sobremuestreo
INK = (74, 48, 28, 255)
CARD, CARD_D, CARD_L = (206, 158, 104, 255), (176, 128, 78, 255), (226, 184, 132, 255)
TAPE, TAPE_L = (233, 205, 140, 255), (247, 228, 176, 255)
MARK = (52, 40, 36, 255)
FONT = "/System/Library/Fonts/Supplemental/Arial Rounded Bold.ttf"


class Piece:
    def __init__(s, x, y, w, h):
        s.rect = [x, y, w, h]; s.k = PPU * SS
        s.im = Image.new("RGBA", (round(w * s.k), round(h * s.k)), (0, 0, 0, 0)); s.d = ImageDraw.Draw(s.im)

    def p(s, pts):
        x, y, w, h = s.rect
        return [((a - x) * s.k, (y + h - b) * s.k) for a, b in pts]

    def poly(s, pts, fill, line=.022):
        q = s.p(pts); s.d.polygon(q, fill=fill)
        if line: s.stroke(pts + [pts[0]], line)

    def stroke(s, pts, w, color=INK):
        q = s.p(pts); r = w * s.k / 2
        s.d.line(q, fill=color, width=max(1, round(2 * r)), joint="curve")
        for a, b in q: s.d.ellipse((a - r, b - r, a + r, b + r), fill=color)

    def dot(s, x, y, rx, ry, fill, line=0):
        (a, b), = s.p([(x, y)]); rx *= s.k; ry *= s.k; l = line * s.k
        if l: s.d.ellipse((a - rx, b - ry, a + rx, b + ry), fill=INK)
        s.d.ellipse((a - rx + l, b - ry + l, a + rx - l, b + ry - l), fill=fill)

    def text(s, x, y, t, size, color=MARK, angle=0):
        f = ImageFont.truetype(FONT, round(size * s.k)); b = f.getbbox(t)
        im = Image.new("RGBA", (b[2] + 20, b[3] + 20), (0, 0, 0, 0)); ImageDraw.Draw(im).text((10, 10), t, font=f, fill=color)
        im = im.rotate(angle, expand=True, resample=Image.BICUBIC); (a, c), = s.p([(x, y)])
        s.im.alpha_composite(im, (round(a - im.width / 2), round(c - im.height / 2)))

    def fibres(s, seed):                # vetas del cartón, solo donde ya hay cartón
        rnd = random.Random(seed); v = Image.new("RGBA", s.im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(v)
        for _ in range(int(s.im.width * s.im.height / 26000)):
            x, y, n = rnd.randrange(s.im.width), rnd.randrange(s.im.height), rnd.randrange(12, 60)
            d.line((x, y, x + n, y + rnd.randrange(-3, 4)), fill=rnd.choice([(120, 80, 40, 60), (255, 230, 190, 70)]), width=SS)
        a = Image.new("RGBA", s.im.size, (0, 0, 0, 0)); a.paste(v, mask=s.im.getchannel("A")); s.im.alpha_composite(a); s.d = ImageDraw.Draw(s.im)

    def tube(s, pts, w, fill, line=.022):
        s.stroke(pts, w + 2 * line); s.stroke(pts, w, fill)

    def save(s, name):
        im = s.im.resize((round(s.rect[2] * PPU), round(s.rect[3] * PPU)), Image.LANCZOS); im.save(OUT / (name + ".png"), optimize=True)


def box(p, x0, y0, x1, y1, side=.13):   # frente de una caja con un canto en sombra
    p.poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], CARD)
    p.poly([(x1 - side, y0), (x1, y0), (x1, y1), (x1 - side, y1)], CARD_D, 0)
    p.poly([(x0, y1 - .035), (x1, y1 - .035), (x1, y1), (x0, y1)], CARD_L, 0)
    p.stroke([(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)], .024)


def bezier(a, b, c, d, n=24):
    return [tuple((1-t)**3*a[i] + 3*(1-t)**2*t*b[i] + 3*(1-t)*t*t*c[i] + t**3*d[i] for i in (0, 1)) for t in (k / n for k in range(n + 1))]


def zigzag(x0, x1, y, h, n):
    return [(x0 + (x1 - x0) * i / n, y + (h if i % 2 else 0)) for i in range(n + 1)]


def draw():
    L = []
    def add(name, p, bones, order, face="None", **extra):
        p.save(name); L.append(dict(name=name, texture=name + ".png", uv=[0, 0, 1, 1], rect=[round(v, 4) for v in p.rect], columns=18, rows=22,
                                    bones=bones, falloff=2.0, order=order, face=face, tint="#FFFFFF", **extra))
    # Cola: la etiqueta del precio, colgando de un cordel.
    p = Piece(.16, 1.15, 1.4, 1.0)
    p.stroke(bezier((.24, 1.68), (.55, 1.25), (.75, 1.35), (.98, 1.62)), .03, (196, 60, 60, 255))
    p.poly([(.92, 1.62), (1.05, 1.80), (1.50, 1.80), (1.50, 1.42), (1.05, 1.42)], (250, 244, 226, 255))
    p.dot(1.04, 1.61, .035, .035, INK); p.text(1.29, 1.61, "0 €", .22, (196, 60, 60, 255)); add("Tail", p, [22, 23, 24], 0)
    # Solapa trasera de la caja.
    p = Piece(-.62, 3.9, 1.24, .62); p.poly([(-.54, 4.0), (.54, 4.0), (.47, 4.46), (-.47, 4.46)], CARD_D); p.fibres(1); add("BackHair", p, [4], -100)
    # Orejas: las solapas laterales abiertas.
    for name, sx, bone in (("EarLeft", -1, 5), ("EarRight", 1, 6)):
        p = Piece(-1.02 if sx < 0 else .30, 3.9, .72, .66)
        p.poly([(sx*.40, 4.0), (sx*.60, 4.14), (sx*.95, 4.40), (sx*.74, 4.50), (sx*.40, 4.22)], CARD_L)
        p.stroke([(sx*.52, 4.2), (sx*.80, 4.42)], .014, CARD_D); p.fibres(2); add(name, p, [bone], 2)
    # Piernas: tubos de embalaje con cajitas por zapatos.
    for name, sx, b in (("LegLeft", -1, [16, 17]), ("LegRight", 1, [19, 20])):
        p = Piece(-.66 if sx < 0 else .06, .0, .60, 1.45)
        p.tube([(sx*.27, 1.32), (sx*.30, .28)], .20, CARD_L)
        for y in (.45, .62, .79, .96): p.stroke([(sx*.30 - .09, y), (sx*.30 + .09, y - .05)], .014, CARD_D)
        box(p, sx*.36 - .22, .05, sx*.36 + .22, .33, .08); p.poly([(sx*.36 - .04, .05), (sx*.36 + .04, .05), (sx*.36 + .04, .33), (sx*.36 - .04, .33)], TAPE, .012)
        p.fibres(3); add(name, p, b, 3)
    # Pantalón: caja pequeña con cinturón de cinta.
    p = Piece(-.56, 1.1, 1.12, .95); box(p, -.47, 1.2, .47, 1.95); p.poly([(-.47, 1.74), (.47, 1.74), (.47, 1.88), (-.47, 1.88)], TAPE, .014)
    p.stroke([(0, 1.2), (0, 1.5)], .022); p.fibres(4); add("Shorts", p, [0], 4)
    # Brazos: tubo de cartón y manopla de papel de burbujas.
    for name, pts, b in (("ArmLeft", [(-.50, 2.86), (-.80, 2.36), (-.98, 2.10)], [9, 10, 11]), ("ArmRight", [(.50, 2.86), (.77, 2.36), (.90, 2.06)], [13, 14, 15])):
        xs = [q[0] for q in pts]; ys = [q[1] for q in pts]; p = Piece(min(xs) - .26, min(ys) - .26, max(xs) - min(xs) + .52, max(ys) - min(ys) + .42)
        p.tube(pts, .19, CARD_L); hx, hy = pts[-1]; s = 1 if hx < 0 else -1
        p.dot(hx + s * .13, hy + .07, .07, .07, (190, 224, 238, 255), .02); p.dot(hx, hy, .17, .17, (190, 224, 238, 255), .022)
        for dx, dy in ((-.07, .05), (.04, .08), (.08, -.02), (-.02, -.03), (-.09, -.06), (.03, -.11)): p.dot(hx + dx, hy + dy, .03, .03, (226, 243, 250, 255))
        p.fibres(5); add(name, p, b, 5)
    # Cuerpo: la caja, con código de barras y todo.
    p = Piece(-.70, 1.82, 1.40, 1.46)
    p.tube([(0, 3.02), (0, 3.22)], .26, CARD_D); box(p, -.60, 1.9, .60, 3.05)
    p.poly([(-.09, 2.80), (.09, 2.80), (.09, 3.05), (-.09, 3.05)], TAPE, .014)
    p.poly([(-.42, 2.02), (.36, 2.02), (.36, 2.42), (-.42, 2.42)], (250, 246, 236, 255), .016)
    rnd = random.Random(8); x = -.37
    while x < .29: w = rnd.choice((.010, .016, .026)); p.poly([(x, 2.13), (x + w, 2.13), (x + w, 2.38), (x, 2.38)], MARK, 0); x += w + rnd.choice((.012, .020))
    p.text(-.03, 2.075, "0 000000 000000", .07); p.text(-.05, 2.66, "VTUBER", .19); p.text(-.05, 2.51, "GENÉRICO - 1 UD.", .088); p.fibres(6); add("Shirt", p, [2], 6)
    # Cabeza: otra caja, con el sello de «este lado hacia arriba».
    p = Piece(-.68, 3.17, 1.36, 1.09); box(p, -.60, 3.22, .60, 4.18, .10)
    for ax in (.32, .42): p.poly([(ax - .016, 3.98), (ax + .016, 3.98), (ax + .016, 4.06), (ax + .04, 4.06), (ax, 4.13), (ax - .04, 4.06), (ax - .016, 4.06)], (190, 66, 52, 230), 0)
    p.fibres(7); add("HeadBase", p, [4], 7)
    # Mofletes: dos pegatinas.
    for name, sx in (("CheekLeft", -1), ("CheekRight", 1)):
        p = Piece(sx*.44 - .12, 3.30, .24, .20); p.dot(sx*.44, 3.40, .095, .07, (240, 138, 128, 255)); p.stroke([(sx*.44 - .04, 3.43), (sx*.44 - .01, 3.45)], .014, (255, 205, 198, 255)); add(name, p, [4], 9)
    # Ojos saltones de manualidades, cada uno mirando un poco a su aire.
    for name, sx, bone, face, dx, dy in (("EyeLeft", -1, 25, "BlinkLeft", .02, -.02), ("EyeRight", 1, 26, "BlinkRight", -.03, .015)):
        p = Piece(sx*.245 - .16, 3.48, .32, .32); p.dot(sx*.245, 3.64, .145, .145, (255, 255, 255, 255), .02)
        p.dot(sx*.245 + dx, 3.64 + dy, .075, .075, (28, 26, 30, 255)); p.dot(sx*.245 + dx - .025, 3.67 + dy, .022, .022, (255, 255, 255, 255)); add(name, p, [bone], 8, face,
            iris=[round(.5 + dx / .32, 4), round(.5 + dy / .32, 4), .25, .25], pupil=[round(.5 + dx / .32, 4), round(.5 + dy / .32, 4), .05, .05])
    p = Piece(-.45, 3.82, .90, .16); p.stroke(bezier((-.36, 3.86), (-.30, 3.91), (-.20, 3.92), (-.13, 3.88)), .036, MARK); p.stroke([(.13, 3.87), (.34, 3.90)], .036, MARK); add("Eyebrows", p, [4], 9)
    # Boca abierta, recortada con cúter.
    p = Piece(-.15, 3.27, .30, .14); m = bezier((-.12, 3.385), (-.10, 3.27), (.10, 3.27), (.12, 3.385)); p.poly(m, (112, 40, 44, 255), .016); p.dot(0, 3.312, .05, .020, (236, 120, 120, 255)); add("Mouth", p, [4], 9, "Mouth")
    # Flequillo: cinta de embalar mal cortada y un trozo rebelde.
    p = Piece(-.45, 3.92, .90, .72)
    p.poly([(-.25, 4.20), (.05, 4.20)] + zigzag(.05, -.25, 3.98, .035, 8), TAPE); p.poly([(-.21, 4.18), (-.15, 4.18), (-.15, 4.03), (-.21, 4.03)], TAPE_L, 0)
    c = bezier((-.10, 4.16), (-.12, 4.42), (.12, 4.60), (.22, 4.40)); p.tube(c, .085, TAPE); p.stroke(c[3:-3], .02, TAPE_L); add("FrontHair", p, [4, 7], 10)
    return L


def tongue():                           # lengua para cualquier personaje (mismo encuadre que lee FacialExpressionRig)
    n = 1254 * 2; im = Image.new("RGBA", (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    for inset, color in ((0, INK), (26, (240, 128, 134, 255))):
        d.rounded_rectangle((640 + inset, 690 + inset, 1868 - inset, 1816 - inset), radius=540 - inset, fill=color); d.rectangle((640 + inset, 690 + inset, 1868 - inset, 1240), fill=color)
    d.line((1254, 760, 1254, 1440), fill=(206, 92, 104, 255), width=26); d.ellipse((960, 1560, 1300, 1700), fill=(252, 176, 178, 255))
    im.resize((627, 627), Image.LANCZOS).save(ROOT / "Assets/Traigger/Resources/GenericTongue.png", optimize=True)


def main():
    shutil.rmtree(OUT, ignore_errors=True); OUT.mkdir(parents=True)
    tongue(); layers = draw(); bones = json.loads((ROOT / "Examples/Plantilla/character.json").read_text())["bones"]
    info = dict(format=1, name="Don Cartón", author="Traigger Treehouse", version="1.0", license="CC0 1.0 (dominio público)",
                description="El VTuber genérico oficial. No incluye pilas, talento ni devoluciones.", website="",
                cameraSize=2.6, cameraHeight=2.3, cameraX=0.1, bones=bones, layers=layers)
    (OUT / "character.json").write_text(json.dumps(info, ensure_ascii=False, indent=2) + "\n")
    # Miniatura: las piezas en su sitio.
    W = 5.0; im = Image.new("RGBA", (round(W * PPU),) * 2, (0, 0, 0, 0))
    for l in sorted(layers, key=lambda l: l["order"]):
        t = Image.open(OUT / l["texture"]); x, y, w, h = l["rect"]; im.alpha_composite(t, (round((x + W/2 - .1) * PPU), round((W - .15 - y - h) * PPU)))
    im.resize((512, 512), Image.LANCZOS).save(OUT / "preview.png", optimize=True)
    pack = ROOT / "Examples/DonCarton.traigger"
    with zipfile.ZipFile(pack, "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted(OUT.iterdir()): z.writestr(zipfile.ZipInfo(f.name, (2026, 1, 1, 0, 0, 0)), f.read_bytes(), zipfile.ZIP_DEFLATED)
    app = ROOT / "Assets/Traigger/Resources/Characters"; app.mkdir(parents=True, exist_ok=True); shutil.copyfile(pack, app / "DonCarton.bytes")
    print("Don Cartón listo:", len(layers), "piezas,", pack.stat().st_size // 1024, "KB")


if __name__ == "__main__": main()
