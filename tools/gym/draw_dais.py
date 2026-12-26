"""Pinta os dois degraus de pedra em que fica o baú do Brock, atrás dele no salão: 8x2 blocos, com um olho fechado na frente.

Rodar da raiz do repo, depois de draw_stone.py: PYTHONPATH=tools/gym python3 tools/gym/draw_dais.py
Grava em Pokerraria/Assets/Gym: Dais.png, DaisGlow.png e DaisCells.png (iguais aos do quadro do salão).
"""
import numpy as np
from PIL import Image

from rock import AMBER, BLOCK, CELL, OUT, Rock, SLABS, blur

g = Rock(8, 2)
xx, yy, W, H = g.xx, g.yy, g.w, g.h
warm = np.array((1.06, 0.86, 0.80), np.float32)
copper = np.array((172, 118, 74), np.float32)
low = yy >= CELL
top = (yy < CELL) & (xx >= CELL * 2) & (xx < CELL * 6)
on = low | top
g.band(low, 24, g.sheet(BLOCK, 12, 40) * warm * 0.86)
g.band(top, 26, g.sheet(SLABS, 30, 20) * warm * 0.98)
joint = low & ((xx.astype(int) == 13) | (xx.astype(int) == 50))
g.band(joint, 20, g.sheet(BLOCK, 12, 40) * warm * 0.36)
for mask, y0 in ((low & ~((xx >= CELL * 2) & (xx < CELL * 6)), CELL), (top, 0)):
    g.band(mask & (yy < y0 + 2), 30, g.sheet(SLABS, 17, 9) * np.array((1.16, 1.0, 1.0), np.float32) + 8)
    g.band(mask & (yy >= y0 + 2) & (yy < y0 + 3), 25, g.sheet(SLABS, 17, 9) * 0.6)
g.band(low & (yy >= H - 2), 28, copper)
g.band(top & (yy >= CELL - 2), 29, copper * 1.12)
# O olho fechado, embaixo do baú
cx, cy = W / 2, CELL + 1.6
lid = low & (np.abs(yy + 0.5 - cy - 2.6 * np.sqrt(np.clip(1 - ((xx + 0.5 - cx) / 9.5) ** 2, 0, 1))) < 0.9) & (np.abs(xx + 0.5 - cx) < 9.6)
g.band(lid, 22, np.array((236, 190, 110), np.float32))
for k in (-6, -3, 0, 3, 6):
    lash = low & (np.abs(xx + 0.5 - cx - k) < 0.6) & (yy >= cy + 3 - abs(k) * 0.25) & (yy < cy + 5 - abs(k) * 0.25)
    g.band(lash, 22, np.array((214, 160, 92), np.float32))
g.glow[lid] = AMBER * 0.45
g.high[~on] = 0
lit = np.where(on[..., None], g.lit(), 0)
Image.fromarray(np.dstack([lit, np.where(on, 255, 0)]).astype(np.uint8)).save(OUT + "Dais.png", optimize=True)
halo = np.where(on[..., None], g.halo(), 0)
Image.fromarray(halo.astype(np.uint8)).convert("RGBA").save(OUT + "DaisGlow.png", optimize=True)
cells = np.zeros((4, 8, 4), np.uint8)
cells[:2, :, :3] = np.clip(g.small(blur(g.glow, 2)) / 255 * 4 + np.array((0.40, 0.33, 0.30)), 0, 1) * 255
cells[2:, :, 0] = 3
cells[2:, :, 1] = np.where(g.small(halo).max(-1) > 0, 255, 0)
cells[..., 3] = 255
Image.fromarray(cells).save(OUT + "DaisCells.png")

