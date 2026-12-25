"""Desenha em código os pedacinhos que voam pelo mundo e pelas lutas: folhas, pétalas, penas, brasas, gotas, estrelas...

Uma linha por tipo, na ordem de Mote.Look (Content/Effects/Mote.cs), com até 8 quadros de 16x16. Tudo em tons de
cinza: o jogo dá a cor. Rodar da raiz do repo: python3 tools/effects/draw_motes.py
Grava Pokerraria/Assets/Effects/Motes.png e Glow.png, com a cor já multiplicada pela transparência (o tModLoader não
faz isso, e sem isso tudo que é meio transparente sai claro demais no jogo).
"""
import math
import random

import numpy as np
from PIL import Image, ImageDraw

OUT = "Pokerraria/Assets/Effects/"
S, K = 16, 8
WHITE, LIGHT, BODY, SHADE, DARK = 255, 226, 188, 138, 92


def shape(draw):
    """Uma forma em 1 bit: nasce 8 vezes maior e é reduzida por maioria."""
    im = Image.new("L", (S * K, S * K), 0)
    draw(ImageDraw.Draw(im))
    return np.array(im, np.float32).reshape(S, K, S, K).mean((1, 3)) > 112


def poly(points):
    return shape(lambda d: d.polygon([(x * K, y * K) for x, y in points], fill=255))


def disc(x, y, rx, ry=None):
    ry = rx if ry is None else ry
    return shape(lambda d: d.ellipse([(x - rx) * K, (y - ry) * K, (x + rx) * K, (y + ry) * K], fill=255))


def line(points, w):
    return shape(lambda d: d.line([(x * K, y * K) for x, y in points], fill=255, width=int(w * K), joint="curve"))


def turn(points, angle, squash=1.0, at=(8, 8)):
    c, s = math.cos(angle), math.sin(angle)
    return [(at[0] + x * c - y * squash * s, at[1] + x * s + y * squash * c) for x, y in points]


