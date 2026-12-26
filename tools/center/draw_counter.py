"""Desenha em código o balcão da Joy e a máquina de cura, que ficam na frente do cenário 3D do Centro Pokémon.

Counter.png: o balcão, desenhado por cima da Joy, com o meio dele no meio dela. Machine.png: a máquina, e ao lado só o que nela
acende (para somar por cima, com a força da cura). Um pixel daqui são dois no mundo. As bolas ficam em cima das seis bocas (ver
HealingMachine.Slot).
Rodar da raiz do repo: python3 tools/center/draw_counter.py
"""
import numpy as np
from PIL import Image, ImageDraw

OUT = "Pokerraria/Assets/Center/"
INK = (34, 30, 58)
CORAL, ROSE, DEEP, WINE = (232, 92, 102), (255, 146, 140), (178, 54, 78), (124, 36, 66)
CREAM, IVORY, SHADE = (252, 242, 228), (234, 218, 206), (204, 188, 192)
BRASS, GOLD, BRONZE = (222, 166, 80), (255, 222, 142), (142, 92, 50)
NAVY, STEEL, SKY = (54, 62, 108), (86, 100, 152), (150, 168, 214)
MINT = (150, 255, 214)
WOOD, WOODY, WOODEN = (214, 154, 104), (240, 186, 132), (150, 96, 70)


def heart(im, x, y, color, light, edge=None):
    rows = ("0110110", "1111111", "1111111", "0111110", "0011100", "0001000")
    for grow in ((True, False) if edge else (False,)):
        for j, row in enumerate(rows):
            for i, c in enumerate(row):
                if c != "1":
                    continue
                if grow:
                    for e in ((-1, 0), (1, 0), (0, 1), (0, -1)):
                        im.putpixel((x + i + e[0], y + j + e[1]), (*edge, 255))
                else:
                    im.putpixel((x + i, y + j), (*(light if j < 2 and i < 3 else color), 255))


