"""Desenha em código os lugares da Pokédex: um para cada lugar em que um Pokémon pode viver.

Cada lugar tem três camadas de 328x128, uma embaixo da outra no arquivo: o fundo (céu e o que está longe), o meio (o que
está perto e o chão em que o Pokémon pisa, na linha 104) e a frente (sombras nos cantos, que dão profundidade). A aurora, as
estrelas, a chuva, os vaga-lumes e o resto que se mexe são desenhados pelo mod (Content/GUI/Dex/DexPaint.cs).

Rodar da raiz do repo: python3 tools/gui/draw_dex.py [--ver /tmp/lugares.png]
Grava Pokerraria/Assets/GUI/Dex/<Lugar>.png, com os nomes que Content/GUI/Dex/DexPlaces.cs usa, e Marks.png, com os desenhos
pequenos dos botões (13x13 cada um, na ordem de DexPaint.Mark). Na janela pequena (1080p) só aparecem as linhas de 54 para baixo.
"""
import os
import sys
import zlib

import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/GUI/Dex/"
W, H = 328, 128
FLOOR = 104

yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16 + 1 / 32
dots = np.tile(BAYER, (H // 4, W // 4))


def rng(name):
    return np.random.default_rng(zlib.crc32(name.encode()))


def noise(seed, cells, stretch=(1, 1)):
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


def line(seed, cells):
    """O mesmo, mas uma linha só: um número por coluna."""
    r, out, total = np.random.default_rng(seed), np.zeros(W, np.float32), 0.0
    x = np.arange(W, dtype=np.float32)
    for o, c in enumerate(cells):
        g = r.random(int(W / c) + 3).astype(np.float32)
        i = (x / c).astype(int)
        f = x / c - i
        f = f * f * (3 - 2 * f)
        out += (g[i] * (1 - f) + g[i + 1] * f) * 0.5 ** o
        total += 0.5 ** o
    return out / total


def c(*colors):
    return np.array([[int(h[i:i + 2], 16) for i in (0, 2, 4)] for h in colors], np.float32)


class Layer:
    def __init__(self):
        self.rgb = np.zeros((H, W, 3), np.float32)
        self.a = np.zeros((H, W), bool)

    def fill(self, mask, light, tones, soft=1.0):
        """Pinta a máscara com os tons, do escuro ao claro, pela luz de 0 a 1. Um tom passa para o outro em pontos."""
        n = len(tones)
        v = np.clip(light, 0, 0.9999) * n - 0.5
        step = np.clip(np.floor(v + 0.5 + (dots - 0.5) * soft), 0, n - 1).astype(int)
        self.rgb[mask] = tones[step][mask]
        self.a |= mask

    def flat(self, mask, color):
        self.rgb[mask] = color
        self.a |= mask

    def tint(self, amount, color):
        """Mistura uma cor por cima do que já tem, em pontos (amount de 0 a 1 por pixel)."""
        on = self.a & (amount > 0)
        k = np.clip(np.floor(amount * 6 + dots) / 6, 0, 1)[..., None]
        self.rgb[on] = (self.rgb * (1 - k) + np.asarray(color, np.float32) * k)[on]

    def glow(self, amount, color):
        k = np.clip(np.floor(amount * 7 + dots) / 7, 0, 1)[..., None]
        self.rgb[self.a] = np.minimum(self.rgb + np.asarray(color, np.float32) * k, 255)[self.a]

    def image(self):
        out = np.zeros((H, W, 4), np.uint8)
        out[..., :3] = np.clip(self.rgb, 0, 255)
        out[..., 3] = np.where(self.a, 255, 0)
        out[~self.a] = 0
        return out


NOTHING = np.zeros((H, W), bool)


# O que tem em cada lugar -----------------------------------------------------

def sky(tones, bottom=100, soft=1.6):
    s = Layer()
    s.fill(~NOTHING, np.clip(yy / bottom, 0, 1), tones, soft)
    return s


def moon(l, x, y, r, tones, halo=0.5, crescent=None):
    d = np.hypot(xx - x, yy - y)
    l.glow(np.clip(1 - (d - r) / (r * 2.6), 0, 1) ** 2 * halo * (d > r), tones[-2])
    disc = d <= r
    if crescent:
        disc &= np.hypot(xx - x - crescent * r, yy - y + r * 0.25) > r * 0.86
    crater = noise(int(x * 7 + y), (7, 3))
    l.fill(disc, 0.95 - crater * 0.55 + (x - xx) / r * 0.12, tones[1:], 0.8)


def ridge(l, top, tones, fade=60, light=-1, rough=None, rim=True):
    """Uma serra: top é a altura de cada coluna. Mais clara em cima e do lado da luz."""
    mask = yy >= np.round(top)[None, :]
    slope = np.gradient(np.convolve(np.pad(top, 4, "edge"), np.ones(9) / 9, "valid"))
    lit = 0.5 + np.clip(slope * light, -1, 1)[None, :] * 0.4
    v = lit * (1 - np.clip((yy - top[None, :]) / fade, 0, 1) * 0.75)
    if rough is not None:
        v = v + (rough - 0.5) * 0.7
    l.fill(mask, v, tones, 1.2)
    if rim:
        l.flat(mask & (yy < np.round(top)[None, :] + 1) & (lit > 0.5), tones[-1] * 1.12)
    return mask


def pine(l, x, base, h, tones, snow=None, seed=0):
    r = np.random.default_rng(int(seed * 131 + x * 7 + h))
    w = h * 0.3
    l.fill((np.abs(xx - x) < max(0.8, h * 0.03)) & (yy < base) & (yy > base - h * 0.2), 0.3 - (xx - x) * 0.2, tones[:2])
    tiers = max(3, int(h / 8))
    for i in range(tiers):
        t0, t1 = base - h + h * 0.86 * i / tiers * 0.92, base - h + h * 0.9 * (i + 1.35) / tiers
        t1 = min(t1, base - h * 0.1)
        part = (yy - t0) / max(1, t1 - t0)
        half = part * w * (0.42 + 0.58 * (i + 1) / tiers) + 0.6
        jag = (np.floor(xx + i * 3) % 4 < 2) * 1.6 * part
        m = (part >= 0) & (part <= 1) & (np.abs(xx - x) <= half) & (yy <= t1 - jag)
        v = 0.62 - (xx - x) / (half + 1) * 0.38 - part * 0.34 + (r.random() - 0.5) * 0.1
        l.fill(m, v, tones)
        if snow is not None:
            l.fill(m & (part < 0.5 + 0.12 * np.sin(xx * 1.3 + i)) & (xx - x < half * 0.55), v + 0.3, snow)


def blobs(l, circles, tones, seed=0, light=(-0.6, -0.8), cells=(5, 3), grain=0.35):
    """Uma copa de árvore, uma nuvem, uma moita: vários círculos juntos, cada um com a sua luz."""
    n = noise(seed, cells)
    mask, v = np.zeros((H, W), bool), np.full((H, W), -1, np.float32)
    for x, y, r in circles:
        dx, dy = (xx - x) / r, (yy - y) / r
        d = np.hypot(dx, dy)
        m = d <= 1 + (n - 0.5) * 0.25
        k = 0.5 + (dx * light[0] + dy * light[1]) * 0.5 - (1 - np.sqrt(np.clip(1 - d * d, 0, 1))) * 0.1
        v = np.where(m, np.maximum(v * 0.55, k), v)
        mask |= m
    l.fill(mask, v + (n - 0.5) * grain, tones)
    return mask


def tree(l, x, base, h, trunk, leaves, seed=0, wide=1.0):
    r = np.random.default_rng(seed)
    w = max(1.2, h * 0.055)
    bend = np.sin((base - yy) / h * 2.4 + seed) * h * 0.04
    root = np.clip(1 - (base - yy) / (h * 0.16), 0, 1) ** 2 * w * 1.4
    m = (np.abs(xx - x - bend) <= w + root) & (yy <= base) & (yy > base - h * 0.75)
    l.fill(m, 0.6 - (xx - x - bend) / (w + root + 0.5) * 0.45 + (noise(seed + 5, (3,), (1, 3)) - 0.5) * 0.5, trunk)
    cs = [(x + np.cos(a) * h * 0.24 * wide * (0.5 + r.random() * 0.6), base - h * 0.72 + np.sin(a) * h * 0.16 * (0.5 + r.random() * 0.6), h * (0.12 + r.random() * 0.07))
          for a in np.linspace(0, 6.28, 9)[:-1]]
    cs.append((x, base - h * 0.76, h * 0.2))
    blobs(l, cs, leaves, seed)


def grass(l, y, tones, seed, height=4, step=1.0, where=None):
    """Tufos na beira do chão."""
    r = np.random.default_rng(seed)
    for x in np.arange(0, W, step):
        if where is not None and not where(x):
            continue
        h = 1 + r.random() ** 2 * height
        lean = (r.random() - 0.5) * 1.4
        for k in range(int(h) + 1):
            px, py = int(x + lean * k / 2), int(y - k)
            if 0 <= px < W and 0 <= py < H:
                l.rgb[py, px] = tones[min(len(tones) - 1, int(len(tones) * (0.35 + 0.6 * k / (h + 1))))]
                l.a[py, px] = True


def soil(l, top, tones, seed, cells=(9, 4), skin=None, thick=5, soft=1.0):
    """O chão: uma pele por cima (grama, areia, neve) e a terra embaixo."""
    top = np.full(W, float(top)) if np.isscalar(top) else top
    m = yy >= np.round(top)[None, :]
    n = noise(seed, cells, (1.8, 1))
    depth = yy - top[None, :]
    l.fill(m, 0.62 - depth / 40 + (n - 0.5) * 0.75, tones, soft)
    if skin is not None:
        edge = thick + (line(seed + 2, (6, 3)) - 0.5)[None, :] * thick * 1.5
        l.fill(m & (depth < edge), 0.95 - depth / edge * 0.75 + (n - 0.5) * 0.4, skin, soft)
    return m


def rocks(l, seed, count, tones, y=(FLOOR + 6, H), size=(2, 6)):
    r = np.random.default_rng(seed)
    for _ in range(count):
        x, py, s = r.random() * W, y[0] + r.random() * (y[1] - y[0]), size[0] + r.random() * (size[1] - size[0])
        d = np.hypot((xx - x) / 1.5, yy - py)
        l.fill(d <= s, 0.55 - (yy - py) / s * 0.4 - (xx - x) / s * 0.2, tones)


def crystal(l, x, base, h, w, lean, tones):
    """Um cristal de pé, com três faces."""
    t = (base - yy) / h
    mid = x + lean * (base - yy)
    half = np.where(t < 0.72, w * (0.75 + 0.35 * t), w * (1 - t) / 0.28 * 1.0)
    d = (xx - mid) / np.maximum(half, 0.01)
    m = (t >= 0) & (t <= 1) & (np.abs(d) <= 1)
    v = np.where(d < -0.25, 0.92, np.where(d < 0.35, 0.6, 0.22)) + t * 0.12 - 0.08
    l.fill(m, v, tones, 0.5)
    l.flat(m & (np.abs(d + 0.25) * half < 0.6) & (t < 0.8), tones[-1] * 1.05)
    return m


def spikes(l, seed, tones, down=True, base=0.0, count=16, height=(10, 34), width=(4, 10), clear=None):
    """Estalactites ou estalagmites."""
    r = np.random.default_rng(seed)
    n = noise(seed + 1, (5, 2.5), (1, 2.4))
    for i in range(count):
        x = (i + r.random()) * W / count
        h, w = height[0] + r.random() ** 1.6 * (height[1] - height[0]), width[0] + r.random() * (width[1] - width[0])
        if clear is not None and clear[0] < x < clear[1]:
            h *= 0.35
        t = ((yy - base) if down else (base - yy)) / h
        half = w * np.clip(1 - t, 0, 1) ** 0.8 * (0.85 + n * 0.4)
        m = (t >= 0) & (t <= 1) & (np.abs(xx - x - np.sin(yy * 0.2 + i)) <= half)
        l.fill(m, 0.6 - (xx - x) / (half + 0.5) * 0.4 - t * 0.12 + (n - 0.5) * 0.5, tones)


def branch(l, x, y, angle, length, width, color, r, depth=0):
    for k in range(int(length)):
        x += np.cos(angle)
        y += np.sin(angle)
        angle += (r.random() - 0.5) * 0.16
        half = max(0.5, width * (1 - k / length * 0.45))
        m = (np.abs(xx - x) <= half) & (np.abs(yy - y) <= max(0.5, half * 0.8))
        l.fill(m, 0.65 - (xx - x) / (half + 0.4) * 0.4, color)
    if depth < 4 and length > 5:
        for side in (-1, 1):
            if r.random() < 0.92:
                branch(l, x, y, angle + side * (0.35 + r.random() * 0.4), length * (0.55 + r.random() * 0.2), width * 0.6, color, r, depth + 1)


def corners(l, tones, seed, up=26, reach=70, flip=False):
    """Um volume escuro nos dois cantos de baixo (ou de cima), que fica na frente de tudo."""
    n = line(seed, (14, 6, 3))
    x = np.arange(W)
    side = np.clip(1 - np.minimum(x, W - 1 - x) / reach, 0, 1) ** 1.7
    h = side * up * (0.7 + n * 0.6)
    top = h if flip else H - h
    m = (yy <= top[None, :] - 1) if flip else (yy >= top[None, :])
    l.fill(m & (h[None, :] > 1), 0.35 + (noise(seed + 1, (6, 3)) - 0.5) * 0.6 + np.clip(1 - np.abs(yy - top[None, :]) / 5, 0, 1) * 0.35, tones)
    return h


def fern(l, x, y, n, size, tones, seed):
    q = np.random.default_rng(seed)
    for a in np.linspace(-2.7, -0.44, n):
        px, py = float(x), float(y)
        ln = size * (0.7 + q.random() * 0.4)
        for k in range(int(ln)):
            t = k / ln
            px += np.cos(a) * (1 + t * 0.2)
            py += np.sin(a) + t * 1.25
            w = np.sin(min(1, t * 1.15 + 0.12) * np.pi) * size * 0.09 + 0.4
            m2 = (np.abs(xx - px) < 0.8) & (np.abs(yy - py) <= w)
            l.fill(m2, 0.4 + (py - yy) / (w + 1) * 0.4 + 0.2 * t, tones)


def vine(l, x, n, tones, seed):
    """Um cipó pendurado no teto, com folhas dos dois lados."""
    l.flat((np.abs(xx - x - np.sin(yy * 0.12 + x) * 1.4) < 0.6) & (yy < n), tones[0])
    for k in range(8 + seed % 3, int(n), 5):
        l.flat(np.abs(xx - x - np.sin(k * 0.12 + x) * 1.4 - (1 if k % 2 else -1)) + np.abs(yy - k) <= 1.2, tones[1])


def cloud(l, x, y, w, tones, seed):
    r = np.random.default_rng(seed)
    n = max(4, int(w / 7))
    cs = [(x + (i / (n - 1) - 0.5) * w, y - np.sin(i / (n - 1) * np.pi) * w * 0.12 * (0.5 + r.random()), w * (0.08 + 0.1 * np.sin(i / (n - 1) * np.pi)) + 1.5) for i in range(n)]
    keep = l.rgb.copy(), l.a.copy()
    blobs(l, cs, tones, seed, cells=(8, 4), grain=0.3)
    under = yy > y + w * 0.05
    l.rgb[under], l.a[under] = keep[0][under], keep[1][under]


# Os lugares ------------------------------------------------------------------

PLACES = {}


def place(f):
    PLACES[f.__name__] = f
    return f


NIGHT = c("0b0d2c", "10143c", "161d50", "1e2b66", "2a3f7c", "3a5a90", "4f7aa0")
MOON = c("8a90c0", "c8cce8", "e8e6f0", "fff8e6", "fffdf4")
WOOD = c("1c1420", "2c1f2a", "433036", "5c4444", "7a5c50")
STONE = c("14141f", "20212f", "2f3142", "424659", "595f74", "767d90")


def woods(name, tones, leaves, moon_at=(246, 26, 11), ground=None, skin=None, tall=1.0, far=None, light=MOON, rising=False):
    """Um bosque de noite. Com rising, a lua acaba de nascer: enorme, baixa e sem nada na frente dela."""
    s = sky(tones)
    moon(s, *moon_at, light, 0.42 if rising else 0.5)
    far = far if far is not None else (tones[3] * 0.8 + tones[4] * 0.2, tones[3] * 0.6 + tones[5] * 0.3)
    ridge(s, (98 if rising else 66) - line(zlib.crc32(name.encode()), (70, 28, 11)) * (18 if rising else 34), np.array([far[0] * 0.8, far[0], far[1]]), 50)
    m = Layer()
    r = rng(name)
    back = leaves[:4] * 0.72 + tones[4] * 0.16
    for x in np.sort(r.random(26)) * W:
        base, h = 92 + r.random() * 6, (24 + r.random() * 24) * tall
        if not rising or abs(x - moon_at[0]) > moon_at[2] * 1.5:
            pine(m, x, base, h, back, seed=x)
    ridge(m, 92 - line(7, (40, 15)) * 7, back[:3], 30, rim=False)
    for x, h, k in ((24, 80, 1), (62, 58, 2), (288, 86, 3), (318, 66, 4)):
        tree(m, x, 101, h * tall, WOOD, leaves, int(k + zlib.crc32(name.encode()) % 90))
    soil(m, FLOOR - 1.5 - line(3, (50, 20)) * 2, ground if ground is not None else c("1d1420", "2b1c26", "3b2730", "4d343a", "60443f"), 11, skin=skin if skin is not None else leaves[1:], thick=6)
    grass(m, FLOOR - 1, leaves[1:], 5, 4, 1.4)
    f = Layer()
    corners(f, leaves[:2] * 0.45, 9, 22, 66)
    grass(f, H - 4, leaves[:3] * 0.5, 6, 15, 2.2, lambda x: min(x, W - x) < 64)
    return s, m, f


@place
def Forest():
    return woods("Forest", NIGHT, c("0c2430", "11363a", "1a4d44", "2a6a4c", "47895a", "76ad68"))


@place
def Night():
    return woods("Night", c("070720", "0b0c30", "121444", "1c1f5c", "2c2f78", "454593", "6a63ae"), c("0c1636", "12224a", "1b3160", "2a4778", "44648e", "6c8cab"), (180, 34, 19))


@place
def FullMoon():
    return woods("FullMoon", c("070720", "0c0c34", "14164c", "202468", "343a86", "5358a2", "7f7cba"), c("0c1636", "12224a", "1b3160", "2a4778", "44648e", "6c8cab"), (204, 79, 25), rising=True)


@place
def BloodMoon():
    return woods("BloodMoon", c("0c0410", "18061a", "2a0a24", "420f2c", "621a34", "8a2c3c", "b84c48"), c("120a16", "1e101e", "301827", "482632", "683c40", "906054"), (204, 79, 25),
                 light=c("6e1420", "a8222c", "d63c3a", "ee5f4e", "ff9078"), rising=True)


@place
def Rain():
    s = sky(c("10141f", "18202f", "232d40", "303d52", "415066", "56677c", "6d7f92"))
    r = rng("Rain")
    grays = c("1a2230", "273244", "36445a", "495a70", "617388")
    for i in range(9):
        cloud(s, r.random() * W, 10 + r.random() * 30, 60 + r.random() * 60, grays * (0.7 + i * 0.045), i + 3)
    ridge(s, 74 - line(31, (80, 30, 12)) * 28, c("1c2836", "263546", "324456"), 40)
    m = Layer()
    leaves = c("0e2026", "15302f", "20443a", "2f5c47", "47775a", "6a9672")
    ridge(m, 95 - line(8, (60, 22)) * 14, leaves[:4] * 0.85, 26)
    for x in (18, 40, 296, 312):
        pine(m, x, 100, 54 + (x % 7) * 4, leaves[:5], seed=x)
    soil(m, FLOOR - 1 - line(3, (50, 20)) * 2, c("171620", "221f2a", "302a34", "40383e", "51494a"), 12, skin=leaves[1:], thick=6)
    # Juncos e folhas largas, pesados de água
    for x in (64, 70, 77, 250, 258, 264, 271):
        h = 13 + (x * 7 % 9)
        lean = np.clip((FLOOR - yy) / h, 0, 1) ** 2 * (4 if x < 164 else -4)
        m.fill((np.abs(xx - x - lean) < 0.8) & (yy < FLOOR) & (yy > FLOOR - h), 0.5 + 0 * xx, leaves[2:])
        m.fill((np.abs(xx - x - lean) < 1.6) & (yy < FLOOR - h + 6) & (yy > FLOOR - h), 0.6 - (xx - x - lean) * 0.2, WOOD[1:])
    grass(m, FLOOR - 1, leaves[1:], 5, 5, 1.5)
    f = Layer()
    corners(f, leaves[:2] * 0.45, 19, 20, 60)
    grass(f, H - 4, leaves[:3] * 0.5, 6, 17, 2.2, lambda x: min(x, W - x) < 60)
    return s, m, f


@place
def Surface():
    s = sky(c("141a4a", "20296a", "36408a", "5860a4", "8580b6", "b69cbc", "e6bcb6"))
    moon(s, 78, 28, 10, MOON, crescent=0.5)
    r = rng("Surface")
    for i in range(5):
        cloud(s, 30 + i * 66 + r.random() * 20, 34 + r.random() * 18, 40 + r.random() * 34, c("6a689e", "8d84b0", "b39fc0", "dcc0cc", "f6dcd6"), i + 40)
    ridge(s, 74 - line(51, (90, 36)) * 30, c("3c4382", "4d5290", "6468a0"), 40)
    m = Layer()
    green = c("173c44", "20574c", "2f7452", "4c945c", "7bb56c", "b0d486")
    ridge(m, 88 - line(52, (100, 40)) * 20, green[:4] * 0.8 + c("30386a")[0] * 0.2, 40)
    ridge(m, 99 - line(53, (80, 30)) * 13, green[:5] * 0.9, 30)
    for x, h in ((40, 40), (286, 52), (306, 34)):
        tree(m, x, 100, h, WOOD, green, int(x))
    soil(m, FLOOR - 1 - line(3, (50, 20)) * 2, c("2a1c24", "3a2830", "4e3638", "664a42", "7e6050"), 13, skin=green[1:], thick=6)
    grass(m, FLOOR - 1, green[2:], 5, 4, 1.3)
    for x in r.random(26) * W:
        h = 3 + r.random() * 5
        petal = c("ff8fb0", "ffd166", "f4f0ff", "a9b8ff")[int(r.random() * 4)]
        m.flat((np.abs(xx - x) < 0.6) & (yy > FLOOR - h) & (yy < FLOOR), green[2])
        m.flat(np.abs(xx - x) + np.abs(yy - FLOOR + h) <= 1.2, petal)
    f = Layer()
    corners(f, green[:2] * 0.5, 29, 18, 60)
    grass(f, H - 4, green[:3] * 0.55, 6, 14, 2.0, lambda x: min(x, W - x) < 60)
    return s, m, f


@place
def Jungle():
    s = sky(c("06181e", "0a262a", "103a38", "1a524a", "2c6e5a", "4a8c6c", "7aae84"), 110)
    moon(s, 164, 30, 15, c("5a8c80", "8ab8a0", "b8d8b8", "dcf0cc", "f2fbe0"), 0.6)
    ridge(s, 64 - line(61, (60, 24, 9)) * 34, c("133c3a", "1a4c44", "24604f"), 46)
    m = Layer()
    leaves = c("082020", "0c3228", "144a30", "226638", "3f8842", "78b04c", "b4d468")
    r = rng("Jungle")
    for x in np.sort(r.random(9)) * W:
        w = 2 + r.random() * 2
        m.fill((np.abs(xx - x - np.sin(yy * 0.05 + x) * 3) < w) & (yy < 100), 0.4 - (xx - x) / w * 0.25, leaves[:3])
    blobs(m, [(x, 6 + r.random() * 10, 12 + r.random() * 12) for x in np.linspace(-6, W + 6, 22)], leaves[:4], 62)
    ridge(m, 95 - line(63, (26, 10)) * 16, leaves[:4], 24)
    for x, h in ((20, 92), (300, 98)):
        tree(m, x, 102, h, c("16181c", "242622", "36362a", "4c4a34", "665f40"), leaves[:6], int(x), 1.4)
    soil(m, FLOOR - 1 - line(3, (50, 20)) * 2, c("1a1512", "28201a", "3a2d22", "4e3c2a", "644e34"), 14, skin=leaves[2:], thick=7)
    grass(m, FLOOR - 1, leaves[2:], 5, 6, 1.2)

    for i, x in enumerate((64, 92, 232, 262)):
        fern(m, x, 104, 7, 17 + i % 2 * 5, leaves[1:], i)
    # Cipós
    for x in (112, 140, 206, 246):
        n = 26 + r.random() * 26
        m.flat((np.abs(xx - x - np.sin(yy * 0.12 + x) * 1.4) < 0.6) & (yy < n), leaves[3])
        for k in range(8, int(n), 5):
            m.flat(np.abs(xx - x - np.sin(k * 0.12 + x) * 1.4 - (1 if k % 2 else -1)) + np.abs(yy - k) <= 1.2, leaves[4])
    f = Layer()
    corners(f, leaves[:2] * 0.5, 39, 24, 70)
    fern(f, 6, H + 2, 8, 44, leaves[:3] * 0.6, 77)
    fern(f, W - 8, H + 2, 8, 48, leaves[:3] * 0.6, 78)
    return s, m, f


@place
def Beach():
    s = sky(c("10143e", "1c215a", "343274", "5c4688", "94608e", "d08488", "ffb48a"), 78)
    moon(s, 96, 34, 13, MOON, 0.6)
    r = rng("Beach")
    for i in range(4):
        cloud(s, 190 + i * 40, 48 + r.random() * 12, 40 + r.random() * 26, c("4a3e78", "6e5086", "9c668e", "d28c94", "f8b8a0"), i + 70)
    # O mar, com o caminho da lua
    sea = yy >= 74
    s.fill(sea, 0.75 - (yy - 74) / 40 + (noise(71, (12, 5), (3, 0.45)) - 0.5) * 0.9, c("0e2248", "15346a", "22508a", "3a72a4", "6c9cba", "b4c4c8"), 0.8)
    path = np.exp(-((xx - 96) / (5 + np.clip(yy - 74, 0, 99) * 0.5)) ** 2) * (np.sin(yy * 2.4 + np.sin(xx * 0.5) * 1.5) > 0.1)
    s.fill(sea & (path > 0.35), path, c("9cb4d0", "d8e0e8", "fff8e0"))
    m = Layer()
    sand = c("6a4c56", "8e6a62", "b28c72", "d2b086", "ecd4a0", "fbeabf")
    shore = 96 + np.sin(np.arange(W) * 0.03) * 2.4 + line(72, (40, 16)) * 3
    m.fill((yy >= shore[None, :] - 3) & (yy < shore[None, :]), 0.8 + np.sin(xx * 0.4) * 0.2, c("7fb0c4", "c4dce0", "f6fbf4"))
    soil(m, shore, sand, 73, (16, 6, 3), skin=sand[2:], thick=7)
    for x, y0, k in ((52, 112, 0), (240, 115, 1), (150, 118, 2)):
        if k < 2:
            d = np.hypot((xx - x) / 1.2, yy - y0)
            a = np.arctan2(yy - y0, xx - x)
            m.fill((d < 3.4 * (0.62 + 0.38 * np.cos(a * 5 + 1.6))) & (yy < y0 + 4), 0.7 - (yy - y0) * 0.1, c("a84858", "d86a68", "ff9e84"))
        else:
            m.fill((np.hypot((xx - x) / 1.4, yy - y0) < 3) & (yy <= y0), 0.6 + np.sin(xx * 2) * 0.4, c("c89cb4", "ecc8d4", "fff0ee"))

    def palm(l, x, base, h, lean, trunk, leaf):
        for k in range(int(h)):
            t = k / h
            cx = x + lean * t * t * h
            w = 2.6 - t * 1.2
            l.fill((np.abs(xx - cx) <= w) & (np.floor(yy) == int(base - k)), 0.55 - (xx - cx) / w * 0.3 - (k % 4 == 0) * 0.3, trunk)
        tx, ty = x + lean * h, base - h
        for a in (-2.95, -2.5, -1.9, -1.2, -0.62, -0.18, 0.25, -3.4):
            px, py = tx, ty
            ln = 24
            for k in range(ln):
                t = k / ln
                px += np.cos(a)
                py += np.sin(a) * 0.8 + t * 1.2
                w = np.sin(min(1, t + 0.15) * np.pi) * 3.4 + 0.3
                l.fill((np.abs(xx - px) < 0.8) & (yy >= py - 0.6) & (yy <= py + w - (int(px) % 3 == 0) * 1.6), 0.75 - (yy - py) / (w + 1) * 0.6, leaf)

    leaf = c("0c2c3c", "14484a", "226a54", "42905c", "82b868")
    palm(m, 30, 108, 62, 0.22, c("2c1c30", "46303c", "684a48", "8a685a"), leaf)
    palm(m, 300, 110, 74, -0.2, c("2c1c30", "46303c", "684a48", "8a685a"), leaf)
    f = Layer()
    corners(f, sand[:3] * 0.42, 49, 18, 74)
    return s, m, f


@place
def Desert():
    s = sky(c("150f36", "271a50", "4a2a62", "7c4068", "b45f66", "e08c68", "ffc47e"), 92)
    moon(s, 238, 30, 12, c("b48a8c", "e0b8a0", "f4d8b8", "fff0d0", "fffae8"), 0.5)
    mesa = 78 - np.clip(np.sin(np.arange(W) * 0.021 + 0.6) * 3.4, -0.2, 1) * 26 - line(81, (14, 5)) * 4
    ridge(s, mesa, c("5a305c", "74405e", "985662"), 44, rough=noise(82, (4, 2), (6, 0.8)))
    m = Layer()
    sand = c("5c3448", "80504c", "aa7252", "cf985e", "ecc07a", "ffe2a4")
    for i, (y0, amp, seed) in enumerate(((90, 16, 83), (98, 10, 84))):
        x = np.arange(W)
        top = y0 - (np.sin(x * (0.02 + i * 0.012) + seed) * 0.5 + 0.5) ** 1.5 * amp
        ridge(m, top, sand[i:i + 4], 30, rough=noise(seed, (18, 5), (2, 0.35)))

    def cactus(l, x, base, h, tones):
        def arm(cx, y0, y1, w):
            m2 = (np.abs(xx - cx) <= w) & (yy <= y0) & (yy >= y1 - 0)
            m2 |= np.hypot(xx - cx, yy - y1) <= w
            l.fill(m2, 0.62 - (xx - cx) / (w + 0.3) * 0.35 - ((xx - cx).astype(int) % 2) * 0.16, tones)
        arm(x, base, base - h, 3.2)
        for side, y0, up in ((-1, 0.42, 0.3), (1, 0.58, 0.24)):
            a = x + side * 8
            l.fill((yy <= base - h * y0 + 2) & (yy >= base - h * y0 - 1.6) & ((xx - x) * side > 2) & ((xx - x) * side < 9), 0.45, tones)
            arm(a, base - h * y0 + 1, base - h * (y0 + up), 2.2)

    green = c("10303c", "1b4c48", "2f6c50", "57905c", "94b870")
    cactus(m, 46, 102, 40, green)
    cactus(m, 282, 103, 52, green)
    cactus(m, 306, 101, 24, green)
    soil(m, FLOOR - 1 - line(3, (60, 24)) * 2, sand, 85, (20, 7), skin=sand[2:], thick=7)
    ripple = np.sin(yy * 1.7 + np.sin(xx * 0.05) * 5 + line(86, (30,))[None, :] * 6) > 0.8
    m.tint(np.where((yy > FLOOR + 4) & ripple, 0.35, 0), sand[1])
    f = Layer()
    corners(f, sand[:3] * 0.36, 59, 20, 74)
    return s, m, f


@place
def Snow():
    s = sky(c("0a1034", "101c4c", "1a3068", "2c4c86", "4c74a4", "7ea2c2", "b8d0de"))
    moon(s, 72, 28, 12, MOON)
    ice = c("2c4478", "45649a", "6a8cb8", "9cbad4", "d0e2ee", "f6fcff")
    top = 60 - np.abs(np.sin(np.arange(W) * 0.026 + 0.8)) ** 0.7 * 34 - (line(91, (12, 5)) - 0.5) * 12
    m2 = ridge(s, top, c("2a3f74", "3a5488", "54719e"), 60, rough=noise(92, (6, 3)))
    s.fill(m2 & (yy < top[None, :] + 7 + (line(93, (5, 2.5)) * 12)[None, :]), 0.8 - (yy - top[None, :]) / 40, ice[2:])
    m = Layer()
    r = rng("Snow")
    pines = c("0e2340", "153254", "1f4766", "31627a", "52838f")
    for x in np.sort(r.random(18)) * W:
        pine(m, x, 95 + r.random() * 4, 22 + r.random() * 20, pines[:4], ice[1:4], x)
    ridge(m, 97 - line(94, (60, 24)) * 8, ice[1:5], 26)
    for x, h in ((22, 72), (46, 52), (290, 78), (314, 58)):
        pine(m, x, 103, h, pines, ice[2:], x)
    soil(m, FLOOR - 1.5 - line(3, (50, 20)) * 3, ice[:5], 95, (18, 7), skin=ice[3:], thick=8)
    f = Layer()
    corners(f, ice[:3] * 0.5, 69, 22, 72)
    return s, m, f


@place
def Space():
    s = sky(c("03030f", "060618", "0a0a28", "12103c", "1e1854", "30246e", "4a3488"), 128)
    n = noise(101, (60, 26, 11, 5), (1.7, 1))
    band = np.exp(-((yy - 60 + (xx - 164) * 0.16) / 30) ** 2)
    s.tint(np.clip(band * (n * 1.6 - 0.45), 0, 0.75), (112, 62, 156))
    s.tint(np.clip(band * (noise(102, (40, 16, 7), (1.7, 1)) * 1.8 - 0.8), 0, 0.6), (56, 134, 150))
    r = rng("Space")
    for _ in range(120):
        x, y0 = int(r.random() * W), int(r.random() * 100)
        s.rgb[y0, x] = c("6f76b8", "a8b0e0", "f4f0ff", "ffe6c0")[int(r.random() ** 1.6 * 4)]
    # Um planeta com anel
    d = np.hypot(xx - 252, yy - 36)
    ring = np.abs(np.hypot((xx - 252) * 0.5 + (yy - 36) * 0.18, (yy - 36) * 1.7 - (xx - 252) * 0.42) - 17) < 2.0
    s.fill(ring & ((yy - 36) - (xx - 252) * 0.25 < 0), 0.6 + np.sin(d) * 0.3, c("7a5c8c", "b08cae", "e4c4cc"))
    s.fill(d <= 19, 0.6 - (xx - 252) / 19 * 0.4 - (yy - 36) / 19 * 0.25 + np.sin((yy + xx * 0.25) * 0.7) * 0.12, c("241a50", "4a2c70", "7c4888", "b86c98", "ec9ca0", "ffd4b0"))
    s.fill(ring & ((yy - 36) - (xx - 252) * 0.25 >= 0), 0.6 + np.sin(d) * 0.3, c("7a5c8c", "b08cae", "e4c4cc"))
    m = Layer()
    fluff = c("4a4a86", "6d6ea6", "979ac6", "c4c8e2", "eceef8", "ffffff")
    cloud(m, 50, 88, 70, fluff[:4] * 0.8, 103)
    cloud(m, 290, 84, 80, fluff[:4] * 0.8, 104)
    # Uma ilha no meio das nuvens
    away = np.abs(np.arange(W) - 164)
    isle = FLOOR - 1.5 - line(3, (50, 20)) * 2 + np.clip(away - 84, 0, 99) ** 2 / 130
    under = FLOOR + 4 + np.sqrt(np.clip(1 - (away / 122) ** 2, 0, 1)) * 17 + (line(105, (16, 6)) - 0.5) * 9
    body = (yy >= isle[None, :]) & (yy <= under[None, :]) & (np.abs(xx - 164) < 120)
    m.fill(body, 0.6 - (yy - FLOOR) / 26 + (noise(106, (7, 3)) - 0.5) * 0.8, c("1c1840", "2c2658", "443a74", "62548e", "8474a8"))
    green = c("1c4a5c", "2a6e6c", "46947c", "78bc8c", "b6e0a4")
    m.fill(body & (yy < isle[None, :] + 5 + (line(107, (5, 2)) * 4)[None, :]), 0.95 - (yy - FLOOR) / 9, green)
    grass(m, FLOOR - 1, green[1:], 5, 4, 1.4, lambda x: abs(x - 164) < 86)
    r2 = np.random.default_rng(9)
    for i in range(9):
        cloud(m, i * 44 - 10, 131 + r2.random() * 4 - abs(i - 4) * 1.6, 56, fluff[1:], 110 + i)
    f = Layer()
    cloud(f, 6, 126, 90, fluff[:4] * 0.62, 120)
    cloud(f, W - 6, 127, 96, fluff[:4] * 0.62, 121)
    return s, m, f


@place
def Underworld():
    s = sky(c("120208", "24060c", "42100e", "6e1e12", "a43a16", "dc6820", "ffa83c"), 112)
    ash = c("16060c", "240c10", "381614", "54241a")
    x = np.arange(W)
    for i, (y0, seed) in enumerate(((56, 131), (74, 132))):
        blocks = np.repeat(np.random.default_rng(seed).random(W // 8 + 1), 8)[:W]
        top = y0 - (blocks > 0.52) * blocks * (36 - i * 8) - line(seed, (40, 16)) * 12
        l2 = s
        mask = yy >= np.round(top)[None, :]
        l2.fill(mask, 0.62 - (yy - top[None, :]) / 60 + (noise(seed, (4, 2)) - 0.5) * 0.4, ash[:3] * (1.35 - i * 0.35), 1.0)
        # Janelas acesas nas ruínas
        lights = (np.floor(xx / 3) % 3 == 1) & (np.floor(yy / 4) % 3 == 1) & (np.repeat(np.repeat(np.random.default_rng(seed + 5).random((H // 12 + 1, W // 9 + 1)), 12, 0), 9, 1)[:H, :W] > 0.82)
        l2.flat(mask & lights & (yy > top[None, :] + 4) & (yy < 84), c("ffb04a")[0])
    # Quedas de lava
    lava = c("8a1c0c", "d2440e", "ff8a1e", "ffc84a", "fff2a0")
    for lx, w in ((92, 4), (226, 6)):
        m2 = (np.abs(xx - lx - np.sin(yy * 0.1) * 0.8) < w) & (yy > 20) & (yy < 96)
        s.fill(m2, 0.92 - np.abs(xx - lx) / w * 0.62 + (noise(int(lx), (3, 1.5), (0.8, 7)) - 0.5) * 1.1, lava)
        s.glow(np.clip(1 - np.abs(xx - lx) / 26, 0, 1) ** 2 * 0.5 * (yy > 14), (120, 50, 10))
    s.fill(yy >= 92, 0.85 - (yy - 92) / 30 + (noise(133, (12, 5), (2.6, 0.5)) - 0.5) * 0.8, lava)
    m = Layer()
    spikes(m, 134, ash * 0.75, True, 0, 18, (8, 34), (5, 11))
    rock = c("1a0a10", "2c1216", "42201e", "5e3028", "80463a")
    x = np.arange(W)
    edge = np.clip((np.abs(x - 164) - 118) / 12, 0, 1) * 30
    soil(m, FLOOR - 1 - line(3, (40, 15)) * 2 + edge, rock, 135, (8, 4))
    # Fendas acesas no chão
    veins = np.abs(noise(136, (14, 7), (1.6, 1)) - 0.5) < 0.018
    m.fill(m.a & veins & (yy > FLOOR + 1), 0.6 + noise(137, (5,)) * 0.5, lava[1:])
    m.glow(np.clip(1 - np.abs(noise(136, (14, 7), (1.6, 1)) - 0.5) / 0.07, 0, 1) * 0.35 * (yy > FLOOR), (150, 50, 10))
    for x0, h, w, lean in ((40, 30, 7, 0.12), (56, 18, 5, -0.1), (270, 38, 8, -0.14), (288, 22, 6, 0.1)):
        t = (FLOOR + 2 - yy) / h
        half = w * np.clip(1 - t, 0, 1) ** 0.9
        m.fill((t >= 0) & (np.abs(xx - x0 - lean * (FLOOR - yy)) <= half), 0.65 - (xx - x0) / (half + 1) * 0.4, rock)
    f = Layer()
    corners(f, rock[:2] * 0.6, 79, 24, 70)
    spikes(f, 138, rock[:2] * 0.6, False, H, 14, (6, 26), (5, 9), (70, W - 70))
    return s, m, f


@place
def Meteorite():
    s = sky(c("090618", "120a2a", "20103e", "341852", "522464", "7c3a72", "ae5a78"))
    moon(s, 60, 24, 9, MOON, crescent=-0.5)
    ridge(s, 74 - line(141, (70, 26, 10)) * 26, c("2a1848", "381f54", "4c2a60"), 44)
    m = Layer()
    x = np.arange(W)
    earth = c("1a1020", "2a1a2c", "3e2638", "563444", "704850")
    bowl = 86 + np.clip(1 - np.abs(x - 164) / 120, 0, 1) ** 0.6 * 14 - line(142, (24, 9)) * 6
    ridge(m, bowl, earth[:4], 30, rough=noise(143, (6, 3)))
    # O meteorito meio enterrado
    hot = c("2c0e1e", "521826", "8a2c2a", "c8502c", "ff8c3a", "ffd070")
    d = np.hypot((xx - 238) / 1.15, yy - 84) / (22 + (noise(144, (9, 4)) - 0.5) * 9)
    n = noise(145, (8, 4))
    m.glow(np.clip(1.5 - d, 0, 1) * 0.5, (110, 40, 20))
    m.fill(d <= 1, 0.52 - (xx - 238) / 60 - (yy - 84) / 60 + (n - 0.5) * 0.5, hot[:4])
    m.fill((d <= 0.97) & (np.abs(noise(146, (11, 5)) - 0.5) < 0.05), 0.7 + n * 0.4, hot[3:])
    for x0, w in ((64, 7), (90, 4), (292, 6)):
        dd = np.hypot((xx - x0) / 1.3, yy - FLOOR + w * 0.4) / w
        m.fill(dd <= 1, 0.6 - (xx - x0) / w * 0.3 - (yy - FLOOR) / w * 0.2, hot[:4])
        m.fill((dd <= 0.7) & (np.abs(n - 0.5) < 0.06), 0.8 + 0 * n, hot[3:])
    soil(m, FLOOR - 1 - line(3, (40, 16)) * 2, earth, 147, (8, 4), skin=c("3a2036", "54303e", "7a4644", "a0644e"), thick=4)
    f = Layer()
    corners(f, earth[:2] * 0.5, 89, 24, 72)
    return s, m, f


def cave(name, tones, back_tones, count=18, depth=0.0):
    """O vão de uma caverna: parede de fundo com relevo, teto e chão de pedra."""
    seed = zlib.crc32(name.encode()) % 9000
    s = Layer()
    n = noise(seed, (34, 15, 6, 3), (1.3, 1))
    hole = np.exp(-(((xx - 164) / 120) ** 2 + ((yy - 66) / 46) ** 2))
    s.fill(~NOTHING, 0.12 + hole * 0.62 + (n - 0.5) * 0.75, back_tones, 1.3)
    m = Layer()
    top = 15 + line(seed + 1, (40, 16, 6)) * 14 - np.clip(1 - np.abs(np.arange(W) - 164) / 130, 0, 1) * 10
    m.fill(yy <= top[None, :], 0.2 + (yy / np.maximum(top, 1)[None, :]) * 0.5 + (noise(seed + 2, (7, 3)) - 0.5) * 0.7, tones[:4])
    spikes(m, seed + 3, tones[:5], True, 8, count, (12, 40), (4, 9), (100, 228))
    spikes(m, seed + 4, tones[:4] * 0.85, False, 102, 14, (6, 26), (5, 9), (84, 244))
    return s, m, seed


@place
def Caverns():
    s, m, k = cave("Caverns", STONE, c("0a0b16", "10131f", "19202f", "253043", "344459", "4a5e72"))
    # Um lago no fundo, com um fio de luz
    s.fill((yy > 88 + np.clip(np.abs(xx - 176) - 60, 0, 99) ** 1.5 * 0.09 + (noise(154, (9, 4)) - 0.5) * 3), 0.6 + (noise(151, (10, 4), (3, 0.5)) - 0.5) * 1.1, c("12263e", "1c3e5a", "2e6078", "5c98a4"))
    beam = np.clip(1 - np.abs(xx - 190 - (yy - 60) * 0.35) / (8 + yy * 0.12), 0, 1) * np.clip(1 - yy / 120, 0, 1)
    s.glow(beam * 0.55, (110, 150, 170))
    soil(m, FLOOR - 1.5 - line(3, (34, 13)) * 3, STONE, 152, (9, 4), skin=STONE[2:], thick=4)
    rocks(m, 153, 9, STONE[1:], (FLOOR - 1, FLOOR + 3), (2, 5))
    f = Layer()
    corners(f, STONE[:2] * 0.55, 99, 26, 74)
    corners(f, STONE[:2] * 0.55, 98, 20, 60, True)
    return s, m, f


@place
def Underground():
    dirt = c("1c100e", "2c1a16", "432920", "5c3a2a", "7a5038", "9c6c4a")
    s, m, k = cave("Underground", dirt, c("120a0c", "1c1012", "2a1918", "3c2520", "523329", "6a4636"), 12)
    r = rng("Underground")
    # Raízes, e pedras presas na parede
    for x in (36, 74, 120, 216, 252, 300):
        branch(m, x, 12, 1.57 + (r.random() - 0.5) * 0.5, 16 + r.random() * 10, 1.4, c("4a3024", "6c4a34", "8e6a48"), r, 2)
    rocks(s, 161, 26, STONE[1:5] * 0.8, (24, 92), (2, 6))
    soil(m, FLOOR - 1.5 - line(3, (34, 13)) * 3, dirt, 162, (9, 4), skin=dirt[2:], thick=4)
    rocks(m, 163, 12, STONE[1:], (FLOOR + 6, H), (2, 4))
    # Tochas
    for x in (70, 262):
        m.fill((np.abs(xx - x) < 1.2) & (yy > 74) & (yy < 86), 0.5 + 0 * xx, WOOD[2:])
        d = np.hypot(xx - x, yy - 70)
        for l2 in (s, m):
            l2.glow(np.clip(1 - d / 46, 0, 1) ** 1.6 * 0.8, (130, 74, 24))
        m.fill((np.hypot((xx - x) * 1.6, yy - 70) < 4.4) & (yy < 75), 0.9 - np.abs(xx - x) / 4 - (70 - yy) / 12, c("d8481c", "ff8c2c", "ffd060", "fff6c0"))
    f = Layer()
    corners(f, dirt[:2] * 0.55, 109, 24, 72)
    corners(f, dirt[:2] * 0.55, 108, 18, 60, True)
    return s, m, f


@place
def UndergroundJungle():
    mud = c("100f10", "1c1814", "2c251c", "3f3324", "56452f", "705c3c")
    leaves = c("082020", "0c3228", "144a30", "226638", "3f8842", "78b04c", "b4d468")
    s, m, k = cave("UndergroundJungle", mud, c("040e10", "081a18", "0e2a22", "173e2c", "255637", "3c744a"), 14)
    r = rng("UndergroundJungle")
    # Raízes na parede e musgo em toda a beira do teto
    for x in (58, 130, 206, 274):
        branch(s, x, 10, 1.57 + (r.random() - 0.5) * 0.7, 22 + r.random() * 12, 1.8, c("123026", "1c4430", "2a5a3a"), r, 1)
    edge = m.a & ~np.roll(m.a, -3, 0) & (yy < 60)
    m.fill(edge, 0.55 + (noise(191, (5, 2)) - 0.5) * 0.9, leaves[2:])
    # Uma colmeia no canto, com a luz do mel
    comb = c("4a2408", "7c420c", "b86a14", "e89c28", "ffd060")
    for l2 in (s, m):
        l2.glow(np.clip(1 - np.hypot(xx - 244, yy - 62) / 60, 0, 1) ** 1.6 * 0.6, (120, 66, 14))
    n = noise(192, (6, 3))
    m.fill((np.abs(xx - 244 - np.sin(yy * 0.2) * 0.8) < 1.6) & (yy < 46), 0.6 - (xx - 244) * 0.2, leaves[1:5])
    for y0, w0 in ((44, 14), (52, 21), (61, 23), (70, 19), (78, 11)):
        d = np.hypot((xx - 244) / w0, (yy - y0) / 7.5)
        m.fill(d <= 1, 0.62 - (xx - 244) / w0 * 0.3 - (yy - y0) / 7.5 * 0.3 + (n - 0.5) * 0.35, comb[:4])
    for x0, y0 in ((236, 53), (251, 60), (242, 70)):
        m.fill(np.hypot((xx - x0) / 1.2, yy - y0) <= 2.6, 0.9 - (yy - y0) * 0.08, comb[2:])
    m.fill((np.abs(xx - 242) <= 1.1) & (yy > 83) & (yy < 95), 0.9 - (yy - 83) / 20, comb[2:])
    soil(m, FLOOR - 1.5 - line(3, (34, 13)) * 3, mud, 193, (9, 4), skin=leaves[2:], thick=6)
    grass(m, FLOOR - 1, leaves[2:], 5, 5, 1.3)
    for i, x in enumerate((30, 62, 236, 268)):
        fern(m, x, 104, 7, 16 + i % 2 * 6, leaves[1:], i + 4)
    for i, x in enumerate((44, 78, 104, 142, 190, 216, 288)):
        vine(m, x, 24 + r.random() * 30, leaves[3:5], i)
    # Flores da selva, a única coisa cor-de-rosa lá embaixo
    for x in (84, 272):
        m.flat((np.abs(xx - x) < 0.6) & (yy > FLOOR - 9) & (yy < FLOOR), leaves[4])
        d = np.hypot(xx - x, yy - FLOOR + 10)
        m.fill(d <= 3.1, 0.9 - d / 5, c("a02860", "e8508c", "ff9cb8", "ffe0a0"))
    f = Layer()
    corners(f, leaves[:2] * 0.5, 139, 24, 72)
    corners(f, leaves[:2] * 0.5, 138, 18, 60, True)
    fern(f, 4, H + 2, 8, 42, leaves[:3] * 0.6, 79)
    return s, m, f


@place
def UndergroundSnow():
    ice = c("182a54", "284478", "42699e", "6c98c0", "a6cbdf", "e2f4fa", "ffffff")
    s, m, k = cave("UndergroundSnow", ice[:5], c("060c24", "0b1838", "122850", "1c3e6c", "2e5c8a", "4c80a8"), 26)
    r = rng("UndergroundSnow")
    # A luz que atravessa o gelo, de cima
    for x0, w0, k0 in ((132, 9, 0.5), (164, 15, 0.8), (208, 7, 0.45)):
        beam = np.clip(1 - np.abs(xx - x0 - (yy - 60) * -0.22) / (w0 + yy * 0.1), 0, 1) * np.clip(1 - yy / 118, 0, 1)
        s.glow(beam * k0, (92, 138, 170))
    # Rachaduras no gelo da parede
    for x0, y0, a0 in ((70, 44, 0.5), (100, 74, -0.6), (232, 38, 2.4), (252, 70, 3.6), (196, 84, -1.0)):
        branch(s, x0, y0, a0, 15, 0.6, ice[2:5], r, 2)
    # Pilares de gelo e cristais
    for x0, w0 in ((34, 9), (290, 11)):
        half = w0 * (0.62 + 0.55 * np.abs((yy - 58) / 50) ** 1.7) + (noise(203, (5, 3)) - 0.5) * 3
        d = (xx - x0) / half
        m.fill((np.abs(d) <= 1) & (yy > 4) & (yy < 104), 0.6 - d * 0.42 + (noise(204, (4, 2), (1, 6)) - 0.5) * 0.6, ice[1:5])
        m.flat((np.abs(d + 0.55) < 0.12) & (yy > 14) & (yy < 98), ice[5])
    for x, b, h, w, lean in ((56, 104, 30, 5, 0.18), (68, 104, 18, 4, 0.3), (262, 104, 34, 5, -0.18), (250, 104, 20, 4, -0.3), (14, 104, 22, 5, 0.1), (314, 104, 26, 5, -0.08)):
        crystal(m, x, b, h, w, lean, ice[1:6])
    soil(m, FLOOR - 1.5 - line(3, (34, 13)) * 3, ice[:5], 205, (16, 7), skin=ice[3:], thick=6)
    # Um poço congelado, com a luz de cima
    pond = (np.abs(xx - 164) < 56 - (yy - FLOOR) * 2.2) & (yy >= FLOOR) & (yy < FLOOR + 10)
    m.fill(pond, 0.62 - (yy - FLOOR) / 22 + (noise(206, (14, 5), (3, 0.4)) - 0.5) * 0.6 + np.exp(-((xx - 160) / 16) ** 2) * 0.3, c("1c4a78", "2c6c9c", "4a94bc", "86c4d8", "d4f0f4"))
    m.flat(pond & (yy < FLOOR + 1), ice[5])
    f = Layer()
    corners(f, ice[:2] * 0.5, 149, 24, 72)
    corners(f, ice[:2] * 0.5, 148, 18, 60, True)
    return s, m, f


@place
def UndergroundDesert():
    sand = c("2c1a20", "4a2c28", "70462f", "986640", "c08c56", "e6bc7c", "ffe6ae")
    s, m, k = cave("UndergroundDesert", sand[:5], c("160b14", "24121a", "3a1e20", "553026", "74462e", "966240"), 14)
    r = rng("UndergroundDesert")
    # As camadas da pedra, uma cor em cima da outra
    bands = np.sin((yy + line(211, (60, 24))[None, :] * 22) * 0.42)
    s.tint(np.clip(bands * 0.5, 0, 0.34), sand[4])
    s.tint(np.clip(-bands * 0.5, 0, 0.3), sand[0])

    bone, dark = c("8a6448", "c49a6c", "ecd09c", "fff2d0"), sand[1] * 0.9
    # Um fóssil enrolado na parede
    cx, cy, size = 92, 77, 21
    d, a = np.hypot(xx - cx, yy - cy), np.arctan2(yy - cy, xx - cx)
    turn = np.log(np.clip(d, 1.6, 99) / size) / 0.21 - a
    s.fill((d <= size + 2) & (np.abs(np.sin(turn / 2)) <= 1), 0.2 + 0 * xx, np.array([dark, sand[2]]))
    ribs = np.sin(a * 15 + d * 0.3)
    s.fill(d <= size, 0.5 + np.cos(turn) * 0.42 + ribs * 0.12 - (xx - cx) / size * 0.12, bone, 0.7)
    # E as costelas de um bem maior, com a espinha em arco
    spine = 67 - np.sin(np.clip((xx - 200) / 84, 0, 1) * np.pi) * 9
    for i in range(7):
        x0, ln = 208 + i * 11.5, 16 + np.sin((i + 1) / 8 * np.pi) * 14
        t = np.clip((yy - spine) / ln, 0, 1)
        bow = x0 + np.sin(t * 2.6) * 8
        s.fill((np.abs(xx - bow) < 1.9 - t * 1.0) & (yy > spine) & (yy < spine + ln), 0.75 - (xx - bow) * 0.16 - t * 0.35, bone)
    s.fill((np.abs(yy - spine) < np.clip((xx - 192) / 12, 0.6, 2.2) * np.clip((302 - xx) / 24, 0.4, 1) + (np.sin(xx * 1.1) > 0.3) * 1.2) & (xx > 192) & (xx < 300), 0.7 - (yy - spine) * 0.12, bone)
    # Areia que escorre do teto
    for x0, w0 in ((26, 4.2), (310, 5.0)):
        grain = noise(int(x0), (1.6, 1.2), (0.8, 7)) - 0.36 - np.abs(xx - x0) / w0 * 0.34 + yy / 900
        m.fill((np.abs(xx - x0) < w0 * (0.7 + yy / 260)) & (yy > 12) & (yy < 104) & (grain > 0), 0.35 + grain * 2.2, sand[3:])
        heap = 104 - np.clip(1 - np.abs(xx - x0) / 26, 0, 1) ** 1.3 * 11
        m.fill((yy >= heap) & (yy < 106), 0.85 - (yy - heap) / 12 - (xx - x0) / 90, sand[2:])
    # Âmbar aceso no chão
    amber = c("6a2c08", "b05810", "f09424", "ffd060", "fff4c0")
    for x, b, h, w, lean in ((54, 104, 20, 4, 0.16), (64, 104, 12, 3, 0.34), (268, 104, 24, 5, -0.14), (256, 104, 13, 3, -0.36)):
        for l2 in (s, m):
            l2.glow(np.clip(1 - np.hypot(xx - x, yy - b + h * 0.5) / (h * 1.7), 0, 1) ** 1.6 * 0.5, (120, 66, 14))
        crystal(m, x, b, h, w, lean, amber)
    soil(m, FLOOR - 1.5 - line(3, (34, 13)) * 3, sand[:5], 212, (18, 6), skin=sand[3:], thick=6)
    f = Layer()
    corners(f, sand[:2] * 0.5, 159, 24, 72)
    corners(f, sand[:2] * 0.5, 158, 18, 60, True)
    return s, m, f


@place
def GemCave():
    s, m, k = cave("GemCave", STONE, c("0c0a1c", "151230", "211d48", "322c60", "493f7a", "675894"))
    r = rng("GemCave")
    gems = [c("5c1230", "a8204c", "f0486c", "ff9aa0", "ffe2dc"), c("123a5c", "1c68a0", "3aa4e0", "8cdcff", "e4fbff"), c("0e4a34", "188458", "3cc880", "98f0b0", "ecffe4"),
            c("40186a", "7430b0", "b064f0", "dca4ff", "faeaff"), c("6a3a08", "b8700e", "f8b030", "ffe07c", "fffbe0")]
    spots = [(26, 104, 46, 7, 0.16, 3), (40, 104, 30, 5, -0.14, 3), (14, 104, 26, 5, 0.3, 1), (292, 104, 54, 8, -0.16, 1), (306, 104, 34, 6, 0.14, 1), (276, 104, 24, 5, -0.34, 4),
             (74, 103, 18, 4, 0.2, 2), (242, 103, 20, 4, 0.12, 0)]
    for x, b, h, w, lean, g in spots:
        d = np.hypot(xx - x, yy - b + h * 0.5)
        for l2 in (s, m):
            l2.glow(np.clip(1 - d / (h * 1.5), 0, 1) ** 1.6 * 0.42, gems[g][2] * 0.5)
    for x, b, h, w, lean, g in spots:
        crystal(m, x, b, h, w, lean, gems[g])
    # Cristais que descem do teto
    for x, h, w, g in ((104, 24, 4, 1), (112, 15, 3, 3), (212, 20, 3.4, 2), (220, 30, 4.4, 0), (229, 13, 3, 4)):
        t2 = (yy - 9) / h
        half = np.where(t2 < 0.7, w, w * (1 - t2) / 0.3)
        d = (xx - x) / np.maximum(half, 0.01)
        m.fill((t2 >= 0) & (t2 <= 1) & (np.abs(d) <= 1), np.where(d < -0.25, 0.92, np.where(d < 0.35, 0.6, 0.22)), gems[g], 0.5)
    soil(m, FLOOR - 1.5 - line(3, (34, 13)) * 3, STONE, 172, (9, 4), skin=STONE[2:], thick=4)
    f = Layer()
    corners(f, STONE[:2] * 0.5, 119, 24, 70)
    corners(f, STONE[:2] * 0.5, 118, 18, 60, True)
    return s, m, f


@place
def GlowingMushroom():
    mud = c("10122c", "181c40", "242a58", "343c70", "485488")
    s, m, k = cave("GlowingMushroom", mud, c("050616", "090c26", "0f163a", "172452", "22386c", "34548a"), 10)

    def shroom(l, x, base, h, w, dim=1.0):
        cap = c("142c78", "1f50b0", "3488e4", "74c8ff", "d0f6ff") * dim
        stem = c("304a80", "5678a8", "8cb0cc", "c8e4ea") * dim
        bend = np.sin((base - yy) / h * 2 + x) * h * 0.05
        l.fill((np.abs(xx - x - bend) <= max(1, w * 0.13) * (1 + 0.4 * np.clip(1 - (base - yy) / h * 3, 0, 1))) & (yy <= base) & (yy > base - h), 0.7 - (xx - x - bend) / max(1.5, w * 0.2) * 0.4, stem)
        cy = base - h
        tx = x + np.sin(2 + x) * h * 0.05
        d = np.hypot((xx - tx) / w, (yy - cy) / (w * 0.72))
        m2 = (d <= 1) & (yy <= cy + 1.5)
        l.fill(m2, 0.35 + (cy - yy) / (w * 0.72) * 0.5 - (xx - tx) / w * 0.22, cap)
        l.fill(m2 & (yy > cy - 1), 0.75 + np.sin(xx * 2.2) * 0.25, stem)
        q = np.random.default_rng(int(x * 3 + h))
        for _ in range(int(w / 2.4)):
            sx, sy = tx + (q.random() - 0.5) * w * 1.3, cy - q.random() * w * 0.5 - 1
            l.fill(m2 & (np.hypot((xx - sx) / 1.3, yy - sy) < 0.8 + q.random() * w * 0.06), 0.9 + 0 * xx, cap[2:])

    r = rng("GlowingMushroom")
    for x in np.sort(r.random(12)) * W:
        shroom(s, x, 98, 18 + r.random() * 26, 7 + r.random() * 8, np.array([0.3, 0.42, 0.62]))
    big = ((22, 66, 24), (54, 38, 13), (280, 50, 17), (308, 78, 26), (90, 16, 6), (250, 20, 7), (236, 11, 4))
    for x, h, w in big:
        d = np.hypot(xx - x, yy - 104 + h)
        for l2 in (s, m):
            l2.glow(np.clip(1 - d / (w * 3.4), 0, 1) ** 1.7 * 0.75, (24, 78, 150))
    for x, h, w in big:
        shroom(m, x, 104, h, w)
    skin = c("16387c", "2262b4", "3c98e4", "86d4ff")
    soil(m, FLOOR - 1.5 - line(3, (34, 13)) * 3, mud, 182, (9, 4), skin=skin, thick=4)
    grass(m, FLOOR - 1, skin, 5, 3, 1.6)
    f = Layer()
    corners(f, mud[:2] * 0.5, 129, 22, 70)
    corners(f, mud[:2] * 0.5, 128, 18, 60, True)
    return s, m, f


def halls(name, wall, back, light):
    """Marmore e granito: colunas de pedra lisa."""
    s, m, k = cave(name, wall, back, 8)
    r = rng(name)

    def column(l, x, w, top, bottom, tones, broken=False):
        d = (xx - x) / w
        t0 = top + (np.abs(np.sin(xx * 0.9)) * 5 if broken else 0)
        body = (np.abs(d) <= 1) & (yy >= t0) & (yy <= bottom)
        l.fill(body, 0.72 - np.abs(d + 0.35) * 0.5 - (np.floor(xx - x + 40) % 4 == 0) * 0.22, tones)
        for y0, h in ((bottom - 5, 5), (top, 5)):
            if broken and y0 == top:
                continue
            l.fill((np.abs(d) <= 1.32) & (yy >= y0) & (yy <= y0 + h), 0.8 - (yy - y0) / h * 0.4 - d * 0.14, tones)

    for i, x in enumerate(np.linspace(58, 270, 5)):
        column(s, x, 6, 10, 96, back[1:] * 0.95 + light * 0.05)
    s.glow(np.exp(-(((xx - 164) / 70) ** 2 + ((yy - 62) / 36) ** 2)) * 0.5, light * 0.55)
    column(m, 30, 11, 6, 104, wall[1:])
    column(m, 298, 11, 6, 104, wall[1:])
    column(m, 72, 8, 66, 104, wall[1:], True)
    column(m, 252, 8, 80, 104, wall[1:], True)
    return s, m, k


@place
def Marble():
    wall = c("3a3a4c", "565a6e", "7c8294", "a6acb8", "d0d4da", "f4f4f2")
    s, m, k = halls("Marble", wall, c("1c1d30", "2a2d44", "3d425c", "565d78", "737c94", "98a2b4"), np.array([190, 200, 230.0]))
    soil(m, FLOOR - 1, wall, 192, (22, 8), skin=wall[3:], thick=3)
    veins = np.abs(noise(193, (20, 9), (2.2, 1)) - 0.5) < 0.012
    m.tint(np.where(veins & (yy > FLOOR + 2), 0.55, 0), wall[0])
    f = Layer()
    corners(f, wall[:2] * 0.4, 139, 24, 70)
    return s, m, f


@place
def Granite():
    wall = c("0e0e26", "171a3c", "232a56", "343f74", "4c5c94", "7488b8")
    s, m, k = halls("Granite", wall, c("060716", "0b0e26", "121838", "1c264e", "2a3a68", "3e5686"), np.array([70, 130, 220.0]))
    soil(m, FLOOR - 1, wall, 202, (12, 5), skin=wall[2:], thick=3)
    n = noise(203, (16, 8), (1.8, 1))
    glow = c("2c6ce0", "58b0ff", "c4f0ff")
    for l2, y0 in ((m, FLOOR + 2), (s, 0)):
        l2.fill(l2.a & (np.abs(n - 0.5) < (0.012 if y0 else 0.007)) & (yy > y0), 0.6 + noise(204, (6,)) * 0.5, glow)
        l2.glow(np.clip(1 - np.abs(n - 0.5) / 0.05, 0, 1) * 0.3 * (yy > y0), (20, 70, 160))
    f = Layer()
    corners(f, wall[:2] * 0.5, 149, 24, 70)
    return s, m, f


@place
def Dungeon():
    brick = c("0e1226", "161d38", "22304c", "324664", "48627e", "6a86a0")

    def bricks(l, mask, tones, seed, bw=12, bh=6, v0=0.55):
        row = np.floor(yy / bh)
        shift = (row % 2) * bw / 2
        col = np.floor((xx + shift) / bw)
        q = np.random.default_rng(seed).random((64, 64)).astype(np.float32)
        tone = q[row.astype(int) % 64, col.astype(int) % 64]
        u, v = (xx + shift) % bw, yy % bh
        joint = (u < 1) | (v < 1)
        lit = (v < 2) * 0.2 - (v > bh - 2) * 0.14
        l.fill(mask, np.where(joint, 0.06, v0 + (tone - 0.5) * 0.36 + lit), tones, 0.7)

    s = Layer()
    bricks(s, ~NOTHING, brick[:5] * 0.62, 211)
    # Arcos no fundo, com o céu da noite do outro lado
    for x in (84, 164, 244):
        arch = (np.abs(xx - x) < 22) & (yy < 94) & (yy > 40)
        arch &= (yy > 58) | (np.hypot(xx - x, yy - 58) < 22)
        frame = (np.abs(xx - x) < 27) & (yy < 96) & ((yy > 58) | (np.hypot(xx - x, yy - 58) < 27)) & (yy > 30)
        s.fill(frame & ~arch, 0.65 - np.abs(xx - x) / 60 + (np.floor(yy / 6 + xx * 0) % 2) * 0.12, brick[1:])
        s.fill(arch, yy / 110, c("060818", "0b1028", "121b40", "1c2c5a"))
        bars = arch & ((np.floor(xx - x + 88) % 9) < 2)
        s.fill(bars, 0.4 + ((np.floor(xx - x + 88) % 9) < 1) * 0.4, STONE[1:5])
    m = Layer()
    for x in (28, 300):
        col = np.abs(xx - x) <= 12
        bricks(m, col & (yy < 104), brick, 212 + x, 9, 6, 0.6)
        m.tint(np.where(col & (xx > x + 5), 0.4, 0), brick[0])
        m.fill((np.abs(xx - x) <= 15) & ((yy < 7) | ((yy > 96) & (yy < 104))), 0.75 - (xx - x) / 50, brick[2:])
    lamp = c("c86a20", "ffb040", "ffe69a", "fffbe0")
    for x in (56, 124, 204, 272):
        n = 16 + (x % 5) * 4
        for k2 in range(0, n, 3):
            m.flat((np.abs(xx - x) < (1.2 if k2 % 6 else 0.6)) & (yy >= k2) & (yy < k2 + 3), STONE[4 if k2 % 6 else 3])
        d = np.hypot(xx - x, yy - n - 5)
        for l2 in (s, m):
            l2.glow(np.clip(1 - d / 40, 0, 1) ** 1.8 * 0.7, (120, 78, 30))
        m.fill((np.abs(xx - x) <= 4) & (yy >= n) & (yy <= n + 10), 0.3 + 0 * xx, STONE[:4])
        m.fill((np.abs(xx - x) <= 2.4) & (yy >= n + 2) & (yy <= n + 8), 0.95 - np.abs(xx - x) / 4 - np.abs(yy - n - 5) / 10, lamp)
    fl = yy >= FLOOR - 1
    bricks(m, fl, brick, 213, 16, 8, 0.55)
    m.fill((yy >= FLOOR - 1) & (yy < FLOOR + 2), 0.9 - (yy - FLOOR) * 0.2, brick[3:])
    m.tint(np.clip((yy - FLOOR - 4) / 40, 0, 0.6), brick[0])
    f = Layer()
    corners(f, brick[:2] * 0.5, 159, 20, 66)
    return s, m, f


def evil(name, tones, land, grow, thorn, eye=None):
    s = sky(tones)
    seed = zlib.crc32(name.encode()) % 9000
    moon(s, 236, 30, 12, tones[-1] * 0.4 + MOON * 0.6, 0.55)
    ridge(s, 72 - line(seed, (46, 18, 7)) ** 1.4 * 46, np.array([tones[2] * 0.9, tones[3] * 0.85, tones[4] * 0.8]), 44)
    m = Layer()
    r = rng(name)
    x = np.arange(W)
    ridge(m, 94 - line(seed + 1, (30, 12, 5)) ** 1.5 * 26, grow[:3] * 0.8, 30)
    for x0, h, a in ((34, 30, -1.45), (74, 18, -1.75), (270, 24, -1.35), (302, 34, -1.7)):
        branch(m, x0, 102, a, h, 3.0, thorn, r)
    for i in range(24):
        x0 = r.random() * W
        if 96 < x0 < 232:
            continue
        h, w, lean = 6 + r.random() * 14, 1.6 + r.random() * 2.2, (r.random() - 0.5) * 0.9
        t = (FLOOR - yy) / h
        m.fill((t >= 0) & (t <= 1) & (np.abs(xx - x0 - lean * (FLOOR - yy) * t) <= w * (1 - t)), 0.75 - (xx - x0) * 0.1 - t * 0.2, thorn)
    soil(m, FLOOR - 1 - line(3, (36, 14)) * 2.5, land, seed + 3, (9, 4), skin=grow[1:], thick=6)
    grass(m, FLOOR - 1, grow[1:], 5, 4, 1.4)
    f = Layer()
    corners(f, thorn[:2] * 0.45, 169, 24, 70)
    for x0, h, lean in ((10, 40, 0.3), (30, 26, -0.2), (W - 12, 44, -0.32), (W - 36, 24, 0.24)):
        t = (H - yy) / h
        f.fill((t >= 0) & (t <= 1) & (np.abs(xx - x0 - lean * (H - yy) * t) <= 5 * (1 - t)), 0.5 - (xx - x0) * 0.06, thorn[:2] * 0.45)
    return s, m, f


@place
def Corruption():
    return evil("Corruption", c("0c0620", "160c34", "24154a", "382260", "533676", "755090", "9c74a8"), c("17121e", "241c30", "352a44", "4a3c5a", "625272"),
                c("1c1438", "2e2058", "48327e", "6c4ea6", "9c7ccc", "cdb2ec"), c("1a1028", "2c1c40", "46305e", "664a80", "8c6ca4"))


@place
def Crimson():
    return evil("Crimson", c("140308", "260810", "42101a", "641c26", "8c3032", "b44c42", "d87458"), c("1e0e12", "2e161a", "442226", "5e3234", "7a4644"),
                c("340a14", "56121e", "801e2a", "ae3438", "dc5c50", "ff9c7c"), c("2a1014", "461a1e", "682a2a", "8e443c", "b46858"))


def holy(name, tones, rainy=False):
    s = sky(tones)
    grow = c("243c6c", "3462a0", "4e90cc", "7cc0e4", "b4e4f0", "ecfcfc")
    if not rainy:
        moon(s, 70, 30, 12, MOON)
        # Um arco-íris fraco
        d = np.hypot(xx - 176, (yy - 118) * 1.05)
        for i, col in enumerate(c("ff8fa8", "ffc48c", "fff0a0", "a8f0b4", "94ccff", "c4a4ff")):
            s.tint(np.where(np.abs(d - 92 + i * 2) < 1, 0.38 * np.clip(1 - np.abs(xx - 176) / 130, 0, 1) + 0.12, 0) * (yy < 96), col)
    else:
        for i in range(8):
            cloud(s, i * 48 - 6, 12 + (i * 37 % 20), 70, tones[2:6] * 0.92, i + 230)
    ridge(s, 74 - np.abs(np.sin(np.arange(W) * 0.033 + 1)) ** 2 * 26 - line(221, (24, 9)) * 12, np.array([tones[3] * 0.92, tones[4] * 0.92, tones[5] * 0.96]), 46)
    m = Layer()
    trunk = c("5a4a78", "8a789c", "bcaec0", "e8dcdc")
    ridge(m, 96 - line(222, (60, 24)) * 14, grow[:4] * 0.82 + tones[4] * 0.12, 30)
    pinks = [c("6a2a78", "a0449c", "d870b8", "ffa8cc", "ffdce4"), c("2c5c78", "3c90a0", "68c4b8", "a8ecd0", "e8fff0"), c("6c4a20", "b08030", "ecb850", "ffe48c", "fffbd8")]
    for x0, h, g in ((26, 78, 0), (58, 50, 2), (282, 60, 1), (310, 84, 0)):
        tree(m, x0, 101, h, trunk, pinks[g], int(x0))
    gems = [c("40306c", "7c58c0", "b48cff", "e0c8ff", "ffffff"), c("6c305c", "c050a0", "ff88cc", "ffc8e4", "ffffff")]
    for x0, h, w, lean, g in ((86, 22, 4, 0.16, 0), (96, 14, 3, -0.2, 1), (240, 26, 4, -0.18, 1), (250, 15, 3, 0.2, 0)):
        for l2 in (s, m):
            l2.glow(np.clip(1 - np.hypot(xx - x0, yy - 94) / 26, 0, 1) ** 1.6 * 0.3, gems[g][2] * 0.4)
        crystal(m, x0, 104, h, w, lean, gems[g])
    soil(m, FLOOR - 1 - line(3, (50, 20)) * 2, c("4a4470", "625c88", "8280a4", "a6a8c0", "ccd0da"), 224, skin=grow[1:], thick=6)
    grass(m, FLOOR - 1, grow[2:], 5, 5, 1.3)
    f = Layer()
    corners(f, grow[:2] * 0.5, 179, 18, 62)
    grass(f, H - 4, grow[:3] * 0.5, 6, 14, 2.0, lambda x: min(x, W - x) < 60)
    return s, m, f


@place
def Hallow():
    return holy("Hallow", c("1c1650", "332474", "583a98", "8658b4", "b87cc4", "e4a4cc", "ffd0d4"))


@place
def HallowRain():
    return holy("HallowRain", c("1a1c40", "28305c", "3e4a78", "5c6894", "8088ac", "a6a8c2", "ccc8d6"), True)


@place
def Graveyard():
    tones = c("0a0e18", "101724", "1a2432", "283442", "3b4a56", "54666e", "748688")
    s = sky(tones)
    moon(s, 172, 40, 24, c("6c8484", "a4b8a8", "cfdcc0", "eef2d4", "fbfbe6"), 0.6)
    r = rng("Graveyard")
    for i in range(4):
        cloud(s, 70 + i * 66, 34 + i * 7 % 18, 60, tones[2:6] * 0.86, i + 240)
    ridge(s, 80 - line(241, (60, 24, 9)) * 22, c("18222c", "202c36", "2c3a44"), 40)
    m = Layer()
    grow = c("0e1c1e", "16292a", "223a38", "344e48", "4e6a5c", "728c72")
    ridge(m, 96 - line(242, (50, 20)) * 10, grow[:4] * 0.85, 26)
    wood = c("0e1014", "191c22", "282b30", "3c3e40")
    branch(m, 36, 102, -1.5, 34, 4.0, wood, r)
    branch(m, 296, 102, -1.68, 38, 4.4, wood, r)
    slab = c("1c232c", "2c3640", "424e58", "5e6c74", "82908f")

    def grave(x, h, w, lean=0.0):
        cx = x + lean * (FLOOR + 1 - yy)
        top = FLOOR + 1 - h
        body = (np.abs(xx - cx) <= w) & (yy <= FLOOR + 1) & (yy >= top + w)
        body |= (np.hypot(xx - cx, yy - top - w) <= w) & (yy < top + w)
        m.fill(body, 0.7 - (xx - cx) / w * 0.3 - (yy - top) / h * 0.25 + (noise(243, (4, 2)) - 0.5) * 0.4, slab)
        for k in range(3):
            m.flat(body & (np.floor(yy) == int(top + w + 1 + k * 3)) & (np.abs(xx - cx) < w - 2 - k % 2), slab[0])

    for x, h, w, lean in ((72, 18, 6, 0.06), (92, 13, 5, -0.12), (118, 10, 4, 0.0), (228, 12, 5, 0.14), (250, 20, 7, -0.05), (272, 14, 5, 0.1)):
        grave(x, h, w, lean)
    soil(m, FLOOR - 1 - line(3, (50, 20)) * 2, c("14131a", "1e1c24", "2b2830", "3a363c", "4c484a"), 244, skin=grow[1:], thick=6)
    grass(m, FLOOR - 1, grow[1:], 5, 5, 1.5)
    # Cerca de ferro na frente
    f = Layer()
    corners(f, grow[:2] * 0.5, 189, 18, 62)
    iron = c("07090d", "0d1116", "161c22")
    for x in list(range(4, 60, 9)) + list(range(W - 58, W, 9)):
        f.fill((np.abs(xx - x) < 1.2) & (yy > 92), 0.4 + (xx < x) * 0.4, iron)
        f.fill(np.abs(xx - x) + np.abs(yy - 91) * 0.6 <= 2.4, 0.4 + (xx < x) * 0.4, iron)
    f.fill(((xx < 60) | (xx > W - 60)) & (np.abs(yy - 100) < 1.2), 0.5 + 0 * xx, iron)
    return s, m, f


# Os desenhos pequenos ---------------------------------------------------------

INKS = {"#": "0a0916", "w": "fff6e0", "s": "c8bcc4", "g": "ffcd50", "o": "d69634", "r": "f0506a", "d": "b02c50", "b": "5aa0f0", "c": "bfe4ff", "m": "60d6a0", "l": "b07ae8", "p": "f0deff", "v": "7a4cb4", "k": "2c2a3c", "h": "8c84a0"}

MARKS = ["""
...#####...
..#rrrrr#..
.#rwrrrrd#.
#rwrrrrrrd#
#rrr###rrd#
####www####
#www###wws#
#wwwwwwwws#
.#wwwwwss#.
..#wssss#..
...#####...
""", """
....#####....
..##wwwww##..
.#ww#bbb#ww#.
#ww#bc#bb#ww#
#ww#b###b#ws#
#ww#bb#bb#ws#
.#ww#bbb#ws#.
..##wwsss##..
....#####....
""", """
...#####...
..#cmmbb#..
.#cmmmbbb#.
#cbmmbbbmb#
#cbbmbbmmb#
#bbbbbmmmm#
#bmbbbbmmb#
#mmmbbbbmb#
.#mmbbbbb#.
..#mbbbb#..
...#####...
""", """
.....#.....
....#g#....
....#g#....
..##gwg##..
.#ggwwwgg#.
..##gwg##..
....#g#.#..
....#g##p#.
..#..#..#..
.#p#.......
..#........
""", """
..#####..
.#sssss#.
.#s###s#.
.#s#.#s#.
#########
#gggggoo#
#gg###oo#
#ggg#goo#
#gggg#oo#
#ggggooo#
#########
""", """
.....##....
....#w#....
...#ww#....
..#www#####
.#wwwwwwww#
#wwwwwwwww#
.#wwssssss#
..#wws#####
...#ws#....
....#s#....
.....##....
""", """
###########
#wwwwwwwss#
###########
...........
########...
#wwwwws#...
########...
...........
#####......
#wws#......
#####......
""", """
###########
#wwwwwwwss#
.#wwwwwss#.
..#wwwss#..
...#wws#...
...#wws#...
...#wws#...
...#ws#....
...###.....
""", """
.#####.
.#wws#.
.###s#.
.#wws#.
.##ws#.
.#wws#.
.###s#.
.#wws#.
.##ws#.
.#wws#.
.#####.
""", """
...#####...
..#sssss#..
..#s###s#..
..#s#.#s#..
.#########.
#wwwwwwwss#
#wwwwwwwss#
#wwwwwwsss#
.#wwwwsss#.
..#######..
""", """
...#####...
..#bbbbb#..
.#rwbbbbd#.
#rrwbbbbrd#
#rbb###bbd#
####www####
#www###wws#
#wwwwwwwws#
.#wwwwwss#.
..#wssss#..
...#####...
""", """
...#####...
..#gkkkg#..
.#gwkkkgo#.
#ggkkkkggo#
#ggg###ggo#
####www####
#www###wws#
#wwwwwwwws#
.#wwwwwss#.
..#wssss#..
...#####...
""", """
...#####...
..#lllll#..
.#lwllllv#.
#lrrlllrrv#
#lrr###rrv#
####www####
#www###wws#
#wwwwwwwws#
.#wwwwwss#.
..#wssss#..
...#####...
""", """
....g....
.g.....g.
...ggg...
..gwwgg..
g.gwggo.g
..gggoo..
...goo...
.g.....g.
....g....
""", """
...pp....
.ppp.....
.pp......
ppl......
ppl......
pppl.....
.pppl...p
..pppppl.
...plll..
""", """
..wwwww..
.w..s..w.
w...s...w
w...s...w
w...sss.w
w.......w
w.......w
.w.....w.
..wwwww..
""", """
..#######..
.#wwwwsss#.
#wwwwwssss#
#swwwwsshh#
.#swwwshh#.
..#swwhh#..
...#swh#...
....#h#....
.....#.....
"""]


def marks():
    out = np.zeros((13, 13 * len(MARKS), 4), np.uint8)
    for i, text in enumerate(MARKS):
        rows = text.strip("\n").split("\n")
        x0, y0 = i * 13 + (13 - max(map(len, rows))) // 2, (13 - len(rows)) // 2
        for y, row in enumerate(rows):
            for x, k in enumerate(row):
                if k in INKS:
                    out[y0 + y, x0 + x] = [int(INKS[k][j:j + 2], 16) for j in (0, 2, 4)] + [255]
    Image.fromarray(out, "RGBA").save(OUT + "Marks.png")


def main():
    os.makedirs(OUT, exist_ok=True)
    marks()
    only = [a for a in sys.argv[1:] if a in PLACES]
    shown = []
    for name, draw in PLACES.items():
        if only and name not in only:
            continue
        layers = [l.image() for l in draw()]
        # Poucas cores, para o arquivo ficar pequeno
        sheet = Image.fromarray(np.concatenate(layers), "RGBA")
        sheet.save(OUT + name + ".png")
        joined = Image.fromarray(layers[0])
        for l in layers[1:]:
            joined.alpha_composite(Image.fromarray(l))
        shown.append((name, joined))
        print(name, os.path.getsize(OUT + name + ".png") // 1024, "KB")
    if "--ver" in sys.argv:
        cols = 3
        rows = (len(shown) + cols - 1) // cols
        z = 2
        out = Image.new("RGB", (cols * (W * z + 8), rows * (H * z + 8)))
        for i, (_, im) in enumerate(shown):
            out.paste(im.convert("RGB").resize((W * z, H * z), 0), (i % cols * (W * z + 8), i // cols * (H * z + 8)))
        out.save(sys.argv[sys.argv.index("--ver") + 1])


if __name__ == "__main__":
    main()
