"""Os quadros do evento do Pikachu (docs/EVENTOS.md): seis momentos, em pixel art, para ver a forma antes de fazer.

O chão, as árvores e os morros são os lugares da Pokédex (tools/gui/draw_dex.py), e os Pokémon são os sprites do mod, sem
redesenho. Quem joga aparece como silhueta, porque cada um tem a sua cara.

    python3 tools/eventos/quadros.py docs/imagens/evento-pikachu.png
"""
import importlib.util
import math
import random
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

RAIZ = Path(__file__).resolve().parents[2]
MOD = RAIZ / 'Pokerraria/Assets'
W, H, CHAO, ESCALA = 328, 128, 101, 3
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16 - 0.47
FONTE = '/usr/share/fonts/truetype/google-fonts/Poppins-%s.ttf'

_molde = importlib.util.spec_from_file_location('draw_dex', RAIZ / 'tools/gui/draw_dex.py')
dex = importlib.util.module_from_spec(_molde)
_molde.loader.exec_module(dex)


def ceu(tons, nuvens=(), tons_nuvem=(), seed=1):
    """O céu, do alto para baixo, com nuvens em (x, y, largura)."""
    s = dex.sky(dex.c(*tons))
    for i, (x, y, w) in enumerate(nuvens):
        dex.cloud(s, x, y, w, dex.c(*tons_nuvem), seed + i)
    return Image.fromarray(s.image())


def camada(lugar, qual=1, luz=(1, 1, 1), vira=False):
    im = Image.open(MOD / f'GUI/Dex/{lugar}.png').convert('RGBA').crop((0, 128 * qual, W, 128 * qual + 128))
    if vira:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    a = np.array(im).astype(float)
    a[..., :3] = np.clip(a[..., :3] * luz, 0, 255)
    return Image.fromarray(a.astype(np.uint8))


