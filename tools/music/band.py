"""
The band that plays the battle music of the mod (see compose.py).

Notes come from scores written in code and are played with FluidSynth and two free instrument banks, both under the MIT
license: FluidR3_GM by Frank Wen and MuseScore_General by S. Christian Collins (packages fluid-soundfont-gm and
musescore-general-soundfont). Each part is played on its own, then mixed here: equalizer, room, compressor and limiter.

    apt install fluidsynth fluid-soundfont-gm musescore-general-soundfont ffmpeg gcc
    pip install numpy scipy
"""
import ctypes, ctypes.util, os, re, subprocess, tempfile
import numpy as np
from scipy import signal

RATE = 44100
# The game reads music in pieces of this many samples and only looks for the end of the loop between them
PIECE = 1024
FLUID = '/usr/share/sounds/sf2/FluidR3_GM.sf2'
MUSE = '/usr/share/sounds/sf3/MuseScore_General_Full.sf3'

# ---------------------------------------------------------------- notes
STEP = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}


def key(name):
    m = re.fullmatch(r'([A-G])([#b]?)(-?\d)', name)
    if not m:
        raise ValueError(name)
    return STEP[m[1]] + {'': 0, '#': 1, 'b': -1}[m[2]] + 12 * (int(m[3]) + 1)


QUALITY = {'': (0, 4, 7), 'm': (0, 3, 7), '7': (0, 4, 7, 10), 'm7': (0, 3, 7, 10), 'maj7': (0, 4, 7, 11), 'sus4': (0, 5, 7), 'sus2': (0, 2, 7), 'dim': (0, 3, 6),
           '5': (0, 7), 'add9': (0, 4, 7, 14), 'madd9': (0, 3, 7, 14), '7sus4': (0, 5, 7, 10), 'aug': (0, 4, 8), '6': (0, 4, 7, 9), 'm6': (0, 3, 7, 9)}


class Chord:
    def __init__(self, name):
        m = re.fullmatch(r'([A-G][#b]?)([a-z0-9]*)(?:/([A-G][#b]?))?', name)
        self.name = name
        self.root = key(m[1] + '0') % 12
        self.tones = QUALITY[m[2]]
        self.bass = key(m[3] + '0') % 12 if m[3] else self.root

    def low(self, floor):
        """The bass of the chord, the first one from a key up."""
        return floor + (self.bass - floor) % 12

    def rooted(self, floor):
        return floor + (self.root - floor) % 12

    def near(self, floor, count=None):
        """Its notes from a key up, close together."""
        pcs = sorted({(self.root + t) % 12 for t in self.tones}, key=lambda p: (p - floor) % 12)
        out, octave = [], 0
        count = count or len(pcs)
        while len(out) < count:
            out += [floor + (p - floor) % 12 + 12 * octave for p in pcs]
            octave += 1
        return out[:count]


def chords(text, beats=4):
    """'Em C/G | D' as (start, length, chord): a bar is split between the chords in it."""
    out, at = [], 0.0
    for bar in text.split('|'):
        names = bar.split()
        for n in names:
            out.append((at, beats / len(names), Chord(n)))
            at += beats / len(names)
    return out


def line(text, at=0.0, up=0, vel=96):
    """
    'E4:1.5 B4:.5 | r:2 G4:2!' as notes (start, length, key, strength). r rests, ! is played harder and ? softer, ~ after
    the length lets it ring a little less.
    """
    out = []
    for word in text.replace('|', ' ').split():
        m = re.fullmatch(r'(r|[A-G][#b]?-?\d(?:\+[A-G][#b]?-?\d)*):(\d*\.?\d+)([!?~]*)', word)
        if not m:
            raise ValueError(word)
        size = float(m[2])
        if m[1] != 'r':
            v = vel + (14 if '!' in m[3] else 0) - (18 if '?' in m[3] else 0)
            for n in m[1].split('+'):
                out.append((at, size * (0.55 if '~' in m[3] else 0.96), key(n) + up, min(127, v)))
        at += size
    return out


