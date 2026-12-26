"""Pinta a pedra das profundezas do Ginásio do Brock: um quadro só, de 275x46 blocos, por cima do plano de plan_depths.py.

É um cemitério de gigantes: uma espinha corre por cima do abismo, com as costelas descendo dos dois lados, um crânio de
chifres dorme embaixo da ladeira, conchas enormes estão presas na rocha, e outra espinha acompanha a corrida até a boca do
salão. Nenhum deles existe em jogo nenhum.

Cada bloco mostra o seu pedaço pelo lugar em que está (Content/Tiles/Gym/GymBlocks.cs), em pixels de arte: 8 por bloco, o
dobro no mundo. O que é vazio no plano fica transparente: atrás dele aparece o cenário 3D (Content/Depth/BrockCaves.cs).

Rodar da raiz do repo, depois de draw_stone.py e plan_depths.py: python3 tools/gym/draw_depths.py
Grava em Pokerraria/Assets/Gym: Depths.png, DepthsGlow.png e DepthsCells.png (iguais aos do quadro do salão).
"""
import sys

import numpy as np
from PIL import Image

from rock import AMBER, BLOCK, BRICKS, CELL, CYAN, IVORY, MOSS, OUT, ROCK, Rock, SHAFT, SLABS, VIOLET, bezier, blur, spline

plan = np.array([list(r) for r in open("Pokerraria/Assets/Structures/BrockDepths.txt", encoding="utf-8").read().split("\n") if r])
TH, TW = plan.shape
g = Rock(TW, TH)
W, H, xx, yy = g.w, g.h, g.xx, g.yy
big = lambda m: np.repeat(np.repeat(m, CELL, 0), CELL, 1)
stone = big(np.isin(plan, list("#ogc<>b")))
T = CELL

# ---- A rocha
lumps = g.noise([90, 44, 20], 3)
g.high[:] = 4 + 9 * lumps + 5 * g.rough
g.color[:] = g.sheet(ROCK) * np.array((0.80, 0.74, 0.84), np.float32) * (0.72 + 0.5 * lumps)[..., None]
layer = np.sin((yy + 26 * g.noise([120, 60], 8) + xx * 0.05) * 0.24)
g.color *= (1 + 0.08 * layer)[..., None]
# Musgo onde a água desce, perto da corda e das costelas
damp = np.clip(g.noise([60, 26], 33) * 2.4 - 1.25, 0, 1) * np.clip(1.4 - np.abs(xx / T - 36) / 46, 0, 1)
g.color[:] = g.color * (1 - damp[..., None]) + g.sheet(MOSS) * np.array((0.74, 0.82, 0.76), np.float32) * damp[..., None]
# Rocha queimada perto da lava
burnt = np.clip(1.5 - np.hypot((xx / T - 244) / 22, (yy / T - 44) / 9), 0, 1)
g.color *= (1 - burnt[..., None] * np.array((0.30, 0.50, 0.62), np.float32))

# Distância até o vazio, em pixels: perto dele a pedra é trabalhada em alguns lugares
gone = ~stone & ~big(plan == "^")
near = np.full((H, W), 99.0, np.float32)
grown = gone.copy()
for d in range(1, 34):
    p = np.pad(grown, 1)
    grown = grown | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    near[grown & (near > 90) & ~gone] = d
near[gone] = 0

