"""Desenha a Mica e o Xisto, os dois treinadores do Ginásio do Brock (ver Content/NPCs/Trainers/GymTrainer.cs).

Cada pessoa é feita de peças: a cabeça e o tronco são grades de letras, braços e pernas são linhas grossas que dobram, e cada
peça ganha o seu contorno ao ser colada. Olham para a direita. Quadros: parado, seis passos, a mão que joga a bola e a
comemoração. Rodar da raiz do repo: python3 tools/sprites/draw_gym_trainers.py [--ver]
Grava Pokerraria/Assets/NPCs/Trainers/Mica.png e Xisto.png.
"""
import math
import sys

import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/NPCs/Trainers/"
W, H = 46, 60
INK = (16, 10, 22)


class Frame:
    def __init__(self):
        self.px = np.zeros((H, W, 4), np.uint8)

    def paste(self, part, x, y, ink=INK):
        """Cola uma peça (um dicionário de pontos) com o contorno dela."""
        spots = {(int(px + x), int(py + y)): color for (px, py), color in part.items()}
        for px, py in spots:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                p = (px + dx, py + dy)
                if p not in spots and 0 <= p[0] < W and 0 <= p[1] < H:
                    self.px[p[1], p[0]] = (*ink, 255)
        for (px, py), color in spots.items():
            if 0 <= px < W and 0 <= py < H:
                self.px[py, px] = (*color, 255)


def grid(text, colors):
    out = {}
    for y, row in enumerate(text.strip("\n").split("\n")):
        for x, ch in enumerate(row):
            if ch not in ". ":
                out[x, y] = colors[ch]
    return out


def limb(points, widths, tones):
    """Uma linha grossa por vários pontos: a cor muda em cada trecho e fica mais clara do lado da luz (em cima, à direita)."""
    out = {}
    for k in range(len(points) - 1):
        (x0, y0), (x1, y1) = points[k], points[k + 1]
        long = max(0.01, math.hypot(x1 - x0, y1 - y0))
        nx, ny = (y1 - y0) / long, -(x1 - x0) / long
        if nx * 0.6 - ny * 0.8 < 0:
            nx, ny = -nx, -ny
        light, body, shade = tones[k]
        r0, r1 = widths[k] / 2, widths[k + 1] / 2
        n = max(2, int(math.hypot(x1 - x0, y1 - y0) * 3))
        for i in range(n + 1):
            t = i / n
            cx, cy, r = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, r0 + (r1 - r0) * t
            for y in range(math.floor(cy - r), math.ceil(cy + r) + 1):
                for x in range(math.floor(cx - r), math.ceil(cx + r) + 1):
                    d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
                    if d > r:
                        continue
                    side = (x + 0.5 - cx) * nx + (y + 0.5 - cy) * ny
                    out[x, y] = light if side > r * 0.35 else shade if side < -r * 0.45 else body
    return out


def shift(part, dx, dy):
    return {(x + dx, y + dy): c for (x, y), c in part.items()}


def join(*parts):
    out = {}
    for p in parts:
        out.update(p)
    return out


def dark(c, by=0.72, cold=8):
    return tuple(int(min(255, v * by + (cold if i == 2 else 0))) for i, v in enumerate(c))


def far(part):
    """O que está do outro lado do corpo fica mais escuro."""
    return {p: dark(c) for p, c in part.items()}