def length(text):
    return sum(float(re.search(r':(\d*\.?\d+)', w)[1]) for w in text.replace('|', ' ').split())


def moved(notes, by=0.0, up=0, vel=0):
    return [(s + by, d, k + up, max(1, min(127, v + vel))) for s, d, k, v in notes]


# ---------------------------------------------------------------- playing
_lib = ctypes.CDLL(ctypes.util.find_library('fluidsynth') or 'libfluidsynth.so.3')
for _name, _res, _args in [
    ('new_fluid_settings', ctypes.c_void_p, []), ('fluid_settings_setnum', ctypes.c_int, [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_double]),
    ('fluid_settings_setint', ctypes.c_int, [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_int]), ('new_fluid_synth', ctypes.c_void_p, [ctypes.c_void_p]),
    ('fluid_synth_sfload', ctypes.c_int, [ctypes.c_void_p, ctypes.c_char_p, ctypes.c_int]),
    ('fluid_synth_program_select', ctypes.c_int, [ctypes.c_void_p] + [ctypes.c_int] * 4), ('fluid_synth_cc', ctypes.c_int, [ctypes.c_void_p] + [ctypes.c_int] * 3),
    ('fluid_synth_noteon', ctypes.c_int, [ctypes.c_void_p] + [ctypes.c_int] * 3), ('fluid_synth_noteoff', ctypes.c_int, [ctypes.c_void_p] + [ctypes.c_int] * 2),
    ('fluid_synth_pitch_bend', ctypes.c_int, [ctypes.c_void_p] + [ctypes.c_int] * 2), ('fluid_synth_system_reset', ctypes.c_int, [ctypes.c_void_p]),
    ('fluid_synth_pitch_wheel_sens', ctypes.c_int, [ctypes.c_void_p] + [ctypes.c_int] * 2),
    ('fluid_synth_write_float', ctypes.c_int, [ctypes.c_void_p, ctypes.c_int, ctypes.c_void_p, ctypes.c_int, ctypes.c_int, ctypes.c_void_p, ctypes.c_int, ctypes.c_int])]:
    getattr(_lib, _name).restype = _res
    getattr(_lib, _name).argtypes = _args

_synth, _fonts = None, {}


def _ready():
    global _synth
    if _synth:
        return
    s = _lib.new_fluid_settings()
    _lib.fluid_settings_setnum(s, b'synth.sample-rate', RATE)
    _lib.fluid_settings_setnum(s, b'synth.gain', 0.6)
    _lib.fluid_settings_setint(s, b'synth.polyphony', 256)
    _lib.fluid_settings_setint(s, b'synth.reverb.active', 0)
    _lib.fluid_settings_setint(s, b'synth.chorus.active', 0)
    _synth = _lib.new_fluid_synth(s)
    for name, path in (('fluid', FLUID), ('muse', MUSE)):
        _fonts[name] = _lib.fluid_synth_sfload(_synth, path.encode(), 0)
        if _fonts[name] < 0:
            raise SystemExit('missing ' + path)


