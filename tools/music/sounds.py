"""
The short sounds of a battle and of Brock's Gym, made from waves and noise: nothing is recorded.

    python3 sounds.py                       straight into Pokerraria/Sounds
    python3 sounds.py <folder> <names...>   only these
"""
import os, sys
import numpy as np
from scipy import signal
import band
from band import RATE

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Pokerraria', 'Sounds')


def time(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def glide(freqs, t):
    """The angle of a tone whose pitch goes through (second, hertz) points, in octaves."""
    s, f = zip(*freqs)
    return 2 * np.pi * np.cumsum(np.exp2(np.interp(t, s, np.log2(f)))) / RATE


def pulse(angle, width=0.25, harmonics=9):
    """A square-ish wave without the harsh top."""
    return sum(np.sin(np.pi * k * width) / k * np.cos(k * angle) for k in range(1, harmonics + 1)) * 1.2


def pluck(t, at, fast=0.004, fade=0.18):
    u = t - at
    return np.where(u < 0, 0, np.minimum(1, u / fast) * np.exp(-np.maximum(u, 0) / fade))


def noise(t, seed):
    return np.random.default_rng(seed).normal(0, 1, len(t))


def sweep(x, points, width=0.7):
    """Noise that only lets a moving band through."""
    out, size = np.zeros_like(x), 1024
    s, f = zip(*points)
    window = np.hanning(size * 2)
    for i in range(0, len(x) - size * 2, size):
        c = np.exp2(np.interp((i + size) / RATE, s, np.log2(f)))
        lo, hi = max(30, c * 2 ** -width), min(RATE * 0.47, c * 2 ** width)
        spec = np.fft.rfft(x[i:i + size * 2] * window)
        hz = np.fft.rfftfreq(size * 2, 1 / RATE)
        out[i:i + size * 2] += np.fft.irfft(spec * np.exp(-((np.log2(np.maximum(hz, 1)) - np.log2(np.sqrt(lo * hi))) / width) ** 2))
    return out


def both(x, spread=0.011):
    """The same on both sides, a hair later on the right."""
    late = int(spread * RATE)
    return np.stack([x, np.concatenate([np.zeros(late), x[:len(x) - late]]) * 0.92]).astype(np.float32)


def stat_up():
    t = time(0.95)
    x = np.zeros_like(t)
    for i, f in enumerate((659.3, 830.6, 987.8, 1318.5, 1661.2)):
        at = i * 0.052
        a = 2 * np.pi * f * np.maximum(0, t - at)
        x += (pulse(a, 0.25, 7) * 0.5 + np.sin(a * 2) * 0.22) * pluck(t, at, 0.003, 0.07 if i < 4 else 0.24) * (0.7 + 0.08 * i)
    x += sweep(noise(t, 3), [(0, 900), (0.26, 7000), (0.95, 9000)]) * np.interp(t, [0, 0.22, 0.34, 0.95], [0, 0.5, 0.12, 0]) * 0.5
    return x, 0.18


def stat_down():
    t = time(0.95)
    x = np.zeros_like(t)
    for i, f in enumerate((587.3, 466.2, 349.2, 233.1)):
        at = i * 0.085
        a = glide([(0, f * 1.12), (at, f * 1.12), (at + 0.1, f), (0.95, f * 0.94)], t)
        x += pulse(a, 0.5, 6) * pluck(t, at, 0.004, 0.09 if i < 3 else 0.26) * 0.7
    x += np.sin(glide([(0, 150), (0.95, 48)], t)) * np.interp(t, [0, 0.05, 0.95], [0, 0.55, 0])
    return band.cut(x.astype(np.float32), None, 3600).astype(float), 0.12


def wall():
    t = time(1.25)
    x = np.zeros_like(t)
    # Block after block, and then all of it rings
    for i in range(6):
        at, f = i * 0.045, 1480 * 2 ** (i * 2 / 12)
        for k, part in enumerate((1, 2.76, 5.4)):
            x += np.sin(2 * np.pi * f * part * np.maximum(0, t - at)) * pluck(t, at, 0.001, 0.09 / (k + 1)) * 0.36 / (k + 1)
    for f, v in ((739.99, 0.5), (1108.7, 0.4), (1480, 0.34), (2217.5, 0.16)):
        x += np.sin(2 * np.pi * f * t + 2.4 * np.sin(2 * np.pi * 5.5 * t) * 0.05) * np.interp(t, [0, 0.24, 0.34, 1.25], [0, 0, v, 0]) * 0.55
    return x, 0.3


def ground():
    t = time(1.7)
    x = sweep(noise(t, 8), [(0, 180), (0.5, 2600), (1.7, 700)], 0.9) * np.interp(t, [0, 0.4, 0.62, 1.7], [0, 0.95, 0.4, 0]) * 1.1
    x += np.sin(glide([(0, 41), (0.45, 82), (1.7, 61)], t)) * np.interp(t, [0, 0.42, 1.7], [0, 0.9, 0])
    for i, f in enumerate((329.6, 493.9, 740, 987.8, 1480)):
        x += np.sin(2 * np.pi * f * t + 0.3 * np.sin(2 * np.pi * (3 + i) * t)) * np.interp(t, [0, 0.36 + 0.05 * i, 0.5 + 0.05 * i, 1.7], [0, 0, 0.17, 0])
    return x, 0.34


def weather():
    t = time(2.3)
    x = sweep(noise(t, 21), [(0, 260), (0.7, 900), (1.2, 520), (2.3, 300)], 0.8) * np.interp(t, [0, 0.65, 1.2, 2.3], [0, 1, 0.7, 0]) * 1.4
    x += sweep(noise(t, 22), [(0, 2400), (0.8, 5200), (2.3, 3000)], 0.6) * np.interp(t, [0, 0.8, 2.3], [0, 0.42, 0])
    x += np.sin(glide([(0, 38), (0.7, 58), (2.3, 40)], t)) * np.interp(t, [0, 0.6, 2.3], [0, 0.5, 0])
    return x, 0.26


def focus():
    """Light gathering, a breath held, the eyes shining and the sight closing (PowerPaint.Focus: 50 and 68 ticks)."""
    t, gleam, lock = time(2.0), 50 / 60, 68 / 60
    rise = np.interp(t, [0, 0.1, gleam - 0.1, gleam - 0.03, 2], [0, 0.12, 1, 0, 0])
    x = sweep(noise(t, 31), [(0, 300), (gleam, 5200), (2, 5200)], 0.6) * rise ** 1.5 * 1.1
    for i, f in enumerate((110, 164.8, 220, 329.6)):
        x += np.sin(glide([(0, f), (gleam, f * 2), (2, f * 2)], t)) * rise * 0.2 / (1 + i * 0.3) * (1 + 0.5 * np.sin(2 * np.pi * (5 + i + 9 * t) * t))
    # Its heart
    for at in (0.1, 0.24, 0.5, 0.62):
        x += np.sin(glide([(0, 92), (at, 92), (at + 0.1, 46), (2, 46)], t)) * pluck(t, at, 0.004, 0.06) * 0.9
    # The eyes: thin metal, and what comes out with it
    for f, v in ((2637, 0.5), (3951, 0.4), (5274, 0.26), (7040, 0.18)):
        x += np.sin(2 * np.pi * f * np.maximum(0, t - gleam)) * pluck(t, gleam, 0.001, 0.3) * v * 0.7
    x += np.sin(glide([(0, 150), (gleam, 150), (gleam + 0.18, 44), (2, 40)], t)) * pluck(t, gleam, 0.004, 0.24) * 1.1
    x += sweep(noise(t, 32), [(0, 3000), (gleam, 3000), (2, 500)], 0.8) * pluck(t, gleam, 0.02, 0.3) * 0.5
    # The sight: two clicks as it turns, and it's on
    for at, f in ((lock - 0.17, 1500), (lock - 0.08, 1900)):
        x += pulse(2 * np.pi * f * np.maximum(0, t - at), 0.5, 5) * pluck(t, at, 0.001, 0.012) * 0.6
    for k, f in enumerate((1760, 2349)):
        x += pulse(2 * np.pi * f * np.maximum(0, t - lock), 0.25, 5) * pluck(t, lock + k * 0.05, 0.002, 0.07) * 0.42
    return x, 0.24


def growl():
    """Something big wakes up behind the rock: a throat of stone, and what falls because of it."""
    t = time(2.3)
    throat = glide([(0, 38), (0.35, 66), (1.0, 52), (2.3, 30)], t)
    # Its voice breaks into beats, faster at the start
    beats = 0.5 + 0.5 * np.sin(glide([(0, 14), (0.5, 27), (2.3, 9)], t))
    body = np.interp(t, [0, 0.16, 0.5, 1.3, 2.3], [0, 0.8, 1, 0.55, 0])
    x = sum(np.sin(k * throat + k * 0.7) / k ** 0.8 for k in range(1, 9)) * beats ** 1.5 * body * 0.55
    x += sweep(noise(t, 41), [(0, 190), (0.4, 420), (2.3, 130)], 0.9) * body * beats * 1.5
    x += sweep(noise(t, 42), [(0, 60), (2.3, 46)], 0.7) * body * 1.6
    # Little stones
    rng = np.random.default_rng(43)
    for at in rng.uniform(0.3, 2.0, 16):
        x += np.sin(2 * np.pi * rng.uniform(900, 2600) * np.maximum(0, t - at)) * pluck(t, at, 0.001, 0.02) * rng.uniform(0.05, 0.16)
    return np.tanh(x * 1.1), 0.5


def breath():
    """Hot air through a hole in the mountain (BrockDepthsTraps: 74 ticks)."""
    t = time(1.7)
    air = np.interp(t, [0, 0.06, 0.25, 1.1, 1.7], [0, 0.7, 1, 0.75, 0])
    x = sweep(noise(t, 51), [(0, 420), (0.22, 1500), (1.1, 1100), (1.7, 380)], 1.0) * air * 1.3
    x += sweep(noise(t, 52), [(0, 3200), (0.2, 6200), (1.7, 2400)], 0.7) * air * 0.45
    # The hole sings a little
    for k, f in enumerate((87.3, 130.8, 175)):
        x += np.sin(glide([(0, f * 0.7), (0.25, f), (1.7, f * 0.8)], t)) * air * (0.32 - 0.08 * k) * (1 + 0.25 * np.sin(2 * np.pi * (6 + k) * t))
    x += np.sin(glide([(0, 120), (0.12, 42), (1.7, 38)], t)) * pluck(t, 0, 0.004, 0.2) * 0.9
    return x, 0.34


def steps():
    """Something as long as a train drags itself over stone, far away."""
    t = time(3.0)
    x = sweep(noise(t, 61), [(0, 150), (1.5, 260), (3, 140)], 0.8) * np.interp(t, [0, 0.8, 2.0, 3], [0, 0.75, 0.75, 0]) * (0.7 + 0.3 * np.sin(2 * np.pi * 3.1 * t)) * 1.2
    for i, at in enumerate((0.12, 0.62, 1.08, 1.5, 1.96, 2.42)):
        loud = (0.55, 0.75, 1, 1, 0.8, 0.5)[i]
        x += np.sin(glide([(0, 90), (at, 90), (at + 0.14, 34), (3, 34)], t)) * pluck(t, at, 0.006, 0.17) * loud * 1.3
        x += sweep(noise(t, 62 + i), [(0, 700), (3, 500)], 0.9) * pluck(t, at, 0.004, 0.07) * loud * 0.7
    return x, 0.6


def sees():
    """Someone saw you: two notes that jump, with a snap at each one."""
    t = time(0.75)
    x = np.zeros_like(t)
    for at, notes, fade, loud in ((0.0, (587.3, 880.0), 0.05, 0.8), (0.085, (880.0, 1174.7, 1760.0), 0.2, 1.0)):
        for i, f in enumerate(notes):
            a = 2 * np.pi * f * np.maximum(0, t - at) + 0.5 * np.sin(2 * np.pi * 6.5 * t) * (at > 0)
            x += (pulse(a, 0.3, 9) * 0.6 + np.sin(a) * 0.3) * pluck(t, at, 0.003, fade) * loud / (1 + i * 0.35)
        x += sweep(noise(t, 71 + int(at * 100)), [(0, 5200), (0.75, 3000)], 1.1) * pluck(t, at, 0.001, 0.02) * 1.1
    return x, 0.2


def door():
    """The curtain of light at the doors of the Pokémon Center: two glass bells, and air that goes by."""
    t = time(1.25)
    x = np.zeros_like(t)
    for at, f, loud in ((0.0, 987.8, 1.0), (0.17, 1480.0, 0.8)):
        for k, part, fade in ((1, 1.0, 0.42), (2.01, 0.34, 0.26), (2.76, 0.30, 0.18), (5.4, 0.12, 0.08)):
            x += np.sin(2 * np.pi * f * k * np.maximum(0, t - at)) * pluck(t, at, 0.004, fade) * part * loud
    x += sweep(noise(t, 91), [(0, 900), (0.35, 4200), (1.25, 1600)], 1.6) * pluck(t, 0.0, 0.16, 0.26) * 0.9
    return x, 0.5


def metal(t, at, base, loud, fade=0.16, seed=1):
    """A blow on a pipe: tones that don't agree with each other, and the knock itself."""
    x = np.zeros_like(t)
    for k, part, hold in ((1, 1.0, 1.0), (1.51, 0.7, 0.8), (2.34, 0.55, 0.6), (3.17, 0.42, 0.42), (4.6, 0.26, 0.26)):
        x += np.sin(2 * np.pi * base * k * np.maximum(0, t - at)) * pluck(t, at, 0.001, fade * hold) * part
    return (x + sweep(noise(t, seed), [(0, 2600), (t[-1], 1500)], 1.3) * pluck(t, at, 0.001, 0.018) * 2.2) * loud


def gate_clank():
    """The turnstile, pushed by someone it doesn't let through: it gives a little and stops against its catch."""
    t = time(0.7)
    x = metal(t, 0.0, 196, 0.55, 0.07, 101) + metal(t, 0.055, 147, 1.0, 0.2, 102)
    x += np.sin(glide([(0, 150), (0.06, 150), (0.2, 58), (0.7, 52)], t)) * pluck(t, 0.055, 0.002, 0.09) * 1.5
    return x, 0.45


def gate_turn():
    """Its arms going round: a ratchet that slows down."""
    t = time(0.95)
    x = np.zeros_like(t)
    for i, at in enumerate((0.0, 0.07, 0.145, 0.23, 0.33, 0.45, 0.60)):
        x += metal(t, at, 330 + 24 * (i % 2), 0.8 - 0.07 * i, 0.035, 110 + i)
    x += np.sin(glide([(0, 90), (0.6, 90), (0.75, 46), (0.95, 44)], t)) * pluck(t, 0.6, 0.003, 0.08) * 1.1
    return x, 0.35


def gate_open():
    """It takes the ticket: a relay, and two notes that go up."""
    t = time(1.1)
    x = metal(t, 0.0, 420, 0.5, 0.03, 120)
    for at, f, fade in ((0.09, 783.99, 0.1), (0.21, 1174.66, 0.32)):
        a = 2 * np.pi * f * np.maximum(0, t - at)
        x += (pulse(a, 0.5, 7) * 0.5 + np.sin(a) * 0.5 + np.sin(2 * a) * 0.15) * pluck(t, at, 0.004, fade) * 0.9
    x += metal(t, 0.34, 262, 0.6, 0.07, 121)
    return x, 0.4


def jaw_shut():
    """The mouth of a giant closes at once: bone against bone, and the hall that answers."""
    t = time(1.5)
    x = np.sin(glide([(0, 170), (0.05, 74), (0.4, 40), (1.5, 34)], t)) * pluck(t, 0, 0.002, 0.24) * 1.8
    for at, f, loud in ((0.0, 610, 1.0), (0.018, 830, 0.8), (0.045, 520, 0.7), (0.10, 940, 0.35)):
        for k, part in ((1, 1.0), (1.72, 0.6), (2.9, 0.35)):
            x += np.sin(2 * np.pi * f * k * np.maximum(0, t - at)) * pluck(t, at, 0.001, 0.028) * part * loud
        x += sweep(noise(t, int(130 + at * 1000)), [(0, 1900), (1.5, 900)], 1.2) * pluck(t, at, 0.001, 0.03) * 1.8 * loud
    # What falls from the ceiling
    rng = np.random.default_rng(139)
    for at in rng.uniform(0.18, 1.1, 14):
        x += np.sin(2 * np.pi * rng.uniform(1100, 3000) * np.maximum(0, t - at)) * pluck(t, at, 0.001, 0.016) * rng.uniform(0.05, 0.16)
    return np.tanh(x * 0.9), 0.75


def jaw_open():
    """It opens, slowly, with a yawn from very far down."""
    t = time(2.1)
    # Dry joints
    x, at, rng = np.zeros_like(t), 0.02, np.random.default_rng(141)
    while at < 1.15:
        f = rng.uniform(210, 420)
        x += (np.sin(2 * np.pi * f * np.maximum(0, t - at)) + 0.5 * np.sin(2 * np.pi * f * 2.7 * np.maximum(0, t - at))) * pluck(t, at, 0.001, 0.014) * rng.uniform(0.4, 1.0)
        at += rng.uniform(0.02, 0.075) * (0.7 + at)
    x += sweep(noise(t, 142), [(0, 700), (1.1, 1300), (2.1, 500)], 0.6) * np.interp(t, [0, 0.1, 0.9, 1.3, 2.1], [0, 0.35, 0.5, 0.1, 0])
    throat = glide([(0, 44), (0.7, 73), (1.4, 62), (2.1, 36)], t)
    air = np.interp(t, [0, 0.25, 0.8, 1.4, 2.1], [0, 0.4, 1, 0.7, 0])
    x += sum(np.sin(k * throat + k * 0.5) / k ** 0.9 for k in range(1, 7)) * air * (0.72 + 0.28 * np.sin(2 * np.pi * 11 * t)) * 0.5
    x += np.sin(glide([(0, 60), (1.18, 60), (1.36, 38), (2.1, 34)], t)) * pluck(t, 1.18, 0.004, 0.16) * 1.1
    return np.tanh(x * 0.9), 0.7


def learn_count():
    """1, 2, and...: a small wooden step. The game plays it higher each time."""
    t = time(0.3)
    x = np.sin(glide([(0, 760), (0.02, 587.3), (0.3, 587.3)], t)) * pluck(t, 0, 0.002, 0.055)
    x += np.sin(2 * np.pi * 587.3 * 2.76 * t) * pluck(t, 0, 0.001, 0.018) * 0.4 + np.sin(2 * np.pi * 1174.7 * t) * pluck(t, 0, 0.002, 0.09) * 0.22
    x += sweep(noise(t, 151), [(0, 2600), (0.3, 1500)], 0.9) * pluck(t, 0, 0.001, 0.008) * 1.2
    return x, 0.16


def learn_poof():
    """A move is gone: a cork, a breath of smoke and what's left of it, falling as small stars."""
    t = time(0.95)
    x = np.sin(glide([(0, 210), (0.045, 620), (0.13, 180), (0.95, 120)], t)) * pluck(t, 0, 0.003, 0.05) * 1.1
    x += sweep(noise(t, 161), [(0, 1500), (0.08, 3400), (0.45, 900), (0.95, 500)], 1.0) * np.interp(t, [0, 0.03, 0.1, 0.4, 0.8], [0, 1, 0.7, 0.16, 0]) * 1.1
    for i, f in enumerate((2349, 1975, 2637, 1760, 1568)):
        x += np.sin(2 * np.pi * f * np.maximum(0, t - 0.1 - i * 0.075)) * pluck(t, 0.1 + i * 0.075, 0.002, 0.06) * (0.2 - i * 0.025)
    return x, 0.24


SOUNDS = dict(gate_clank=gate_clank, gate_turn=gate_turn, gate_open=gate_open, jaw_shut=jaw_shut, jaw_open=jaw_open, battle_stat_up=stat_up, battle_stat_down=stat_down, battle_wall=wall, battle_ground=ground, battle_weather=weather, battle_focus=focus,
              cave_growl=growl, cave_breath=breath, cave_steps=steps, trainer_sees=sees, center_door=door, learn_count=learn_count, learn_poof=learn_poof)

if __name__ == '__main__':
    to = sys.argv[1] if len(sys.argv) > 1 else OUT
    only = sys.argv[2:]
    hall = band.room(0.9, 7000, before=0.012)
    for name, make in SOUNDS.items():
        if only and name not in only:
            continue
        x, wet = make()
        x = np.concatenate([x, np.zeros(int(0.35 * RATE))])
        x = both(x)
        x = x + band.echo(x, hall) * wet
        x = band.cut(x, 40)
        x *= 0.8 / np.abs(x).max()
        x *= np.minimum(1, np.arange(x.shape[1])[::-1] / (0.05 * RATE)).astype(np.float32)
        band.write(os.path.join(to, name + '.ogg'), x, title=name, quality=4)
        print(f'{name}: {x.shape[1] / RATE:.2f} s, {band.loudness(x):.1f} LUFS, {os.path.getsize(os.path.join(to, name + ".ogg")) / 1000:.0f} kB')
