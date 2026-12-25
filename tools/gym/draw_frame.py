"""Desenha em código os blocos do Ginásio do Brock: a rocha em volta do salão, com o esqueleto gigante que dá a volta nele.

O esqueleto é de um bicho antigo qualquer, que não existe em jogo nenhum: a cabeça fica em cima da galeria de entrada, a
espinha corre pelo teto, desce pela direita, passa por baixo da arena e a ponta da cauda termina na boca.

Um quadro só, de 109x62 blocos com 8x8 pixels cada um, gravado com o dobro do tamanho: cada pixel vale dois do mundo, como
nos blocos do próprio Terraria. Cada bloco e cada parede mostra o seu pedaço, pelo lugar em que está (ver
Content/Tiles/Gym/GymBlocks.cs). As pedras são as mesmas do salão 3D (Stone.png, de draw_stone.py), e a luz do jogo é que
escurece cada ponta.

Rodar da raiz do repo, depois de draw_stone.py: python3 tools/gym/draw_frame.py
Grava em Pokerraria/Assets/Gym: Frame.png (o desenho), FrameGlow.png (o que brilha sozinho, na metade do tamanho),
FrameCells.png (por bloco: em cima a luz que ele dá, embaixo a cor dele no mapa e se ele brilha) e Rock.png (a mesma rocha
em blocos comuns, para um bloco fora do lugar).
"""
import sys

import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/Gym/"
CELL = 8
TW, TH = 109, 62  # Em blocos
W, H = TW * CELL, TH * CELL

# Em blocos, a partir do canto do quadro: o vão da arena, o da galeria e o do corredor da direita
ARENA = (16, 10, 98, 50)
GALLERY = (2, 42, 16, 50)
WAY_OUT = (98, 47, 109, 50)
DOOR = (0, 47, 2, 50)

yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
stone = np.asarray(Image.open(OUT + "Stone.png").convert("RGB")).astype(np.float32)