def play(notes, program, samples, beat, font='fluid', bank=0, drums=False, seed=1, loose=0.004, swell=None):
    """
    One part on its own, as two channels of sound.

    beat: samples in a beat. loose: how far from the beat the hands are, in seconds. swell: (beat, 0..1) pairs for how
    hard it blows.
    """
    _ready()
    _lib.fluid_synth_system_reset(_synth)
    channel = 9 if drums else 0
    _lib.fluid_synth_program_select(_synth, channel, _fonts[font], 128 if drums else bank, program)
    _lib.fluid_synth_cc(_synth, channel, 7, 110)
    _lib.fluid_synth_cc(_synth, channel, 10, 64)
    _lib.fluid_synth_cc(_synth, channel, 11, 127)
    rng = np.random.default_rng(seed)
    events = []
    # The same note played again gets the same hands, so a loop meets itself
    hands = {}
    for start, size, k, v in notes:
        mark = (round(start % LOOP_BEATS[0], 3) if LOOP_BEATS[0] else round(start, 3), k)
        if mark not in hands:
            hands[mark] = (rng.normal(0, loose), int(rng.integers(-4, 5)))
        late, hard = hands[mark]
        at = max(0, int(start * beat + late * RATE))
        events.append((at, 1, k, max(1, min(127, v + hard))))
        events.append((max(at + 200, int((start + size) * beat + late * RATE)), 0, k, 0))
    if swell:
        for (b0, x0), (b1, x1) in zip(swell, swell[1:]):
            steps = max(1, int((b1 - b0) * 8))
            for i in range(steps):
                events.append((int((b0 + (b1 - b0) * i / steps) * beat), 2, int(30 + 97 * (x0 + (x1 - x0) * i / steps)), 0))
    events.sort(key=lambda e: (e[0], e[1]))
    left, right = np.zeros(samples, np.float32), np.zeros(samples, np.float32)
    at = 0

    def write(to):
        nonlocal at
        to = min(to, samples)
        if to > at:
            _lib.fluid_synth_write_float(_synth, to - at, left.ctypes.data, at, 1, right.ctypes.data, at, 1)
            at = to

    for when, kind, a, b in events:
        write(when)
        if kind == 1:
            _lib.fluid_synth_noteon(_synth, channel, int(a), int(b))
        elif kind == 0:
            _lib.fluid_synth_noteoff(_synth, channel, int(a))
        else:
            _lib.fluid_synth_cc(_synth, channel, 11, a)
    write(samples)
    return np.stack([left, right])


LOOP_BEATS = [0]

# ---------------------------------------------------------------- the desk
_C = r'''
#include <math.h>
// How much a compressor turns down, sample by sample (in decibels)
void squeeze(const float* level, float* out, int n, float threshold, float ratio, float attack, float release, float knee) {
  float g = 0;
  for (int i = 0; i < n; i++) {
    float over = 20.f * log10f(level[i] + 1e-9f) - threshold, want;
    if (over <= -knee * .5f) want = 0; else if (over >= knee * .5f) want = over * (1.f / ratio - 1.f);
    else { float x = over + knee * .5f; want = (1.f / ratio - 1.f) * x * x / (2.f * knee); }
    float by = want < g ? attack : release;
    g += (want - g) * by; out[i] = g;
  }
}
// The quietest it has to be so that no peak goes over, a little before it comes
void hold(const float* need, float* out, int n, int ahead, float release) {
  float g = 1; int until = 0;
  for (int i = 0; i < n; i++) {
    float low = 1; int to = i + ahead < n ? i + ahead : n - 1;
    if (need[to] < 1) until = to;
    if (i <= until) for (int j = i; j <= to; j++) if (need[j] < low) low = need[j];
    g = low < g ? g + (low - g) * .02f : g + (low - g) * release;
    if (g > need[i]) g = need[i];
    out[i] = g;
  }
}
'''


def _desk():
    folder = tempfile.mkdtemp()
    open(folder + '/desk.c', 'w').write(_C)
    subprocess.check_call(['gcc', '-O3', '-march=native', '-ffast-math', '-shared', '-fPIC', folder + '/desk.c', '-o', folder + '/desk.so', '-lm'])
    lib = ctypes.CDLL(folder + '/desk.so')
    f, i, p = ctypes.c_float, ctypes.c_int, np.ctypeslib.ndpointer(np.float32, flags='C')
    lib.squeeze.argtypes = [p, p, i, f, f, f, f, f]
    lib.hold.argtypes = [p, p, i, i, f]
    return lib


_lib2 = _desk()


