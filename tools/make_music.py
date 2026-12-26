"""Composes the three looping horror tracks. Usage: python make_music.py OUTPUT_DIR FFMPEG

Every sound is written with wrap-around and the reverb is circular, so the loops have no seam.
Needs numpy.
"""
import subprocess
import sys

import numpy as np

SR = 44100
rng = np.random.default_rng(13)


def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12)


class Track:
    def __init__(self, seconds):
        self.n = int(seconds * SR)
        self.dry = np.zeros((2, self.n))
        self.wet = np.zeros((2, self.n))

    def add(self, start, sound, gain=1.0, pan=0.0, wet=0.5):
        at = (int(start * SR) + np.arange(len(sound))) % self.n
        for ch, side in enumerate((1 - pan, 1 + pan)):
            np.add.at(self.dry[ch], at, sound * gain * side * (1 - wet))
            np.add.at(self.wet[ch], at, sound * gain * side * wet)

    def drone(self, freq, gain, wobble_cycles=1, depth=0.4, harmonics=(1, 0.5, 0.25)):
        """A steady tone, tuned so a whole number of cycles fits the loop."""
        t = np.arange(self.n) / self.n
        for ch in range(2):
            out = np.zeros(self.n)
            for i, h in enumerate(harmonics):
                cycles = round(freq * (i + 1) * self.n / SR) + ch  # one cycle apart: slow stereo beating
                out += h * np.sin(2 * np.pi * cycles * t + i)
            swell = 1 - depth + depth * np.sin(2 * np.pi * wobble_cycles * t + ch)
            self.dry[ch] += out * swell * gain * 0.5  # the wind carries the rest

    def wind(self, gain, low=35, high=330):
        """Air in a long corridor. Built in the frequency domain, so it loops."""
        freqs = np.fft.rfftfreq(self.n, 1 / SR)
        shape = 1 / (1 + (low / np.maximum(freqs, 1)) ** 4) / (1 + (freqs / high) ** 3)
        t = np.arange(self.n) / self.n
        for ch in range(2):
            air = np.fft.irfft(shape * np.exp(2j * np.pi * rng.random(len(freqs))), self.n)
            gust = 0.6 + 0.25 * np.sin(2 * np.pi * 3 * t + ch) + 0.15 * np.sin(2 * np.pi * 7 * t + 2 * ch)
            self.dry[ch] += air / air.std() * gust * gain

    def render(self, room, peak=0.8, cut=3400):
        """cut is the low-pass frequency that takes the edge off the synthesizer."""
        out = np.empty_like(self.dry)
        for ch in range(2):
            ir = rng.standard_normal(self.n) * np.exp(-np.arange(self.n) / SR / room)
            spectrum = np.fft.rfft(ir)
            freqs = np.fft.rfftfreq(self.n, 1 / SR)
            spectrum *= 1 / (1 + (freqs / 1800) ** 2)  # dark room
            spectrum /= np.sqrt(np.mean(np.abs(spectrum) ** 2)) + 1e-9
            out[ch] = self.dry[ch] + 0.9 * np.fft.irfft(np.fft.rfft(self.wet[ch]) * spectrum, self.n)
        soften = 1 / np.sqrt(1 + (np.fft.rfftfreq(self.n, 1 / SR) / cut) ** 4)
        out = np.fft.irfft(np.fft.rfft(out) * soften, self.n)
        out -= out.mean(axis=1, keepdims=True)
        out = np.tanh(out / np.percentile(np.abs(out), 99.7) * 0.9)
        return out / np.abs(out).max() * peak


def env(n, attack, decay):
    t = np.arange(n) / SR
    return np.minimum(t / attack, 1) * np.exp(-t / decay)


def music_box(note, detune=0.0, length=2.5):
    n = int(length * SR)
    t = np.arange(n) / SR
    f = midi(note + detune)
    drift = 1 + 0.004 * np.sin(2 * np.pi * 4.3 * t)  # worn tape
    phase = 2 * np.pi * np.cumsum(f * drift) / SR
    tone = np.sin(phase) * np.exp(-t / 0.7) + 0.35 * np.sin(phase * 3.93) * np.exp(-t / 0.16) + 0.12 * np.sin(phase * 9.1) * np.exp(-t / 0.05)
    return tone * np.minimum(t / 0.002, 1)


