"""Desenha em código o que se vê pelas janelas do Centro Pokémon: Viridian, na noite em que o céu acendeu.

City.png tem quatro faixas de 640 de largura, da mais longe para a mais perto (montanhas, prédios, casas, árvores e postes),
que emendam nas pontas. CityGlow.png é só a luz das janelas e dos postes, para somar por cima. Sky.png é o céu, com estrelas.
Rodar da raiz do repo: python3 tools/center/draw_city.py
"""
import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/Center/"
W = 640
ROWS = (64, 80, 88, 72)  # A altura de cada faixa. Conte com Content/Depth/CenterView.cs


def rgb(*c):
    return np.array(c, np.float32)


class Strip:
    def __init__(self, tall, seed):
        self.h = tall
        self.a = np.zeros((tall, W, 4), np.float32)
        self.glow = np.zeros((tall, W, 3), np.float32)
        self.q = np.random.default_rng(seed)

    def box(self, x, y, w, h, c):
        for i in range(int(x), int(x + w)):
            y0, y1 = max(0, int(y)), min(self.h, int(y + h))
            self.a[y0:y1, i % W, :3] = c
            self.a[y0:y1, i % W, 3] = 255

    def dot(self, x, y, c):
        if 0 <= y < self.h:
            self.a[int(y), int(x) % W] = (*c, 255)

    def light(self, x, y, c, r=1.0):
        """Uma luz: o ponto e o halo em volta."""
        for d in range(-7, 8):
            for e in range(-7, 8):
                far = np.hypot(d, e) / (3.6 * r)
                if far < 1.9 and 0 <= y + d < self.h:
                    self.glow[int(y + d), int(x + e) % W] += np.array(c, np.float32) * (0.55 * np.exp(-far * far * 1.6))


def ridge(q, cells, high):
    """Uma serra que emenda nas pontas."""
    out = np.zeros(W)
    for o, c in enumerate(cells):
        g = q.random(c)
        t = np.arange(W) * c / W
        i = t.astype(int)
        f = t - i
        out += (g[i % c] * (1 - f) + g[(i + 1) % c] * f) * 0.5 ** o
    return (out - out.min()) / (out.max() - out.min()) * high


def mountains():
    s = Strip(ROWS[0], 1)
    for high, base, c, rim in ((44, 8, rgb(66, 62, 118), rgb(110, 116, 176)), (30, 2, rgb(50, 48, 98), rgb(84, 104, 150))):
        r = ridge(s.q, (7, 19, 53), high) + base
        for x in range(W):
            top = int(s.h - r[x])
            s.box(x, top, 1, s.h - top, c)
            # A aurora pega na beira, do lado de cima
            s.dot(x, top, rim)
            if r[(x + 1) % W] < r[x]:
                s.dot(x, top + 1, c * 1.18)
        for x in range(0, W, 3):
            for y in range(int(s.h - r[x]) + 4, s.h, 5):
                if s.q.random() < 0.3:
                    s.dot(x + s.q.integers(3), y, c * 0.9)
    return s


WARM = [rgb(255, 214, 132), rgb(255, 190, 104), rgb(255, 232, 176)]
COLD = rgb(150, 220, 255)


