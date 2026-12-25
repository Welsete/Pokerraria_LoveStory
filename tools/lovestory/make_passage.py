"""Rascunho animado da cinemática 1, "A passagem" (12 s), desenhado em código, em pixel art de 320x180.

Serve de teste do vídeo dentro do jogo e de guia (animatic) para a versão final. Tudo aqui é original: o vulto de capuz,
o diário, a mochila e os cenários. Quem escreve nunca mostra rosto (regras em docs/PLOT_TWIST.md).

Uso: python3 tools/lovestory/make_passage.py <pasta de trabalho>
Gera quadros e som na pasta, a prévia em MP4 e grava Pokerraria/Assets/Cutscenes/Prologue.ogv. Precisa de ffmpeg.
"""
import math
import os
import random
import subprocess
import sys
import wave

import numpy as np
from PIL import Image, ImageDraw

W, H, FPS, SECONDS = 320, 180, 24, 12
N = FPS * SECONDS
CUT1, CUT2, CUT3 = 4.2, 7.8, 9.5  # escrivaninha | céu | página | mochila
CRACK = 5.75

MINT = [(214, 255, 232), (96, 214, 160), (52, 150, 128), (34, 96, 110)]
LILAC = [(240, 222, 255), (176, 122, 232), (120, 82, 190), (70, 54, 130)]
PAPER, PAPER_D, INK = (246, 234, 200), (214, 192, 146), (92, 64, 44)

