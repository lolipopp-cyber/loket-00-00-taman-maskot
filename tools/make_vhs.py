"""Turns the pictures from ArtStudio.FilmTapes into the five chapter tapes and the secret tape.
Usage: python make_vhs.py FRAMES_DIR FFMPEG OUTPUT_DIR [1 2 3 4 5 secret]

1920x1080, 25 frames per second, H.264 and AAC.
The picture gets soft chroma, scan lines, tracking errors, static and a camera clock from 1998.
Needs numpy and pillow. The voices come from Assets/Audio/Voice, the sounds from
Assets/Audio/SFX and from a synthesized radio.
"""
import json
import os
import re
import subprocess
import sys
import textwrap
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FRAMES, FFMPEG, OUT = sys.argv[1:4]
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SFX = os.path.join(ROOT, 'Assets', 'Audio', 'SFX')
VOICE = os.path.join(ROOT, 'Assets', 'Audio', 'Voice')
LINES = {l['id']: l for l in json.load(open(os.path.join(ROOT, 'Assets', 'Data', 'voice.json'), encoding='utf-8'))['lines']}
W, H, FPS, RATE, SR = 1920, 1080, 25, 8, 44100
rng = np.random.default_rng(1998)


def font(size, name='consolab.ttf'):
    return ImageFont.truetype(os.path.join(os.environ['WINDIR'], 'Fonts', name), size)


