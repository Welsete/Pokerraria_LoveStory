"""
The battle music of Pokerraria: LoveStory, written as code.

    python3 compose.py            everything, straight into Pokerraria/Sounds/Music
    python3 compose.py LeaderAwake --to /tmp/somewhere

All of it is original. Brock's three pieces are the same theme, which climbs one step higher each time it tries (E to B,
to C, to D, to the E above), like someone going up a mountain:

    LeaderRise   Geodude: drums of skin and horns
    LeaderAwake  Onix comes out: the whole band. From its first note to the theme there are 380 ticks, those that the
                 scene takes from the gate blowing up to the roar
    LeaderLast   from the rain of rocks on: faster and a tone higher, with the hope of the LoveStory in the middle

GymBrock is that theme from far away, for the empty arena; GymCaves is what's left of it on the way there; VictoryLeader is
the same one in major, for the badge.
"""
import argparse, os, sys
import numpy as np
import band
from band import RATE, PIECE, chords, line, moved, key

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Pokerraria', 'Sounds', 'Music')
# Pieces kept after the end of the loop, to have where to look for its seam
TAIL = 44

KICK, RIM, SNARE, CLAP, HAT, OPEN, CRASH, CRASH2, RIDE, BELL, CHINA, SPLASH, TAMB = 36, 37, 38, 39, 42, 46, 49, 57, 51, 53, 52, 55, 54
FLOOR, FLOOR2, LOW, MID, HIGH, TOP = 41, 43, 45, 47, 48, 50


class Song:
    """
    A piece with a beginning that's heard once and a part that goes around.

    seam: how many pieces later it goes back. The game's reader (NVorbis) lands 448 samples late in some places of a file,
    and in a few it never comes back, which would freeze the game. tools/music/seam says where it lands right: it has to be
    run again whenever a piece changes.
    """

    def __init__(self, name, bpm, intro, loop, title, target=-13.5, hall=1.7, loops=True, seam=0):
        self.name, self.title, self.target, self.loops = name, title, target, loops
        self.intro, self.loop = intro, loop
        # The loop is a whole number of the pieces the game reads, so it goes back right on time
        whole = max(1, round(loop * 60 * RATE / bpm / PIECE)) * PIECE
        self.beat = whole / loop
        self.start = int(np.ceil((intro * self.beat + 4.5 * RATE) / PIECE)) * PIECE
        self.seam = seam * PIECE
        self.end = self.start + whole
        self.samples = self.end + PIECE * (20 + TAIL) if loops else int((intro + loop) * self.beat + 3.2 * RATE)
        self.room = band.room(hall)
        self.stems = []
        self.waves = []

    def part(self, name, program, loop=(), intro=(), level=-22.0, pan=0.0, send=0.2, fx=None, swell=None, **kw):
        """level: how loud it is while it plays (in LUFS), which is what the balance between the parts is made with."""
        notes = list(intro) + moved(loop, self.intro)
        if self.loops:
            notes += [n for n in moved(loop, self.intro + self.loop) if n[0] * self.beat < self.samples]
        # The hands of the second time around are those of the first, so both sides of the seam are the same sound
        band.LOOP_BEATS[0] = self.loop if self.loops else 0
        x = band.play(notes, program, self.samples, self.beat, seed=len(self.stems) * 13 + 5, swell=swell, **kw)
        if fx:
            x = fx(x)
        if pan:
            x = band.pan(x, pan)
        x = x * 10 ** ((level - band.loudness(x)) / 20)
        self.stems.append((name, x, send))
        return x

    def swell(self, *points):
        """Softer and louder: (beat, decibels), the beats counted from the very start. The loop has to end as it starts."""
        self.waves = list(points)

    def _wave(self):
        if not self.waves:
            return 1.0
        beats = np.arange(self.samples) / self.beat
        # What comes after the end of the loop is its start again
        over = beats >= self.intro + self.loop
        beats = np.where(over & self.loops, beats - self.loop, beats)
        return (10 ** (np.interp(beats, *zip(*self.waves)) / 20)).astype(np.float32)

    def finish(self, folder, report=True, stems=False):
        dry = np.sum([x for _, x, _ in self.stems], axis=0)
        wet = band.echo(np.sum([x * s for _, x, s in self.stems], axis=0), self.room)
        mix = band.master(dry + band.shelf(wet, 300, -4), self.target, wave=self._wave())
        if self.loops:
            # The last moment slides into the one before the loop starts, so going back can't be heard
            mix = mix[:, :self.end + PIECE * TAIL]
            self.start, self.end = self.start + self.seam, self.end + self.seam
            n = int(0.03 * RATE)
            fade = np.linspace(0, 1, n, dtype=np.float32)
            mix[:, self.end - n:self.end] = mix[:, self.end - n:self.end] * (1 - fade) + mix[:, self.start - n:self.start] * fade
        path = os.path.join(folder, self.name + '.ogg')
        band.write(path, mix, self.start if self.loops else None, self.end if self.loops else None, self.title)
        if report:
            print(f'{self.name}: {mix.shape[1] / RATE:.1f} s, theme at {self.intro * self.beat / RATE * 60:.0f} ticks, loop {self.start}..{self.end}, {band.loudness(mix):.1f} LUFS, {os.path.getsize(path) / 1e6:.1f} MB')
            for name, x, _ in self.stems:
                print(f'    {name:<12}{band.loudness(x):6.1f}')
        if stems:
            np.save(os.path.join(folder, self.name + '.npy'), mix)
        return mix


# ---------------------------------------------------------------- ways of playing
def hits(pattern, note, bars=1, vel=100, at=0.0, size=0.2):
    """A bar of drums in sixteenths (x hard, o softer, . nothing), again and again."""
    out = []
    steps = len(pattern) / 4
    for bar in range(bars):
        for i, c in enumerate(pattern):
            if c != '.':
                out.append((at + bar * steps + i / 4, size, note, {'X': min(127, vel + 14), 'x': vel, 'o': int(vel * 0.72), '-': int(vel * 0.48)}[c]))
    return out


