"""Desenha em código o vulto de capuz dos ecos da LoveStory (o mesmo das ilustrações do diário), virado para a direita.

Em tons de cinza: o jogo pinta com as cores da aurora (EchoPainter.cs). Sem rosto, sem nenhuma pista de quem é.
Rodar da raiz do repo: python3 tools/lovestory/draw_echo.py
Grava Pokerraria/Assets/LoveStory/Echo.png: 7 quadros de 24x30 lado a lado.
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw

OUT = "Pokerraria/Assets/LoveStory/"
W, H = 24, 30
SHADE = {"dark": 66, "body": 128, "light": 178, "rim": 236, "void": 18}


def poly(im, pts, v):
    ImageDraw.Draw(im).polygon([(round(x), round(y)) for x, y in pts], fill=(v, v, v, 255))


def ellipse(im, cx, cy, rx, ry, v):
    ImageDraw.Draw(im).ellipse([round(cx - rx), round(cy - ry), round(cx + rx), round(cy + ry)], fill=(v, v, v, 255))


def shade(im):
    """Luz vinda de cima e da frente: contorno claro no alto, dobras escuras no manto."""
    a = np.array(im)
    solid = a[..., 3] > 0
    out = a.copy()
    for y in range(H):
        for x in range(W):
            if not solid[y, x] or a[y, x, 0] == SHADE["void"]:
                continue
            up = y == 0 or not solid[y - 1, x]
            front = x == W - 1 or not solid[y, x + 1]
            back = x == 0 or not solid[y, x - 1]
            v = a[y, x, 0]
            if up or front:
                v = SHADE["rim"]
            elif back:
                v = SHADE["dark"]
            elif y > 0 and x < W - 1 and not solid[y - 1, x + 1]:
                v = SHADE["light"]
            out[y, x, :3] = v
    return out


def frame(hood, face, cloak, folds=(), arm=None, hand=None, boots=()):
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    poly(im, cloak, SHADE["body"])
    hx, hy = hood
    ellipse(im, hx, hy, 4, 4, SHADE["body"])
    poly(im, [(hx - 5, hy - 1), (hx - 2, hy - 4), (hx - 1, hy + 4), (hx - 4, hy + 4)], SHADE["body"])  # ponta do capuz
    if arm:
        ImageDraw.Draw(im).line([tuple(map(round, p)) for p in arm], fill=(150, 150, 150, 255), width=3)
    a = shade(im)
    im = Image.fromarray(a, "RGBA")
    fx, fy = face
    ellipse(im, fx, fy, 1, 2, SHADE["void"])
    d = ImageDraw.Draw(im)
    for x0, y0, x1, y1 in folds:
        d.line([(x0, y0), (x1, y1)], fill=(SHADE["dark"],) * 3 + (255,))
    if hand:
        d.rectangle([hand[0], hand[1], hand[0] + 1, hand[1] + 1], fill=(206, 206, 206, 255))
    for bx, by in boots:
        d.rectangle([bx, by, bx + 2, by + 1], fill=(48, 48, 48, 255))
    return np.array(im)


def frames():
    f = []
    # 0 e 1: em pé, o manto balança
    for sway in (0, 1):
        f.append(frame((12, 6), (15, 7), [(9, 10), (15, 10), (17, 18), (18 - sway, 27), (5 - sway, 27), (7, 17)],
                       folds=[(10, 14, 8 - sway, 26), (13, 15, 13, 26)], arm=[(14, 13), (16, 18)], hand=(16, 19),
                       boots=[(8, 28), (14, 28)]))
    # 2: em pé, olhando para o céu
    f.append(frame((11, 6), (14, 4), [(8, 10), (15, 10), (17, 18), (18, 27), (4, 27), (6, 17)],
                   folds=[(9, 14, 7, 26), (13, 15, 13, 26)], arm=[(14, 13), (15, 18)], hand=(15, 19),
                   boots=[(8, 28), (14, 28)]))
    # 3: abaixando
    f.append(frame((13, 10), (16, 12), [(8, 14), (16, 13), (18, 20), (18, 28), (4, 28), (6, 20)],
                   folds=[(10, 18, 8, 27), (14, 19, 14, 27)], arm=[(15, 16), (19, 19)], hand=(20, 19),
                   boots=[(6, 28), (15, 28)]))
    # 4: de joelhos, mãos à frente
    f.append(frame((13, 13), (16, 15), [(7, 17), (16, 16), (18, 22), (17, 29), (3, 29), (5, 22)],
                   folds=[(10, 20, 8, 28), (13, 21, 14, 28)], arm=[(15, 19), (20, 21)], hand=(21, 21)))
    # 5: de joelhos, baixando a página
    f.append(frame((14, 14), (17, 16), [(7, 18), (16, 17), (18, 23), (17, 29), (3, 29), (5, 23)],
                   folds=[(10, 21, 8, 28), (13, 22, 14, 28)], arm=[(15, 20), (20, 25)], hand=(21, 25)))
    # 6: virando o capuz para trás do ombro (percebeu alguém), sem mostrar nada
    f.append(frame((12, 6), (10, 7), [(9, 10), (15, 10), (17, 18), (17, 27), (5, 27), (7, 17)],
                   folds=[(10, 14, 8, 26), (13, 15, 13, 26)], arm=[(14, 13), (15, 18)], hand=(15, 19),
                   boots=[(8, 28), (14, 28)]))
    return f


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.concatenate(frames(), 1), "RGBA").save(OUT + "Echo.png")