# ---- A alvenaria antiga: a escadaria (4), a sala das alavancas (5) e a boca (7)
old = np.interp(xx / T, [108, 113, 184, 189, 256, 262], [0, 1, 1, 0, 0, 0.9]) * (1 - np.clip((near - 9) / 22, 0, 1))
laid = g.sheet(BRICKS) * np.array((0.88, 0.79, 0.86), np.float32)
rows = (yy // 16).astype(int)
cols = ((xx - (rows % 2) * 16) // 32).astype(int)
pick = np.random.default_rng(9).random((64, 128))[rows % 64, cols % 128]
seam = np.minimum(np.minimum((xx - (rows % 2) * 16) % 32, 31 - (xx - (rows % 2) * 16) % 32), np.minimum(yy % 16, 15 - yy % 16))
g.band(stone & (pick < old), (15 + 2.4 * np.minimum(seam, 2) + 3 * pick).astype(np.float32), laid)

# ---- Os gigantes
# A espinha de cima do abismo, com as costelas abraçando ele
g.spine([(88, 60), (120, 26), (190, 17), (420, 15), (560, 20), (640, 40), (700, 66)], 3, 1.15, 92, (0.6, 0.5), down=True, up=False)
g.spine([(236, 372), (330, 356), (470, 356), (560, 372)], 4, 0.8, 30, (0.4, 0.4), down=False)
# As conchas
g.spiral(716, 292, 40, 0.6, 15)
g.spiral(804, 246, 21, 2.2, 14)
g.spiral(632, 296, 15, 1.1, 14)
g.spiral(1300, 330, 17, 0.2, 14)
g.spiral(1530, 318, 9, 0.9, 14)
g.spiral(60, 306, 22, 1.9, 14)
g.spiral(148, 336, 12, 0.3, 14)


def horned(cx, cy, s, flip=1):
    """Um crânio de chifres, de lado, deitado na rocha."""
    at = lambda pts: [(cx + flip * x * s, cy + y * s) for x, y in pts]
    # Os chifres, para trás e para cima
    for (a, b, c), w in ((((-20, -20), (-62, -52), (-96, -14)), 7.0), (((-26, -12), (-58, -24), (-78, 4)), 5.0)):
        line = bezier(*at([a, b, c]), 22)
        g.tube(line, np.linspace(w * s, 1.0, len(line)), 20, 0.86)
        for i in range(2, len(line) - 4, 3):
            way = line[i + 1] - line[i]
            side = np.array((-way[1], way[0])) / max(1e-3, np.hypot(*way))
            k = np.linspace(w * s, 1.0, len(line))[i]
            g.suture([line[i] - side * k * 0.8, line[i] + side * k * 0.8], 0.66)
    g.plate(spline(at([(-34, -6), (-26, -26), (-6, -32), (16, -27), (34, -14), (58, -6), (72, 4), (74, 14), (60, 19), (34, 18), (8, 22), (-14, 24), (-30, 14)])), 23, 14, 9 * s)
    # A mandíbula, caída
    g.plate(spline(at([(-26, 26), (-8, 30), (20, 31), (52, 26), (68, 25), (66, 34), (40, 42), (6, 44), (-22, 38)])), 21, 9, 6 * s, 0.9)
    line = bezier(*at([(-22, -18), (6, -30), (36, -10)]), 14)
    g.tube(line, np.linspace(5 * s, 2 * s, 14), 32, 1.1, 0.8)
    g.hole(*at([(6, -8)])[0], 9.5 * s, 7.5 * s, 24, flip * 0.2)
    g.hole(*at([(-16, 4)])[0], 4.5 * s, 7 * s, 16, 0.2)
    g.hole(*at([(54, 3)])[0], 5 * s, 3.2 * s, 15, flip * 0.4)
    g.suture(at([(28, -14), (24, 0), (32, 12)]))
    g.suture(at([(-6, -28), (-10, -12)]))
    for i, x in enumerate(np.linspace(-6, 66, 11)):
        base = np.interp(x, [-6, 30, 66], [21, 18, 17])
        long_ = 8 + (i * 7 % 5)
        g.plate(at([(x - 3, base - 4), (x + 3, base - 4), (x + 1.5, base + long_ * 0.5), (x - 0.5, base + long_)]), 30, 7, 2.6, 1.14)
    return at([(6, -8)])[0]


sockets = [horned(980, 266, 1.25), horned(1120, 330, 0.5, -1)]
# Garras e pontas perdidas
for (a, b, c), w in ((((880, 330), (900, 296), (936, 300)), 6), (((866, 342), (880, 312), (908, 318)), 5), (((1180, 262), (1206, 238), (1240, 250)), 6), (((1400, 330), (1424, 318), (1452, 330)), 4), (((2100, 330), (2126, 300), (2166, 306)), 7), (((2128, 346), (2146, 322), (2180, 326)), 5)):
    line = bezier(a, b, c)
    g.tube(line, np.linspace(w, 0.8, len(line)), 18, 0.94)
# A espinha que acompanha a corrida, por cima
g.spine([(1500, 70), (1560, 52), (1700, 44), (1860, 52), (2000, 40), (2120, 70), (2190, 118)], 7, 1.3, 50, (0.45, 0.8), down=True, up=True)
# E os ossos embaixo da lava, na borda
g.spine([(1560, 356), (1700, 358), (1840, 356)], 8, 0.6, 14, (0.4, 0.4), down=False)

# ---- Cristais, que são a luz de quem não trouxe tocha: sempre na pedra, na beira do vazio
for tx, ty, size, seed, up, tint in (
        (19.5, 20.2, 12, 1, -2.3, CYAN), (11, 6, 11, 2, 1.4, CYAN), (6, 29.6, 12, 3, -1.4, CYAN), (22, 30, 15, 4, -1.5, CYAN), (23.2, 11, 12, 5, 0.4, CYAN), (66, 26, 14, 6, -1.7, CYAN), (74, 10.4, 13, 7, 2.8, VIOLET),
        (28.6, 33.6, 13, 8, 0.0, CYAN), (65.6, 31, 13, 9, 3.2, CYAN), (77, 30, 13, 10, 0.1, VIOLET), (87.6, 32.4, 14, 11, -1.3, VIOLET), (103, 24.6, 13, 12, 3.1, VIOLET), (107, 16.4, 12, 13, -1.6, VIOLET), (112.5, 2.6, 11, 14, 1.6, VIOLET),
        (128, 21, 12, 15, -1.0, AMBER), (143, 33, 14, 16, 0.2, VIOLET), (153.6, 34, 12, 17, 3.2, VIOLET), (159.5, 20, 12, 18, 0.3, VIOLET), (186.6, 20.6, 13, 19, 0.5, VIOLET), (166, 36, 12, 20, 0.0, CYAN),
        (190, 32.6, 14, 21, 0.1, VIOLET), (259.6, 34, 14, 22, 3.1, AMBER), (205, 14, 13, 23, 1.5, VIOLET), (222, 13, 12, 24, 1.7, VIOLET), (240, 14, 12, 25, 1.4, AMBER), (262, 14.6, 13, 26, 2.0, VIOLET), (266, 30, 14, 27, -1.5, VIOLET)):
    g.crystals(tx * T, ty * T, size, seed, up, tint)
for i, (ex, ey) in enumerate(sockets):
    for k in range(3):
        g.crystals(ex - 3 + k * 3, ey + 5, 8 - 3 * i, 40 + i * 5 + k, -1.5 + (k - 1) * 0.35, VIOLET)

# ---- A beira onde se pisa: gasta e clara; na escadaria e na boca, lajes de verdade
above = np.zeros_like(stone)
above[T:] = ~stone[:-T] & ~big(plan == "^")[:-T]
top = stone & above
deep = yy % T
g.band(top & (deep < 2), g.high + 6, np.clip(g.color * 1.32 + 8, 0, 255))
g.band(top & (deep >= 2) & (deep < 3), g.high - 2, g.color * 0.72)
paved = top & (old > 0.5)
slab_x = (xx + 9 * ((xx // 37).astype(int) % 2)) % 37
face = g.sheet(SLABS, 17, 9) * np.array((1.0, 0.88, 0.88), np.float32)
g.band(paved, 25, face * 0.94)
g.band(paved & (slab_x < 1), 21, face * 0.42)
g.band(paved & (deep < 2), 28, face * 1.14 + 6)
g.band(paved & (deep >= 2) & (deep < 3), 24, face * 0.62)

alpha = stone.copy()
shape = lambda c: big(plan == c)


def cells(*what):
    for y, x in zip(*np.nonzero(np.isin(plan, what))):
        yield int(x), int(y)


# ---- O sopro: três bocas redondas de pedra talhada, com o escuro lá dentro
for x, y in cells("o"):
    if plan[y, x - 1] == "o":
        continue
    x0, y0, x1 = x * T, y * T, (x + 3) * T
    ring = (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y0 + T * 2)
    g.band(ring & stone, 26, g.sheet(BLOCK) * np.array((1.02, 0.84, 0.78), np.float32) * 0.9)
    for k in range(3):
        cx = x0 + 4 + k * 8
        d = np.hypot((xx + 0.5 - cx) / 3.1, (yy + 0.5 - y0 - 2) / 3.6)
        hot = ring & (d < 1)
        g.band(hot, 6, np.array((40, 26, 34), np.float32))
        g.glow[hot & (d < 0.7)] = AMBER * 0.42
    g.band(ring & stone & (yy >= y0 + 7) & (yy < y0 + 9), 29, np.array((172, 118, 74), np.float32))

# ---- As costelas soltas e o chão que cai: cada um só nos seus blocos
ribs = shape("r") | shape("p")
g.high[ribs] = 0
for x, y in cells("r", "p"):
    if plan[y, x - 1] == plan[y, x]:
        continue
    n = 1
    while plan[y, x + n] == plan[y, x]:
        n += 1
    x0, x1, y0 = x * T, (x + n) * T, y * T
    line = bezier((x0 + 2, y0 + 4.6), ((x0 + x1) / 2, y0 + 2.4), (x1 - 2, y0 + 4.6), 18)
    before = g.bone.copy()
    g.bone[:] = False
    g.tube(line, np.interp(np.linspace(0, 1, 18), [0, 0.12, 0.5, 0.88, 1], [3.4, 2.6, 2.9, 2.6, 3.4]), 26, 1.06, buried=0)
    alpha |= g.bone & ribs
    g.bone |= before
    g.suture([(x0 + n * 3, y0 + 2), (x0 + n * 3.4, y0 + 7)])
    g.suture([(x0 + n * 5.4, y0 + 2), (x0 + n * 5, y0 + 7)])
loose = shape("f")
if loose.any():
    g.band(loose, 22 + 3 * g.rough, face * 0.86)
    g.band(loose & (deep < 2), 27, face * 1.1 + 4)
    q = np.random.default_rng(77)
    for x, y in cells("f"):
        x0, y0 = x * T, y * T
        g.suture([(x0 + q.integers(0, 8), y0), (x0 + q.integers(0, 8), y0 + 3), (x0 + q.integers(0, 8), y0 + 7)], 0.3)
        if q.random() < 0.5:
            g.suture([(x0, y0 + 4 + q.integers(-1, 2)), (x0 + 7, y0 + 4 + q.integers(-1, 2))], 0.4)
        g.band((xx >= x0) & (xx < x0 + 1) & (yy >= y0) & (yy < y0 + T), 16, face * 0.36)
    bottom = np.repeat(np.random.default_rng(5).choice([7, 7, 7, 6, 7, 5], W // 3 + 1), 3)[:W]
    alpha |= loose & (deep <= bottom[xx.astype(int)])

# ---- Os dentes: dois por bloco, saindo da pedra que estiver do lado
q = np.random.default_rng(31)
is_rock = np.isin(plan, list("#ogc<>b"))
fang = np.array((226, 206, 176), np.float32)
g.high[shape("^")] = 0
for x, y in cells("^"):
    if y + 1 < TH and is_rock[y + 1, x]:
        root, tip, across = (y + 1) * T, y * T - 1, True
    elif plan[y - 1, x] == "^" or is_rock[y - 1, x]:
        # No teto eles têm dois blocos de altura
        first = y if is_rock[y - 1, x] else y - 1
        if first != y:
            continue
        long_ = 2 if y + 1 < TH and plan[y + 1, x] == "^" else 1
        root, tip, across = y * T, (y + long_) * T, True
    else:
        root, tip, across = (x + 1) * T if is_rock[y, x + 1] else x * T, x * T if is_rock[y, x + 1] else (x + 1) * T, False
    for k in range(2):
        c = (x if across else y) * T + 2 + 4 * k
        end = tip + (root - tip) * q.uniform(0, 0.24)
        wide = 2.6
        pts = [(c - wide, root), (c + wide, root), (c + 0.8 + q.uniform(-1, 1), end)]
        at, ins, d = g.inside([(a, b) if across else (b, a) for a, b in pts])
        ins &= shape("^")[at]
        g.high[at][ins] = 20 + 3 * np.minimum(d[ins], 3)
        far = np.abs((yy if across else xx)[at] - root) / max(1.0, abs(root - end))
        g.color[at][ins] = (fang * (0.74 + 0.42 * far)[..., None])[ins]
        alpha[at] |= ins

# ---- O portão da sala das alavancas: uma laje com um olho fechado
for x, y in cells("g"):
    if plan[y - 1, x] == "g" or plan[y, x - 1] == "g":
        continue
    x0, y0, x1, y1 = x * T, y * T, (x + 2) * T, (y + 5) * T
    door = (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)
    g.band(door, 26, g.sheet(SLABS, 60, 11) * np.array((0.86, 0.78, 0.92), np.float32))
    edge = door & ((xx < x0 + 2) | (xx >= x1 - 2) | (yy < y0 + 2) | (yy >= y1 - 2))
    g.band(edge, 30, np.array((172, 118, 74), np.float32))
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2 - 3
    lid = door & (np.abs(yy + 0.5 - cy - 3 * np.sqrt(np.clip(1 - ((xx + 0.5 - cx) / 5.5) ** 2, 0, 1))) < 1) & (np.abs(xx + 0.5 - cx) < 5.6)
    g.band(lid, 20, np.array((236, 190, 110), np.float32))
    g.glow[lid] = AMBER * 0.5
    for k in (-1, 0, 1):
        lash = door & (np.abs(xx + 0.5 - cx - k * 3.4) < 0.6) & (yy >= cy + 4 - abs(k)) & (yy < cy + 7 - abs(k))
        g.band(lash, 20, np.array((226, 170, 96), np.float32))

# ---- As bocas dos dardos: um buraco redondo com a beira de cobre
for x, y in cells("<", ">"):
    d = np.hypot(xx + 0.5 - x * T - 4, yy + 0.5 - y * T - 4)
    g.band(d < 4.6, 27, np.array((172, 118, 74), np.float32))
    g.band(d < 2.8, 4, np.array((24, 18, 28), np.float32))

g.high[~alpha] = 0
g.glow[~alpha] = 0
lit = g.lit()
shade_free = np.where(alpha[..., None], lit, 0)
Image.fromarray(np.dstack([shade_free, np.where(alpha, 255, 0)]).astype(np.uint8)).save(OUT + "Depths.png", optimize=True)
halo = g.halo()
halo[~alpha] = 0
Image.fromarray(halo.astype(np.uint8)).convert("RGBA").save(OUT + "DepthsGlow.png", optimize=True)

# ---- Por bloco: a luz que ele dá e a cor dele no mapa
give = g.small(blur(g.glow, 3)) / 255 * 4.4
bony = g.small((g.bone & alpha & (g.high > 14)).astype(np.float32))[..., 0]
give += bony[..., None] * np.array((0.30, 0.25, 0.25), np.float32)
# O que pode cair ou machucar se vê até no escuro
give[np.isin(plan, list("f"))] = np.maximum(give[np.isin(plan, list("f"))], (0.26, 0.21, 0.20))
give[np.isin(plan, list("^rp"))] = np.maximum(give[np.isin(plan, list("^rp"))], (0.36, 0.30, 0.29))
kind = np.zeros((TH, TW), np.uint8)
kind[g.small((old > 0.5).astype(np.float32))[..., 0] > 0.5] = 1
kind[np.isin(plan, list("rpf"))] = 3
kind[(bony > 0.36) | (plan == "^")] = 2
kind[g.small(g.glow)[..., 2] > 90] = 4
out = np.zeros((TH * 2, TW, 4), np.uint8)
out[:TH, :, :3] = np.clip(give, 0, 1) * 255
out[TH:, :, 0] = kind
out[TH:, :, 1] = np.where(g.small(halo).max(-1) > 0, 255, 0)
out[..., 3] = 255
Image.fromarray(out).save(OUT + "DepthsCells.png")
print("Depths.png", W, "x", H)

if "--ver" in sys.argv:
    view = lit * np.clip(0.55 + np.clip(1 - near / 60, 0, 1) * 0.6, 0, 1.1)[..., None] + halo
    view = np.where(alpha[..., None], view, np.array((34, 28, 46)))
    Image.fromarray(np.clip(view, 0, 255).astype(np.uint8)).resize((W * 2, H * 2), Image.NEAREST).save("/tmp/cavernas.png")
