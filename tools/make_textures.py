"""Paints the tileable PBR textures, posters and HUD art. Needs numpy and pillow.

python tools/make_textures.py [world] [posters FACE.png] [ui] [caught]
World files: NAME_albedo.png, NAME_normal.png, NAME_mask.png (metallic in red, smoothness in alpha).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets')
WORLD, UI = os.path.join(ROOT, 'Textures', 'World'), os.path.join(ROOT, 'Resources', 'UI')


def fbm(n, scale, seed, slope=1.9):
    """Tileable cloud noise, 0..1. scale is the number of large features across the image."""
    rng = np.random.default_rng(seed)
    k = np.hypot(*np.meshgrid(np.fft.fftfreq(n) * n, np.fft.rfftfreq(n) * n, indexing='ij'))
    amp = np.where(k < scale * 0.5, 0, 1) / np.maximum(k, 1) ** slope
    phase = np.exp(2j * np.pi * rng.random(k.shape))
    x = np.fft.irfft2(amp * phase, (n, n))
    x = (x - x.mean()) / x.std()
    return np.clip(x * 0.2 + 0.5, 0, 1).astype(np.float32)


def step(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ridge(n, scale, seed, width, slope=2.2):
    """Thin crack lines."""
    return np.exp(-((fbm(n, scale, seed, slope) - 0.5) / width) ** 2)


def col(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def save(name, albedo, height, smooth, metal, strength, folder=WORLD):
    os.makedirs(folder, exist_ok=True)
    n = height.shape[0]
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength * n / 1024
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength * n / 1024
    normal = np.stack([-dx, dy, np.ones_like(dx)], -1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    # Creases are darker
    low = np.asarray(Image.fromarray((np.clip(height, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(n / 170)), np.float32) / 255
    albedo = albedo * np.clip(1 - (low - height) * 2.2, 0.35, 1.12)[..., None]
    out = lambda a: (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(out(albedo)).save(os.path.join(folder, name + '_albedo.png'))
    Image.fromarray(out(normal * 0.5 + 0.5)).save(os.path.join(folder, name + '_normal.png'))
    m = np.zeros((n, n, 4), np.float32)
    m[..., :3] = metal[..., None]
    m[..., 3] = smooth
    Image.fromarray(out(m), 'RGBA').save(os.path.join(folder, name + '_mask.png'))
    print(name)


def tiles(n, count, gap, seed):
    """Returns grout (1 in the gap), a random value per tile, and the distance to the tile edge."""
    y, x = np.mgrid[0:n, 0:n] / n * count
    rng = np.random.default_rng(seed)
    value = rng.random((count, count))[y.astype(int) % count, x.astype(int) % count]
    edge = np.minimum(np.minimum(x % 1, 1 - x % 1), np.minimum(y % 1, 1 - y % 1))
    return 1 - step(edge, gap * 0.5, gap), value.astype(np.float32), edge


def drips(n, seed, count, top=0.0):
    """Water marks that run down from the top."""
    rng = np.random.default_rng(seed)
    out = np.zeros((n, n), np.float32)
    x = np.arange(n) / n
    y = (np.arange(n) / n)[:, None]
    wobble = (fbm(n, 6, seed + 1) - 0.5) * 0.05
    for _ in range(count):
        c, w, l = rng.random(), rng.uniform(0.004, 0.035), rng.uniform(0.15, 0.95)
        d = np.abs((x[None] + wobble - c + 0.5) % 1 - 0.5)
        out = np.maximum(out, np.exp(-(d / w) ** 2) * step(-(y - top), -l, -l * 0.3) * (y >= top) * rng.uniform(0.4, 1))
    return out


def wall(n=2048):
    """Covers 4 x 3 metres: painted plaster above, cracked tiles below, damp everywhere."""
    v = 1 - (np.arange(n) / n)[:, None] * np.ones((1, n), np.float32)  # 1 at the ceiling
    v = v.astype(np.float32)
    big, mid, fine = fbm(n, 3, 1), fbm(n, 12, 2, 1.5), fbm(n, 90, 3, 1.0)
    crack = ridge(n, 4, 5, 0.007) * step(fbm(n, 3, 6), 0.46, 0.60)
    plaster = mix(col('8b887c'), col('5f5c52'), mid)
    paint = mix(col('b9bba8'), col('9a9c88'), big)
    peel = step(fbm(n, 7, 8, 1.7) + (fine - 0.5) * 0.12, 0.555, 0.565)
    albedo = mix(paint, plaster, peel)
    height = 0.62 - peel * 0.10 + (mid - 0.5) * 0.10 + (fine - 0.5) * (0.04 + 0.10 * peel)
    smooth = 0.34 - 0.20 * peel + (big - 0.5) * 0.2
    # Tiles up to 1.2 m. The image is 3 m high, so the tile grid is stretched to stay square.
    y, x = np.mgrid[0:n, 0:n] / n
    ty, tx = (1 - y) * 3 / 0.2, x * 4 / 0.2
    rng = np.random.default_rng(11)
    pick = rng.random((16, 20))[np.minimum(ty.astype(int), 15), tx.astype(int) % 20]
    edge = np.minimum(np.minimum(tx % 1, 1 - tx % 1), np.minimum(ty % 1, 1 - ty % 1))
    grout = 1 - step(edge, 0.02, 0.05)
    area = (v < 0.4).astype(np.float32)
    lost = ((pick < 0.09) * area).astype(np.float32)
    chip = step(fbm(n, 24, 12, 1.4) + (0.10 - np.minimum(edge, 0.10)) * 2.2, 0.72, 0.75) * area
    tile = mix(col('7f8b80'), col('55645b'), (pick * 0.8 + big * 0.3).astype(np.float32))
    tile = mix(tile, col('2a2a24'), grout)
    tile = mix(tile, col('6d675b') * 0.8, np.maximum(lost, chip))
    tc = ridge(n, 6, 14, 0.006) * step(fbm(n, 4, 15), 0.48, 0.58)
    albedo = mix(albedo, tile, area)
    height = np.where(area > 0, 0.72 - grout * 0.20 - np.maximum(lost, chip) * 0.26 + (pick - 0.5) * 0.04 + (fine - 0.5) * 0.10 * np.maximum(lost, chip), height)
    smooth = np.where(area > 0, 0.72 - grout * 0.5 - np.maximum(lost, chip) * 0.55 - big * 0.2, smooth)
    crack = np.where(area > 0, tc, crack)
    rail = np.exp(-((v - 0.405) / 0.010) ** 2)
    albedo = mix(albedo, col('35241a'), step(rail, 0.35, 0.6))
    height = height + rail * 0.25
    # Damp, mould and rust
    wet = np.clip(drips(n, 21, 26) * 0.85 + step(fbm(n, 4, 22), 0.55, 0.75) * step(v, 0.55, 1.0), 0, 1)
    albedo = mix(albedo, albedo * col('5a4a34'), wet * 0.85)
    smooth = smooth + wet * 0.28
    mould = step(fbm(n, 9, 23, 1.4) + (0.30 - v) * 0.55 + step(v, 0.90, 1.0) * 0.18, 0.60, 1.05)
    albedo = mix(albedo, col('1c2016'), mould * 0.75)
    rust = drips(n, 25, 7, 0.02) * step(fbm(n, 16, 26), 0.42, 0.62)
    albedo = mix(albedo, col('4a2110'), rust * 0.75)
    albedo = mix(albedo, col('0c0b09'), np.clip(crack, 0, 1) * 0.9)
    albedo *= (0.55 + 0.45 * step(np.minimum(v, 1 - v), 0.0, 0.10))[..., None]
    save('wall', albedo, height - crack * 0.35, np.clip(smooth - mould * 0.3 - crack * 0.3, 0.04, 0.85), np.zeros_like(height), 9)


def floor(n=2048):
    grout, pick, edge = tiles(n, 8, 0.028, 31)
    big, mid, fine = fbm(n, 3, 32), fbm(n, 14, 33, 1.5), fbm(n, 90, 34, 1.0)
    base = mix(col('8a8478'), col('5c574d'), np.clip(pick * 0.8 + mid * 0.4 - 0.1, 0, 1))
    check = ((np.mgrid[0:n, 0:n] * 8 // n).sum(0) % 2).astype(np.float32)
    base = mix(base, base * col('6e6a66'), check * 0.75)
    lost = (pick < 0.07).astype(np.float32)
    chip = step(fbm(n, 20, 35, 1.4) + (0.09 - np.minimum(edge, 0.09)) * 2.0, 0.70, 0.73)
    bare = np.maximum(lost, chip)
    concrete = mix(col('4d4a42'), col('2f2c27'), mid)
    albedo = mix(mix(base, concrete, bare), col('191712'), grout)
    crack = ridge(n, 5, 36, 0.008) * step(fbm(n, 3, 37), 0.44, 0.58)
    height = 0.72 - grout * 0.24 - bare * 0.22 + (pick - 0.5) * 0.06 + (fine - 0.5) * (0.03 + 0.16 * bare) - crack * 0.30
    dirt = step(fbm(n, 6, 38, 1.6) + (0.12 - np.minimum(edge, 0.12)) * 0.9, 0.46, 0.92)
    albedo = mix(albedo, col('1b150e'), dirt * 0.65)
    wet = step(fbm(n, 3, 39, 2.3), 0.55, 0.66)
    albedo = albedo * (1 - 0.42 * wet)[..., None]
    old = step(fbm(n, 5, 40, 1.8), 0.86, 0.90)  # old dark red stains
    albedo = mix(albedo, col('240705'), old * 0.85)
    albedo = mix(albedo, col('080706'), np.clip(crack, 0, 1) * 0.9)
    height = np.where(wet > 0.6, np.maximum(height, 0.60), height)
    smooth = np.clip(0.42 - bare * 0.32 - grout * 0.3 - dirt * 0.22 + wet * 0.42 + old * 0.2 + (fine - 0.5) * 0.12, 0.03, 0.93)
    save('floor', albedo, height, smooth, np.zeros_like(height), 9)


def ceiling(n=1024):
    grout, pick, edge = tiles(n, 4, 0.02, 41)
    big, mid, fine = fbm(n, 3, 42), fbm(n, 14, 43, 1.5), fbm(n, 70, 44, 1.0)
    albedo = mix(col('77746a'), col('4d4a42'), np.clip(mid * 0.7 + pick * 0.3, 0, 1))
    ring = np.exp(-((fbm(n, 3, 45, 2.4) - 0.56) / 0.018) ** 2)
    stain = step(fbm(n, 3, 45, 2.4), 0.54, 0.62)
    albedo = mix(albedo, col('3f2c19'), np.clip(stain * 0.55 + ring * 0.6, 0, 0.9))
    albedo = mix(albedo, col('10120c'), step(fbm(n, 10, 46, 1.6), 0.52, 1.0) * 0.6)
    crack = ridge(n, 4, 47, 0.008) * step(fbm(n, 3, 48), 0.44, 0.58)
    lost = (pick < 0.10).astype(np.float32)
    albedo = mix(mix(albedo, col('0d0c0a'), np.maximum(grout, lost * 0.85)), col('0b0a08'), np.clip(crack, 0, 1) * 0.9)
    save('ceiling', albedo, 0.6 - grout * 0.25 - lost * 0.4 + (mid - 0.5) * 0.12 + (fine - 0.5) * 0.14 - crack * 0.3, np.clip(0.10 + stain * 0.08, 0, 1), np.zeros((n, n), np.float32), 8)


def rust(n=1024):
    big, mid, fine = fbm(n, 4, 51), fbm(n, 16, 52, 1.4), fbm(n, 80, 53, 0.9)
    r = step(big * 0.6 + mid * 0.5, 0.48, 0.58)
    albedo = mix(col('5d5e5b') * (0.75 + fine * 0.5)[..., None], mix(col('6b3015'), col('2c140b'), fine), r)
    albedo = mix(albedo, col('8a4a1e'), step(mid, 0.62, 0.75) * r * 0.6)
    save('rust', albedo, 0.5 + r * 0.10 + (fine - 0.5) * (0.06 + 0.3 * r) + (mid - 0.5) * 0.2 * r, np.clip(0.55 - r * 0.42 + (fine - 0.5) * 0.1, 0.05, 1), np.clip(0.85 - r * 0.85, 0, 1), 9)


def paint(n=1024):
    """Chipped enamel. It is near white, so each object can tint it."""
    big, mid, fine = fbm(n, 3, 61), fbm(n, 12, 62, 1.6), fbm(n, 80, 63, 0.9)
    chip = step(mid + (fine - 0.5) * 0.18, 0.76, 0.775)
    halo = step(mid + (fine - 0.5) * 0.18, 0.66, 0.77) - chip
    albedo = mix(col('c9c6ba') * (0.82 + big * 0.3)[..., None], col('7d4524'), np.clip(halo, 0, 1) * 0.7)
    albedo = mix(albedo, mix(col('4a2312'), col('24140d'), fine), chip)
    streak = drips(n, 64, 16)
    albedo = mix(albedo, albedo * col('4a3423'), streak * 0.75)
    grime = step(fbm(n, 6, 65, 1.6), 0.42, 0.90)
    albedo = mix(albedo, col('1c1712'), grime * 0.55)
    save('paint', albedo, 0.65 - chip * 0.16 + (fine - 0.5) * (0.03 + chip * 0.2), np.clip(0.55 - chip * 0.45 - grime * 0.25, 0.04, 1), chip * 0.15, 9)


def wood(n=1024):
    y, x = np.mgrid[0:n, 0:n] / n
    warp = fbm(n, 3, 71) * 0.6
    grain = 0.5 + 0.5 * np.sin((y * 34 + warp * 9 + (fbm(n, 24, 72, 1.3) - 0.5) * 2.2) * 2 * np.pi / 1.0)
    fine = np.asarray(Image.fromarray((fbm(n, 90, 73, 0.6) * 255).astype(np.uint8)).resize((n // 12, n)).resize((n, n)), np.float32) / 255
    plank = (y * 5) % 1
    gap = 1 - step(np.minimum(plank, 1 - plank), 0.01, 0.035)
    albedo = mix(col('6d4a2c'), col('38230f'), np.clip(grain * 0.5 + fine * 0.6, 0, 1).astype(np.float32))
    albedo = mix(albedo, col('15100b'), np.clip(step(fbm(n, 6, 74), 0.40, 0.95) * 0.8 + gap, 0, 1).astype(np.float32))
    save('wood', albedo, (0.6 + fine * 0.2 - gap * 0.35 - grain * 0.05).astype(np.float32), np.clip(0.38 - gap * 0.3 - fine * 0.15, 0, 1).astype(np.float32), np.zeros((n, n), np.float32), 8)


# ----------------------------------------------------------------- posters
def font(name, size):
    return ImageFont.truetype(os.path.join(UI, name + '.ttf'), size)


def torn(w, h, seed):
    """An alpha mask with ragged edges, missing corners and long tears."""
    n = 1024
    f = np.asarray(Image.fromarray((fbm(n, 6, seed, 1.5) * 255).astype(np.uint8)).resize((w, h)), np.float32) / 255
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    x, y = x / w, y / h
    rng = np.random.default_rng(seed)
    d = np.minimum(np.minimum(x, 1 - x) * w / h, np.minimum(y, 1 - y)) - 0.012 + (f - 0.5) * 0.05
    for _ in range(3):
        cx, cy, r = rng.choice([0.0, 1.0]), rng.uniform(0, 1.1), rng.uniform(0.04, 0.15)
        d = np.minimum(d, np.hypot((x - cx) * w / h, y - cy) - r + (f - 0.5) * 0.10)
    return d


def poster(face, big, small, paper, ink, seed, w=512, h=724):
    n = 1024
    im = Image.new('RGB', (w, h), paper)
    d = ImageDraw.Draw(im)
    if face:
        pic = Image.open(face).convert('RGB').resize((w - 60, w - 60))
        g = np.asarray(pic.convert('L'), np.float32) / 255
        g = np.clip((g - 0.04) * 2.6, 0, 1)[..., None]
        a, b = np.array(Image.new('RGB', (1, 1), ink).getpixel((0, 0)), np.float32), np.array(Image.new('RGB', (1, 1), paper).getpixel((0, 0)), np.float32)
        im.paste(Image.fromarray((a * 0.45 + (b - a * 0.45) * g).astype(np.uint8)), (30, 150))
    size = 200
    while d.textlength(big, font('Title', size)) > w - 50:
        size -= 4
    d.text((w / 2, 92), big, ink, font('Title', size), 'mm')
    d.multiline_text((w / 2, h - 68 if face else h / 2 + 40), small, ink, font('Body', 30), 'mm', align='center', spacing=8)
    d.rectangle((14, 14, w - 15, h - 15), outline=ink, width=4)
    a = np.asarray(im, np.float32) / 255
    r = lambda s, sl, sd: np.asarray(Image.fromarray((fbm(n, s, sd, sl) * 255).astype(np.uint8)).resize((w, h)), np.float32) / 255
    a = a * (0.62 + 0.42 * r(5, 1.8, seed + 1))[..., None]
    a = mix(a, a * col('5a3d1f'), step(r(3, 2.0, seed + 2), 0.46, 0.85) * 0.7)
    a = mix(a, col('1a0503'), step(r(4, 1.9, seed + 3), 0.84, 0.87) * 0.85)
    fold = np.exp(-((np.arange(h)[:, None] / h - 0.5) / 0.004) ** 2) + np.exp(-((np.arange(w)[None] / w - 0.5) / 0.005) ** 2)
    a = a * (1 - 0.35 * np.clip(fold, 0, 1))[..., None]
    t = torn(w, h, seed)
    a = mix(a, col('b9ad92'), 1 - step(t, 0.0, 0.014))  # the bare paper core at the tear
    return Image.fromarray((np.clip(np.dstack([a, step(t, -0.002, 0.002)]), 0, 1) * 255).astype(np.uint8), 'RGBA')


def posters(face):
    os.makedirs(WORLD, exist_ok=True)
    sheet = Image.new('RGBA', (1024, 1448), (0, 0, 0, 0))
    items = [(face, 'TAMAN MASKOT', 'Ia selalu mendengarmu', (196, 176, 128), (110, 16, 10), 201), (None, 'JANGAN\nBERISIK'.replace('\n', ' '), 'TOA mendengar\nlangkah kakimu.\n\nBerjalan pelan.\nJangan berlari.\nJangan menoleh.', (188, 180, 156), (24, 20, 18), 231),
             (face, 'HILANG', 'Penjaga loket, shift 100', (178, 170, 150), (18, 16, 16), 261), (None, 'LOKET TUTUP', 'Buka kembali pukul\n00:00\n\nAntrean nomor 365\nharap menunggu.', (150, 60, 44), (232, 214, 172), 291)]
    for i, item in enumerate(items):
        sheet.paste(poster(*item), (i % 2 * 512, i // 2 * 724))
    sheet.resize((1024, 1024), Image.LANCZOS).save(os.path.join(WORLD, 'posters.png'))
    # Cracked glass
    n = 512
    rng = np.random.default_rng(5)
    im = Image.new('L', (n, n), 0)
    d = ImageDraw.Draw(im)
    for hub in ((190, 210), (380, 400)):
        for i in range(17):
            a, p = rng.uniform(0, 6.28), np.array(hub, float)
            for _ in range(int(rng.integers(4, 13))):
                q = p + np.array([np.cos(a), np.sin(a)]) * rng.uniform(14, 40)
                d.line([tuple(p), tuple(q)], int(rng.integers(120, 255)), int(rng.integers(1, 3)))
                p, a = q, a + rng.uniform(-0.35, 0.35)
        d.polygon([(hub[0] + r * np.cos(t), hub[1] + r * np.sin(t)) for t, r in zip(np.linspace(0, 6.28, 9)[:-1], rng.uniform(8, 26, 8))], 255)
    c = np.asarray(im, np.float32) / 255
    dirt = step(fbm(n, 5, 6), 0.42, 0.75)
    rgb = mix(mix(np.ones((n, n, 3), np.float32) * col('26302e'), col('4a4433'), dirt), col('c9d6d2'), c)
    Image.fromarray((np.clip(np.dstack([rgb, np.clip(0.34 + dirt * 0.42 + c * 0.6, 0, 1)]), 0, 1) * 255).astype(np.uint8), 'RGBA').save(os.path.join(WORLD, 'glass.png'))
    print('posters')


# --------------------------------------------------------------------- HUD
def rgba(color, alpha):
    a = np.ones((*alpha.shape, 4), np.float32) * np.array([*color, 0], np.float32)
    a[..., 3] = np.clip(alpha, 0, 1)
    return Image.fromarray((a * 255 + 0.5).astype(np.uint8), 'RGBA')


def ui():
    n = 1024
    paper = col('d9cba6')
    # A worn plate with a thin scratched border. It is sliced at 48 pixels.
    w = 256
    noise, big = fbm(n, 60, 301, 1.0)[:w, :w], fbm(n, 9, 302, 1.6)[:w, :w]
    y, x = np.mgrid[0:w, 0:w].astype(np.float32)
    edge = np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, w - 1 - y)) + (noise - 0.5) * 3
    line = np.exp(-((edge - 9) / 1.3) ** 2) * step(big, 0.34, 0.52)
    thin = np.exp(-((edge - 16) / 0.9) ** 2) * 0.35 * step(big, 0.42, 0.60)
    body = step(edge, 1, 5) * (0.60 + 0.22 * big)
    ink = np.clip(line * 0.85 + thin, 0, 1)
    plate = np.dstack([mix(np.ones((w, w, 3), np.float32) * col('0c0a09') * (0.7 + noise * 0.9)[..., None], paper, ink), np.clip(np.maximum(body, ink), 0, 1)])
    Image.fromarray((np.clip(plate, 0, 1) * 255).astype(np.uint8), 'RGBA').save(os.path.join(UI, 'plate.png'))
    # A round button: scratched ring over smoked glass
    y, x = np.mgrid[0:w, 0:w].astype(np.float32) - (w - 1) / 2
    r = np.hypot(x, y) + (noise - 0.5) * 2.5
    ring = np.exp(-((r - 116) / 2.0) ** 2) * (0.35 + 0.65 * step(big, 0.36, 0.55)) + np.exp(-((r - 104) / 1.0) ** 2) * 0.30 * step(big, 0.45, 0.6)
    glass = step(-r, -122, -117) * (0.42 + 0.25 * np.clip(r / 120, 0, 1) ** 3 + (big - 0.5) * 0.2)
    button = np.dstack([mix(np.ones((w, w, 3), np.float32) * col('0d0a09'), paper, np.clip(ring, 0, 1)), np.clip(np.maximum(glass, ring), 0, 1)])
    Image.fromarray((np.clip(button, 0, 1) * 255).astype(np.uint8), 'RGBA').save(os.path.join(UI, 'round.png'))
    # A dry brush stroke for bars
    h, l = 48, 512
    f = np.asarray(Image.fromarray((fbm(n, 40, 311, 1.0) * 255).astype(np.uint8)).crop((0, 0, 60, 512)).resize((l, h)), np.float32) / 255
    y = np.abs(np.arange(h)[:, None] / (h - 1) - 0.5) * 2
    x = np.arange(l)[None] / (l - 1)
    rgba((1, 1, 1), step(-(y + (f - 0.5) * 0.9), -0.92, -0.68) * step(np.minimum(x, 1 - x) * 40 + (f - 0.5) * 2, 0.0, 0.8) * (0.70 + 0.3 * step(f, 0.35, 0.5))).save(os.path.join(UI, 'brush.png'))
    s = 1024
    # A dirty vignette
    y, x = np.mgrid[0:s // 2, 0:s].astype(np.float32)
    r = np.hypot((x / s - 0.5) * 1.75, (y / (s // 2) - 0.5) * 1.75)
    rgba((1, 1, 1), step(r + (fbm(s, 7, 331, 1.6)[:s // 2] - 0.5) * 0.4, 0.62, 1.25)).save(os.path.join(UI, 'vignette.png'))
    print('ui')


def caught():
    """Art of the caught screen: four gouges at the edges, the title in dried blood, a rusty line and soft smoke."""
    w, h, k = 1536, 768, 2
    noise = np.asarray(Image.fromarray((fbm(1024, 70, 341, 1.0) * 255).astype(np.uint8)).resize((w, w), Image.BICUBIC), np.float32)[:h] / 255
    rng = np.random.default_rng(21)
    cut, lip = Image.new('L', (w * k, h * k), 0), Image.new('L', (w * k, h * k), 0)
    # start, end, half width in pixels: two on the left, two on the right
    for a, b, width in (((-30, 70), (250, 560), 9), ((60, -30), (330, 400), 7), ((1575, 130), (1270, 640), 10), ((1500, -30), (1215, 470), 7)):
        a, b = np.array(a, float), np.array(b, float)
        side = np.array([-(b - a)[1], (b - a)[0]]) / np.hypot(*(b - a))
        t = np.linspace(0, 1, 90)
        drift = np.convolve(rng.normal(0, 1, 90 + 14), np.ones(15) / 15, 'valid') * 10
        middle = a + (b - a) * t[:, None] + side * (np.sin(t * np.pi) * 26 + drift)[:, None]
        half = width * np.sin(np.pi * np.clip(t, 0.02, 1) ** 0.75) ** 0.8 * (1 + np.convolve(rng.normal(0, 0.5, 94), np.ones(5) / 5, 'valid'))
        def shape(grow):
            r = np.maximum(half * grow, 0)[:, None] * side
            return [tuple(p * k) for p in np.vstack([middle + r, (middle - r)[::-1]])]
        ImageDraw.Draw(lip).polygon(shape(1.45), 255)
        ImageDraw.Draw(cut).polygon(shape(1.0), 255)
    cut, lip = (np.asarray(i.resize((w, h), Image.LANCZOS), np.float32) / 255 for i in (cut, lip))
    lip = np.clip(lip - cut, 0, 1) * step(noise, 0.38, 0.62)
    glow = np.asarray(Image.fromarray((cut * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9)), np.float32) / 255
    rgb = mix(mix(np.ones((h, w, 3), np.float32) * col('1a0202'), col('050101'), cut), col('8a6a5c'), lip)
    Image.fromarray((np.clip(np.dstack([rgb, np.maximum(np.maximum(cut * 0.96, lip * 0.75), glow * 0.55)]), 0, 1) * 255).astype(np.uint8), 'RGBA').save(os.path.join(UI, 'scratches.png'))

    # Title. The letters are worn away by noise and run a little at the bottom.
    w, h = 1536, 320
    font = ImageFont.truetype(os.path.join(UI, 'Title.ttf'), 210)
    im = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(im)
    word, gap = 'TERTANGKAP', 30
    x = (w - sum(font.getlength(c) for c in word) - gap * (len(word) - 1)) / 2
    top = (h - 210) / 2 - 18
    for c in word:
        d.text((x, top), c, 255, font)
        x += font.getlength(c) + gap
    base = np.asarray(im) > 128
    foot = np.nonzero(base.any(1))[0][-1]
    for _ in range(15):  # thin runs of blood
        c = rng.choice(np.nonzero(base[foot - 3])[0])
        length, r = rng.uniform(10, 48), rng.uniform(1.0, 2.4)
        d.polygon([(c - r * 1.8, foot - 6), (c + r * 1.8, foot - 6), (c + r, foot + length * 0.5), (c, foot + length), (c - r, foot + length * 0.5)], 255)
    fine, big = fbm(w, 190, 351, 0.9)[:h], fbm(w, 26, 352, 1.5)[:h]
    soft = np.asarray(im.filter(ImageFilter.GaussianBlur(2.2)), np.float32) / 255
    ink = step(soft + (fine - 0.5) * 0.42, 0.42, 0.56) * (1 - 0.75 * step(big * 0.6 + fine * 0.4, 0.60, 0.70))
    y = np.linspace(0, 1, h)[:, None]
    rgb = mix(np.ones((h, w, 3), np.float32) * col('a3120c'), col('4a0504'), np.clip((y - 0.25) * 1.3 + (big - 0.5) * 0.9, 0, 1))
    dark = np.asarray(im.filter(ImageFilter.GaussianBlur(13)), np.float32) / 255
    near = np.asarray(im.filter(ImageFilter.GaussianBlur(4)), np.float32) / 255
    under = np.clip(np.roll(near, 5, 0) * 0.9 + dark * 1.1, 0, 0.94)
    alpha = ink + under * (1 - ink)
    Image.fromarray((np.clip(np.dstack([rgb * (ink / np.maximum(alpha, 1e-3))[..., None], alpha]), 0, 1) * 255).astype(np.uint8), 'RGBA').save(os.path.join(UI, 'caught_title.png'))

    # A thin rusty line that breaks up towards its ends
    w, h = 512, 16
    n = fbm(512, 60, 361, 1.0)[:h]
    x = np.linspace(-1, 1, w)[None]
    y = np.abs(np.arange(h)[:, None] - 7.5 + (n[8:9] - 0.5) * 3)
    line = step(-y, -2.4, -0.8) * step(1 - np.abs(x) + (n - 0.5) * 0.5, 0.02, 0.35) * (0.55 + 0.45 * step(n, 0.36, 0.52))
    rgba((1, 1, 1), line).save(os.path.join(UI, 'rust_line.png'))
    # Soft darkness behind a word
    y, x = np.mgrid[0:128, 0:512].astype(np.float32)
    r = np.hypot((x / 511 - 0.5) * 2, (y / 127 - 0.5) * 2)
    rgba((1, 1, 1), step(-r, -1, -0.05)).save(os.path.join(UI, 'smoke.png'))
    print('caught')


if __name__ == '__main__':
    todo = sys.argv[1:] or ['world', 'ui']
    if 'world' in todo:
        for f in (wall, floor, ceiling, rust, paint, wood):
            f()
    if 'posters' in todo:
        posters(todo[todo.index('posters') + 1])
    if 'ui' in todo:
        ui()
    if 'caught' in todo or 'ui' in todo:
        caught()
