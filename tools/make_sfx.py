"""Synthesizes the voices and body sounds of the mascots. Usage: python make_sfx.py OUTPUT_DIR

Needs numpy. Every file is 44.1 kHz mono, 16 bit. The peak is fixed, so nothing is louder than the old effects.
"""
import sys
import wave

import numpy as np

SR = 44100
rng = np.random.default_rng(66)


def time(seconds):
    return np.arange(int(seconds * SR)) / SR


def curve(t, *points):
    """Straight lines between (time, value) points."""
    return np.interp(t, [p[0] for p in points], [p[1] for p in points])


def slow_noise(n, rate):
    """Random values that change about rate times per second, -1..1."""
    count = int(n / SR * rate) + 3
    return np.interp(np.arange(n) / SR * rate, np.arange(count), rng.uniform(-1, 1, count))


def saw(freq):
    phase = np.cumsum(freq) / SR
    return 2 * (phase % 1) - 1


def resonate(x, freq, width):
    """One formant of a throat. freq may change over time."""
    freq = np.broadcast_to(freq, len(x))
    r = np.exp(-np.pi * width / SR)
    b1 = (2 * r * np.cos(2 * np.pi * freq / SR)).tolist()
    b2 = -r * r
    gain = 1 - r
    y1 = y2 = 0.0
    out = []
    for v, c in zip(x.tolist(), b1):
        y = gain * v + c * y1 + b2 * y2
        out.append(y)
        y2, y1 = y1, y
    out = np.array(out)
    return out / (np.sqrt(np.mean(out ** 2)) + 1e-9)


def throat(x, *formants):
    return sum(level * resonate(x, f, width) for f, width, level in formants)


def band(x, low, high):
    spectrum = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    spectrum *= 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4)
    return np.fft.irfft(spectrum, len(x))


def room(x, tail, amount):
    n = len(x) + int(tail * 1.5 * SR)
    ir = band(rng.standard_normal(n) * np.exp(-np.arange(n) / SR / tail * 3), 150, 3500)
    ir /= np.sqrt(np.sum(ir ** 2))
    size = n * 2
    wet = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size)[:n]
    return np.pad(x, (0, n - len(x))) + wet * amount


def scream():
    """A child's shriek, an animal and a sub-bass voice at the same time. Fast roughness makes it hard to bear."""
    t = time(1.75)
    n = len(t)
    f0 = curve(t, (0, 520), (0.07, 1180), (0.5, 1330), (1.1, 1050), (1.75, 480)) * (1 + 0.035 * slow_noise(n, 70) + 0.02 * np.sin(2 * np.pi * 9 * t))
    rough = 1 + 0.75 * np.sin(2 * np.pi * np.cumsum(62 + 26 * slow_noise(n, 9)) / SR)
    high = throat((saw(f0) + 0.6 * saw(f0 * 1.06) + 0.35 * rng.standard_normal(n)) * rough, (1250 + 250 * slow_noise(n, 8), 180, 1.0), (2850, 260, 0.9), (4100, 420, 0.5))
    f1 = curve(t, (0, 95), (0.12, 165), (1.2, 120), (1.75, 60)) * (1 + 0.10 * slow_noise(n, 45))
    beast = throat(saw(f1) + 0.8 * saw(f1 * 0.503) + 0.5 * rng.standard_normal(n), (680 + 160 * slow_noise(n, 6), 120, 1.0), (1150, 160, 0.8), (2500, 300, 0.45))
    tear = band(rng.standard_normal(n), 3000, 9000) * np.abs(slow_noise(n, 90)) ** 2
    hit = np.sin(2 * np.pi * (38 * t + 5 * (1 - np.exp(-t * 18)))) * np.exp(-t / 0.35)
    shape = curve(t, (0, 0), (0.012, 1), (1.15, 0.9), (1.75, 0))
    out = np.tanh((high * 0.75 + beast * 0.75 + tear * 0.7) * shape * 1.5) + hit * 0.9
    return room(out, 0.9, 0.35), 0.95


