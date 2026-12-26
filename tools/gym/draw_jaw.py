"""Pinta a entrada do Ginásio do Brock na superfície: o crânio de um gigante saindo da colina, de boca aberta. É por ela que
se entra: quem escavou escorou a mandíbula com madeira, e a corda desce pela garganta.

O quadro tem 64x19 blocos, com 8 pixels de arte por bloco (o dobro no mundo), igual ao das cavernas (draw_depths.py). Grava
também o plano, uma letra por bloco, que Content/WorldGeneration/BrockDigSite.cs constrói:

    #  pedra e osso (sólido)      w  só desenho, como parede: a ponta de um chifre, a beira da colina
    .  dentro, com o cenário 3D atrás (Content/Depth/BrockJaw.cs)       |  corda       *  lampião
    s  placa        C  barril        =  trilho       _  caminho livre até a boca       (espaço)  céu

Rodar da raiz do repo, depois de draw_stone.py: PYTHONPATH=tools/gym python3 tools/gym/draw_jaw.py
Grava Pokerraria/Assets/Gym/Jaw.png, JawGlow.png, JawCells.png e Pokerraria/Assets/Structures/BrockJaw.txt.
"""
import sys

import numpy as np
from PIL import Image

from rock import AMBER, BLOCK, CELL, CYAN, IVORY, MOSS, OUT, ROCK, Rock, VIOLET, bezier, blur, spline

TW, TH = 64, 19
ROPE = 44  # A coluna da corda
g = Rock(TW, TH)
W, H, xx, yy = g.w, g.h, g.xx, g.yy
GROUND = 144  # A linha do chão, em pixels
ROOF = 112  # O teto da boca

# ---- A colina: a rocha de sempre, em camadas
hill = [(118, 150), (126, 112), (140, 66), (158, 40), (176, 22), (206, 10), (244, 5), (292, 8), (330, 4), (362, 16), (396, 24), (424, 46), (446, 58), (462, 84), (480, 96), (492, 120), (504, 132), (511, 150)]
at, ins, d = g.inside(hill)
body = np.zeros((H, W), bool)
body[at] = ins
edge = np.zeros((H, W), np.float32)
edge[at] = np.where(ins, d, 0)
lumps = g.noise([60, 30, 14], 3)
rough_edge = edge + 7 * (g.noise([16, 8], 12) - 0.62)
rock = body & (rough_edge > 0.5)
g.high[:] = 0
stone = g.sheet(ROCK, 30, 60) * np.array((0.86, 0.80, 0.88), np.float32) * (0.72 + 0.5 * lumps)[..., None]
layer = np.sin((yy * 1.0 + 20 * g.noise([90, 40], 8) + xx * 0.16) * 0.30)
stone *= (1 + 0.10 * layer)[..., None]
damp = np.clip(g.noise([50, 22], 33) * 2.6 - 1.15, 0, 1) * np.clip((yy - 10) / 70, 0, 1)
stone = stone * (1 - damp[..., None] * 0.8) + g.sheet(MOSS) * np.array((0.78, 0.90, 0.78), np.float32) * (damp * 0.8)[..., None]
g.band(rock, (4 + 10 * lumps + 5 * g.rough + np.minimum(edge, 14) * 0.8).astype(np.float32), stone)
# O chão embaixo de tudo
floor = (yy >= GROUND) & (xx >= 20) & (xx < 508)
g.band(floor, 16 + 4 * g.rough, stone * 0.92)
g.band(floor & (yy < GROUND + 2), 24, np.clip(stone * 1.25 + 8, 0, 255))

# ---- O crânio. Os chifres primeiro, deitados na colina
def horn(a, b, c, w, lift, tone=0.9):
    line = bezier(a, b, c, 34)
    k = np.linspace(w, 1.2, len(line))
    g.tube(line, k, lift, tone, buried=1)
    for i in range(2, len(line) - 5, 2):
        x, y = int(line[i][0]), int(line[i][1])
        if not g.bone[min(H - 1, y), min(W - 1, x)]:
            continue  # Aqui a pedra ainda cobre ele
        way = line[i + 1] - line[i]
        side = np.array((-way[1], way[0])) / max(1e-3, np.hypot(*way))
        g.suture([line[i] - side * k[i] * 0.85, line[i] + side * k[i] * 0.85], 0.66)


