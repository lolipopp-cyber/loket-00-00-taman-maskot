"""Speaks every line of voice_lines.py with Piper and gives each speaker its own sound.
Usage: python tools/make_voice.py PIPER_VOICES_DIR FFMPEG OUTPUT_ROOT [ID_PREFIX]

The four Piper voices (john, norman, bryce, kristin) were trained on public domain recordings.
The Director speaks through an intercom, the monsters through layers of pitch, growl and large rooms.
Writes Assets/Audio/Voice/ID.ogg and Assets/Data/voice.json with the subtitle and the length of each line.
Needs piper-tts, numpy and scipy.
"""
import json
import os
import subprocess
import sys
import zlib

import numpy as np
from piper import PiperVoice, SynthesisConfig
from scipy.signal import butter, fftconvolve, sosfilt

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voice_lines import DIRECTOR, MONSTERS, TAPES

VOICES, FFMPEG, ROOT = sys.argv[1:4]
ONLY = sys.argv[4] if len(sys.argv) > 4 else ''
SR = 44100
OUT = os.path.join(ROOT, 'Assets', 'Audio', 'Voice')
NAMES = dict(director='THE DIRECTOR', bubu='BUBU', mimic='THE MIMIC', crawler='THE CRAWLER', warden='THE WARDEN', prototype='THE PROTOTYPE', tape='ARCHIVE TAPE')
loaded = {}


def speak(text, voice, slow=1.0, lively=0.667):
    if voice not in loaded:
        loaded[voice] = PiperVoice.load(os.path.join(VOICES, 'en_US-%s-medium.onnx' % voice))
    v = loaded[voice]
    parts = []
    for chunk in v.synthesize(text, SynthesisConfig(length_scale=slow, noise_scale=lively, noise_w_scale=0.9)):
        parts += [chunk.audio_float_array, np.zeros(int(chunk.sample_rate * 0.28 * slow), np.float32)]
        rate = chunk.sample_rate
    x = np.concatenate(parts[:-1]).astype(np.float64)
    return np.interp(np.arange(0, len(x) - 1, rate / SR), np.arange(len(x)), x)


def band(x, low, high, order=4):
    return sosfilt(butter(order, [low, high], 'bandpass', fs=SR, output='sos'), x)


def pitch(x, semitones, stretch=1.0):
    """Granular shift: the pitch changes and the length only by stretch."""
    rate = 2 ** (semitones / 12)
    grain, hop = 2048, 512
    window = np.hanning(grain)
    n = int(len(x) * stretch)
    out, weight = np.zeros(n + grain), np.zeros(n + grain) + 1e-6
    x = np.concatenate([x, np.zeros(int(grain * max(rate, 1)) + 1024)])
    last = None
    for at in range(0, n, hop):
        begin = int(at / stretch)
        # Slide the grain a little, so that its waves fit the grain before it
        if last is not None:
            best, score = 0, -1e9
            for k in range(-256, 257, 16):
                if begin + k < 0:
                    continue
                part = np.interp((np.arange(0, 512, 4)) * rate + begin + k, np.arange(begin + k, begin + k + 2100), x[begin + k:begin + k + 2100]) if begin + k + 2100 < len(x) else None
                if part is None:
                    continue
                c = float(np.dot(part, last))
                if c > score:
                    best, score = k, c
            begin += best
        index = begin + np.arange(grain) * rate
        g = np.interp(index, np.arange(len(x)), x, right=0)
        out[at:at + grain] += g * window
        weight[at:at + grain] += window
        last = g[hop:hop + 512:4]
    return (out / weight)[:n]


def room(x, seconds, wet, dark=3500, seed=1):
    rng = np.random.default_rng(seed)
    n = int(seconds * SR * 1.3)
    tail = rng.standard_normal(n) * np.exp(-6.9 * np.arange(n) / (seconds * SR))
    tail = sosfilt(butter(2, dark, 'lowpass', fs=SR, output='sos'), tail)
    tail[:int(0.012 * SR)] *= 0.1
    tail /= np.sqrt((tail ** 2).sum())
    return np.concatenate([x, np.zeros(n - 1)]) + wet * fftconvolve(x, tail)


def tidy(x):
    """Cuts the silence at the end and fades."""
    loud = np.flatnonzero(np.abs(x) > 0.004 * np.abs(x).max())
    x = x[:min(len(x), loud[-1] + int(0.15 * SR))]
    fade = min(len(x), int(0.12 * SR))
    x[-fade:] *= np.linspace(1, 0, fade)
    return x


def intercom(x, rng):
    """A small steel loudspeaker far above, with clicks, mains hum and a long hall."""
    x = x / np.abs(x).max()
    x = band(np.tanh(x * 3.2), 380, 3300) * 1.3
    x = np.concatenate([np.zeros(int(0.22 * SR)), x, np.zeros(int(0.2 * SR))])
    t = np.arange(len(x)) / SR
    hiss = band(rng.standard_normal(len(x)), 700, 5200) * 0.020
    crackle = band((rng.random(len(x)) > 0.9996) * rng.uniform(-1, 1, len(x)), 500, 6000) * 1.6
    x = x + hiss + crackle + 0.012 * np.sin(2 * np.pi * 100 * t) * (1 + 0.4 * np.sin(2 * np.pi * 300 * t))
    for at in (int(0.02 * SR), len(x) - int(0.12 * SR)):  # the switch of the microphone
        n = int(0.03 * SR)
        x[at:at + n] += rng.standard_normal(n) * np.exp(-np.arange(n) / (0.004 * SR)) * 0.6
    echo = np.zeros(len(x) + int(0.19 * SR))
    echo[:len(x)] += x
    echo[int(0.19 * SR):] += x * 0.22
    return room(echo, 2.6, 0.42, 2600, 3)