def sheet(i, dx=0, dy=0, zoom=1):
    """Um dos 16 pedaços da folha de pedras, repetido no quadro inteiro."""
    t = stone[i // 4 * 128:i // 4 * 128 + 128, i % 4 * 128:i % 4 * 128 + 128]
    return t[((yy * zoom).astype(int) + dy) % 128, ((xx * zoom).astype(int) + dx) % 128].copy()


ROCK, SLABS, BRICKS, FRIEZE, SHAFT, BLOCK = range(6)


def noise(cells, seed, stretch=(1, 1)):
    """Ruído macio de 0 a 1, com tantos pixels por célula."""
    r, out, total = np.random.default_rng(seed), np.zeros((H, W), np.float32), 0.0
    for o, c in enumerate(cells):
        gx, gy = xx / (c * stretch[0]), yy / (c * stretch[1])
        g = r.random((int(gy.max()) + 3, int(gx.max()) + 3)).astype(np.float32)
        ix, iy = gx.astype(int), gy.astype(int)
        fx, fy = gx - ix, gy - iy
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        v = (g[iy, ix] * (1 - fx) + g[iy, ix + 1] * fx) * (1 - fy) + (g[iy + 1, ix] * (1 - fx) + g[iy + 1, ix + 1] * fx) * fy
        out += v * 0.55 ** o
        total += 0.55 ** o
    return out / total


def blur(a, r):
    """Borrão em caixa, três vezes."""
    for _ in range(3):
        for axis in (0, 1):
            p = np.pad(a, [(r + 1, r) if i == axis else (0, 0) for i in range(a.ndim)], mode="edge").cumsum(axis)
            n = a.shape[axis]
            a = (np.take(p, range(2 * r + 1, n + 2 * r + 1), axis) - np.take(p, range(0, n), axis)) / (2 * r + 1)
    return a


def box(r):
    """O quanto cada pixel está fora de um retângulo em blocos (negativo por dentro)."""
    x0, y0, x1, y1 = [v * CELL for v in r]
    dx, dy = np.maximum(x0 - xx - 0.5, xx + 0.5 - x1), np.maximum(y0 - yy - 0.5, yy + 0.5 - y1)
    return np.where((dx > 0) & (dy > 0), np.hypot(dx, dy), np.maximum(dx, dy))


to_arena, to_gallery, to_way = box(ARENA), box(GALLERY), box(WAY_OUT)
AX0, AY0, AX1, AY1 = [v * CELL for v in ARENA]

# Relevo e cor, camada por camada. O que está mais alto fica na frente
high = np.zeros((H, W), np.float32)
color = np.zeros((H, W, 3), np.float32)
glow = np.zeros((H, W, 3), np.float32)


def put(mask, h, c):
    """Cobre com outra coisa onde ela é mais alta."""
    on = mask & (h > high)
    high[on] = h[on] if isinstance(h, np.ndarray) else h
    color[on] = c[on] if isinstance(c, np.ndarray) and c.ndim == 3 else c
    return on


# ---- A rocha
big = noise([90, 44, 20], 3)
rough = noise([14, 7, 3], 4)
high[:] = 4 + 9 * big + 5 * rough
color[:] = sheet(ROCK) * np.array((0.80, 0.74, 0.84), np.float32) * (0.72 + 0.5 * big)[..., None]
# Camadas de pedra, tortas, uma mais clara que a outra
layer = np.sin((yy + 26 * noise([120, 60], 8) + xx * 0.06) * 0.24)
color *= (1 + 0.07 * layer)[..., None]


# ---- A alvenaria: pedras cortadas em volta dos vãos, cada vez menos quanto mais longe
near = np.minimum(np.minimum(to_arena, to_gallery * 1.25), to_way * 1.5)
laid = sheet(BRICKS) * np.array((0.86, 0.78, 0.86), np.float32)
rows = (yy // 16).astype(int)
cols = ((xx - (rows % 2) * 16) // 32).astype(int)
pick = np.random.default_rng(9).random((64, 64))[rows % 64, cols % 64]
middle_x, middle_y = (cols + 0.5) * 32 + (rows % 2) * 16, (rows + 0.5) * 16
hand = np.maximum(np.maximum(AX0 - middle_x, middle_x - AX1), np.maximum(AY0 - middle_y, middle_y - AY1))
keep = pick > np.clip((hand - 10) / 34, 0, 1.01)
seam = np.minimum(np.minimum((xx - (rows % 2) * 16) % 32, 31 - (xx - (rows % 2) * 16) % 32), np.minimum(yy % 16, 15 - yy % 16))
block_h = 15 + 2.4 * np.minimum(seam, 2) + 3 * pick
put(keep & (near > 0), block_h.astype(np.float32), laid)


# ---- O esqueleto
def path():
    """O caminho da espinha, do pescoço à ponta da cauda, em pontos de 1 em 1 pixel."""
    pts = [(30, 246), (24, 214), (24, 170), (28, 126)]

    def arc(cx, cy, r, a0, a1):
        for a in np.linspace(np.radians(a0), np.radians(a1), 40):
            pts.append((cx + r * np.cos(a), cy + r * np.sin(a)))

    arc(84, 90, 55, 180, 270)
    pts.append((AX1 - 18, 35))
    arc(AX1 - 6, 86, 52, 275, 360)
    pts.append((830, 390))
    arc(778, 402, 52, 0, 90)
    pts.append((330, 455))
    pts.append((210, 452))
    arc(196, 424, 28, 100, 180)
    pts.append((160, 410))
    p = np.array(pts, np.float32)
    # Suaviza e reparte por igual
    d = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(p, axis=0).T))])
    s = np.arange(0, d[-1], 1.0)
    q = np.stack([np.interp(s, d, p[:, 0]), np.interp(s, d, p[:, 1])], 1)
    k = np.ones(25) / 25
    for i in range(2):
        q[:, i] = np.convolve(np.pad(q[:, i], 12, mode="edge"), k, "valid")
    return q


spine = path()
LONG = len(spine)
ivory = np.array((226, 204, 166), np.float32)
grain = noise([9, 4, 2], 21)


def tube(points, widths, lift, tone=1.0, round_=1.0):
    """Um osso comprido: uma linha com grossura, redonda."""
    points = np.asarray(points, np.float32)
    m = int(max(widths)) + 3
    x0, y0 = np.maximum(points.min(0).astype(int) - m, 0)
    x1, y1 = np.minimum(points.max(0).astype(int) + m, (W, H))
    if x1 <= x0 or y1 <= y0:
        return
    X, Y = xx[y0:y1, x0:x1] + 0.5, yy[y0:y1, x0:x1] + 0.5
    best = np.full(X.shape, -1.0, np.float32)
    for (ax, ay), (bx, by), wa, wb in zip(points[:-1], points[1:], widths[:-1], widths[1:]):
        lx, ly = bx - ax, by - ay
        t = np.clip(((X - ax) * lx + (Y - ay) * ly) / max(lx * lx + ly * ly, 1e-6), 0, 1)
        w = wa + (wb - wa) * t
        d = np.hypot(X - ax - lx * t, Y - ay - ly * t)
        best = np.maximum(best, np.where(d < w, np.sqrt(np.maximum(0, 1 - (d / np.maximum(w, 0.1)) ** 2)) * np.minimum(w, 9) * round_, -1))
    on = best >= 0
    h = lift + best
    part = high[y0:y1, x0:x1]
    # A rocha ainda cobre um pedaço ou outro
    on &= h > part - 1.5 + 5 * (rough[y0:y1, x0:x1] - 0.5)
    part[on] = h[on]
    shade = tone * (0.84 + 0.3 * grain[y0:y1, x0:x1])
    color[y0:y1, x0:x1][on] = (ivory * shade[..., None])[on]


