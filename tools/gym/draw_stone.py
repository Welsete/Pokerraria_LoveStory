"""Desenha em código as pedras do salão 3D do Brock: rocha, lajes, tijolos, frisos, colunas, o portão da montanha...

Um quadro de 512x512 com 16 pedaços de 128x128, na ordem de Stone (Content/Depth/Stone.cs). Os de parede e chão
emendam em si mesmos. As pedras saem claras: a luz do cenário é que escurece cada ponta.
Rodar da raiz do repo: python3 tools/gym/draw_stone.py
"""
import numpy as np
from PIL import Image, ImageDraw

OUT = "Pokerraria/Assets/Gym/Stone.png"
S = 128
rng = np.random.default_rng(7)


def noise(cells, seed):
    """Ruído macio de 0 a 1 que emenda nas bordas."""
    r = np.random.default_rng(seed)
    out, total = np.zeros((S, S)), 0.0
    for o, c in enumerate(cells):
        g = r.random((c, c))
        t = np.arange(S) * c / S
        i = t.astype(int)
        f = t - i
        f = f * f * (3 - 2 * f)
        a, b = g[i % c][:, i % c], g[i % c][:, (i + 1) % c]
        d, e = g[(i + 1) % c][:, i % c], g[(i + 1) % c][:, (i + 1) % c]
        k = 0.55 ** o
        out += k * ((a * (1 - f) + b * f) * (1 - f)[:, None] + (d * (1 - f) + e * f) * f[:, None])
        total += k
    return out / total


def steps(v, tones):
    """Tons chapados, como pixel art."""
    i = np.clip((v * len(tones)).astype(int), 0, len(tones) - 1)
    return np.array(tones, np.float32)[i]


GRAY = [(118, 116, 132), (142, 140, 154), (164, 162, 174), (184, 182, 192), (202, 200, 208)]
WARM = [(120, 106, 104), (148, 130, 122), (172, 152, 140), (194, 174, 160), (212, 194, 178)]


def edges(a, x0, y0, x1, y1, light=1.16, dark=0.62):
    """Quina de pedra cortada: clara em cima e à esquerda, escura embaixo e à direita."""
    a[y0, x0:x1] *= light
    a[y0:y1, x0] *= light
    a[y1 - 1, x0:x1] *= dark
    a[y0:y1, x1 - 1] *= dark


def crack(a, x, y, n, seed, k=0.6):
    r = np.random.default_rng(seed)
    for _ in range(n):
        a[int(y) % S, int(x) % S] *= k
        a[(int(y) + 1) % S, int(x) % S] *= 1.08
        x += r.choice([-1, 0, 1, 1])
        y += r.choice([0, 1, 1])


def rock():
    # Rocha bruta: placas inclinadas com luz em cima
    n = noise([4, 8, 16, 32], 1)
    ridge = np.abs(noise([5, 10, 20], 2) - 0.5) * 2
    v = 0.62 * n + 0.38 * ridge
    a = steps((v - v.min()) / (v.max() - v.min()), GRAY)
    lit = np.roll(v, 2, 0) - v
    a *= (1 + np.clip(lit * 5, -0.3, 0.25))[..., None]
    for i in range(5):
        crack(a, rng.integers(S), rng.integers(S), 26, 40 + i)
    return a


def slabs():
    a = steps(noise([8, 16, 32], 3) * 0.7 + 0.2, GRAY)
    for row in range(4):
        y0, off = row * 32, (row % 2) * 24
        for col in range(3):
            x0 = (col * 43 + off) % S
            w = 43 if col < 2 else S - 86
            tone = 0.9 + 0.16 * rng.random()
            for x in range(w):
                a[y0:y0 + 32, (x0 + x) % S] *= tone
            a[y0:y0 + 32, x0] *= 0.55
            a[y0:y0 + 32, (x0 + 1) % S] *= 1.12
        a[y0] *= 0.55
        a[y0 + 1] *= 1.14
    for i in range(3):
        crack(a, rng.integers(S), rng.integers(S), 18, 60 + i, 0.7)
    return a


def bricks():
    a = steps(noise([8, 16, 32], 5) * 0.6 + 0.25, GRAY)
    for row in range(8):
        y0, off = row * 16, (row % 2) * 16
        for col in range(4):
            x0 = (col * 32 + off) % S
            tone = 0.84 + 0.24 * rng.random()
            for x in range(32):
                a[y0:y0 + 16, (x0 + x) % S] *= tone
            a[y0:y0 + 16, x0] *= 0.5
            a[y0 + 1:y0 + 15, (x0 + 1) % S] *= 1.12
        a[y0] *= 0.5
        a[y0 + 1] *= 1.14
    return a


