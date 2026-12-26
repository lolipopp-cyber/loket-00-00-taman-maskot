"""Mixes the game's sound effects from CC0 recordings. Usage: python mix_sfx.py OUTPUT_DIR FFMPEG

The recordings are in tools/audio_src, their authors and pages in tools/audio_src/CREDITS.md.
Every sound gets a low-pass filter, a sub-bass layer and the echo of a concrete corridor.
Output: 44.1 kHz mono, 16 bit, with a fixed peak. Needs numpy.
"""
import os
import subprocess
import sys
import wave

import numpy as np

SR = 44100
SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'audio_src')
OUT, FFMPEG = sys.argv[1:3]
rng = np.random.default_rng(13)


def load(name, start=0.0, length=None, rate=1.0):
    """rate below 1 plays slower and deeper, like a larger body."""
    raw = subprocess.run([FFMPEG, '-v', 'error', '-i', os.path.join(SRC, name), '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).astype(np.float64)
    x = x[int(start * SR):]
    if length:
        x = x[:int(length * SR)]
    x = np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)
    return x / (np.abs(x).max() + 1e-9)


def band(x, low=0.0, high=20000.0, order=4):
    """Pad first, so that the filter does not wrap around."""
    n = len(x) + SR // 4
    f = np.fft.rfftfreq(n, 1 / SR)
    gain = 1 / np.sqrt(1 + (f / high) ** (2 * order))
    if low:
        gain = gain / np.sqrt(1 + (low / np.maximum(f, 0.1)) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(x, n) * gain, n)[:len(x)]


def corridor(x, amount=0.35, tail=1.6):
    """Hard walls 3 m apart: a few early echoes, then a dark tail."""
    n = int(tail * 1.3 * SR)
    t = np.arange(n) / SR
    noise = rng.standard_normal(n)
    ir = band(noise, 120, 900, 2) * np.exp(-t * 6.9 / tail) + 0.5 * band(noise, 900, 3200, 2) * np.exp(-t * 6.9 / tail * 2.2)
    ir *= np.minimum(t / 0.012, 1)
    ir /= np.sqrt(np.sum(ir ** 2))
    for ms, level in ((9, 0.5), (17, -0.4), (26, 0.33), (41, -0.25), (63, 0.18)):
        ir[int(ms / 1000 * SR)] += level
    size = len(x) + n
    wet = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size)
    return np.pad(x, (0, n)) + band(wet, 90, 3600, 2) * amount


def thump(length, start, end, decay, level=1.0):
    """Sub-bass that you feel more than hear."""
    t = np.arange(int(length * SR)) / SR
    f = end + (start - end) * np.exp(-t / (decay * 0.35))
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / decay) * np.minimum(t / 0.004, 1) * level


def fade(x, a, b):
    x = x.copy()
    a, b = int(a * SR), int(b * SR)
    x[:a] *= np.linspace(0, 1, a) ** 2
    x[-b:] *= np.linspace(1, 0, b) ** 2
    return x


def mix(length, *layers):
    out = np.zeros(int(length * SR))
    for at, x, level in layers:
        i = int(at * SR)
        x = x[:len(out) - i]
        out[i:i + len(x)] += x * level
    return out


def warm(x, drive=1.2):
    """Soft tape saturation. It never clips hard."""
    return np.tanh(x / (np.abs(x).max() + 1e-9) * drive)


def loop(x, seconds):
    """Crossfades the end into the start, so the loop has no seam."""
    n = int(seconds * SR)
    k = len(x) - n
    ramp = np.sin(np.linspace(0, np.pi / 2, k))
    out = x[:n].copy()
    out[:k] = out[:k] * ramp + x[n:n + k] * ramp[::-1]
    return out


def scream():
    throat = band(load('scream_01.ogg', rate=0.60), 110, 3400, 2)
    second = band(load('scream_02.ogg', rate=0.47), 90, 2400, 2)
    beast = band(load('monster_roar.wav', 0.1, 2.6), 40, 2200, 2)
    hit = band(load('horror_hit_mid_7.wav', 0, 3.0), 30, 3000, 2)
    x = mix(3.0, (0, thump(1.6, 95, 31, 0.55), 1.1), (0, hit, 0.7), (0.02, fade(throat, 0.01, 0.4), 0.75), (0.05, fade(second, 0.02, 0.5), 0.6), (0, fade(beast, 0.02, 0.9), 0.8))
    return corridor(warm(x, 1.5), 0.40, 2.2), 0.92