def bezier(a, b, c, n=12):
    t = np.linspace(0, 1, n)[:, None]
    return (1 - t) ** 2 * np.array(a) + 2 * t * (1 - t) * np.array(b) + t * t * np.array(c)


def vertebrae(first, last):
    """As vértebras entre dois pontos do caminho."""
    s = 14.0
    i = 0
    while s < LONG - 4:
        t = s / LONG
        # Pescoço fino, corpo grosso, cauda que acaba em nada
        size = np.interp(t, [0, 0.07, 0.2, 0.55, 0.8, 0.93, 1], [0.62, 0.72, 1, 1, 0.74, 0.46, 0.26])
        step = 23 * size + 3
        s += step
        i += 1
        if not first <= s - step < last:
            continue
        at = int(s - step)
        c = spine[at]
        ahead, back = spine[min(LONG - 1, at + 4)], spine[max(0, at - 4)]
        way = (ahead - back) / max(1e-3, np.hypot(*(ahead - back)))
        side = np.array((-way[1], way[0]))
        r = np.random.default_rng(100 + i)
        # Costelas dos dois lados, dobradas para trás. As da cauda são só pontas
        reach = np.interp(t, [0, 0.05, 0.14, 0.5, 0.72, 0.86, 1], [9, 13, 30, 31, 22, 11, 4])
        for k in (-1, 1):
            broken = r.random() < 0.1
            far = reach * (0.5 if broken else r.uniform(0.94, 1.06))
            a = c + side * k * 5 * size
            line = bezier(a, a + side * k * far * 0.72 - way * step * 0.06, c + side * k * far + way * step * (0.72 if not broken else 0.3))
            tube(line, np.linspace(3.6, 1.5, len(line)) * (0.55 + 0.45 * size), 18, 0.92)
        # O corpo da vértebra: dois discos e o miolo mais fino, com a crista no meio
        half = step * 0.36
        for e in (-1, 1):
            q = c + way * half * e
            tube([q - side * 7.4 * size, q + side * 7.4 * size], [3.1 * size + 0.6] * 2, 21, 1.0)
        tube([c - way * half, c + way * half], [5.6 * size + 0.4] * 2, 20, 0.9)
        tube([c - way * half * 0.9, c + way * half * 1.3], [2.1 * size + 0.3, 1.2 * size + 0.3], 27, 1.12)


def inside(points):
    """Dentro de um polígono, e a distância até a beira dele."""
    p = np.asarray(points, np.float32)
    x0, y0 = np.maximum(p.min(0).astype(int) - 2, 0)
    x1, y1 = np.minimum(p.max(0).astype(int) + 3, (W, H))
    X, Y = xx[y0:y1, x0:x1] + 0.5, yy[y0:y1, x0:x1] + 0.5
    ins = np.zeros(X.shape, bool)
    d = np.full(X.shape, 1e6, np.float32)
    for (ax, ay), (bx, by) in zip(p, np.roll(p, -1, 0)):
        cross = ((ay <= Y) != (by <= Y)) & (X < ax + (Y - ay) / np.where(by == ay, 1e-6, by - ay) * (bx - ax))
        ins ^= cross
        lx, ly = bx - ax, by - ay
        t = np.clip(((X - ax) * lx + (Y - ay) * ly) / max(1e-6, lx * lx + ly * ly), 0, 1)
        d = np.minimum(d, np.hypot(X - ax - lx * t, Y - ay - ly * t))
    return (slice(y0, y1), slice(x0, x1)), ins, d


def plate(points, lift, dome, soft, tone=1.0, over=True):
    """Um osso chato: um polígono arredondado nas beiras."""
    at, ins, d = inside(points)
    h = lift + dome * (1 - np.exp(-d / soft)) + 1.6 * (rough[at] - 0.5)
    on = ins & ((h > high[at]) if over else True)
    high[at][on] = h[on]
    color[at][on] = (ivory * (tone * (0.82 + 0.34 * grain[at]))[..., None])[on]


def hole(cx, cy, rx, ry, deep, turn=0.0):
    c, s = np.cos(turn), np.sin(turn)
    X, Y = xx + 0.5 - cx, yy + 0.5 - cy
    d = np.hypot((X * c + Y * s) / rx, (-X * s + Y * c) / ry)
    on = d < 1
    high[on] -= deep * np.minimum(1, (1 - d[on]) * 3)
    color[on] *= np.clip(0.16 + 0.8 * d[on] ** 6, 0, 1)[..., None]
    rim = (d >= 1) & (d < 1 + 3.2 / min(rx, ry))
    high[rim] += 2.4
    return d


def spline(points, n=10):
    """Uma curva fechada que passa por todos os pontos (Catmull-Rom)."""
    p = np.asarray(points, np.float32)
    out = []
    for i in range(len(p)):
        a, b, c, d = p[i - 1], p[i], p[(i + 1) % len(p)], p[(i + 2) % len(p)]
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out