YY, XX = np.mgrid[0:H, 0:W].astype(np.float32)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16 - 0.47
DITHER = np.tile(BAYER, (H // 4 + 1, W // 4 + 1))[:H, :W, None]


def lerp(a, b, t):
    return a + (b - a) * t


def ease(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def mix(c1, c2, t):
    return tuple(int(lerp(a, b, t)) for a, b in zip(c1, c2))


def gradient(top, bottom, y0=0, y1=H):
    t = np.clip((YY - y0) / max(1, y1 - y0), 0, 1)[..., None]
    return np.array(top, np.float32) * (1 - t) + np.array(bottom, np.float32) * t


def light(a, x, y, radius, color, power):
    """Soma um clarão redondo (o acabamento em pontinhos vem no fim, em finish)."""
    d = np.sqrt((XX - x) ** 2 + (YY - y) ** 2) / radius
    g = np.clip(1 - d, 0, 1) ** 1.8 * power
    a += g[..., None] * np.array(color, np.float32)


def finish(a, step=9.0):
    """Poucos tons por cor com pontilhado: a cara de pixel art das ilustrações do diário."""
    q = np.round(a / step + DITHER * 0.9) * step
    return Image.fromarray(np.clip(q, 0, 255).astype(np.uint8), "RGB")


def stars(d, seed, n, x0, y0, x1, y1, t):
    r = random.Random(seed)
    for i in range(n):
        x, y = r.randrange(x0, x1), r.randrange(y0, y1)
        b = r.random()
        if math.sin(t * (1.5 + b * 3) + i) > -0.7:
            v = int(130 + 125 * b)
            d.point((x, y), fill=(v, v, min(255, v + 18)))


STRIPS = np.array(Image.open("Pokerraria/Assets/LoveStory/Aurora.png")).astype(np.float32)
RIFT = np.array(Image.open("Pokerraria/Assets/LoveStory/Rift.png")).astype(np.float32)
ECHO = np.array(Image.open("Pokerraria/Assets/LoveStory/Echo.png")).astype(np.float32)


def aurora(a, t, strength, base=0.3, reach=1.0, x0=0, x1=W, y1=H, rows=H, seed=0.0):
    """A mesma aurora do céu do jogo (SkyRiftPainter.cs). reach: até onde ela já se espalhou, da esquerda (0) à direita (1)."""
    for band, y0, tall, power, sd, sp in ((1, base * 0.72, 0.95, 0.85, 1.7, 0.8), (0, base * 1.12, 0.85, 1.0, 0.0, 1.0),
                                          (0, base * 1.42, 0.45, 0.4, 4.1, 1.3)):
        tt = t * sp * 2.2
        for x in range(x0, x1):
            front = min(1.0, max(0.0, (reach * 1.35 - (x - x0) / (x1 - x0)) / 0.35))
            if front <= 0:
                continue
            wave_ = 8 * math.sin(x * 0.021 + tt * 0.16 + sd + seed) + 3.4 * math.sin(x * 0.057 - tt * 0.27 + sd * 2) + 1.3 * math.sin(x * 0.19 + tt * 0.7)
            stretch = 1 + 0.32 * math.sin(x * 0.043 - tt * 0.21 + sd) + 0.16 * math.sin(x * 0.13 + tt * 0.45)
            thick = 0.62 + 0.38 * math.sin(x * 0.026 + tt * 0.11 + sd * 3) * math.sin(x * 0.011 - tt * 0.07)
            al = power * strength * front * min(1, max(0.12, thick))
            h = max(4, int(round(44 * tall * stretch * rows / 180)))
            bottom = int(round(y0 * rows + wave_ * rows / 180))
            col = STRIPS[band * 48:(band + 1) * 48, x % 64]
            for k in range(h):
                y = bottom - h + k
                if 0 <= y < y1:
                    c = col[k * 48 // h]
                    if c[3]:
                        m = c[3] / 255 * al
                        a[y, x] = a[y, x] * (1 - m * 0.6) + c[:3] * m


def rift(a, cx, top, stage, flash, t):
    """stage: qual dos desenhos da fenda, do que acabou de abrir (0) ao inteiro (3)."""
    pulse = 0.8 + 0.14 * math.sin(t * 2.6) + flash * 0.6
    drawing = RIFT[stage * 104:(stage + 1) * 104]
    for part, k in ((drawing[:, :72], pulse), (drawing[:, 72:], 1.0)):
        for y in range(104):
            ty = top + y
            if not 0 <= ty < H:
                continue
            x0 = int(cx) - 36
            seg = part[y]
            xs = np.arange(72) + x0
            ok = (xs >= 0) & (xs < W)
            m = seg[ok, 3:4] / 255 * min(1.3, k)
            if k == 1.0:
                a[ty, xs[ok]] = a[ty, xs[ok]] * (1 - m) + seg[ok, :3] * m
            else:
                a[ty, xs[ok]] += seg[ok, :3] * m


# ------------------------------------------------------------------ plano 1: a escrivaninha
def desk(t):
    flick = 1 + 0.05 * math.sin(t * 17) + 0.04 * math.sin(t * 29 + 1)
    sky = ease((t - 2.3) / 1.7)  # o céu começa a acender lá fora
    a = np.full((H, W, 3), 0, np.float32)
    a[:] = (34, 25, 30)
    # parede de tábuas
    a[(YY % 19) < 1] = (20, 14, 20)
    for i in range(10):
        a[int(i * 19) + 1:int(i * 19) + 2, :] = (46, 34, 38)
    r = random.Random(5)
    for _ in range(26):
        x, y = r.randrange(W), r.randrange(128)
        a[y, x:x + r.randrange(4, 18)] = (27, 19, 25)
    # janela
    wx0, wy0, wx1, wy1 = 140, 18, 214, 84
    pane = gradient((12, 14, 40), (34, 40, 84), wy0, wy1)
    scene = pane.copy()
    im = Image.fromarray(scene.clip(0, 255).astype(np.uint8))
    stars(ImageDraw.Draw(im), 8, 34, wx0, wy0, wx1, wy1, t)
    scene = np.array(im).astype(np.float32)
    if sky > 0:
        aurora(scene, t + 3, sky, base=0.27, reach=sky * 1.2, x0=wx0, x1=wx1, y1=wy1, rows=150)
    hill = YY > 74 + 3 * np.sin(XX * 0.09)
    scene[hill] = (10, 12, 26)
    a[wy0:wy1, wx0:wx1] = scene[wy0:wy1, wx0:wx1]
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    for box in ((wx0 - 4, wy0 - 4, wx1 + 3, wy0 - 1), (wx0 - 4, wy1, wx1 + 3, wy1 + 3), (wx0 - 4, wy0 - 4, wx0 - 1, wy1 + 3),
                (wx1, wy0 - 4, wx1 + 3, wy1 + 3), (176, wy0, 178, wy1), (wx0, 49, wx1, 51)):
        d.rectangle(box, fill=(66, 46, 38))
        d.line([box[0], box[1], box[2], box[1]], fill=(96, 68, 50))
    # mesa
    d.rectangle([0, 132, W, H], fill=(74, 50, 38))
    d.rectangle([0, 132, W, 134], fill=(120, 84, 56))
    d.rectangle([0, 135, W, 136], fill=(48, 32, 28))
    for y, x0, x1 in ((144, 10, 90), (150, 200, 300), (158, 60, 180), (166, 220, 310), (171, 20, 130)):
        d.line([x0, y, x1, y], fill=(60, 40, 32))
    # pilha de páginas e tinteiro
    d.polygon([(222, 150), (262, 150), (270, 160), (226, 160)], fill=PAPER_D)
    d.polygon([(220, 147), (260, 147), (268, 157), (224, 157)], fill=mix(PAPER, PAPER_D, 0.4))
    d.rectangle([206, 124, 217, 134], fill=(26, 28, 44))
    d.rectangle([208, 121, 215, 124], fill=(40, 44, 64))
    d.line([209, 126, 209, 131], fill=(86, 96, 128))
    # lampião
    lx = 276
    d.rectangle([lx - 11, 128, lx + 11, 134], fill=(104, 76, 40))
    d.rectangle([lx - 8, 98, lx + 8, 128], fill=(150, 104, 50))
    d.rectangle([lx - 6, 100, lx + 6, 126], fill=(250, 196, 104))
    fh = int(9 + 2 * math.sin(t * 13) + 1.5 * math.sin(t * 23))
    d.polygon([(lx - 3, 124), (lx + 3, 124), (lx + 1, 124 - fh), (lx - 1, 124 - fh)], fill=(255, 246, 206))
    d.rectangle([lx - 10, 93, lx + 10, 98], fill=(104, 76, 40))
    d.arc([lx - 9, 78, lx + 9, 98], 180, 360, fill=(104, 76, 40), width=2)
    # a página sendo escrita
    page = [(136, 148), (186, 148), (196, 168), (132, 168)]
    d.polygon([(x + 2, y + 2) for x, y in page], fill=(46, 30, 26))
    d.polygon(page, fill=PAPER)
    d.line([page[3], page[2]], fill=PAPER_D)
    written = t / CUT1 * 5.2
    glow_ink = ease((t - 1.6) / 2.0)
    ink = mix(INK, (44, 150, 122), glow_ink)
    pen = (142.0, 151.0)
    for i in range(5):
        part = min(1.0, max(0.0, written - i))
        if part <= 0:
            break
        y = 151 + i * 3.4
        x0 = 141 - i * 0.7
        x1 = x0 + (44 + i * 1.6) * (0.55 if i == 4 else 1) * part
        for x in range(int(x0), int(x1)):
            if (x * 7 + i * 13) % 11 not in (0, 1):
                d.point((x, int(y + (0.9 if (x + i) % 3 == 0 else 0))), fill=ink)
        pen = (x1, y)
    # a pessoa de capuz, de lado: manto, capuz com o fundo escuro, manga e luva
    bob = math.sin(t * 2.1) * 0.8
    cloak, cloak_d, cloak_l = (44, 54, 72), (28, 34, 50), (66, 80, 100)
    d.polygon([(18, H), (30, 112 + bob), (52, 86 + bob), (82, 80 + bob), (104, 92 + bob), (112, 120), (118, 150), (120, H)], fill=cloak)
    d.polygon([(18, H), (30, 112 + bob), (46, 92 + bob), (44, 130), (36, H)], fill=cloak_d)
    for x0, y0, x1, y1 in ((60, 104, 54, H), (78, 108, 80, H), (96, 116, 100, H)):
        d.line([x0, y0 + bob, x1, y1], fill=cloak_d, width=2)
    d.polygon([(40, 62 + bob), (50, 42 + bob), (70, 32 + bob), (90, 36 + bob), (102, 50 + bob), (104, 66 + bob), (98, 84 + bob), (80, 92 + bob),
               (58, 90 + bob), (44, 80 + bob)], fill=cloak)
    d.polygon([(40, 62 + bob), (30, 58 + bob), (46, 46 + bob), (56, 39 + bob), (52, 66 + bob), (46, 80 + bob)], fill=cloak_d)
    d.line([(56, 38 + bob), (70, 32 + bob), (90, 36 + bob), (102, 50 + bob)], fill=cloak_l, width=2)
    d.ellipse([84, 48 + bob, 105, 84 + bob], fill=(8, 8, 16))
    d.line([(99, 47 + bob), (104, 58 + bob), (105, 70 + bob), (100, 82 + bob)], fill=(214, 156, 92), width=2)
    px, py = pen
    px += math.sin(t * 31) * 0.8
    py += math.sin(t * 43) * 0.7
    hx, hy = px - 12, py - 6
    d.polygon([(88, 100 + bob), (108, 104 + bob), (hx - 1, hy - 5), (hx + 2, hy + 7), (112, 140), (92, 134)], fill=cloak)
    d.line([(108, 104 + bob), (hx - 1, hy - 5)], fill=(176, 126, 84), width=2)
    d.line([(100, 136), (hx, hy + 7)], fill=cloak_d, width=2)
    d.ellipse([hx - 4, hy - 5, hx + 9, hy + 6], fill=(98, 66, 44))
    d.line([hx - 2, hy - 4, hx + 6, hy - 4], fill=(150, 104, 66))
    d.line([hx + 4, hy + 5, px, py], fill=(230, 224, 206))  # pena
    d.polygon([(hx + 4, hy - 2), (hx + 20, hy - 26), (hx + 24, hy - 24), (hx + 9, hy + 1)], fill=(226, 222, 212))
    d.line([(hx + 6, hy - 1), (hx + 22, hy - 25)], fill=(168, 160, 152))
    d.ellipse([112, 158, 130, 170], fill=(98, 66, 44))  # a outra mão segura a folha
    d.line([114, 159, 126, 159], fill=(150, 104, 66))
    a = np.array(im).astype(np.float32)
    # luz: lampião quente de um lado, o céu do outro
    shade = np.clip(1.08 - np.sqrt(((XX - lx) / 260) ** 2 + ((YY - 116) / 170) ** 2), 0.22, 1)[..., None]
    a *= lerp(shade, 1, 0.12)
    light(a, lx, 112, 150 * flick, (120, 70, 24), 0.95)
    light(a, lx, 112, 46 * flick, (150, 96, 40), 1.0)
    if sky > 0:
        light(a, 176, 60, 130, (26, 96, 82), sky * 0.62)
        light(a, 166, 158, 60, (40, 120, 98), sky * 0.5)
    return finish(a)


# ------------------------------------------------------------------ plano 2: o céu
def sky(t):
    s = t - CUT1
    a = gradient((9, 9, 28), (44, 50, 100), 0, 140)
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    stars(ImageDraw.Draw(im), 21, 150, 0, 0, W, 118, t)
    a = np.array(im).astype(np.float32)
    reach = ease(s / 1.5)
    aurora(a, t * 1.5, 0.35 + 0.65 * ease(s / 1.2), base=0.3, reach=0.25 + reach)
    c = t - CRACK
    stage = -1
    flash = 0.0
    for i, at in enumerate((0, 0.24, 0.42, 0.6)):
        if c >= at:
            stage = i
            flash = max(0.0, 1 - (c - at) / 0.4)
    if stage >= 0:
        rift(a, 196, 8, stage, flash, t)
    if flash > 0:
        light(a, 196, 58, 220, (120, 110, 150), flash * 0.8)
    # montes, pinheiros e a cabana com a janela acesa
    far = 126 + 7 * np.sin(XX * 0.018 + 1) + 3 * np.sin(XX * 0.05)
    a[YY > far] = (26, 34, 66)
    mid = 142 + 8 * np.sin(XX * 0.013 + 3.4) + 2 * np.sin(XX * 0.06)
    a[YY > mid] = (17, 23, 46)
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    r = random.Random(3)
    for i in range(30):
        x = r.randrange(-4, W)
        base = 142 + 8 * math.sin(x * 0.013 + 3.4) + 2 * math.sin(x * 0.06) + 3
        h = r.randrange(9, 20)
        if 66 < x < 112:
            continue
        for k in range(3):
            y = base - h + k * h / 3.2
            half = 2 + k * 1.6
            d.polygon([(x, y), (x - half, y + h / 2.2), (x + half, y + h / 2.2)], fill=(12, 17, 36))
    cx, cy = 88, int(142 + 8 * math.sin(88 * 0.013 + 3.4) + 2 * math.sin(88 * 0.06)) + 2
    d.rectangle([cx - 12, cy - 12, cx + 12, cy + 2], fill=(20, 18, 34))
    d.polygon([(cx - 16, cy - 11), (cx, cy - 23), (cx + 16, cy - 11)], fill=(13, 13, 28))
    d.rectangle([cx + 6, cy - 24, cx + 9, cy - 15], fill=(13, 13, 28))
    d.rectangle([cx - 6, cy - 8, cx, cy - 2], fill=(255, 206, 116))
    d.line([cx - 3, cy - 8, cx - 3, cy - 2], fill=(120, 80, 50))
    d.line([cx - 6, cy - 5, cx, cy - 5], fill=(120, 80, 50))
    for k in range(3):  # fumaça da chaminé
        q = (t * 0.35 + k / 3) % 1
        v = int(70 * (1 - q)) + 30
        d.ellipse([cx + 6 + q * 9 - q * 2, cy - 27 - q * 20, cx + 9 + q * 9 + q * 3, cy - 24 - q * 20 + q * 2], fill=(v, v + 4, v + 26))
    a = np.array(im).astype(np.float32)
    a[YY > 163 + 5 * np.sin(XX * 0.02 + 1.1)] = (9, 12, 26)
    glow = 0.35 + 0.65 * ease(s / 1.5)
    low = np.clip((YY - 120) / 60, 0, 1)[..., None]
    a += low * np.array((8, 30, 28)) * glow * (1 - low * 0.6)
    light(a, cx - 3, cy - 5, 26, (110, 70, 26), 0.8)
    if stage == 3:
        r = random.Random(77)
        for i in range(34):
            q = (t * r.uniform(0.16, 0.34) + r.random()) % 1
            x = 196 + (r.random() - 0.5) * 30 + math.sin(t * 2 + i) * 6 + (r.random() - 0.5) * 90 * q
            y = 24 + r.random() * 70 + q * 60
            if 0 <= int(x) < W and 0 <= int(y) < 150:
                a[int(y), int(x)] += np.array(MINT[0] if i % 2 else LILAC[0]) * math.sin(q * math.pi)
    # a câmera sobe um pouco no começo
    return finish(a)


# ------------------------------------------------------------------ plano 3: a página vira luz
def page_scene(t):
    s = (t - CUT2) / (CUT3 - CUT2)
    a = gradient((10, 9, 30), (30, 34, 78))
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    stars(ImageDraw.Draw(im), 40, 90, 0, 0, W, H, t)
    a = np.array(im).astype(np.float32)
    aurora(a, t * 1.5, 0.55, base=0.52, reach=2)
    light(a, 262, 6, 190, (120, 96, 160), 0.75 + 0.4 * s)
    rise = ease(s)
    cx, cy = lerp(134, 172, rise), lerp(118, 76, rise)
    turn = math.cos(s * 5.2 + 0.35)  # vira no ar
    tilt = math.sin(s * 4) * 0.35
    half_w, half_h = 27 * max(0.16, abs(turn)), 37
    light(a, cx, cy, 86, (74, 150, 118), 0.75 + 0.35 * s)
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    px = im.load()
    gone = max(0.0, (s - 0.3) / 0.7)
    r = random.Random(9)
    for v in range(-half_h, half_h + 1):
        for u in range(-int(half_w), int(half_w) + 1):
            f = ((v + half_h) / (2 * half_h)) * 0.55 + (1 - (u + half_w) / (2 * half_w)) * 0.45  # some do canto de cima à direita
            noise = r.random() * 0.3
            if f + noise < gone * 1.35:
                continue
            x = int(cx + u + v * tilt * 0.4)
            y = int(cy + v - u * tilt)
            if not (0 <= x < W and 0 <= y < H):
                continue
            edge = f + noise < gone * 1.35 + 0.07
            line = v % 7 in (0, 1) and -half_h + 7 < v < half_h - 7 and abs(u) < half_w - 4 * abs(turn) - 1 and (u * 5 + v * 3) % 13 > 2 and v % 7 == 0
            c = MINT[0] if edge else (MINT[2] if line else (PAPER if turn > 0 else PAPER_D))
            px[x, y] = c
    a = np.array(im).astype(np.float32)
    r = random.Random(12)
    for i in range(190):  # as partículas sobem para a luz
        born = r.random() * 0.85
        life = (s - born) / 0.42
        ox, oy = (r.random() - 0.5) * 50, (r.random() - 0.5) * 70
        if not 0 < life < 1 or born > gone + 0.2:
            continue
        k = ease(life)
        x = lerp(cx + ox, 268 + (r.random() - 0.5) * 24, k) + math.sin(life * 6 + i) * 6
        y = lerp(cy + oy, -6, k)
        c = np.array((MINT[0], LILAC[0], (255, 236, 184))[i % 3], np.float32)
        for dx, dy, p in ((0, 0, 1.0), (-1, 1, 0.45), (-2, 2, 0.2)):
            xi, yi = int(x) + dx, int(y) + dy
            if 0 <= xi < W and 0 <= yi < H:
                a[yi, xi] += c * p * (1 - life * 0.4)
    white = ease((s - 0.82) / 0.18)
    a = lerp(a, np.array((236, 255, 244), np.float32), white)
    return finish(a)


# ------------------------------------------------------------------ plano 4: a mochila
def bag_scene(t):
    s = t - CUT3
    a = gradient((112, 176, 226), (206, 232, 232), 0, 126)
    # nuvens
    for cx, cy, sc in ((60, 34, 1.0), (216, 24, 1.3), (300, 52, 0.8)):
        cx = cx + s * 2.2
        for ox, oy, rr in ((-16, 3, 9), (-5, -3, 13), (9, 0, 11), (19, 4, 7)):
            a[((XX - cx - ox * sc) ** 2 + ((YY - cy - oy * sc) * 1.35) ** 2 < (rr * sc) ** 2) & (YY < cy + 7 * sc)] = (240, 248, 246)
    far = 104 + 9 * np.sin(XX * 0.021) + 4 * np.sin(XX * 0.052 + 1)
    a[YY > far] = (126, 178, 172)
    mid = 118 + 6 * np.sin(XX * 0.03 + 2)
    a[YY > mid] = (86, 146, 120)
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    # chão
    d.rectangle([0, 146, W, H], fill=(112, 78, 54))
    d.rectangle([0, 138, W, 147], fill=(84, 158, 74))
    r = random.Random(6)
    for x in range(0, W, 2):
        h = r.randrange(2, 7)
        d.line([x, 139, x + r.choice((-1, 0, 1)), 139 - h], fill=r.choice(((104, 184, 84), (84, 158, 74), (128, 204, 98))))
        d.line([x, 147, x, 147 + r.randrange(0, 5)], fill=(66, 126, 62))
    for _ in range(44):
        x, y = r.randrange(W), r.randrange(156, H)
        d.rectangle([x, y, x + r.randrange(2, 6), y + 1], fill=r.choice(((92, 62, 44), (134, 96, 66))))
    # árvore
    d.polygon([(222, 0), (264, 0), (262, 100), (276, 140), (210, 140), (224, 100)], fill=(106, 74, 52))
    d.polygon([(222, 0), (232, 0), (232, 100), (222, 140), (210, 140), (224, 100)], fill=(78, 53, 40))
    for x0, y0, x1, y1 in ((240, 0, 238, 60), (250, 30, 252, 96), (244, 80, 240, 134), (258, 100, 266, 136)):
        d.line([x0, y0, x1, y1], fill=(78, 53, 40), width=2)
    for _ in range(90):
        x, y = r.randrange(168, W), r.randrange(-4, 26)
        rr = r.randrange(5, 11)
        d.ellipse([x - rr, y - rr, x + rr, y + rr - 2], fill=r.choice(((62, 128, 70), (78, 150, 78), (52, 112, 66))))
    # mochila
    land = 1.02
    after = s - land
    bump = 2.4 * math.exp(-after * 7) * math.sin(after * 26) if after > 0 else 0
    bx, by = 190, 140 + bump * 0.5
    open_ = ease((s - 0.55) / 0.25) * (1 - ease((s - land - 0.05) / 0.16))
    leather, leather_d, leather_l = (150, 96, 56), (104, 64, 42), (190, 132, 82)
    d.ellipse([bx - 27, 137, bx + 27, 144], fill=(66, 126, 62))
    d.polygon([(bx - 20, by), (bx - 23, by - 20), (bx - 19, by - 40), (bx + 19, by - 40), (bx + 23, by - 20), (bx + 20, by)], fill=leather)
    d.polygon([(bx - 20, by), (bx - 23, by - 20), (bx - 19, by - 40), (bx - 13, by - 40), (bx - 15, by)], fill=leather_d)
    d.line([bx + 19, by - 38, bx + 22, by - 20], fill=leather_l, width=2)
    d.rectangle([bx - 12, by - 18, bx + 13, by - 3], fill=leather_d)
    d.rectangle([bx - 11, by - 17, bx + 12, by - 4], fill=(164, 108, 64))
    d.rectangle([bx - 26, by - 30, bx - 22, by - 4], fill=(70, 112, 84))
    a = np.array(im).astype(np.float32)
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    if open_ > 0.05:
        d.rectangle([bx - 16, by - 41, bx + 16, by - 37], fill=(40, 26, 24))
    # a luz desce, vira página e entra
    fall = min(1.0, s / land)
    if fall < 1:
        x = lerp(96, bx, ease(fall)) + math.sin(fall * 7) * 16 * (1 - fall)
        y = lerp(-10, by - 44, fall ** 1.25)
        form = ease((fall - 0.3) / 0.35)
        if form > 0:
            sway = math.sin(fall * 13)
            hw, hh = 7 * form * (0.55 + 0.45 * abs(math.cos(fall * 9))), 9 * form
            pts = [(x - hw - sway * 2, y - hh), (x + hw - sway * 2, y - hh + sway * 2), (x + hw + sway * 2, y + hh), (x - hw + sway * 2, y + hh - sway * 2)]
            clip = min(p[1] for p in pts)
            d.polygon(pts, fill=PAPER)
            if form > 0.8:
                for k in (-4, -1, 2):
                    d.line([x - hw * 0.6, y + k, x + hw * 0.6, y + k], fill=(150, 128, 92))
    # aba da mochila por cima
    lift = open_ * 15
    d.polygon([(bx - 20, by - 41), (bx + 20, by - 41), (bx + 21, by - 25 - lift * 1.7), (bx, by - 20 - lift * 2), (bx - 21, by - 25 - lift * 1.7)], fill=(128, 80, 48))
    d.line([(bx - 21, by - 25 - lift * 1.7), (bx, by - 20 - lift * 2), (bx + 21, by - 25 - lift * 1.7)], fill=leather_d)
    d.line([(bx - 20, by - 41), (bx + 20, by - 41)], fill=leather_l)
    if open_ < 0.3:
        d.rectangle([bx - 3, by - 24, bx + 3, by - 16], fill=(214, 170, 74))
        d.rectangle([bx - 1, by - 22, bx + 1, by - 18], fill=(120, 84, 44))
    a = np.array(im).astype(np.float32)
    light(a, 40, -10, 260, (60, 52, 26), 0.55)  # sol da manhã
    if fall < 1:
        light(a, x, y, 40, (90, 150, 120), 0.85)
        r = random.Random(31)
        for i in range(26):
            q = r.random() * 0.3
            f2 = max(0, fall - q)
            xx = lerp(96, bx, ease(f2)) + math.sin(f2 * 7) * 16 * (1 - f2) + (r.random() - 0.5) * 12
            yy = lerp(-10, by - 44, f2 ** 1.25) - r.random() * 8
            if 0 <= int(xx) < W and 0 <= int(yy) < H:
                a[int(yy), int(xx)] = lerp(a[int(yy), int(xx)], np.array(MINT[0] if i % 2 else (255, 244, 206), np.float32), 1 - q * 2.4)
    if after > -0.1:  # um brilho escapa pela aba e apaga
        light(a, bx, by - 34, 44, (60, 190, 140), 0.9 * math.exp(-max(0, after) * 1.5))
    a = lerp(a, np.array((236, 255, 244), np.float32), 1 - ease(s / 0.35))
    a *= 1 - ease((t - 11.45) / 0.5)
    return finish(a, 8.0)


def frame(i):
    t = i / FPS
    if t < CUT1:
        im = desk(t)
        k = ease(t / 0.7)
        return im if k >= 1 else Image.fromarray((np.array(im) * k).astype(np.uint8))
    if t < CUT2:
        return sky(t)
    if t < CUT3:
        return page_scene(t)
    return bag_scene(t)


# ------------------------------------------------------------------ som
SR = 44100


def soundtrack(path):
    n = SR * SECONDS
    tt = np.arange(n) / SR
    rng = np.random.default_rng(7)
    out = np.zeros((n, 2))

    def lowpass(x, cut):
        f = np.fft.rfft(x)
        fr = np.fft.rfftfreq(len(x), 1 / SR)
        return np.fft.irfft(f / (1 + (fr / cut) ** 4), len(x))

    def band(x, lo, hi):
        f = np.fft.rfft(x)
        fr = np.fft.rfftfreq(len(x), 1 / SR)
        return np.fft.irfft(f * np.exp(-((np.log(np.maximum(fr, 1) / math.sqrt(lo * hi)) / math.log(hi / lo) * 2) ** 2)), len(x))

    def env(points):
        return np.interp(tt, [p[0] for p in points], [p[1] for p in points])

    def add(sig, at=0.0, gain=1.0, pan=0.0):
        i = int(at * SR)
        m = min(n - i, len(sig))
        if m <= 0:
            return
        out[i:i + m, 0] += sig[:m] * gain * math.cos((pan + 1) * math.pi / 4)
        out[i:i + m, 1] += sig[:m] * gain * math.sin((pan + 1) * math.pi / 4)

    def note(m):
        return 440 * 2 ** ((m - 69) / 12)

    # vento e madeira
    add(band(rng.standard_normal(n), 180, 700) * (0.6 + 0.4 * np.sin(tt * 1.3)) * env([(0, 0), (0.8, .5), (CUT1, .5), (CUT1 + .3, 1), (CUT2, 1), (CUT3, .3), (12, .1)]), gain=0.05)
    # lampião estalando
    for _ in range(26):
        at = rng.uniform(0.2, CUT1 - 0.1)
        k = np.exp(-np.arange(500) / rng.uniform(20, 70)) * rng.standard_normal(500)
        add(k, at, rng.uniform(0.02, 0.07), 0.5)
    # pena riscando o papel
    scratch = band(rng.standard_normal(n), 2600, 6800)
    gate = np.clip(np.sin(tt * 2 * math.pi * 5.3) * 0.6 + np.sin(tt * 2 * math.pi * 8.1 + 1) * 0.5, 0, 1) * (np.sin(tt * 2 * math.pi * 1.25) > -0.75)
    gate = lowpass(gate * (tt < CUT1 - 0.15), 40)
    add(scratch * gate, gain=0.14, pan=0.1)

    # acordes: suspense, abertura e descanso (graves, com leve desafino)
    def pad(notes, a, b, gain, bright=900):
        seg = np.zeros(n)
        for m in notes:
            for det in (-0.07, 0.05):
                f = note(m + det)
                ph = 2 * math.pi * f * tt + rng.uniform(0, 6)
                seg += np.sin(ph) + 0.4 * np.sin(2 * ph + 1) + 0.18 * np.sin(3 * ph)
        e = np.interp(tt, [a, a + 0.9, b - 0.5, b + 0.7], [0, 1, 1, 0])
        seg = lowpass(seg * e, bright) * (0.88 + 0.12 * np.sin(tt * 3.1))
        add(seg, gain=gain / len(notes), pan=-0.2)
        add(np.roll(seg, 380), gain=gain / len(notes), pan=0.35)

    pad([45, 52, 59], 0.3, CUT1, 0.10, 500)
    pad([41, 53, 57, 64], CUT1 - 0.3, CRACK, 0.20, 1100)
    pad([38, 50, 57, 62, 65], CRACK, CUT2, 0.24, 1300)
    pad([43, 55, 59, 62, 69], CUT2 - 0.1, CUT3, 0.20, 1700)
    pad([48, 55, 60, 64, 67], CUT3 - 0.05, 11.6, 0.17, 1500)

    def bell(m, at, gain, pan=0.0, length=2.2):
        k = np.arange(int(SR * length)) / SR
        f = note(m)
        add((np.sin(2 * math.pi * f * k + 1.6 * np.exp(-k * 7) * np.sin(2 * math.pi * f * 3.01 * k)) + 0.3 * np.sin(2 * math.pi * f * 2 * k)) * np.exp(-k * 3.2), at, gain, pan)

    for i, (m, at) in enumerate(((76, 2.5), (71, 3.05), (79, 3.6))):
        bell(m, at, 0.045, (-0.5, 0.4, 0)[i])
    for i, m in enumerate((69, 72, 76, 81, 84, 88)):
        bell(m, CUT1 + 0.12 + i * 0.2, 0.05, math.sin(i * 2) * 0.6)
    for i, m in enumerate((74, 79, 83, 86, 91, 95, 98)):
        bell(m, CUT2 + 0.05 + i * 0.21, 0.05 + i * 0.004, math.cos(i * 2) * 0.6, 1.6)
    for m, at in ((84, CUT3 + 0.1), (79, CUT3 + 0.42), (76, CUT3 + 0.74), (72, CUT3 + 1.06), (88, CUT3 + 1.4)):
        bell(m, at, 0.06, 0.2)

    # o céu racha: quatro estalos, cada um mais fundo
    for i, at in enumerate((0, 0.24, 0.42, 0.6)):
        k = np.arange(int(SR * 1.3)) / SR
        ice = sum(np.sin(2 * math.pi * f * k + i) * np.exp(-k * d) for f, d in ((2130 - i * 160, 16), (3370 - i * 210, 24), (4710, 34), (1240 - i * 90, 12)))
        crackle = band(rng.standard_normal(len(k)), 1500, 7000) * np.exp(-k * 26)
        thump = np.sin(2 * math.pi * (70 - 26 * np.minimum(1, k * 3)) * k) * np.exp(-k * 5)
        add(ice * 0.12 + crackle * 0.9 + thump * (0.5 + 0.3 * i), CRACK + at, 0.24 + 0.05 * i, (-0.3, 0.3, -0.1, 0.1)[i])
    # a página sobe e se desfaz
    k = np.arange(int(SR * 1.7)) / SR
    add(band(rng.standard_normal(len(k)), 900, 3600) * np.sin(np.minimum(1, k / 1.7) * math.pi) ** 2, CUT2, 0.10, 0.3)
    # manhã: pássaros, papel e a aba da mochila
    for at, f0 in ((9.75, 3100), (9.92, 3500), (10.9, 2800), (11.05, 3300), (11.2, 2950)):
        k = np.arange(int(SR * 0.09)) / SR
        add(np.sin(2 * math.pi * (f0 * k + 5200 * k ** 2)) * np.sin(k / 0.09 * math.pi), at, 0.035, -0.6)
    k = np.arange(int(SR * 0.3)) / SR
    add(band(rng.standard_normal(len(k)), 1200, 5200) * np.exp(-((k - 0.1) / 0.06) ** 2), CUT3 + 0.88, 0.16, 0.2)
    add(np.sin(2 * math.pi * 92 * k) * np.exp(-k * 22) + band(rng.standard_normal(len(k)), 200, 900) * np.exp(-k * 30) * 0.7, CUT3 + 1.12, 0.35, 0.2)

    # sala: cauda curta de ruído
    m = int(SR * 1.5)
    ir = rng.standard_normal((m, 2)) * np.exp(-np.arange(m) / SR * 3.6)[:, None]
    size = 1 << (n + m).bit_length()
    for ch in range(2):
        wet = np.fft.irfft(np.fft.rfft(out[:, ch], size) * np.fft.rfft(lowpass(ir[:, ch], 3800), size), size)[:n]
        out[:, ch] += wet * 0.018
    out *= env([(0, 0), (0.25, 1), (11.3, 1), (11.95, 0), (12, 0)])[:, None]
    out *= 0.82 / np.max(np.abs(out))
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((out * 32767).astype("<i2").tobytes())


if __name__ == "__main__":
    work = sys.argv[1]
    os.makedirs(work, exist_ok=True)
    if len(sys.argv) > 2:  # só alguns quadros, para conferir
        for i in map(int, sys.argv[2].split(",")):
            frame(i).save(f"{work}/still_{i:03d}.png")
        sys.exit()
    enc = subprocess.Popen(["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
                            "-c:v", "ffv1", f"{work}/frames.mkv"], stdin=subprocess.PIPE)
    for i in range(N):
        enc.stdin.write(frame(i).tobytes())
    enc.stdin.close()
    enc.wait()
    soundtrack(f"{work}/sound.wav")
    # prévia grande, para ver fora do jogo
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", f"{work}/frames.mkv", "-i", f"{work}/sound.wav", "-vf", "scale=1280:720:flags=neighbor",
                    "-c:v", "libx264", "-crf", "14", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", f"{work}/a-passagem-rascunho.mp4"], check=True)
    # o do jogo: pequeno, com a cor inteira (4:4:4) para os pixels não borrarem
    os.makedirs("Pokerraria/Assets/Cutscenes", exist_ok=True)
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", f"{work}/frames.mkv", "-i", f"{work}/sound.wav", "-c:v", "libtheora", "-pix_fmt", "yuv444p",
                    "-q:v", "9", "-g", "24", "-c:a", "libvorbis", "-q:a", "5", "Pokerraria/Assets/Cutscenes/Prologue.ogv"], check=True)
