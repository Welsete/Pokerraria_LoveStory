"""Desenha em código a arte da rachadura no céu da LoveStory: as cortinas da aurora e a fenda.

Pixel art no tamanho real (o jogo amplia): cada coluna da aurora é esticada e balançada pelo SkyRiftPainter.cs.
Rodar da raiz do repo: python3 tools/lovestory/draw_sky.py
Grava em Pokerraria/Assets/LoveStory/.
"""
import math
import os
import random

import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/LoveStory/"

# As mesmas cores das ilustrações do diário
MINT = [(214, 255, 232), (96, 214, 160), (52, 150, 128), (34, 96, 110)]
LILAC = [(240, 222, 255), (176, 122, 232), (120, 82, 190), (70, 54, 130)]


def strips():
    """Duas faixas (verde e roxa) de 64 colunas x 48 linhas: base brilhante, corpo e um topo que se desfaz."""
    w, h = 64, 48
    a = np.zeros((h * 2, w, 4), np.uint8)
    for band, cols in enumerate((MINT, LILAC)):
        r = random.Random(11 + band)
        reach = [0.62 + 0.38 * abs(math.sin(x * 0.41 + band) * math.sin(x * 0.17 + 1.3)) for x in range(w)]
        for x in range(w):
            for k in range(h):  # k = 0 é a base
                f = k / (h - 1) / reach[x]
                if f > 1:
                    continue
                if k < 2:
                    c, al = cols[0], 235
                elif f < 0.2:
                    c, al = cols[1], 190
                elif f < 0.5:
                    c, al = cols[1], 150 - int(120 * (f - 0.2))
                elif f < 0.78:
                    c, al = cols[2], 96
                else:
                    c, al = cols[3], 60
                # o alto falha em pontinhos, como nas ilustrações
                if f > 0.42 and (x + k) % 3 == 0:
                    continue
                if f > 0.7 and (x + k) % 2 == 0:
                    continue
                if f > 0.5 and r.random() < 0.12:
                    continue
                a[(band + 1) * h - 1 - k, x] = (*c, al)
    Image.fromarray(a, "RGBA").save(OUT + "Aurora.png")


# Quanto da fenda cada estágio tem aberto (os mesmos de SkyRiftPainter.Stages)
STAGES = (0.2, 0.38, 0.66, 1.0)


def rift():
    """A fenda, 72 x 104: um estágio por linha (ela abre em saltos, de cima para baixo), com o brilho em volta à
    esquerda e a fenda à direita."""
    w, h = 72, 104
    r = random.Random(29)
    # caminho principal em zigue-zague, mais largo no meio
    pts, x = [], w / 2 - 6
    y = 9  # folga para o brilho não ser cortado
    dirx = 1
    while y < h - 10:
        # trechos de tamanhos bem diferentes: uma rachadura, não um raio
        run = r.choice((3, 4, 5, 7, 9, 13, 16))
        slope = dirx * (r.uniform(0.1, 0.45) if run > 8 else r.uniform(0.6, 1.5))
        for _ in range(run):
            if y >= h - 10:
                break
            pts.append((x, y))
            x += slope
            y += 1
        dirx = -dirx
        x = min(max(x, w * 0.28), w * 0.72)
    n = len(pts)

    branches = []
    for i in (9, 17, 24, 33, 41, 52, 60, 71, 80):
        side = r.choice((-1, 1))
        bx, by = pts[i]
        branch = []
        for _ in range(r.randint(9, 22)):
            bx += side * r.choice((0.6, 1, 1.4))
            by += r.choice((0.4, 1, 1))
            branch.append((bx, by))
        branches.append((i, branch))
    sheet = [rift_stage(w, h, pts, branches, int((n - 1) * f)) for f in STAGES]
    Image.fromarray(np.concatenate(sheet), "RGBA").save(OUT + "Rift.png")


def rift_stage(w, h, pts, branches, last):
    """A fenda aberta até o ponto last do caminho. Enquanto não chega ao fim, termina numa ponta fina."""
    n = len(pts)
    glow = np.zeros((h, w), float)
    core = np.zeros((h, w, 4), np.uint8)

    def tip(i):
        return 1.0 if last == n - 1 else min(1.0, (last - i) / 15)

    def width(i):
        t = i / (n - 1)
        return max(0.0, math.sin(t * math.pi) ** 0.8 * 3.2 + 0.7 * math.sin(i * 0.31)) * tip(i)

    pts = pts[:last + 1]
    # cada galho só cresce depois que a fenda passa por ele
    branches = [b[:max(0, last - i - 3)] for i, b in branches]

    def put(px, py, c, al=255):
        px, py = int(round(px)), int(round(py))
        if 0 <= px < w and 0 <= py < h:
            core[py, px] = (*c, al)

    yy, xx = np.mgrid[0:h, 0:w]
    for i, (px, py) in enumerate(pts):
        s = 1.6 + 3.4 * tip(i) + width(i) * 2.6
        glow = np.maximum(glow, np.exp(-(((xx - px) / s) ** 2 + ((yy - py) / (s * 0.8)) ** 2)))
    for branch in branches:
        for px, py in branch:
            glow = np.maximum(glow, 0.5 * np.exp(-(((xx - px) / 3) ** 2 + ((yy - py) / 3) ** 2)))

    for branch in branches:
        for j, (px, py) in enumerate(branch):
            fade = 1 - j / len(branch)
            put(px, py, LILAC[0] if fade > 0.45 else LILAC[1], int(130 + 125 * fade))
            if fade > 0.7:
                put(px, py + 1, MINT[1], 200)
    # bordas menta de um lado e lilás do outro; por dentro, a luz clara e dourada de outro lugar
    for i, (px, py) in enumerate(pts):
        half = width(i)
        a0, a1 = int(round(px - half)), int(round(px + half))
        put(a0 - 1, py, MINT[1], 230)
        put(a1 + 1, py, LILAC[1], 230)
        for qx in range(a0, a1 + 1):
            edge = qx in (a0, a1)
            put(qx, py, (255, 255, 255) if edge else (255, 244, 206) if (qx + int(py)) % 5 else (255, 226, 158))

    # brilho em degraus (pixel art), roxo por fora e menta perto
    g = np.zeros((h, w, 4), np.uint8)
    for limit, c, al in ((0.10, LILAC[3], 46), (0.28, LILAC[2], 74), (0.52, LILAC[1], 98), (0.80, MINT[1], 120)):
        m = glow > limit
        ring = (glow > limit) & (glow < limit + 0.05) & ((xx + yy) % 2 == 0)
        g[m] = (*c, al)
        g[ring, 3] = 0 if limit == 0.10 else g[ring, 3]
    return np.concatenate([g, core], 1)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    strips()
    rift()