def suture(points, deep=0.42):
    """Uma emenda do osso: um risco fino e torto, com a beira clara."""
    q = np.random.default_rng(int(points[0][0] * 7 + points[0][1]))
    for a, b in zip(points[:-1], points[1:]):
        n = int(max(abs(b[0] - a[0]), abs(b[1] - a[1]))) + 1
        for t in np.linspace(0, 1, n, endpoint=False):
            x, y = int(a[0] + (b[0] - a[0]) * t + q.integers(-1, 2) * 0.6), int(a[1] + (b[1] - a[1]) * t + q.integers(-1, 2) * 0.6)
            if 0 <= x < W and 0 <= y < H - 1:
                color[y, x] *= deep
                color[y + 1, x] *= 1.08
                high[y, x] -= 1.6


def ridge(points, w0, w1, lift, tone=1.06, soft=0.8):
    pts = [p for a, b in zip(points[:-1], points[1:]) for p in np.linspace(a, b, 8, endpoint=False)] + [np.array(points[-1], float)]
    tube(pts, np.linspace(w0, w1, len(pts)), lift, tone, soft)


def skull():
    # De perfil, olhando para a arena, com a boca aberta: o teto da galeria é o céu da boca, e o chão dela a mandíbula
    ridge([(34, 246), (26, 226), (30, 202), (42, 184)], 7.0, 0.9, 25, 0.86, 1.0)
    ridge([(18, 256), (8, 238), (8, 214), (16, 196)], 6.0, 0.9, 23, 0.8, 1.0)
    # Atrás: o osso do pescoço e o canto da mandíbula
    plate(spline([(1, 292), (8, 268), (22, 270), (30, 292), (28, 318), (18, 332), (6, 330), (0, 312)]), 20, 8, 7, 0.78)
    # O crânio: alto atrás, e um focinho comprido
    plate(spline([(9, 284), (16, 260), (32, 243), (50, 239), (64, 246), (76, 260), (94, 267), (112, 274), (126, 286), (131, 304), (128, 322), (114, 333), (92, 337), (70, 340), (48, 342), (28, 336), (13, 316)]), 24, 15, 9)
    # A sobrancelha, o arco do rosto e a crista do focinho
    ridge([(26, 262), (38, 249), (54, 247), (68, 257), (76, 270)], 5.2, 2.6, 34, 1.1)
    ridge([(12, 306), (30, 300), (50, 303), (70, 312), (90, 322)], 5.0, 2.4, 33, 1.06)
    ridge([(74, 264), (94, 273), (110, 281), (122, 292)], 3.4, 2.0, 33, 1.08)
    ridge([(56, 244), (62, 234), (72, 228)], 3.4, 0.7, 30, 0.96)
    ridge([(78, 262), (84, 254), (92, 251)], 2.6, 0.7, 30, 0.96)
    # Emendas e lascas
    suture([(20, 268), (30, 282), (26, 296)])
    suture([(70, 262), (66, 276), (74, 290), (68, 306)])
    suture([(96, 270), (100, 284), (94, 300), (104, 314), (100, 332)])
    suture([(40, 312), (48, 324), (44, 338)])
    suture([(112, 300), (120, 310), (116, 328)], 0.55)
    # A órbita, com cristais lá no fundo, os vãos do osso e a narina
    eye = (49, 273)
    hole(*eye, 14.5, 10.5, 26, 0.24)
    hole(22, 285, 5.4, 10.5, 18, 0.25)
    hole(83, 291, 9.5, 5.2, 18, 0.42)
    hole(114, 296, 5.6, 3.4, 16, 0.6)
    # Os dentes de cima, curvados para trás e maiores na frente
    q = np.random.default_rng(5)
    for i, x in enumerate(np.linspace(36, 125, 13)):
        t = (x - 36) / 89
        base = np.interp(x, [36, 70, 100, 116, 126], [337, 338, 335, 331, 326])
        long_, wide = 10 + 8 * t + q.uniform(-2, 2) + (4 if i in (10, 12) else 0), 3.2 + 1.3 * t
        plate([(x - wide, base - 5), (x + wide, base - 5), (x + wide * 0.7, base + long_ * 0.4), (x - 0.6, base + long_), (x - wide * 0.8, base + long_ * 0.42)], 30, 8, 2.8, 1.14)
    return eye


def jaw():
    # Embaixo do chão da galeria, com as pontas dos dentes rente ao piso
    plate(spline([(2, 402), (20, 408), (60, 413), (98, 411), (120, 405), (133, 409), (130, 422), (106, 433), (62, 438), (24, 432), (4, 418)]), 26, 11, 6, 0.94)
    ridge([(8, 416), (40, 424), (80, 425), (116, 417)], 3.0, 1.6, 34, 1.0)
    suture([(74, 414), (78, 424), (72, 436)])
    for x in np.linspace(48, 126, 11):
        plate([(x - 3.6, 415), (x - 0.6, 403), (x + 3.6, 415)], 34, 5, 2.4, 1.1)