# ------------------------------------------------------------------ Mica
M = {
    "Y": (255, 230, 122), "y": (246, 192, 60), "o": (206, 136, 44), "O": (160, 98, 40),
    "W": (248, 255, 255), "c": (150, 230, 244), "g": (108, 110, 132), "G": (72, 72, 94),
    "h": (54, 34, 44), "H": (96, 62, 66), "S": (226, 162, 116), "s": (198, 130, 90), "d": (152, 92, 68),
    "w": (255, 255, 255), "e": (38, 30, 56), "f": (170, 100, 70), "m": (128, 52, 56),
    "R": (244, 96, 92), "r": (186, 50, 70), "T": (108, 222, 206), "t": (54, 172, 166), "u": (30, 116, 128),
    "C": (248, 240, 220), "q": (208, 194, 172), "N": (112, 100, 142), "n": (74, 64, 104),
    "B": (168, 74, 66), "v": (112, 46, 56), "P": (206, 156, 96), "p": (150, 102, 66), "L": (236, 212, 158), "l": (186, 154, 104),
}
MICA_HEAD = grid("""
.....YYYYYYYy.........
...YYYYYYYyyyyy.......
..YYYYYYyyyyyyyo......
.YYYYYyyyyyyyyyoo.gg..
.YYYYyyyyyyyyyyoogcWg.
YYYYyyyyyyyyyyyoogWWWg
YYYyyyyyyyyyyyyoogcWWg
YYyyyyyyyyyyyyooo.gGg.
OOOOOOOOOOOOOOOOO.....
oooooyyyyyyyyyyyyyyyo.
.OOOOOOOOOOOOOOOOOOO..
..hhHhhsdssssSSSS.....
.hHHhhhhdsseeeSSS.....
hHHhhhhhdsswweSSSS....
hHhhhhhhdsswweSSSs....
hhhhhhh.ddswweSSS.....
.hhhhh..ddfsfsSSS.....
..hhh....ddsssmm......
..........ddsss.......
""", M)
MICA_HAPPY = join(MICA_HEAD, grid("""
......................
......................
......................
......................
......................
......................
......................
......................
......................
......................
......................
......................
........dsssssSSS.....
........dsseeeeSSS....
........dsesssseSs....
........ddssssSSS.....
........ddfsmmmSS.....
.........ddsmmm.......
""", M))
MICA_TORSO = grid("""
..RRRRRRRR...
.rrRRRRRRRr..
.rTTrrrrrTTr.
uttTCCCCtTTt.
uttTTCCqCttTt
uttTTCCqqttTt
.uttTCCqqttTt
.uuttTTqqttt.
.uuutttqqttu.
..nNNNNNNNn..
..nnNNNNNNn..
""", M)
MICA_PACK = grid("""
..PPPPP
.PPPPPP
PPppPPP
PpLLLpP
PLllllL
PLlppLl
pLllllL
ppLLLpp
pPPPPPp
.pppppp
""", M)


def mica(near_arm, far_arm, near_leg, far_leg, bob=0, head=MICA_HEAD, lean=0):
    f = Frame()
    cx, hip = 22, 47 + bob
    skin, jacket = (M["S"], M["s"], M["d"]), (M["T"], M["t"], M["u"])
    shorts, boot = (M["N"], M["N"], M["n"]), (M["B"], M["B"], M["v"])

    def leg(foot, knee, back):
        (kx, ky), (fx, fy) = knee, foot
        thigh = limb([(cx, hip - 1), (kx, ky), (fx, fy - 3)], [5.6, 4.8, 3.8], [shorts, skin])
        shoe = limb([(fx, fy - 4), (fx, fy - 1)], [4.8, 4.8], [boot])
        toe = {(int(fx) + dx, int(fy) - 1 + dy): M["B"] if dy == 0 else M["v"] for dx in range(-2, 5) for dy in range(0, 2) if not (dx == 4 and dy == 0)}
        part = join(thigh, shoe, toe)
        return far(part) if back else part

    def arm(elbow, hand, back):
        sx, sy = cx - (1 if not back else -4) + lean, hip - 9.5
        part = join(limb([(sx, sy), elbow, hand], [5.2, 4.4, 3.2], [jacket, skin]), limb([hand, (hand[0] + 0.5, hand[1] + 0.8)], [3.8, 3.8], [skin]))
        return far(part) if back else part

    f.paste(arm(*far_arm, True), 0, 0)
    f.paste(leg(*far_leg, True), 0, 0)
    f.paste(leg(*near_leg, False), 0, 0)
    f.paste(MICA_PACK, cx - 13 + lean, hip - 13)
    f.paste(MICA_TORSO, cx - 7 + lean, hip - 12)
    f.paste(head, cx - 9 + lean, hip - 29)
    f.paste(arm(*near_arm, False), 0, 0)
    return f.px