def pokemon(nome, alto, quadro=0, vira=False, gira=0, cor=None, forca=1.0):
    folha = Image.open(MOD / f'Pokemon/{nome}.png').convert('RGBA')
    im = folha.crop((0, alto * quadro, folha.width, alto * (quadro + 1)))
    im = im.resize((im.width // 2, im.height // 2), Image.NEAREST)
    im = im.crop(im.getbbox())
    if vira:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if gira:
        im = im.rotate(gira, Image.NEAREST, True)
        im = im.crop(im.getbbox())
    if cor:
        a = np.array(im).astype(float)
        a[..., :3] = a[..., :3] * (1 - forca) + np.array(cor) * forca
        im = Image.fromarray(a.astype(np.uint8))
    return im


def poe(tela, im, x, base, centro=True):
    tela.alpha_composite(im, (int(x - im.width / 2) if centro else int(x), int(base - im.height)))


def alguem(tela, x, base, pose, luz=(1, -1), cor=(30, 32, 58), borda=(128, 150, 206), vira=False):
    """Quem joga: uma silhueta com um fio de luz do lado de onde ela vem."""
    m = Image.new('L', (48, 44))
    d = ImageDraw.Draw(m)
    perna = lambda *p: d.line(p, fill=255, width=3)
    braco = lambda *p: d.line(p, fill=255, width=2)

    def cabeca(cx, cy):
        d.ellipse((cx - 4, cy - 4, cx + 4, cy + 4), fill=255)
        d.polygon([(cx - 5, cy + 1), (cx - 5, cy - 3), (cx - 1, cy - 6), (cx + 4, cy - 4), (cx + 4, cy - 1)], fill=255)
        d.line((cx - 5, cy - 4, cx - 7, cy - 5), fill=255)
        d.line((cx, cy + 4, cx, cy + 6), fill=255, width=3)

    if pose == 'olha':
        cabeca(23, 13); d.rectangle((20, 18, 26, 29), fill=255); d.rectangle((16, 19, 19, 27), fill=255)
        perna(22, 29, 21, 41); perna(25, 29, 26, 41); braco(21, 20, 18, 28); braco(25, 20, 29, 27)
    elif pose == 'corre':
        cabeca(28, 14); d.polygon([(22, 19), (29, 18), (28, 30), (21, 30)], fill=255); d.rectangle((17, 20, 21, 28), fill=255)
        perna(23, 30, 17, 36, 11, 37); perna(26, 30, 31, 35, 29, 41); braco(26, 21, 31, 27, 36, 24)
    elif pose == 'frente':
        cabeca(24, 12); d.rectangle((20, 17, 27, 29), fill=255)
        perna(22, 29, 18, 41); perna(26, 29, 30, 41); braco(20, 18, 12, 17, 6, 13); braco(27, 18, 35, 17, 41, 13)
    elif pose == 'cai':
        cabeca(30, 26); d.polygon([(18, 31), (27, 28), (30, 34), (20, 38)], fill=255)
        perna(19, 36, 11, 39, 5, 40); perna(21, 37, 17, 41); braco(28, 32, 33, 40)
    elif pose == 'anda':
        cabeca(24, 13); d.rectangle((20, 18, 26, 29), fill=255); d.rectangle((16, 19, 19, 27), fill=255)
        perna(22, 29, 18, 41); perna(24, 29, 29, 41); braco(25, 20, 29, 28)
    forma = np.array(m) > 0
    fora = np.roll(np.roll(~forma, -luz[0], 1), -luz[1], 0)
    arte = np.zeros(forma.shape + (4,), np.uint8)
    arte[forma] = (*cor, 255)
    arte[forma & fora] = (*borda, 255)
    im = Image.fromarray(arte)
    if vira:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    tela.alpha_composite(im, (int(x) - 24, int(base) - 42))


def ave(d, x, y, t, asa, cor, rumo=0.0, costas=None):
    """Uma ave: corpo e duas asas, na altura em que elas estão. De perto as asas são cheias."""
    c, s = math.cos(rumo), math.sin(rumo)
    p = lambda a, b: (x + a * c - b * s, y + a * s + b * c)
    alto = math.sin(asa) * t * 0.7
    if t < 5:
        for lado in (-1, 1):
            d.line([p(0, 0), p(lado * t * 0.5, -alto * 0.8 - 1), p(lado * t, -alto * 0.4)], fill=cor)
        return
    for lado in (-1, 1):
        d.polygon([p(0, -t * 0.16), p(lado * t * 0.5, -alto - t * 0.2), p(lado * t * 1.05, -alto * 0.5), p(lado * t * 0.62, -alto * 0.35 + t * 0.16), p(0, t * 0.2)], fill=cor)
        if costas:
            d.line([p(0, -t * 0.16), p(lado * t * 0.5, -alto - t * 0.2), p(lado * t * 1.05, -alto * 0.5)], fill=costas)
    d.polygon([p(-t * 0.13, 0), p(0, -t * 0.42), p(t * 0.13, 0), p(t * 0.16, t * 0.5), p(-t * 0.16, t * 0.5)], fill=cor)


def chuva(tela, quanta, cor=(168, 196, 232), forca=110, tomba=3, seed=1):
    r = random.Random(seed)
    c = Image.new('RGBA', (W, H))
    d = ImageDraw.Draw(c)
    for _ in range(quanta):
        x, y, n = r.randrange(-10, W + 20), r.randrange(-8, CHAO + 4), r.randrange(4, 10)
        d.line((x, y, x - n * tomba / 7, y + n), fill=(*cor, r.randrange(forca // 2, forca)))
    for _ in range(quanta // 6):
        x = r.randrange(W)
        d.point([(x, CHAO), (x - 1, CHAO - 1), (x + 1, CHAO - 1)], fill=(*cor, forca))
    tela.alpha_composite(c)


def raio(tela, de, ate, seed, cor=(255, 236, 120), grosso=2, galhos=3):
    r = random.Random(seed)
    brilho, nucleo = Image.new('RGBA', (W, H)), Image.new('RGBA', (W, H))
    db, dn = ImageDraw.Draw(brilho), ImageDraw.Draw(nucleo)

    def risca(a, b, g, n):
        longe = max(1.0, math.dist(a, b))
        pontos, passos = [a], max(3, int(longe / 8))
        nx, ny, foge = -(b[1] - a[1]) / longe, (b[0] - a[0]) / longe, 0.0
        for i in range(1, passos):
            t = (i + r.uniform(-0.3, 0.3)) / passos
            foge = foge * 0.55 + r.uniform(-5, 5)
            pontos.append((a[0] + (b[0] - a[0]) * t + nx * foge, a[1] + (b[1] - a[1]) * t + ny * foge))
        pontos.append(b)
        db.line(pontos, fill=(*cor, 90), width=g + 6)
        db.line(pontos, fill=(*cor, 190), width=g + 2)
        dn.line(pontos, fill=(255, 255, 240, 255), width=g)
        for _ in range(n):
            p = r.choice(pontos[1:-1])
            risca(p, (p[0] + r.uniform(-60, 60), p[1] + r.uniform(8, 40)), 1, 0)

    risca(de, ate, grosso, galhos)
    tela.alpha_composite(brilho)
    tela.alpha_composite(nucleo)


def clarao(tela, x, y, r, cor, forca):
    yy, xx = np.mgrid[0:H, 0:W]
    a = np.clip(1 - np.hypot(xx - x, yy - y) / r, 0, 1) ** 1.6 * forca + np.tile(BAYER, (H // 4 + 1, W // 4 + 1))[:H, :W] * 0.06
    luz = np.zeros((H, W, 4), np.uint8)
    luz[..., :3] = cor
    luz[..., 3] = np.clip(np.round(a * 9) / 9, 0, 1) * 255
    tela.alpha_composite(Image.fromarray(luz))


def coracoes(tela, x, y, cheios, todos=5):
    d = ImageDraw.Draw(tela)
    desenho = ['.##.##.', '#######', '#######', '.#####.', '..###..', '...#...']
    for i in range(todos):
        cor = (255, 92, 122) if i < cheios else (70, 58, 92)
        for yy, linha in enumerate(desenho):
            for xx, ch in enumerate(linha):
                if ch == '#':
                    d.point((x + i * 9 + xx, y + yy), fill=cor if not (i < cheios and (xx, yy) in ((1, 1), (2, 1))) else (255, 196, 206))


def barra(tela, x, y, w, parte, cor):
    d = ImageDraw.Draw(tela)
    d.rectangle((x - 2, y - 2, x + w + 2, y + 7), fill=(20, 18, 44), outline=(214, 164, 72))
    d.rectangle((x, y, x + w, y + 5), fill=(44, 40, 80))
    d.rectangle((x, y, x + int(w * parte), y + 5), fill=cor)
    d.line((x, y + 1, x + int(w * parte), y + 1), fill=tuple(min(255, v + 60) for v in cor))


# ---------------------------------------------------------------- os seis momentos
def grito():
    t = ceu(('3c78cc', '5594de', '76b0ec', '9ccaf5', 'c4e2fa', 'e6f4fc'), ((40, 40, 60), (120, 26, 44), (300, 58, 50)), ('86a8d6', 'aac6e8', 'd0e2f5', 'f0f7ff'), 3)
    clarao(t, 236, 28, 62, (255, 250, 214), 0.85)
    ImageDraw.Draw(t).ellipse((226, 18, 246, 38), fill=(255, 252, 226))
    t.alpha_composite(camada('Surface', luz=(1.15, 1.2, 1.1)))
    d, r = ImageDraw.Draw(t), random.Random(4)
    for i in range(44):
        a = r.gauss(0, 1)
        x, y = 232 + a * 46, 28 + r.gauss(0, 1) * 13 + abs(a) * 3
        ave(d, x, y, r.choice((3, 4, 4, 6, 7, 8)), r.uniform(-1.2, 1.4), (50, 36, 54), r.uniform(-0.3, 0.3))
    # a sombra do bando correndo na grama
    s = Image.new('RGBA', (W, H))
    ds = ImageDraw.Draw(s)
    for i in range(16):
        x = r.randrange(120, 300)
        ds.ellipse((x, CHAO + 1, x + r.randrange(5, 12), CHAO + 3), fill=(10, 30, 26, 130))
    t.alpha_composite(s)
    alguem(t, 84, CHAO + 1, 'olha', borda=(150, 196, 240))
    poe(t, pokemon('Pikachu', 80, 1), 166, CHAO + 2)
    for x, y in ((184, 95), (190, 92), (198, 97)):
        d.line((x, y, x + 5, y - 1), fill=(244, 240, 214))
    return t


def colo():
    t = ceu(('222b3e', '2e3a50', '3f4d66', '56667f', '708198', '8a9bb0'), tuple((k * 47 - 6, 16 + (k * 29) % 22, 70 + (k * 13) % 40) for k in range(8)), ('2a3448', '3a465e', '4e5c76', '66758f', '8492a8'), 7)
    t.alpha_composite(camada('Rain', luz=(1.35, 1.35, 1.4)))
    clarao(t, 312, 84, 44, (255, 200, 130), 0.85)
    d = ImageDraw.Draw(t)
    # o Centro, já dá para ver a luz
    d.rectangle((298, 78, 328, CHAO), fill=(64, 52, 84))
    d.polygon([(292, 79), (303, 66), (328, 66), (328, 79)], fill=(206, 74, 88))
    d.line((292, 79, 328, 79), fill=(130, 40, 62))
    d.rectangle((304, 84, 311, 92), fill=(255, 226, 150))
    d.rectangle((317, 84, 328, CHAO), fill=(255, 238, 186))
    r = random.Random(8)
    for _ in range(14):
        ave(d, r.randrange(20, 290), r.randrange(8, 30), r.choice((3, 4, 5, 6)), r.uniform(-1, 1.2), (38, 34, 52), r.uniform(-0.4, 0.4))
    # onde cada um vai cair, um instante antes
    for x0, y0, x1, y1 in ((62, 22, 130, 84), (232, 16, 176, 80)):
        for i in range(0, 13, 2):
            a, b = i / 13, (i + 1) / 13
            d.line((x0 + (x1 - x0) * a, y0 + (y1 - y0) * a, x0 + (x1 - x0) * b, y0 + (y1 - y0) * b), fill=(255, 116, 108), width=2)
    ave(d, 84, 42, 12, 1.25, (74, 46, 46), 2.35, (150, 96, 74))
    ave(d, 215, 36, 12, 1.25, (74, 46, 46), -2.45, (150, 96, 74))
    alguem(t, 146, CHAO + 1, 'corre', borda=(214, 180, 150))
    poe(t, pokemon('Pikachu', 80, 0, vira=True), 160, CHAO - 9)
    d.line((149, 82, 157, 87, 166, 85), fill=(30, 32, 58), width=2)
    chuva(t, 170)
    barra(t, 116, 7, 96, 0.68, (96, 206, 176))
    coracoes(t, 142, 19, 3)
    return t


def frente():
    t = ceu(('100e24', '1a1734', '282446', '3a345c', '504874', '665c8a'), tuple((k * 44 - 4, 12 + (k * 31) % 24, 66 + (k * 17) % 40) for k in range(9)), ('1a1732', '262244', '363058', '484070', '5e5486'), 21)
    clarao(t, 262, 16, 90, (170, 150, 236), 0.5)
    t.alpha_composite(camada('Rain', luz=(0.75, 0.75, 1.0)))
    d = ImageDraw.Draw(t)
    # o bando inteiro vira um funil e desce em cima dos dois
    clarao(t, 146, 78, 44, (206, 190, 255), 0.5)
    r, todas = random.Random(12), []
    for i in range(62):
        k = i / 61
        a = k * math.pi * 9 + 0.6
        largo = 58 * (1 - k) ** 1.1 + 9
        eixo = (296 - 122 * k, 2 + 66 * k ** 0.85)
        x, y = eixo[0] + math.cos(a) * largo * 0.8 + r.uniform(-3, 3), eixo[1] + math.sin(a) * largo * 0.44 - math.cos(a) * largo * 0.28 + r.uniform(-3, 3)
        todas.append((math.sin(a), x, y, 4 + 4.5 * k + (1.5 if math.sin(a) > 0 else 0)))
    for perto, x, y, tam in sorted(todas):
        cor = (30, 22, 44) if perto < -0.2 else r.choice(((64, 40, 60), (88, 56, 66), (112, 74, 74)))
        ave(d, x, y, tam, r.uniform(-1.1, 1.4), cor, 2.5 + r.uniform(-0.6, 0.6))
    poe(t, pokemon('Pikachu', 80, 0, vira=True, gira=-70), 104, CHAO + 2)
    alguem(t, 142, CHAO + 1, 'frente', luz=(1, -1), cor=(24, 24, 48), borda=(196, 180, 250))
    chuva(t, 230, cor=(178, 180, 236), tomba=5, seed=5)
    # a direção que não dá para soltar, contra o vento
    cx, cy = 58, 58
    d.ellipse((cx - 14, cy - 14, cx + 14, cy + 14), fill=(20, 18, 44), outline=(92, 80, 140))
    d.arc((cx - 14, cy - 14, cx + 14, cy + 14), -90, 170, fill=(255, 214, 96), width=3)
    d.rounded_rectangle((cx - 6, cy - 6, cx + 6, cy + 6), 2, fill=(240, 236, 250), outline=(120, 110, 160))
    d.polygon([(cx - 2, cy - 4), (cx + 3, cy), (cx - 2, cy + 4)], fill=(40, 34, 74))
    return t


def reage():
    t = ceu(('4a4478', '6c649c', '9890c0', 'c6bcda', 'ece2ea', 'fff6e4'), tuple((k * 44 - 4, 8 + (k * 31) % 18, 60 + (k * 17) % 40) for k in range(9)), ('4a4274', '665c92', '8c82b2', 'bcb0d0', 'f0e6ee'), 31)
    clarao(t, 170, 50, 130, (255, 244, 170), 0.9)
    t.alpha_composite(camada('Rain', luz=(0.5, 0.46, 0.7)))
    d, r = ImageDraw.Draw(t), random.Random(21)
    for i in range(40):
        a, dist = r.uniform(math.pi * 0.98, math.pi * 2.02), r.uniform(52, 150)
        ave(d, 170 + math.cos(a) * dist * 1.1, 56 + math.sin(a) * dist * 0.4, r.choice((5, 7, 8, 9, 11)), r.uniform(0.6, 1.5), (54, 32, 62), a + math.pi / 2 + r.uniform(-0.5, 0.5))
    for k, (x, y) in enumerate(((44, 50), (84, 22), (264, 20), (306, 44), (242, 72), (96, 74))):
        raio(t, (170, 52), (x, y), 30 + k, grosso=1, galhos=1)
    raio(t, (186, -8), (171, 44), 5, grosso=3, galhos=0)
    clarao(t, 171, 54, 36, (255, 252, 210), 1.0)
    poe(t, pokemon('Pikachu', 80, 0, gira=-14), 171, 70)
    for x, y in ((60, 78), (118, 66), (222, 84), (286, 74), (250, 54), (30, 88)):
        d.line((x, y, x + 3, y - 2, x + 6, y - 2), fill=(110, 74, 78), width=2)
    alguem(t, 128, CHAO + 1, 'cai', cor=(34, 28, 58), borda=(255, 240, 160))
    return t


def luta():
    t = ceu(('1c1d36', '2a2b4a', '3c3e62', '54577c', '70759a', '8b90b0'), tuple((k * 45 - 2, 12 + (k * 27) % 24, 66 + (k * 19) % 40) for k in range(8)), ('22233e', '323454', '474a6e', '61658a', '8085a6'), 51)
    raio(t, (206, 6), (188, 76), 44, cor=(170, 176, 255), grosso=1, galhos=2)
    t.alpha_composite(camada('Rain', luz=(1.0, 1.0, 1.15)))
    d = ImageDraw.Draw(t)
    sombra = Image.new('RGBA', (W, H))
    ImageDraw.Draw(sombra).ellipse((220, CHAO, 256, CHAO + 4), fill=(8, 10, 22, 150))
    t.alpha_composite(sombra)
    poe(t, pokemon('Fearow', 128, 1), 238, CHAO - 22)
    for x, y, n in ((272, 62, 22), (278, 72, 16), (270, 82, 20)):
        d.line((x, y, x + n, y - 3), fill=(176, 188, 220))
    alguem(t, 56, CHAO + 1, 'olha', borda=(214, 206, 150))
    clarao(t, 118, 90, 30, (255, 240, 130), 0.75)
    poe(t, pokemon('Pikachu', 80, 0, vira=True), 118, CHAO + 2)
    for x, y, sx in ((104, 80, -1), (99, 92, -1), (133, 79, 1), (138, 91, 1), (112, 68, -1), (126, 67, 1)):
        d.line((x, y, x + 3 * sx, y - 3, x + 4 * sx, y, x + 8 * sx, y - 4), fill=(255, 246, 170))
    chuva(t, 200, tomba=4, seed=9)
    barra(t, 18, 9, 82, 0.2, (240, 96, 96))
    barra(t, 228, 9, 82, 0.9, (96, 206, 126))
    return t


def depois():
    t = ceu(('5688d4', '78a6e4', 'a2c4ee', 'cfdcf0', 'f6e4dc', 'ffe6c4'), (), (), 61)
    arco = Image.new('RGBA', (W, H))
    da = ImageDraw.Draw(arco)
    for k, cor in enumerate(((240, 96, 104), (250, 164, 92), (252, 226, 116), (126, 214, 136), (104, 172, 236), (158, 124, 220))):
        da.arc((52 + k * 3, 30 + k * 3, 296 - k * 3, 216 - k * 3), 180, 360, fill=(*cor, 170), width=3)
    a = np.array(arco)
    xadrez = np.indices((H, W)).sum(0) % 2 == 0
    a[..., 3] = np.where(xadrez, a[..., 3], a[..., 3] // 2)
    t.alpha_composite(Image.fromarray(a))
    longe = pokemon('Zapdos', 192, 1, cor=(96, 104, 168), forca=0.86)
    poe(t, longe, 62, 56)
    frente_ = dex.Layer()
    for i, (x, y, w) in enumerate(((28, 40, 78), (96, 52, 56), (214, 20, 60), (306, 34, 64), (158, 12, 40))):
        dex.cloud(frente_, x, y, w, dex.c('a9b4dc', 'c8cfea', 'e4e2f0', 'fdf2ee'), 70 + i)
    t.alpha_composite(Image.fromarray(frente_.image()))
    t.alpha_composite(camada('Surface', luz=(1.25, 1.2, 1.0), vira=True))
    d = ImageDraw.Draw(t)
    d.rectangle((262, 66, 328, CHAO), fill=(238, 226, 220))
    d.polygon([(254, 67), (270, 48), (328, 48), (328, 67)], fill=(214, 78, 90))
    d.line((270, 48, 328, 48), fill=(246, 132, 132))
    d.line((254, 67, 328, 67), fill=(150, 44, 64))
    d.rectangle((270, 74, 281, 85), fill=(150, 206, 236), outline=(206, 180, 176))
    d.rectangle((292, 74, 312, CHAO), fill=(255, 242, 200), outline=(206, 180, 176))
    d.line((302, 74, 302, CHAO), fill=(214, 164, 120))
    coracoes(t, 298, 55, 1, 1)
    alguem(t, 172, CHAO + 1, 'anda', cor=(44, 42, 74), borda=(236, 206, 170))
    poe(t, pokemon('Pikachu', 80, 1, vira=True), 200, CHAO + 2)
    coracoes(t, 184, 58, 1, 1)
    for x in (60, 120, 226):
        d.line((x, CHAO + 1, x + 14, CHAO + 1), fill=(190, 226, 250))
    return t


MOMENTOS = [
    (grito, 'O grito', 'Você mexeu com um Spearow. O bando volta para\ncobrar, e no caminho tem um Pikachu.'),
    (colo, 'No colo', 'Ele não anda. Você leva ele até o Centro, sem\nmão livre para arma. O escudo é o seu corpo.'),
    (frente, 'Ficar na frente', 'O Fearow derruba os dois quase na porta. O bando\ninteiro desce, e você segura contra o vento.'),
    (reage, 'O raio', 'Se você não soltar, ele pula por cima do seu\nombro e chama a tempestade.'),
    (luta, 'O Fearow', 'Sobra um. É a primeira vez que o Pikachu luta do\nseu lado, com quase nada de vida.'),
    (depois, 'Depois da chuva', 'Ele não quer entrar na bola. E lá no alto, alguém\nassistiu à tempestade.'),
]


def folha():
    lw, lh, margem, texto = W * ESCALA, H * ESCALA, 26, 108
    im = Image.new('RGB', (lw * 2 + margem * 3, (lh + texto) * 3 + margem * 2 - 6), (14, 13, 30))
    d = ImageDraw.Draw(im)
    titulo, corpo = ImageFont.truetype(FONTE % 'Bold', 32), ImageFont.truetype(FONTE % 'Medium', 23)
    for i, (quadro, nome, fala) in enumerate(MOMENTOS):
        x, y = margem + (i % 2) * (lw + margem), margem + (i // 2) * (lh + texto)
        im.paste(quadro().convert('RGB').resize((lw, lh), Image.NEAREST), (x, y))
        d.rectangle((x - 2, y - 2, x + lw + 1, y + lh + 1), outline=(214, 164, 72), width=2)
        d.text((x + 2, y + lh + 6), f'{i + 1}. {nome}', font=titulo, fill=(255, 214, 96))
        d.multiline_text((x + 2 + d.textlength(f'{i + 1}. {nome}', font=titulo) + 24, y + lh + 11), fala, font=corpo, fill=(226, 222, 244), spacing=6)
    return im


if __name__ == '__main__':
    destino = Path(sys.argv[1])
    destino.parent.mkdir(parents=True, exist_ok=True)
    folha().save(destino)
