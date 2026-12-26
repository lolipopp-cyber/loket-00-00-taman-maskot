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
            self.dry[ch] += out * swell * gain

    def render(self, room, peak=0.8):
        out = np.empty_like(self.dry)
        for ch in range(2):
            ir = rng.standard_normal(self.n) * np.exp(-np.arange(self.n) / SR / room)
            spectrum = np.fft.rfft(ir)
            freqs = np.fft.rfftfreq(self.n, 1 / SR)
            spectrum *= 1 / (1 + (freqs / 1800) ** 2)  # dark room
            spectrum /= np.sqrt(np.mean(np.abs(spectrum) ** 2)) + 1e-9
            out[ch] = self.dry[ch] + 0.9 * np.fft.irfft(np.fft.rfft(self.wet[ch]) * spectrum, self.n)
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


def menu():
    """A broken carnival waltz in A minor, 80 bpm, 16 bars."""
    beat = 60 / 80
    tr = Track(beat * 3 * 16)
    tr.drone(midi(33), 0.16, 2)
    tr.drone(midi(40), 0.05, 3)
    melody = [(76, 72, 69), (71, 72, 74), (72, 69, 64), (68, 69, 71), (72, 76, 81), (80, 77, 74), (76, 72, 71), (69, None, 64),
              (76, 72, 69), (71, 72, 75), (72, 69, 63), (68, 69, 71), (72, 77, 81), (80, 76, 74), (71, 68, 64), (69, None, None)]
    bass = [45, 40, 45, 40, 41, 38, 40, 45, 45, 39, 45, 40, 41, 38, 40, 45]
    for bar, notes in enumerate(melody):
        for i, note in enumerate(notes):
            if note is None:
                continue
            late = rng.uniform(0, 0.05) + (0.12 if (bar, i) in ((6, 2), (13, 1)) else 0)  # the box sticks
            tr.add((bar * 3 + i) * beat + late, music_box(note, rng.uniform(-0.12, 0.12)), 0.34, rng.uniform(-0.35, 0.35), 0.5)
        tr.add(bar * 3 * beat, music_box(bass[bar] + 12, -0.1, 3), 0.22, -0.2, 0.5)
        if bar % 4 == 2:
            tr.add(bar * 3 * beat, strings((57, 60, 63), beat * 6), 0.16, 0.2, 0.7)
    for bar in (3, 11):
        tr.add(bar * 3 * beat, groan(), 0.10, 0.4, 0.8)
    tr.add(0, boom(), 0.5, 0, 0.4)
    tr.add(24 * beat, boom(), 0.4, 0, 0.4)
    return tr.render(1.6, 0.75)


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
    for i in range(24):
        gain = 0.16 + 0.12 * np.sin(2 * np.pi * i / 24)
        tr.add(i * 3, boom(46, 0.13), gain, 0, 0.2)
        tr.add(i * 3 + 0.32, boom(40, 0.11), gain * 0.7, 0, 0.2)
    return tr.render(2.4, 0.7)


def chase():
    """Fast pulse with stabbing strings, 150 bpm, 12 bars."""
    beat = 60 / 150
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
    return tr.render(0.7, 0.85)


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
