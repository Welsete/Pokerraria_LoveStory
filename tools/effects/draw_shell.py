"""Desenha as placas de pedra que giram em volta do Onix do Brock (ver Core/Battling/BattleShell.cs).

Quatro placas, uma por coluna; na linha de cima inteiras e na de baixo já rachadas, com o âmbar do ginásio aparecendo
por dentro. Células de 28x28. Rodar da raiz do repo: python3 tools/effects/draw_shell.py
Grava Pokerraria/Assets/Effects/Shell.png, com a cor já multiplicada pela transparência.
"""
import numpy as np
from PIL import Image, ImageDraw

S, K = 28, 8
INK, DEEP, SHADE, BODY, LIGHT, TOP = (30, 24, 34), (74, 62, 68), (108, 92, 92), (146, 127, 117), (184, 164, 145), (222, 205, 176)
EMBER, SPARK = (240, 150, 62), (255, 226, 150)

# O contorno de cada placa, o ponto mais alto dela (de onde saem as faces) e por onde racha
PLATES = [
    ([(3, 7), (7, 2), (13, 2.5), (17, 7), (16, 14), (10, 17.5), (4.5, 14)], (9, 7), [(7, 2), (8, 6), (11, 9), (9, 13), (10, 17)]),
    ([(2.5, 10), (5, 4), (11, 2.5), (17.5, 5.5), (17, 11), (12, 16), (6, 16.5)], (8, 8), [(17, 6), (12, 8), (11, 12), (6, 11), (4, 13)]),
    ([(5, 3), (12, 2), (16, 5), (17, 12), (13, 17), (6.5, 17), (3, 11)], (9.5, 8), [(12, 2), (11, 7), (7, 9), (9, 13), (7, 17)]),
    ([(2, 8), (8, 3), (15, 3), (18, 9), (14.5, 15), (8, 17), (3.5, 13.5)], (10, 7), [(3, 9), (8, 9), (11, 11), (14, 8), (17, 10)]),
]


PLATES = [([(x * 1.4, y * 1.4) for x, y in points], (top[0] * 1.4, top[1] * 1.4), [(x * 1.4, y * 1.4) for x, y in crack]) for points, top, crack in PLATES]


def shape(draw):
    im = Image.new("L", (S * K, S * K), 0)
    draw(ImageDraw.Draw(im))
    return np.array(im, np.float32).reshape(S, K, S, K).mean((1, 3)) > 116


def polygon(points):
    return shape(lambda d: d.polygon([(x * K, y * K) for x, y in points], fill=255))


def around(m):
    """O contorno por dentro."""
    p = np.pad(m, 1)
    return m & ~(p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:])


def plate(points, top, crack, broken, seed):
    out = np.zeros((S, S, 4), np.uint8)
    body = polygon(points)
    # Cada face fica mais clara quanto mais olha para cima e para a esquerda
    for (ax, ay), (bx, by) in zip(points, points[1:] + points[:1]):
        face = polygon([(ax, ay), (bx, by), top]) & body
        nx, ny = (ax + bx) / 2 - top[0], (ay + by) / 2 - top[1]
        lit = (-0.55 * nx - 0.84 * ny) / max(0.1, np.hypot(nx, ny))
        out[face] = (*(TOP if lit > 0.85 else LIGHT if lit > 0.35 else BODY if lit > -0.3 else SHADE if lit > -0.8 else DEEP), 255)
    gap = body & (out[..., 3] == 0)
    out[gap] = (*BODY, 255)
    # Grãos, e um lascado ou outro
    rng = np.random.default_rng(seed)
    grain = rng.random((S, S))
    for tone, low in ((SHADE, 0.0), (LIGHT, 0.95)):
        spots = body & ((grain < 0.06) if low == 0 else (grain > low))
        out[spots] = (*tone, 255)
    edge = around(body)
    out[edge] = (*INK, 255)
    # A beirada de cima pega luz
    under = np.roll(edge, 1, 0) & body & ~edge
    out[under & (np.indices((S, S))[0] < 12)] = (*TOP, 255)
    # Riscos do cinzel, seguindo a inclinação da pedra
    for k in range(3):
        x, y = rng.uniform(7, 18), rng.uniform(9, 20)
        cut = shape(lambda d: d.line([(x * K, y * K), ((x + rng.uniform(3, 6)) * K, (y + rng.uniform(1, 3)) * K)], fill=255, width=K)) & body & ~edge
        out[cut] = (*DEEP, 255)
        out[np.roll(cut, 1, 0) & body & ~edge & ~cut] = (*LIGHT, 255)
    if broken:
        line = shape(lambda d: d.line([(x * K, y * K) for x, y in crack], fill=255, width=int(1.7 * K))) & body
        near = np.zeros_like(line)
        for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            near |= np.roll(np.roll(line, dy, 0), dx, 1)
        out[near & body & ~line & ~edge] = (*DEEP, 255)
        out[line] = (*EMBER, 255)
        out[line & (grain > 0.45)] = (*SPARK, 255)
        # Uma lasca a menos na ponta
        x, y = points[4]
        out[shape(lambda d: d.ellipse([(x - 4.4) * K, (y - 4.4) * K, (x + 4.4) * K, (y + 4.4) * K], fill=255))] = 0
        rim = body & (out[..., 3] == 0)
        p = np.pad(rim, 1)
        beside = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & (out[..., 3] > 0)
        out[beside] = (*INK, 255)
    return out


sheet = np.zeros((S * 2, S * len(PLATES), 4), np.uint8)
for i, (points, top, crack) in enumerate(PLATES):
    for broken in (0, 1):
        sheet[broken * S:(broken + 1) * S, i * S:(i + 1) * S] = plate(points, top, crack, broken, i + 3)
sheet[..., :3] = (sheet[..., :3].astype(np.uint16) * sheet[..., 3:4] // 255).astype(np.uint8)
Image.fromarray(sheet).save("Pokerraria/Assets/Effects/Shell.png")