# ------------------------------------------------------------------ Xisto
X = {
    "A": (98, 122, 196), "a": (62, 78, 150), "b": (40, 50, 108), "D": (26, 32, 76), "Y": (255, 226, 120), "y": (232, 170, 62),
    "S": (246, 200, 160), "s": (220, 164, 124), "d": (172, 114, 90), "G": (236, 236, 244), "g": (188, 190, 206), "j": (132, 134, 158),
    "e": (34, 28, 48), "w": (255, 255, 255), "N": (92, 88, 108), "n": (60, 56, 78), "K": (52, 46, 60), "k": (30, 26, 38), "R": (200, 70, 80),
    "L": (120, 104, 96), "l": (78, 66, 66), "F": (255, 244, 190), "f": (255, 196, 92), "o": (240, 136, 52), "m": (150, 70, 66),
}
XISTO_HEAD = grid("""
......aAAAAAa.....
....aaAAAAAAAAa...
...baaaAAAYYAAAa..
...bbaaaaaYyaaaa..
...DbbbbbbbbbbbbD.
....ddDDDDDDDDDDDDD
....jdssssSSSSs...
...ggjdsjjgGGgg...
...ggjdssewwSS....
...gjddssseeSSSS..
...jddsdsssSSSSSs.
....ddssssSSSSsd..
....ddsgGGGGGGGg..
.....dgGGGGGGGGGg.
.....ggGjjGGjjGGg.
......ggdmmmdsgg..
.......ddsssSs....
........ddsss.....
""", X)
XISTO_HAPPY = join(XISTO_HEAD, grid("""
..................
..................
..................
..................
..................
..................
..................
..................
........seeeSS....
........essseSSS..
..................
..................
..................
..................
......gGmmmmmGGg..
......ggmRRRmsgg..
""", X))
XISTO_TORSO = grid("""
...bAAAAAAa...
..baaAAAAAAa..
.bbaaaAGAAAAa.
.bbaaaAGAAAaa.
bbbaaaaYAAAaa.
bbbaaaaAAAAaa.
bbbaaaaYAAAaaa
bbbaaaaAAAAaaa
bbbbaaaYAAAaaa
.lLLLLLyYLLLL.
.llllllyylllL.
.bbbaaaaAAAaa.
.bbbaaaaAAAaaa
bbbbaaaaaAAaaa
bbbbaaaabAAaaa
bbbbaaaabbAaaa
bbbbbaa.bbbaaa
DbbbbbD..bbbbD
""", X)
XISTO_KEYS = grid("""
.yy.
y..Y
y..Y
.yY.
.Y.y
.Yyy
""", X)
LAMP = grid("""
...ll....
..l..l...
..l..l...
.LLLLLL..
.lffffl..
.LFFFfL..
.LFFFfL..
.LFFffL..
.lfooll..
.LLLLLL..
""", X)


def xisto(near_arm, far_arm, near_leg, far_leg, bob=0, head=XISTO_HEAD, lean=0, lamp=None, ball=None):
    f = Frame()
    cx, hip = 22, 42 + bob
    skin, coat = (X["S"], X["s"], X["d"]), (X["A"], X["a"], X["b"])
    pants, shoe = (X["N"], X["N"], X["n"]), (X["K"], X["K"], X["k"])

    def leg(foot, knee, back):
        (kx, ky), (fx, fy) = knee, foot
        part = limb([(cx, hip), (kx, ky), (fx, fy - 2)], [5.4, 4.8, 4.2], [pants, pants])
        toe = {(int(fx) + dx, int(fy) - 2 + dy): X["K"] if dy == 0 else X["k"] for dx in range(-2, 5) for dy in range(0, 3) if not (dx >= 4 and dy == 0)}
        part = join(part, toe)
        return far(part) if back else part

    def arm(elbow, hand, back):
        sx, sy = cx - (2 if not back else -4) + lean, hip - 16
        part = join(limb([(sx, sy), elbow, hand], [5.4, 4.6, 4.0], [coat, coat]), limb([hand, (hand[0] + 0.6, hand[1] + 1.0)], [3.8, 3.8], [skin]))
        return far(part) if back else part

    if lamp is not None:
        f.paste(LAMP, lamp[0], lamp[1])
    f.paste(arm(*far_arm, True), 0, 0)
    f.paste(leg(*far_leg, True), 0, 0)
    f.paste(leg(*near_leg, False), 0, 0)
    f.paste(XISTO_TORSO, cx - 7 + lean, hip - 19)
    f.paste(XISTO_KEYS, cx - 5 + lean, hip - 8)
    f.paste(head, cx - 8 + lean, hip - 37)
    f.paste(arm(*near_arm, False), 0, 0)
    return f.px