def roar():
    x = mix(3.4, (0, fade(band(load('monster_roar.wav', 0.1, 4.2, 1.25), 45, 2000, 2), 0.03, 1.2), 1.0), (0.15, band(load('monster_07.ogg', rate=0.55), 60, 1600, 2), 0.6), (0, thump(1.5, 62, 34, 0.6), 0.6))
    return corridor(warm(x, 1.3), 0.55, 2.6), 0.88


def growl():
    x = mix(2.6, (0, fade(band(load('monster_04.ogg', rate=0.52), 45, 1500, 2), 0.08, 0.3), 1.0), (0.25, fade(band(load('troll_02.ogg', rate=0.42), 50, 1200, 2), 0.05, 0.4), 0.6), (0.1, thump(1.8, 44, 33, 0.9), 0.35))
    return corridor(warm(x), 0.45, 2.0), 0.8


def breath():
    """The mascot, right behind you."""
    air = band(load('ghostbreath.flac', rate=0.9), 140, 2300, 2)
    rasp = band(load('monster_04.ogg', rate=0.36), 60, 900, 2)
    x = mix(4.0, (0, fade(air, 0.5, 0.9), 1.0), (0.9, fade(rasp, 0.5, 0.8), 0.35))
    return corridor(x, 0.18, 0.9), 0.75


def breath_player():
    """A tired person. The recording has mains hum, so everything below the voice is cut."""
    x = band(load('breathing_tired.wav'), 330, 3800, 4)
    level = np.sqrt(np.convolve(x ** 2, np.ones(2205) / 2205, 'same'))
    x *= np.clip((level / level.max() - 0.05) * 6, 0, 1) ** 0.7  # quiet between the breaths
    return loop(warm(x, 1.4), 2.95), 0.6


def heart():
    x = warm(band(load('heartbeat.flac', 0, 0.95), 24, 320, 3), 2.5)  # the overtones survive a phone speaker
    return fade(mix(0.95, (0, x, 1.0), (0.10, thump(0.4, 62, 38, 0.09), 0.35)), 0.005, 0.25), 0.9


def step(i):
    """The shoe gives the click, the floor and the body give the weight."""
    shoe = band(load(f'metal_steps_{i:02d}.wav', rate=0.72), 90, 2100, 2)
    x = mix(0.42, (0, shoe, 1.0), (0.004, thump(0.35, 150, 62, 0.04), 0.42), (0.03, band(rng.standard_normal(2600), 250, 1300, 2) * np.hanning(2600), 0.05))
    return corridor(warm(x, 2.2), 0.22, 0.9), 0.75


def drag():
    """Bubu's heavy foot: it scrapes, then it lands."""
    scrape = band(load('creaky_door_hinge.wav', 0.5, 1.6, 0.55), 70, 900, 2)[:int(0.62 * SR)]
    grit = band(rng.standard_normal(int(0.62 * SR)), 180, 1100, 2)
    foot = band(load('door_close_06.flac', rate=0.6), 35, 900, 2)
    x = mix(1.3, (0, fade(scrape, 0.12, 0.15), 0.35), (0, fade(grit / np.abs(grit).max(), 0.2, 0.12), 0.28), (0.60, foot[np.argmax(np.abs(foot) > 0.2):], 0.6), (0.60, thump(0.6, 82, 36, 0.14), 1.0))
    return corridor(warm(x), 0.42, 1.8), 0.85


def door():
    """A rusty locker: latch, complaining hinge, thin steel."""
    latch = band(load('door_open_04.flac', rate=0.85), 80, 2600, 2)
    hinge = band(load('creaky_door_hinge.wav', 0.25, 1.1, 0.8), 160, 2300, 2)
    x = mix(1.7, (0, latch, 0.8), (0.12, fade(hinge, 0.08, 0.35), 0.45), (0.02, thump(0.5, 90, 48, 0.10), 0.5))
    return corridor(warm(x), 0.40, 1.7), 0.8


def crack():
    """Vertebrae: the hinge clicks, slowed down, over a dull knock."""
    clicks = band(load('creaky_door_hinge.wav', 2.35, 0.85, 0.7), 140, 2800, 2)
    x = mix(1.3, (0, clicks, 1.0), (0.02, thump(0.3, 130, 70, 0.04), 0.5), (0.4, thump(0.3, 110, 60, 0.05), 0.5))
    return corridor(warm(x, 1.4), 0.30, 1.1), 0.8


