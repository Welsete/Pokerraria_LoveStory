"""Desenha em código o que fecha o caminho no Ginásio do Brock até o jogador vencer quem está na frente (GymGates.cs).

A catraca de Pewter, que veio junto com o ginásio e parou embaixo da pedra da primeira caverna, e as presas do bicho gigante,
que fecham a boca por onde se entra no salão. Cada pixel vale dois do mundo.

Rodar da raiz do repo: python3 tools/gym/draw_gates.py
Grava em Pokerraria/Assets/Gym: Turnstile.png (a catraca parada; os braços e o visor são desenhados pelo jogo) e Fangs.png
(quatro presas lado a lado: duas de cima e duas de baixo).
"""
import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/Gym/"


def hexa(c):
    return np.array([int(c[i:i + 2], 16) for i in (0, 2, 4)], np.uint8)


# ---------------------------------------------------------------- a catraca

W, H = 30, 53
INK, DARK, MID, STEEL, LIGHT, SHINE = (hexa(c) for c in ("191a2b", "2f3350", "474f73", "6d789e", "a3b0cf", "e2ebfa"))
WARN, WARN_D, RUST, CORAL, CORAL_D = (hexa(c) for c in ("f0b93c", "9c6a24", "8a5a48", "e0525e", "8f3048"))
TILE_A, TILE_B, TILE_D = (hexa(c) for c in ("cfc4c9", "a79aa8", "6d6078"))
a = np.zeros((H, W, 4), np.uint8)


def box(x0, y0, x1, y1, c, alpha=255):
    a[y0:y1, x0:x1, :3] = c
    a[y0:y1, x0:x1, 3] = alpha


def post(x, y0, y1, wide=4):
    """Um poste de aço, com a luz vindo da esquerda."""
    tones = [INK, STEEL, LIGHT, MID, DARK, INK] if wide == 4 else [INK, LIGHT, MID, INK]
    for i, c in enumerate(tones):
        box(x + i, y0, x + i + 1, y1, c)


FLOOR = 50  # Onde fica o chão
# A grade de trás, que não deixa ninguém passar pelo lado
for x in (8, 12, 17, 21):
    box(x, 11, x + 1, FLOOR, DARK)
    box(x + 1, 11, x + 2, FLOOR, INK, 150)
for y in (17, 30, 43):
    box(6, y, 24, y + 1, DARK)
    box(6, y + 1, 24, y + 2, INK, 150)
post(1, 9, FLOOR)
post(23, 9, FLOOR)
# A caixa de cima, com o visor no meio
box(0, 0, W, 11, INK)
box(1, 1, W - 1, 10, MID)
box(1, 1, W - 1, 2, LIGHT)
box(1, 2, W - 1, 3, STEEL)
box(1, 8, W - 1, 10, DARK)
box(1, 9, W - 1, 10, CORAL_D)
box(1, 8, W - 1, 9, CORAL)
box(9, 2, 21, 8, INK)
box(10, 3, 20, 7, hexa("0d1020"))
for x in (3, 26):
    box(x, 4, x + 1, 5, SHINE)
    box(x, 5, x + 1, 6, INK)
# Um pé de concreto quebrado e os ladrilhos do ginásio de Pewter que vieram grudados
box(0, FLOOR - 2, W, FLOOR, INK)
for x in range(1, W - 1):
    box(x, FLOOR - 2, x + 1, FLOOR - 1, WARN if (x // 3) % 2 else hexa("2a2438"))
    box(x, FLOOR - 1, x + 1, FLOOR, WARN_D if (x // 3) % 2 else hexa("1d1a2c"))
rng = np.random.default_rng(8)
for x in range(W):
    deep = 2 + int(rng.random() * 1.8) if 1 < x < W - 2 else 1
    for y in range(deep):
        box(x, FLOOR + y, x + 1, FLOOR + y + 1, (TILE_A if (x // 5) % 2 else TILE_B) if y == 0 else TILE_D)
# O leitor de ingresso, na altura da mão, e ferrugem de quem está há tempo demais numa caverna
box(0, 26, 6, 36, INK)
box(1, 27, 5, 35, CORAL)
box(1, 27, 5, 28, hexa("ff9a92"))
box(1, 34, 5, 35, CORAL_D)
box(2, 31, 5, 32, INK)
for x, y in ((2, 14), (3, 15), (24, 40), (25, 41), (25, 42), (24, 20), (3, 44), (2, 45), (5, 5), (24, 6), (25, 3)):
    if a[y, x, 3] == 255:
        box(x, y, x + 1, y + 1, RUST)
Image.fromarray(a).save(OUT + "Turnstile.png")

# ---------------------------------------------------------------- as presas

FW, FH = 18, 48
TONES = [hexa(c) for c in ("4a3d44", "7d6a62", "ab9577", "d3bd92", "ecdcb2", "fbf1d0", "fffbe8")]


def fang(long, wide, bend, seed):
    """Uma presa apontando para baixo: a raiz em cima, a ponta curvada."""
    f = np.zeros((FH, FW, 4), np.uint8)
    r = np.random.default_rng(seed)
    grain = r.random((FH, FW))
    for y in range(long):
        t = y / (long - 1)
        half = wide / 2 * (1 - t ** 1.75) + 0.35
        mid = FW / 2 - 0.5 - bend * 0.45 + bend * t ** 1.8
        for x in range(FW):
            u = (x - mid) / half
            if abs(u) > 1:
                continue
            # A luz vem de cima e da esquerda; perto da raiz fica na sombra da gengiva
            lit = 0.80 * np.sqrt(max(0, 1 - u * u)) - 0.42 * u + 0.12
            lit -= 0.55 * max(0, 1 - y / 9)
            lit += 0.10 * t + (grain[y, x] - 0.5) * 0.12
            if -0.52 < u < -0.26 and 0.16 < t < 0.8:
                lit += 0.18
            k = int(np.clip(lit * 5.7, 0, 6))
            f[y, x, :3] = TONES[k]
            f[y, x, 3] = 255
    # Uma trinca
    x, y = FW / 2 + r.integers(-1, 3), long * 0.28
    for _ in range(int(long * 0.22)):
        xi, yi = int(x), int(y)
        if f[yi, xi, 3]:
            f[yi, xi, :3] = TONES[1]
        x += r.choice([-1, 0, 0, 1])
        y += 1
    # O contorno escuro, só do lado da sombra e na ponta
    solid = f[..., 3] > 0
    edge = np.zeros_like(solid)
    edge[:, 1:] |= solid[:, :-1] & ~solid[:, 1:]
    edge[1:, :] |= solid[:-1, :] & ~solid[1:, :]
    f[edge] = [*hexa("241c2a"), 255]
    return f


sheet = np.zeros((FH, FW * 4, 4), np.uint8)
for i, (long, wide, bend, seed, up) in enumerate(((48, 14, -2.4, 3, False), (46, 14, -3.2, 5, False), (41, 13, -2.4, 7, True), (43, 14, -2.0, 11, True))):
    f = fang(long, wide, bend, seed)
    if up:
        # As de baixo apontam para cima. A luz continua vindo de cima: a ponta é que fica clara
        f = f[::-1]
    sheet[:, i * FW:(i + 1) * FW] = f
Image.fromarray(sheet).save(OUT + "Fangs.png")
print("ok")