def shelf(x, freq, db, high=False, q=0.7):
    """Turns up or down everything under (or over) a frequency."""
    a = 10 ** (db / 40)
    w = 2 * np.pi * freq / RATE
    al = np.sin(w) / 2 * np.sqrt((a + 1 / a) * (1 / q - 1) + 2)
    c, s = np.cos(w), 2 * np.sqrt(a) * al
    if high:
        b = [a * ((a + 1) + (a - 1) * c + s), -2 * a * ((a - 1) + (a + 1) * c), a * ((a + 1) + (a - 1) * c - s)]
        d = [(a + 1) - (a - 1) * c + s, 2 * ((a - 1) - (a + 1) * c), (a + 1) - (a - 1) * c - s]
    else:
        b = [a * ((a + 1) - (a - 1) * c + s), 2 * a * ((a - 1) - (a + 1) * c), a * ((a + 1) - (a - 1) * c - s)]
        d = [(a + 1) + (a - 1) * c + s, -2 * ((a - 1) + (a + 1) * c), (a + 1) + (a - 1) * c - s]
    return signal.lfilter(np.array(b) / d[0], np.array(d) / d[0], x).astype(np.float32)


def bell(x, freq, db, q=1.0):
    a = 10 ** (db / 40)
    w = 2 * np.pi * freq / RATE
    al = np.sin(w) / (2 * q)
    b = np.array([1 + al * a, -2 * np.cos(w), 1 - al * a])
    d = np.array([1 + al / a, -2 * np.cos(w), 1 - al / a])
    return signal.lfilter(b / d[0], d / d[0], x).astype(np.float32)


def cut(x, low=None, high=None, order=2):
    if low:
        x = signal.sosfilt(signal.butter(order, low, 'hp', fs=RATE, output='sos'), x)
    if high:
        x = signal.sosfilt(signal.butter(order, high, 'lp', fs=RATE, output='sos'), x)
    return x.astype(np.float32)


def level_of(x, window=0.006):
    n = max(1, int(RATE * window))
    e = np.max(np.abs(x), axis=0) if x.ndim > 1 else np.abs(x)
    return np.ascontiguousarray(signal.lfilter([1 / n] * 1, [1, -(1 - 1 / n)], e), np.float32)


def squeeze(x, threshold=-20.0, ratio=3.0, attack=0.01, release=0.12, knee=6.0, makeup=0.0, key_from=None):
    level = level_of(x if key_from is None else key_from)
    out = np.empty_like(level)
    _lib2.squeeze(level, out, len(level), threshold, ratio, 1 - np.exp(-1 / (attack * RATE)), 1 - np.exp(-1 / (release * RATE)), knee)
    return x * (10 ** ((out + makeup) / 20)).astype(np.float32)


def limit(x, ceiling=0.89, release=0.09):
    peak = np.max(np.abs(x), axis=0)
    need = np.ascontiguousarray(np.minimum(1.0, ceiling / np.maximum(peak, 1e-6)), np.float32)
    out = np.empty_like(need)
    _lib2.hold(need, out, len(need), 220, 1 - np.exp(-1 / (release * RATE)))
    return x * out


def dirt(x, drive):
    """Warms it up."""
    return (np.tanh(x * drive) / np.tanh(drive)).astype(np.float32) if drive > 0 else x


def pan(x, to):
    """-1 all the way to the left, 1 to the right."""
    a = (to + 1) * np.pi / 4
    mid = np.stack([x[0] * np.cos(a) + x[1] * np.cos(a) * max(0, -to), x[1] * np.sin(a) + x[0] * np.sin(a) * max(0, to)])
    return (mid * 1.3).astype(np.float32)


def wide(x, by):
    m, s = (x[0] + x[1]) / 2, (x[0] - x[1]) / 2 * by
    return np.stack([m + s, m - s]).astype(np.float32)


def room(seconds=1.7, bright=6500.0, seed=7, before=0.018):
    """The echo of a hall, to be put on whatever is played in it."""
    rng = np.random.default_rng(seed)
    n = int(RATE * seconds * 1.4)
    t = np.arange(n) / RATE
    out = []
    for side in range(2):
        noise = rng.normal(0, 1, n)
        # High sounds die first
        low = cut(noise, 180, bright * 0.35) * np.exp(-6.9 * t / seconds)
        high = cut(noise, bright * 0.35, bright) * np.exp(-6.9 * t / (seconds * 0.55))
        tail = low + 0.8 * high
        early = np.zeros(n)
        for k in range(9):
            early[int(RATE * (0.004 + 0.05 * rng.random()))] += rng.choice([-1, 1]) * 0.75 ** k * 9
        early = cut(early, 200, bright)
        ir = np.concatenate([np.zeros(int(RATE * before)), tail * np.minimum(1, t / 0.02) + early])
        out.append(ir / np.sqrt(np.sum(ir ** 2)))
    return np.stack(out).astype(np.float32)