def growl(length=1.9):
    t = time(length)
    n = len(t)
    f = curve(t, (0, 48), (0.3, 74), (length, 41)) * (1 + 0.16 * slow_noise(n, 34))
    pulse = np.maximum(saw(f), 0) ** 3 + 0.35 * rng.standard_normal(n) * (saw(f) > 0.3)
    voice = throat(pulse, (390 + 90 * slow_noise(n, 5), 80, 1.0), (820 + 120 * slow_noise(n, 4), 120, 0.8), (2300, 260, 0.35))
    return room(np.tanh(voice * 1.4) * curve(t, (0, 0), (0.15, 1), (length * 0.6, 0.9), (length, 0)), 1.2, 0.5), 0.9


def horn():
    """The TOA speaker on its head: the growl through a torn cone, with feedback."""
    voice, _ = growl(1.5)
    n = len(voice)
    t = np.arange(n) / SR
    squeal = np.sin(2 * np.pi * np.cumsum(curve(t, (0, 1900), (0.2, 2750), (1.0, 2620), (1.5, 700)) + 40 * slow_noise(n, 25)) / SR) * curve(t, (0, 0), (0.12, 1), (0.9, 0.7), (1.5, 0))
    out = np.tanh(band(voice, 480, 2900) * 6 + squeal * 0.45)
    return room(np.round(out * 14) / 14, 1.0, 0.5), 0.9


def breath():
    """Two wet breaths right behind your ear."""
    t = time(3.4)
    n = len(t)
    noise = rng.standard_normal(n)
    pull = throat(noise, (1300 + 300 * curve(t, (0, -1), (1.1, 1), (3.4, -1)), 300, 1.0), (2700, 500, 0.6), (5200, 900, 0.35))
    push = throat(noise, (620, 200, 1.0), (1150, 260, 0.8), (2400, 500, 0.3))
    ins = np.clip(np.sin(np.pi * (t - 0.05) / 0.95), 0, 1) * (t < 1.0) + np.clip(np.sin(np.pi * (t - 1.95) / 0.65), 0, 1) * ((t > 1.95) & (t < 2.6))
    outs = np.clip(np.sin(np.pi * (t - 1.05) / 0.85), 0, 1) * ((t > 1.05) & (t < 1.9)) + np.clip(np.sin(np.pi * (t - 2.62) / 0.75), 0, 1) * ((t > 2.62) & (t < 3.37))
    rattle = np.maximum(slow_noise(n, 60), 0) ** 4 * 3
    low = throat(saw(52 * (1 + 0.1 * slow_noise(n, 20))), (340, 90, 1.0), (900, 160, 0.5)) * outs * 0.5
    return room(pull * ins * (0.7 + rattle) + push * outs * (0.8 + rattle) + low, 0.3, 0.15), 0.8


def giggle():
    """A child laughs, one octave too low and slightly out of step with itself."""
    total = time(2.8)
    out = np.zeros(len(total))
    for low, delay, level in ((1.0, 0.0, 0.8), (0.5, 0.035, 1.0), (1.06, 0.07, 0.4)):
        at = 0.05 + delay
        for i in range(9):
            t = time(0.17)
            f = (470 - 17 * i + 55 * np.sin(np.pi * t / 0.17)) * low * (1 + 0.012 * slow_noise(len(t), 40))
            source = saw(f) + 0.5 * rng.standard_normal(len(t)) * np.exp(-t / 0.03)
            ha = throat(source, (880, 110, 1.0), (1450, 150, 0.7), (3050, 260, 0.45)) * np.sin(np.pi * t / 0.17) ** 0.7
            start = int(at * SR)
            out[start:start + len(t)] += ha * level * (1 - i * 0.06)
            at += 0.19 + 0.012 * i + (0.24 if i == 5 else 0)
    return room(out, 2.2, 0.8), 0.75