TIP = LONG - 84  # Daqui para a ponta, a cauda passa por cima do acabamento
vertebrae(0, TIP)

# Pequenos fósseis e cristais perdidos na rocha
r = np.random.default_rng(12)


def spiral(cx, cy, size, seed):
    a = np.linspace(0, 4.6 * np.pi, 60) + seed
    k = np.linspace(0.12, 1, 60)
    tube(np.stack([cx + np.cos(a) * k * size, cy + np.sin(a) * k * size], 1), 0.8 + 2.4 * k, 14, 0.86)


for cx, cy, size, seed in ((470, 14, 9, 0.4), (846, 250, 8, 2.0), (270, 474, 8, 1.0), (620, 472, 7, 3.0), (92, 158, 11, 0.0), (76, 116, 6, 1.6)):
    spiral(cx, cy, size, seed)

violet, core = np.array((150, 122, 236), np.float32), np.array((236, 226, 255), np.float32)


def crystals(cx, cy, size, seed, up=-np.pi / 2):
    """Um punhado de cristais, com luz própria."""
    q = np.random.default_rng(seed)
    for i in range(5):
        a = up + (i - 2) * 0.42 + q.uniform(-0.12, 0.12)
        far = size * (1.0 - 0.16 * abs(i - 2)) * q.uniform(0.85, 1.1)
        way, wide = np.array((np.cos(a), np.sin(a))), size * 0.17
        side = np.array((-way[1], way[0]))
        c = np.array((cx, cy)) + side * (i - 2) * wide * 0.7
        tip, neck = c + way * far, c + way * far * 0.72
        for k, tone in ((-1, 1.0), (1, 0.62)):
            at, ins, d = inside([c, c + side * k * wide, neck + side * k * wide, tip, neck])
            high[at][ins] = 24 + 2 * tone
            color[at][ins] = violet * tone + core * 0.25 * tone
            glow[at][ins] = np.maximum(glow[at][ins], violet * (0.16 + 0.26 * tone))


for cx, cy, size, seed, up in ((78, 196, 17, 1, -1.2), (64, 146, 11, 2, -1.8), (6, 40, 14, 3, 0.6), (852, 300, 14, 5, 3.3), (850, 48, 13, 6, 2.6), (560, 477, 15, 7, -1.5), (706, 478, 12, 8, -1.8), (92, 472, 16, 9, -1.3), (392, 478, 12, 10, -1.6), (846, 474, 15, 11, -2.2), (214, 478, 10, 12, -1.4)):
    crystals(cx, cy, size, seed, up)

# ---- O acabamento dos vãos
def band(mask, h, c):
    high[mask] = h if np.isscalar(h) else h[mask]
    color[mask] = c[mask] if isinstance(c, np.ndarray) and c.ndim == 3 else np.array(c, np.float32)


warm = np.array((1.06, 0.86, 0.80), np.float32)
dressed = sheet(BLOCK, zoom=1) * warm * 0.86
copper = np.array((172, 118, 74), np.float32)

# Teto da arena: viga, friso de montanhas e filete de cobre
over = (xx >= AX0 - 8) & (xx < AX1 + 8)
band(over & (yy >= AY0 - 26) & (yy < AY0), 24, sheet(SLABS, dy=6) * warm * 0.8)
peak = np.abs((xx % 24) - 12)
teeth = (yy >= AY0 - 19 + peak * 1.05) & (yy < AY0 - 6)
band(over & (yy >= AY0 - 20) & (yy < AY0 - 6), 21, sheet(SLABS, dy=6) * warm * 0.5)
band(over & teeth & (xx % 24 < 12), 26, sheet(SLABS) * warm * 0.98)
band(over & teeth & (xx % 24 >= 12), 25, sheet(SLABS) * warm * 0.7)
for y, t in ((AY0 - 24, 1.0), (AY0 - 4, 1.1)):
    for k, g in ((0, 1.24), (1, 1.0), (2, 0.6)):
        band(over & (yy.astype(int) == y + k), 27, copper * t * g)
rivet = (np.abs((xx % 48) - 23.5) < 2) & (yy >= AY0 - 24) & (yy < AY0 - 21)
band(over & rivet, 29, copper * 1.5)

