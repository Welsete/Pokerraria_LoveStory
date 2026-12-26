"""O que é preciso para pintar um quadro de rocha em pixel art: ruído, ossos, cristais, luz e a tabela por bloco.

Usado por draw_depths.py. As pedras vêm da mesma folha do salão 3D (Stone.png, de draw_stone.py). O draw_frame.py é mais
antigo e tem a sua própria cópia destas contas.
"""
import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/Gym/"
CELL = 8
ROCK, SLABS, BRICKS, FRIEZE, SHAFT, BLOCK = range(6)
WOOD, MOSS = 9, 12
IVORY = np.array((226, 204, 166), np.float32)
VIOLET, CORE = np.array((150, 122, 236), np.float32), np.array((236, 226, 255), np.float32)
CYAN = np.array((92, 190, 236), np.float32)
AMBER = np.array((255, 178, 84), np.float32)


def bezier(a, b, c, n=14):
    t = np.linspace(0, 1, n)[:, None]
    return (1 - t) ** 2 * np.array(a, float) + 2 * t * (1 - t) * np.array(b, float) + t * t * np.array(c, float)


def spline(points, n=10):
    """Uma curva fechada que passa por todos os pontos (Catmull-Rom)."""
    p = np.asarray(points, np.float32)
    out = []
    for i in range(len(p)):
        a, b, c, d = p[i - 1], p[i], p[(i + 1) % len(p)], p[(i + 2) % len(p)]
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out


def blur(a, r):
    """Borrão em caixa, três vezes."""
    for _ in range(3):
        for axis in (0, 1):
            p = np.pad(a, [(r + 1, r) if i == axis else (0, 0) for i in range(a.ndim)], mode="edge").cumsum(axis)
            n = a.shape[axis]
            a = (np.take(p, range(2 * r + 1, n + 2 * r + 1), axis) - np.take(p, range(0, n), axis)) / (2 * r + 1)
    return a