def crack():
    """A neck that turns too far."""
    t = time(0.75)
    out = np.zeros(len(t))
    for at, level in ((0.02, 0.5), (0.07, 0.8), (0.10, 0.4), (0.21, 1.0), (0.235, 0.7), (0.26, 0.9), (0.37, 0.45), (0.52, 0.6)):
        k = time(0.05)
        click = throat(rng.standard_normal(len(k)) * np.exp(-k / 0.0035), (rng.uniform(700, 1300), 160, 1.0), (rng.uniform(2200, 3800), 300, 0.8)) * np.exp(-k / 0.010)
        start = int(at * SR)
        out[start:start + len(k)] += click * level
    return room(out, 0.35, 0.3), 0.85


def drag():
    """One foot is pulled over the tiles, the other one comes down."""
    t = time(0.95)
    n = len(t)
    scrape = band(rng.standard_normal(n), 250, 2600) * (0.4 + np.abs(slow_noise(n, 55))) * curve(t, (0, 0), (0.12, 0.7), (0.42, 1), (0.58, 0), (0.95, 0))
    thud = np.sin(2 * np.pi * 58 * (t - 0.62)) * np.exp(-np.maximum(t - 0.62, 0) / 0.06) * (t > 0.62)
    return room(scrape * 0.8 + thud * 1.1, 0.6, 0.35), 0.7


def heart():
    """One heartbeat, as you hear your own."""
    t = time(0.62)

    def thump(at, freq, level):
        k = np.maximum(t - at, 0)
        return np.sin(2 * np.pi * (freq * k + 1.6 * (1 - np.exp(-k * 45)))) * np.exp(-k / 0.055) * np.minimum(k * 400, 1) * level
    out = thump(0.01, 46, 1.0) + thump(0.24, 40, 0.75)
    return np.tanh(out * 1.8) + band(rng.standard_normal(len(t)), 60, 220) * np.exp(-t / 0.05) * 0.4, 0.9


def breath_player():
    """Your own breath, in and out. Starts and ends in silence, so it loops."""
    t = time(3.2)
    noise = rng.standard_normal(len(t))
    pull = throat(noise, (1700, 500, 1.0), (3300, 800, 0.5)) * np.clip(np.sin(np.pi * (t - 0.10) / 1.15), 0, 1) ** 1.4 * (t < 1.25)
    push = throat(noise, (900, 350, 1.0), (1900, 600, 0.5)) * np.clip(np.sin(np.pi * (t - 1.45) / 1.45), 0, 1) ** 1.4 * ((t > 1.45) & (t < 2.9))
    return pull * 0.7 + push, 0.6


def spark():
    """Current jumps the gap: a bang, then crackle and hum."""
    t = time(1.5)
    n = len(t)
    crackle = np.zeros(n)
    for at in np.sort(rng.uniform(0, 1.1, 46)):
        k = time(rng.uniform(0.004, 0.02))
        start = int(at * SR)
        crackle[start:start + len(k)] += rng.standard_normal(len(k)) * np.exp(-k / 0.004) * rng.uniform(0.3, 1) * (1 - at * 0.6)
    arc = np.sign(np.sin(2 * np.pi * 100 * t)) * band(rng.standard_normal(n), 1500, 9000) * np.maximum(slow_noise(n, 24), 0) * np.exp(-t / 0.6)
    bang = band(rng.standard_normal(n), 80, 6000) * np.exp(-t / 0.03) * 2.5
    hum = saw(np.full(n, 100.0)) * 0.12 * np.exp(-t / 0.5)
    return room(np.tanh(band(crackle, 900, 12000) * 1.6 + arc + bang + hum), 0.6, 0.3), 0.9


def save(folder, name, sound, peak):
    sound = sound - sound.mean()
    sound = sound / np.abs(sound).max() * peak
    fade = min(len(sound), int(0.02 * SR))
    sound[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(f'{folder}/{name}.wav', 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((sound * 32767).astype('<i2').tobytes())
    print(f'{name}: {len(sound) / SR:.2f}s peak {peak} rms {20 * np.log10(np.sqrt(np.mean(sound ** 2))):.1f} dB')


if __name__ == '__main__':
    for label, make in (('scream', scream), ('growl', growl), ('toa', horn), ('breath', breath), ('giggle', giggle), ('crack', crack), ('drag', drag), ('heart', heart), ('breath_player', breath_player), ('spark', spark)):
        save(sys.argv[1], label, *make())