def beast(x, rng, low, growl, wide, wet, stretch=1.0, second=None, ring=0.0, breath=0.0):
    """Layers of the same voice at different depths, a growl that follows the voice, and a large room."""
    x = x / np.abs(x).max()
    deep = pitch(x, low, stretch)
    layers = [deep, 0.55 * pitch(x, low - 7, stretch), 0.40 * pitch(x, low + 0.35, stretch)]
    if second is not None:
        layers.append(0.45 * pitch(x, second, stretch))
    n = max(map(len, layers)) + int(0.05 * SR)
    mix = np.zeros(n)
    for i, layer in enumerate(layers):
        at = int(i * wide * SR)
        layer = layer[:n - at]
        mix[at:at + len(layer)] += layer
    t = np.arange(n) / SR
    loud = sosfilt(butter(2, 18, 'lowpass', fs=SR, output='sos'), np.abs(mix))
    rough = np.interp(t, np.arange(0, t[-1] + 0.05, 0.02), rng.uniform(24, 46, len(np.arange(0, t[-1] + 0.05, 0.02))))
    flutter = 0.5 + 0.5 * np.sin(2 * np.pi * np.cumsum(rough) / SR)
    mix = mix * (1 - growl * 0.55 * flutter) + growl * 0.8 * loud * flutter * band(rng.standard_normal(n), 70, 700)
    if ring:
        mix = mix * (1 - ring) + ring * mix * np.sin(2 * np.pi * 62 * t)
    if breath:
        mix = mix + breath * loud * band(rng.standard_normal(n), 1200, 6000)
    mix = np.tanh(mix / np.abs(mix).max() * 2.4)
    return room(mix, 2.2, wet, 2400, 5)


def make(speaker, text, seed):
    rng = np.random.default_rng(seed)
    if speaker == 'director':
        return intercom(pitch(speak(text, 'norman', 1.12, 0.5), -1.5), rng)
    if speaker == 'tape':
        return speak(text, 'kristin' if '1' in str(seed)[:1] else 'bryce', 1.08)
    if speaker == 'bubu':
        return beast(speak(text, 'bryce', 1.12), rng, -5, 0.45, 0.011, 0.35, second=7)
    if speaker == 'mimic':  # almost human: only the second voice is wrong
        return beast(speak(text, 'kristin', 1.10), rng, -2.5, 0.20, 0.022, 0.32, second=-9)
    if speaker == 'crawler':
        return beast(speak(text, 'john', 1.05, 0.9), rng, -3, 0.55, 0.014, 0.40, second=5, breath=0.5)
    if speaker == 'warden':
        return beast(speak(text, 'norman', 1.10), rng, -6, 0.30, 0.008, 0.38, ring=0.45)
    return beast(speak(text, 'john', 1.18), rng, -8, 0.60, 0.030, 0.55, stretch=1.08, second=4)


def save(name, x, speaker):
    """Loudness for speech in a game, checked by ffmpeg, then Vorbis."""
    x = tidy(x)
    raw = (x / np.abs(x).max() * 0.9 * 32767).astype('<i2').tobytes()
    path = os.path.join(OUT, name + '.ogg')
    subprocess.run([FFMPEG, '-y', '-v', 'error', '-f', 's16le', '-ar', str(SR), '-ac', '1', '-i', '-', '-af', 'highpass=f=45,loudnorm=I=-16:TP=-1.5:LRA=9', '-ar', str(SR), '-c:a', 'libvorbis', '-q:a', '7', path], input=raw, check=True)
    return len(x) / SR


def main():
    os.makedirs(OUT, exist_ok=True)
    lines = [(i, 'director', t) for i, t in DIRECTOR]
    lines += [('%s_%s' % (who, i), who, t) for who, group in MONSTERS.items() for i, t in group]
    lines += [(i, 'tape', t) for i, t in TAPES]
    path = os.path.join(ROOT, 'Assets', 'Data', 'voice.json')
    old = {l['id']: l for l in json.load(open(path, encoding='utf-8'))['lines']} if ONLY and os.path.exists(path) else {}
    data = []
    for i, who, text in lines:
        if ONLY and not i.startswith(ONLY) and i in old:
            data.append(old[i])
            continue
        # The tapes of the first chapter are an instruction film, the others are private records.
        seed = (1000 if i.startswith('tape1') else 2000) if who == 'tape' else zlib.crc32(i.encode())
        seconds = save(i, make(who, text, seed), who)
        data.append(dict(id=i, speaker=NAMES[who], text=text, seconds=round(seconds, 2)))
        print('VOICE', i, '%.1f s' % seconds, flush=True)
    with open(path, 'w', encoding='utf-8') as f:
        json.dump(dict(lines=data), f, indent=1)
    print('VOICE DONE', len(data), 'lines, %.0f s' % sum(l['seconds'] for l in data))


main()