def strings(notes, length, tremolo=0.0):
    n = int(length * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for note in notes:
        for d in (-0.13, 0.0, 0.11):
            f = midi(note + d)
            phase = 2 * np.pi * f * t + 0.6 * np.sin(2 * np.pi * 5.1 * t + d * 9)
            for k in range(1, 7):
                out += np.sin(phase * k + k) / k ** 1.4
    shape = np.sin(np.pi * np.arange(n) / n) ** 1.5
    if tremolo:
        shape *= 0.6 + 0.4 * np.sign(np.sin(2 * np.pi * tremolo * t))
    return out * shape / len(notes) / 3


def groan(length=5.0, f0=95.0, f1=52.0):
    n = int(length * SR)
    t = np.arange(n) / n
    f = f0 + (f1 - f0) * t + 5 * np.sin(2 * np.pi * 3 * t * length)
    phase = 2 * np.pi * np.cumsum(f) / SR
    out = sum(np.sin(phase * k + 2.2 * np.sin(phase * 0.51)) / k for k in range(1, 9))
    return out * np.sin(np.pi * t) ** 2


def boom(freq=42.0, decay=0.5):
    n = int(2.2 * SR)
    t = np.arange(n) / SR
    return np.sin(2 * np.pi * (freq * t + 18 * (1 - np.exp(-t * 14)) / 14 * 2)) * env(n, 0.004, decay)


def scrape(length=1.6):
    n = int(length * SR)
    t = np.arange(n) / SR
    noise = rng.standard_normal(n)
    return noise * np.sin(2 * np.pi * (2100 * t + 260 * t ** 2)) * np.sin(np.pi * np.arange(n) / n) ** 3


VOWELS = {'a': ((800, 130), (1200, 160), (2900, 300)), 'o': ((450, 100), (820, 130), (2700, 300)), 'i': ((310, 80), (2200, 220), (3000, 300))}


def vowel(freq, kind):
    """How strongly a throat lets this frequency through."""
    return sum(level / (1 + ((freq - f) / width) ** 2) for (f, width), level in zip(VOWELS[kind], (1.0, 0.7, 0.35)))


def choir(notes, length, kind='a', slide=0.0):
    """Children who hold notes that do not belong together."""
    n = int(length * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for note in notes:
        for d in (-0.22, 0.05, 0.24):
            f = midi(note + d)
            vibrato = 0.22 * np.sin(2 * np.pi * (5.2 + d) * t + note) + slide * (t / length) ** 2
            phase = 2 * np.pi * np.cumsum(f * 2 ** (vibrato / 12)) / SR
            for k in range(1, 13):
                if f * k < 6000:
                    out += np.sin(phase * k + k * d * 7) * vowel(f * k, kind) / k ** 0.35
    return out * np.sin(np.pi * np.arange(n) / n) ** 1.3 / len(notes) / 2.2


def whisper(length=2.6, syllables=9):
    """Speech without words: breath noise that jumps between vowels."""
    n = int(length * SR)
    noise = np.fft.rfft(rng.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1 / SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for i in range(syllables):
        kind = 'aoi'[rng.integers(0, 3)]
        shaped = np.fft.irfft(noise * (vowel(freqs, kind) + 0.10 / (1 + ((freqs - 5500) / 1500) ** 2)), n)
        middle = (i + 0.5 + rng.uniform(-0.2, 0.2)) * length / syllables
        out += shaped * np.exp(-((t - middle) / (length / syllables * 0.33)) ** 2)
    return out / (np.abs(out).max() + 1e-9)


def shriek(start, end, length):
    """Violins that slide up together until it hurts."""
    n = int(length * SR)
    t = np.arange(n) / n
    out = np.zeros(n)
    for i in range(10):
        note = start + i * 0.55 + (end - start) * t ** 1.6 + 0.25 * np.sin(2 * np.pi * (6 + i * 0.3) * t * length + i)
        phase = 2 * np.pi * np.cumsum(midi(note)) / SR
        out += np.sin(phase) + 0.6 * np.sin(phase * 2 + i) + 0.35 * np.sin(phase * 3)
    return out / 10 * t ** 1.8 * np.minimum((1 - t) * 60, 1)


def swell(length=3.0):
    """A reversed blow: it grows out of nothing and stops dead."""
    n = int(length * SR)
    t = np.arange(n) / n
    noise = np.cumsum(rng.standard_normal(n))
    noise -= np.convolve(noise, np.ones(900) / 900, 'same')
    noise /= np.abs(noise).max()
    return (noise * 0.6 + np.sin(2 * np.pi * 41 * t * length)) * t ** 4


def menu():
    """A lullaby on a dying music box. Something breathes along and the choir is wrong."""
    beat = 60 / 54
    tr = Track(beat * 3 * 16)
    seconds = tr.n / SR
    tr.drone(midi(26), 0.21, 2)
    tr.drone(midi(27), 0.12, 3, 0.8)
    tr.drone(midi(32), 0.05, 5, 0.9)
    melody = [(76, 72, 69), (71, 72, None), (72, 69, 64), (68, None, None), (72, 76, 81), (80, 77, None), (76, 71, 70), (69, None, None),
              (76, 72, 69), (71, 72, 75), (72, None, 63), (68, 69, None), (72, 77, 82), (80, 75, 74), (71, None, 64), (63, None, None)]
    for bar, notes in enumerate(melody):
        sag = -0.35 * (bar % 8) / 8 - (1.1 if bar in (6, 14) else 0)  # the spring runs down
        for i, note in enumerate(notes):
            if note is None:
                continue
            late = rng.uniform(0, 0.09) + (0.35 if (bar, i) in ((6, 2), (13, 1), (10, 2)) else 0)
            tr.add((bar * 3 + i) * beat + late, music_box(note + sag, rng.uniform(-0.18, 0.18), 3), 0.30, rng.uniform(-0.4, 0.4), 0.55)
            if bar > 7:  # a second box, a semitone off, from another room
                tr.add((bar * 3 + i) * beat + late + 0.21, music_box(note + sag - 11.1, 0, 3), 0.10, -0.7, 0.95)
    for bar, notes, kind in ((2, (57, 58, 63), 'o'), (6, (62, 63, 68, 69), 'a'), (10, (56, 57, 62), 'o'), (13, (68, 69, 74, 75), 'a')):
        tr.add(bar * 3 * beat, choir(notes, beat * 8, kind, -1.0), 0.20, rng.uniform(-0.3, 0.3), 0.75)
    for at, side in ((7, -0.95), (19, 0.95), (31, -0.8), (43, 0.9)):
        tr.add(at, whisper(), 0.17, side, 0.15)  # dry, so it is close to the ear
    tr.add(6 * 3 * beat + beat * 2 - 3.4, shriek(79, 98, 6.0), 0.17, 0.1, 0.5)
    tr.add(14 * 3 * beat - 4.0, shriek(74, 103, 7.0), 0.21, -0.1, 0.5)
    for at in (6 * 3 * beat + beat * 2 + 2.6, 14 * 3 * beat + 3.0):
        tr.add(at, boom(33, 1.1), 1.0, 0, 0.45)
        tr.add(at - 3.0, swell(3.0), 0.45, 0, 0.3)
    for bar in (3, 9, 15):
        tr.add(bar * 3 * beat, groan(6, 78, 38), 0.17, rng.uniform(-0.6, 0.6), 0.7)
    at, gap = 0.0, 1.25
    while at < seconds - 1:  # the heart speeds up towards the end of the loop
        level = 0.24 + 0.20 * at / seconds
        tr.add(at, boom(48, 0.12), level, 0, 0.1)
        tr.add(at + 0.26, boom(41, 0.10), level * 0.7, 0, 0.1)
        at += gap
        gap = max(0.62, gap * 0.985)
    tr.wind(0.05)
    return tr.render(3.2, 0.8, 3800)


def ambience():
    """Slow dread for the corridors: drones, far music box, groans and a heartbeat."""
    tr = Track(72)
    tr.drone(midi(28), 0.20, 3)
    tr.drone(midi(29), 0.09, 5, 0.8)  # a semitone apart
    tr.drone(midi(34), 0.05, 7, 0.9)
    for start, notes in ((4, (52, 53, 59)), (22, (51, 57, 58)), (40, (52, 55, 61)), (57, (50, 51, 57))):
        tr.add(start, strings(notes, 13), 0.20, rng.uniform(-0.4, 0.4), 0.8)
    for start, phrase in ((12, (76, 72, 69)), (33, (71, 72, 75)), (51, (72, 69, 63)), (66, (68,))):
        for i, note in enumerate(phrase):
            tr.add(start + i * 1.15 + rng.uniform(0, 0.15), music_box(note - 0.4, rng.uniform(-0.25, 0.25), 3), 0.15, 0.5, 0.9)
    for start in (9, 29, 47, 64):
        tr.add(start, groan(rng.uniform(4, 6.5), rng.uniform(80, 120)), 0.10, rng.uniform(-0.7, 0.7), 0.85)
    for start in (18.5, 44, 60.5):
        tr.add(start, scrape(), 0.05, rng.uniform(-0.8, 0.8), 0.9)
    for at, notes, kind in ((14, (50, 51, 56), 'o'), (36, (62, 63, 69), 'a'), (54, (55, 56, 61), 'o')):
        tr.add(at, choir(notes, 9, kind, -0.8), 0.13, rng.uniform(-0.5, 0.5), 0.92)
    for at, side in ((7, 0.95), (26, -0.95), (42.5, 0.9), (62, -0.9)):
        tr.add(at, whisper(2.4, 8), 0.10, side, 0.3)
    tr.add(39, shriek(70, 91, 5.5), 0.09, 0.5, 0.85)
    tr.add(67, swell(4), 0.30, 0, 0.4)
    for i in range(24):
        gain = 0.16 + 0.12 * np.sin(2 * np.pi * i / 24)
        tr.add(i * 3, boom(46, 0.13), gain, 0, 0.2)
        tr.add(i * 3 + 0.32, boom(40, 0.11), gain * 0.7, 0, 0.2)
    tr.wind(0.09)
    return tr.render(3.6, 0.7, 2600)


def chase():
    """Fast pulse, a rising siren and screaming strings, 168 bpm, 12 bars."""
    beat = 60 / 168
    tr = Track(beat * 4 * 12)
    tr.drone(midi(28), 0.12, 6)
    for i in range(48):
        tr.add(i * beat, boom(50, 0.16), 0.75, 0, 0.1)
        if i % 4 == 3:
            tr.add((i + 0.5) * beat, boom(62, 0.1), 0.5, 0, 0.1)
    riff = [40, 40, 41, 40, 40, 46, 45, 41]
    for i in range(96):
        n = int(0.19 * SR)
        t = np.arange(n) / SR
        f = midi(riff[i % 8] + (1 if (i // 32) == 2 else 0))
        saw = sum(np.sin(2 * np.pi * f * k * t) / k for k in range(1, 12))
        tr.add(i * beat / 2, saw * env(n, 0.004, 0.09), 0.26, 0.25 * (-1) ** i, 0.15)
    for bar in range(12):
        top = 76 + (bar % 4)
        tr.add(bar * 4 * beat, strings((top, top + 1, top + 6), beat * 3, 1 / beat * 2), 0.24, 0.3 * (-1) ** bar, 0.4)
        if bar % 3 == 2:
            tr.add((bar * 4 + 2) * beat, scrape(1.2), 0.16, -0.4, 0.5)
    for bar in (0, 4, 8):
        tr.add(bar * 4 * beat, shriek(72 + bar / 2, 96 + bar / 2, beat * 16), 0.20, 0, 0.35)
        tr.add((bar + 4) * 4 * beat, boom(36, 0.8), 0.8, 0, 0.3)
        tr.add((bar + 2) * 4 * beat, choir((74, 75, 80, 81), beat * 8, 'a', 1.5), 0.26, 0.2 * (-1) ** bar, 0.5)
    tr.wind(0.05, 30, 200)
    return tr.render(1.5, 0.85, 2900)


def save(name, audio, folder, ffmpeg):
    pcm = (audio.T * 32767).astype('<i2').tobytes()
    subprocess.run([ffmpeg, '-hide_banner', '-loglevel', 'error', '-y', '-f', 's16le', '-ar', str(SR), '-ac', '2', '-i', '-',
                    '-c:a', 'libvorbis', '-q:a', '5', f'{folder}/{name}.ogg'], input=pcm, check=True)
    seam = np.abs(audio[:, 0] - audio[:, -1]).max()
    rms = 20 * np.log10(np.sqrt(np.mean(audio ** 2)))
    print(f'{name}: {audio.shape[1] / SR:.1f}s rms {rms:.1f} dB peak {np.abs(audio).max():.2f} seam {seam:.4f}')


if __name__ == '__main__':
    out, ff = sys.argv[1:3]
    save('music_menu', menu(), out, ff)
    save('music_game', ambience(), out, ff)
    save('music_chase', chase(), out, ff)