# Colunas dos dois lados do vão, com base e capitel
for x0, x1 in ((AX0 - 16, AX0), (AX1, AX1 + 16)):
    on = (xx >= x0) & (xx < x1) & (yy >= AY0) & (yy < AY1)
    across = (xx - x0) / 16
    flute = sheet(SHAFT, dx=int(-x0) % 128) * warm * 0.84
    band(on, (20 + 8 * np.sqrt(np.clip(1 - (across * 2 - 1) ** 2, 0, 1))).astype(np.float32), flute)
    for y0, y1, wide in ((AY0, AY0 + 7, 4), (AY0 + 7, AY0 + 12, 1), (AY1 - 14, AY1 - 6, 2), (AY1 - 6, AY1, 5)):
        cap = (xx >= x0 - wide) & (xx < x1) if x0 < AX0 else (xx >= x0) & (xx < x1 + wide)
        cap &= (yy >= y0) & (yy < y1)
        band(cap, 27, dressed)
        band(cap & (yy < y0 + 2), 28, dressed * 1.25)
        band(cap & (yy >= y1 - 1), 26, dressed * 0.6)

# O chão: a beira clara onde se pisa, lajes, cobre e o friso, no comprimento inteiro
walk = (yy >= AY1) & (xx >= GALLERY[0] * CELL)
slab_x = (xx + 9 * ((xx // 37).astype(int) % 2)) % 37
joint = slab_x < 1
face = sheet(SLABS, dx=17, dy=9) * np.array((0.98, 0.88, 0.90), np.float32)
band(walk & (yy < AY1 + 14), 25, face * 0.92)
band(walk & (yy < AY1 + 14) & joint, 21, face * 0.42)
band(walk & (yy < AY1 + 2), 28, face * 1.12 + 6)
band(walk & (yy >= AY1 + 2) & (yy < AY1 + 3), 24, face * 0.62)
below = walk & (xx >= AX0 + 6) & (xx < AX1 + 14)
for k, g in ((14, 1.24), (15, 1.0), (16, 0.6)):
    band(below & (yy.astype(int) == AY1 + k), 27, copper * g)
band(below & (yy >= AY1 + 17) & (yy < AY1 + 33), 21, sheet(SLABS, dy=30) * warm * 0.46)
hill = np.abs(((xx - 456) % 32) - 16)
up = (yy >= AY1 + 19 + hill * 0.8) & (yy < AY1 + 32)
small = np.abs(((xx - 440) % 32) - 16)
up2 = (yy >= AY1 + 25 + small * 0.62) & (yy < AY1 + 32) & ~up
band(below & up2, 23, sheet(SLABS) * warm * 0.62)
band(below & up & ((xx - 456) % 32 < 16), 26, sheet(SLABS) * warm * 0.96)
band(below & up & ((xx - 456) % 32 >= 16), 25, sheet(SLABS) * warm * 0.66)
band(below & (yy >= AY1 + 32) & (yy < AY1 + 34), 27, dressed * 0.9)

# No meio, embaixo de quem luta, a pedra da insígnia: um octógono com a montanha
cx, cy = (AX0 + AX1) / 2, AY1 + 29.0
ax, ay = np.abs(xx + 0.5 - cx), np.abs(yy + 0.5 - cy)
octo = np.maximum(np.maximum(ax, ay), (ax + ay) * 0.7071 + 0.6)
band(octo < 27, 28, dressed * 0.72)
band((octo < 27) & (octo >= 24.5), 31, copper * 1.05)
band(octo < 23, 24, sheet(SLABS, dx=40) * np.array((0.70, 0.66, 0.78), np.float32))
sun = np.hypot(xx + 0.5 - cx, yy + 0.5 - cy + 4)
rays = (np.cos(np.arctan2(yy + 0.5 - cy + 4, xx + 0.5 - cx) * 14) > 0.1) & (sun > 12) & (sun < 19) & (yy < cy + 6) & (octo < 21)
band(rays, 26, copper * 0.8)
band((sun < 11) & (octo < 21), 26, copper * 1.1)
hillside = (yy > cy - 12 + np.abs(xx + 0.5 - cx) * 0.94) & (yy < cy + 15) & (octo < 21)
band(hillside & (xx < cx), 30, sheet(SLABS) * warm * 1.1)
band(hillside & (xx >= cx), 28, sheet(SLABS) * warm * 0.68)
band(hillside & (yy < cy - 7 + 1.6 * np.sin(xx * 1.7)), 31, np.array((236, 230, 232), np.float32))

# ---- Dentro da galeria: a garganta do bicho, com arcos de pedra, dois braseiros e o mural dos desafiantes
wall = to_gallery < 0
back = sheet(BRICKS, dx=5, dy=3) * np.array((0.56, 0.49, 0.61), np.float32)
high[wall], color[wall] = 6, back[wall]
for x0, x1 in ((21, 45), (55, 89), (99, 123)):
    m, half = (x0 + x1) / 2, (x1 - x0) / 2
    arch = wall & (yy < 336 + 15 - 10 * np.sqrt(np.clip(1 - ((xx + 0.5 - m) / half) ** 2, 0, 1))) & (yy < 352)
    band(arch, 14, sheet(BLOCK) * warm * 0.60)
for x in (16, 50, 94, 128):
    post = wall & (np.abs(xx + 0.5 - x) < 5)
    band(post, (12 + 5 * np.sqrt(np.clip(1 - ((xx + 0.5 - x) / 5) ** 2, 0, 1))).astype(np.float32), sheet(SHAFT, dx=int(-x) % 128) * warm * 0.62)
    for y0, y1 in ((349, 353), (AY1 - 9, AY1 - 6)):
        band(wall & (np.abs(xx + 0.5 - x) < 7) & (yy >= y0) & (yy < y1), 18, dressed * 0.72)
band(wall & (yy >= AY1 - 6), 12, sheet(BLOCK, dy=60) * warm * 0.56)
band(wall & (yy >= AY1 - 7) & (yy < AY1 - 5), 14, copper * 0.62)

# O mural: linhas de nomes gravados. Um foi riscado, e alguém desenhou uma carinha do lado
slab = (xx >= 57) & (xx < 87) & (yy >= 353) & (yy < 391)
band(slab, 17, sheet(SLABS, dx=70, dy=20) * np.array((0.92, 0.84, 0.86), np.float32) * 0.92)
band(slab & ((xx < 59) | (xx >= 85) | (yy < 355) | (yy >= 389)), 21, dressed * 0.96)
q = np.random.default_rng(31)
for i, y in enumerate(range(359, 387, 4)):
    if i == 4:
        continue
    x = 62
    while x < 80:
        w = int(q.integers(2, 6))
        for k in range(w):
            if x + k < 83 and q.random() < 0.9:
                color[y, x + k] *= 0.36
                color[y + 1, x + k] *= 1.12 if q.random() < 0.6 else 0.36
        x += w + 2
for k in range(17):
    # O nome que ele riscou, e que volta sempre
    for dy in range(-1, 3):
        if q.random() < 0.72:
            color[375 + dy, 61 + k] = np.array((70, 52, 66)) if (k + dy * 2) % 3 else np.array((204, 176, 172))
for x, y in ((80, 374), (82, 374), (79, 376), (83, 376), (80, 377), (81, 377), (82, 377)):
    color[y, x] = (92, 66, 96)

# Os braseiros da parede
for x in (33, 111):
    for y, half in ((372, 8), (373, 8), (374, 7), (375, 6), (376, 5), (377, 3), (378, 2), (379, 2), (380, 2), (381, 1)):
        bowl = (np.abs(xx + 0.5 - x) < half) & (yy.astype(int) == y)
        band(bowl, 19, np.array((150, 96, 62), np.float32) * (1.3 if y == 372 else 0.92 if y < 377 else 0.7))

# ---- O corredor da direita e a passagem da porta
way = (to_way < 0) | (box(DOOR) < 0)
high[way], color[way] = 6, (sheet(BRICKS, dy=8) * np.array((0.50, 0.44, 0.55), np.float32))[way]
band(way & (yy < WAY_OUT[1] * CELL + 3), 12, sheet(BLOCK) * warm * 0.6)
band(way & (yy >= AY1 - 3), 11, sheet(BLOCK, dy=40) * warm * 0.55)
for x in range(804, W, 22):
    band(way & (np.abs(xx + 0.5 - x) < 3), 13, sheet(SHAFT, dx=-x % 128) * warm * 0.6)

# ---- Por cima de tudo: a cabeça, com a boca na galeria, e a ponta da cauda, que chega nela
base = (high.copy(), color.copy())
high[to_arena < 0] = 0
eye = skull()
jaw()
vertebrae(TIP, LONG)
for i in range(4):
    crystals(eye[0] - 5 + i * 3.6, eye[1] + 9 - abs(i - 1.5), 11 - abs(i - 1.5) * 2, 30 + i, -1.5 + (i - 1.5) * 0.3)
# Só os dentes entram no vão da galeria
over_way = (to_gallery < 0) & (yy >= 336 + 20)
high[over_way], color[over_way] = base[0][over_way], base[1][over_way]
bones = (color[..., 0] - color[..., 2] > 26) & (color[..., 1] - color[..., 2] > 12) & (color[..., 0] - color[..., 1] < 46)

# ---- A luz: de cima e da esquerda, com sombra nos cantos fundos
gy, gx = np.gradient(blur(high, 1))
n = 1 / np.sqrt(1 + (gx * 0.5) ** 2 + (gy * 0.5) ** 2)
light = np.clip((gx * 0.5 * 0.52 + gy * 0.5 * 0.70 + 0.62) * n, 0.12, 1.55) / 0.62
closed = np.clip((blur(high, 5) - high) * 0.055, 0, 0.62)
# A sombra de quem está na frente cai para baixo e para a direita
cast = np.zeros_like(high)
for k in range(1, 7):
    cast = np.maximum(cast, np.roll(np.roll(high, k, 0), k // 2 + 1, 1) - high - k * 1.5)
shade = (0.52 + 0.48 * light) * (1 - closed) * (1 - np.clip(cast * 0.05, 0, 0.34))
lit = color * shade[..., None]
# As sombras puxam para o roxo, como no salão
dark = np.clip(1 - shade, 0, 0.7)[..., None]
lit = lit * (1 - dark * np.array((0.10, 0.16, 0.0), np.float32))

# Tons contados, com a quebra em pontinhos: pixel art
bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16 - 0.47
lit = np.round(lit / 9 + bayer[yy.astype(int) % 4, xx.astype(int) % 4][..., None] * 0.8) * 9
lit = np.clip(lit, 8, 255)

arena = to_arena < 0
alpha = np.where(arena, 0, 255).astype(np.uint8)
glow[arena] = 0
Image.fromarray(np.dstack([np.where(arena[..., None], 0, lit), alpha]).astype(np.uint8)).resize((W * 2, H * 2), Image.NEAREST).save(OUT + "Frame.png")

# ---- O que brilha sozinho
halo = blur(glow, 4) * 1.3 + glow * 0.55
halo[arena] = 0
halo = np.clip(halo, 0, 255)
halo[halo.max(-1) < 7] = 0
Image.fromarray(halo.astype(np.uint8)).convert("RGBA").save(OUT + "FrameGlow.png")

# ---- Por bloco: a luz que ele dá e a cor dele no mapa
small = lambda a: a.reshape(TH, CELL, TW, CELL, -1).mean((1, 3))
give = small(blur(glow, 3)) / 255 * 4.4
is_bone = small((bones & (high > 14)).astype(np.float32))[..., 0]
give += is_bone[..., None] * np.array((0.40, 0.33, 0.31), np.float32)
# O acabamento pega um resto da luz do fogo, para as beiras do salão não sumirem no escuro
trims = small(((high >= 24) & ~bones).astype(np.float32))[..., 0]
give = np.maximum(give, trims[..., None] * np.array((0.42, 0.34, 0.30), np.float32))
give[small(arena.astype(np.float32))[..., 0] > 0.5] = 0
KINDS = [(74, 66, 84), (104, 94, 112), (214, 194, 158), (150, 106, 92), (150, 124, 226), (52, 45, 60)]  # rocha, pedra cortada, osso, acabamento, cristal, fundo
mean = small(color * np.clip(shade, 0.7, 1.1)[..., None])
kind = np.zeros((TH, TW), np.uint8)
kind[small((keep & (near > 0)).astype(np.float32))[..., 0] > 0.5] = 1
trim = small((high >= 24).astype(np.float32) * (~bones))[..., 0]
kind[trim > 0.45] = 3
kind[is_bone > 0.36] = 2
kind[small(glow)[..., 2] > 90] = 4
kind[small((wall | way).astype(np.float32))[..., 0] > 0.5] = 5
cells = np.zeros((TH * 2, TW, 4), np.uint8)
cells[:TH, :, :3] = np.clip(give, 0, 1) * 255
cells[TH:, :, 0] = kind
cells[TH:, :, 1] = np.where(small(halo).max(-1) > 0, 255, 0)
cells[..., 3] = 255
Image.fromarray(cells).save(OUT + "FrameCells.png")

# ---- A folha de blocos comuns: a mesma rocha, 16x16 com 2 de vão, igual às do Terraria
plain = np.zeros((270, 288, 4), np.uint8)
whole = np.repeat(np.repeat(np.clip(sheet(ROCK) * np.array((0.80, 0.74, 0.84)) * 0.86, 0, 255), 2, 0), 2, 1)
for j in range(15):
    for i in range(16):
        y, x = j * 16 % 256, i * 16 % 256
        plain[j * 18:j * 18 + 16, i * 18:i * 18 + 16, :3] = whole[y:y + 16, x:x + 16]
        plain[j * 18:j * 18 + 16, i * 18:i * 18 + 16, 3] = 255
Image.fromarray(plain).save(OUT + "Rock.png")
print("Frame.png", W * 2, "x", H * 2, "com", LONG, "pixels de espinha")

if "--ver" in sys.argv:
    # Uma prévia como o jogo mostra: com luz de fogo perto do vão
    near_light = np.clip(1.25 - np.maximum(0, np.minimum(to_arena, to_gallery)) / 78, 0.10, 1.1)
    add = blur(np.repeat(np.repeat(give, CELL, 0), CELL, 1), 9) * 1.5
    view = lit * np.clip(near_light[..., None] * np.array((1.0, 0.84, 0.78)) + add, 0, 1.15) + halo
    view[arena] = (46, 38, 58)
    Image.fromarray(np.clip(view, 0, 255).astype(np.uint8)).resize((W * 2, H * 2), Image.NEAREST).save("/tmp/quadro.png")