horn((246, 40), (330, 6), (424, 58), 13, 16)
horn((262, 66), (330, 58), (376, 98), 8.5, 14, 0.8)
skull = [(30, 98), (34, 84), (50, 72), (76, 64), (104, 54), (130, 38), (158, 25), (190, 18), (222, 22), (248, 36), (264, 58), (270, 84), (262, 104), (240, 111), (196, 110), (150, 111), (100, 110), (60, 113), (38, 111)]
g.plate(spline(skull), 22, 16, 12)
# O osso da testa por cima do olho, a bochecha e o focinho
g.tube(bezier((132, 58), (176, 26), (226, 50), 20), np.concatenate([np.linspace(4, 9, 10), np.linspace(9, 5, 10)]), 32, 1.1, 0.8, buried=0)
g.tube(bezier((104, 92), (170, 104), (246, 90), 20), np.concatenate([np.linspace(2, 6, 10), np.linspace(6, 4, 10)]), 30, 1.02, 0.8, buried=0)
g.tube(bezier((36, 92), (70, 78), (118, 72), 16), np.linspace(3, 4, 16), 31, 1.06, 0.8, buried=0)
# A gengiva: de onde saem os dentes
g.tube([(38, 108), (100, 106), (170, 107), (232, 108)], [4.4, 5, 5, 4], 30, 0.94, 0.8, buried=0)
g.band((yy >= 103) & (yy < ROOF) & (xx >= 40) & (xx < 262) & (g.high < 12), 24, IVORY * 0.72)
# Manchas do tempo, e o osso mais escuro perto da terra
stain = np.clip(g.noise([44, 20, 9], 51) * 2.2 - 0.95, 0, 1) * 0.42 + np.clip((yy - 60) / 60, 0, 1) * 0.16
g.color[g.bone] *= (1 - stain[g.bone][..., None] * np.array((0.55, 0.70, 0.85), np.float32))
g.hole(62, 86, 8, 5, 18, 0.4)
g.hole(236, 74, 7, 11, 16, 0.2)
for line in (((150, 34), (142, 52), (148, 70), (138, 90)), ((206, 20), (212, 34), (204, 44)), ((92, 62), (98, 78), (90, 92)), ((250, 48), (238, 58), (246, 66))):
    g.suture(line)
EYE = (182, 67, 24, 21)  # Aqui se vê lá dentro
ex, ey, rx, ry = EYE
turned = np.hypot((xx + 0.5 - ex) / rx, (yy + 0.5 - ey) / ry) + 0.07 * (g.noise([9], 40) - 0.5)
socket = turned < 1
rim = (turned >= 1) & (turned < 1.2)
g.high[rim] += 5
g.color[rim] *= 1.08
# Pedra quebrada que ainda segura o crânio
for cx, cy, r in ((286, 100, 20), (300, 124, 26), (274, 126, 14), (330, 112, 18)):
    a = np.linspace(0, 2 * np.pi, 9)[:-1]
    q = np.random.default_rng(int(cx))
    pts = [(cx + np.cos(t) * r * q.uniform(0.8, 1.15), cy + np.sin(t) * r * q.uniform(0.7, 1.0)) for t in a]
    where, inn, dd = g.inside(pts)
    h = 26 + 7 * (1 - np.exp(-dd / 5))
    on = inn & (h > g.high[where])
    g.high[where][on] = h[on]
    g.color[where][on] = (stone[where] * 1.12)[on]
    g.bone[where][on] = False
# A mandíbula de baixo: o chão da boca, com a ponta para cima
g.plate(spline([(23, 147), (25, 136), (36, 138), (60, 144), (150, 145), (262, 145), (262, 152), (20, 152)]), 25, 7, 4, 0.92)

# ---- Cristais que cresceram nele
for cx, cy, size, seed, up, tint in ((228, 12, 11, 2, -1.2, CYAN), (296, 46, 15, 3, -0.9, VIOLET), (352, 26, 12, 4, -1.3, VIOLET), (410, 92, 14, 5, -0.5, CYAN), (446, 118, 12, 6, -0.7, VIOLET), (120, 62, 8, 7, -2.0, CYAN)):
    g.crystals(cx, cy, size, seed, up, tint)

# ---- O vazio: a boca, a garganta com a corda e a órbita
mouth = (yy >= ROOF) & (yy < GROUND) & (xx >= 40) & (xx < (ROPE + 3) * CELL)
throat = (xx >= (ROPE - 1) * CELL) & (xx < (ROPE + 2) * CELL) & (yy >= ROOF)
open_ = mouth | throat | socket
drawn = g.high > 0.5
# Os dentes de cima, que passam na frente da boca só na entrada: os outros são do cenário
outside = (yy >= ROOF) & (yy < GROUND) & (xx < 40)
drawn &= ~open_
fang = np.array((236, 218, 186), np.float32)
for cx, long_, wide in ((34, 17, 4.6),):
    where, inn, dd = g.inside([(cx - wide, ROOF - 3), (cx + wide, ROOF - 3), (cx - 2, ROOF + long_)])
    g.high[where][inn] = 32 + 3 * np.minimum(dd[inn], 3)
    g.color[where][inn] = (fang * (0.80 + 0.3 * (yy[where] - ROOF)[..., None] / long_))[inn]
    drawn[where] |= inn