def counter():
    w, h = 124, 17  # 248 x 34 no mundo: a Joy aparece da cintura para cima
    im = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(im)
    top = 3
    # As pontas arredondadas: cada coluna escurece perto delas
    for x in range(3, w - 3):
        edge = min(x - 3, w - 4 - x)
        k = 0.72 + 0.28 * min(1, edge / 14)
        round_ = 1 if edge < 2 else 0

        def put(y0, y1, c):
            d.line((x, y0, x, y1), fill=tuple(int(v * k) for v in c))
        put(top + 2, h - 1 - round_, CREAM)
        put(top + 4, top + 9, CORAL)
        put(top + 4, top + 4, ROSE)
        put(top + 9, top + 9, DEEP)
        put(top + 10, top + 10, GOLD)
        put(h - 3, h - 1 - round_, NAVY)
        put(h - 3, h - 3, STEEL)
    # A linha do batimento, que atravessa a faixa até o coração
    before = 0
    for x in range(8, w - 8):
        t = (x - 8) % 27
        now = {8: -1, 9: 0, 11: 1, 12: -1, 13: -2, 14: 1, 15: 2, 16: 0, 19: -1}.get(t, 0) if abs(x - w // 2) > 11 else 0
        lo, hi = sorted((before, now))
        for v in range(lo, hi + 1):
            im.putpixel((x, top + 7 + max(-2, min(1, v))), (255, 246, 238, 255))
        before = now
    # O tampo de madeira, que passa um pouco dos lados
    d.rectangle((1, top - 2, w - 2, top + 1), fill=WOOD)
    d.line((1, top - 2, w - 2, top - 2), fill=WOODY)
    d.line((1, top + 1, w - 2, top + 1), fill=WOODEN)
    for x in (0, w - 1):
        d.line((x, top - 1, x, top), fill=WOODEN)
    d.line((2, top + 2, w - 3, top + 2), fill=(150, 120, 120))
    # A placa do meio, com o coração
    cx = w // 2
    d.ellipse((cx - 8, top, cx + 7, h - 1), fill=BRONZE)
    d.ellipse((cx - 7, top + 1, cx + 6, h - 2), fill=GOLD)
    d.ellipse((cx - 6, top + 2, cx + 5, h - 3), fill=NAVY)
    heart(im, cx - 4, top + 4, CORAL, ROSE)
    # Uma campainha e um lápis em cima
    d.line((20, 0, 23, 0), fill=GOLD)
    im.putpixel((21, 0), (*CREAM, 255))
    d.line((30, 0, 37, 0), fill=CORAL)
    im.putpixel((38, 0), (*CREAM, 255))
    im.save(OUT + "Counter.png")
    return im


def machine():
    w, h = 40, 34  # 80 x 68 no mundo, com o meio das bocas na coluna 17
    im, lit = Image.new("RGBA", (w, h)), Image.new("RGBA", (w, h))
    d, g = ImageDraw.Draw(im), ImageDraw.Draw(lit)
    mx = 17
    # O arco de vidro por trás, com um coração em cima
    d.arc((mx - 13, 3, mx + 12, 40), 180, 360, fill=INK, width=3)
    d.arc((mx - 12, 4, mx + 11, 39), 180, 360, fill=BRASS)
    for x, y in ((mx - 9, 9), (mx - 5, 6), (mx + 4, 6), (mx + 8, 9)):
        d.point((x, y), fill=GOLD)
        g.point((x, y), fill=(255, 226, 150, 255))
    g.arc((mx - 11, 5, mx + 10, 38), 180, 360, fill=(255, 130, 170, 255))
    heart(im, mx - 4, 1, CORAL, ROSE, INK)
    heart(lit, mx - 4, 1, (255, 170, 190), (255, 210, 220))
    # A bandeja inclinada, com seis bocas
    d.polygon([(mx - 14, 25), (mx - 11, 17), (mx + 10, 17), (mx + 13, 25)], fill=INK)
    d.polygon([(mx - 12, 24), (mx - 10, 18), (mx + 9, 18), (mx + 11, 24)], fill=CREAM)
    d.line((mx - 10, 18, mx + 9, 18), fill=(255, 255, 250))
    for x in (-8, 0, 8):
        for y in (19, 24):
            d.rectangle((mx + x - 4, y - 1, mx + x + 2, y), fill=SHADE)
            d.rectangle((mx + x - 3, y - 1, mx + x + 1, y), fill=NAVY)
            g.rectangle((mx + x - 3, y - 1, mx + x + 1, y), fill=(255, 150, 190, 255))
    # O corpo
    d.rectangle((mx - 15, 25, mx + 14, 33), fill=INK)
    d.rectangle((mx - 14, 26, mx + 13, 31), fill=IVORY)
    d.line((mx - 14, 26, mx + 13, 26), fill=CREAM)
    d.rectangle((mx - 14, 29, mx + 13, 30), fill=CORAL)
    d.line((mx - 14, 31, mx + 13, 31), fill=GOLD)
    d.line((mx - 14, 32, mx + 13, 32), fill=NAVY)
    for x in range(mx - 12, mx - 2, 3):
        d.point((x, 28), fill=STEEL)
    d.rectangle((mx + 5, 27, mx + 11, 28), fill=NAVY)
    g.rectangle((mx + 5, 27, mx + 11, 28), fill=(*MINT, 255))
    # A tela do lado
    d.line((36, 24, 36, 33), fill=INK)
    d.rectangle((32, 12, 39, 23), fill=INK)
    d.rectangle((33, 13, 38, 22), fill=NAVY)
    d.line((33, 13, 38, 13), fill=STEEL)
    for x, y in ((33, 18), (34, 18), (35, 16), (35, 17), (36, 19), (36, 20), (37, 18), (38, 18)):
        d.point((x, y), fill=(92, 190, 170))
        g.point((x, y), fill=(*MINT, 255))
    both = Image.new("RGBA", (w * 2, h))
    both.paste(im, (0, 0))
    both.paste(lit, (w, 0))
    both.save(OUT + "Machine.png")
    return both


if __name__ == "__main__":
    a, b = counter(), machine()
    see = Image.new("RGBA", (a.width * 8, 340 + a.height * 8), (90, 84, 130, 255))
    big = a.resize((a.width * 8, a.height * 8), 0)
    see.paste(big, (0, 0), big)
    big = b.resize((b.width * 8, b.height * 8), 0)
    see.paste(big, (0, 190), big)
    see.save("/tmp/w/balcao.png")