def echo(x, ir):
    m = (x[0] + x[1]) / 2
    return np.stack([signal.fftconvolve(0.6 * x[i] + 0.4 * m, ir[i])[:x.shape[1]] for i in range(2)]).astype(np.float32)


def loudness(x):
    """Integrated loudness (LUFS, as in ITU BS.1770)."""
    y = shelf(x, 1500, 4.0, high=True)
    y = signal.sosfilt(signal.butter(2, 38, 'hp', fs=RATE, output='sos'), y)
    step, size = int(RATE * 0.1), int(RATE * 0.4)
    power = np.array([np.sum(np.mean(y[:, i:i + size] ** 2, axis=1)) for i in range(0, y.shape[1] - size, step)])
    if len(power) == 0:
        return -99.0
    l = -0.691 + 10 * np.log10(power + 1e-12)
    kept = power[l > -70]
    if len(kept) == 0:
        return -99.0
    gate = -0.691 + 10 * np.log10(np.mean(kept)) - 10
    return float(-0.691 + 10 * np.log10(np.mean(power[(l > gate) & (l > -70)]) + 1e-12))


# How strong each octave is next to the others in a mix that sounds even, from 31 Hz up to 16 kHz
OCTAVES = np.array([31.25, 62.5, 125, 250, 500, 1000, 2000, 4000, 8000, 15000])
EVEN = np.array([-13.0, -2.0, 0.0, -2.5, -4.0, -5.0, -6.5, -9.0, -12.5, -20.0])


def octaves(x):
    f, _, s = signal.stft((x[0] + x[1]) / 2, RATE, nperseg=8192)
    p = np.mean(np.abs(s) ** 2, axis=1)
    return np.array([10 * np.log10(np.sum(p[(f >= c / 1.414) & (f < c * 1.414)]) + 1e-14) for c in OCTAVES])


def even(x, how=0.75, most=6.0, shape=EVEN):
    """Brings the balance between lows and highs closer to that of an even mix."""
    for _ in range(3):
        off = shape - octaves(x)
        off -= np.median(off[1:8])
        for c, db in zip(OCTAVES, np.clip(off * how, -most, most) * 0.6):
            if abs(db) > 0.3:
                x = shelf(x, 10500, db, high=True) if c > 12000 else shelf(x, 42, db) if c < 40 else bell(x, c, db, 1.1)
    return x


def master(x, target=-13.5, shape=EVEN, wave=1.0):
    """wave: how the whole gets softer and louder, put after what evens it out so it's still there at the end."""
    x = cut(x, 32)
    x = even(x, shape=shape)
    x = squeeze(x, -20, 1.8, 0.02, 0.16, 8) * wave
    for _ in range(4):
        x = x * 10 ** ((target - loudness(x)) / 20)
        x = limit(dirt(x * 0.8, 0.5) / 0.8, 0.88)
    return x


def write(path, x, start=None, end=None, title='', quality=4):
    """An .ogg with the marks the game loops by (in samples)."""
    raw = (np.clip(x.T, -1, 1) * 32767).astype('<i2').tobytes()
    tags = ['-metadata', 'TITLE=' + title, '-metadata', 'ARTIST=Pokerraria: LoveStory']
    if start is not None:
        tags += ['-metadata', f'LOOPSTART={start}', '-metadata', f'LOOPEND={end}']
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 's16le', '-ar', str(RATE), '-ac', '2', '-i', '-', '-c:a', 'libvorbis', '-q:a', str(quality), *tags, path], input=raw, check=True)
