"""Desenha em código do que é feito o Centro Pokémon por dentro: piso encerado, painéis, sofá, prateleiras, telas...

Um quadro de 512x512 com 16 pedaços de 128x128, na ordem de Stuff (Content/Depth/CenterHall.cs). Os de parede e chão emendam
em si mesmos. Tudo sai claro: a luz do cenário é que escurece cada ponta.
Rodar da raiz do repo: python3 tools/center/draw_stuff.py
"""
import numpy as np
from PIL import Image, ImageDraw

OUT = "Pokerraria/Assets/Center/Stuff.png"
S = 128
INK = (38, 32, 58)
CORAL, ROSE, DEEP = (236, 92, 104), (255, 150, 150), (168, 48, 74)
BRASS, GOLD, BRONZE = (226, 170, 84), (255, 220, 140), (146, 94, 48)
MINT, TEAL = (150, 255, 214), (64, 160, 156)
CREAM, IVORY, SHADE = (250, 240, 226), (236, 222, 208), (206, 190, 188)
LILAC = (214, 208, 236)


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


def flat(color):
    return np.ones((S, S, 3), np.float32) * np.array(color, np.float32)


def steps(v, tones):
    i = np.clip((v * len(tones)).astype(int), 0, len(tones) - 1)
    return np.array(tones, np.float32)[i]


def mix(a, b, t):
    return tuple(np.array(a, float) * (1 - t) + np.array(b, float) * t)


def bevel(a, x0, y0, x1, y1, light=1.07, dark=0.84):
    a[y0, x0:x1] *= light
    a[y0:y1, x0] *= light
    a[y1 - 1, x0:x1] *= dark
    a[y0:y1, x1 - 1] *= dark


HEART = ["0110110", "1111111", "1111111", "0111110", "0011100", "0001000"]


def heart(a, x, y, color, light=None):
    for j, row in enumerate(HEART):
        for i, c in enumerate(row):
            if c == "1":
                a[(y + j) % S, (x + i) % S] = light if light is not None and (i, j) in ((1, 1), (2, 1), (1, 2)) else color


def pulse(x, period=64):
    """A linha do coração batendo: quanto ela sobe em cada ponto."""
    t = x % period
    line = {20: -2, 21: -3, 22: -2, 26: 2, 27: 5, 28: -4, 29: -12, 30: -14, 31: -6, 32: 6, 33: 9, 34: 4, 38: -2, 39: -4, 40: -5, 41: -4, 42: -2}
    return line.get(t, 0)


def trace(a, y, color, soft, period=64, x0=0, x1=S):
    before = pulse(x0, period)
    for x in range(x0, x1):
        now = pulse(x, period)
        lo, hi = sorted((before, now))
        for v in range(lo, hi + 1):
            a[y + v, x] = color
            if a[y + v + 1, x].sum() < sum(color) - 30:
                a[y + v + 1, x] = soft
        before = now


def floor():
    # Ladrilhos encerados, com fios de latão e um losango em cada encontro
    a = flat((255, 255, 255))
    speck = np.random.default_rng(3).random((S, S))
    soft = noise([4, 8, 16], 11)
    for j in range(4):
        for i in range(4):
            c = CREAM if (i + j) % 2 == 0 else LILAC
            a[j * 32:j * 32 + 32, i * 32:i * 32 + 32] = c
    a *= (0.95 + 0.09 * soft)[..., None]
    a[speck < 0.02] *= 0.90
    a[speck > 0.985] *= 1.05
    for k in range(4):
        a[k * 32] = BRASS
        a[:, k * 32] = BRASS
        a[k * 32 + 1] *= 0.93
        a[:, k * 32 + 1] *= 0.93
    for j in range(4):
        for i in range(4):
            for d in range(-4, 5):
                for e in range(-4, 5):
                    if abs(d) + abs(e) <= 4:
                        a[(j * 32 + d) % S, (i * 32 + e) % S] = GOLD if abs(d) + abs(e) == 4 else CORAL if (i + j) % 2 else TEAL
    return a