def building(s, x, w, tall, wall, roof, kind, lit, size=2, gap=2):
    top = s.h - tall
    s.box(x, top, w, tall, wall)
    s.box(x + w - max(2, w // 5), top, max(2, w // 5), tall, wall * 0.82)
    s.box(x, top, 1, tall, wall * 1.16)
    if kind == "flat":
        s.box(x - 1, top - 2, w + 2, 2, roof)
        s.box(x - 1, top - 2, w + 2, 1, roof * 1.4)
        if s.q.random() < 0.6:
            # Caixa d'água ou antena
            if s.q.random() < 0.5 and w > 12:
                a = x + int(s.q.integers(2, w - 8))
                s.box(a, top - 9, 7, 6, wall * 0.8)
                s.box(a, top - 9, 7, 1, roof * 1.3)
                s.box(a + 1, top - 3, 1, 2, roof)
                s.box(a + 5, top - 3, 1, 2, roof)
            else:
                a = x + int(s.q.integers(2, max(3, w - 3)))
                n = int(s.q.integers(7, 14))
                s.box(a, top - 2 - n, 1, n, roof)
                s.box(a - 2, top - n, 5, 1, roof)
                s.dot(a, top - 3 - n, rgb(255, 96, 110))
                s.light(a, top - 3 - n, (190, 40, 60), 0.6)
    else:
        n = w // 2 + 2
        rise = int(n * (0.62 if kind == "house" else 0.9))
        for k in range(rise):
            inset = int(k * n / rise)
            s.box(x - 2 + inset, top - 1 - k, w + 4 - inset * 2, 1, roof * (0.86 + 0.16 * (k % 3 == 0)))
            s.dot(x - 2 + inset, top - 1 - k, roof * 1.5)
        if s.q.random() < 0.5:
            s.box(x + w - w // 3, top - rise + 1, 3, rise // 2 + 2, wall * 0.8)
            s.box(x + w - w // 3 - 1, top - rise, 5, 1, roof * 1.3)
    # As janelas: poucas acesas
    y = top + 3
    while y + size + 1 < s.h - 3:
        for a in range(x + 2, x + w - size - 1, size + gap):
            on = s.q.random() < lit
            c = WARM[s.q.integers(3)] if s.q.random() < 0.88 else COLD
            s.box(a, y, size, size + 1, c if on else wall * 0.62)
            if on:
                s.box(a, y + size, size, 1, c * 0.82)
                s.light(a + size / 2, y + 1, c * 0.42, 0.4 + size * 0.18)
        y += size + gap + 2


def far():
    s = Strip(ROWS[1], 2)
    x = 0
    while x < W - 6:
        w = int(s.q.integers(11, 25))
        tone = s.q.uniform(0.86, 1.1)
        building(s, x, min(w, W - x - 1), int(s.q.integers(18, 58)), rgb(64, 60, 112) * tone, rgb(60, 58, 104), "flat", 0.26, 1, 2)
        x += w + int(s.q.integers(-3, 4))
    return s


def houses():
    s = Strip(ROWS[2], 3)
    x = 4
    roofs = (rgb(140, 62, 88), rgb(66, 96, 128), rgb(92, 72, 130), rgb(122, 78, 78))
    while x < W - 14:
        w = int(s.q.integers(24, 42))
        w = min(w, W - x - 4)
        tone = s.q.uniform(0.9, 1.12)
        kind = ("house", "house", "gable", "flat")[s.q.integers(4)]
        building(s, x, w, int(s.q.integers(24, 38 if kind != "flat" else 54)), rgb(82, 76, 124) * tone, roofs[s.q.integers(4)] * 0.9, kind, 0.34, 3, 4)
        # Uma porta
        d = x + w // 2 - 2
        s.box(d, s.h - 9, 5, 9, rgb(52, 40, 70))
        s.dot(d + 4, s.h - 5, rgb(255, 214, 132))
        x += w + int(s.q.integers(4, 12))
    return s


def near():
    s = Strip(ROWS[3], 4)
    dark, mid, clear = rgb(26, 48, 66), rgb(36, 72, 84), rgb(66, 124, 116)
    # A cerca viva
    r = ridge(s.q, (40, 90, 210), 7) + 9
    for x in range(W):
        top = int(s.h - r[x])
        s.box(x, top, 1, s.h - top, dark)
        s.dot(x, top, clear if (x * 7) % 5 else mid)
        if x % 2:
            s.dot(x, top + 2, mid)
    # Árvores redondas
    for k in range(11):
        x, size = int(k * W / 11 + s.q.integers(-14, 14)), int(s.q.integers(9, 17))
        foot = s.h - 12
        y = foot - size - int(s.q.integers(6, 14))
        s.box(x - 1, y, 3, s.h - y - 6, rgb(56, 42, 62))
        for d in range(-size, size + 1):
            for e in range(-size, size + 1):
                a = np.arctan2(d, e)
                rr = np.hypot(d, e * 1.05) + 1.6 * np.sin(a * 7 + k) + 0.8 * np.sin(a * 13)
                if rr > size - 1:
                    continue
                lit = -d * 0.72 - e * 0.5
                c = clear if lit > size * 0.5 and (d + e) % 3 else mid if lit > -size * 0.1 and (d * 3 + e) % 4 else dark
                s.dot(x + e, y + d, c)
    # Postes de rua
    for k in range(5):
        x = int(k * W / 5 + 50)
        s.box(x, 14, 2, s.h - 14, rgb(44, 46, 78))
        s.box(x, 14, 1, s.h - 14, rgb(88, 96, 140))
        s.box(x - 3, 12, 8, 2, rgb(60, 62, 100))
        s.box(x - 2, 14, 6, 5, rgb(255, 236, 176))
        s.box(x - 1, 15, 4, 3, rgb(255, 252, 224))
        s.box(x - 1, 19, 4, 1, rgb(60, 62, 100))
        s.light(x + 1, 16, (220, 160, 84), 1.9)
    return s


def sky():
    w, h = 768, 320
    yy, xx = np.mgrid[0:h, 0:w]
    stops = [(0.0, (13, 14, 42)), (0.35, (24, 26, 72)), (0.62, (44, 42, 104)), (0.82, (78, 62, 132)), (1.0, (122, 84, 146))]
    t = yy / (h - 1)
    bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16 - 0.47
    t = np.clip(np.round((t + bayer[yy % 4, xx % 4] / 26) * 26) / 26, 0, 1)
    a = np.zeros((h, w, 3), np.float32)
    for c in range(3):
        a[..., c] = np.interp(t, [s[0] for s in stops], [s[1][c] for s in stops])
    q = np.random.default_rng(5)
    for _ in range(420):
        x, y = q.integers(w), int(h * 0.8 * q.random() ** 1.3)
        k = q.random()
        a[y, x] += (np.array((120, 130, 170)) if k < 0.7 else np.array((200, 200, 230))) * q.uniform(0.4, 1)
        if k > 0.96:
            for d, e in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                a[(y + d) % h, (x + e) % w] += 60
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(OUT + "Sky.png")


def main():
    strips = [mountains(), far(), houses(), near()]
    tall = sum(ROWS)
    city, glow = np.zeros((tall, W, 4), np.float32), np.zeros((tall, W, 4), np.float32)
    y = 0
    for s in strips:
        city[y:y + s.h] = s.a
        g = np.clip(s.glow, 0, 255)
        g[g.max(-1) < 10] = 0
        glow[y:y + s.h, :, :3] = np.round(g / 12) * 12
        glow[y:y + s.h, :, 3] = 255 * (g.max(-1) > 0)
        y += s.h
    Image.fromarray(np.clip(city, 0, 255).astype(np.uint8)).save(OUT + "City.png")
    Image.fromarray(np.clip(glow, 0, 255).astype(np.uint8)).save(OUT + "CityGlow.png")
    sky()
    print("ok", tall)


if __name__ == "__main__":
    main()
