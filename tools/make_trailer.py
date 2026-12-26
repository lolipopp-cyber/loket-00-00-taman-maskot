"""Cuts the trailer from the pictures of ArtStudio.FilmTrailer and adds music and sound.
Usage: python make_trailer.py FRAMES_DIR FFMPEG OUTPUT.mp4 PREVIEW.gif

1280x720, 24 frames per second, H.264 and AAC. Needs numpy and pillow.
Everything that is seen and heard comes from the game itself.
"""
import os
import subprocess
import sys
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

FRAMES, FFMPEG, OUT, GIF = sys.argv[1:5]
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
AUDIO = os.path.join(ROOT, 'Assets', 'Audio')
W, H, FPS, SR = 1280, 720, 24, 44100
FONTS = os.path.join(ROOT, 'Assets', 'Resources', 'UI')
BEBAS = os.path.join(FONTS, 'Title.ttf')
ELITE = os.path.join(FONTS, 'Body.ttf')
BONE, RED = (226, 214, 190), (196, 26, 18)


def words(im, y, text, font, size, fill, spacing=0):
    f = ImageFont.truetype(font, size)
    d = ImageDraw.Draw(im)
    width = sum(d.textlength(c, font=f) + spacing for c in text) - spacing
    x = (W - width) / 2
    for c in text:
        d.text((x + 3, y + 4), c, font=f, fill=(0, 0, 0), anchor='lm')
        d.text((x, y), c, font=f, fill=fill, anchor='lm')
        x += d.textlength(c, font=f) + spacing