class Rock:
    def __init__(self, tw, th):
        self.tw, self.th, self.w, self.h = tw, th, tw * CELL, th * CELL
        self.yy, self.xx = np.mgrid[0:self.h, 0:self.w].astype(np.float32)
        self.stone = np.asarray(Image.open(OUT + "Stone.png").convert("RGB")).astype(np.float32)
        self.high = np.zeros((self.h, self.w), np.float32)
        self.color = np.zeros((self.h, self.w, 3), np.float32)
        self.glow = np.zeros((self.h, self.w, 3), np.float32)
        self.bone = np.zeros((self.h, self.w), bool)
        self.rough = self.noise([14, 7, 3], 4)
        self.grain = self.noise([9, 4, 2], 21)

    def sheet(self, i, dx=0, dy=0):
        t = self.stone[i // 4 * 128:i // 4 * 128 + 128, i % 4 * 128:i % 4 * 128 + 128]
        return t[(self.yy.astype(int) + dy) % 128, (self.xx.astype(int) + dx) % 128].copy()

    def noise(self, cells, seed, stretch=(1, 1)):
        """Ruído macio de 0 a 1, com tantos pixels por célula."""
        r, out, total = np.random.default_rng(seed), np.zeros((self.h, self.w), np.float32), 0.0
        for o, c in enumerate(cells):
            gx, gy = self.xx / (c * stretch[0]), self.yy / (c * stretch[1])
            g = r.random((int(gy.max()) + 3, int(gx.max()) + 3)).astype(np.float32)
            ix, iy = gx.astype(int), gy.astype(int)
            fx, fy = gx - ix, gy - iy
            fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
            v = (g[iy, ix] * (1 - fx) + g[iy, ix + 1] * fx) * (1 - fy) + (g[iy + 1, ix] * (1 - fx) + g[iy + 1, ix + 1] * fx) * fy
            out += v * 0.55 ** o
            total += 0.55 ** o
        return out / total

    def band(self, mask, h, c):
        self.high[mask] = h if np.isscalar(h) else h[mask]
        self.color[mask] = c[mask] if isinstance(c, np.ndarray) and c.ndim == 3 else np.array(c, np.float32)

    def tube(self, points, widths, lift, tone=1.0, round_=1.0, tint=IVORY, buried=5.0):
        """Um osso comprido: uma linha com grossura, redonda."""
        points = np.asarray(points, np.float32)
        m = int(max(widths)) + 3
        x0, y0 = np.maximum(points.min(0).astype(int) - m, 0)
        x1, y1 = np.minimum(points.max(0).astype(int) + m, (self.w, self.h))
        if x1 <= x0 or y1 <= y0:
            return
        X, Y = self.xx[y0:y1, x0:x1] + 0.5, self.yy[y0:y1, x0:x1] + 0.5
        best = np.full(X.shape, -1.0, np.float32)
        for (ax, ay), (bx, by), wa, wb in zip(points[:-1], points[1:], widths[:-1], widths[1:]):
            lx, ly = bx - ax, by - ay
            t = np.clip(((X - ax) * lx + (Y - ay) * ly) / max(lx * lx + ly * ly, 1e-6), 0, 1)
            w = wa + (wb - wa) * t
            d = np.hypot(X - ax - lx * t, Y - ay - ly * t)
            best = np.maximum(best, np.where(d < w, np.sqrt(np.maximum(0, 1 - (d / np.maximum(w, 0.1)) ** 2)) * np.minimum(w, 9) * round_, -1))
        on = best >= 0
        h = lift + best
        part = self.high[y0:y1, x0:x1]
        # A rocha ainda cobre um pedaço ou outro
        on &= h > part - 1.5 + buried * (self.rough[y0:y1, x0:x1] - 0.5)
        part[on] = h[on]
        self.color[y0:y1, x0:x1][on] = (np.asarray(tint, np.float32) * (tone * (0.84 + 0.3 * self.grain[y0:y1, x0:x1]))[..., None])[on]
        self.bone[y0:y1, x0:x1][on] = tint is IVORY

    def inside(self, points):
        """Dentro de um polígono, e a distância até a beira dele."""
        p = np.asarray(points, np.float32)
        x0, y0 = np.maximum(p.min(0).astype(int) - 2, 0)
        x1, y1 = np.minimum(p.max(0).astype(int) + 3, (self.w, self.h))
        X, Y = self.xx[y0:y1, x0:x1] + 0.5, self.yy[y0:y1, x0:x1] + 0.5
        ins, d = np.zeros(X.shape, bool), np.full(X.shape, 1e6, np.float32)
        for (ax, ay), (bx, by) in zip(p, np.roll(p, -1, 0)):
            ins ^= ((ay <= Y) != (by <= Y)) & (X < ax + (Y - ay) / (by - ay if by != ay else 1e-6) * (bx - ax))
            lx, ly = bx - ax, by - ay
            t = np.clip(((X - ax) * lx + (Y - ay) * ly) / max(1e-6, lx * lx + ly * ly), 0, 1)
            d = np.minimum(d, np.hypot(X - ax - lx * t, Y - ay - ly * t))
        return (slice(y0, y1), slice(x0, x1)), ins, d

    def plate(self, points, lift, dome, soft, tone=1.0, tint=IVORY):
        """Um osso chato: um polígono arredondado nas beiras."""
        at, ins, d = self.inside(points)
        h = lift + dome * (1 - np.exp(-d / soft)) + 1.6 * (self.rough[at] - 0.5)
        on = ins & (h > self.high[at])
        self.high[at][on] = h[on]
        self.color[at][on] = (np.asarray(tint, np.float32) * (tone * (0.82 + 0.34 * self.grain[at]))[..., None])[on]
        self.bone[at][on] = tint is IVORY

    def hole(self, cx, cy, rx, ry, deep, turn=0.0):
        c, s = np.cos(turn), np.sin(turn)
        X, Y = self.xx + 0.5 - cx, self.yy + 0.5 - cy
        d = np.hypot((X * c + Y * s) / rx, (-X * s + Y * c) / ry)
        on = d < 1
        self.high[on] -= deep * np.minimum(1, (1 - d[on]) * 3)
        self.color[on] *= np.clip(0.16 + 0.8 * d[on] ** 6, 0, 1)[..., None]
        self.high[(d >= 1) & (d < 1 + 3.2 / min(rx, ry))] += 2.4

    def suture(self, points, deep=0.42):
        """Uma rachadura: um risco fino e torto, com a beira clara."""
        q = np.random.default_rng(int(points[0][0] * 7 + points[0][1]))
        for a, b in zip(points[:-1], points[1:]):
            n = int(max(abs(b[0] - a[0]), abs(b[1] - a[1]))) + 1
            for t in np.linspace(0, 1, n, endpoint=False):
                x, y = int(a[0] + (b[0] - a[0]) * t + q.integers(-1, 2) * 0.6), int(a[1] + (b[1] - a[1]) * t + q.integers(-1, 2) * 0.6)
                if 0 <= x < self.w and 0 <= y < self.h - 1:
                    self.color[y, x] *= deep
                    self.color[y + 1, x] *= 1.08
                    self.high[y, x] -= 1.6

    def spine(self, points, seed, thick=1.0, ribs=26.0, ends=(0.5, 0.35), down=True, up=True):
        """Uma espinha com costelas ao longo de um caminho."""
        p = np.array(points, np.float32)
        d = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(p, axis=0).T))])
        s = np.arange(0, d[-1], 1.0)
        q = np.stack([np.interp(s, d, p[:, 0]), np.interp(s, d, p[:, 1])], 1)
        k = np.ones(31) / 31
        for i in range(2):
            q[:, i] = np.convolve(np.pad(q[:, i], 15, mode="edge"), k, "valid")
        long, at, i = len(q), 6.0, 0
        while at < long - 4:
            t = at / long
            size = thick * np.interp(t, [0, 0.16, 0.7, 1], [ends[0], 1, 0.95, ends[1]])
            step = 23 * size + 3
            c = q[int(at)]
            way = q[min(long - 1, int(at) + 4)] - q[max(0, int(at) - 4)]
            way = way / max(1e-3, np.hypot(*way))
            side = np.array((-way[1], way[0]))
            r = np.random.default_rng(seed * 100 + i)
            for sign, wanted in ((-1, up), (1, down)):
                if not wanted:
                    continue
                broken = r.random() < 0.13
                far = ribs * size * (0.5 if broken else r.uniform(0.92, 1.08))
                a = c + side * sign * 5 * size
                line = bezier(a, a + side * sign * far * 0.72 - way * step * 0.06, c + side * sign * far + way * step * (0.72 if not broken else 0.3))
                self.tube(line, np.linspace(3.6, 1.5, len(line)) * (0.55 + 0.45 * size), 18, 0.92)
            half = step * 0.36
            for e in (-1, 1):
                o = c + way * half * e
                self.tube([o - side * 7.4 * size, o + side * 7.4 * size], [3.1 * size + 0.6] * 2, 21)
            self.tube([c - way * half, c + way * half], [5.6 * size + 0.4] * 2, 20, 0.9)
            self.tube([c - way * half * 0.9, c + way * half * 1.3], [2.1 * size + 0.3, 1.2 * size + 0.3], 27, 1.12)
            at += step
            i += 1

    def spiral(self, cx, cy, size, turn, lift=14, turns=2.4):
        """Uma concha enrolada."""
        a = np.linspace(0, turns * 2 * np.pi, int(30 + size * 5)) + turn
        k = np.linspace(0.1, 1, len(a))
        self.tube(np.stack([cx + np.cos(a) * k * size, cy + np.sin(a) * k * size], 1), 0.8 + size * 0.2 * k, lift, 0.86)
        if size < 16:
            return
        for i in range(0, len(a), 3):
            # Os gomos dela
            if k[i] > 0.35:
                w = size * 0.2 * k[i]
                o = np.array((np.cos(a[i]), np.sin(a[i])))
                c = np.array((cx, cy)) + o * k[i] * size
                self.suture([c - o * w * 0.8, c + o * w * 0.8], 0.62)

    def crystals(self, cx, cy, size, seed, up=-np.pi / 2, tint=VIOLET):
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
                at, ins, _ = self.inside([c, c + side * k * wide, neck + side * k * wide, tip, neck])
                self.high[at][ins] = 24 + 2 * tone
                self.color[at][ins] = tint * tone + CORE * 0.25 * tone
                self.glow[at][ins] = np.maximum(self.glow[at][ins], tint * (0.16 + 0.26 * tone))
                self.bone[at][ins] = False

    def lit(self):
        """A luz de cima e da esquerda, a sombra nos cantos fundos e os tons contados."""
        gy, gx = np.gradient(blur(self.high, 1))
        n = 1 / np.sqrt(1 + (gx * 0.5) ** 2 + (gy * 0.5) ** 2)
        light = np.clip((gx * 0.5 * 0.52 + gy * 0.5 * 0.70 + 0.62) * n, 0.12, 1.55) / 0.62
        closed = np.clip((blur(self.high, 5) - self.high) * 0.055, 0, 0.62)
        cast = np.zeros_like(self.high)
        for k in range(1, 7):
            cast = np.maximum(cast, np.roll(np.roll(self.high, k, 0), k // 2 + 1, 1) - self.high - k * 1.5)
        shade = (0.52 + 0.48 * light) * (1 - closed) * (1 - np.clip(cast * 0.05, 0, 0.34))
        out = self.color * shade[..., None]
        dark = np.clip(1 - shade, 0, 0.7)[..., None]
        out = out * (1 - dark * np.array((0.10, 0.16, 0.0), np.float32))
        bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16 - 0.47
        out = np.round(out / 9 + bayer[self.yy.astype(int) % 4, self.xx.astype(int) % 4][..., None] * 0.8) * 9
        return np.clip(out, 8, 255)

    def small(self, a):
        """A média de cada bloco."""
        return a.reshape(self.th, CELL, self.tw, CELL, -1).mean((1, 3))

    def halo(self):
        halo = np.clip(blur(self.glow, 4) * 1.3 + self.glow * 0.55, 0, 255)
        halo[halo.max(-1) < 7] = 0
        return halo
