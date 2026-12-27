"""Desenha em código a arte da tela de luta da LoveStory: ícones, emblemas dos tipos, impactos e números.

Tudo é pixel art no tamanho real (o jogo amplia). Quem usa é Content/GUI/TurnBased/BattlePaint.cs.
Rodar da raiz do repo: python3 tools/battle/draw_battle.py
Grava em Pokerraria/Assets/GUI/TurnBased/.
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw

OUT = "Pokerraria/Assets/GUI/TurnBased/"
K = 8  # os desenhos nascem 8 vezes maiores e são reduzidos por maioria, para o contorno sair limpo


def mask(size, draw):
    """Uma forma em 1 bit, size x size, a partir de um desenho feito em coordenadas de 0 a size."""
    im = Image.new("L", (size * K, size * K), 0)
    draw(Pen(im))
    a = np.array(im, np.float32).reshape(size, K, size, K).mean((1, 3))
    return a > 127


class Pen:
    def __init__(self, im):
        self.d = ImageDraw.Draw(im)

    def poly(self, pts, fill=255):
        self.d.polygon([(x * K, y * K) for x, y in pts], fill=fill)

    def disc(self, x, y, rx, ry=None, fill=255):
        ry = rx if ry is None else ry
        self.d.ellipse([(x - rx) * K, (y - ry) * K, (x + rx) * K, (y + ry) * K], fill=fill)

    def rect(self, x0, y0, x1, y1, fill=255):
        self.d.rectangle([x0 * K, y0 * K, x1 * K - 1, y1 * K - 1], fill=fill)

    def line(self, pts, w, fill=255):
        self.d.line([(x * K, y * K) for x, y in pts], fill=fill, width=int(w * K), joint="curve")
        for x, y in (pts[0], pts[-1]):
            self.disc(x, y, w / 2, fill=fill)

    def arc(self, x, y, r, a0, a1, w, fill=255):
        pts = [(x + r * math.cos(math.radians(a)), y + r * math.sin(math.radians(a))) for a in np.linspace(a0, a1, 24)]
        self.line(pts, w, fill)


def grow(m, corners=False):
    o = m.copy()
    o[1:] |= m[:-1]; o[:-1] |= m[1:]; o[:, 1:] |= m[:, :-1]; o[:, :-1] |= m[:, 1:]
    return grow(o) if corners else o


def shaded(parts, outline=(22, 16, 40)):
    """Pinta as partes (máscara, cor) com luz de cima à esquerda, sombra embaixo e um contorno escuro."""
    h, w = parts[0][0].shape
    a = np.zeros((h, w, 4), np.uint8)
    whole = np.zeros((h, w), bool)
    for m, _ in parts:
        whole |= m
    edge = grow(whole) & ~whole
    a[edge] = (*outline, 235)
    for m, c in parts:
        c = np.array(c, float)
        up = np.zeros_like(m); up[1:] = m[:-1]
        down = np.zeros_like(m); down[:-1] = m[1:]
        a[m] = (*c.astype(int), 255)
        a[m & ~up] = (*np.clip(c * 0.45 + 255 * 0.55, 0, 255).astype(int), 255)
        a[m & ~down] = (*(c * 0.68).astype(int), 255)
    return a


# ------------------------------------------------------------------ comandos (20 x 20)
def commands():
    cream, gold, brown = (255, 244, 214), (255, 205, 80), (150, 92, 44)

    def claws(p):
        for dx in (-5.2, 0, 5.2):
            p.poly([(13.4 + dx, 2.4), (11.6 + dx, 8.6), (7.2 + dx, 17.6), (8.2 + dx, 11), (11 + dx, 4.4)])

    def pack(p):
        p.poly([(4.4, 9), (6, 5.6), (14, 5.6), (15.6, 9), (15.6, 17.4), (4.4, 17.4)])

    def flap(p):
        p.poly([(4.4, 9.4), (6, 5.6), (14, 5.6), (15.6, 9.4), (13.6, 11.4), (6.4, 11.4)])

    def pocket(p):
        p.rect(7, 13, 13, 16.4)

    def handle(p):
        p.arc(10, 5.4, 2.6, 180, 360, 1.4)

    def buckle(p):
        p.rect(9, 10.4, 11, 12.6)

    def paw(p):
        p.poly([(10, 9.6), (13.4, 12), (14.6, 15.2), (12.6, 17.2), (10, 16.2), (7.4, 17.2), (5.4, 15.2), (6.6, 12)])
        for x, y in ((4.2, 9.4), (7.6, 5.6), (12.4, 5.6), (15.8, 9.4)):
            p.disc(x, y, 1.8, 2.3)

    def boot(p):
        p.poly([(7.6, 3), (12.6, 3), (12.2, 10), (17.4, 12.4), (18, 15.4), (7.2, 15.4)])

    def sole(p):
        p.rect(7, 15.4, 18, 17.2)

    def wind(p):
        for y, x0, x1 in ((5, 2.4, 5.6), (9, 1, 5.4), (13, 2.2, 5.2)):
            p.rect(x0, y, x1, y + 1.2)

    def book(p):
        p.poly([(10, 5.4), (3, 4.2), (3, 15.2), (10, 16.6), (17, 15.2), (17, 4.2)])

    def pages(p):
        p.poly([(9.4, 6.2), (4.4, 5.4), (4.4, 13.8), (9.4, 15)])
        p.poly([(10.6, 6.2), (15.6, 5.4), (15.6, 13.8), (10.6, 15)])

    def back(p):
        p.poly([(2.6, 9), (8.4, 3.6), (8.4, 14.4)])
        p.arc(9.6, 11.6, 4.8, -90, 95, 2.6)

    def skip(p):
        for x in (3.4, 10):
            p.poly([(x, 4.4), (x + 6.6, 10), (x, 15.6)])

    s = 20
    return [
        shaded([(mask(s, claws), cream)]),
        shaded([(mask(s, handle), brown), (mask(s, pack), gold), (mask(s, flap), cream), (mask(s, pocket), (232, 164, 60)), (mask(s, buckle), brown)]),
        shaded([(mask(s, paw), cream)]),
        shaded([(mask(s, boot), cream), (mask(s, sole), gold), (mask(s, wind), (190, 206, 255))]),
        shaded([(mask(s, book), brown), (mask(s, pages), cream)]),
        shaded([(mask(s, back), cream)]),
        shaded([(mask(s, skip), gold)]),
    ]


# ------------------------------------------------------------------ emblemas dos tipos (14 x 14, brancos)
# Na ordem de ID/PokemonType.cs, sem o None
TYPES = ["Normal", "Fighting", "Flying", "Poison", "Ground", "Rock", "Bug", "Ghost", "Steel", "Fire", "Water", "Grass",
         "Electric", "Psychic", "Ice", "Dragon", "Dark", "Fairy"]


def emblem(name):
    s = 14

    def d(p):
        if name == "Normal":
            p.disc(7, 7, 5.4); p.disc(7, 7, 2.5, fill=0)
        elif name == "Fire":
            p.poly([(7.6, 0.8), (10, 4.4), (12, 7.4), (11.4, 11), (8.6, 13.2), (5.2, 13.2), (2.6, 11), (2.2, 7.6), (4, 5), (5, 7), (6.6, 4.4)])
            p.poly([(7.2, 7.4), (9, 10), (8.2, 12.2), (5.8, 12.2), (5, 10.2)], fill=0)
        elif name == "Fighting":
            for x in (3.4, 5.9, 8.4, 10.9):
                p.disc(x, 4.4, 1.5, 1.9)
            p.poly([(1.8, 5.8), (12.4, 5.8), (12.4, 9.4), (10, 13), (4, 13), (1.8, 9.6)])
            p.rect(1.6, 7.4, 7.6, 8.2, fill=0)
        elif name == "Water":
            p.poly([(7, 0.8), (10.8, 6.4), (11.4, 9.4), (9.6, 12.4), (7, 13.2), (4.4, 12.4), (2.6, 9.4), (3.2, 6.4)])
            p.arc(7, 9, 2.6, 90, 170, 1.1, fill=0)
        elif name == "Flying":
            p.poly([(1, 9.4), (4, 4.6), (12.8, 1.6), (11.4, 5), (9.6, 6), (10, 7.6), (7.6, 8.4), (7.6, 10), (4.6, 10.6), (3.6, 12.6)])
        elif name == "Grass":
            p.poly([(12.6, 1.4), (12.4, 7), (9.4, 11.2), (4.8, 11.6), (2.4, 9), (3.2, 4.8), (7.4, 2)])
            p.line([(1.6, 13), (5, 9), (9.6, 4.6)], 1.1, fill=0); p.line([(1.6, 13), (3.4, 10.8)], 1.2)
        elif name == "Poison":
            p.disc(5.2, 8.6, 4.2); p.disc(10.8, 4.4, 2.6); p.disc(11.2, 10.8, 1.7); p.disc(3.8, 7.2, 1.1, fill=0); p.disc(10, 3.8, 0.7, fill=0)
        elif name == "Electric":
            p.poly([(5.6, 0.4), (11, 0.4), (8.8, 4.8), (12.4, 4.8), (4, 13.6), (6, 7.8), (2.4, 7.8)])
        elif name == "Ground":
            p.poly([(0.6, 6.4), (3.6, 3.6), (6.2, 5.6), (9.6, 2.6), (13.4, 6.4), (13.4, 8), (0.6, 8)]); p.rect(1.6, 9, 12.4, 10.6); p.rect(3.4, 11.6, 10.6, 13)
        elif name == "Psychic":
            p.poly([(0.6, 7), (3.6, 3.6), (7, 2.6), (10.4, 3.6), (13.4, 7), (10.4, 10.4), (7, 11.4), (3.6, 10.4)])
            p.disc(7, 7, 3, fill=0); p.disc(7, 7, 1.5)
        elif name == "Rock":
            p.poly([(4.2, 1.8), (9.8, 1.4), (13.2, 6), (11.6, 12.4), (3, 12.6), (0.8, 7.4)])
            p.line([(4.8, 2.4), (7.4, 6.2)], 1, fill=0); p.line([(7.4, 6.2), (12.6, 6.6)], 1, fill=0); p.line([(7.4, 6.2), (6, 12.6)], 1, fill=0)
        elif name == "Ice":
            for a in (0, 60, 120):
                c, z = math.cos(math.radians(a + 90)) * 6, math.sin(math.radians(a + 90)) * 6
                p.line([(7 - c, 7 - z), (7 + c, 7 + z)], 1.3)
                for k in (-1, 1):
                    ex, ey = 7 + c * k * 0.62, 7 + z * k * 0.62
                    for t in (-50, 50):
                        b = math.radians(a + 90 + (0 if k > 0 else 180) + t)
                        p.line([(ex, ey), (ex + math.cos(b) * 2, ey + math.sin(b) * 2)], 1)
        elif name == "Bug":
            p.disc(7, 8.6, 3.9, 4.6); p.disc(7, 3.6, 2.2); p.line([(7, 5.6), (7, 13)], 0.9, fill=0)
            for y in (7, 9.4):
                p.line([(1.2, y - 0.6), (3.2, y)], 1); p.line([(12.8, y - 0.6), (10.8, y)], 1)
        elif name == "Dragon":
            p.poly([(1.4, 1.6), (5, 4), (7, 2.2), (9, 4), (12.6, 1.6), (11.8, 7), (9.4, 10.4), (7, 13.2), (4.6, 10.4), (2.2, 7)])
            p.poly([(3.8, 6), (6, 7.2), (5, 8.2)], fill=0); p.poly([(10.2, 6), (8, 7.2), (9, 8.2)], fill=0)
        elif name == "Ghost":
            p.disc(7, 6, 4.9); p.rect(2.1, 6, 11.9, 12); p.poly([(2.1, 12), (3.7, 13.4), (5.4, 11.8), (7, 13.4), (8.6, 11.8), (10.3, 13.4), (11.9, 12), (11.9, 10), (2.1, 10)])
            p.disc(5, 6, 1.1, 1.4, fill=0); p.disc(9, 6, 1.1, 1.4, fill=0)
        elif name == "Dark":
            p.disc(6.6, 7, 5.6); p.disc(9.4, 5.6, 4.7, fill=0)
        elif name == "Steel":
            p.poly([(7 + 6 * math.cos(math.radians(a)), 7 + 6 * math.sin(math.radians(a))) for a in range(0, 360, 60)]); p.disc(7, 7, 2.6, fill=0)
        elif name == "Fairy":
            p.poly([(7, 0.6), (8.6, 5.4), (13.4, 7), (8.6, 8.6), (7, 13.4), (5.4, 8.6), (0.6, 7), (5.4, 5.4)])

    m = mask(s, d)
    a = np.zeros((s, s, 4), np.uint8)
    a[m] = (255, 255, 255, 255)
    down = np.zeros_like(m); down[:-1] = m[1:]
    a[m & ~down] = (206, 206, 224, 255)
    return a


def sheet(cells, name):
    Image.fromarray(np.concatenate(cells, 1), "RGBA").save(OUT + name)


# ------------------------------------------------------------------ impactos (64 x 64, em branco: a cor vem do golpe)
def bursts():
    """Três linhas (comum, forte, crítico) de 6 quadros: clarão, estrela cheia, estrela oca, lascas voando e faíscas."""
    n, c, rows = 64, 32, []

    def at(a, r):
        return c + math.cos(a) * r, c + math.sin(a) * r

    for kind in range(3):
        r = random.Random(3 + kind * 7)
        spikes = (8, 12, 10)[kind]
        reach = (20, 29, 25)[kind]
        rays = [(2 * math.pi * (i + r.uniform(-0.2, 0.2)) / spikes, (1 if i % 2 == 0 else 0.68) * r.uniform(0.86, 1.05)) for i in range(spikes)]
        step = math.pi / spikes

        def star(p, k, inner, fill=255):
            pts = []
            for a, l in rays:
                pts += [at(a - step, reach * inner * k), at(a, reach * l * k)]
            p.poly(pts, fill)

        def wedges(p, start, long, wide):
            for a, l in rays:
                r0, r1 = reach * l * start, reach * l * (start + long)
                p.poly([at(a - wide, r0 + (r1 - r0) * 0.35), at(a, r0), at(a + wide, r0 + (r1 - r0) * 0.35), at(a, r1)])

        def slashes(p, grow_, width):
            """Dois cortes cruzados, do golpe crítico."""
            for a in (math.radians(-52), math.radians(-128)):
                x, y = math.cos(a) * 31 * grow_, math.sin(a) * 31 * grow_
                px, py = -math.sin(a) * width, math.cos(a) * width
                p.poly([(c - x, c - y), (c + px, c + py), (c + x, c + y), (c - px, c - py)])

        def glint(p, k):
            for a in range(4):
                t = math.pi / 2 * a
                p.poly([at(t - 0.9, 2.4 * k), at(t, 15 * k), at(t + 0.9, 2.4 * k)])
            p.disc(c, c, 4 * k)

        def frame(f):
            def d(p):
                if f == 0:
                    glint(p, 1 + kind * 0.25)
                elif f == 1:
                    star(p, 0.92, 0.5)
                    if kind == 2:
                        slashes(p, 0.7, 3.4)
                elif f == 2:
                    star(p, 1.06, 0.56)
                    star(p, 0.66, 0.44, 0)
                    if kind == 2:
                        slashes(p, 1, 2.8)
                elif f == 3:
                    wedges(p, 0.62, 0.62, 0.13)
                    if kind == 2:
                        slashes(p, 1, 1.3)
                elif f == 4:
                    wedges(p, 0.92, 0.36, 0.07)
            m = mask(n, d)
            q = random.Random(40 + kind)
            for i in range((8, 16, 14)[kind]):  # faíscas quadradas
                a, l = q.uniform(0, 2 * math.pi), q.uniform(0.7, 1.15)
                if f >= 2:
                    x, y = at(a, reach * l * (0, 0, 0.72, 0.98, 1.12, 1.2)[f])
                    e = (0, 0, 3, 3, 2, 1)[f] - (i % 3 == 0)
                    if e > 0:
                        m[max(0, int(y)):max(0, int(y) + e), max(0, int(x)):max(0, int(x) + e)] = True
            a = np.zeros((n, n, 4), np.uint8)
            a[m] = 255
            return a

        rows.append(np.concatenate([frame(f) for f in range(6)], 1))
    Image.fromarray(np.concatenate(rows), "RGBA").save(OUT + "HitBursts.png")


# ------------------------------------------------------------------ números do dano (9 x 12)
DIGITS = {
    "0": ["01110", "11011", "11011", "11011", "11011", "11011", "11011", "01110"],
    "1": ["00110", "01110", "11110", "00110", "00110", "00110", "00110", "11111"],
    "2": ["01110", "11011", "00011", "00110", "01100", "11000", "11011", "11111"],
    "3": ["11110", "00011", "00011", "01110", "00011", "00011", "11011", "01110"],
    "4": ["00110", "01110", "11010", "11010", "11111", "00010", "00010", "00010"],
    "5": ["11111", "11000", "11000", "11110", "00011", "00011", "11011", "01110"],
    "6": ["01110", "11000", "11000", "11110", "11011", "11011", "11011", "01110"],
    "7": ["11111", "11011", "00011", "00110", "00110", "01100", "01100", "01100"],
    "8": ["01110", "11011", "11011", "01110", "11011", "11011", "11011", "01110"],
    "9": ["01110", "11011", "11011", "11011", "01111", "00011", "00011", "01110"],
    "-": ["00000", "00000", "00000", "11111", "11111", "00000", "00000", "00000"],
    "+": ["00000", "00100", "00100", "11111", "11111", "00100", "00100", "00000"],
    # De "+10 PP", quando um Éter devolve PP
    "P": ["11110", "11011", "11011", "11011", "11110", "11000", "11000", "11000"],
}


def digits():
    cells = []
    for ch in "0123456789-+P":
        m = np.zeros((12, 9), bool)
        m[2:10, 2:7] = np.array([[c == "1" for c in row] for row in DIGITS[ch]])
        a = np.zeros((12, 9, 4), np.uint8)
        a[grow(m, True)] = (26, 14, 44, 255)
        a[m] = (255, 255, 255, 255)
        low = np.zeros_like(m); low[7:] = m[7:]
        a[low] = (214, 214, 230, 255)
        cells.append(a)
    sheet(cells, "HitDigits.png")


# ------------------------------------------------------------------ coração, estrela e seta (11 x 11)
def charms():
    s = 11

    def heart(k):
        def d(p):
            c = 5.5
            pts = []
            for i in range(60):
                t = 2 * math.pi * i / 60
                x = 16 * math.sin(t) ** 3
                y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
                pts.append((c + x * 0.25 * k, c + 0.3 + y * 0.25 * k))
            p.poly(pts)
        return d

    def star(k):
        def d(p):
            c = 5.5
            p.poly([(c + (4.6 if i % 2 == 0 else 1.15) * k * math.cos(math.pi * i / 4 - math.pi / 2),
                     c + (4.6 if i % 2 == 0 else 1.15) * k * math.sin(math.pi * i / 4 - math.pi / 2)) for i in range(8)])
        return d

    def chevron(p):
        p.poly([(5.5, 1.6), (10, 6.2), (10, 9), (5.5, 4.6), (1, 9), (1, 6.2)])

    def male(p):
        p.disc(4.2, 6.8, 3.7); p.disc(4.2, 6.8, 1.7, fill=0); p.line([(6.6, 4.4), (9.4, 1.6)], 1.7); p.poly([(5.8, 0.4), (10.6, 0.4), (10.6, 5.2), (8.8, 5.2), (8.8, 2.2), (5.8, 2.2)])

    def female(p):
        p.disc(5.5, 3.9, 3.6); p.disc(5.5, 3.9, 1.6, fill=0); p.rect(4.6, 7, 6.4, 11); p.rect(3, 8.2, 8, 9.6)

    rose = (255, 96, 138)
    white = []
    for d in (star(1), star(0.62), chevron):
        m = mask(s, d)
        a = np.zeros((s, s, 4), np.uint8)
        a[m] = 255
        white.append(a)
    sheet([shaded([(mask(s, heart(1)), rose)], (70, 12, 40)), shaded([(mask(s, heart(1.2)), (255, 120, 156))], (70, 12, 40))] + white
          + [shaded([(mask(s, male), (92, 184, 255))]), shaded([(mask(s, female), (255, 130, 190))])], "Charms.png")


def dither():
    """Duas linhas de pontos alternados, para um degrau do degradê se desfazer no seguinte."""
    a = np.zeros((2, 64, 4), np.uint8)
    a[0, ::2] = 255
    a[1, 1::4] = 255
    Image.fromarray(a, "RGBA").save(OUT + "Dither.png")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    sheet(commands(), "CommandIcons.png")
    sheet([emblem(t) for t in TYPES], "TypeEmblems.png")
    bursts()
    digits()
    charms()
    dither()