def frieze():
    # Faixa entalhada: picos de montanha entre dois filetes
    a = steps(noise([8, 16, 32], 6) * 0.5 + 0.3, WARM)
    for y in (0, 14, 98, 112):
        a[y:y + 2] *= 0.55
        a[y + 2:y + 4] *= 1.16
    for x in range(S):
        for y in range(20, 96):
            peak = 34 + abs((x % 64) - 32) * 1.5
            small = 62 + abs(((x + 32) % 64) - 32) * 1.1
            if y > peak:
                a[y, x] *= 1.12 if (x % 64) < 32 else 0.78
                if y < peak + 3:
                    a[y, x] *= 1.2
            elif y > small:
                a[y, x] *= 0.98 if ((x + 32) % 64) < 32 else 0.7
            else:
                a[y, x] *= 0.6
    return a


def shaft():
    # Corpo de coluna: caneluras de cima a baixo, com lascas
    a = steps(noise([8, 16, 32], 8) * 0.6 + 0.25, GRAY)
    for x in range(S):
        a[:, x] *= (0.62, 0.8, 0.98, 1.12, 1.16, 1.1, 1.0, 0.86)[x % 16 // 2]
    for y in (40, 104):
        a[y] *= 0.6
        a[y + 1] *= 1.12
    for i in range(6):
        x, y = rng.integers(S - 10), rng.integers(S - 10)
        a[y:y + rng.integers(3, 9), x:x + rng.integers(3, 9)] *= 0.72
    return a


def block():
    # Bloco cortado: moldura e miolo picado
    a = steps(noise([8, 16, 32], 9) * 0.6 + 0.25, GRAY)
    a[:6] *= 1.14
    a[:, :6] *= 1.08
    a[-6:] *= 0.66
    a[:, -6:] *= 0.74
    a[6:-6, 6:-6] *= 0.94
    edges(a, 6, 6, S - 6, S - 6, 0.7, 1.12)
    for _ in range(60):
        x, y = rng.integers(10, S - 12, 2)
        a[y, x:x + 2] *= 0.78
        a[y + 1, x:x + 2] *= 1.1
    return a


def gate():
    # Folha inteira do portão (as duas juntas): a montanha, o sol atrás dela e as faixas de metal
    a = steps(noise([8, 16, 32], 10) * 0.45 + 0.3, WARM)
    yy, xx = np.mgrid[0:S, 0:S].astype(float)
    cx = S / 2 - 0.5
    r = np.hypot(xx - cx, yy - 50)
    ang = np.arctan2(yy - 50, xx - cx)
    rays = (np.cos(ang * 16) > 0.2) & (r > 26) & (r < 46)
    a[rays] *= 0.74
    a[(r > 22) & (r < 25)] *= 0.55
    a[r <= 22] *= 1.12
    big = 34 + np.abs(xx - cx) * 1.25
    left = 64 + np.abs(xx - 26) * 1.15
    right = 60 + np.abs(xx - 100) * 1.1
    for line, k in ((left, 0.88), (right, 0.84), (big, 1.0)):
        inside = yy > line
        a[inside & (yy < line + 3)] = np.array((226, 206, 186))
        base = steps(noise([8, 16, 32], 10) * 0.45 + 0.3, WARM)
        peak = cx if line is big else 26 if line is left else 100
        a[inside & (yy >= line + 3)] = (base * k * np.where(xx < peak, 1.06, 0.68)[..., None])[inside & (yy >= line + 3)]
    snow = (yy > big + 3) & (yy < big + 3 + 9 + 3 * np.sin(xx * 0.9)) & (yy < 62)
    a[snow] = np.where((xx < cx)[..., None], (232, 226, 226), (176, 168, 184))[snow]
    a[:, 63:65] *= 0.35
    for y in (4, 96, 116):
        a[y:y + 8] = np.array((150, 112, 66)) * (0.9 + 0.2 * rng.random((8, S, 1)))
        a[y] *= 1.3
        a[y + 7] *= 0.55
        for x in range(8, S, 16):
            a[y + 2:y + 6, x - 2:x + 2] *= 1.35
            a[y + 5, x - 2:x + 2] *= 0.6
    a[:, :3] *= 0.6
    a[:, -3:] *= 0.5
    return a


def sand():
    v = noise([16, 32, 64], 11)
    a = steps(v, [(196, 158, 108), (212, 176, 124), (226, 192, 140), (238, 208, 158)])
    a[:, ::7] *= 0.92
    return a


def crystal():
    a = np.zeros((S, S, 3), np.float32)
    for x in range(S):
        f = x % 32
        a[:, x] = (232, 236, 255) if f < 6 else (196, 206, 244) if f < 18 else (150, 164, 220) if f < 28 else (255, 255, 255)
    a *= (0.8 + 0.3 * noise([4, 8], 12))[..., None]
    return a


def wood():
    a = steps(noise([4, 32, 64], 13), [(122, 84, 58), (142, 100, 70), (160, 116, 82)])
    for y in range(0, S, 16):
        a[y] *= 0.5
        a[y + 1] *= 1.16
    for x in (30, 94):
        a[:, x:x + 1] *= 0.7
    return a


def ring():
    # Chão da arena: círculo entalhado (usado inteiro, uma vez só)
    a = slabs() * 1.04
    yy, xx = np.mgrid[0:S, 0:S].astype(float)
    r = np.hypot(xx - 63.5, yy - 63.5)
    ang = np.arctan2(yy - 63.5, xx - 63.5)
    for at, w in ((60, 3), (50, 1.4), (24, 1.6)):
        band = np.abs(r - at) < w
        a[band] = np.array((206, 168, 108)) * (0.8 + 0.3 * noise([16, 32], 14))[band][:, None]
    teeth = (r > 27) & (r < 48) & (np.abs(((ang / (np.pi / 4)) % 1) - 0.5) < 0.34 * (48 - r) / 21)
    a[teeth] *= 0.72
    core = r < 22
    a[core] *= 0.86
    peak = (yy > 50 + np.abs(xx - 63.5) * 1.2) & (yy < 76) & (r < 21)
    a[peak] = np.where((xx < 63.5)[..., None], (226, 204, 160), (150, 118, 84))[peak]
    return a


def plain(c):
    return np.ones((S, S, 3), np.float32) * np.array(c, np.float32)


def moss():
    a = rock()
    m = noise([6, 12, 24], 15) > 0.55
    a[m] = a[m] * np.array((0.62, 0.86, 0.58))
    return a


def ore():
    a = rock() * 0.9
    for i in range(7):
        x, y = rng.integers(6, S - 14, 2)
        for _ in range(9):
            dx, dy = rng.integers(-5, 6, 2)
            a[(y + dy) % S:(y + dy) % S + 3, (x + dx) % S:(x + dx) % S + 3] = (255, 206, 120) if rng.random() < 0.4 else (216, 150, 84)
    return a


def cloth():
    # Estandarte: pano vermelho com a montanha bordada e barra de latão
    a = plain((172, 62, 50)) * (0.84 + 0.2 * np.sin(np.arange(S) / 6.0))[None, :, None]
    yy, xx = np.mgrid[0:S, 0:S].astype(float)
    a[:, (xx[0] < 5) | (xx[0] > 122)] = (112, 34, 38)
    a[(yy < 8) | (yy > 114)] = (222, 176, 98)
    a[(yy > 116) & (((xx // 6) % 2) == 0)] = (150, 108, 62)
    r = np.hypot(xx - 63.5, yy - 48)
    a[(r > 30) & (r < 33.5)] = (222, 176, 98)
    big = 30 + np.abs(xx - 63.5) * 1.25
    peak = (yy > big) & (yy < 82)
    a[peak] = np.where((xx < 63.5)[..., None], (255, 224, 160), (190, 136, 82))[peak]
    return a


cells = [rock(), slabs(), bricks(), frieze(), shaft(), block(), gate(), sand(), crystal(), wood(), ring(), plain((255, 255, 255)), moss(), ore(), cloth(), plain((40, 38, 52))]
sheet = np.zeros((S * 4, S * 4, 4), np.uint8)
for i, c in enumerate(cells):
    y, x = i // 4 * S, i % 4 * S
    sheet[y:y + S, x:x + S, :3] = np.clip(c, 0, 255)
    sheet[y:y + S, x:x + S, 3] = 255
Image.fromarray(sheet).save(OUT)