OSD, CAPTION, TITLE = font(56), font(46, 'arialbd.ttf'), font(104, 'impact.ttf')
NOISE = rng.normal(0, 1, (H + 200, W + 400)).astype(np.float32)
SOFT = np.asarray(Image.fromarray((np.clip(rng.normal(128, 60, (135, 480)), 0, 255)).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255 - 0.5


def text(draw, at, words, f, fill=(235, 235, 225), anchor='la'):
    draw.multiline_text((at[0] + 3, at[1] + 3), words, font=f, fill=(0, 0, 0), anchor=anchor, align='center')
    draw.multiline_text(at, words, font=f, fill=fill, anchor=anchor, align='center')


def card(lines, sub):
    im = Image.new('RGB', (W, H), (16, 24, 74))
    d = ImageDraw.Draw(im)
    text(d, (W // 2, 430), lines, TITLE, (240, 214, 120), 'mm')
    text(d, (W // 2, 680), sub, CAPTION, anchor='mm')
    return im


def tape_look(im, t, clock, caption, damage):
    """damage: 0 is a good tape, 1 is almost unreadable."""
    d = ImageDraw.Draw(im)
    if clock:
        text(d, (90, 72), 'PLAY \u25ba', OSD)
        text(d, (90, H - 140), clock, OSD)
    if caption:
        text(d, (W // 2, H - 250), caption, CAPTION, (240, 225, 120), 'mm')
    y = np.asarray(im.convert('YCbCr'), np.float32)
    luma = np.asarray(im.convert('L').resize((620, H), Image.BILINEAR).resize((W, H), Image.BICUBIC), np.float32)
    chroma = np.asarray(im.convert('YCbCr').resize((130, 270), Image.BILINEAR).resize((W, H), Image.BICUBIC), np.float32)
    luma = luma * 1.35 + 12
    cb, cr = np.roll(chroma[..., 1], 13, 1) - 128, np.roll(chroma[..., 2], 19, 1) - 128
    # Lines slide sideways: a slow wobble, the head switch at the bottom and tracking bands
    rows = np.arange(H)
    shift = 1.6 * np.sin(rows / 47 + t * 5) + rng.normal(0, 0.5 + 2.5 * damage, H)
    shift[-32:] += np.linspace(9, 90, 32) + rng.normal(0, 13, 32)
    static = np.zeros(H, np.float32)
    for speed, height, power in ((125, 39, 0.35 + damage), (-197, 90, damage * 1.6)):
        at = (t * speed + 300) % (H + 200) - 100
        band = np.exp(-((rows - at) / height) ** 2)
        shift += band * 50 * power * np.sin(rows / 3 + t * 40)
        static += band * power
    columns = (np.arange(W)[None, :] + shift[:, None].astype(int)) % W
    luma, cb, cr = (np.take_along_axis(c, columns, 1) for c in (luma, cb, cr))
    oy, ox = rng.integers(0, 200), rng.integers(0, 400)
    grain = NOISE[oy:oy + H, ox:ox + W]
    luma += grain * (9 + 26 * damage) + np.maximum(grain - 1.3, 0) * 190 * static[:, None]
    luma += np.roll(SOFT, rng.integers(0, W), 1) * 9
    luma *= np.where(rows % 3 == 0, 0.80, 1.0)[:, None]
    luma = luma * (0.97 + 0.03 * np.sin(t * 31))
    cb = cb * 0.85 + 3
    cr = cr * 0.85
    rgb = np.stack([luma + 1.402 * cr, luma - 0.344 * cb - 0.714 * cr, luma + 1.772 * cb], -1)
    return np.clip(rgb, 0, 255).astype(np.uint8)


def sound(name, rate=1.0):
    with wave.open(os.path.join(SFX, name + '.wav')) as f:
        x = np.frombuffer(f.readframes(f.getnframes()), '<i2').astype(np.float64) / 32768
    return np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)


def spoken(name):
    """A voice line, worn out by the tape: narrow, driven, with a slow wobble of the speed."""
    raw = subprocess.run([FFMPEG, '-v', 'error', '-i', os.path.join(VOICE, name + '.ogg'), '-f', 's16le', '-ac', '1', '-ar', str(SR), '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, '<i2').astype(np.float64) / 32768
    t = np.arange(len(x)) / SR
    x = np.interp(np.arange(len(x)) + 60 * np.sin(2 * np.pi * 0.7 * t) + 9 * np.sin(2 * np.pi * 6.3 * t), np.arange(len(x)), x)
    return filtered(np.tanh(x * 2.2), 260, 4200)


def filtered(x, low, high):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (f / high) ** 4) / np.sqrt(1 + (low / np.maximum(f, 1)) ** 4), len(x))


def radio(seconds):
    """Hiss, mains hum and a voice that never becomes words."""
    n = int(seconds * SR)
    t = np.arange(n) / SR
    hiss = filtered(rng.standard_normal(n), 500, 5000)
    swell = np.interp(t, np.arange(0, seconds + 1, 0.4), rng.uniform(0.3, 1, len(np.arange(0, seconds + 1, 0.4))) ** 2)
    pitch = 118 + 22 * np.interp(t, np.arange(0, seconds + 1, 0.23), rng.uniform(-1, 1, len(np.arange(0, seconds + 1, 0.23))))
    voice = np.sign(np.sin(2 * np.pi * np.cumsum(pitch) / SR)) * 0.5 + rng.standard_normal(n) * 0.15
    syllable = np.clip(np.interp(t, np.arange(0, seconds + 1, 0.13), rng.uniform(-0.5, 1, len(np.arange(0, seconds + 1, 0.13)))), 0, 1)
    voice = filtered(voice * syllable, 420, 1500)
    tune = np.sin(2 * np.pi * np.cumsum(1400 + 900 * np.sin(2 * np.pi * t / 7.3)) / SR) * np.clip(np.sin(2 * np.pi * t / 5.1) - 0.75, 0, 1)
    return hiss / np.abs(hiss).max() * swell * 0.30 + voice / np.abs(voice).max() * 0.24 + np.sin(2 * np.pi * 50 * t) * 0.05 + tune * 0.12


def lay(base, at, x, level):
    i = int(at * SR)
    x = x[:max(0, len(base) - i)]
    base[i:i + len(x)] += x * level


def shots(label):
    folder = os.path.join(FRAMES, label)
    return [Image.open(os.path.join(folder, f)).convert('RGB').resize((W, H), Image.BICUBIC) for f in sorted(os.listdir(folder))]


def write(name, scenes, clock, cues, voices=()):
    """scenes: (seconds, pictures or one card, caption, damage at the start, damage at the end)."""
    total = sum(s[0] for s in scenes)
    audio = radio(total) * (0.45 if voices else 1)
    for at, line in voices:
        lay(audio, at, spoken(line), 1.0)
    for at, sfx, level, rate in cues:
        lay(audio, at, sound(sfx, rate), level)
    audio = np.tanh(filtered(audio, 90, 6500) * 1.5)
    track = os.path.join(FRAMES, name + '.wav')
    with wave.open(track, 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((audio / np.abs(audio).max() * 0.85 * 32767).astype('<i2').tobytes())
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + '.mp4')
    out = subprocess.Popen([FFMPEG, '-y', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-i', track,
                            '-c:v', 'libx264', '-profile:v', 'high', '-level', '4.0', '-preset', 'medium', '-b:v', '4000k', '-maxrate', '6000k', '-bufsize', '9000k', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-pix_fmt', 'yuv420p', '-g', '50',
                            '-c:a', 'aac', '-b:a', '128k', '-movflags', '+faststart', '-shortest', path], stdin=subprocess.PIPE)
    t = 0.0
    for seconds, source, caption, d0, d1 in scenes:
        pictures = shots(source) if isinstance(source, str) else None
        n = round(seconds * FPS)
        for i in range(n):
            k = i / n
            words = caption(i / FPS) if callable(caption) else caption
            im = (pictures[min(int(i / FPS * RATE), len(pictures) - 1)] if pictures else source).copy()
            now = t + i / FPS
            s = int(clock[1] + now)
            stamp = f'{clock[0]}  {s // 3600 % 24:02d}:{s // 60 % 60:02d}:{s % 60:02d}'
            damage = d0 + (d1 - d0) * k + (0.9 if i < 4 else 0)  # every cut tears the picture
            out.stdin.write(tape_look(im, now, stamp, words, damage).tobytes())
        t += seconds
    out.stdin.close()
    if out.wait():
        raise SystemExit('ffmpeg failed')
    print(name, f'{total:.1f} s', os.path.getsize(path) // 1024, 'KB', flush=True)


def parts(line):
    """Short subtitles with at most two rows, cut at the end of a sentence where possible. Each stays as long as its share of the letters."""
    pages = []
    for sentence in re.split(r'(?<=[.?!])\s+', line['text']):
        rows = textwrap.wrap(sentence, 46)
        blocks = [rows[i:i + 2] for i in range(0, len(rows), 2)]
        joined = textwrap.wrap(' '.join(pages[-1] + rows), 46) if pages else []
        if joined and len(blocks) == 1 and len(joined) <= 2:
            pages[-1] = joined
        else:
            pages += blocks
    pages = ['\n'.join(p) for p in pages]
    ends = np.cumsum([len(p) + 6 for p in pages]) / sum(len(p) + 6 for p in pages) * line['seconds']
    return lambda t: pages[min(int(np.searchsorted(ends, t)), len(pages) - 1)] if t < line['seconds'] + 0.3 else ''


def film(name, first, last, ids, clock, damage, extra=()):
    """A title card, one shot for each spoken line, and a last card."""
    scenes, voices, t = [(3.2, card(*first), '', 0.3, damage)], [], 3.2
    for k, i in enumerate(ids):
        seconds = LINES[i]['seconds'] + 0.8
        scenes.append((seconds, i, parts(LINES[i]), damage, damage + 0.10 + (0.35 if k == len(ids) - 1 else 0)))
        voices.append((t + 0.3, i))
        t += seconds
    cues = [(0.2, 'ding', 0.4, 0.8)] + [(voices[k][0] + at, sfx, level, rate) for k, at, sfx, level, rate in extra]
    if last:
        scenes.append((3.0, card(*last), '', 0.3, 1.0))
    write(name, scenes, clock, cues, voices)


def tape(which):
    if which == '1':
        film('VHS_Chapter1', ('MIDNIGHT BOOTH', 'TRAINING FILM FOR THE NIGHT CLERK\nChapter 1: The Ticket Atrium'), ('HAVE A GOOD NIGHT', 'The last clerk has not come home yet.'),
             ['tape1_a', 'tape1_b', 'tape1_c', 'tape1_d'], ('14 AUG 1998', 23 * 3600 + 51 * 60), 0.06, [(1, 3.0, 'giggle', 0.3, 0.8), (2, 4.0, 'crack', 0.8, 1.0)])
    elif which == '2':
        film('VHS_Chapter2', ('FOUNDRY LOG', 'DAY 200, FOREMAN ONLY\nChapter 2: The Toy & Mascot Foundry'), None,
             ['tape2_a', 'tape2_b', 'tape2_c'], ('02 SEP 1998', 1 * 3600 + 12 * 60), 0.12, [(2, 4.0, 'crack', 0.9, 1.0)])
    elif which == '3':
        film('VHS_Chapter3', ('SUB-LEVEL REPORT', 'RESTRICTED: LEVEL C\nChapter 3: The Deep Sub-Levels'), ('NO SIGNAL', 'Recording ends here.'),
             ['tape3_a', 'tape3_b', 'tape3_c'], ('19 SEP 1998', 2 * 3600 + 40 * 60), 0.16, [(2, 1.5, 'heart', 0.8, 1), (2, 2.6, 'heart', 0.9, 1), (2, 4.2, 'mimic_scream', 0.7, 0.8)])
    elif which == '4':
        film('VHS_Chapter4', ('PRIVATE RECORD', 'PROPERTY OF THE DIRECTOR\nChapter 4: The Overseer\'s Control Sector'), None,
             ['tape4_a', 'tape4_b', 'tape4_c'], ('31 OCT 1998', 0), 0.10, [(1, 5.0, 'slam', 0.6, 0.8)])
    elif which == '5':
        film('VHS_Chapter5', ('SUBJECT ZERO', 'THE FIRST TAPE IN THE ARCHIVE\nChapter 5: The Prototype Core'), ('...', 'He is listening.'),
             ['tape5_a', 'tape5_b', 'tape5_c'], ('01 JAN 1961', 4 * 3600 + 4 * 60), 0.24, [(1, 2.5, 'mimic_reveal', 0.7, 0.7), (0, 1.0, 'giggle', 0.3, 0.6)])
    else:
        film('VHS_Tape', ('...', 'FOR MY WIFE'), ('...', 'THE ONE WITH THE CLEAN UNIFORM\nIS NOT STAFF.'),
             ['secret_a', 'secret_b', 'secret_c', 'secret_d'], ('02 NOV 1998', 3 * 3600 + 7 * 60), 0.22,
             [(0, 0.0, 'breath_player', 0.8, 1), (1, 0.5, 'heart', 0.8, 1), (1, 1.5, 'heart', 0.8, 1), (2, 0.5, 'heart', 0.9, 1), (3, 0.2, 'mimic_reveal', 1.0, 1), (3, 2.2, 'mimic_scream', 1.1, 1)])


if __name__ == '__main__':
    for which in sys.argv[4:] or ('1', '2', '3', '4', '5', 'secret'):
        tape(which)