def panel():
    # Lambri claro com molduras
    a = flat(CREAM) * (0.95 + 0.07 * noise([4, 12, 32], 21))[..., None]
    for i in range(2):
        x = i * 64
        a[:, x:x + 2] *= 0.80
        a[:, x + 2] *= 1.05
        for y0, y1 in ((8, 58), (68, 120)):
            a[y0:y1, x + 9:x + 57] *= 0.955
            a[y0, x + 9:x + 57] *= 0.80
            a[y0:y1, x + 9] *= 0.80
            a[y1 - 1, x + 9:x + 57] *= 1.08
            a[y0:y1, x + 56] *= 1.08
            bevel(a, x + 12, y0 + 3, x + 54, y1 - 3, 1.05, 0.88)
    return a


def plaster():
    a = flat((246, 238, 232)) * (0.94 + 0.09 * noise([3, 7, 18, 40], 31))[..., None]
    return a


def band():
    # Quatro faixas de 32: a do coração batendo, a do friso, a do rodapé e a dos coraçõezinhos
    a = flat(CORAL)
    a[:32] *= (0.96 + 0.07 * noise([4, 16], 5))[:32, :, None]
    a[0:2] = GOLD
    a[2:4] = BRASS
    a[4] = DEEP
    a[27] = DEEP
    a[28:30] = GOLD
    a[30:32] = BRONZE
    trace(a, 18, (255, 250, 240), (255, 196, 190))
    a[32:64] = CREAM
    for y, c in ((32, SHADE), (33, IVORY), (36, SHADE), (37, (255, 250, 242)), (44, BRONZE), (45, GOLD), (46, BRASS), (47, BRASS), (48, BRONZE), (56, SHADE), (57, (255, 250, 242)), (62, SHADE), (63, mix(SHADE, INK, 0.4))):
        a[y] = c
    wood = steps(noise([6, 24, 48], 9), [(124, 76, 58), (142, 90, 66), (160, 104, 76), (176, 118, 84)])
    a[64:96] = wood[64:96]
    a[64] = (206, 150, 108)
    a[65] = (190, 132, 94)
    a[94:96] = (84, 50, 44)
    a[96:128] = IVORY
    a[96:98] = BRASS
    a[126:128] = BRONZE
    for i in range(8):
        heart(a, i * 16 + 5, 107 if i % 2 else 111, CORAL, ROSE)
    return a


def steel():
    # As costelas do teto: metal pintado de azul da noite, com rebites de latão
    a = flat((92, 104, 156)) * (0.94 + 0.10 * noise([4, 16, 40], 41))[..., None]
    for x in range(0, S, 32):
        a[:, x:x + 2] *= 1.28
        a[:, x + 2:x + 5] *= 1.10
        a[:, x + 24:x + 30] *= 0.86
        a[:, x + 30:x + 32] *= 0.66
        for y in range(8, S, 32):
            a[y:y + 3, x + 12:x + 15] = BRASS
            a[y, x + 12:x + 14] = GOLD
            a[y + 3, x + 12:x + 16] *= 0.62
    return a


def block():
    a = flat((240, 236, 240)) * (0.95 + 0.07 * noise([4, 10, 24], 51))[..., None]
    for k in range(3):
        bevel(a, k, k, S - k, S - k, 1.05, 0.86)
    return a


def wood():
    a = steps(noise([5, 20, 50], 61) * 0.8 + 0.1, [(180, 122, 78), (196, 136, 88), (210, 150, 98), (222, 164, 110)])
    q = np.random.default_rng(6)
    for r in range(8):
        y = r * 16
        a[y:y + 16] *= 0.94 + 0.12 * q.random()
        a[y] *= 0.66
        a[y + 1] *= 1.10
        for _ in range(3):
            x, n = q.integers(S), q.integers(14, 40)
            yy = y + q.integers(4, 14)
            for k in range(n):
                a[yy, (x + k) % S] *= 0.88
        a[y:y + 16, q.integers(S)] *= 0.62
    return a