def save(a, name):
    a[..., :3] = (a[..., :3].astype(np.uint16) * a[..., 3:4] // 255).astype(np.uint8)
    Image.fromarray(a).save(OUT + name)


class Cell:
    def __init__(self):
        self.v = np.zeros((S, S), np.uint8)
        self.a = np.zeros((S, S), np.uint8)

    def put(self, m, tone, alpha=255):
        self.v[m], self.a[m] = tone, alpha
        return self

    def lit(self, m, tone=BODY):
        """Uma forma com luz em cima à esquerda e sombra embaixo à direita."""
        self.put(m, tone)
        up = np.zeros_like(m); up[1:, 1:] = m[:-1, :-1]
        down = np.zeros_like(m); down[:-1, :-1] = m[1:, 1:]
        self.put(m & ~up, WHITE)
        self.put(m & ~down, SHADE)
        return self


def star(size):
    c = Cell()
    x = y = 8
    for i in range(-size, size + 1):
        t = WHITE if abs(i) < size * 0.5 else LIGHT
        for px, py in ((x + i, y), (x, y + i)):
            if 0 <= px < S and 0 <= py < S:
                c.v[py, px], c.a[py, px] = t, 255 if abs(i) < size * 0.72 else 170
    if size > 2:
        for dx, dy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
            c.v[y + dy, x + dx], c.a[y + dy, x + dx] = LIGHT, 200
    if size > 5:
        for dx, dy in ((2, 1), (1, 2), (-2, 1), (-1, 2), (2, -1), (1, -2), (-2, -1), (-1, -2)):
            c.v[y + dy, x + dx], c.a[y + dy, x + dx] = BODY, 150
    return c


def leaf(i):
    """Uma folha rodopiando: a cada quadro ela vira e se vê mais de lado."""
    a, squash = i * math.pi / 3 + 0.4, 0.35 + 0.65 * abs(math.cos(i * math.pi / 3))
    body = turn([(-5.2, 0.4), (-2.6, -2.5), (1, -2.7), (5.2, 0), (1, 2.6), (-2.6, 2.3)], a, squash)
    c = Cell().lit(poly(body))
    c.put(line(turn([(-6.4, 0.5), (4, 0)], a, squash), 0.9), SHADE)
    return c


def petal(i):
    a, squash = i * math.pi / 3, 0.3 + 0.7 * abs(math.sin(i * math.pi / 3 + 0.5))
    c = Cell().lit(poly(turn([(-3.4, 0), (-1.6, -2.4), (1.6, -2.8), (3.4, -1), (2.4, 0), (3.4, 1), (1.6, 2.8), (-1.6, 2.4)], a, squash)), LIGHT)
    return c


def feather(i):
    a = math.sin(i * math.pi / 3) * 0.9 + 0.3
    c = Cell()
    c.lit(poly(turn([(-6, 0.6), (-3, -2), (2, -2.6), (6, -1), (3, 1.6), (-2, 2)], a)))
    c.put(line(turn([(-7.2, 0.8), (5, -0.6)], a), 0.8), WHITE)
    c.put(line(turn([(-1, 2.2), (0.4, 0.4)], a), 0.7), DARK, 0)
    return c


def flake(i):
    c = Cell()
    r = (2.2, 3.4, 4.6, 3.4)[i]
    for k in range(3 if i != 3 else 4):
        a = k * math.pi / (3 if i != 3 else 4) + (0.3 if i == 1 else 0)
        c.put(line([(8 - math.cos(a) * r, 8 - math.sin(a) * r), (8 + math.cos(a) * r, 8 + math.sin(a) * r)], 1.0), LIGHT)
    c.put(disc(8, 8, 1), WHITE)
    return c


def crystal(i):
    a = i * math.pi / 4 + 0.35
    c = Cell().lit(poly(turn([(-6, 0), (-2, -2.2), (3, -1.8), (6, 0), (3, 1.8), (-2, 2.2)], a)), LIGHT)
    c.put(line(turn([(-4, 0.2), (4.6, 0)], a), 0.8), WHITE)
    return c


def rock(i):
    rnd = random.Random(40 + i)
    n, r = 7, (4.6, 3.6, 5.4, 2.8)[i % 4]
    pts = [(math.cos(k * math.tau / n) * r * rnd.uniform(0.72, 1.1), math.sin(k * math.tau / n) * r * rnd.uniform(0.7, 1.0)) for k in range(n)]
    c = Cell().lit(poly(turn(pts, i * 0.7)), BODY)
    c.put(poly(turn([(-1, -1), (1.6, -1.4), (0.6, 1)], i * 0.7)), SHADE)
    return c


def bubble(i):
    c = Cell()
    if i < 3:
        r = (2.4, 3.6, 5.2)[i]
        whole = disc(8, 8, r); inside = disc(8, 8, r - 1.0)
        c.put(whole, LIGHT, 220).put(inside, BODY, 46)
        c.put(disc(8 - r * 0.42, 8 - r * 0.42, max(0.7, r * 0.2)), WHITE)
        return c
    for k in range(8):  # estourando
        a = k * math.tau / 8
        c.put(line([(8 + math.cos(a) * 3.6, 8 + math.sin(a) * 3.6), (8 + math.cos(a) * 5.6, 8 + math.sin(a) * 5.6)], 1.0), LIGHT, 200)
    return c


def pixels(rows):
    """Um desenho feito à mão: '#' claro, '+' corpo, '-' sombra."""
    c = Cell()
    y0, x0 = 8 - len(rows) // 2, 8 - len(rows[0]) // 2
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != ".":
                c.v[y0 + y, x0 + x], c.a[y0 + y, x0 + x] = {"#": WHITE, "+": BODY + 20, "-": SHADE}[ch], 255
    return c


HEARTS = [
    [".#+.++.", "##+++++", "++++++-", ".++++-.", "..++-..", "...-..."],
    [".###..+++.", "##+++++++-", "#++++++++-", "+++++++++-", ".+++++++-.", "..+++++-..", "...+++-...", "....+-...."],
]


def heart(i):
    return pixels(HEARTS[i])


def puff(i):
    """Uma nuvenzinha que incha, fura no meio e some."""
    rnd = random.Random(11)
    c = Cell()
    blobs = [(math.cos(k * 1.05) * rnd.uniform(1.6, 3.4), math.sin(k * 1.05) * rnd.uniform(1.2, 2.6), rnd.uniform(1.9, 3.1)) for k in range(6)] + [(0, 0, 3)]
    swell, hole = 0.62 + i * 0.16, max(0.0, i - 2) * 0.34
    m, holes = np.zeros((S, S), bool), np.zeros((S, S), bool)
    for x, y, r in blobs:
        m |= disc(8 + x * swell * 1.3, 8 + y * swell * 1.2, r * (0.78 + 0.1 * min(i, 3)))
        if hole:
            holes |= disc(8.4 + x * swell * 0.95, 8.6 + y * swell * 0.95, r * hole)
    c.lit(m, BODY)
    c.a[holes] = 0
    c.a[c.a > 0] = 240 - i * 30
    return c


def flame(i):
    h, w = (6.2, 6.6, 5.6, 4.4, 3.2, 1.8)[i], (2.9, 3.0, 2.6, 2.1, 1.6, 1.0)[i]
    lean = (0.6, -0.9, 1.2, -0.8, 0.5, 0)[i]
    m = poly([(8 + lean, 8 - h), (8 + w * 0.7, 8 - h * 0.1), (8 + w, 8 + h * 0.38), (8 + w * 0.5, 8 + h * 0.72), (8 - w * 0.5, 8 + h * 0.72), (8 - w, 8 + h * 0.38), (8 - w * 0.55, 8 - h * 0.12)])
    c = Cell().put(m, BODY)
    c.put(poly([(8 + lean * 0.5, 8 - h * 0.45), (8 + w * 0.5, 8 + h * 0.3), (8, 8 + h * 0.66), (8 - w * 0.5, 8 + h * 0.3)]), LIGHT)
    if i < 4:
        c.put(disc(8, 8 + h * 0.34, max(0.8, w * 0.36), max(0.8, h * 0.2)), WHITE)
    return c


def drop(i):
    c = Cell()
    if i == 0:
        return c.lit(disc(8, 8, 1.8), LIGHT)
    if i == 1:
        return c.lit(poly([(8, 3.4), (9.9, 8.4), (9, 10.6), (7, 10.6), (6.1, 8.4)]), LIGHT)
    if i == 2:
        return c.lit(disc(8, 8, 2.8, 2.2), LIGHT)
    for k in (-4.4, -2, 1.8, 4.4):  # a gota batendo no chão
        c.put(line([(8 + k * 0.4, 11), (8 + k, 11 - 4.4 + abs(k) * 0.5)], 1.0), LIGHT, 220)
    return c


def note(i):
    c = Cell()
    if i == 0:
        c.put(line([(9.5, 3.5), (9.5, 11)], 1.0), WHITE).put(line([(9.5, 3.8), (12.4, 6)], 1.4), WHITE).lit(disc(8, 11.4, 2.2, 1.7), LIGHT)
    else:
        c.put(line([(6, 4.4), (6, 11)], 1.0), WHITE).put(line([(11.5, 3.4), (11.5, 10)], 1.0), WHITE).put(line([(6, 4.6), (11.6, 3.6)], 1.8), WHITE)
        c.lit(disc(4.8, 11.4, 2, 1.6), LIGHT).lit(disc(10.3, 10.4, 2, 1.6), LIGHT)
    return c


def wisp(i):
    """Um fiapo de sombra que ondula."""
    c = Cell()
    pts = [(8 + math.sin(t * 0.9 + i * math.pi / 3) * (0.6 + t * 0.34), 13.5 - t * 1.55) for t in range(8)]
    for k in range(7):
        c.put(line(pts[k:k + 2], 3.2 - k * 0.4), (WHITE, LIGHT, LIGHT, BODY, BODY, SHADE, SHADE)[k], 235 - k * 22)
    return c


ROWS = [
    [star(s) for s in (1, 2, 3, 4, 5, 6, 7)],
    [leaf(i) for i in range(6)],
    [petal(i) for i in range(6)],
    [feather(i) for i in range(6)],
    [flake(i) for i in range(4)],
    [crystal(i) for i in range(4)],
    [rock(i) for i in range(4)],
    [bubble(i) for i in range(4)],
    [heart(i) for i in range(2)],
    [puff(i) for i in range(6)],
    [flame(i) for i in range(6)],
    [drop(i) for i in range(4)],
    [note(i) for i in range(2)],
    [wisp(i) for i in range(6)],
]


def main():
    sheet = np.zeros((len(ROWS) * S, 8 * S, 4), np.uint8)
    for r, row in enumerate(ROWS):
        for n, c in enumerate(row):
            cell = sheet[r * S:(r + 1) * S, n * S:(n + 1) * S]
            cell[..., 0] = cell[..., 1] = cell[..., 2] = c.v
            cell[..., 3] = c.a
    save(sheet, "Motes.png")

    # Uma luz redonda e macia
    n = 128
    yy, xx = np.mgrid[0:n, 0:n] + 0.5
    d = np.clip(1 - np.hypot(xx - n / 2, yy - n / 2) / (n / 2), 0, 1)
    g = np.full((n, n, 4), 255, np.uint8)
    g[..., 3] = (255 * (0.62 * d ** 2.4 + 0.38 * d ** 7)).astype(np.uint8)
    save(g, "Glow.png")


if __name__ == "__main__":
    main()
