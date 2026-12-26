"""Turns the pictures from ArtStudio.FilmTapes into two old VHS recordings.
Usage: python make_vhs.py FRAMES_DIR FFMPEG OUTPUT_DIR

1280x720, 25 frames per second, H.264 and AAC, which every Android phone can decode.
The picture gets soft chroma, scan lines, tracking errors, static and a camera clock from 1998.
Needs numpy and pillow. The sounds come from Assets/Audio/SFX and from a synthesized radio.
"""
import os
import subprocess
import sys
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FRAMES, FFMPEG, OUT = sys.argv[1:4]
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SFX = os.path.join(ROOT, 'Assets', 'Audio', 'SFX')
FONTS = os.path.join(ROOT, 'Assets', 'Resources', 'UI')
W, H, FPS, RATE, SR = 1280, 720, 25, 8, 44100
rng = np.random.default_rng(1998)


def font(size, name='consolab.ttf'):
    return ImageFont.truetype(os.path.join(os.environ['WINDIR'], 'Fonts', name), size)


OSD, CAPTION, TITLE = font(38), font(34, 'arialbd.ttf'), font(76, 'impact.ttf')
NOISE = rng.normal(0, 1, (H + 200, W + 400)).astype(np.float32)
SOFT = np.asarray(Image.fromarray((np.clip(rng.normal(128, 60, (90, 320)), 0, 255)).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255 - 0.5


def text(draw, at, words, f, fill=(235, 235, 225), anchor='la'):
    draw.multiline_text((at[0] + 3, at[1] + 3), words, font=f, fill=(0, 0, 0), anchor=anchor, align='center')
    draw.multiline_text(at, words, font=f, fill=fill, anchor=anchor, align='center')


def card(lines, sub):
    im = Image.new('RGB', (W, H), (16, 24, 74))
    d = ImageDraw.Draw(im)
    text(d, (W // 2, 270), lines, TITLE, (240, 214, 120), 'mm')
    text(d, (W // 2, 450), sub, CAPTION, anchor='mm')
    return im


def tape_look(im, t, clock, caption, damage):
    """damage: 0 is a good tape, 1 is almost unreadable."""
    d = ImageDraw.Draw(im)
    if clock:
        text(d, (60, 48), 'PLAY \u25ba', OSD)
        text(d, (60, H - 96), clock, OSD)
    if caption:
        text(d, (W // 2, H - 150), caption, CAPTION, (240, 225, 120), 'mm')
    y = np.asarray(im.convert('YCbCr'), np.float32)
    luma = np.asarray(im.convert('L').resize((520, H), Image.BILINEAR).resize((W, H), Image.BICUBIC), np.float32)
    chroma = np.asarray(im.convert('YCbCr').resize((110, 240), Image.BILINEAR).resize((W, H), Image.BICUBIC), np.float32)
    luma = luma * 1.35 + 12
    cb, cr = np.roll(chroma[..., 1], 9, 1) - 128, np.roll(chroma[..., 2], 13, 1) - 128
    # Lines slide sideways: a slow wobble, the head switch at the bottom and tracking bands
    rows = np.arange(H)
    shift = 1.6 * np.sin(rows / 47 + t * 5) + rng.normal(0, 0.5 + 2.5 * damage, H)
    shift[-22:] += np.linspace(6, 60, 22) + rng.normal(0, 9, 22)
    static = np.zeros(H, np.float32)
    for speed, height, power in ((83, 26, 0.35 + damage), (-131, 60, damage * 1.6)):
        at = (t * speed + 300) % (H + 200) - 100
        band = np.exp(-((rows - at) / height) ** 2)
        shift += band * 34 * power * np.sin(rows / 3 + t * 40)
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


def write(name, scenes, clock, cues):
    """scenes: (seconds, pictures or one card, caption, damage at the start, damage at the end)."""
    total = sum(s[0] for s in scenes)
    audio = radio(total)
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
                            '-c:v', 'libx264', '-profile:v', 'main', '-level', '3.1', '-preset', 'veryfast', '-b:v', '3500k', '-maxrate', '4500k', '-bufsize', '7000k', '-pix_fmt', 'yuv420p', '-g', '50',
                            '-c:a', 'aac', '-b:a', '128k', '-movflags', '+faststart', '-shortest', path], stdin=subprocess.PIPE)
    t = 0.0
    for seconds, source, caption, d0, d1 in scenes:
        pictures = shots(source) if isinstance(source, str) else None
        n = round(seconds * FPS)
        for i in range(n):
            k = i / n
            im = (pictures[min(int(i / FPS * RATE), len(pictures) - 1)] if pictures else source).copy()
            now = t + i / FPS
            s = int(clock[1] + now)
            stamp = f'{clock[0]}  {s // 3600 % 24:02d}:{s // 60 % 60:02d}:{s % 60:02d}'
            damage = d0 + (d1 - d0) * k + (0.9 if i < 4 else 0)  # every cut tears the picture
            out.stdin.write(tape_look(im, now, stamp, caption, damage).tobytes())
        t += seconds
    out.stdin.close()
    if out.wait():
        raise SystemExit('ffmpeg failed')
    print(name, f'{total:.1f} s', os.path.getsize(path) // 1024, 'KB', flush=True)


def intro():
    write('VHS_Intro', [
        (4.0, card('TAMAN MASKOT', 'PANDUAN PETUGAS MALAM\nKaset 1 dari 1'), '', 0.25, 0.05),
        (5.0, 'intro1', 'Selamat datang, petugas baru.\nShift Anda dimulai pukul 00:00.', 0.05, 0.08),
        (5.0, 'intro2', 'Tugas malam ini: tarik tiga tuas daya.\nJangan berlari. Ia mendengar.', 0.08, 0.10),
        (5.0, 'intro3', 'Manekin petugas hanya pajangan.\nJika menoleh, JANGAN berpaling.', 0.08, 0.30),
        (4.0, 'intro4', 'Dengar langkah kaki? Masuk ke loker.\nTunggu sampai sunyi.', 0.10, 0.15),
        (3.0, card('SELAMAT BEKERJA', 'Petugas sebelumnya belum pulang.'), '', 0.2, 1.0),
    ], ('14 AGU 1998', 23 * 3600 + 51 * 60), [(0.2, 'ding', 0.5, 0.8), (13.9, 'giggle', 0.35, 0.8), (17.4, 'crack', 0.9, 1.0), (19.4, 'heart', 0.7, 1), (20.4, 'heart', 0.7, 1), (21.4, 'heart', 0.7, 1), (23.6, 'mimic_reveal', 0.6, 0.8)])


def tape():
    write('VHS_Tape', [
        (5.0, 'tape1', 'Rekaman ini untuk istriku.\nMereka bilang patungnya cuma lima.', 0.15, 0.20),
        (4.0, 'tape2', 'Aku menghitung enam.', 0.15, 0.20),
        (3.0, 'tape3', 'Tadi ia tidak di situ.', 0.25, 0.35),
        (2.4, 'tape4', '', 0.30, 0.45),
        (1.4, 'tape5', '', 0.40, 0.95),
        (4.2, card('...', 'Yang seragamnya rapi,\nBUKAN petugas.'), '', 0.9, 1.1),
    ], ('02 NOV 1998', 3 * 3600 + 7 * 60), [(0, 'breath_player', 0.8, 1), (2.9, 'breath_player', 0.8, 1.05), (0.4, 'mstep1', 0.6, 1), (1.3, 'mstep2', 0.6, 1), (2.2, 'mstep3', 0.6, 1), (3.1, 'mstep4', 0.6, 1), (4.0, 'mstep1', 0.6, 1),
                                                    (7.0, 'heart', 0.8, 1), (8.0, 'heart', 0.8, 1), (9.0, 'heart', 0.9, 1), (9.8, 'heart', 0.9, 1), (10.5, 'heart', 1.0, 1), (12.0, 'mimic_reveal', 1.0, 1), (14.4, 'mimic_scream', 1.2, 1), (15.7, 'slam', 0.9, 1)])


if __name__ == '__main__':
    for name in sys.argv[4:] or ('intro', 'tape'):
        {'intro': intro, 'tape': tape}[name]()
