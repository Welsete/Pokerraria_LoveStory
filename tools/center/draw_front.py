"""Pinta o Centro Pokémon por fora: um prédio de Viridian que caiu inteiro no Terraria, com um pedaço da rua de cada lado e a
terra de Kanto ainda grudada embaixo. O corte brilha onde os dois mundos se encostam.

O quadro tem 96x55 blocos, com 8 pixels de arte por bloco (o dobro no mundo). Grava também o plano, uma letra por bloco, que
Content/WorldGeneration/PokemonCenter.cs constrói:

    #  parede, telhado, piso e terra (sólido)       w  só desenho, sem colisão: placas, plantas, postes
    .  dentro, com o cenário 3D atrás (Content/Depth/CenterHall.cs)       P  onde vai um PC (o canto de baixo à esquerda)
    J  onde fica a Joy        (espaço)  fora: o céu, ou a terra que já estava lá

Rodar da raiz do repo: python3 tools/center/draw_front.py
Grava Pokerraria/Assets/Center/Front.png, FrontGlow.png, FrontCells.png e Pokerraria/Assets/Structures/PokemonCenter.txt.
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw

OUT = "Pokerraria/Assets/Center/"
CELL, TW, TH = 8, 96, 55
W, H = TW * CELL, TH * CELL
FLOOR = 43  # A linha do piso
G = FLOOR * CELL
LEFT, RIGHT = 14, 82  # As paredes de fora
SLAB = 28  # O telhado das alas, com dois blocos
CX, CY = W // 2, 240  # O centro do arco do salão
IN_A, IN_B, THICK = 176, 152, 16

INK = (34, 30, 58)
CORAL, ROSE, DEEP, WINE = (232, 92, 102), (255, 146, 140), (178, 54, 78), (124, 36, 66)
CREAM, IVORY, SHADE, STONE = (250, 240, 224), (232, 216, 202), (200, 184, 186), (152, 140, 160)
BRASS, GOLD, BRONZE = (222, 166, 80), (255, 222, 142), (142, 92, 50)
NAVY, STEEL, SKY = (54, 62, 108), (86, 100, 152), (138, 158, 206)
MINT, VIOLET = (150, 255, 214), (176, 132, 255)
LEAF, MOSS, FERN = (96, 176, 118), (60, 130, 98), (40, 92, 82)

img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
draw = ImageDraw.Draw(img)
light = Image.new("RGB", (W, H), (0, 0, 0))
shine = ImageDraw.Draw(light)
q = np.random.default_rng(4)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)


def noise(cells, seed):
    r, out, total = np.random.default_rng(seed), np.zeros((H, W), np.float32), 0.0
    for o, c in enumerate(cells):
        gx, gy = xx / c, yy / c
        g = r.random((int(gy.max()) + 3, int(gx.max()) + 3)).astype(np.float32)
        ix, iy = gx.astype(int), gy.astype(int)
        fx, fy = gx - ix, gy - iy
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        v = (g[iy, ix] * (1 - fx) + g[iy, ix + 1] * fx) * (1 - fy) + (g[iy + 1, ix] * (1 - fx) + g[iy + 1, ix + 1] * fx) * fy
        out += v * 0.55 ** o
        total += 0.55 ** o
    return out / total


def box(x, y, w, h, c):
    if w > 0 and h > 0:
        draw.rectangle((x, y, x + w - 1, y + h - 1), fill=c)


def lamp(x, y, w, h, c):
    shine.rectangle((x, y, x + w - 1, y + h - 1), fill=c)


def tone(c, k):
    return tuple(int(max(0, min(255, v * k))) for v in c)


def frame(x, y, w, h, c, edge=INK):
    box(x, y, w, h, edge)
    box(x + 1, y + 1, w - 2, h - 2, c)


def paint(mask, color):
    """Pinta onde a máscara é verdadeira. A cor pode ser uma por ponto."""
    a = np.asarray(img).astype(np.float32).copy()
    a[mask, :3] = color[mask] if isinstance(color, np.ndarray) else color
    a[mask, 3] = 255
    global draw
    img.paste(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)))
    draw = ImageDraw.Draw(img)


def pick(v, tones):
    i = np.clip((v * len(tones)).astype(int), 0, len(tones) - 1)
    return np.array(tones, np.float32)[i]


# ---- A terra de Kanto grudada embaixo: uma tigela rasgada
rough = noise([40, 18, 7], 7)
depth = 18 + 62 * np.sqrt(np.clip(1 - ((xx - CX) / 392) ** 2, 0, 1)) + 20 * (rough - 0.5)
under = yy - G
earth = (under >= 0) & (under < depth) & (xx >= 2) & (xx < W - 2)
soil = pick(noise([30, 12, 5], 17) * 0.9 + 0.05, [(70, 48, 66), (84, 58, 72), (98, 68, 78), (114, 80, 84)])
layer = np.sin((yy + 9 * noise([60, 30], 27) + xx * 0.03) * 0.34)
soil *= (1 + 0.09 * layer)[..., None]
soil *= (1.06 - np.clip(under / 90, 0, 1) * 0.36)[..., None]
paint(earth, soil)
for _ in range(120):
    # Pedras
    x, y = int(q.integers(8, W - 10)), int(q.integers(G + 18, H - 6))
    if not earth[min(H - 1, y + 5), x] or not earth[y, min(W - 1, x + 6)]:
        continue
    w, h = int(q.integers(3, 9)), int(q.integers(2, 6))
    c = (STONE, (128, 116, 140), (108, 96, 122))[q.integers(3)]
    draw.ellipse((x, y, x + w, y + h), fill=tone(c, 0.86))
    draw.line((x + 1, y, x + w - 1, y), fill=tone(c, 1.12))
# Canos e fios da cidade, cortados nas pontas
def pipe(points, r, c):
    for k, (d, m) in enumerate(((r, 0.62), (r - 1, 1.0))):
        draw.line(points, fill=tone(c, m), width=d * 2 + (1 if k == 0 else 0), joint="curve")
    draw.line([(x, y - r + 2) for x, y in points], fill=tone(c, 1.34), width=1)


pipe([(20, G + 26), (150, G + 26), (190, G + 44), (330, G + 44)], 5, (112, 146, 156))
pipe([(330, G + 44), (560, G + 44), (610, G + 24), (752, G + 24)], 5, (112, 146, 156))
for x in (96, 262, 446, 676):
    box(x, G + (19 if x < 150 or x > 610 else 37), 6, 15, tone((112, 146, 156), 0.72))
    box(x, G + (19 if x < 150 or x > 610 else 37), 5, 14, (138, 172, 178))
for k, (c, y, a) in enumerate((((236, 186, 92), G + 66, 5), ((214, 82, 98), G + 72, 7), ((96, 170, 216), G + 58, 4))):
    pts = [(x, y + a * math.sin(x * 0.045 + k * 2)) for x in range(210 + k * 24, 560 - k * 18, 4)]
    draw.line(pts, fill=tone(c, 0.72), width=2)
    draw.line([(x, y - 1) for x, y in pts], fill=c, width=1)
# Raízes da árvore da calçada
for x0, way in ((52, -1), (58, 1), (64, 1), (46, -1)):
    x, y = x0, G + 16
    for k in range(int(q.integers(16, 34))):
        draw.point((x, y), fill=(156, 112, 88))
        draw.point((x + 1, y), fill=(112, 76, 70))
        y += 1 if q.random() < 0.72 else 0
        x += way if q.random() < 0.5 else 0
a = np.asarray(img).copy()
a[~earth & (yy >= G)] = 0  # Nada passa da beira do rasgo
img.paste(Image.fromarray(a))
draw = ImageDraw.Draw(img)
# A costura: uma linha de luz onde a terra de lá encosta na de cá
line = earth & (under > depth - 3.4)
seam = np.zeros((H, W, 3), np.float32)
hue = (0.5 + 0.5 * np.sin(xx * 0.021 + 1.2))[..., None]
seam[:] = np.array(MINT, np.float32) * hue + np.array(VIOLET, np.float32) * (1 - hue)
paint(line, seam)
paint(earth & (under > depth - 5.4) & ~line, seam * 0.52)
g = np.asarray(light).astype(np.float32).copy()
g[line] = seam[line]
veins = earth & (np.abs(noise([26, 11], 37) - 0.5) < 0.012) & (under > depth - 26) & (under > 20)
paint(veins, seam * 0.8)
g[veins] = seam[veins] * 0.7
light.paste(Image.fromarray(np.clip(g, 0, 255).astype(np.uint8)))
shine = ImageDraw.Draw(light)

# ---- A calçada e o piso
box(0, G, W, 16, (146, 138, 164))
for x in range(0, W, 24):
    c = tone((190, 184, 206), 0.96 + 0.08 * q.random())
    box(x + 1, G, 22, 6, c)
    box(x + 1, G, 22, 1, (226, 222, 236))
    box(x, G, 1, 9, (108, 100, 130))
box(0, G + 6, W, 2, (116, 108, 138))
box(0, G + 14, W, 2, (102, 92, 120))
for _ in range(90):
    x, y = int(q.integers(0, W)), int(q.integers(G + 8, G + 14))
    box(x, y, 2, 1, (128, 120, 148) if q.random() < 0.5 else (166, 158, 182))
box(LEFT * CELL, G, (RIGHT - LEFT) * CELL, 3, CREAM)
box(LEFT * CELL, G, (RIGHT - LEFT) * CELL, 1, (255, 252, 244))
for x in range(LEFT * CELL, RIGHT * CELL, 16):
    box(x, G, 1, 3, BRASS)
box(LEFT * CELL, G + 3, (RIGHT - LEFT) * CELL, 1, GOLD)
box(LEFT * CELL, G + 4, (RIGHT - LEFT) * CELL, 2, BRONZE)
box(LEFT * CELL, G + 6, (RIGHT - LEFT) * CELL, 10, NAVY)
box(LEFT * CELL, G + 6, (RIGHT - LEFT) * CELL, 1, STEEL)
box(LEFT * CELL, G + 15, (RIGHT - LEFT) * CELL, 1, INK)
for x in range(LEFT * CELL + 8, RIGHT * CELL, 24):
    box(x, G + 9, 8, 3, tone(NAVY, 0.7))
    box(x, G + 12, 8, 1, STEEL)
# O corte: a rua acaba de uma vez, com a beira acesa
for x, way in ((0, 1), (W - 1, -1)):
    for y in range(G, G + 34):
        c = MINT if (y // 5) % 2 else VIOLET
        draw.point((x, y), fill=c)
        draw.point((x + way, y), fill=tone(c, 0.7))
        shine.point((x, y), fill=c)

# ---- O telhado do salão: um arco de telhas de coral sobre ferro azul
dx, dy = xx + 0.5 - CX, yy + 0.5 - CY
r = np.sqrt((dx / IN_A) ** 2 + (dy / IN_B) ** 2)
away = (r - 1) / np.maximum(1e-5, np.sqrt((dx / IN_A ** 2) ** 2 + (dy / IN_B ** 2) ** 2) / np.maximum(r, 1e-5))
ring = (away >= 0) & (away < THICK) & (yy < CY + 2)
turn = np.arctan2(-dy / IN_B, dx / IN_A)
along = turn * 190
norm = np.hypot(dx / IN_A ** 2, dy / IN_B ** 2)
nx, ny = dx / IN_A ** 2 / norm, dy / IN_B ** 2 / norm
sun = np.clip(-nx * 0.45 - ny * 0.8, -1, 1) * 0.5 + 0.5
color = np.zeros((H, W, 3), np.float32)
outer = away >= 7
tile = np.floor(along / 7)
row = np.floor((away - 7) / 4.5)
scale = np.where((np.mod(along + row * 3.5, 7) < 1.1) | (np.mod(away - 7, 4.5) < 0.9), 0.70, 1.0) * (0.92 + 0.16 * np.mod(tile * 0.37 + row * 0.5, 1))
coral = pick(sun * 0.94, [WINE, DEEP, CORAL, (244, 112, 112), ROSE])
color[outer] = (coral * scale[..., None])[outer]
band = (away >= 5) & (away < 7)
color[band] = np.where((away >= 6)[..., None], np.array(GOLD, np.float32), np.array(BRONZE, np.float32))[band]
iron = away < 5
color[iron] = (np.array(NAVY, np.float32) * (0.9 + 0.5 * np.mod(np.floor(along / 14), 2)[..., None]))[iron]
color[(away < 1)] = STEEL
paint(ring, color)
paint(ring & (away > THICK - 1.2), pick(sun, [WINE, DEEP, ROSE, (255, 190, 178)]))
for k in range(1, 26):
    # Lampadinhas por dentro do arco
    t = math.pi * k / 26
    x, y = CX + math.cos(t) * (IN_A + 3), CY - math.sin(t) * (IN_B + 3)
    box(int(x) - 1, int(y) - 1, 3, 3, GOLD)
    lamp(int(x) - 1, int(y) - 1, 3, 3, (255, 196, 110))
# A cumeeira de latão
box(CX - 30, 69, 60, 5, INK)
box(CX - 29, 70, 58, 3, BRASS)
box(CX - 29, 70, 58, 1, GOLD)

# ---- As alas: telhado reto, com a beirada
for x0, x1 in ((LEFT * CELL - 8, 26 * CELL + 2), (70 * CELL - 2, RIGHT * CELL + 8)):
    y = SLAB * CELL
    box(x0, y, x1 - x0, 16, NAVY)
    box(x0, y, x1 - x0, 2, GOLD)
    box(x0, y + 2, x1 - x0, 1, BRONZE)
    box(x0, y + 3, x1 - x0, 8, CORAL)
    box(x0, y + 3, x1 - x0, 1, ROSE)
    box(x0, y + 10, x1 - x0, 1, DEEP)
    box(x0, y + 11, x1 - x0, 2, BRASS)
    box(x0, y + 13, x1 - x0, 3, STEEL)
    box(x0, y + 15, x1 - x0, 1, INK)
    before = 0
    for x in range(x0 + 2, x1 - 2):
        # O coração batendo na beirada
        now = {20: -1, 21: -2, 22: -1, 24: 2, 25: -3, 26: -4, 27: 1, 28: 3, 29: 1, 32: -1, 33: -2, 34: -1}.get((x - x0) % 44, 0)
        lo, hi = sorted((before, now))
        for v in range(max(-3, lo), min(2, hi) + 1):
            draw.point((x, y + 7 + v), fill=(255, 250, 240))
        before = now

# ---- As paredes de fora, vistas em corte, com a porta no pé
for side, x in ((-1, LEFT * CELL), (1, (RIGHT - 2) * CELL)):
    top, foot = (SLAB + 2) * CELL, 38 * CELL
    box(x, top, 16, foot - top, IVORY)
    out = x if side < 0 else x + 15
    for y in range(top, foot, 8):
        # Tijolo por dentro da parede
        for k in range(3):
            box(x + 4 + (k * 5 + (y // 8 % 2) * 2) % 10, y + 1, 4, 6, (212, 120, 106) if (k + y // 8) % 3 else (226, 138, 120))
        box(x + 3, y, 10, 1, (150, 78, 82))
    for k, c in ((0, INK), (1, CREAM), (2, SHADE)):
        box(out + k * -side, top, 1, foot - top, c)
    inn = x + 15 if side < 0 else x
    for k, c in ((0, SHADE), (1, CREAM), (2, SHADE)):
        box(inn + k * side, top, 1, foot - top, c)
    # A verga da porta
    box(x, foot - 5, 16, 5, INK)
    box(x, foot - 4, 16, 3, BRASS)
    box(x, foot - 4, 16, 1, GOLD)
    # O toldo, com a lâmpada embaixo
    for k in range(26):
        ax = x - 1 - k if side < 0 else x + 16 + k
        h = 8 + k // 4
        c = CORAL if (k // 5) % 2 == 0 else CREAM
        box(ax, foot - 14 + k // 3, 1, h, tone(c, 1.0 if k % 5 else 0.86))
        box(ax, foot - 14 + k // 3, 1, 1, tone(c, 1.12))
        if k % 5 != 4:
            box(ax, foot - 14 + k // 3 + h, 1, 1, tone(c, 0.8))
    lx = x - 12 if side < 0 else x + 25
    box(lx, foot - 1, 4, 3, INK)
    box(lx, foot + 1, 4, 2, GOLD)
    lamp(lx, foot + 1, 4, 2, (255, 206, 130))

# ---- O letreiro: um coração de neon em cima do telhado, com a linha do batimento
hx, hy = CX, 36
for x in (hx - 20, hx + 17):
    box(x, 44, 3, 27, INK)
    box(x + 1, 44, 1, 27, STEEL)
for k in range(4):
    draw.line((hx - 18, 50 + k * 6, hx + 18, 54 + k * 6), fill=NAVY)
u, v = (xx + 0.5 - hx) / 27.0, -(yy + 0.5 - hy - 2) / 27.0
def core(s):
    return ((u / s) ** 2 + (v / s) ** 2 - 1) ** 3 - (u / s) ** 2 * (v / s) ** 3
paint(core(1.20) < 0, NAVY)
paint(core(1.13) < 0, tone(NAVY, 0.62))
tube = (core(1.04) < 0) & (core(0.90) > 0)
paint(tube, CORAL)
paint((core(1.0) < 0) & (core(0.94) > 0), (255, 206, 200))
g = np.asarray(light).astype(np.float32).copy()
g[tube] = (255, 96, 116)
inner = (core(0.74) < 0) & (core(0.66) > 0)
paint(inner, DEEP)
light.paste(Image.fromarray(np.clip(g, 0, 255).astype(np.uint8)))
shine = ImageDraw.Draw(light)
beat = [(-66, 0), (-24, 0), (-19, -4), (-15, 0), (-10, 0), (-6, 6), (0, -17), (6, 11), (10, 0), (15, 0), (19, -5), (24, 0), (66, 0)]
pts = [(hx + x, hy + 2 + y) for x, y in beat]
draw.line(pts, fill=(40, 96, 104), width=4)
draw.line(pts, fill=MINT, width=2)
shine.line(pts, fill=(110, 236, 196), width=2)
for s in (-1, 1):
    box(hx + s * 66 - 2, hy, 5, 5, BRASS)
    box(hx + s * 66 - 2, hy, 5, 1, GOLD)
    box(hx + s * 58 - 1, hy + 4, 2, 43, NAVY)
    box(hx + s * 58 - 1, hy + 4, 1, 43, STEEL)

# ---- Em cima das alas: um terraço com plantas
def plant(x, y, size, seed, tall=0):
    r = np.random.default_rng(seed)
    for k in range(int(size * size * 0.9)):
        a, d = r.uniform(0, 2 * math.pi), size * math.sqrt(r.random())
        px, py = int(x + math.cos(a) * d), int(y - size * 0.8 - tall + math.sin(a) * d * 0.82)
        up = -math.sin(a) * d - math.cos(a) * d * 0.4
        box(px, py, 2, 2, LEAF if up > size * 0.35 else MOSS if up > -size * 0.3 else FERN)
        if up > size * 0.5 and r.random() < 0.3:
            draw.point((px, py), fill=(168, 226, 142))


def pot(x, y, w, h, c=CORAL):
    box(x - w // 2, y - h, w, h, tone(c, 0.86))
    box(x - w // 2, y - h, w, 2, tone(c, 1.15))
    box(x - w // 2, y - h, 1, h, tone(c, 1.05))
    box(x + w // 2 - 1, y - h, 1, h, tone(c, 0.6))


roof = SLAB * CELL
for x0, x1 in ((LEFT * CELL - 6, 24 * CELL - 2), (72 * CELL + 2, RIGHT * CELL + 6)):
    for x in range(x0, x1, 12):
        box(x, roof - 12, 2, 12, NAVY)
        box(x, roof - 12, 1, 12, STEEL)
    box(x0, roof - 13, x1 - x0, 2, BRASS)
    box(x0, roof - 13, x1 - x0, 1, GOLD)
    box(x0, roof - 6, x1 - x0, 1, STEEL)
for x, s in ((124, 8), (146, 6), (168, 9), (606, 8), (642, 7)):
    plant(x, roof - 6, s, x)
    pot(x, roof, 12, 7)
frame(616, roof - 18, 18, 18, (206, 204, 220))  # O ar-condicionado
draw.ellipse((619, roof - 15, 630, roof - 4), fill=(92, 94, 128))
draw.ellipse((622, roof - 12, 627, roof - 7), fill=(156, 158, 190))
draw.line((180, roof - 26, 180, roof), fill=STEEL)
draw.pieslice((170, roof - 34, 188, roof - 18), 200, 380, fill=SKY)  # A antena
draw.line((179, roof - 30, 184, roof - 36), fill=INK)
lamp(184, roof - 37, 2, 2, (255, 90, 110))
box(184, roof - 37, 2, 2, ROSE)

# ---- A calçada da esquerda: poste, árvore, banco e caixa de correio
def lamppost(x, top):
    box(x - 3, G - 4, 8, 4, INK)
    box(x - 2, G - 4, 6, 1, STEEL)
    box(x, top, 3, G - top - 4, NAVY)
    box(x, top, 1, G - top - 4, SKY)
    box(x - 1, top + 40, 5, 2, BRASS)
    # O braço faz a curva por cima e a lâmpada fica pendurada nele
    for k in range(21):
        t = math.pi * k / 20
        ax, ay = x - 7 + 8 * math.cos(t), top + 1 - 9 * math.sin(t)
        box(int(ax), int(ay), 2, 2, NAVY)
        draw.point((int(ax), int(ay)), fill=SKY)
    box(x - 15, top + 1, 2, 3, NAVY)
    box(x - 19, top + 3, 10, 2, INK)
    box(x - 18, top + 5, 8, 7, (255, 238, 184))
    box(x - 17, top + 6, 6, 5, (255, 253, 232))
    box(x - 18, top + 12, 8, 1, INK)
    lamp(x - 18, top + 5, 8, 7, (255, 200, 118))


lamppost(26, 250)
plant(58, G - 26, 17, 5, 8)
box(56, G - 44, 4, 40, (112, 76, 66))
box(56, G - 44, 1, 40, (150, 108, 84))
draw.line((58, G - 40, 50, G - 48), fill=(112, 76, 66), width=2)
draw.line((58, G - 38, 67, G - 47), fill=(112, 76, 66), width=2)
plant(58, G - 38, 15, 6, 8)
box(44, G - 6, 30, 6, (150, 140, 166))
box(44, G - 6, 30, 1, (214, 208, 226))
for x in range(46, 74, 4):
    box(x, G - 8, 2, 2, (LEAF, CORAL, MOSS, GOLD)[x // 4 % 4])
# A caixa de correio
box(88, G - 6, 3, 6, INK)
box(96, G - 6, 3, 6, INK)
frame(84, G - 25, 19, 20, CORAL)
box(85, G - 24, 17, 2, ROSE)
box(100, G - 24, 2, 18, DEEP)
box(87, G - 19, 11, 2, INK)
box(88, G - 14, 9, 6, CREAM)
draw.line((88, G - 14, 92, G - 11), fill=SHADE)
draw.line((96, G - 14, 92, G - 11), fill=SHADE)
draw.point((92, G - 10), fill=CORAL)

# ---- A calçada da direita: bicicleta, poste de luz com os fios cortados e uma placa
def wheel(x, y, rr):
    draw.ellipse((x - rr, y - rr, x + rr, y + rr), outline=INK, width=2)
    draw.ellipse((x - rr + 2, y - rr + 2, x + rr - 2, y + rr - 2), outline=STONE)
    draw.point((x, y), fill=GOLD)


wheel(674, G - 9, 8)
wheel(700, G - 9, 8)
for a, b in (((674, G - 9), (684, G - 10)), ((684, G - 10), (680, G - 22)), ((680, G - 22), (696, G - 23)), ((684, G - 10), (696, G - 23)), ((696, G - 23), (700, G - 9)), ((674, G - 9), (680, G - 20))):
    draw.line((*a, *b), fill=TEAL if False else (64, 160, 156), width=2)
box(676, G - 26, 8, 3, INK)
draw.line((696, G - 23, 695, G - 29), fill=INK)
draw.line((695, G - 29, 700, G - 30), fill=INK, width=2)
frame(700, G - 28, 11, 9, (206, 158, 104))  # A cestinha, com flores
for x in (702, 705, 708):
    box(x, G - 31, 2, 3, (ROSE, GOLD, VIOLET)[x % 3])
px = 738
box(px, 196, 6, G - 196, (112, 80, 76))
box(px, 196, 2, G - 196, (150, 112, 96))
box(px + 5, 196, 1, G - 196, (76, 50, 58))
for y in range(214, G, 17):
    box(px, y, 6, 1, (92, 62, 64))
for y, w in ((204, 34), (216, 26)):
    box(px + 3 - w // 2, y, w, 3, (112, 80, 76))
    box(px + 3 - w // 2, y, w, 1, (160, 120, 100))
    for x in (px + 4 - w // 2, px + 1 + w // 2):
        box(x, y - 4, 3, 4, SKY)
        box(x, y - 4, 1, 4, (214, 226, 246))
frame(px - 9, 230, 9, 14, (150, 156, 184))
for y0, x1, y1, sag in ((200, 640, 222, 22), (212, 640, 223, 16)):
    # Os fios que ainda chegam no prédio...
    pts = [(px - 12 + (x1 - px + 12) * t, y0 + (y1 - y0) * t + sag * 4 * t * (1 - t)) for t in np.linspace(0, 1, 30)]
    draw.line(pts, fill=INK)
for y0, n in ((200, 30), (212, 21)):
    # ... e os que acabam no ar
    x, y = px + 18, y0
    for k in range(n):
        draw.point((min(W - 1, int(x)), int(y)), fill=INK)
        x += 0.62 if k < n * 0.7 else 0.1
        y += 0.5 + k * 0.05
    box(min(W - 3, int(x)), int(y), 2, 2, (255, 250, 210))
    lamp(min(W - 3, int(x)), int(y), 2, 2, (190, 240, 255))
box(720, G - 46, 2, 46, STONE)
box(720, G - 46, 1, 46, SKY)
frame(711, G - 58, 20, 14, (70, 110, 190))
box(712, G - 57, 18, 1, (150, 186, 240))
for x, y, w in ((714, G - 53, 6), (714, G - 50, 9)):
    box(x, y, w, 1, CREAM)
draw.polygon([(724, G - 54), (724, G - 48), (728, G - 51)], fill=CREAM)

# ---- Embaixo da terra não fica buraco: a beira de um bloco da costura é da cor da terra em volta
a = np.asarray(img).copy()
part = (a[..., 3] > 0).astype(np.float32).reshape(TH, CELL, TW, CELL).max((1, 3))
near = np.repeat(np.repeat(part, CELL, 0), CELL, 1) > 0
dirt = pick(noise([10, 4], 47) * 0.9 + 0.05, [(112, 78, 58), (130, 92, 66), (146, 104, 74), (158, 114, 82)])
fill = near & (a[..., 3] == 0) & (yy >= G + 16)
a[fill, :3] = dirt[fill]
a[fill, 3] = 255
img.paste(Image.fromarray(a))
draw = ImageDraw.Draw(img)

# ---- O vazio: o salão, as duas alas e as portas
hall = (away < 0) & (yy < CY + 1)
rooms = (yy >= CY) & (yy < G) & (xx >= (LEFT + 2) * CELL) & (xx < (RIGHT - 2) * CELL)
doors = (yy >= 38 * CELL) & (yy < G) & (xx >= LEFT * CELL) & (xx < RIGHT * CELL)
hollow = hall | rooms | doors
a = np.asarray(img).copy()
a[hollow] = 0
g = np.asarray(light).copy()
g[hollow] = 0
picture = a

# ---- O plano
small = lambda m: m.astype(np.float32).reshape(TH, CELL, TW, CELL).mean((1, 3))
full, empty = small(picture[..., 3] > 0), small(hollow)
plan = np.full((TH, TW), " ")
plan[full > 0.02] = "w"
structure = small(ring | ((yy >= G) & earth) | ((yy >= G) & (yy < G + 16)))
solid = structure >= 0.5
solid[FLOOR + 2:] = full[FLOOR + 2:] > 0
solid[SLAB:SLAB + 2, LEFT - 1:27] |= small(~hollow & (yy >= roof))[SLAB:SLAB + 2, LEFT - 1:27] > 0.5
solid[SLAB:SLAB + 2, 69:RIGHT + 1] |= small(~hollow & (yy >= roof))[SLAB:SLAB + 2, 69:RIGHT + 1] > 0.5
solid[SLAB:38, LEFT:LEFT + 2] = solid[SLAB:38, RIGHT - 2:RIGHT] = True
solid[FLOOR:FLOOR + 2] = True
plan[solid & (full > 0.02)] = "#"
plan[(empty >= 0.5) & ~solid] = "."
for x in (72, 75, 78):
    plan[FLOOR - 1, x - 1] = "P"
plan[FLOOR - 1, 47] = "J"
rows = ["".join(r) for r in plan]
with open("Pokerraria/Assets/Structures/PokemonCenter.txt", "w", encoding="utf-8", newline="\n") as f:
    f.write("\n".join(rows) + "\n")

Image.fromarray(picture).save(OUT + "Front.png")


def blur(a, r):
    for _ in range(3):
        for axis in (0, 1):
            p = np.pad(a, [(r + 1, r) if i == axis else (0, 0) for i in range(a.ndim)], mode="edge").cumsum(axis)
            n = a.shape[axis]
            a = (np.take(p, range(2 * r + 1, n + 2 * r + 1), axis) - np.take(p, range(0, n), axis)) / (2 * r + 1)
    return a


# O brilho por cima de cada bloco, só onde tem desenho
g = g.astype(np.float32)
halo = np.clip(blur(g, 3) * 1.5 + g * 0.5, 0, 255)
halo[picture[..., 3] == 0] = 0
halo[halo.max(-1) < 8] = 0
Image.fromarray(halo.astype(np.uint8)).convert("RGBA").save(OUT + "FrontGlow.png")
# A luz que cada bloco dá, a cor dele no mapa e se ele brilha
cells = lambda m: m.reshape(TH, CELL, TW, CELL, -1).mean((1, 3))
give = cells(blur(g, 4)) / 255 * 3.2
body = np.zeros((TH, TW), np.float32)
body[plan == "#"] = 0.30
body[plan == "w"] = 0.16
body[FLOOR + 2:] *= np.linspace(1.25, 0.7, TH - FLOOR - 2)[:, None]
give += body[..., None] * np.array((1.0, 0.94, 0.92), np.float32)
kind = np.zeros((TH, TW), np.uint8)
kind[solid] = 1
kind[:SLAB + 2][solid[:SLAB + 2]] = 2
kind[FLOOR + 2:] = 3
kind[FLOOR:FLOOR + 2] = 0
kind[plan == "w"] = 4
kind[(kind == 4) & (np.arange(TH)[:, None] > 0) & (cells(g)[..., 0] > 60)] = 2
out = np.zeros((TH * 2, TW, 4), np.uint8)
out[:TH, :, :3] = np.clip(give, 0, 1) * 255
out[TH:, :, 0] = kind
out[TH:, :, 1] = np.where(cells(halo).max(-1) > 0, 255, 0)
out[..., 3] = 255
Image.fromarray(out).save(OUT + "FrontCells.png")
print("\n".join(rows))
if "--ver" in sys.argv:
    sky = np.array((116, 170, 232), np.float32) * (0.72 + 0.34 * yy / H)[..., None]
    sky[yy >= G] = (96, 66, 50)
    view = np.where(hollow[..., None], np.array((40, 36, 66)), sky)
    on = picture[..., 3:] > 0
    view = np.where(on, picture[..., :3], view)
    view = np.clip(view + halo * 0.6, 0, 255)
    night = np.clip(np.where(on, picture[..., :3] * 0.32, view * 0.22) + halo, 0, 255)
    both = np.concatenate([view, night], 0)
    Image.fromarray(both.astype(np.uint8)).resize((W * 2, H * 4), 0).save("/tmp/w/centro_fora.png")
