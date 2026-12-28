#!/usr/bin/env python3
# Iconos de Traigger Camera y Traigger Control: el de Treehouse con un distintivo. Uso: python3 Badges.py (necesita Pillow).
import os, shutil, subprocess, tempfile
from PIL import Image, ImageDraw, ImageFilter
here = os.path.dirname(os.path.abspath(__file__))
K = 2; N = 1024 * K                                   # se dibuja al doble y se reduce
WHITE = (255, 255, 255, 255); NAVY = (18, 26, 62, 255); CYAN = (0, 208, 240, 255); PINK = (255, 143, 155, 255)
CX, CY, R = 762, 762, 138                             # dentro del cuadro redondeado: si asoma, macOS le pone un marco gris
Z = .66                                               # tamaño del símbolo respecto al distintivo original
def box(x0, y0, x1, y1): return [v * K for v in (x0, y0, x1, y1)]
def sym(x0, y0, x1, y1): return [(c + v * Z) * K for c, v in zip((CX, CY, CX, CY), (x0, y0, x1, y1))]
def camera(d):
    d.rounded_rectangle(sym(-128, -78, 56, 78), 34*K*Z, fill=WHITE)
    d.polygon(sym(70, -22, 132, -66) + sym(132, 66, 70, 22), fill=WHITE)
    d.ellipse(sym(-82, -46, 10, 46), fill=NAVY); d.ellipse(sym(-64, -28, -8, 28), fill=CYAN)
    d.ellipse(sym(-54, -20, -34, 0), fill=WHITE)
def sliders(d):
    for y, knob, color in ((-72, 52, CYAN), (0, -50, PINK), (72, 22, CYAN)):
        d.rounded_rectangle(sym(-120, y-13, 120, y+13), 13*K*Z, fill=WHITE)
        d.ellipse(sym(knob-38, y-38, knob+38, y+38), fill=NAVY); d.ellipse(sym(knob-29, y-29, knob+29, y+29), fill=color)
def make(name, symbol, base):
    icon = base.resize((N, N), Image.LANCZOS)
    shadow = Image.new('RGBA', (N, N)); ImageDraw.Draw(shadow).ellipse(box(CX-R, CY-R+12, CX+R, CY+R+12), fill=(8, 12, 40, 130))
    shadow = shadow.filter(ImageFilter.GaussianBlur(14*K))
    # La sombra no sale del cuadro redondeado del icono.
    clip = Image.new('RGBA', (N, N)); clip.paste(shadow, (0, 0), icon.getchannel('A')); icon = Image.alpha_composite(icon, clip)
    d = ImageDraw.Draw(icon)
    d.ellipse(box(CX-R, CY-R, CX+R, CY+R), fill=WHITE); d.ellipse(box(CX-R+13, CY-R+13, CX+R-13, CY+R-13), fill=NAVY)
    symbol(d); icon = icon.resize((1024, 1024), Image.LANCZOS)
    folder = tempfile.mkdtemp(); iconset = os.path.join(folder, name + '.iconset'); os.mkdir(iconset)
    for size in (16, 32, 128, 256, 512):
        for scale in (1, 2):
            icon.resize((size*scale,)*2, Image.LANCZOS).save(f"{iconset}/icon_{size}x{size}{'@2x' if scale == 2 else ''}.png")
    subprocess.run(['iconutil', '-c', 'icns', iconset, '-o', os.path.join(here, name + '.icns')], check=True)
    shutil.rmtree(folder); return icon
if __name__ == '__main__':
    with tempfile.TemporaryDirectory() as t:
        subprocess.run(['sips', '-s', 'format', 'png', os.path.join(here, 'Treehouse.icns'), '--out', t + '/b.png'], check=True, stdout=subprocess.DEVNULL)
        base = Image.open(t + '/b.png').convert('RGBA'); base.load()
    icons = [make('TraiggerCamera', camera, base), make('TraiggerControl', sliders, base)]
    if os.environ.get('PREVIEW'):
        sheet = Image.new('RGBA', (1100, 520), (236, 236, 240, 255))
        for i, icon in enumerate(icons):
            big = icon.resize((480, 480), Image.LANCZOS); sheet.paste(big, (i*500, 20), big)
            for j, s in enumerate((64, 32, 16)): small = icon.resize((s, s), Image.LANCZOS); sheet.paste(small, (1010, 40 + i*240 + j*75), small)
        sheet.save(os.environ['PREVIEW'])