def fabric():
    # Estofado: gomos com botão
    a = flat(CORAL)
    yy, xx = np.mgrid[0:S, 0:S]
    u, v = (xx % 32) - 15.5, (yy % 32) - 15.5
    puff = 1.12 - 0.34 * (np.abs(u) / 16) ** 3 - 0.36 * (np.abs(v) / 16) ** 3 - 0.06 * v / 16
    a *= puff[..., None]
    a *= (0.96 + 0.07 * noise([16, 40], 71))[..., None]
    a[(xx + yy) % 2 == 0] *= 0.97
    for j in range(4):
        for i in range(4):
            y, x = j * 32, i * 32
            for d, e in ((0, 0), (0, 1), (1, 0), (1, 1)):
                a[(y + d) % S, (x + e) % S] = GOLD if d + e == 0 else BRASS
    return a


def shelf():
    # Remédios e frascos, em quatro prateleiras
    a = flat((92, 74, 96))
    q = np.random.default_rng(8)
    liquids = [(255, 140, 150), (140, 226, 200), (150, 180, 255), (255, 214, 130), (206, 160, 255), (236, 240, 250)]
    for r in range(4):
        y1 = r * 32 + 28
        a[r * 32:r * 32 + 6] *= 0.62
        a[r * 32 + 6:r * 32 + 10] *= 0.84
        x = 3
        while x < S - 8:
            w, h = int(q.integers(5, 12)), int(q.integers(9, 20))
            if x + w > S - 2:
                break
            c = np.array(liquids[q.integers(len(liquids))], float)
            kind = q.random()
            if kind < 0.55:
                # Frasco, com gargalo
                a[y1 - h:y1, x:x + w] = c * 0.80
                a[y1 - h:y1, x + 1:x + 3] = np.clip(c * 1.12, 0, 255)
                a[y1 - h:y1, x + w - 1] = c * 0.52
                a[y1 - h - 3:y1 - h, x + w // 2 - 1:x + w // 2 + 2] = (236, 232, 236)
                a[y1 - h - 4, x + w // 2 - 1:x + w // 2 + 2] = CORAL
                if w > 7:
                    a[y1 - h // 2 - 2:y1 - h // 2 + 3, x + 1:x + w - 1] = (250, 246, 240)
                    a[y1 - h // 2, x + w // 2 - 1:x + w // 2 + 1] = CORAL
            elif kind < 0.8:
                # Caixa
                a[y1 - h:y1, x:x + w] = (240, 236, 236)
                a[y1 - h, x:x + w] = (255, 255, 255)
                a[y1 - h:y1, x + w - 1] = (176, 168, 184)
                a[y1 - h + 3:y1 - h + 6, x:x + w - 1] = c
            x += w + int(q.integers(1, 5))
        a[y1:y1 + 2] = (222, 166, 118)
        a[y1 + 2:y1 + 4] = (138, 88, 66)
    for x in (0, 1, 126, 127):
        a[:, x] = (170, 114, 80)
    return a


def leaf():
    a = flat((58, 128, 104)) * (0.72 + 0.5 * noise([8, 16, 32], 81))[..., None]
    q = np.random.default_rng(9)
    tones = [(54, 118, 96), (72, 148, 112), (98, 176, 124), (138, 206, 142)]
    for k in range(420):
        x, y, n = q.integers(S), q.integers(S), q.integers(3, 7)
        c, way = tones[min(3, int(k / 420 * 4 + q.random() * 0.8))], 1 if q.random() < 0.5 else -1
        for i in range(n):
            for w in range(-1 if 0 < i < n - 1 else 0, 2 if 0 < i < n - 1 else 1):
                a[(y + i) % S, (x + way * i // 2 + w) % S] = np.array(c) * (1.1 if w < 0 else 0.9 if w > 0 else 1.0)
    return a


def rug():
    # O tapete redondo da espera: um coração no meio, e ondas de aurora em volta
    a = flat((60, 58, 112))
    yy, xx = np.mgrid[0:S, 0:S]
    x, y = xx - 63.5, yy - 63.5
    r, t = np.hypot(x, y), np.arctan2(y, x)
    a[r < 62] = (74, 70, 134)
    wave = 46 + 3.2 * np.sin(t * 12)
    a[(r > wave - 7) & (r < wave)] = (92, 176, 168)
    a[(r > wave) & (r < wave + 5)] = (146, 116, 208)
    a[(r > 58) & (r < 60)] = GOLD
    a[(r > 60) & (r < 63)] = CORAL
    a[(r > 34) & (r < 35.4)] = GOLD
    # O coração
    u, v = x / 25, -(y - 2) / 25
    inside = (u * u + v * v - 0.62) ** 3 - u * u * v ** 3 * 1.1 < 0
    edge = (u * u + v * v - 0.80) ** 3 - u * u * v ** 3 * 1.1 < 0
    a[edge & (r < 34)] = CREAM
    a[inside & (r < 34)] = CORAL
    a[inside & (np.hypot((x + 12) / 7, (y + 12) / 5) < 1)] = ROSE
    a[inside & (np.hypot((x + 13) / 3.4, (y + 13) / 2) < 1)] = CREAM
    a *= (0.94 + 0.10 * noise([16, 40], 91))[..., None]
    a[(xx + yy) % 3 == 0] *= 0.96
    return a


def bedding():
    a = flat((248, 248, 252))
    for y in range(S):
        if y % 32 in range(6, 12):
            a[y] = (150, 214, 208)
        if y % 32 in (20, 21):
            a[y] = (236, 150, 150)
    fold = noise([6, 12], 101)
    a *= (0.90 + 0.18 * fold)[..., None]
    return a


def screens():
    # Quatro telas: o coração, o mapa, a lista e a chuva de quando não tem ninguém do outro lado
    a = flat((22, 28, 52))
    for j in range(2):
        for i in range(2):
            y, x = j * 64, i * 64
            for k in range(8, 64, 8):
                a[y + k, x + 2:x + 62] = (32, 46, 74)
                a[y + 2:y + 62, x + k] = (32, 46, 74)
    trace(a, 34, MINT, (52, 130, 120), 64, 2, 62)
    heart(a, 50, 8, CORAL, ROSE)
    for k in range(3):
        a[50 + k * 4, 6:6 + (24, 15, 30)[k]] = (110, 170, 220)
    # Uma ilha e um ponto que não está nela
    land = noise([4, 9], 111)[:64, :64]
    yy, xx = np.mgrid[0:64, 0:64]
    island = (land * 0.6 + 0.55 - np.hypot((xx - 27) / 24, (yy - 34) / 20) * 0.62) > 0.30
    a[0:64, 64:128][island] = (74, 146, 124)
    a[0:64, 64:128][island & ~np.roll(island, 1, 0)] = (150, 226, 180)
    for x, y in ((18, 30), (30, 24), (34, 40), (22, 42)):
        a[y:y + 2, 64 + x:66 + x] = GOLD
    a[10:13, 64 + 53:64 + 56] = CORAL
    a[11, 64 + 54] = (255, 255, 255)
    for k in range(6):
        a[64 + 9 + k * 9:64 + 14 + k * 9, 6:11] = (CORAL, MINT, GOLD, (150, 180, 255), CORAL, MINT)[k]
        a[64 + 11 + k * 9, 15:15 + (36, 28, 40, 22, 33, 30)[k]] = (168, 190, 230)
    snow = np.random.default_rng(12).random((60, 60))
    a[66:126, 66:126] = steps(snow, [(26, 32, 58), (40, 48, 80), (70, 80, 118), (120, 130, 168)])
    for j in range(2):
        for i in range(2):
            y, x = j * 64, i * 64
            a[y:y + 2, x:x + 64] = a[y + 62:y + 64, x:x + 64] = (52, 56, 84)
            a[y:y + 64, x:x + 2] = a[y:y + 64, x + 62:x + 64] = (52, 56, 84)
    return a


def signs():
    # Metade é a frente da máquina de bebidas; a outra, o relógio parado e o quadro de avisos
    a = flat((44, 62, 116))
    a[:, :64] = (70, 104, 170)
    bevel(a, 0, 0, 64, 128, 1.3, 0.6)
    a[6:92, 5:49] = (28, 34, 62)
    q = np.random.default_rng(13)
    drinks = [(255, 120, 130), (130, 230, 190), (255, 210, 120), (150, 170, 255), (240, 240, 250), (220, 150, 250)]
    for r in range(5):
        for k in range(5):
            x, y, c = 8 + k * 8, 10 + r * 16, np.array(drinks[q.integers(6)], float)
            a[y:y + 11, x:x + 5] = c
            a[y:y + 11, x + 1] = np.clip(c * 1.2, 0, 255)
            a[y:y + 11, x + 4] = c * 0.6
            a[y - 1, x + 1:x + 4] = (240, 240, 246)
        a[10 + r * 16 + 11:10 + r * 16 + 13, 6:48] = (150, 170, 220)
    for k in range(5):
        a[12 + k * 9:17 + k * 9, 53:59] = GOLD if k else CORAL
    a[100:116, 10:44] = (24, 28, 50)
    a[100:102, 10:44] = (120, 150, 210)
    heart(a, 53, 102, CORAL, ROSE)
    # O relógio
    yy, xx = np.mgrid[0:64, 0:64]
    r = np.hypot(xx - 31.5, yy - 31.5)
    face = a[:64, 64:]
    face[:] = (44, 40, 70)
    face[r < 31] = BRONZE
    face[r < 30] = BRASS
    face[(r < 29) & (yy < 26)] = GOLD
    face[r < 26] = CREAM
    face[(r < 26) & (r > 24.6)] = SHADE
    for h in range(12):
        t = h * np.pi / 6
        for d in np.linspace(19 if h % 3 == 0 else 21.5, 23.5, 8):
            face[int(round(31.5 + np.sin(t) * d)), int(round(31.5 + np.cos(t) * d))] = INK
    # O quadro de avisos
    note = a[64:, 64:]
    note[:] = steps(noise([8, 20], 14)[:64, :64], [(176, 122, 84), (190, 136, 94), (202, 148, 104)])
    bevel(note, 0, 0, 64, 64, 1.25, 0.6)
    for x, y, w, h, c in ((6, 7, 18, 22, CREAM), (28, 6, 14, 16, (255, 224, 170)), (46, 9, 13, 20, (210, 230, 250)), (8, 34, 16, 14, (250, 200, 200)), (28, 28, 18, 26, CREAM), (49, 35, 11, 12, (206, 246, 220))):
        note[y + 1:y + h + 1, x + 1:x + w + 1] *= 0.6
        note[y:y + h, x:x + w] = c
        note[y, x + w // 2] = CORAL
        for k in range(4, h - 2, 3):
            note[y + k, x + 2:x + w - 2 - (k * 5 % 6)] = np.array(c) * 0.72
    note[31:42, 31:43] = (116, 128, 176)
    heart(a, 64 + 33, 64 + 33, CREAM)
    return a


def dark():
    return flat((40, 38, 58))


def main():
    parts = [floor(), panel(), plaster(), band(), steel(), block(), wood(), fabric(), shelf(), leaf(), rug(), flat((255, 255, 255)), bedding(), screens(), signs(), dark()]
    sheet = np.zeros((S * 4, S * 4, 3), np.float32)
    for k, p in enumerate(parts):
        sheet[k // 4 * S:k // 4 * S + S, k % 4 * S:k % 4 * S + S] = p
    Image.fromarray(np.clip(sheet, 0, 255).astype(np.uint8)).save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