for cx, long_, wide in ((26, 11, 3.6), (37, 9, 3.0)):
    where, inn, dd = g.inside([(cx - wide, GROUND + 1), (cx + wide, GROUND + 1), (cx + 1, GROUND - long_)])
    g.high[where][inn] = 32 + 3 * np.minimum(dd[inn], 3)
    g.color[where][inn] = (fang * (0.80 + 0.3 * (GROUND - yy[where])[..., None] / long_))[inn]
    drawn[where] |= inn

# ---- O plano: o que é sólido, o que é só desenho
big = lambda m: np.repeat(np.repeat(m, CELL, 0), CELL, 1)
full = g.small(drawn.astype(np.float32))[..., 0]
plan = np.full((TH, TW), " ")
plan[(full > 0.02)] = "w"
plan[(full >= 0.5)] = "#"
hollow = g.small(open_.astype(np.float32))[..., 0]
plan[(hollow > 0.55) & (full < 0.45)] = "."
# Nada sólido boiando sozinho, e a boca sempre com quatro blocos de altura
plan[14:18, 5:ROPE + 3] = "."
plan[14:18, 0:5] = np.where(plan[14:18, 0:5] == "#", "w", plan[14:18, 0:5])
plan[14:18, 0:5] = np.where(plan[14:18, 0:5] == " ", "_", plan[14:18, 0:5])
plan[18, 3:TW] = np.where(plan[18, 3:TW] == " ", " ", "#")
plan[18, 0:3] = " "  # O chão de fora chega até a ponta da mandíbula
plan[18, ROPE - 1:ROPE + 2] = "."
plan[13, 5:ROPE + 3] = "#"
for y in range(14, TH):
    plan[y, ROPE] = "|"
plan[17, 8:ROPE - 1] = "="
plan[17, 1] = "s"
plan[17, 40:42] = ["C", "."]
for x in (12, 24, 36):
    plan[15, x] = "*"
rows = ["".join(r) for r in plan]
with open("Pokerraria/Assets/Structures/BrockJaw.txt", "w", encoding="utf-8", newline="\n") as f:
    f.write("\n".join(rows) + "\n")

shown = drawn & big(np.isin(plan, list("#w_s")))
# Na beira de um bloco sólido a pedra chega até o fim dele, para ninguém pisar no ar
g.high[~shown] = 0
g.glow[~shown] = 0
lit = g.lit()
Image.fromarray(np.dstack([np.where(shown[..., None], lit, 0), np.where(shown, 255, 0)]).astype(np.uint8)).save(OUT + "Jaw.png", optimize=True)
halo = g.halo()
halo[~shown] = 0
Image.fromarray(halo.astype(np.uint8)).convert("RGBA").save(OUT + "JawGlow.png", optimize=True)
give = g.small(blur(g.glow, 3)) / 255 * 3.4
bony = g.small((g.bone & shown).astype(np.float32))[..., 0]
# De dia o sol bate na cara dele: a luz do Terraria não passa de três blocos para dentro (GymPicture diz quanto por hora)
rocky = g.small(shown.astype(np.float32))[..., 0] - bony
give += bony[..., None] * np.array((0.84, 0.80, 0.74), np.float32) + rocky[..., None] * np.array((0.42, 0.41, 0.44), np.float32)
kind = np.zeros((TH, TW), np.uint8)
kind[bony > 0.4] = 2
kind[g.small(g.glow)[..., 2] > 90] = 4
out = np.zeros((TH * 2, TW, 4), np.uint8)
out[:TH, :, :3] = np.clip(give, 0, 1) * 255
out[TH:, :, 0] = kind
out[TH:, :, 1] = np.where(g.small(halo).max(-1) > 0, 255, 0)
out[..., 3] = 255
Image.fromarray(out).save(OUT + "JawCells.png")
print("\n".join(rows))
if "--ver" in sys.argv:
    sky = np.array((118, 164, 220), np.float32) * (0.75 + 0.35 * yy / H)[..., None]
    view = np.where(open_[..., None], np.array((26, 20, 34)), sky)
    view = np.where(shown[..., None], np.clip(lit * 0.92 + halo, 0, 255), view)
    Image.fromarray(np.clip(view, 0, 255).astype(np.uint8)).resize((W * 4, H * 4), 0).save("/tmp/boca.png")
