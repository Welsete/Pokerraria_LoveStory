"""O desenho das profundezas do Ginásio do Brock: o caminho da corda até a boca do esqueleto, bloco por bloco.

Grava Pokerraria/Assets/Structures/BrockDepths.txt, uma letra por bloco (275 x 46). Quem constrói no mundo é
Content/WorldGeneration/BrockDepths.cs, e quem pinta a pedra é tools/gym/draw_depths.py. Os dois leem este arquivo.

    #  pedra            (espaço)  vazio, com a parede do fundo
    |  corda            ^  dentes de pedra, que machucam (no chão ou no teto)
    L  lava             c  chão rachado, que só um Pokémon que cava ou muito forte abre (embaixo tem um porão)
    r  costela solta    f  chão que cai atrás de quem corre      p  costela presa, que não cai
    o  sopro da montanha (três blocos do chão)
    a  alavanca (o pé)  b  pedra no teto, em cima de uma alavanca      g  portão      i  chave do outro lado dele
    s  placa            q  baú do porão                                * lampião
    < >  armadilha de dardo, para que lado ela atira

Rodar da raiz do repo: python3 tools/gym/plan_depths.py
"""
import sys

import numpy as np

W, H, F = 275, 46, 28  # F: a linha do chão do Ginásio
OUT = "Pokerraria/Assets/Structures/BrockDepths.txt"

plan = np.full((H, W), "#")
rng = np.random.default_rng(7)