def spark():
    """A real Tesla generator."""
    arc = band(load('tesla_spark.wav', rate=0.85), 120, 5200, 2)
    more = band(load('tesla_continuous.wav', rate=0.8), 150, 4600, 2)
    x = mix(1.9, (0, arc, 0.8), (0.18, more, 0.6), (0.55, arc, 0.45), (0, thump(0.5, 120, 50, 0.08), 0.35), (0, band(load('door_close_06.flac', rate=0.8), 50, 1500, 2), 0.35))
    return corridor(warm(x), 0.45, 1.8), 0.82


def alarm():
    """The emergency siren, heard through old horn speakers in a concrete hall. A loop."""
    seconds, extra = 7.0, 1.0
    raw = load('siren.mp3')
    raw = np.tile(raw, int((seconds + extra) * SR / len(raw)) + 1)[:int((seconds + extra) * SR)]
    horn = warm(band(raw, 260, 2600, 3), 2.2)
    wet = corridor(horn, 0.5, 2.4)[:len(horn)]
    return loop(wet, seconds), 0.7


def lever():
    """Heavy switch gear: a short scrape, then the contacts slam in."""
    scrape = band(load('creaky_door_hinge.wav', 0.4, 0.5, 0.7), 150, 2200, 2)
    clack = band(load('door_close_06.flac', rate=0.9), 60, 3200, 2)
    x = mix(1.4, (0, fade(scrape, 0.05, 0.1), 0.35), (0.38, clack[np.argmax(np.abs(clack) > 0.2):], 1.0), (0.38, thump(0.5, 110, 48, 0.10), 0.8))
    return corridor(warm(x, 1.4), 0.45, 1.9), 0.85


def gate():
    """A giant steel door: the hinge at a third of its speed over a rolling motor."""
    n = int(4.2 * SR)
    groan = band(load('creaky_door_hinge.wav', 0.2, 1.6, 0.36), 50, 1100, 2)
    second = band(load('creaky_door_hinge.wav', 1.0, 1.2, 0.27), 35, 700, 2)
    t = np.arange(n) / SR
    chain = band(rng.standard_normal(n), 200, 1500, 2) * (0.35 + 0.65 * np.abs(np.sin(2 * np.pi * 3.1 * t)) ** 6)
    motor = band(np.cumsum(rng.standard_normal(n)), 32, 120, 2)
    x = mix(4.8, (0, fade(groan, 0.2, 0.5), 0.9), (0.9, fade(second, 0.3, 0.6), 0.7), (0, fade(chain / np.abs(chain).max(), 0.2, 0.5), 0.22), (0, fade(motor / np.abs(motor).max(), 0.3, 0.5), 0.45), (4.0, thump(0.7, 80, 34, 0.18), 1.0))
    return corridor(warm(x, 1.3), 0.5, 2.8), 0.88


def slam():
    """Two tonnes of steel hit the frame."""
    hit = band(load('door_close_06.flac', rate=0.5), 35, 1800, 2)
    deep = band(load('horror_hit_mid_7.wav', 0, 1.6), 30, 1200, 2)
    x = mix(2.2, (0, hit[np.argmax(np.abs(hit) > 0.2):], 1.0), (0, fade(deep, 0.001, 0.8), 0.5), (0, thump(1.1, 105, 32, 0.28), 1.1))
    return corridor(warm(x, 1.7), 0.5, 2.8), 0.92


def mstep(i):
    """The same boots on steel plates: the plate rings below the step."""
    shoe = band(load(f'metal_steps_{i:02d}.wav', rate=0.86), 120, 3200, 2)
    t = np.arange(int(0.45 * SR)) / SR
    ring = sum(a * np.sin(2 * np.pi * f * t) * np.exp(-t * d) for f, a, d in ((214, 1.0, 14), (367, 0.6, 18), (598, 0.35, 24), (911, 0.2, 32)))
    x = mix(0.6, (0, shoe, 1.0), (0.004, ring * np.minimum(t / 0.002, 1), 0.16), (0.004, thump(0.35, 120, 58, 0.05), 0.5))
    return corridor(warm(x, 1.9), 0.32, 1.3), 0.78


def mimic_reveal():
    """2.4 s: bones slide and crack, the porcelain splits, the thing breathes in."""
    clicks = band(load('creaky_door_hinge.wav', 2.35, 0.85, 0.55), 120, 2600, 2)
    fast = band(load('creaky_door_hinge.wav', 2.35, 0.85, 1.1), 200, 3600, 2)
    inhale = band(load('ghostbreath.flac', rate=0.7), 150, 2400, 2)[::-1]
    low = band(load('monster_04.ogg', rate=0.40), 45, 1100, 2)
    x = mix(2.9, (0.05, clicks, 0.7), (0.55, fast, 0.7), (0.80, clicks, 0.8), (0.95, thump(0.4, 150, 60, 0.05), 1.0), (1.0, fast, 0.8), (1.1, fade(inhale, 0.4, 0.05), 0.55), (0.3, fade(low, 0.6, 0.4), 0.6))
    return corridor(warm(x, 1.4), 0.4, 1.8), 0.88