def slate(text, color=BONE):
    im = Image.new('RGB', (W, H), (0, 0, 0))
    words(im, H // 2, text, BEBAS, 92, color, 9)
    return im


def warning():
    im = Image.new('RGB', (W, H), (0, 0, 0))
    words(im, 320, 'PERINGATAN', BEBAS, 72, RED, 8)
    words(im, 405, 'Cahaya berkedip dan suara keras.', ELITE, 34, BONE)
    return im


def ending():
    folder = os.path.join(FRAMES, 'lobby')
    back = Image.open(os.path.join(folder, sorted(os.listdir(folder))[0])).convert('RGB').resize((W, H))
    im = ImageEnhance.Brightness(back.filter(ImageFilter.GaussianBlur(9))).enhance(0.38)
    words(im, 235, 'LOKET 00:00', BEBAS, 170, RED, 10)
    words(im, 350, 'TAMAN MASKOT', BEBAS, 74, BONE, 16)
    words(im, 465, 'Gratis untuk Android dan Windows', ELITE, 36, BONE)
    words(im, 545, 'github.com/lolipopp-cyber/loket-00-00-taman-maskot', ELITE, 29, (214, 170, 96))
    return im


# (name, seconds, picture or None for a filmed shot, sounds: (second, name, level, speed))
STEPS = lambda first, gap, n, kind='step', level=0.55: [(first + i * gap, kind + str(i % 4 + 1), level, 1) for i in range(n)]
CUT = [
    ('warning', 2.0, warning(), []),
    ('vhs', 4.0, 'vhs', []),
    ('lobby', 5.0, None, STEPS(0.3, 0.58, 8) + [(2.4, 'giggle', 0.30, 0.8)]),
    ('s1', 1.3, slate('JANGAN MEMBELAKANGINYA'), [(0, 'slam', 0.5, 0.8)]),
    ('dummy', 5.4, None, [(2.2, 'step2', 0.35, 0.8), (2.6, 'step4', 0.4, 0.8), (3.45, 'mimic_bite', 0.30, 0.6), (4.35, 'crack', 1.0, 1), (4.6, 'heart', 0.7, 1)]),
    ('s2', 1.3, slate('IA MENDENGAR LANGKAHMU'), [(0, 'slam', 0.5, 0.8)]),
    ('factory', 4.4, None, STEPS(0.2, 0.55, 7) + [(0.6, 'drag', 0.35, 1), (1.7, 'drag', 0.45, 1), (2.8, 'drag', 0.6, 1), (3.6, 'heart', 0.8, 1)]),
    ('bubu_chase', 2.1, None, [(0, 'toa', 0.9, 1), (1.45, 'scream', 0.7, 1)] + STEPS(0.1, 0.28, 7, level=0.6)),
    ('s3', 1.3, slate('TARIK 3 TUAS. LALU LARI.', RED), [(0, 'slam', 0.7, 0.8), (0.6, 'breath_player', 0.35, 1)]),
    ('lever', 3.6, None, STEPS(0.2, 0.5, 2, 'mstep') + [(1.1, 'lever', 1.0, 1), (1.5, 'spark', 0.7, 1), (1.6, 'alarm', 0.42, 1), (2.6, 'heart', 0.8, 1)]),
    ('reveal', 2.7, None, [(0.1, 'mimic_reveal', 1.1, 1), (2.3, 'mimic_scream', 0.9, 1)]),
    ('run', 2.9, None, STEPS(0.05, 0.27, 10, 'mstep') + [(0.4, 'breath_player', 0.5, 1.1), (0, 'alarm', 0.30, 1)]),
    ('look_back', 1.7, None, STEPS(0.05, 0.25, 6, 'mstep') + [(0.2, 'mimic_scream', 0.7, 1.05), (1.2, 'slam', 0.7, 1)]),
    ('gate', 2.5, None, STEPS(0.05, 0.36, 6, 'mstep') + [(0, 'alarm', 0.30, 1), (1.7, 'slam', 0.8, 1)]),
    ('ramp', 2.1, None, STEPS(0.05, 0.25, 8, 'mstep') + [(0.2, 'breath_player', 0.6, 1.15), (0.5, 'growl', 0.7, 1.1)]),
    ('door', 2.7, None, STEPS(0.0, 0.22, 5, 'mstep', 0.8) + [(1.25, 'slam', 1.2, 1), (2.2, 'slam', 0.7, 1.1)]),
    ('dark', 1.1, slate(''), [(0.1, 'heart', 0.9, 1)]),
    ('caught', 3.8, None, [(0, 'mimic_bite', 1.6, 1), (1.3, 'heart', 0.6, 0.9), (2.4, 'heart', 0.5, 0.85)]),
    ('end', 5.0, ending(), [(0, 'slam', 0.6, 0.7), (2.6, 'giggle', 0.30, 0.8)]),
]


def sound(path, rate=1.0):
    raw = subprocess.run([FFMPEG, '-v', 'error', '-i', path, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.float32).astype(np.float64)
    return x if rate == 1 else np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)


def lay(base, at, x, level):
    i = int(at * SR)
    x = x[:max(0, len(base) - i)]
    base[i:i + len(x)] += x * level


def fade(x, a, b):
    x = x.copy()
    x[:int(a * SR)] *= np.linspace(0, 1, int(a * SR))
    x[-int(b * SR):] *= np.linspace(1, 0, int(b * SR))
    return x


def music(name, seconds, skip=0.0):
    x = sound(os.path.join(AUDIO, 'Music', name + '.ogg'))
    x = np.tile(x, int((seconds + skip) * SR / len(x)) + 1)
    return x[int(skip * SR):int((skip + seconds) * SR)]


def soundtrack(start, total):
    out = np.zeros(int(total * SR))
    cache = {}
    end = lambda n: start[n] + next(s for name, s, *_ in CUT if name == n)
    lay(out, start['vhs'], fade(sound(os.path.join(FRAMES, 'vhs.wav')), 0.05, 0.1), 0.6)
    lay(out, start['lobby'], fade(music('music_game', start['bubu_chase'] - start['lobby']), 0.8, 0.1), 0.75)
    lay(out, start['bubu_chase'], fade(music('music_chase', 2.1), 0.02, 0.05), 0.65)
    lay(out, start['s3'], fade(music('music_game', start['run'] - start['s3'], 20), 0.2, 0.2), 0.6)
    lay(out, start['run'], fade(music('music_chase', start['dark'] - start['run']), 0.02, 0.25), 0.7)
    lay(out, start['end'], fade(music('music_menu', 5.0), 0.4, 1.4), 0.7)
    for name, seconds, _, cues in CUT:
        for at, sfx, level, rate in cues:
            key = (sfx, rate)
            if key not in cache:
                cache[key] = sound(os.path.join(AUDIO, 'SFX', sfx + '.wav'), rate)
            # A siren ends with its shot. Everything else may ring on.
            x = cache[key]
            if sfx == 'alarm':
                x = fade(x[:int((seconds - at) * SR)], 0.02, 0.05)
            lay(out, start[name] + at, x, level)
    # The silence before the jumpscare makes the jumpscare.
    a, b = int(start['dark'] * SR), int(start['caught'] * SR)
    out[a:b] *= 0.55
    out = np.tanh(out * 1.15)
    return out / np.abs(out).max() * 0.94


def pictures(name, seconds, source):
    n = round(seconds * FPS)
    if isinstance(source, Image.Image):
        for i in range(n):
            t = i / FPS
            k = min(1, t / 0.25, (seconds - t) / 0.2)
            yield ImageEnhance.Brightness(source).enhance(max(0, k))
        return
    folder = os.path.join(FRAMES, name)
    files = sorted(f for f in os.listdir(folder) if f.endswith('.jpg'))
    if len(files) < n:
        raise SystemExit(f'{name}: {len(files)} pictures, {n} needed')
    for f in files[:n]:
        yield Image.open(os.path.join(folder, f)).convert('RGB').resize((W, H), Image.LANCZOS)


def main():
    # Four seconds of the tape from the game
    folder = os.path.join(FRAMES, 'vhs')
    os.makedirs(folder, exist_ok=True)
    tape = os.path.join(ROOT, 'Assets', 'StreamingAssets', 'VHS_Intro.mp4')
    subprocess.run([FFMPEG, '-y', '-v', 'error', '-ss', '4.4', '-t', '4.2', '-i', tape, '-r', str(FPS), '-q:v', '2', os.path.join(folder, '%04d.jpg')], check=True)
    subprocess.run([FFMPEG, '-y', '-v', 'error', '-ss', '4.4', '-t', '4', '-i', tape, '-ac', '1', '-ar', str(SR), os.path.join(FRAMES, 'vhs.wav')], check=True)
    start, total = {}, 0.0
    for name, seconds, *_ in CUT:
        start[name] = total
        total += round(seconds * FPS) / FPS
    track = soundtrack(start, total)
    path = os.path.join(FRAMES, 'track.wav')
    with wave.open(path, 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((track * 32767).astype('<i2').tobytes())
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    video = subprocess.Popen([FFMPEG, '-y', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-', '-i', path,
                              '-c:v', 'libx264', '-profile:v', 'high', '-preset', 'medium', '-crf', '21', '-maxrate', '7000k', '-bufsize', '12000k', '-pix_fmt', 'yuv420p',
                              '-c:a', 'aac', '-b:a', '160k', '-ac', '2', '-movflags', '+faststart', '-shortest', OUT], stdin=subprocess.PIPE)
    for name, seconds, source, _ in CUT:
        for im in pictures(name, seconds, source):
            video.stdin.write(im.tobytes())
    video.stdin.close()
    if video.wait():
        raise SystemExit('ffmpeg failed')
    # GitHub shows a GIF in the README, but no video file.
    parts = [(start['lobby'] + 2.4, 1.8), (start['dummy'] + 2.9, 1.8), (start['reveal'] + 0.5, 1.9), (start['look_back'], 1.6)]
    cut = ''.join(f'[0:v]trim={a:.2f}:{a + d:.2f},setpts=PTS-STARTPTS[v{i}];' for i, (a, d) in enumerate(parts))
    cut += ''.join(f'[v{i}]' for i in range(len(parts))) + f'concat=n={len(parts)}:v=1,fps=10,scale=560:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=96[p];[b][p]paletteuse=dither=bayer:bayer_scale=4'
    subprocess.run([FFMPEG, '-y', '-v', 'error', '-i', OUT, '-filter_complex', cut, GIF], check=True)
    print(f'{total:.1f} s, {os.path.getsize(OUT) / 1e6:.1f} MB, GIF {os.path.getsize(GIF) / 1e6:.1f} MB')
    print(' '.join(f'{n}={t:.1f}' for n, t in start.items()))


main()