def kit(at, bars, vel=0, **parts):
    names = dict(kick=KICK, snare=SNARE, hat=HAT, open=OPEN, ride=RIDE, bell=BELL, crash=CRASH, crash2=CRASH2, china=CHINA, tamb=TAMB, clap=CLAP, rim=RIM, floor=FLOOR, low=LOW, mid=MID, high=HIGH, top=TOP, floor2=FLOOR2)
    base = dict(kick=112, snare=108, hat=74, open=80, ride=80, bell=84, crash=108, crash2=104, china=96, tamb=70, clap=90, rim=84)
    out = []
    for name, pattern in parts.items():
        out += hits(pattern, names[name], bars * 16 // len(pattern) or 1, base.get(name, 104) + vel, at)
    return out


def roll(at, beats, note=SNARE, soft=40, hard=118, per=4):
    n = int(beats * per)
    return [(at + i / per, 0.15, note, int(soft + (hard - soft) * (i / max(1, n - 1)) ** 1.4)) for i in range(n)]


def fill(at, kind=0):
    """Round the toms, one beat or two before a new part."""
    ways = [[(0, TOP), (.25, TOP), (.5, HIGH), (.75, HIGH), (1, MID), (1.25, LOW), (1.5, FLOOR2), (1.75, FLOOR)],
            [(0, SNARE), (.25, SNARE), (.5, HIGH), (.75, SNARE), (1, MID), (1.25, SNARE), (1.5, FLOOR), (1.75, FLOOR)],
            [(0, SNARE), (.5, SNARE), (.75, SNARE), (1, SNARE), (1.25, SNARE), (1.5, SNARE), (1.75, SNARE)],
            [(0, FLOOR), (.5, FLOOR), (.75, LOW), (1, MID), (1.5, HIGH), (1.75, TOP)]]
    return [(at + b, 0.2, n, 96 + int(b * 14)) for b, n in ways[kind]]


def each(harmony, pattern, voice, vel=96, size=None, per=4):
    """
    Plays a rhythm along the harmony. voice(chord, i) gives the keys of the i-th stroke; the pattern is in sixteenths and
    a = after a stroke makes it longer.
    """
    out, i = [], 0
    end = max(s + d for s, d, _ in harmony)
    n = len(pattern)
    step = 1 / per
    t = 0
    while t * step < end - 1e-6:
        c = pattern[t % n]
        if c not in '.=':
            long = 1
            while (t + long) % n and pattern[(t + long) % n] == '=':
                long += 1
            now = next(ch for s, d, ch in reversed(harmony) if s <= t * step + 1e-6)
            v = vel + {'X': 14, 'x': 0, 'o': -16, '-': -30}[c]
            ks = voice(now, i)
            for k in ks if isinstance(ks, (list, tuple)) else [ks]:
                out.append((t * step, (size or step * long) * 0.95, k, max(1, min(127, v))))
            i += 1
        t += 1
    return out


def power(floor=40, octave=True):
    """The chord of a loud guitar."""
    def voice(ch, i):
        r = ch.low(floor)
        # The fifth of a bass that isn't the root is out of the chord
        fifth = [r + 7] if ch.bass == ch.root else []
        return [r, *fifth, r + 12] if octave else [r, *fifth]
    return voice


def low(floor, jump=()):
    def voice(ch, i):
        r = ch.low(floor)
        return r + (jump[i % len(jump)] if jump else 0)
    return voice


def broken(floor, shape, count=4):
    """The notes of the chord one after another; the shape says which."""
    def voice(ch, i):
        return ch.near(floor, count)[shape[i % len(shape)]]
    return voice


def pad(harmony, floor, count=3, vel=80):
    out = []
    for s, d, ch in harmony:
        out += [(s, d * 0.98, k, vel) for k in ch.near(floor, count)]
    return out


def below(melody, harmony, vel=-8):
    """A second voice under a tune: the first note of the harmony at least a third under it."""
    out = []
    for s, d, k, v in melody:
        now = next((ch for a, b, ch in reversed(harmony) if a <= s + 1e-6), None)
        pcs = {(now.root + t) % 12 for t in now.tones}
        n = k - 3
        while n % 12 not in pcs:
            n -= 1
        out.append((s, d, n, max(1, v + vel)))
    return out


def guitars(song, notes_l, notes_r=None, intro=(), level=-23.0, program=30):
    """Two of them, one on each side, never quite the same."""
    def amp(x):
        x = band.cut(x, 95, 5200)
        x = band.bell(x, 420, -3.5, 1.0)
        x = band.bell(x, 2300, 2.5, 0.9)
        return band.squeeze(band.dirt(x * 1.5, 1.1), -18, 3, 0.004, 0.09)
    for side, notes in ((-0.82, notes_l), (0.82, notes_r or notes_l)):
        song.part('guitar L' if side < 0 else 'guitar R', program, notes, intro, level=level, pan=side, send=0.05, fx=amp, loose=0.006)


def drums(song, loop, intro=(), level=-17.0, program=16, font='fluid'):
    def bus(x):
        x = band.cut(x, 34)
        x = band.bell(x, 330, -3, 0.9)
        x = band.shelf(x, 6500, 2.0, high=True)
        x = band.shelf(x, 75, 2.0)
        return band.squeeze(x, -16, 3.2, 0.012, 0.08, makeup=2.5)
    return song.part('drums', program, loop, intro, level=level, send=0.10, fx=bus, drums=True, loose=0.002, font=font)


def bass(song, notes, intro=(), level=-21.0, program=34):
    def di(x):
        x = band.cut(x, 38, 4200)
        x = band.dirt(x * 2.0, 1.6)
        x = band.bell(x, 90, 2.5, 0.8)
        x = band.bell(x, 750, 2.0, 0.9)
        return band.wide(band.squeeze(x, -20, 4, 0.008, 0.1), 0.3)
    song.part('bass', program, notes, intro, level=level, send=0.02, fx=di, loose=0.003)


def bright(x):
    return band.shelf(band.cut(x, 160), 3500, 2.5, high=True)


def thick(x):
    return band.squeeze(band.bell(band.cut(x, 110), 500, -2.5, 0.8), -22, 2.2, 0.02, 0.15)


def dark(x):
    return band.cut(x, 45, 5500)


# ---------------------------------------------------------------- Brock's theme
CLIMB = ('E4:1.5! B4:.5 B4:2 | A4:1 G4:1 F#4:1 G4:1 | E4:1.5! C5:.5 C5:2 | B4:1 A4:1 G4:1 A4:1 | '
         'E4:1.5! D5:.5 D5:2 | C5:1 B4:1 A4:1 B4:1 | E5:3! D5:.5 E5:.5 | B4:2.5 r:.5 B4:.5~ B4:.5~ |')
CLIMB_CHORDS = 'Em | Em D/F# | C | G/B Am | G | Am B7 | Em | B |'
SUMMIT = ('E4:1.5! B4:.5 B4:2 | A4:1 G4:1 F#4:1 G4:1 | E4:1.5! C5:.5 C5:2 | B4:1 A4:1 G4:1 A4:1 | '
          'E4:1.5! D5:.5 D5:2 | C5:1 D5:1 E5:1 F#5:1 | G5:2! F#5:1 E5:1 | E5:3! r:1 |')
SUMMIT_CHORDS = 'Em | Em D/F# | C | G/B Am | G | Am B7 | C D | Em |'
VALLEY = ('G4:1 E5:1.5 D5:.5 C5:1 | D5:1.5 A4:.5 A4:2 | B4:1 D5:1.5 C5:.5 B4:1 | G4:3 r:1 | '
          'C5:1 E5:1.5 F#5:.5 G5:1 | F#5:1.5 D5:.5 D5:2 | B4:1 D#5:1 F#5:1 A5:1 | B5:4! |')
VALLEY_CHORDS = 'C | D | G | Em | C | D | B | B7 |'
# The rocks: heavy and on the edge
QUARRY_CHORDS = 'Em | F | Em | F | Em | G | F | B |'


def leader_rise():
    s = Song('LeaderRise', 144, 8, 160, "Brock: a step up the mountain", seam=26)
    a, a2, q, v = chords(CLIMB_CHORDS), chords(SUMMIT_CHORDS), chords(QUARRY_CHORDS), chords(VALLEY_CHORDS)
    whole = a + moved_h(a2, 32) + moved_h(q, 64) + moved_h(v, 96) + moved_h(a2, 128)
    climb, summit, valley = line(CLIMB), line(SUMMIT), line(VALLEY)

    # Skin and wood
    taiko = 'X..x..x.X..x.xx.'
    big = hits(taiko, key('E2'), 40, 100) + hits('..x...x...x...x.', key('B2'), 40, 70)
    s.part('taiko', 116, big, hits('X...X...X.X.XXXX', key('E2'), 1, 100, 4) + [(0, 1, key('E2'), 127), (0, 1, key('B1'), 120)], level=-19, send=0.3, fx=lambda x: band.shelf(band.cut(x, 38), 110, 4))
    d = []
    d += kit(0, 7, kick='X.....x.x.......', rim='....x..-....x...', hat='x-o-x-o-x-o-x-o-') + kit(28, 1, kick='X.....x.x...x...', rim='....x..-........', hat='x-o-x-o-') + fill(30, 3)
    d += kit(32, 7, kick='X.....x.x..x....', snare='....x..-....x...', hat='x-o-x-o-x-o-x-o-') + kit(60, 1, kick='X.....x.x.......', snare='....x...x.......', hat='x-o-x-o-') + fill(62, 0) + kit(32, 1, crash='x...............')
    d += kit(64, 8, kick='X..x..x.X..x..x.', snare='............x...', floor='..x..x....x..x..', china='x...............') + fill(94, 1)
    d += kit(96, 7, kick='X.......x.x.....', snare='....x.......x...', ride='x...x.o.x...x.o.') + kit(96, 1, crash='x...............') + roll(124, 4, SNARE, 44, 116)
    d += kit(128, 7, kick='X.....x.x..x..x.', snare='....X..-....X..-', hat='x-o-x-o-x-o-x-o-', crash='x...............................') + kit(156, 1, kick='X.....x.x.x.x...', snare='....X...X.X.XXXX', hat='x-o-x-o-')
    drums(s, d, kit(0, 1, crash='X...............', kick='X...............') + roll(4, 4, SNARE, 30, 112), level=-18.5, program=0)

    walk = each(whole, 'x.x.x.x.x.x.x.x.', broken(key('E2'), (0, 0, 2, 0, 1, 0, 2, 3)), 92, 0.38)
    s.part('low strings', 48, walk, [(0, 3.8, key('E2'), 110), (4, 3.9, key('E2'), 90)], level=-23.5, pan=0.15, send=0.18, fx=lambda x: thick(band.shelf(x, 200, 2)), font='muse')
    s.part('cellos', 45, walk, [], level=-24.5, pan=0.25, send=0.2, font='muse')
    bass(s, each(whole, 'X=....x=x=..x=..', low(key('E1')), 98), [(0, 3.5, key('E1'), 118), (4, 3.8, key('E1'), 100)], level=-22.5, program=33)

    horn = climb + moved(summit, 32) + moved(summit, 128)
    s.part('horns', 60, moved(horn, 0, 0, 6) + moved(pad(v, key('G3'), 3, 74), 96), [(0, 3.6, key('E3'), 116), (0, 3.6, key('B3'), 112), (4, 3.8, key('F#3'), 92), (4, 3.8, key('B3'), 100)], level=-16.5, pan=-0.2, send=0.34, fx=thick, font='muse')
    s.part('trombones', 57, moved(climb, 0, -12, -8) + moved(summit, 32, -12, -2) + moved(each(q, 'X=..x=..X=x=..x.', power(key('E2')), 98), 64) + moved(summit, 128, -12), [(0, 3.6, key('E2'), 118)], level=-22, pan=0.3, send=0.24, fx=thick)
    s.part('trumpets', 56, moved(below(summit, a2), 32, 12, -14) + moved(summit, 128, 0, 2) + moved(line('r:14 E5:.5~ F5:.5~ E5:1 | r:14 E5:.5~ F5:.5~ B4:1'), 64), level=-20.5, pan=0.12, send=0.28, fx=bright)
    s.part('violins', 48, moved(pad(a2, key('G4'), 3, 66), 32) + moved(valley, 96, 0, 4) + moved(valley, 96, 12, -10) + moved(pad(a2, key('B4'), 3, 78), 128), level=-20.5, pan=-0.35, send=0.32, fx=bright, font='muse', loose=0.008)
    s.part('choir', 52, moved(pad(q, key('E3'), 3, 88), 64) + moved(pad(v, key('C4'), 3, 60), 96) + moved(pad(a2, key('E3'), 4, 74), 128), level=-24, send=0.45, fx=lambda x: band.cut(x, 150, 6000))
    # Bones: this mountain is full of them
    bones = line('r:2 E5:.25 G5:.25 B5:.5~ r:1 | r:2 D5:.25 F#5:.25 A5:.5~ r:1 | r:2 E5:.25 G5:.25 C6:.5~ r:1 | r:1 B5:.25 A5:.25 G5:.25 D5:.25 E5:.5~ r:1.5 |', vel=92)
    s.part('bones', 13, bones + moved(bones, 16) + moved(each(q, 'x.xx.x.xx.xx.x..', broken(key('E5'), (0, 1, 2, 1, 3, 2, 1, 0)), 80), 64) + moved(bones, 128) + moved(bones, 144), level=-25, pan=0.4, send=0.3)
    s.part('timpani', 47, hits('X.......x...x...', key('E2'), 8, 96) + moved(hits('X.......x...x...', key('E2'), 8, 100), 32) + moved(hits('X...............', key('B1'), 1, 110), 124) + moved(hits('X.......x...x...', key('E2'), 8, 104), 128), roll(4, 4, key('E2'), 40, 120, 6) + [(0, 1, key('E2'), 124)], level=-23.5, send=0.3)
    s.swell((0, 0), (3, -1), (4, -6), (8, 0), (8 + 96, 0), (8 + 97, -2.5), (8 + 124, -1.5), (8 + 128, 0.5), (8 + 159, 0.5), (8 + 160, 0))
    return s


def moved_h(harmony, by):
    return [(s + by, d, c) for s, d, c in harmony]


def leader_awake():
    s = Song('LeaderAwake', 152, 16, 192, 'Brock: the mountain wakes up', seam=6)
    a, a2, q, v = chords(CLIMB_CHORDS), chords(SUMMIT_CHORDS), chords(QUARRY_CHORDS), chords(VALLEY_CHORDS)
    climb, summit, valley = line(CLIMB), line(SUMMIT), line(VALLEY)
    rise = chords('Am | B7 | C | D | Em D/F# | G Am | B7 | B7 |')
    # climb, summit, the quarry, the valley, the way up, summit
    whole = a + moved_h(a2, 32) + moved_h(q, 64) + moved_h(v, 96) + moved_h(rise, 128) + moved_h(a2, 160)

    # What wakes up: from the gate blowing up to the roar
    first = [(0, 3.6, k, 124) for k in (key('E1'), key('E2'), key('B2'))]
    crawl = line('E2:2 F2:2 | F#2:1 G2:1 G#2:1 A2:1 | A#2:.5 B2:.5 C3:.5 C#3:.5 D3:.5 D#3:.5 B2:.5 D#3:.5', 4, 0, 100)
    d0 = kit(0, 1, crash='X...............', kick='X...............', china='X...............') + roll(4, 11, FLOOR, 26, 100, 2) + roll(8, 7, SNARE, 24, 118) + fill(14, 0)

    d = kit(0, 8, crash='X...............................') + kit(0, 7, kick='X..xx...x..xx...', snare='....X..-....X..o', hat='x.o.x.o.x.o.x.o.') + kit(28, 1, kick='X..xx...x..xx...', snare='....X..-', hat='x.o.x.o.') + fill(30, 0)
    d += kit(32, 7, kick='X..xx...x..xx.x.', snare='....X..-....X..o', open='..x...x...x...x.', crash='X...............................') + kit(60, 1, kick='X..xx...x.x.x.x.', snare='....X...XXXXXXXX')
    d += kit(64, 8, kick='X..X..X.X..X..X.', snare='....X.......X...', china='X.......o.......', floor='..x..x....x..x..') + fill(94, 1)
    d += kit(96, 7, kick='X.......x.......', snare='........X.......', ride='x...x...x...x...', crash='X...............................') + roll(124, 4, SNARE, 40, 118)
    d += kit(128, 6, kick='X...x...x...x...', snare='....X.......X...', hat='xoxoxoxoxoxoxoxo', crash='X...............................') + kit(152, 1, kick='X.x.X.x.X.x.X.x.', snare='X.x.X.x.X.x.X.x.') + kit(156, 1, kick='XxXxXxXxXxXxXxXx') + roll(156, 4, SNARE, 70, 124)
    d += kit(160, 7, kick='X.xxX.xxX.xxX.xx', snare='....X..-....X..o', open='..x...x...x...x.', crash='X...............X...............') + kit(188, 1, kick='X.xxX...X...X...', snare='....X.X.') + fill(190, 1)
    drums(s, d, d0, level=-16.5)

    chug = 'X=xxX=xxX=xxX=x.'
    ch = each(a, chug, power(), 104) + moved(each(a2, chug, power(), 106), 32) + moved(each(q, 'X=.X=.X=X=.X=.xx', power(), 112), 64) + moved(each(v, 'X=======x=======', power(), 92), 96) + moved(each(rise, 'X=x=X=x=X=x=X=x=', power(), 102), 128) + moved(each(a2, chug, power(), 110), 160)
    guitars(s, ch, moved(ch, 0, 0, -5), [(0, 3.6, k, 120) for k in (40, 47, 52)] + moved(each(chords('E5 F5 | F#5 G5 G#5 A5 | A#5 B5'), 'X=======', power(), 96), 4), level=-23)
    bass(s, each(a + moved_h(a2, 32), 'X=xxX=xxX=xxX=xx', low(28), 104) + moved(each(q, 'X=.X=.X=X=.X=.xx', low(28), 112), 64) + moved(each(v, 'X=====x=X===x=x=', low(28), 98), 96) + moved(each(rise, 'xxxxxxxxxxxxxxxx', low(28), 100, 0.2), 128) + moved(each(a2, 'X=xxX=xxX=xxX=xx', low(28), 108), 160), [(0, 3.6, 28, 124)] + moved(crawl, 0, -12), level=-21)

    tune = climb + moved(summit, 32) + moved(summit, 160)
    call = line('r:8 B4:.5! C5:.5 B4:1 G4:1 E4:1 | r:4 | r:8 B4:.5! C5:.5 D5:1 G5:1 F5:1 | D#5:3! r:1', 64)
    up = line('E4:1 A4:1 C5:1 E5:1 | D#5:1 B4:1 F#5:2 | E5:1 G5:1 C5:1 E5:1 | F#5:1 A5:1 D5:1 F#5:1 | G5:1.5! F#5:.5 E5:1 D5:1 | B4:1 D5:1 C5:1 E5:1 | D#5:2 F#5:2 | A5:2! B5:2!', 128, 0, 98)
    s.part('trumpets', 56, moved(tune, 0, 0, 8) + call + moved(up, 0, 0, 0), [(0, 3.6, key('E4'), 118), (0, 3.6, key('B4'), 118)] + moved(crawl, 0, 24, -4), level=-17, pan=0.1, send=0.26, fx=bright)
    s.part('horns', 60, moved(tune, 0, -12, 4) + moved(call, 0, -12) + moved(pad(v, key('G3'), 3, 84), 96) + moved(up, 0, -12, -6), [(0, 3.6, key('E3'), 118)] + moved(crawl, 0, 12), level=-19, pan=-0.25, send=0.32, fx=thick, font='muse')
    s.part('trombones', 57, moved(each(a + moved_h(a2, 32), 'X=....x=X=....x=', power(), 96), 0) + moved(each(q, 'X=.X=.X=X=.X=...', power(), 110), 64) + moved(pad(v, key('C3'), 3, 78), 96) + moved(each(rise, 'X=======x=======', power(), 98), 128) + moved(each(a2, 'X=....x=X=....x=', power(), 104), 160), first + crawl, level=-22, pan=0.3, send=0.22, fx=thick)
    fast = 'xxxxxxxxxxxxxxxx'
    s.part('violins', 48, moved(each(a2, fast, broken(key('E4'), (0, 1, 2, 3, 2, 1, 2, 1), 4), 78, 0.22), 32) + moved(valley, 96, 0, 6) + moved(valley, 96, 12, -6) + moved(each(rise, fast, broken(key('E4'), (0, 1, 2, 3, 4, 3, 2, 1), 5), 82, 0.22), 128) + moved(summit, 160, 12, 2), [(4 + i / 8, 0.12, key('E4') + [0, 1][i % 2] + i // 24, 50 + i // 2) for i in range(88)], level=-21, pan=-0.4, send=0.26, fx=bright, font='muse')
    s.part('strings', 49, moved(pad(a, key('G3'), 3, 70), 0) + moved(pad(v, key('E3'), 4, 80), 96) + moved(pad(a2, key('B3'), 4, 82), 160), level=-25, pan=0.4, send=0.34, font='muse')
    s.part('choir', 52, moved(pad(a, key('E3'), 3, 78), 0) + moved(pad(a2, key('E3'), 4, 84), 32) + moved(pad(q, key('E3'), 3, 96), 64) + moved(pad(v, key('C4'), 3, 76), 96) + moved(pad(a2, key('G3'), 4, 96), 160), [(0, 3.8, key('E3'), 118), (0, 3.8, key('F3'), 112), (0, 3.8, key('B3'), 110), (8, 7.8, key('E3'), 90), (8, 7.8, key('B3'), 90)], level=-23, send=0.5, fx=lambda x: band.cut(x, 150, 6500))
    lead = moved(line('B4:.5 C5:.5 B4:.5 G4:.5 E4:2 | F4:.5 G4:.5 A4:.5 C5:.5 F5:2 | E5:.5 D5:.5 B4:.5 D5:.5 E5:2 | F5:1 E5:.5 C5:.5 A4:2 | B4:.5 C5:.5 B4:.5 G4:.5 E5:2 | D5:.5 B4:.5 G4:.5 B4:.5 D5:2 | C5:.5 A4:.5 F4:.5 A4:.5 C5:2 | D#5:1 F#5:1 B5:2', 64, 0, 104))
    s.part('lead guitar', 29, lead + moved(below(summit, a2), 160, 12, -4), level=-20.5, pan=-0.1, send=0.3, fx=lambda x: band.squeeze(band.cut(band.dirt(x * 1.4, 1.2), 200, 6000), -20, 3))
    s.part('timpani', 47, hits('X.......x...x...', 40, 16, 104) + moved(hits('X.....X.X.....X.', 40, 8, 112), 64) + moved(roll(28, 4, 35, 50, 118, 6), 96) + moved(hits('X...x...X...x...', 40, 8, 100), 128) + moved(hits('X.......x...x...', 40, 8, 112), 160), [(0, 1, 40, 127)] + roll(4, 12, 40, 30, 124, 6), level=-24, send=0.28)
    s.part('bells', 14, [(b, 3, key('E4'), 104) for b in (0, 32, 96, 160)] + [(64 + 8 * i, 2, key('E4'), 84) for i in range(4)], [(0, 6, key('E3'), 118)], level=-25, pan=0.2, send=0.5)
    s.swell((0, 1), (3, -1), (4.2, -11), (9, -7), (15, -1), (16, 0), (16 + 96, 0), (16 + 97, -3), (16 + 122, -2), (16 + 128, -0.5), (16 + 159, 0), (16 + 160, 0.8), (16 + 191, 0.8), (16 + 192, 0))
    return s


def leader_last():
    s = Song('LeaderLast', 166, 8, 192, 'Brock: nobody goes back down', seam=37)
    t = 2  # A tone higher than the others
    a, a2, v = chords('F#m | F#m E/G# | D | A/C# Bm | A | Bm C#7 | F#m | C# |'), chords('F#m | F#m E/G# | D | A/C# Bm | A | Bm C#7 | D E | F#m |'), chords('D | E | A | F#m | D | E | C# | C#7 |')
    climb, summit, valley = line(CLIMB, 0, t), line(SUMMIT, 0, t), line(VALLEY, 0, t)
    # The hope of the LoveStory: out in the open, in major
    hope = line('E5:1.5! A5:.5 G#5:1 F#5:1 | E5:3 C#5:.5 D5:.5 | E5:1.5 F#5:.5 D5:1 B4:1 | C#5:3 r:1 | E5:1.5! A5:.5 B5:1 C#6:1 | B5:2 G#5:1 E5:1 | F#5:1 A5:1 G#5:1 F#5:1 | G#5:2 E#5:2! |'.replace('E#5', 'F5'), 0, 0, 104)
    hope_ch = chords('A E/G# | F#m | Bm7 E | A | D | E | D Bm | C#7 |')
    whole = a + moved_h(a2, 32) + moved_h(hope_ch, 64) + moved_h(hope_ch, 96) + moved_h(v, 128) + moved_h(a2, 160)

    d = kit(0, 8, kick='X...x...x...x...', snare='....X.......X...', hat='x.o.x.o.x.o.x.o.', crash='X...............................') + fill(30, 2)
    d += kit(32, 7, kick='X.xxx.xxX.xxx.xx', snare='....X..-....X..o', open='..x...x...x...x.', crash='X...............................') + kit(60, 1, kick='X.xxx.xx', snare='....X...XXXXXXXX')
    d += kit(64, 8, kick='X.....x.x.......', snare='....X.......X..-', ride='x.o.x.o.x.o.x.o.', crash='X...............................')
    d += kit(96, 7, kick='X...x.x.x...x.x.', snare='....X..-....X..o', ride='x.o.x.o.x.o.x.o.', crash='X...............................') + kit(124, 1, kick='X...X...X.X.X.X.') + roll(124, 4, SNARE, 60, 124)
    d += kit(128, 7, kick='X..x..x.X..x..x.', floor='..x..x....x..x..', snare='............X...', china='X...............') + kit(156, 1, kick='X.X.X.X.XXXXXXXX') + roll(156, 4, SNARE, 50, 126)
    d += kit(160, 7, kick='XxxxXxxxXxxxXxxx', snare='....X..-....X..o', open='..x...x...x...x.', crash='X...............X...............') + kit(188, 1, kick='X.xxX.x.', snare='....X.X.') + fill(190, 0)
    drums(s, d, kit(0, 1, crash='X...............', kick='X...............') + roll(2, 6, SNARE, 40, 124) + kit(4, 1, kick='x...x...x.x.x.x.'), level=-16)

    chug = 'X=xxX=xxX=xxX=xx'
    ch = each(a, chug, power(), 104) + moved(each(a2, chug, power(), 106), 32) + moved(each(hope_ch, 'X=====x=X=====x=', power(), 92), 64) + moved(each(hope_ch, 'X=x=x=x=X=x=x=x=', power(), 98), 96) + moved(each(v, 'X=.X=.X=X=.X=.xx', power(), 106), 128) + moved(each(a2, chug, power(), 112), 160)
    guitars(s, ch, moved(ch, 0, 0, -5), [(0, 7.6, k, 112) for k in (42, 49, 54)], level=-23)
    bass(s, each(whole[:len(a) + len(a2)], 'X=xxX=xxX=xxX=xx', low(28), 104) + moved(each(hope_ch, 'X===..x=X===x=x=', low(28), 98), 64) + moved(each(hope_ch, 'X=x=X=x=X=x=X=x=', low(28), 100), 96) + moved(each(v, 'X=.X=.X=X=.X=.xx', low(28), 108), 128) + moved(each(a2, 'X=xxX=xxX=xxX=xx', low(28), 110), 160), [(0, 7.6, 30, 118)], level=-21)
    run = [(i / 4, 0.24, key('F#4') + [0, 2, 3, 5, 7, 8, 11][i % 7] + 12 * (i // 7), 70 + i) for i in range(16)] + [(4 + i / 4, 0.24, key('C#5') + [0, 1, 4, 5, 7, 8, 10][i % 7] + 12 * (i // 7), 84 + i) for i in range(16)]
    fast = 'xxxxxxxxxxxxxxxx'
    s.part('violins', 48, each(a, fast, broken(key('F#4'), (0, 1, 2, 3, 2, 1, 2, 1), 4), 80, 0.22) + moved(each(a2, fast, broken(key('F#4'), (0, 2, 1, 3, 2, 4, 3, 2), 5), 82, 0.22), 32) + moved(hope, 64, 0, 0) + moved(hope, 96, 0, 4) + moved(hope, 96, 12, -14) + moved(valley, 128, 0, 4) + moved(valley, 128, 12, -8) + moved(summit, 160, 12, 4), run, level=-19.5, pan=-0.35, send=0.26, fx=bright, font='muse')
    s.part('trumpets', 56, moved(climb, 0, 0, 8) + moved(summit, 32, 0, 10) + moved(below(hope, hope_ch), 96, 0, -6) + moved(summit, 160, 0, 12), [(0, 3.6, key('F#4'), 112), (0, 3.6, key('C#5'), 112), (4, 3.6, key('G#4'), 112), (4, 3.6, key('C#5'), 116)], level=-17, pan=0.12, send=0.26, fx=bright)
    s.part('horns', 60, moved(climb, 0, -12, 6) + moved(summit, 32, -12, 6) + moved(pad(hope_ch, key('A3'), 3, 78), 64) + moved(hope, 96, -12, 0) + moved(pad(v, key('A3'), 3, 90), 128) + moved(summit, 160, -12, 8), [(0, 3.8, key('F#3'), 116), (4, 3.8, key('C#4'), 116)], level=-19, pan=-0.2, send=0.32, fx=thick, font='muse')
    s.part('trombones', 57, each(a, 'X=....x=X=....x=', power(), 98) + moved(each(a2, 'X=....x=X=....x=', power(), 102), 32) + moved(pad(hope_ch, key('A2'), 3, 78), 96) + moved(each(v, 'X=.X=.X=X=.X=...', power(), 104), 128) + moved(each(a2, 'X=....x=X=....x=', power(), 108), 160), [(0, 7.6, key('F#2'), 118)], level=-22.5, pan=0.3, send=0.22, fx=thick)
    s.part('strings', 49, moved(pad(hope_ch, key('A3'), 4, 80), 64) + moved(pad(hope_ch, key('A3'), 4, 88), 96) + moved(pad(a2, key('C#4'), 4, 86), 160), level=-24, pan=0.4, send=0.36, font='muse')
    s.part('choir', 52, pad(a, key('F#3'), 3, 84) + moved(pad(a2, key('F#3'), 4, 90), 32) + moved(pad(hope_ch, key('C#4'), 3, 84), 96) + moved(pad(v, key('F#3'), 4, 96), 128) + moved(pad(a2, key('A3'), 4, 102), 160), [(0, 7.8, key('F#3'), 104), (0, 7.8, key('C#4'), 104)], level=-22.5, send=0.48, fx=lambda x: band.cut(x, 150, 6500))
    s.part('harp', 46, moved(each(hope_ch, 'x.x.x.x.x.x.x.x.', broken(key('A3'), (0, 1, 2, 3, 4, 3, 2, 1), 5), 84, 0.9), 64), level=-24, pan=0.3, send=0.35, font='muse')
    s.part('timpani', 47, hits('X...x...X...x...', 42, 16, 104) + moved(hits('X.....X.X.....X.', 42, 7, 112), 128) + moved(roll(156, 4, 37, 50, 124, 6)) + moved(hits('X...x...X...x...', 42, 8, 112), 160), [(0, 1, 42, 124)] + roll(2, 6, 42, 40, 124, 6), level=-24, send=0.28)
    s.part('bells', 14, [(b, 3, key('F#4'), 104) for b in (0, 32, 160)] + [(b, 3, key('A4'), 92) for b in (64, 80, 96, 112)], [(0, 4, key('F#4'), 112)], level=-25, pan=0.2, send=0.5)
    s.swell((0, 0), (1, -3), (7, 0), (8 + 64, 0), (8 + 65, -3.5), (8 + 94, -2), (8 + 96, 0), (8 + 159, 0), (8 + 160, 0.8), (8 + 191, 0.8), (8 + 192, 0))
    return s


# ---------------------------------------------------------------- any other trainer
def trainer():
    s = Song('BattleTrainer', 158, 8, 192, 'Eyes met on the road', seam=12)
    ta = chords('Am | F | G | Am | Dm | F | G | E |')
    tb = chords('Am | F | G | C/E | Dm | E | Am | E |')
    ua = chords('F | G | C | Am | F | G | Am | Am |')
    ub = chords('F | G | C | Am | Dm | E | Am | E7 |')
    ga = chords('Am | Am G | F | F G | Am | Am G | F | E |')
    tune = line('A4:.5! C5:.5 E5:1 D5:.5 C5:.5 D5:1 | C5:1.5 A4:.5 A4:2 | G4:.5! B4:.5 D5:1 C5:.5 B4:.5 C5:1 | A4:1.5 E4:.5 E4:2 | '
                'D5:.5! F5:.5 A5:1 G5:.5 F5:.5 G5:1 | F5:1 E5:1 D5:1 C5:1 | B4:1 C5:1 D5:1 E5:.5 F5:.5 | E5:3 r:1')
    tune2 = line('A4:.5! C5:.5 E5:1 D5:.5 C5:.5 D5:1 | C5:1.5 A4:.5 A4:2 | G4:.5! B4:.5 D5:1 C5:.5 B4:.5 C5:1 | G5:1.5 E5:.5 E5:2 | '
                 'F5:.5! E5:.5 D5:1 F5:.5 E5:.5 D5:1 | E5:1 D5:.5 C5:.5 B4:1 G#4:1 | A4:3 E5:.5 A5:.5 | G#5:2 E5:1 r:1')
    song = line('A4:1 C5:1 F5:1.5 E5:.5 | D5:1.5 B4:.5 G4:2 | E5:1 G5:1 C5:1.5 D5:.5 | C5:1 B4:1 A4:2 | A4:1 C5:1 F5:1.5 G5:.5 | G5:1 F5:.5 E5:.5 D5:1 B4:1 | C5:1 B4:.5 C5:.5 A4:2 | r:4')
    song2 = line('A4:1 C5:1 F5:1.5 E5:.5 | D5:1.5 B4:.5 G4:2 | E5:1 G5:1 C6:1.5 B5:.5 | A5:3 G5:1 | F5:1 E5:1 D5:1 A5:1 | G#5:2 F5:1 E5:1 | A5:4! | G#5:2 B5:2')
    riff = line('A4:.25~ A4:.25~ C5:.5~ D5:.5~ E5:1 D5:.25 C5:.25 D5:.5~ C5:.5~ | A4:.25~ A4:.25~ C5:.5~ D5:.5~ E5:.5 G5:1 E5:.5 D5:.5 | F5:.25~ F5:.25~ E5:.5~ C5:.5~ A4:1 C5:.25 D5:.25 C5:.5~ A4:.5~ | F4:.5 A4:.5 C5:.5 F5:.5 G5:.5 D5:.5 B4:.5 G4:.5')
    riff2 = line('A4:.25~ A4:.25~ C5:.5~ D5:.5~ E5:1 D5:.25 C5:.25 D5:.5~ C5:.5~ | A4:.25~ A4:.25~ C5:.5~ D5:.5~ E5:.5 G5:1 A5:.5 G5:.5 | F5:1 E5:.5 C5:.5 A4:1 C5:1 | B4:1 D5:1 E5:1 G#5:1')
    riffs = riff + moved(riff2, 16)
    whole = ta + moved_h(tb, 32) + moved_h(ua, 64) + moved_h(ub, 96) + moved_h(ga, 128) + moved_h(tb, 160)

    d = kit(0, 7, kick='X..x..x.x..x....', snare='....X..-....X..-', hat='x.o.x.o.x.o.x.o.', crash='X...............................') + kit(28, 1, kick='X..x..x.', snare='....X...', hat='x.o.x.o.') + fill(30, 0)
    d += kit(32, 7, kick='X..x..x.x..x..x.', snare='....X..-....X..o', hat='xoxoxoxoxoxoxoxo', crash='X...............................') + kit(60, 1, kick='X.......X.......', snare='....X...X.X.XXXX')
    d += kit(64, 8, kick='X.......x.x.....', rim='....x.......x...', hat='x.o.x.o.x.o.x.o.', tamb='..x...x...x...x.')
    d += kit(96, 7, kick='X.....x.x.x.....', snare='....X.......X..-', ride='x.o.x.o.x.o.x.o.', crash='X...............................') + roll(124, 4, SNARE, 50, 120)
    d += kit(128, 7, kick='X...x...x...x...', snare='....X.......X...', open='..x...x...x...x.', crash='X...............................', clap='....x.......x...') + kit(156, 1, kick='X...x...X.X.X.X.', snare='....X.......XXXX')
    d += kit(160, 7, kick='X..xx.x.x..xx.x.', snare='....X..-....X..o', hat='xoxoxoxoxoxoxoxo', crash='X...............X...............') + kit(188, 1, kick='X..x..x.', snare='....X.X.') + fill(190, 1)
    drums(s, d, kit(0, 1, crash='X...............', kick='X..X..X.....X.X.', snare='............X.X.') + kit(4, 1, crash='X...............', kick='X..X..X.', snare='....XXXXXXXXXXXX'), level=-17)

    bass(s, each(ta + moved_h(tb, 32), 'X=.xx=.xX=.xx=x=', low(28), 104) + moved(each(ua, 'X=====x=X=..x=..', low(28), 94), 64) + moved(each(ub, 'X=..x=x=X=..x=x=', low(28), 98), 96) + moved(each(ga, 'x=x=x=x=x=x=x=x=', low(28, (0, 12)), 104), 128) + moved(each(tb, 'X=.xx=.xX=.xx=x=', low(28), 106), 160), line('A1:.75! A1:.75! A1:1.5! G1:.5 G#1:.5 | A1:.75! A1:.75! A1:.5! E1:2!', 0, 0, 108), level=-21, program=33)
    chug = 'X=.xx=.xX=.xx=x='
    ch = each(ta, chug, power(), 98) + moved(each(tb, chug, power(), 100), 32) + moved(each(ub, 'X=======x=======', power(), 84), 96) + moved(each(ga, 'X=x.X=x.X=x.X=x.', power(), 102), 128) + moved(each(tb, chug, power(), 106), 160)
    guitars(s, ch, moved(ch, 0, 0, -5), line('A2+E3+A3:.75! A2+E3+A3:.75! A2+E3+A3:1.5! G2+D3+G3:.5 G#2+D#3+G#3:.5 | A2+E3+A3:.75! A2+E3+A3:.75! A2+E3+A3:.5! E2+B2+E3:2!', 0, 0, 100), level=-24.5)
    s.part('violin', 40, tune + moved(tune2, 32, 0, 2) + moved(song2, 96, 0, 0) + moved(tune2, 160, 0, 6), level=-17.5, pan=-0.12, send=0.24, fx=bright, font='muse', loose=0.006)
    s.part('violins', 48, moved(tune2, 32, 0, -8) + moved(song, 64, 0, -4) + moved(song2, 96, 0, 2) + moved(song2, 96, 12, -14) + moved(tune2, 160, 0, -2) + moved(tune2, 160, 12, -14), [(4 + i / 4, 0.24, key('A4') + [0, 2, 3, 5, 7, 8, 11][i % 7] + 12 * (i // 7), 74 + i) for i in range(16)], level=-20, pan=-0.35, send=0.28, fx=bright, font='muse')
    s.part('lead', 80, tune + moved(riffs, 128, 0, 2) + moved(below(tune2, tb), 160, 0, 0), level=-23, pan=0.18, send=0.22, fx=lambda x: band.cut(x, 220, 5200))
    s.part('flute', 73, moved(song, 64, 12, 0), level=-20, pan=0.2, send=0.34, font='muse')
    s.part('trumpets', 61, each(ta, 'X..x........X...', lambda c, i: c.near(key('E4'), 3), 92, 0.3) + moved(each(tb, 'X..x..X.....X...', lambda c, i: c.near(key('E4'), 3), 96, 0.3), 32) + moved(riffs, 128, 0, 4) + moved(each(tb, 'X..x..X...X.X...', lambda c, i: c.near(key('E4'), 3), 102, 0.3), 160), line('A4+C5+E5:.5!~ r:.25 A4+C5+E5:.5!~ r:.25 A4+C5+E5:1.5! G4+B4+D5:.5 G#4+B4+E5:.5 | A4+C5+E5:.5!~ r:.25 A4+C5+E5:.5!~ r:.25 A4+C5+E5:.5!~ G#4+B4+E5:2!', 0, 0, 100), level=-21.5, pan=0.25, send=0.24, fx=bright)
    s.part('horns', 60, moved(pad(tb, key('C4'), 3, 74), 32) + moved(pad(ub, key('C4'), 3, 80), 96) + moved(below(tune2, tb), 160, -0, 0), level=-23, pan=-0.3, send=0.32, fx=thick, font='muse')
    s.part('strings', 49, pad(ta, key('A3'), 3, 66) + moved(pad(ua, key('A3'), 4, 72), 64) + moved(pad(ub, key('A3'), 4, 80), 96) + moved(pad(ga, key('A3'), 3, 72), 128) + moved(pad(tb, key('A3'), 4, 80), 160), level=-26, pan=0.4, send=0.34, font='muse')
    s.part('plucks', 46, moved(each(ua, 'x.x.x.x.x.x.x.x.', broken(key('A3'), (0, 2, 1, 3, 2, 4, 3, 1), 5), 88, 0.8), 64), level=-23, pan=0.35, send=0.3, font='muse')
    s.part('glock', 9, moved(song, 64, 12, -18) + moved(song2, 96, 12, -20), level=-27, pan=-0.3, send=0.35)
    s.swell((0, 0.5), (8, 0), (8 + 64, 0), (8 + 65, -3), (8 + 92, -2), (8 + 96, 0), (8 + 159, 0), (8 + 160, 0.6), (8 + 191, 0.6), (8 + 192, 0))
    return s


# ---------------------------------------------------------------- the arena, and winning
def gym():
    s = Song('GymBrock', 88, 4, 96, 'The arena under the mountain', target=-18.5, hall=3.2, seam=12)
    h = chords('Em | Em D/F# | C | G/B Am | G | Am B7sus4 | Em | Bsus4 B | C | D | G | Em | C | D | Bsus4 | B | Em | Em D/F# | C | G/B Am | G | Am B7sus4 | C D | Em |')
    s.part('marimba', 12, each(h, 'x...x.x...x.x...', broken(key('E3'), (0, 2, 3, 1, 2, 4, 3), 5), 78, 0.6), level=-24, pan=-0.2, send=0.5)
    s.part('drops', 13, line('r:3 B5:.5? E6:.5? | r:4 | r:2.5 G5:.5? r:1 | r:4 | r:3.5 D6:.5? | r:4 | r:1 E6:.5? B5:.5? r:2 | r:4 ') + moved(line('r:3 B5:.5? E6:.5? | r:4 | r:2.5 G5:.5? r:1 | r:4 | r:3.5 D6:.5? | r:4 | r:1 E6:.5? B5:.5? r:2 | r:4 '), 64), level=-31, pan=0.5, send=0.9)
    s.part('horn', 60, line('E3:1.5 B3:.5 B3:2 | A3:1 G3:1 F#3:2 | E3:1.5 C4:.5 C4:2 | B3:1 A3:1 G3:1 A3:1 | E3:1.5 D4:.5 D4:2 | C4:1 B3:1 A3:1 B3:1 | E4:4 | r:4', 0, 0, 70) + line('E3:1.5 B3:.5 B3:2 | A3:1 G3:1 F#3:2 | E3:1.5 C4:.5 C4:2 | B3:1 A3:1 G3:1 A3:1 | E3:1.5 D4:.5 D4:2 | C4:1 D4:1 E4:1 F#4:1 | G4:2 F#4:1 E4:1 | E4:4', 64, 0, 78), level=-22, pan=0.2, send=0.7, fx=dark, font='muse')
    s.part('cello', 42, line('G3:1 E4:1.5 D4:.5 C4:1 | D4:1.5 A3:.5 A3:2 | B3:1 D4:1.5 C4:.5 B3:1 | G3:4 | C4:1 E4:1.5 F#4:.5 G4:1 | F#4:1.5 D4:.5 D4:2 | E4:4 | D#4:4', 32, 0, 82), level=-21, pan=-0.15, send=0.55, font='muse')
    s.part('strings', 49, pad(h, key('E3'), 3, 56), [(0, 4, key('E3'), 44), (0, 4, key('B3'), 44)], level=-27, pan=0.3, send=0.6, fx=dark, font='muse', loose=0.012)
    s.part('choir', 52, moved(pad(h[len([x for x in h if x[0] < 64]):], key('E3'), 3, 62), 0), level=-28, send=0.8, fx=lambda x: band.cut(x, 150, 3800))
    s.part('low', 43, [(a, d * 0.98, c.low(key('E1')), 74) for a, d, c in h], [(0, 4, key('E1'), 70)], level=-27, send=0.3, font='muse')
    s.part('taiko', 116, hits('X.........x.....', key('E2'), 12, 74) + hits('X.....x...x.....', key('E2'), 12, 80, 48), [(0, 1, key('E2'), 90)], level=-27, send=0.6, fx=lambda x: band.cut(x, 36, 2500))
    return s


def caves():
    """The way to the arena: something breathes behind the rock, and Brock's theme tries to climb and never gets there."""
    s = Song('GymCaves', 76, 4, 96, 'Someone behind the rock', target=-19.5, hall=3.6, seam=12)
    lows = [(0, 16, 'E1'), (16, 12, 'E1'), (28, 4, 'F1'), (32, 16, 'E1'), (48, 8, 'C1'), (56, 8, 'D1'), (64, 14, 'E1'), (78, 2, 'F1'), (80, 8, 'C1'), (88, 8, 'B0')]
    s.part('drone', 43, [(a, d * 1.0, key(k), 78) for a, d, k in lows], [(0, 4, key('E1'), 70)], level=-23, send=0.4, font='muse', fx=lambda x: band.cut(x, 30, 1800), loose=0.01)
    s.part('drone high', 42, [(a, d * 1.0, key(k) + 12, 52) for a, d, k in lows], [(0, 4, key('E2'), 46)], level=-30, pan=-0.35, send=0.7, font='muse', fx=dark, loose=0.01)
    # Its heart: two beats, and a long wait
    s.part('heart', 116, hits('X..x............', key('C2'), 24, 92), [(0, 1, key('C2'), 84), (0.75, 1, key('C2'), 60)], level=-23, send=0.35, fx=lambda x: band.cut(x, 30, 700))
    s.part('strings', 44, [(8, 8, key('E3'), 40), (8, 8, key('B3'), 40), (24, 8, key('F3'), 50), (24, 8, key('C4'), 50), (44, 12, key('E3'), 46), (44, 12, key('G3'), 46), (56, 8, key('A3'), 56), (56, 8, key('D#4'), 56), (74, 6, key('F3'), 54), (74, 6, key('B3'), 54), (84, 12, key('E3'), 62), (84, 12, key('A#3'), 62)], level=-29, pan=0.35, send=0.8, font='muse', fx=dark, loose=0.012)
    # Bones that knock on bones
    dry = 'x..x....x.......|....x.x.........|x.....x..x......|..........x..x..|x..x....x.......|......x.x...x...'.split('|')
    tones = ['E4', 'B4', 'F4', 'C5', 'E5', 'A#4']
    bones, n = [], 0
    for bar in range(24):
        for i, c in enumerate(dry[bar % 6]):
            if c == 'x' and bar % 8 != 7:
                bones.append((bar * 4 + i / 4, 0.2, key(tones[(n * 5 + bar) % 6]), 62 + (n * 7) % 26))
                n += 1
    s.part('bones', 13, bones, level=-27.5, pan=0.45, send=0.55, fx=lambda x: band.cut(x, 220))
    s.part('wood', 12, [(b, d, k - 24, v - 8) for b, d, k, v in bones if int(b * 4) % 3 == 0], level=-28, pan=-0.5, send=0.6)
    s.part('horn', 60, line('r:8 | E3:1.5 B3:.5 B3:5 r:1 | r:8 | E3:1.5 C4:.5 C4:5 r:1 | r:8 | E3:1.5 D4:.5 D4:3 C4:1 B3:1 r:1 | r:4 | A3:1 B3:1 C4:1 D4:1 | D#4:6 r:2 | r:8', 4, 0, 66), level=-24, pan=0.15, send=0.95, fx=dark, font='muse')
    s.part('choir', 52, [(36, 8, key('E4'), 50), (36, 8, key('B3'), 50), (44, 4, key('F4'), 56), (44, 4, key('B3'), 56), (72, 8, key('E4'), 58), (72, 8, key('G4'), 58), (80, 8, key('E4'), 62), (80, 8, key('C4'), 62), (88, 7, key('D#4'), 66), (88, 7, key('F#4'), 66)], level=-29, send=0.95, fx=lambda x: band.cut(x, 170, 3400))
    s.part('far', 58, [(30, 2, key('F1'), 70), (62, 2, key('D1'), 76), (92, 4, key('B0'), 92)], level=-28, pan=-0.2, send=0.8, fx=lambda x: band.cut(x, 32, 900))
    s.swell((0, 0), (4, 0), (30, 0.6), (36, -1), (66, 0.8), (72, -0.6), (96, 1.6), (100, 0))
    return s


def victory():
    s = Song('Victory', 150, 8, 64, 'The road goes on', target=-14, seam=12)
    h = chords('C | G/B | Am | Em | F | C/E | Dm G | C G | C | G/B | Am | Em | F | G | F G | C |')
    fan = line('G4:.5! G4:.25 G4:.25 C5:1! E5:.5 G5:1.5! | F5:.75 E5:.75 D5:.5 G5:2!', 0, 0, 112)
    fan_h = chords('C | F G')
    tune = line('E5:1 G5:.5 E5:.5 C5:1.5 D5:.5 | B4:1 D5:1 G4:2 | A4:1 C5:.5 A4:.5 E5:1.5 D5:.5 | B4:3 r:1 | A4:1 C5:1 F5:1 A5:1 | G5:1.5 E5:.5 C5:2 | D5:1 F5:1 B4:1 D5:1 | C5:2 B4:2 | '
                'E5:1 G5:.5 E5:.5 C5:1.5 D5:.5 | B4:1 D5:1 G5:2 | A5:1 G5:.5 E5:.5 C5:1.5 D5:.5 | E5:3 r:1 | F5:1 A5:1 C6:1 A5:1 | G5:1 B5:1 D6:1 B5:1 | A5:1 F5:1 B5:1 G5:1 | C6:3 r:1', 0, 0, 96)
    drums(s, kit(0, 15, kick='X.....x.x.x.....', snare='....x.......x..-', hat='x.o.x.o.x.o.x.o.', tamb='..x...x...x...x.', crash='X...............................................................') + kit(60, 1, kick='X.....x.', snare='....x...') + fill(62, 0), kit(0, 1, crash='X...............', kick='X..X..X.........', snare='X.XXX...........') + roll(4, 4, SNARE, 60, 118), level=-20, program=0)
    s.part('trumpets', 56, [], fan + moved(below(fan, fan_h), 0, 0, -6), level=-16, pan=0.1, send=0.3, fx=bright)
    s.part('horns', 60, pad(h, key('G3'), 3, 70), moved(fan, 0, -12), level=-22, pan=-0.2, send=0.34, fx=thick, font='muse')
    s.part('violins', 48, tune, moved(fan, 0, 12, -14), level=-18.5, pan=-0.3, send=0.3, fx=bright, font='muse')
    s.part('flute', 73, moved(tune, 0, 12, -10), level=-22, pan=0.25, send=0.34, font='muse')
    s.part('glock', 9, moved(tune, 0, 12, -16), level=-26, pan=0.3, send=0.36)
    s.part('harp', 46, each(h, 'x.x.x.x.x.x.x.x.', broken(key('C4'), (0, 1, 2, 3, 4, 3, 2, 1), 5), 82, 0.8), level=-24, pan=0.35, send=0.3, font='muse')
    bass(s, each(h, 'X=....x=X=..x=..', low(28), 98), line('C2:1.5! C2:.5 C2:2 | F1:2! G1:2!', 0, 0, 108), level=-22.5, program=33)
    s.part('strings', 49, pad(h, key('E3'), 3, 64), pad(fan_h, key('E3'), 4, 92), level=-25, pan=0.4, send=0.34, font='muse')
    s.part('timpani', 47, [], [(0, 1, key('C3'), 118)] + roll(6, 2, key('G2'), 60, 120, 6), level=-23, send=0.3)
    return s


def victory_leader():
    s = Song('VictoryLeader', 132, 32, 64, 'A stone with your name on it', target=-13.5, hall=2.2, seam=12)
    h0 = chords('E | E B/D# | C#m | G#m A | B | A B | E | Esus4 E |')
    top = line('E4:1.5! B4:.5 B4:2 | A4:1 G#4:1 F#4:1 G#4:1 | E4:1.5! C#5:.5 C#5:2 | B4:1 A4:1 G#4:1 A4:1 | E4:1.5! D#5:.5 D#5:2 | C#5:1 D#5:1 E5:1 F#5:1 | G#5:2! F#5:1 E5:1 | E5:4! |', 0, 0, 108)
    h = chords('A | B | G#m | C#m | A | B | E | E | A | B | G#m | C#m | F#m | B | E | E |')
    tune = line('C#5:1 A5:1.5 G#5:.5 F#5:1 | G#5:1.5 D#5:.5 D#5:2 | B4:1 G#5:1.5 F#5:.5 E5:1 | E5:1.5 C#5:.5 C#5:2 | C#5:1 E5:1 A5:1 C#6:1 | B5:1.5 F#5:.5 F#5:2 | G#5:1 F#5:1 E5:1 F#5:1 | G#5:4 | '
                'C#5:1 A5:1.5 G#5:.5 F#5:1 | G#5:1.5 D#5:.5 D#5:2 | B4:1 G#5:1.5 F#5:.5 E5:1 | E5:1.5 C#5:.5 C#5:2 | A4:1 C#5:1 F#5:1.5 G#5:.5 | A5:1 G#5:1 F#5:1 D#5:1 | E5:4 | r:4', 0, 0, 86)
    drums(s, kit(0, 16, kick='X.......x.......', rim='....x.......x...', hat='x...o...x...o...'), kit(0, 7, kick='X.....x.x.......', snare='....X.......X..-', ride='x.o.x.o.x.o.x.o.', crash='X...............X...............') + kit(28, 1, kick='X...............', crash='X...............'), level=-20, program=0)
    s.part('trumpets', 56, [], top + moved(below(top, h0), 0, 0, -6), level=-16, pan=0.1, send=0.32, fx=bright)
    s.part('horns', 60, pad(h, key('G#3'), 3, 56), moved(top, 0, -12, 4), level=-19.5, pan=-0.2, send=0.38, fx=thick, font='muse')
    s.part('trombones', 57, [], each(h0, 'X=======x=======', power(), 96), level=-22, pan=0.3, send=0.26, fx=thick)
    s.part('violins', 48, tune, moved(top, 0, 12, -4), level=-19, pan=-0.3, send=0.36, fx=bright, font='muse')
    s.part('strings', 49, pad(h, key('E3'), 4, 64), pad(h0, key('E3'), 4, 88), level=-23, pan=0.4, send=0.4, font='muse')
    s.part('choir', 52, [], pad(h0, key('G#3'), 3, 94), level=-22, send=0.5, fx=lambda x: band.cut(x, 150, 6500))
    s.part('harp', 46, each(h, 'x.x.x.x.x.x.x.x.', broken(key('E3'), (0, 1, 2, 3, 4, 5, 4, 2), 6), 80, 1.2), level=-23.5, pan=0.3, send=0.36, font='muse')
    s.part('low', 43, [(a, d * 0.98, c.low(key('E1')), 78) for a, d, c in h], [(a, d * 0.98, c.low(key('E1')), 106) for a, d, c in h0], level=-25, send=0.2, font='muse')
    s.part('timpani', 47, [], hits('X.......x...x...', 40, 7, 104) + roll(24, 4, 35, 50, 110, 6) + [(28, 1, 40, 122)], level=-22.5, send=0.3)
    s.part('bells', 14, [], [(b, 3, key('E4'), 100) for b in (0, 8, 16, 28)], level=-24, pan=0.2, send=0.5)
    s.swell((0, 0), (30, 0), (34, 1.5), (96, 1.5))
    return s


def learned():
    """A Pokémon knows a new move: the first steps of the Victory, in a hurry, and a star at the end."""
    s = Song('learn_move', 164, 0, 5, 'A new star', target=-15, hall=1.2, loops=False)
    h = [(0, 1, band.Chord('C')), (1, 0.5, band.Chord('F')), (1.5, 0.5, band.Chord('G')), (2, 2.2, band.Chord('C'))]
    tune = line('G4:.33 C5:.33 E5:.34 | F5:.5! D5:.25 E5:.25 | G5:2.2!', 0, 0, 104)
    s.part('trumpets', 56, tune + moved(below(tune, h), 0, 0, -10), level=-19, pan=0.12, send=0.3, fx=bright)
    s.part('violins', 48, moved(tune, 0, 12, -10), level=-22, pan=-0.3, send=0.32, fx=bright, font='muse')
    s.part('glock', 9, moved(tune, 0, 12, -6) + line('r:2.5 C6:.25 E6:.25 G6:.25 C7:1', 0, 0, 88), level=-22.5, pan=0.3, send=0.4)
    s.part('harp', 46, line('C4:.25 E4:.25 G4:.25 C5:.25 F4:.25 A4:.25 B4:.25 D5:.25 C5:.25 E5:.25 G5:.25 C6:.25 E6:1.2', 0, 0, 86), level=-23, pan=-0.25, send=0.34, font='muse')
    s.part('strings', 49, pad(h, key('E3'), 3, 78), level=-24, pan=0.35, send=0.34, font='muse')
    bass(s, [(0, 0.9, key('C2'), 104), (1, 0.45, key('F1'), 104), (1.5, 0.45, key('G1'), 104), (2, 2, key('C2'), 116)], level=-23, program=33)
    s.part('timpani', 47, [(1.5, 0.25, key('G2'), 88), (1.75, 0.25, key('G2'), 98), (2, 1, key('C3'), 116)], level=-25, send=0.3)
    return s


SONGS = dict(BattleTrainer=trainer, LeaderRise=leader_rise, LeaderAwake=leader_awake, LeaderLast=leader_last, GymBrock=gym, GymCaves=caves, Victory=victory, VictoryLeader=victory_leader)
# Short ones, that go with the sounds
JINGLES = dict(learn_move=learned)

if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('which', nargs='*', default=list(SONGS))
    p.add_argument('--to', default=OUT)
    p.add_argument('--raw', action='store_true', help='also keeps the sound as numbers, to look at it')
    o = p.parse_args()
    os.makedirs(o.to, exist_ok=True)
    for n in o.which or SONGS:
        if n in JINGLES:
            JINGLES[n]().finish(o.to if o.to != OUT else os.path.join(OUT, '..'), stems=o.raw)
        else:
            SONGS[n]().finish(o.to, stems=o.raw)