def mimic_scream():
    """Two human voices that do not agree with each other."""
    a = band(load('scream_01.ogg', rate=0.82), 180, 4200, 2)
    b = band(load('scream_02.ogg', rate=0.55), 110, 2800, 2)
    x = mix(2.8, (0, fade(a, 0.04, 0.4), 0.8), (0.08, fade(b, 0.05, 0.5), 0.8), (0, fade(band(load('monster_roar.wav', 0.1, 2.4, 1.1), 50, 1700, 2), 0.02, 0.8), 0.5), (0, thump(1.0, 80, 34, 0.4), 0.7))
    return corridor(warm(x, 1.6), 0.5, 2.6), 0.9


def mimic_bite():
    """The catch: the scream right at the ear, almost without the hall."""
    a = band(load('scream_01.ogg', rate=0.70), 130, 4600, 2)
    b = band(load('scream_02.ogg', rate=0.42), 80, 2600, 2)
    hit = band(load('horror_hit_mid_7.wav', 0, 2.4), 30, 3400, 2)
    x = mix(2.6, (0, hit, 0.8), (0, thump(1.4, 100, 30, 0.5), 1.1), (0.01, fade(a, 0.005, 0.4), 0.9), (0.03, fade(b, 0.01, 0.5), 0.7))
    return corridor(warm(x, 1.9), 0.2, 1.6), 0.94


def giggle():
    """Kept from the synthesizer, but heard through two walls."""
    return corridor(band(load('synth_giggle.wav', 0, 3.2), 160, 1500, 2), 0.8, 2.6), 0.7


def hum():
    """The building itself: slow air and a far rumble instead of one steady tone."""
    seconds, extra = 18, 3
    n = (seconds + extra) * SR
    air = band(np.tile(loop(load('ghostbreath.flac', 0.6, 2.2, 0.35), 5.0), 6)[:n], 60, 420, 2)
    rumble = band(np.cumsum(rng.standard_normal(n)), 24, 85, 2)
    drift = np.interp(np.arange(n), np.linspace(0, n, 12), rng.uniform(0.45, 1, 12))
    far = band(load('horror_hit_very_bassy_3.wav', rate=0.6), 25, 260, 2)
    x = air / np.abs(air).max() * 0.35 * drift + rumble / np.abs(rumble).max() * 0.5 + mix(seconds + extra, (6.5, fade(far, 1.0, 2.0), 0.35))
    return loop(x, seconds), 0.7


def save(name, sound, peak):
    sound = sound - sound.mean()
    if name not in ('hum', 'breath_player', 'alarm'):
        # Cut the silent end, then fade out.
        loud = np.nonzero(np.abs(sound) > np.abs(sound).max() * 0.002)[0]
        sound = fade(sound[:loud[-1] + 1], 0.001, 0.05)
    sound = sound / np.abs(sound).max() * peak
    with wave.open(f'{OUT}/{name}.wav', 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((sound * 32767).astype('<i2').tobytes())
    power = np.abs(np.fft.rfft(sound)) ** 2
    f = np.fft.rfftfreq(len(sound), 1 / SR)
    share = lambda a, b: 100 * power[(f >= a) & (f < b)].sum() / power.sum()
    print(f'{name:14s} {len(sound) / SR:5.2f}s peak {peak:.2f} rms {20 * np.log10(np.sqrt(np.mean(sound ** 2))):6.1f} dB | <120 Hz {share(0, 120):4.0f}%  120-2k {share(120, 2000):4.0f}%  >4k {share(4000, 22050):5.2f}%  seam {abs(sound[0] - sound[-1]):.3f}')


if __name__ == '__main__':
    for make in (scream, growl, breath, breath_player, heart, drag, door, crack, spark, giggle, hum, alarm, lever, gate, slam, mimic_reveal, mimic_scream, mimic_bite):
        save(make.__name__, *make())
    save('toa', *roar())
    for number, source in enumerate((4, 9, 11, 24), 1):
        save(f'step{number}', *step(source))
        save(f'mstep{number}', *mstep(source))