def wave(n, size, seed, cell=7):
    """Um vai e vem macio, para as paredes não serem retas."""
    r = np.random.default_rng(seed)
    k = r.uniform(-1, 1, n // cell + 3)
    x = np.arange(n) / cell
    i = x.astype(int)
    t = x - i
    t = t * t * (3 - 2 * t)
    return (k[i] * (1 - t) + k[i + 1] * t) * size


def cave(x0, x1, roof, floor, rough=1.3, seed=1, ends=4):
    """Escava de x0 a x1 (com os dois), do teto ao chão. Cada um é um número ou pontos (x, y)."""
    xs = np.arange(x0, x1 + 1)
    at = lambda v: np.full(len(xs), float(v)) if np.isscalar(v) else np.interp(xs, *zip(*v))
    top, low = at(roof), at(floor)
    top = top + wave(len(xs), rough, seed)
    for i, x in enumerate(xs):
        # Os cantos de cima fecham em curva
        near = min(i, len(xs) - 1 - i)
        lift = 0 if near >= ends else (ends - near) ** 2 * 0.45
        for y in range(int(round(top[i] + lift)), int(round(low[i]))):
            if 2 <= y < H - 2:
                plan[y, x] = " "


def put(x, y, what):
    for i, ch in enumerate(what):
        assert plan[y, x + i] != "|", (x + i, y)  # Nada corta uma corda no meio
        plan[y, x + i] = ch


def solid(x0, x1, y0, y1):
    plan[y0:y1 + 1, x0:x1 + 1] = "#"


def rope(x, y0, y1):
    """Uma pessoa é mais larga que um bloco: dos dois lados de uma corda fica sempre um bloco livre."""
    for y in range(y0, y1 + 1):
        plan[y, x] = "|"


# ---- 1. A queda: a corda desce por um poço até uma câmara. É aqui que alguma coisa olha de volta
cave(2, 19, [(2, 9), (10, 7), (19, 14)], F, 1.0, 3)
plan[0:F, 2:5] = " "
rope(3, 0, F - 1)
put(9, F - 1, "s")
put(15, F - 9, "*")
cave(19, 25, F - 6, F, 0.6, 4, 0)

# ---- 2. As costelas: um abismo, e só os ossos de um gigante para pisar. Elas caem pouco depois de alguém pisar
cave(24, 72, [(24, 14), (32, 7), (48, 5), (62, 5), (72, 9)], F, 1.4, 5)
cave(30, 63, F - 2, [(30, 41), (36, 41), (37, 42), (58, 42), (63, 34)], 0, 6, 0)
for x in range(37, 64):  # Perto da corda dá para respirar
    y = max(j for j in range(F, H - 2) if plan[j, x] == " ")
    plan[y, x] = "^"
solid(64, 73, F - 5, F + 4)  # Do outro lado o chão é mais alto
for x, y in ((34, 26), (42, 22), (50, 25), (58, 21)):
    put(x, y, "rrrr")
rope(31, F, 40)
put(27, F - 8, "*")
put(67, F - 13, "*")
# Dois dardos cruzam o abismo, um de cada lado, na altura de quem está em cima das costelas
plan[20, 24] = ">"
plan[24, 64] = "<"

# ---- 3. O sopro: a montanha respira por três buracos, e o sopro dela é a única escada
cave(72, 78, F - 11, F - 5, 0.4, 8, 0)
cave(76, 110, [(76, 12), (82, 8), (90, 5), (100, 3), (110, 5)], 39, 1.0, 9)
solid(72, 78, F - 5, 39)
solid(85, 93, 30, 40)
solid(94, 101, 22, 40)
solid(102, 111, 14, 40)
put(80, 39, "ooo")
put(88, 30, "ooo")
put(96, 22, "ooo")
rope(83, 24, 38)
for x0, x1 in ((80, 84), (88, 92), (96, 100)):
    for x in range(x0, x1):
        y = min(j for j in range(2, 40) if plan[j, x] != "#")
        for k in range(2):
            plan[y + k, x] = "^"
put(86, 26, "*")
put(105, 8, "*")

# ---- 4. O pedregulho: uma escadaria antiga, ladeira abaixo, e alguém muito grande empurrando de trás
cave(110, 116, 8, 14, 0.4, 10, 0)
slope = [(116, 14), (121, 14), (147, F), (158, F)]
cave(114, 158, [(114, 3), (121, 4), (147, F - 13), (158, F - 11)], slope, 0.7, 11)
deep = max(max(j for j in range(2, H - 2) if plan[j, x] == " ") for x in range(133, 136)) + 3
for x in range(133, 136):  # O abrigo no meio da ladeira: cabe uma pessoa, e a pedra passa por cima
    y = max(j for j in range(2, H - 2) if plan[j, x] == " ")
    plan[y:deep + 1, x] = " "
cave(147, 151, F - 2, 42, 0, 12, 0)
for x in range(147, 152):
    plan[41, x] = "^"
rope(150, F, 40)
put(119, 8, "*")
put(155, F - 8, "*")
cave(158, 162, F - 5, F, 0.3, 13, 0)

# ---- 5. As três alavancas: uma abre, duas acordam quem está em cima
cave(161, 184, [(161, 9), (172, 5), (184, 9)], F, 0.8, 14)
put(163, F - 1, "s")
for x in (166, 171, 176):
    plan[F - 1, x] = "a"
    y = min(j for j in range(2, F) if plan[j, x] != "#")
    y = max(y, min(j for j in range(2, F) if plan[j, x + 1] != "#"))
    for k in range(2):
        for dx in range(2):
            plan[y - 1 - k, x + dx] = "b"
    for dx in range(2):
        for j in range(y, F - 1):
            if plan[j, x + dx] == "#":
                plan[j, x + dx] = " "
put(162, F - 9, "*")
put(183, F - 9, "*")
cave(185, 188, F - 5, F, 0, 15, 0)
for y in range(F - 5, F):
    put(185, y, "gg")
# O porão, embaixo do chão rachado
cave(168, 182, 34, 40, 0.5, 16, 2)
for k in range(1, 7):
    put(179, F + k, "   ")
put(179, F, "ccc")
rope(180, F + 1, 39)
put(170, 39, "q")
put(175, 36, "*")

# ---- 6. A corrida: alguma coisa passa por baixo, e o chão vai com ela
cave(187, 263, [(187, F - 7), (196, F - 11), (214, F - 13), (232, F - 11), (250, F - 14), (263, F - 9)], F, 1.3, 17)
for x in range(197, 257):
    plan[F, x] = "f"
for x0, x1 in ((210, 212), (228, 230), (244, 247)):  # Já caiu faz tempo
    plan[F, x0:x1 + 1] = " "
cave(192, 257, F + 1, [(192, 40), (200, 42), (257, 42)], 0, 18, 0)
for x in range(198, 258):
    y = max(j for j in range(F + 1, H - 2) if plan[j, x] == " ")
    if x < 230:
        # Pontas em grupos, com lugar para andar entre elas
        if (x // 5) % 2 == 0:
            plan[y, x] = "^"
    elif 231 <= x <= 237 or 240 <= x <= 246 or 249 <= x <= 255:
        plan[y, x] = plan[y - 1, x] = "L"
    else:
        plan[y - 1:y + 1, x] = "#"
rope(193, F + 1, 39)
put(192, F, "ppp")  # Quem sobe pela corda passa por eles
put(189, F - 1, "s")
put(191, F - 6, "*")
plan[F - 2, 188] = "i"
put(260, F - 8, "*")

# ---- 7. A boca: um respiro antes do salão
cave(262, 272, [(262, F - 9), (268, F - 7), (272, F - 5)], F, 0.4, 19, 0)
put(266, F - 1, "s")
plan[F - 3:F, 270:275] = " "

# O chão de onde se anda nunca tem um buraco de um bloco só, e nada fica solto no ar
for y, x in zip(*np.nonzero(plan == "|")):
    assert all(plan[y, x + d] not in "#ogc<>bf" for d in (-1, 1)), (x, y)
rows = ["".join(r) for r in plan]
assert all(len(r) == W for r in rows) and len(rows) == H
with open(OUT, "w", encoding="utf-8", newline="\n") as f:
    f.write("\n".join(rows) + "\n")
print(OUT, W, "x", H, {c: int((plan == c).sum()) for c in sorted(set(plan.flat))})
if "--ver" in sys.argv:
    from PIL import Image
    colors = {"#": (74, 66, 84), " ": (24, 20, 34), "|": (190, 150, 90), "^": (236, 220, 190), "L": (255, 110, 30), "r": (226, 204, 166), "p": (196, 174, 136), "f": (150, 120, 130), "o": (90, 200, 230), "a": (255, 220, 80), "b": (150, 150, 160), "g": (120, 90, 200),
              "i": (255, 220, 80), "s": (200, 140, 80), "q": (255, 200, 60), "*": (255, 190, 90), "<": (255, 60, 60), ">": (255, 60, 60), "c": (110, 160, 110)}
    im = np.array([[colors[c] for c in r] for r in rows], np.uint8)
    Image.fromarray(im).resize((W * 8, H * 8), 0).save("/tmp/plano.png")