FLOOR = H - 2


def walk(maker, stride, arms, hip, knee_up, high, **more):
    """Seis quadros: pé na frente, peso, passando, e o mesmo com a outra perna."""
    frames = []
    for k in range(6):
        a = k / 6 * math.tau
        legs = []
        for phase in (0, math.pi):
            s = math.cos(a + phase)
            lift = max(0.0, -math.sin(a + phase)) * high
            foot = (22 + s * stride, FLOOR - lift)
            knee = (22 + s * stride * 0.55 + 1.6 + lift * 0.35, (hip + FLOOR) / 2 - 1 - lift * knee_up)
            legs.append((foot, knee))
        swing = math.cos(a)
        near = arms(-swing)
        away = arms(swing, True)
        bob = 1 if k in (1, 4) else 0
        frames.append(maker(near, away, legs[0], legs[1], bob=bob, **more))
    return frames


def mica_frames():
    def arms(s, back=False):
        x = 26 if back else 21
        return (x + s * 2.6 - 1, 41.5), (x + s * 6.0 + 0.5, 45.5 - abs(s) * 1.2)

    stand = mica(((19.5, 41.5), (20.5, 46)), ((27, 41.5), (28.5, 45.5)), ((20, FLOOR), (20, 52)), ((25, FLOOR), (25.4, 52)))
    steps = walk(mica, 5.2, arms, 47, 0.3, 3.6)
    throw = mica(((28, 37), (35.5, 35.5)), ((17, 41), (13, 43.5)), ((17, FLOOR), (18.4, 53)), ((28.5, FLOOR), (28.5, 52)), bob=1, lean=1)
    win = mica(((14.5, 32), (10.5, 23.5)), ((32, 32), (36, 23.5)), ((19, FLOOR), (19, 52)), ((26, FLOOR), (26.6, 52)), head=MICA_HAPPY)
    return [stand, *steps, throw, win]


def xisto_frames():
    def arms(s, back=False):
        if back:  # A mão do lampião vai firme na frente
            return (29 + s * 0.6, 35), (32 + s * 1.3, 39.5)
        return (19 + s * 2.4, 36), (20.5 + s * 5.0, 42.0 - abs(s))

    def held(near, away, near_leg, far_leg, **more):
        """Com o lampião na mão de lá."""
        return xisto(near, away, near_leg, far_leg, lamp=(away[1][0] - 4, away[1][1] + 1), **more)

    stand = held(((18, 35.5), (18.8, 42)), ((29, 35), (32, 39.5)), ((20, FLOOR), (20, 50)), ((25, FLOOR), (25.4, 50)))
    steps = walk(held, 5.5, arms, 42, 0.3, 4.2)
    throw = held(((27, 29.5), (36, 28.5)), ((17, 35), (14, 40)), ((16, FLOOR), (18, 51)), ((28, FLOOR), (28.5, 50)), bob=1, lean=1)
    win = held(((16.5, 33), (21, 37)), ((32, 27), (36, 18)), ((20, FLOOR), (20, 50)), ((25, FLOOR), (25.4, 50)), head=XISTO_HAPPY)
    return [stand, *steps, throw, win]


def main():
    sheets = {"Mica": mica_frames(), "Xisto": xisto_frames()}
    for name, frames in sheets.items():
        Image.fromarray(np.concatenate(frames, 0)).save(OUT + name + ".png")
        print(name, W, "x", H, "quadros", len(frames))
    if "--ver" in sys.argv:
        z = 5
        view = Image.new("RGBA", (W * z * 9, H * z * 2), (60, 66, 84, 255))
        for r, frames in enumerate(sheets.values()):
            for i, fr in enumerate(frames):
                view.alpha_composite(Image.fromarray(fr).resize((W * z, H * z), 0), (i * W * z, r * H * z))
        view.save("/tmp/treinadores.png")


main()
