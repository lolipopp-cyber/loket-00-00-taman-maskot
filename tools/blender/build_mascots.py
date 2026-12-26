"""Sculpts, bakes, rigs and exports the mascots.

blender --background --factory-startup --python tools/blender/build_mascots.py -- NAME OUT [--preview FOLDER] [--draft]
NAME: Bubu, Mimic, Crawler, Warden, Prototype, Kucing, Dino, Raja, Ulat or UlatSegment. OUT: the Assets/Models folder.
Coordinates are (x, front, up) in metres, with the feet at up = 0.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from sculpt_kit import *  # noqa: F401,F403
import animate
import sculpt_kit as kit

args = sys.argv[sys.argv.index('--') + 1:]
NAME, OUT = args[0], args[1]
PREVIEW = args[args.index('--preview') + 1] if '--preview' in args else None
DRAFT = '--draft' in args
FILES = {'Bubu': 'MascotEnemy', 'Mimic': 'MimicMascot'}
skins = []


def skin(*a, **k):
    s = Skin(*a, **k)
    skins.append(s)
    return s.mat


def hexa(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def common():
    return dict(
        dark=skin('Dark', (0.05, 0.035, 0.035), rough=0.6, grime=0.3, bump=0.2),
        flesh=skin('Flesh', (0.36, 0.07, 0.07), (0.08, 0.01, 0.015), rough=0.28, grime=0.7, bump=0.5, stains=0.4, scale=2),
        bone=skin('Bone', (0.78, 0.68, 0.47), (0.24, 0.12, 0.05), rough=0.35, grime=0.9, bump=0.15, scale=2.5),
        metal=skin('Metal', (0.42, 0.41, 0.39), (0.08, 0.06, 0.05), rough=0.38, metal=0.9, grime=0.6, rust=0.75, bump=0.25),
        eye=skin('Eye', (0.80, 0.75, 0.62), (0.45, 0.12, 0.07), rough=0.12, grime=0.55, bump=0.03, scale=3),
        thread=skin('Thread', (0.09, 0.07, 0.06), rough=0.9, grime=0.2),
    )


# -------------------------------------------------------------------- head
class Head:
    """A cracked mascot head with deep sockets, a hinged jaw and separate teeth."""

    def __init__(self, center, size, eyes, grin=0.9, mouth=-0.17, snout=0.0, brow=0.045, hole=None, seed=0, cheeks=1.0, open=19, bones=('Head', 'Jaw'), flay=None, bulge=(0.80,)):
        self.c, self.s = np.array(center, float), size
        self.open, self.bones = open, bones
        self.flay, self.bulge = flay, bulge
        self.eyes, self.grin, self.mouth, self.snout, self.brow, self.hole, self.seed, self.cheeks = eyes, grin, mouth, snout, brow, hole, seed, cheeks

    def local(self, p):
        return (p - vec(*self.c)) / self.s

    def world(self, q):
        return self.c + np.array(q, float) * self.s

    def shell(self, q):
        d = ellipsoid(q, (0, 0, 0.02), (0.40, 0.36, 0.36))
        for s in (-1, 1):
            d = union(d, ellipsoid(q, (s * 0.2, 0.19, -0.11), (0.16 * self.cheeks, 0.16, 0.13)), 0.10)
        d = union(d, ellipsoid(q, (0, 0.24 + self.snout * 0.5, -0.05), (0.19, 0.14 + self.snout * 0.6, 0.10)), 0.10)
        # The chin
        d = union(d, ellipsoid(q, (0, 0.17 + self.snout * 0.45, -0.28), (0.21, 0.15 + self.snout * 0.5, 0.10)), 0.10)
        return d

    def lip(self, q):
        """Height of the mouth line. The corners rise into a grin."""
        return self.mouth + self.grin * q[..., 0] ** 2

    def inner(self, q):
        return ellipsoid(q, (0, 0.07 + self.snout * 0.4, self.mouth - 0.01), (0.27, 0.27 + self.snout * 0.6, 0.13))

    def skinned(self, q):
        """Below zero where the felt is torn off the face."""
        c, r = self.flay
        return ellipsoid(q, c, r) + noise(q, 9, self.seed + 21) * 0.05 + noise(q, 26, self.seed + 22) * 0.015

    def surface(self, x, z, lift=0.0):
        """A point on the front of the face."""
        y = np.linspace(0.62, 0.0, 311)
        q = np.stack([np.full_like(y, x), y, np.full_like(y, z)], -1).astype(np.float32)
        d = self.shell(q)
        if self.flay:
            d = d + np.clip(-self.skinned(q) / 0.02, 0, 1) * 0.024
        return self.world((x, y[np.argmax(d < 0)] + lift, z))

    def opened(self, point):
        """Where a point of the lower jaw ends up when the mouth hangs open."""
        hinge = Vector(self.world((0, -0.04, -0.10)))
        return np.array(Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-self.open), 4, 'X') @ Matrix.Translation(-hinge) @ Vector(point))

    def upper(self, p):
        q = self.local(p)
        d = self.shell(q)
        if self.flay:
            raw = np.clip(-self.skinned(q) / 0.02, 0, 1)
            fibres = np.sin((q[..., 0] * 0.8 + q[..., 2]) * 95 + noise(q, 6, self.seed + 23) * 4)
            d = d + raw * (0.024 + 0.005 * fibres)
        for x, z, r in self.eyes:
            s = np.sign(x) if x else 1
            # Heavy brows that meet in a frown
            d = union(d, capsule(q, (x - s * r * 1.15, 0.33, z + r * 0.50), (x + s * r * 1.30, 0.25, z + r * 1.50), self.brow, self.brow * 0.7), 0.06)
        for x, z, r in self.eyes:
            d = cut(d, ellipsoid(q, (x, 0.37, z), (r * 1.18, 0.20, r)), 0.035)
        d = d + noise(q, 7, self.seed) * 0.006 + noise(q, 19, self.seed + 1) * 0.0025
        d = d + cracks(q, 4.2, 0.017, self.seed + 3, 0.03, 0.35)
        if self.hole:
            x, y, z, r = self.hole
            d = cut(d, length(q - vec(x, y, z)) - r - noise(q, 14, self.seed + 5) * 0.028, 0.008)
        d = cut(d, self.inner(q), 0.012)
        below = q[..., 2] - self.lip(q) - 0.008 + noise(q, 11, self.seed + 6) * 0.006
        return np.maximum(d, np.where(q[..., 1] > -0.10, -below, -1)) * self.s

    def lower(self, p):
        q = self.local(p)
        d = self.shell(q) - 0.004 + noise(q, 9, self.seed + 7) * 0.006
        d = d + cracks(q, 5, 0.014, self.seed + 8, 0.03, 0.2)
        d = cut(d, ellipsoid(q, (0, 0.05 + self.snout * 0.4, self.mouth + 0.02), (0.255, 0.255 + self.snout * 0.6, 0.15)), 0.012)
        d = np.maximum(d, q[..., 2] - self.lip(q) + 0.018)
        return np.maximum(d, -0.085 - q[..., 1]) * self.s

    def arch(self, a, inset=0.045):
        """A point on the tooth line, angle 0 is the front."""
        return np.array([math.sin(a) * (0.335 - inset), 0.0 + math.cos(a) * (0.345 + self.snout - inset)])

    def build(self, mats, out, tris=7000, teeth=9, fang=0.10, spread=62, voxel=0.0075, jaw=None, iris=None, eye=None, bars=None):
        skull, chin = self.bones
        first = len(kit.parts)

        def inside(c):
            q = self.local(c)
            lid = np.min([ellipsoid(q, (x, 0.37, z), (r * 1.13, 0.195, r * 0.96)) for x, z, r in self.eyes], axis=0)
            if self.flay:
                torn = self.skinned(q) < 0.004
                return np.where((lid < 0.0) & (self.shell(q) < -0.012), 2, np.where((self.inner(q) < 0.012) | torn, 1, 0))
            return np.where((self.inner(q) < 0.012), 1, np.where((lid < 0.0) & (self.shell(q) < -0.012), 2, 0))

        lo, hi = self.world((-0.47, -0.42, -0.36)), self.world((0.47, 0.47 + self.snout * 1.3, 0.46))
        v = voxel * self.s * (1.6 if DRAFT else 1)
        sculpt('Skull', self.upper, lo, hi, v, tris, [out, mats['flesh'], mats['dark']], inside, skull)
        lo, hi = self.world((-0.47, -0.14, -0.46)), self.world((0.47, 0.47 + self.snout * 1.3, 0.12))
        sculpt('Jaw', self.lower, lo, hi, v, tris // 2, [jaw or out, mats['flesh']],
               lambda c: np.where(ellipsoid(self.local(c), (0, 0.05 + self.snout * 0.4, self.mouth + 0.02), (0.262, 0.262 + self.snout * 0.6, 0.157)) < 0.004, 1, 0), chin)
        jaws = [kit.parts[-1][0]]
        if self.hole:
            self.endo(mats)
        rng = np.random.default_rng(self.seed + 40)
        for row in (1, -1):
            bone = skull if row > 0 else chin
            mark = len(kit.parts)
            n = teeth if row > 0 else teeth - 1
            gum = []
            for a in np.linspace(-math.radians(spread + 6), math.radians(spread + 6), 26):
                x, y = self.arch(a, 0.05)
                gum.append(self.world((x, y, self.mouth + self.grin * x * x + (0.012 if row > 0 else -0.026))))
            tube('Gum', gum, np.array([0.026 + 0.006 * math.sin(i * 1.9) for i in range(26)]) * self.s, [mats['flesh']], bone, 7)
            for i in range(n):
                a = math.radians(spread) * (2 * i / (n - 1) - 1) + rng.uniform(-0.03, 0.03)
                if rng.random() < 0.09:
                    continue  # a missing tooth
                x, y = self.arch(a, 0.043)
                z = self.mouth + self.grin * x * x + (0.02 if row > 0 else -0.034)
                size = fang * (1.35 if i in (n // 2 - 2, n // 2 + 2) else 0.95) * rng.uniform(0.75, 1.15) * (0.55 + 0.45 * math.cos(a))
                lean = rng.uniform(-0.022, 0.022)
                tooth(self.world((x, y, z)), self.world((x * 0.98 + lean, y * 0.985 + 0.005, z - row * size)), 0.0215 * self.s * rng.uniform(0.85, 1.15), [mats['bone']], bone, 0.012 * self.s)
            if row < 0:
                jaws += [part[0] for part in kit.parts[mark:]]
        tongue = [self.world((0.02 * math.sin(t * 5), -0.02 + (0.30 + self.snout) * t, self.mouth - 0.075 + 0.03 * math.sin(t * 3))) for t in np.linspace(0, 1, 10)]
        tube('Tongue', tongue, np.array([0.05, 0.065, 0.07, 0.072, 0.07, 0.065, 0.058, 0.048, 0.034, 0.01]) * self.s, [mats['flesh']], chin, 10)
        jaws.append(kit.parts[-1][0])
        # The mouth hangs open around the hinge.
        hinge = Vector(self.world((0, -0.04, -0.10)))
        kit.moves.append((jaws, Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-self.open), 4, 'X') @ Matrix.Translation(-hinge)))
        for i, (x, z, r) in enumerate(self.eyes):
            self.eyeball(mats, x, z, r, iris[i % len(iris)], eye or mats['eye'], bars, self.bulge[i % len(self.bulge)])

    def eyeball(self, mats, x, z, r, iris, white, bars, bulge=0.80):
        c = self.world((x, 0.205, z))
        size = r * bulge * self.s
        bone = self.bones[0]
        ball('Eye', c, size, [white], bone, None, 26)
        if bars:
            # Barcode pupils
            for k, w in ((-0.62, 0.05), (-0.42, 0.10), (-0.18, 0.05), (0.0, 0.12), (0.22, 0.04), (0.42, 0.09), (0.64, 0.05)):
                half = math.sqrt(1 - k * k)
                tube('Bar', [c + size * 1.02 * np.array([k, half * math.cos(t), half * math.sin(t)]) for t in np.linspace(-1.2, 1.2, 9)], size * w, [bars], bone, 5)
            return
        gaze = place(c, x=-90 - 5, z=6 * np.sign(x))

        def cap(degrees, lift):
            return [(math.sin(a) * size * lift + 1e-4, math.cos(a) * size * lift) for a in np.linspace(math.radians(degrees), 0, 5)]

        lathe('Iris', cap(27, 1.008), [mats['dark']], bone, gaze, 24)
        lathe('Pupil', cap(11, 1.03), [iris], bone, gaze, 16)

    def needles(self, mats, count, length, seed):
        """A second row of thin teeth behind the first one."""
        rng = np.random.default_rng(seed)
        for i in range(count):
            a = math.radians(-58 + 116 * i / (count - 1)) + rng.uniform(-0.04, 0.04)
            x, y = self.arch(a, 0.085)
            z = self.mouth + self.grin * x * x
            size = length * rng.uniform(0.6, 1.3)
            tooth(self.world((x, y, z + 0.03)), self.world((x + rng.uniform(-0.02, 0.02), y - 0.01, z - size)), 0.0105 * self.s, [mats['bone']], self.bones[0], 0.01)
            root, tip = self.world((x, y, z - 0.05)), self.world((x + rng.uniform(-0.02, 0.02), y - 0.01, z + size))
            tooth(self.opened(root), self.opened(tip), 0.0105 * self.s, [mats['bone']], self.bones[1], 0.01)

    def strands(self, mats, count, seed):
        """Wet threads between the jaws. They stretch when the mouth opens."""
        rng = np.random.default_rng(seed)
        for i in range(count):
            a = math.radians(-60 + 120 * (i + rng.uniform(-0.3, 0.3)) / (count - 1))
            x, y = self.arch(a, 0.06)
            z = self.mouth + self.grin * x * x
            top = self.world((x, y, z + 0.01))
            low = self.opened(self.world((x + rng.uniform(-0.05, 0.05), y, z - 0.03)))
            path = [top + (low - top) * k + np.array([0, -0.02 * math.sin(k * math.pi), 0]) for k in np.linspace(0, 1, 9)]
            thick = rng.uniform(0.0025, 0.0065) * (0.45 + 1.1 * np.abs(np.linspace(-1, 1, 9)) ** 1.5)

            def weights(v, top=top, low=low):
                k = np.clip((top[2] - v[:, 2]) / max(top[2] - low[2], 1e-4), 0, 1)
                return {self.bones[0]: 1 - k, self.bones[1]: k}
            tube('Strand', path, thick, [mats['flesh']], weights, 5)

    def tears(self, mat, seed):
        """Black fluid that runs from the sockets."""
        rng = np.random.default_rng(seed)
        for x, z, r in self.eyes:
            for i in range(5):
                x0 = x + (i - 2) * r * 0.36
                end = max(self.mouth + self.grin * x0 * x0 + 0.02, z - r - rng.uniform(0.05, 0.30))
                run = [self.surface(x0 + 0.010 * math.sin(k * 5 + i * 2), z - r * (1.0 - 0.10 * abs(i - 2)) + (end - z + r * (1.0 - 0.10 * abs(i - 2))) * k, -0.002) for k in np.linspace(0, 1, 12)]
                wide = rng.uniform(0.004, 0.0095)
                tube('Tear', run, wide * np.array([1.2, 1.1, 1, 0.9, 0.85, 0.8, 0.75, 0.7, 0.75, 0.9, 1.1, 0.4]), [mat], self.bones[0], 6)

    def endo(self, mats):
        """The machine behind the broken shell."""
        x, y, z, r = self.hole
        k = 0.80
        ball('Core', self.world((x * k * 0.82, y * k * 0.82, z * k * 0.82)), r * 0.98 * self.s, [mats['metal']], self.bones[0], None, 20)
        for i in range(5):
            a = i * 1.3
            path = [self.world((x * 0.9 + math.cos(a + t * 2.2) * r * 0.62, y * 0.9 + 0.03 * math.sin(t * 6 + i), z * 0.92 + math.sin(a + t * 2.2) * r * 0.62)) for t in np.linspace(0, 1.6, 12)]
            tube('Wire', path, 0.010 * self.s, [mats['thread'] if i % 2 else mats['flesh']], self.bones[0], 6)


# ------------------------------------------------------------------- limbs
def bend_weights(upper, lower, joint, soft=0.07):
    def f(v):
        w = smooth(v[:, 2], joint - soft, joint + soft)
        return {upper: w, lower: 1 - w}
    return f


def arm(side, name, cloth, glove, claw, shoulder, elbow, wrist, r=(0.105, 0.075, 0.085), hand=1.0, fingers=4, seed=0, reach=0.22):
    s = 1 if side == 'R' else -1
    a, b, c = [(s * p[0], p[1], p[2]) for p in (shoulder, elbow, wrist)]

    def sleeve(p):
        d = union(capsule(p, a, b, r[0], r[1]), capsule(p, b, c, r[1], r[2]), 0.05)
        along = p[..., 2]
        d = d + 0.007 * np.sin(along * 62 + noise(p, 7, seed) * 3) * smooth(np.abs(along - b[2]), 0.30, 0.02)
        d = d + noise(p, 9, seed + 1) * 0.010 + cracks(p, 6, 0.016, seed + 2, 0.04, 0.1)
        # A frayed cuff
        return np.maximum(d, c[2] - along + 0.015 + noise(p, 30, seed + 3) * 0.02)

    pad = max(r) + 0.05
    pts = np.array([a, b, c])
    sculpt('Sleeve' + side, sleeve, pts.min(0) - pad, pts.max(0) + pad, 0.0085 * (1.5 if DRAFT else 1), 1700, [cloth], None, bend_weights('Arm' + name, 'Fore' + name, b[2]))
    palm = np.array(c) + np.array([0, 0.015, -0.085 * hand])

    def paw(p):
        d = capsule(p, c, palm, 0.050 * hand, 0.062 * hand)
        d = union(d, ellipsoid(p, palm, (0.052 * hand, 0.075 * hand, 0.075 * hand)), 0.03)
        for i in range(fingers):
            t = i / max(fingers - 1, 1) - 0.5
            k0 = palm + np.array([s * 0.005, t * 0.115, -0.045]) * hand
            k1 = k0 + np.array([s * 0.018, t * 0.05 + 0.012, -reach * 0.45]) * hand
            k2 = k1 + np.array([-s * 0.030, 0.035, -reach * 0.42]) * hand
            d = union(d, union(capsule(p, k0, k1, 0.026 * hand, 0.021 * hand), capsule(p, k1, k2, 0.024 * hand, 0.014 * hand), 0.01), 0.018)
        t0 = palm + np.array([-s * 0.02, 0.055, 0.02]) * hand
        t1 = t0 + np.array([-s * 0.03, 0.075, -0.05]) * hand
        t2 = t1 + np.array([-s * 0.01, 0.03, -0.075]) * hand
        d = union(d, union(capsule(p, t0, t1, 0.027 * hand, 0.022 * hand), capsule(p, t1, t2, 0.022 * hand, 0.014 * hand), 0.01), 0.018)
        return d + noise(p, 24, seed + 4) * 0.003

    e = 0.34 * hand
    sculpt('Hand' + side, paw, palm - np.array([0.14, 0.20, 0.33]) * hand, palm + np.array([0.14, 0.24, 0.16]) * hand, 0.0065 * hand * (1.4 if DRAFT else 1), 1900, [glove], None, 'Fore' + name)
    for i in range(fingers + 1):
        if i < fingers:
            t = i / max(fingers - 1, 1) - 0.5
            tip = palm + (np.array([s * 0.005, t * 0.115, -0.045]) + np.array([s * 0.018, t * 0.05 + 0.012, -reach * 0.45]) + np.array([-s * 0.030, 0.035, -reach * 0.42])) * hand
        else:
            tip = palm + np.array([-s * 0.06, 0.16, -0.105]) * hand
        tooth(tip + np.array([0, -0.004, 0.018]) * hand, tip + np.array([-s * 0.012, 0.028, -0.072]) * hand, 0.0135 * hand, [claw], 'Fore' + name, 0.008)


def leg(side, name, cloth, boot, trim, hip, knee, ankle, r=(0.13, 0.095, 0.10), foot=1.0, seed=0, claws=None):
    s = 1 if side == 'R' else -1
    a, b, c = [(s * p[0], p[1], p[2]) for p in (hip, knee, ankle)]

    def trouser(p):
        d = union(capsule(p, a, b, r[0], r[1]), capsule(p, b, c, r[1], r[2]), 0.06)
        d = d + 0.008 * np.sin(p[..., 2] * 58 + noise(p, 6, seed) * 3.5) * smooth(p[..., 2], b[2] + 0.12, c[2])
        d = d + noise(p, 8, seed + 1) * 0.011 + cracks(p, 6, 0.016, seed + 2, 0.04, 0.1)
        return np.maximum(d, c[2] - 0.01 - p[..., 2] + noise(p, 28, seed + 3) * 0.022)

    pad = max(r) + 0.05
    pts = np.array([a, b, c])
    sculpt('Leg' + side, trouser, pts.min(0) - pad, pts.max(0) + pad, 0.009 * (1.5 if DRAFT else 1), 1500, [cloth], None, bend_weights('Leg' + name, 'Shin' + name, b[2]))
    toe = np.array([c[0] + s * 0.03, c[1] + 0.17 * foot, 0.075 * foot])

    def shoe(p):
        d = capsule(p, (c[0], c[1], c[2] + 0.02), (c[0], c[1], 0.07), 0.085 * foot, 0.085 * foot)
        d = union(d, ellipsoid(p, toe, (0.115 * foot, 0.14 * foot, 0.085 * foot)), 0.08)
        d = d + noise(p, 13, seed + 5) * 0.008 + cracks(p, 7, 0.012, seed + 6, 0.05, 0.3)
        return np.maximum(d, 0.004 - p[..., 2])

    sculpt('Shoe' + side, shoe, (c[0] - 0.2 * foot, c[1] - 0.17 * foot, -0.02), (c[0] + 0.2 * foot, c[1] + 0.36 * foot, c[2] + 0.13), 0.009 * foot * (1.4 if DRAFT else 1), 1300,
           [boot, trim], (lambda q: np.where(q[:, 2] < 0.028 * foot, 1, 0)) if trim is not boot else None, 'Shin' + name)
    if claws:
        for i in (-1, 0, 1):
            root = toe + np.array([i * 0.065, 0.105 - abs(i) * 0.02, -0.02]) * foot
            tooth(root, root + np.array([i * 0.015, 0.105, -0.045]) * foot, 0.024 * foot, [claws], 'Shin' + name, 0.0)


def arm_bones(side, shoulder, elbow, wrist):
    s = 1 if side == 'R' else -1
    m = lambda p: (s * p[0], p[1], p[2])
    return {'Arm' + side: (m(shoulder), m(elbow), 'Spine'), 'Fore' + side: (m(elbow), m(wrist), 'Arm' + side)}


def leg_bones(side, hip, knee, ankle):
    s = 1 if side == 'R' else -1
    m = lambda p: (s * p[0], p[1], p[2])
    return {'Leg' + side: (m(hip), m(knee), 'Root'), 'Shin' + side: (m(knee), m(ankle), 'Leg' + side)}


def stitches(points, mats, width=0.028, weights='Spine', r=0.0045):
    """Thick thread crossing a seam. points: (position, across) pairs."""
    for i, (p, across) in enumerate(points):
        p, across = np.array(p, float), np.array(across, float)
        out = np.array([0, 0.012, 0])
        tube('Stitch', [p - across * width - out, p - across * width * 0.5 + out, p + across * width * 0.5 + out, p + across * width - out], r, [mats['thread']], weights, 5)


def rough_disc(seed, amount):
    def f(v):
        return v + noise(v.astype(np.float32), 6, seed)[:, None] * amount
    return f


# ------------------------------------------------------------------ mascots
def bubu():
    m = common()
    felt = skin('Felt', hexa('A37A22'), hexa('1C1006'), rough=0.95, grime=1.0, stains=0.85, stain=(0.10, 0.03, 0.02), weave=0.5, bump=0.55)
    red = skin('RedCloth', hexa('8E1A14'), hexa('1C0606'), rough=0.92, grime=0.8, stains=0.3, weave=0.5, bump=0.5)
    leather = skin('Leather', (0.16, 0.10, 0.07), (0.04, 0.025, 0.02), rough=0.5, grime=0.6, bump=0.6)
    cream = skin('Ruff', hexa('BFB08C'), hexa('3A2614'), rough=0.95, grime=0.9, stains=0.6, stain=(0.16, 0.03, 0.02), weave=0.4, bump=0.4)
    tin = skin('Tin', hexa('8D8F86'), hexa('20150E'), rough=0.42, metal=0.75, grime=0.7, rust=0.9, bump=0.35)
    lamp = skin('IrisRed', (0.9, 0.08, 0.02), rough=0.2, grime=0, glow=(1.0, 0.10, 0.02))
    ember = skin('IrisPale', (0.95, 0.75, 0.4), rough=0.2, grime=0, glow=(0.85, 0.42, 0.10))

    ooze = skin('Ooze', (0.022, 0.006, 0.006), rough=0.06, grime=0.1, bump=0.1)

    def wound(p):
        q = turn(p, (0.03, 0.22, 1.00), y=14)
        return ellipsoid(q, (0, 0, 0), (0.135, 0.20, 0.205)) + noise(p, 14, 71) * 0.03 + noise(p, 34, 72) * 0.008

    def body(p):
        # A starved shape: narrow waist, hanging hips and a rib cage that shows through the felt
        d = ellipsoid(p, (0, 0, 0.80), (0.25, 0.20, 0.19))
        d = union(d, capsule(p, (0, -0.02, 0.82), (0, -0.05, 1.20), 0.165, 0.18), 0.12)
        d = union(d, ellipsoid(p, (0, -0.02, 1.32), (0.31, 0.24, 0.29)), 0.12)
        d = union(d, ellipsoid(p, (0, -0.17, 1.45), (0.25, 0.17, 0.17)), 0.12)
        for s in (-1, 1):
            d = union(d, ellipsoid(p, (s * 0.32, -0.01, 1.43), (0.11, 0.11, 0.10)), 0.09)
            d = union(d, ellipsoid(p, (s * 0.16, 0, 0.68), (0.15, 0.16, 0.12)), 0.08)
        side = np.abs(p[..., 0])
        cage = smooth(p[..., 2], 1.08, 1.16) * smooth(p[..., 2], 1.50, 1.42) * smooth(side, 0.03, 0.08)
        d = d - 0.016 * cage * np.sin((p[..., 2] + side * 0.35) * 82)
        d = d + 0.010 * np.sin(p[..., 2] * 46 + noise(p, 4, 5) * 5) * smooth(p[..., 2], 0.90, 0.70)
        d = d + noise(p, 6, 3) * 0.014 + noise(p, 15, 4) * 0.004 + cracks(p, 3.6, 0.026, 21, 0.032, 0.5)
        return cut(d, wound(p), 0.012)

    def front(x, z, lift=0.0):
        y = np.linspace(0.45, 0.0, 226)
        d = body(np.stack([np.full_like(y, x), y, np.full_like(y, z)], -1).astype(np.float32))
        return np.array([x, y[np.argmax(d < 0)] + lift, z])

    sculpt('Body', body, (-0.48, -0.42, 0.48), (0.48, 0.36, 1.68), 0.0095 * (1.5 if DRAFT else 1), 8500, [felt, m['flesh']], lambda c: np.where(wound(c) < 0.008, 1, 0), 'Spine')
    # Ribs, a spine and torn insides
    for i in range(6):
        z = 0.90 + i * 0.045
        tube('Rib', [(0.02 + math.sin(a) * 0.125, 0.04 + math.cos(a) * 0.10, z + 0.02 * math.sin(a * 2)) for a in np.linspace(-1.4, 1.4, 14)], 0.0105, [m['bone'] if i % 3 else m['metal']], 'Spine', 7)
    rng = np.random.default_rng(77)
    for i in range(7):
        x = rng.uniform(-0.08, 0.11)
        drop = rng.uniform(0.10, 0.34)
        tube('Gut', [(x + 0.03 * math.sin(k * 6 + i), 0.10 + 0.13 * min(k * 2.2, 1), 0.90 - drop * k * k + 0.03 * math.sin(k * 9 + i)) for k in np.linspace(0, 1, 14)],
             rng.uniform(0.008, 0.021) * (1 - 0.55 * np.linspace(0, 1, 14)), [m['flesh'] if i % 3 else m['thread']], 'Spine', 7)
    for x, z, tilt in ((-0.02, 1.38, 8), (-0.05, 1.25, -25)):
        lathe('Button', [(0.001, 0.016), (0.03, 0.020), (0.05, 0.022), (0.056, 0.008), (0.05, -0.01), (0.001, -0.01)], [red], 'Spine', place(tuple(front(x, z, 0.004)), x=-80 + tilt, z=tilt), 18)
    stitches([(front(-0.17, z, 0.002), (1, 0, 0.15)) for z in np.arange(0.80, 1.08, 0.045)], m, 0.032)

    # A tattered ruff around the neck
    def pleat(v):
        a = np.arctan2(v[:, 1], v[:, 0])
        r = np.hypot(v[:, 0], v[:, 1])
        k = smooth(r, 0.12, 0.32)
        v = v.copy()
        v[:, 2] += k * (0.038 * np.sin(a * 13) + 0.02 * np.sin(a * 5 + 1)) - 0.20 * k * k
        ragged = 1 - 0.17 * k * np.clip(noise(np.stack([np.cos(a), np.sin(a), a * 0], -1).astype(np.float32), 4, 31), 0, 1)
        v[:, 0] *= ragged
        v[:, 1] *= ragged * 0.92
        return v

    for i, (r, z) in enumerate(((0.40, 1.60), (0.33, 1.645))):
        lathe('Ruff', [(0.10, 0), (0.18, 0.012), (0.26, 0.014), (r - 0.02, 0.012), (r, 0.004), (r - 0.02, -0.004), (0.26, -0.004), (0.18, -0.006), (0.10, -0.012)], [cream], 'Spine', place((0, -0.04, z), x=6, z=i * 14), 104, pleat)

    # Spring neck. Seven bones let it stretch.
    count, z0, z1 = 7, 1.58, 1.80

    def neck(v):
        t = np.clip((v[:, 2] - z0) / (z1 - z0), 0, 1) * (count - 1)
        return {'Neck%d' % i: np.clip(1 - np.abs(t - i), 0, 1) for i in range(count)}

    turns = np.linspace(0, 1, 150)
    tube('Spring', [(math.cos(t * 2 * math.pi * 6) * 0.095, math.sin(t * 2 * math.pi * 6) * 0.095, z0 + (z1 - z0) * t) for t in turns], 0.0135, [m['metal']], neck, 7)
    tube('Column', [(0, 0, z0 + (z1 - z0) * t) for t in np.linspace(0, 1, 9)], 0.042, [m['dark']], neck, 10)
    for i in range(5):
        a = i * 1.26
        tube('Cable', [(math.cos(a + t) * (0.055 + 0.075 * math.sin(t * math.pi)), math.sin(a + t) * (0.055 + 0.075 * math.sin(t * math.pi)), z0 + (z1 - z0) * t) for t in np.linspace(0, 1, 14)], 0.0095,
             [[m['flesh'], m['thread'], red][i % 3]], neck, 6)

    # Two sockets without lids. One eye sank back, the other one swells out of the skull.
    head = Head((0, 0.02, 2.06), 1.0, [(-0.150, 0.085, 0.112), (0.158, 0.100, 0.120)], grin=1.35, mouth=-0.155, brow=0.034, hole=(0.31, 0.06, 0.27, 0.13), seed=100, open=24,
                flay=((-0.27, 0.22, -0.05), (0.21, 0.30, 0.24)), bulge=(0.50, 0.74))
    head.build(m, felt, teeth=15, fang=0.135, spread=74, iris=[lamp, ember], tris=9500)
    head.needles(m, 17, 0.085, 5)
    head.strands(m, 9, 6)
    head.tears(ooze, 7)
    stitches([(head.surface(0.205 + 0.012 * math.sin(i), -0.03 - i * 0.022, 0.003), (1, 0, 0.35)) for i in range(4)], m, 0.026, 'Head')

    # The TOA horn, worn like a crooked hat
    def dent(v):
        a = np.arctan2(v[:, 1], v[:, 0])
        k = smooth(np.hypot(v[:, 0], v[:, 1]), 0.10, 0.27)
        v = v.copy()
        f = 1 - 0.13 * k * np.exp(-((a - 0.6) / 0.45) ** 2) + 0.02 * k * np.sin(a * 5)
        v[:, 0] *= f
        v[:, 1] *= f
        v[:, 2] -= 0.05 * k * np.exp(-((a - 0.6) / 0.4) ** 2)
        return v

    outer = [(0.050, -0.10), (0.062, -0.10), (0.070, -0.02), (0.074, 0.05), (0.088, 0.13), (0.118, 0.20), (0.17, 0.26), (0.235, 0.30), (0.262, 0.31), (0.270, 0.303)]
    inner = [(0.262, 0.297), (0.232, 0.288), (0.165, 0.245), (0.108, 0.185), (0.074, 0.12), (0.058, 0.04), (0.001, 0.02)]
    at = place((-0.075, 0.025, 2.30), x=-44, y=-15)
    lathe('Horn', outer + inner, [tin], 'Head', at, 56, dent)
    lathe('Driver', [(0.001, -0.20), (0.078, -0.20), (0.088, -0.185), (0.088, -0.11), (0.075, -0.09), (0.001, -0.09)], [m['metal']], 'Head', at, 24)
    lathe('Plug', [(0.001, 0.135), (0.02, 0.13), (0.034, 0.10), (0.036, 0.05), (0.001, 0.04)], [lamp], 'Head', at, 16)
    for s in (-1, 1):
        tube('Bracket', [(-0.09 + s * 0.095, 0.0, 2.33), (-0.09 + s * 0.10, 0.02, 2.37), (-0.09 + s * 0.085, 0.03, 2.40)], 0.018, [m['metal']], 'Head', 6)
    tube('Cord', [(-0.10, -0.15, 2.48), (-0.20, -0.30, 2.40), (-0.22, -0.40, 2.16), (-0.12, -0.36, 1.86), (-0.05, -0.30, 1.62)], 0.012, [m['thread']],
         lambda v: {'Head': smooth(v[:, 2], 1.75, 2.1), 'Spine': 1 - smooth(v[:, 2], 1.75, 2.1)}, 6)

    A = ((0.38, -0.01, 1.44), (0.53, -0.07, 1.00), (0.51, 0.08, 0.63))
    L = ((0.185, 0.0, 0.70), (0.215, 0.035, 0.38), (0.20, -0.01, 0.13))
    for side in 'LR':
        arm(side, side, felt, m['flesh'] if side == 'L' else cream, m['bone'], *A, r=(0.085, 0.056, 0.066), hand=1.25, seed=200 + ord(side), reach=0.28)
        leg(side, side, red, leather, m['dark'], *L, seed=300 + ord(side))
    bones = {'Root': ((0, 0, 0.62), (0, 0, 0.8), None), 'Spine': ((0, 0, 0.8), (0, 0, 1.55), 'Root')}
    for i in range(count):
        z = z0 + (z1 - z0) * i / (count - 1)
        bones['Neck%d' % i] = ((0, 0, z), (0, 0, z + 0.03), 'Spine')
    bones['Head'] = ((0, 0.02, 2.06), (0, 0.02, 2.4), 'Spine')
    bones['Jaw'] = (tuple(head.world((0, -0.04, -0.10))), tuple(head.world((0, 0.3, -0.25))), 'Head')
    for side in 'LR':
        bones.update(arm_bones(side, *A))
        bones.update(leg_bones(side, *L))
    return bones


def biped_bones(head, A, L, hips=0.62, chest=1.5):
    bones = {'Root': ((0, 0, hips), (0, 0, hips + 0.2), None), 'Spine': ((0, 0, hips + 0.2), (0, 0, chest), 'Root')}
    c = head.c
    bones['Head'] = (tuple(c), (c[0], c[1], c[2] + 0.3), 'Spine')
    bones['Jaw'] = (tuple(head.world((0, -0.04, -0.10))), tuple(head.world((0, 0.3, -0.25))), 'Head')
    for side in 'LR':
        bones.update(arm_bones(side, *A[side]))
        bones.update(leg_bones(side, *L[side]))
    return bones


def kucing():
    m = common()
    fur = skin('Fur', hexa('54307A'), hexa('130A1C'), rough=0.98, grime=0.9, stains=0.45, stain=(0.05, 0.015, 0.03), weave=0.9, bump=0.8)
    pale = skin('Belly', hexa('A48FA8'), hexa('2A1A2C'), rough=0.98, grime=0.95, stains=0.6, stain=(0.18, 0.03, 0.03), weave=0.8, bump=0.7)
    paper = skin('Paper', hexa('CFC5A4'), hexa('5A4526'), rough=0.9, grime=0.5, stains=0.25, bump=0.1)
    white = skin('EyeGlow', (0.9, 0.9, 0.8), rough=0.3, grime=0.1, glow=(0.50, 0.50, 0.40))
    ink = skin('Ink', (0.015, 0.012, 0.02), rough=0.4, grime=0)

    def belly(p):
        return ellipsoid(p, (0, 0.33, 1.02), (0.22, 0.22, 0.36))

    def body(p):
        d = union(capsule(p, (0, -0.16, 0.86), (0, 0.10, 1.42), 0.25, 0.27), ellipsoid(p, (0, -0.10, 1.50), (0.33, 0.25, 0.20)), 0.14)
        d = union(d, ellipsoid(p, (0, -0.16, 0.80), (0.30, 0.26, 0.22)), 0.12)
        for i in range(6):  # a spine that pushes through the fur
            t = i / 5
            d = union(d, length(p - vec(0, -0.40 + 0.17 * t, 0.86 + 0.68 * t)) - 0.045, 0.05)
        d = d + noise(p, 7, 3) * 0.016 + noise(p, 26, 4) * 0.006 + cracks(p, 4, 0.020, 21, 0.03, 0.2)
        return d + 0.012 * np.exp(-(p[..., 0] / 0.010) ** 2) * (p[..., 1] > 0)

    sculpt('Body', body, (-0.48, -0.56, 0.50), (0.48, 0.44, 1.78), 0.0105 * (1.5 if DRAFT else 1), 6500, [fur, pale], lambda c: np.where(belly(c) < 0, 1, 0), 'Spine')
    stitches([((0, 0.19 + 0.30 * (z - 0.9), z), (1, 0, 0.1)) for z in np.arange(0.92, 1.36, 0.06)], m, 0.045)
    tail = [(0.05 * math.sin(t * 7), -0.34 - 0.55 * math.sin(t * 1.7), 0.78 + 1.05 * t * t) for t in np.linspace(0, 1, 26)]
    tube('Tail', tail, [0.055 * (1 - 0.45 * i / 25) * (1 + 0.16 * math.sin(i * 2.1)) for i in range(26)], [fur], 'Tail', 12)

    head = Head((0, 0.25, 1.95), 1.0, [(-0.155, 0.07, 0.105), (0.16, 0.08, 0.118)], grin=1.25, mouth=-0.15, hole=(-0.30, 0.13, 0.20, 0.10), seed=400, cheeks=1.15, open=24)
    head.build(m, fur, jaw=pale, teeth=13, fang=0.085, spread=66, iris=[ink], eye=white, bars=ink)
    for s, torn in ((-1, 0.0), (1, 0.055)):
        def ear(p, s=s, torn=torn):
            q = turn(p, (s * 0.25, 0.22, 2.29), y=s * 20, x=8)
            half = np.maximum(0.150 - (q[..., 2] + 0.10) * 0.52, 0)
            d = np.maximum(np.abs(q[..., 0]) - half, np.abs(q[..., 1]) - 0.035)
            d = np.maximum(d, np.maximum(-0.12 - q[..., 2], q[..., 2] - 0.20))
            d = cut(d, ellipsoid(q, (0, 0.045, 0.0), (0.085, 0.035, 0.12)), 0.02)
            if torn:
                d = cut(d, length(q - vec(0.055, 0, 0.13)) - torn - noise(p, 26, 9) * 0.03, 0.005)
            return (d - 0.012 + noise(p, 22, 8) * 0.008) * 0.8
        sculpt('Ear', ear, (s * 0.25 - 0.26, 0.05, 2.10), (s * 0.25 + 0.26, 0.42, 2.58), 0.009, 900, [fur, m['flesh']],
               lambda c, s=s: np.where(ellipsoid(turn(c, (s * 0.25, 0.22, 2.29), y=s * 20, x=8), (0, 0.045, 0.0), (0.088, 0.036, 0.125)) < 0.004, 1, 0), 'Head')
        for i in range(3):
            tube('Whisker', [(s * (0.12 + 0.10 * t), 0.60 - 0.10 * t * t, 1.86 - i * 0.03 + 0.05 * (1 - i) * t - 0.05 * t * t) for t in np.linspace(0, 3.0, 8)], [0.005, 0.005, 0.0045, 0.004, 0.0035, 0.003, 0.002, 0.001], [m['thread']], 'Head', 5)
    # The tongue is an endless paper receipt
    strip, faces, n = [], [], 34
    for i in range(n):
        t = i / (n - 1)
        x, y, z = 0.03 * math.sin(t * 7), 0.50 + 0.17 * math.sin(min(t * 2.2, 1.0) * 1.6) - 0.10 * t + 0.03 * math.sin(t * 13), 1.74 - 0.95 * max(t - 0.12, 0)
        for s in (-1, 1):
            strip.append((x + s * 0.062 * (1 + 0.02 * math.sin(i * 5)), y + s * 0.012 * math.sin(t * 9), z))
    for i in range(n - 1):
        faces.append((2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2))
    add_mesh('Receipt', strip + [(a, b - 0.004, c) for a, b, c in strip], faces + [tuple(j + 2 * n for j in f[::-1]) for f in faces], [paper], None, 'Jaw')
    for i in range(3, n - 2):
        a, b = np.array(strip[2 * i]), np.array(strip[2 * i + 1])
        if i % 5:
            tube('Print', [a * 0.86 + b * 0.14 + [0, 0.004, 0], a * (0.3 + 0.13 * (i % 3)) + b * (0.7 - 0.13 * (i % 3)) + [0, 0.004, 0]], 0.0045, [ink], 'Jaw', 4)

    a = ((0.36, 0.02, 1.50), (0.52, -0.08, 1.02), (0.44, 0.22, 0.58))
    l = ((0.19, -0.18, 0.78), (0.25, 0.08, 0.46), (0.21, -0.14, 0.14))
    for side in 'LR':
        arm(side, side, fur, fur, m['bone'], *a, r=(0.095, 0.068, 0.075), hand=1.25, seed=500 + ord(side), reach=0.26)
        leg(side, side, fur, pale, pale, *l, r=(0.14, 0.085, 0.075), seed=520 + ord(side), claws=m['bone'])
    bones = biped_bones(head, {'L': a, 'R': a}, {'L': l, 'R': l})
    bones['Tail'] = ((0, -0.34, 0.80), (0, -0.7, 1.0), 'Spine')
    return bones


def dino():
    m = common()
    hide = skin('Hide', hexa('2F6324'), hexa('0B1608'), rough=0.8, grime=0.9, stains=0.45, stain=(0.10, 0.02, 0.015), weave=0.7, bump=0.8)
    belly = skin('Belly', hexa('A9A868'), hexa('2C2510'), rough=0.9, grime=0.9, stains=0.6, stain=(0.22, 0.02, 0.02), weave=0.4, bump=0.6)
    ink = skin('StampInk', (0.48, 0.015, 0.02), (0.10, 0.0, 0.0), rough=0.18, grime=0.5, bump=0.3)
    wood = skin('Wood', hexa('6B4423'), hexa('1C0F06'), rough=0.6, grime=0.9, bump=0.5)
    ember = skin('IrisOrange', (0.95, 0.4, 0.05), rough=0.2, grime=0, glow=(1.0, 0.30, 0.03))

    def front(p):
        return ellipsoid(p, (0, 0.36, 1.05), (0.27, 0.26, 0.52))

    def body(p):
        d = ellipsoid(p, (0, 0.02, 1.02), (0.42, 0.40, 0.44))
        d = union(d, ellipsoid(p, (0, 0.04, 1.46), (0.32, 0.28, 0.27)), 0.18)
        d = union(d, capsule(p, (0, 0.05, 1.50), (0, 0.13, 1.90), 0.22, 0.19), 0.12)
        d = union(d, capsule(p, (0, -0.22, 0.90), (0, -0.62, 0.66), 0.30, 0.18), 0.14)
        for s in (-1, 1):
            d = union(d, ellipsoid(p, (s * 0.27, -0.02, 0.78), (0.19, 0.24, 0.22)), 0.10)
        inside = np.clip(-front(p) * 8, 0, 1)
        d = d + inside * 0.013 * np.abs(np.sin(p[..., 2] * 30))
        d = d + noise(p, 6, 3) * 0.015 + noise(p, 22, 4) * 0.005 + cracks(p, 4, 0.022, 21, 0.03, 0.2)
        return cut(d, wound(p), 0.012)

    def wound(p):
        return ellipsoid(turn(p, (-0.24, 0.30, 1.18), y=-28), (0, 0, 0), (0.07, 0.15, 0.17)) + noise(p, 20, 71) * 0.018

    sculpt('Body', body, (-0.54, -0.86, 0.46), (0.54, 0.50, 2.12), 0.0115 * (1.5 if DRAFT else 1), 8000, [hide, belly, m['flesh']], lambda c: np.where(wound(c) < 0.006, 2, np.where(front(c) < 0, 1, 0)), 'Spine')
    for i in range(4):
        z = 1.08 + i * 0.062
        tube('Rib', [(-0.20 + math.sin(t) * 0.12, 0.10 + math.cos(t) * 0.14, z) for t in np.linspace(-1.3, 1.3, 12)], 0.012, [m['bone']], 'Spine', 6)

    def tail(p):
        d = union(capsule(p, (0, -0.52, 0.70), (0, -1.02, 0.50), 0.20, 0.12), capsule(p, (0, -1.02, 0.50), (0, -1.42, 0.62), 0.12, 0.07), 0.08)
        return d + noise(p, 8, 6) * 0.012 + 0.008 * np.sin(p[..., 1] * 48)
    sculpt('TailMesh', tail, (-0.3, -1.56, 0.26), (0.3, -0.28, 1.0), 0.012, 1700, [hide], None, 'Tail')
    at = place((0, -1.45, 0.63), x=78)
    lathe('Handle', [(0.001, -0.10), (0.05, -0.09), (0.045, 0.02), (0.06, 0.06), (0.17, 0.09), (0.18, 0.11), (0.18, 0.15), (0.001, 0.15)], [wood], 'Tail', at, 26)
    lathe('Pad', [(0.165, 0.15), (0.168, 0.185), (0.155, 0.19), (0.001, 0.19)], [ink], 'Tail', at, 26)

    head = Head((0, 0.18, 2.05), 0.95, [(-0.185, 0.135, 0.075), (0.185, 0.145, 0.088)], grin=0.55, mouth=-0.13, snout=0.26, hole=(-0.29, 0.02, 0.24, 0.12), seed=600, open=25)
    head.build(m, hide, jaw=belly, teeth=15, fang=0.10, spread=76, iris=[ember], tris=8000)
    for s in (-1, 1):
        ball('Nostril', head.world((s * 0.070, 0.552, 0.020)), 0.015, [m['dark']], 'Head', None, 12)
    # Plates down the back, soaked in stamp ink
    spine = [(0.02, 2.44, 0.13), (-0.12, 2.33, 0.17), (-0.20, 2.12, 0.18), (-0.23, 1.90, 0.20), (-0.27, 1.68, 0.22), (-0.32, 1.46, 0.22), (-0.38, 1.24, 0.22), (-0.46, 1.04, 0.20), (-0.60, 0.88, 0.17), (-0.80, 0.72, 0.13)]
    for i, (y, z, size) in enumerate(spine):
        lathe('Plate', [(size * 0.52, -0.05), (size * 0.50, 0.03), (size * 0.36, size * 0.45), (size * 0.16, size * 0.86), (0.002, size * 1.05)], [ink if i % 2 else hide], 'Head' if i < 2 else 'Tail' if i > 8 else 'Spine',
              place((0, y, z), x=min(12 + i * 9, 62), z=3 * (-1) ** i, scale=(0.22, 1, 1)), 14)

    a = ((0.34, 0.12, 1.56), (0.46, 0.18, 1.28), (0.36, 0.42, 1.20))
    l = ((0.25, -0.04, 0.80), (0.31, 0.12, 0.44), (0.27, -0.10, 0.16))
    for side in 'LR':
        arm(side, side, hide, hide, m['bone'], *a, r=(0.09, 0.062, 0.058), hand=0.95, fingers=3, seed=700 + ord(side))
        leg(side, side, hide, hide, hide, *l, r=(0.19, 0.12, 0.10), foot=1.22, seed=720 + ord(side), claws=m['bone'])
    bones = biped_bones(head, {'L': a, 'R': a}, {'L': l, 'R': l}, 0.70, 1.8)
    bones['Tail'] = ((0, -0.50, 0.72), (0, -1.0, 0.55), 'Spine')
    return bones


def raja():
    m = common()
    colors = [('C9930F', '2E1B08'), ('54307A', '130A1C'), ('8E1A14', '1C0606'), ('3C7A2C', '0B1608'), ('B3A47E', '3A2614')]
    cloth = [skin('Patch%d' % i, hexa(a), hexa(b), rough=0.95, grime=0.95, stains=0.6, stain=(0.10, 0.015, 0.015), weave=0.6, bump=0.7) for i, (a, b) in enumerate(colors)]
    gold = skin('Gold', hexa('9A6F1E'), hexa('1E1206'), rough=0.35, metal=0.9, grime=0.9, rust=0.5, bump=0.3)
    red = skin('IrisRed', (0.9, 0.08, 0.02), rough=0.2, grime=0, glow=(1.0, 0.07, 0.02))
    rng = np.random.default_rng(7)
    blobs = []
    for i in range(17):
        t, a = i / 16, i * 2.4
        w = 0.34 * math.sin(math.pi * (0.25 + 0.62 * t)) + 0.04
        blobs.append(((math.cos(a) * w, math.sin(a) * w * 0.75, 0.80 + t * 1.05), rng.uniform(0.17, 0.26)))

    def body(p):
        d = capsule(p, (0, 0, 0.85), (0, 0, 1.85), 0.30, 0.32)
        for c, r in blobs:
            d = union(d, length(p - vec(*c)) - r, 0.055)
        d = union(d, capsule(p, (0, 0.02, 1.85), (0, 0.16, 2.12), 0.20, 0.16), 0.10)
        return d + noise(p, 7, 3) * 0.018 + noise(p, 22, 4) * 0.006 + cracks(p, 3.6, 0.03, 21, 0.035, 0.5)

    def patch(c):
        return np.argmin([length(c - vec(*b)) - r for b, r in blobs], axis=0) % 5

    sculpt('Body', body, (-0.80, -0.70, 0.46), (0.80, 0.70, 2.34), 0.0125 * (1.5 if DRAFT else 1), 9000, cloth, patch, 'Spine')
    # Faces of the other mascots, swallowed by the body
    for i, (c, size, eyes, k) in enumerate((((-0.30, 0.36, 1.62), 0.60, [(-0.15, 0.08, 0.10), (0.15, 0.08, 0.085)], 0), ((0.30, 0.40, 1.22), 0.66, [(-0.15, 0.08, 0.09), (0.16, 0.08, 0.11)], 3), ((-0.16, 0.44, 0.96), 0.48, [(-0.15, 0.08, 0.10), (0.15, 0.08, 0.10)], 1))):
        Head(c, size, eyes, seed=800 + i * 20, open=26, bones=('Spine', 'Spine')).build(m, cloth[k], tris=2400, teeth=8, fang=0.11, voxel=0.013, iris=[red])
    # Arms that never found an owner
    for i, (root, tip) in enumerate((((0.42, 0.18, 1.75), (0.66, 0.55, 1.98)), ((-0.50, 0.05, 1.10), (-0.84, 0.36, 1.02)), ((0.10, -0.45, 1.70), (0.22, -0.86, 2.05)))):
        root, tip = np.array(root), np.array(tip)
        path = [root + (tip - root) * t + np.array([0, 0, 0.10 * math.sin(t * math.pi)]) for t in np.linspace(0, 1, 9)]
        tube('Stray', path, np.linspace(0.075, 0.045, 9), [cloth[(i * 2 + 1) % 5]], 'Spine', 10)
        d = (tip - root) / np.linalg.norm(tip - root)
        for f in range(4):
            spread = np.array([(f - 1.5) * 0.035, 0, (1.5 - f) * 0.02])
            tooth(tip - d * 0.02 + spread * 0.6, tip + d * 0.17 + spread * 2 + [0, 0, -0.05], 0.018, [m['bone']], 'Spine', 0.0)
    for i in range(9):
        a = i * 0.7
        tube('Vein', [(math.cos(a + t) * (0.44 + 0.06 * math.sin(t * 5)), math.sin(a + t) * (0.40 + 0.05 * math.sin(t * 4 + i)), 0.80 + i * 0.12 + 0.25 * t) for t in np.linspace(0, 1.5, 16)], 0.014, [m['flesh'] if i % 2 else m['thread']], 'Spine', 6)

    head = Head((0, 0.22, 2.36), 1.12, [(-0.17, 0.05, 0.085), (0.17, 0.06, 0.105), (0.0, 0.205, 0.062)], grin=1.1, mouth=-0.16, hole=(0.29, 0.10, 0.22, 0.12), seed=900, open=29)
    head.build(m, cloth[4], teeth=13, fang=0.125, spread=66, iris=[red], tris=8000)
    lathe('Band', [(0.262, 0), (0.285, 0.0), (0.288, 0.055), (0.268, 0.06), (0.262, 0)], [gold], 'Head', place((0.03, 0.20, 2.66), x=-7, y=8), 40)
    for i in range(9):
        if i == 3:
            continue
        a = i * 2 * math.pi / 9
        base = place((0.03, 0.20, 2.66), x=-7, y=8)
        high = 0.30 if i % 2 else 0.20
        tooth(base @ Vector((math.cos(a) * 0.275, math.sin(a) * 0.275, 0.03)), base @ Vector((math.cos(a) * 0.31, math.sin(a) * 0.31, high)), 0.042, [gold], 'Head', 0.0)
    A = {'L': ((0.55, 0.05, 1.78), (0.80, -0.05, 1.22), (0.70, 0.25, 0.70)), 'R': ((0.52, 0.02, 1.70), (0.76, 0.0, 1.18), (0.74, 0.18, 0.62))}
    L = {'L': ((0.26, 0.0, 0.88), (0.31, 0.07, 0.48), (0.28, -0.04, 0.15)), 'R': ((0.26, 0.0, 0.88), (0.30, 0.04, 0.46), (0.29, -0.02, 0.15))}
    arm('L', 'L', cloth[1], cloth[1], m['bone'], *A['L'], r=(0.13, 0.095, 0.10), hand=1.7, seed=940, reach=0.25)
    arm('R', 'R', cloth[0], cloth[4], m['bone'], *A['R'], r=(0.12, 0.085, 0.10), hand=1.5, seed=950, reach=0.24)
    leg('L', 'L', cloth[3], cloth[3], cloth[3], *L['L'], r=(0.18, 0.13, 0.12), foot=1.25, seed=960, claws=m['bone'])
    leg('R', 'R', cloth[2], m['dark'], m['dark'], *L['R'], r=(0.17, 0.12, 0.12), foot=1.2, seed=970)
    return biped_bones(head, A, L, 0.80, 2.0)


def bus_paint():
    return skin('BusPaint', hexa('7E1712'), hexa('170605'), rough=0.45, metal=0.1, grime=0.9, rust=0.85, stains=0.3, bump=0.5), skin('BusCream', hexa('B3A47E'), hexa('33200F'), rough=0.5, grime=0.95, rust=0.8, bump=0.5)


def insect_leg(m, s, y, z, bone, reach=0.42):
    knee, foot = np.array([s * (0.86 + reach), y + 0.05, z + 0.12]), np.array([s * (0.80 + reach * 1.1), y + 0.10, 0.02])
    tube('Leg', [(s * 0.80, y, z), (s * (0.84 + reach * 0.5), y + 0.02, z + 0.12), knee], [0.085, 0.065, 0.055], [m['metal']], bone, 9)
    ball('Knee', knee, 0.075, [m['flesh']], bone, None, 14)
    tooth(knee, foot, 0.055, [m['bone']], bone, 0.05)


def ulat():
    m = common()
    paint, cream = bus_paint()
    amber = skin('Sign', (1.0, 0.55, 0.12), rough=0.4, grime=0, glow=(1.0, 0.42, 0.06))
    head_lamp = skin('HeadLamp', (0.95, 0.85, 0.6), rough=0.15, grime=0.2, glow=(0.85, 0.62, 0.30))
    red = skin('IrisRed', (0.9, 0.08, 0.02), rough=0.2, grime=0, glow=(1.0, 0.07, 0.02))
    eyes = ((-0.52, 1.62, 0.21), (0.53, 1.66, 0.25))

    def lip(p):
        return 0.98 + 0.42 * p[..., 0] ** 2

    def shell(p):
        d = box(p, (0, -0.02, 1.36), (0.98, 0.66, 0.92), 0.26)
        d = union(d, ellipsoid(p, (0, 0.52, 1.02), (0.78, 0.36, 0.42)), 0.22)
        for x, z, r in eyes:
            d = union(d, length(p - vec(x, 0.56, z)) - r * 1.25, 0.14)
            s = np.sign(x)
            d = union(d, capsule(p, (x - s * r * 1.2, 0.86, z + r * 0.62), (x + s * r * 1.2, 0.72, z + r * 1.5), 0.075, 0.05), 0.08)
        # Panel seams
        for z in (1.98, 1.32):
            d = d + 0.018 * np.exp(-((p[..., 2] - z) / 0.012) ** 2)
        return d + noise(p, 3, 3) * 0.035 + noise(p, 9, 4) * 0.008 + cracks(p, 2.4, 0.03, 21, 0.03, 0.3)

    def mouth(p):
        return ellipsoid(p, (0, 0.46, 0.98), (0.80, 0.62, 0.34))

    def upper(p):
        d = shell(p)
        for x, z, r in eyes:
            d = cut(d, ellipsoid(p, (x, 0.95, z), (r * 1.02, 0.36, r * 0.95)), 0.04)
        d = cut(d, mouth(p), 0.03)
        return np.maximum(d, np.where(p[..., 1] > -0.05, lip(p) + 0.02 - p[..., 2] + noise(p, 5, 6) * 0.02, -1))

    def lower(p):
        d = cut(shell(p) - 0.006, mouth(p), 0.03)
        return np.maximum(np.maximum(d, p[..., 2] - lip(p) + 0.03), -0.03 - p[..., 1])

    v = 0.021 * (1.4 if DRAFT else 1)
    sculpt('Front', upper, (-1.2, -0.85, 0.30), (1.2, 1.15, 2.45), v, 9000, [paint, cream, m['flesh']], lambda c: np.where(mouth(c) < 0.02, 2, np.where(c[:, 2] > 1.98, 1, 0)), 'Head')
    sculpt('Bumper', lower, (-1.2, -0.12, 0.25), (1.2, 1.15, 1.5), v, 4500, [paint, m['flesh']], lambda c: np.where(mouth(c) < 0.02, 1, 0), 'Jaw')
    jaws = [kit.parts[-1][0]]
    rng = np.random.default_rng(5)
    for row in (1, -1):
        mark = len(kit.parts)
        bone, n = ('Head', 15) if row > 0 else ('Jaw', 14)
        spots = []
        for i in range(n):
            a = math.radians(68) * (2 * i / (n - 1) - 1)
            x, y = math.sin(a) * 0.72, 0.34 + math.cos(a) * 0.46
            spots.append(np.array([x, y, 0.98 + 0.42 * x * x + (0.03 if row > 0 else -0.05)]))
        tube('Gum', spots, 0.06, [m['flesh']], bone, 8)
        for i, p in enumerate(spots):
            long = rng.uniform(0.20, 0.36) * (0.6 + 0.4 * math.cos(math.radians(68) * (2 * i / (n - 1) - 1)))
            tooth(p, p + np.array([rng.uniform(-0.03, 0.03), 0.02, -row * long]), 0.047 * rng.uniform(0.85, 1.2), [m['bone']], bone, 0.04)
        if row < 0:
            jaws += [part[0] for part in kit.parts[mark:]]
    tube('Tongue', [(0.06 * math.sin(t * 5), 0.0 + 0.75 * t, 0.80 + 0.05 * math.sin(t * 4)) for t in np.linspace(0, 1, 10)], [0.14, 0.17, 0.18, 0.18, 0.17, 0.16, 0.14, 0.11, 0.08, 0.03], [m['flesh']], 'Jaw', 12)
    jaws.append(kit.parts[-1][0])
    hinge = Vector((0, -0.05, 1.05))
    kit.moves.append((jaws, Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-15), 4, 'X') @ Matrix.Translation(-hinge)))
    for x, z, r in eyes:
        c = np.array([x, 0.60, z])
        ball('Lamp', c, r * 0.86, [m['eye']], 'Head', None, 30)
        gaze = place(c, x=-95, z=5 * np.sign(x))
        for deg, lift, mat in ((40, 1.006, head_lamp), (24, 1.02, m['dark']), (9, 1.035, red)):
            lathe('Iris', [(math.sin(a) * r * 0.86 * lift + 1e-4, math.cos(a) * r * 0.86 * lift) for a in np.linspace(math.radians(deg), 0, 5)], [mat], 'Head', gaze, 26)
    # The destination board still says 0
    sculpt('Board', lambda p: box(p, (0, 0.66, 2.10), (0.60, 0.07, 0.15), 0.03) + noise(p, 9, 8) * 0.008, (-0.72, 0.5, 1.88), (0.72, 0.8, 2.32), 0.022, 700, [m['dark']], None, 'Head')
    curve = bpy.data.curves.new('Text', 'FONT')
    curve.body, curve.size, curve.align_x, curve.align_y, curve.extrude = 'TAMAN 0', 0.25, 'CENTER', 'CENTER', 0.006
    text = bpy.data.objects.new('Text', curve)
    bpy.context.collection.objects.link(text)
    letters = bpy.data.meshes.new_from_object(text)
    bpy.data.objects.remove(text)
    add_mesh('Letters', [(-p.co.x * -1, 0.742 - p.co.z, 2.10 + p.co.y) for p in letters.vertices], [tuple(f.vertices) for f in letters.polygons], [amber], None, 'Head', False)
    for s in (-1, 1):
        tube('Feeler', [(s * (0.45 + 0.28 * t), 0.35 + 0.5 * t, 2.22 + 0.55 * math.sin(t * 2.3)) for t in np.linspace(0, 1, 12)], np.linspace(0.045, 0.012, 12), [m['metal']], 'Head', 8)
        ball('Mirror', (s * 0.73, 0.85, 2.62), 0.06, [m['flesh']], 'Head', None, 14)
        insect_leg(m, s, 0.15, 0.62, 'Head')
        insect_leg(m, s, -0.40, 0.62, 'Head')
    return {'Root': ((0, 0, 0.2), (0, 0, 0.6), None), 'Head': ((0, 0, 1.35), (0, 0, 1.9), 'Root'), 'Jaw': (tuple(hinge), (0, 0.6, 0.8), 'Head')}


def ulat_segment():
    m = common()
    paint, cream = bus_paint()
    window = skin('Window', (0.45, 0.32, 0.12), (0.05, 0.03, 0.02), rough=0.12, grime=1.0, stains=0.5, bump=0.05, glow=(0.30, 0.13, 0.03))

    def pane(p):
        q = np.stack([np.abs(p[..., 0]), p[..., 1], p[..., 2]], -1)
        return np.minimum(box(q, (0.95, 0.24, 1.58), (0.13, 0.17, 0.25), 0.06), box(q, (0.95, -0.24, 1.58), (0.13, 0.17, 0.25), 0.06))

    def shell(p):
        d = box(p, (0, 0, 1.28), (0.90, 0.60, 0.80), 0.28)
        d = d - 0.05 * np.cos(p[..., 1] * 5.2)
        for z in (1.98, 1.22):
            d = d + 0.02 * np.exp(-((p[..., 2] - z) / 0.014) ** 2)
        d = d + noise(p, 3, 13) * 0.035 + noise(p, 9, 14) * 0.008 + cracks(p, 2.6, 0.03, 31, 0.03, 0.3)
        return cut(d, pane(p), 0.02)

    sculpt('Shell', shell, (-1.15, -0.85, 0.30), (1.15, 0.85, 2.30), 0.022 * (1.4 if DRAFT else 1), 5000, [paint, cream, window], lambda c: np.where(pane(c) < 0.012, 2, np.where((c[:, 2] > 1.22) & (c[:, 2] < 1.98), 1, 0)), 'Root')
    for s in (-1, 1):
        for y in (0.24, -0.24):  # a passenger's hand on every pane
            palm = np.array([s * 0.86, y, 1.48])
            ball('Palm', palm, 0.045, [m['dark']], 'Root', None, 10)
            for f in range(4):
                tube('Finger', [palm, palm + [s * 0.012, (f - 1.5) * 0.030, 0.07], palm + [s * 0.010, (f - 1.5) * 0.045, 0.13]], [0.014, 0.012, 0.007], [m['dark']], 'Root', 5)
        insect_leg(m, s, 0.0, 0.62, 'Root')
    tube('Gangway', [(0, -0.95, 1.2), (0, -0.7, 1.2), (0, 0.7, 1.2), (0, 0.95, 1.2)], 0.52, [m['flesh']], 'Root', 18)
    return {'Root': ((0, 0, 0.2), (0, 0, 0.6), None)}


def mimic():
    """A ticket clerk that is not one. The thin bones for the long limbs and neck wait inside the uniform:
    the Hand, Foot and Neck bones slide out, and the two halves of the porcelain mask swing open."""
    m = common()
    cloth = skin('Uniform', hexa('2C3442'), hexa('0B0A0C'), rough=0.95, grime=1.0, stains=0.55, stain=(0.10, 0.02, 0.015), weave=0.6, bump=0.55)
    trousers = skin('Trousers', hexa('23252B'), hexa('0A0808'), rough=0.95, grime=1.0, weave=0.6, bump=0.55)
    shirt = skin('Shirt', hexa('A39B84'), hexa('2E2015'), rough=0.9, grime=1.0, stains=0.6, weave=0.4, bump=0.4)
    glove = skin('Glove', hexa('B9AF97'), hexa('3A2718'), rough=0.9, grime=1.0, stains=0.5, bump=0.4, scale=2)
    skinny = skin('Skin', (0.42, 0.33, 0.28), (0.14, 0.04, 0.035), rough=0.42, grime=0.9, stains=0.5, bump=0.6, scale=2.5)
    mask = skin('Porcelain', hexa('CDBFA6'), hexa('4A3826'), rough=0.30, grime=0.8, bump=0.12, scale=2.5)
    blush = skin('Blush', hexa('A05A48'), hexa('4A2A20'), rough=0.35, grime=0.6, bump=0.12, scale=2.5)
    lips = skin('Lips', hexa('6E1712'), hexa('250606'), rough=0.3, grime=0.5, bump=0.1, scale=2.5)
    brass = skin('Brass', hexa('8C6C2C'), hexa('2A1C0A'), rough=0.35, metal=0.9, grime=0.7, bump=0.2)
    glow = skin('Glow', (0.9, 0.8, 0.6), rough=0.2, grime=0.0, bump=0.0, glow=(1.0, 0.62, 0.30))
    v = 1.5 if DRAFT else 1

    def coat(p):
        d = capsule(p, (0, 0.0, 1.02), (0, 0.05, 1.42), 0.155, 0.185)
        d = union(d, capsule(p, (-0.18, 0.03, 1.46), (0.18, 0.03, 1.46), 0.085), 0.09)
        d = union(d, ellipsoid(p, (0, -0.07, 1.38), (0.17, 0.13, 0.20)), 0.08)  # the hump
        skirt = capsule(p, (0, 0.0, 1.02), (0, 0.0, 0.74), 0.165, 0.205)
        d = union(d, skirt, 0.05)
        q = p.copy()
        q[..., 1] *= 1.0
        d = d + 0.006 * np.sin(p[..., 2] * 34 + noise(p, 6, 3) * 4) * smooth(np.abs(p[..., 2] - 1.12), 0.24, 0.02)
        d = d + 0.010 * np.sin(np.arctan2(p[..., 0], p[..., 1]) * 9 + noise(p, 4, 5) * 2) * smooth(p[..., 2], 1.0, 0.72)
        # Open front with a lapel
        d = d + 0.014 * np.exp(-((np.abs(p[..., 0]) - 0.055 - np.maximum(p[..., 2] - 1.22, 0) * 0.16) / 0.008) ** 2) * smooth(p[..., 1], 0.05, 0.12)
        d = d + noise(p, 9, 6) * 0.007 + cracks(p, 6, 0.012, 7, 0.04, 0.1)
        return np.maximum(d, 0.70 - p[..., 2] + noise(p, 26, 8) * 0.03)

    def front(c):
        open_ = (np.abs(c[:, 0]) < 0.045 + np.maximum(c[:, 2] - 1.22, 0) * 0.16) & (c[:, 1] > 0.10) & (c[:, 2] > 1.20)
        return np.where(open_, 1, 0)

    def coat_weights(q):
        w = smooth(q[:, 2], 0.92, 1.12)
        return {'Spine': w, 'Root': 1 - w}

    sculpt('Coat', coat, (-0.34, -0.30, 0.62), (0.34, 0.32, 1.64), 0.0095 * v, 5200, [cloth, shirt], front, coat_weights)
    tube('Tie', [(0.0, 0.225, 1.50), (0.006, 0.246, 1.42), (-0.004, 0.246, 1.32), (0.012, 0.235, 1.20)], [0.016, 0.022, 0.028, 0.012], [lips], 'Spine', 7)
    for z in (1.16, 1.06, 0.96):
        for s in (-1, 1):
            ball('Button', (s * 0.052, 0.178 - (1.16 - z) * 0.02, z), 0.013, [brass], 'Spine', None, 10)
    for s in (-1, 1):
        sculpt('Epaulette', lambda p, s=s: box(p, (s * 0.19, 0.03, 1.548), (0.075, 0.05, 0.012), 0.01) + noise(p, 20, 4) * 0.004, (s * 0.19 - 0.1, -0.05, 1.51), (s * 0.19 + 0.1, 0.11, 1.59), 0.008 * v, 260, [brass], None, 'Spine')
    sculpt('Badge', lambda p: box(p, (0.10, 0.215, 1.36), (0.038, 0.012, 0.016), 0.006), (0.04, 0.18, 1.32), (0.16, 0.25, 1.40), 0.006 * v, 160, [brass], None, 'Spine')

    A = {'R': ((0.235, 0.02, 1.47), (0.300, -0.01, 1.17), (0.315, 0.07, 0.88)), 'L': ((0.235, 0.02, 1.45), (0.305, 0.0, 1.15), (0.310, 0.09, 0.87))}
    L = {'R': ((0.095, 0.0, 0.96), (0.110, 0.035, 0.52), (0.110, 0.0, 0.10)), 'L': ((0.095, 0.0, 0.96), (0.115, 0.03, 0.52), (0.125, -0.02, 0.10))}
    for side, s, seed in (('R', 1, 20), ('L', -1, 40)):
        a, b, c = [np.array((s * q[0], q[1], q[2])) for q in A[side]]

        def sleeve(p):
            d = union(capsule(p, a, b, 0.078, 0.060), capsule(p, b, c, 0.060, 0.062), 0.04)
            d = d + 0.006 * np.sin(p[..., 2] * 70 + noise(p, 7, seed) * 3) * smooth(np.abs(p[..., 2] - b[2]), 0.22, 0.02)
            d = d + noise(p, 10, seed + 1) * 0.006
            d = np.maximum(d, c[2] + 0.02 - p[..., 2] + noise(p, 34, seed + 3) * 0.02)
            return cut(d, capsule(p, c + (b - c) * 0.35, c - (b - c) * 0.2, 0.044), 0.0)

        pts = np.array([a, b, c])
        sculpt('Sleeve' + side, sleeve, pts.min(0) - 0.12, pts.max(0) + 0.12, 0.0075 * v, 1500, [cloth], None, bend_weights('Arm' + side, 'Fore' + side, b[2], 0.05))
        along = (c - b) / np.linalg.norm(c - b)

        def hand(p):
            d = capsule(p, b + along * 0.02, c, 0.023, 0.019)
            for t in (0.25, 0.6, 0.95):
                d = union(d, ellipsoid(p, b + (c - b) * t, (0.028, 0.028, 0.022)), 0.012)
            palm = c + along * 0.055
            d = union(d, ellipsoid(p, palm, (0.022, 0.040, 0.052)), 0.02)
            for i in range(4):
                t = i / 3 - 0.5
                k0 = palm + along * 0.035 + np.array([0, t * 0.062, 0])
                k1 = k0 + along * 0.075 + np.array([s * 0.012, t * 0.03, 0])
                k2 = k1 + along * 0.080 + np.array([-s * 0.012, 0.016 + t * 0.02, 0])
                d = union(d, union(capsule(p, k0, k1, 0.0125, 0.0100), capsule(p, k1, k2, 0.0105, 0.0035), 0.004), 0.010)
            t0 = palm + np.array([-s * 0.008, 0.032, 0.0])
            t1 = t0 + np.array([-s * 0.012, 0.045, -0.035])
            return union(d, union(capsule(p, t0, t1, 0.0125, 0.0105), capsule(p, t1, t1 + np.array([0, 0.018, -0.055]), 0.0105, 0.0035), 0.004), 0.010) + noise(p, 40, seed + 5) * 0.0015

        lo, hi = np.minimum(b, c) - 0.10, np.maximum(b, c) + 0.10
        lo[2] -= 0.18
        sculpt('Hand' + side, hand, lo, hi, 0.0046 * v, 2600, [glove, skinny], lambda q, c=c: np.where(q[:, 2] < c[2] - 0.005, 0, 1), 'Hand' + side)
        ha, hb, hc = [np.array((s * q[0], q[1], q[2])) for q in L[side]]

        def trouser(p):
            d = union(capsule(p, ha, hb, 0.098, 0.076), capsule(p, hb, hc, 0.076, 0.082), 0.05)
            d = d + 0.007 * np.sin(p[..., 2] * 60 + noise(p, 6, seed) * 3.5) * smooth(p[..., 2], 0.62, 0.12)
            d = d + noise(p, 9, seed + 6) * 0.007
            d = np.maximum(d, 0.095 - p[..., 2] + noise(p, 30, seed + 7) * 0.02)
            return cut(d, capsule(p, hc + (hb - hc) * 0.35, hc - (hb - hc) * 0.2, 0.060), 0.0)

        pts = np.array([ha, hb, hc])
        sculpt('Leg' + side, trouser, pts.min(0) - 0.13, pts.max(0) + 0.13, 0.0085 * v, 1400, [trousers], None, bend_weights('Leg' + side, 'Shin' + side, hb[2], 0.06))

        def shoe(p):
            d = capsule(p, hb - (hb - hc) * 0.05, (hc[0], hc[1], 0.10), 0.030, 0.026)
            d = union(d, ellipsoid(p, hb + (hc - hb) * 0.5, (0.036, 0.036, 0.05)), 0.02)
            d = union(d, capsule(p, (hc[0], hc[1], 0.09), (hc[0], hc[1] - 0.01, 0.055), 0.046, 0.050), 0.02)
            d = union(d, ellipsoid(p, (hc[0] + s * 0.012, hc[1] + 0.105, 0.048), (0.052, 0.125, 0.048)), 0.035)
            return np.maximum(d, 0.003 - p[..., 2]) + noise(p, 16, seed + 8) * 0.003

        sculpt('Shoe' + side, shoe, (hc[0] - 0.10, hc[1] - 0.12, -0.02), (hc[0] + 0.10, hc[1] + 0.28, hb[2] + 0.05), 0.0065 * v, 1700, [m['dark'], skinny], lambda q: np.where(q[:, 2] < 0.13, 0, 1), 'Foot' + side)

    c = np.array([0, 0.135, 1.775])

    def neck(p):
        d = capsule(p, (0, 0.02, 1.26), (0, 0.10, 1.70), 0.044, 0.036)
        for i in range(9):  # vertebrae
            t = i / 8
            d = union(d, ellipsoid(p, (0, 0.02 + 0.08 * t - 0.026, 1.28 + 0.40 * t), (0.024, 0.030, 0.016)), 0.012)
        for k in (-1, 1):  # sinews
            d = union(d, capsule(p, (k * 0.034, 0.05, 1.26), (k * 0.022, 0.135, 1.69), 0.011, 0.008), 0.008)
        return d + noise(p, 30, 60) * 0.003

    sculpt('Neck', neck, (-0.10, -0.10, 1.18), (0.10, 0.22, 1.76), 0.0062 * v, 2200, [skinny], None, 'Neck')
    tube('Collar', [(0.082 * math.cos(a), 0.065 + 0.078 * math.sin(a), 1.555 - 0.018 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 17)], 0.019, [shirt], 'Spine', 7, False)

    # The thing behind the mask: a narrow skull that is almost only mouth
    def skull(p):
        d = ellipsoid(p, c + (0, -0.012, 0.030), (0.083, 0.100, 0.112))
        d = union(d, ellipsoid(p, c + (0, 0.045, -0.005), (0.055, 0.060, 0.050)), 0.03)
        for s in (-1, 1):
            d = cut(d, ellipsoid(p, c + (s * 0.036, 0.092, 0.052), (0.021, 0.030, 0.017)), 0.012)
        d = cut(d, ellipsoid(p, c + (0, 0.075, -0.050), (0.056, 0.085, 0.040)), 0.012)
        return d + noise(p, 26, 61) * 0.004 + cracks(p, 13, 0.008, 62, 0.05, 0.4)

    sculpt('Skull', skull, c - (0.12, 0.14, 0.13), c + (0.12, 0.15, 0.17), 0.0050 * v, 4200, [skinny, m['flesh']], lambda q: np.where((q[:, 2] < c[2] - 0.018) & (q[:, 1] > c[1] - 0.005), 1, 0), 'Head')

    def jaw(p):
        d = union(capsule(p, c + (-0.062, -0.005, -0.055), c + (-0.030, 0.095, -0.090), 0.020, 0.018), capsule(p, c + (0.062, -0.005, -0.055), c + (0.030, 0.095, -0.090), 0.020, 0.018), 0.01)
        d = union(d, capsule(p, c + (-0.030, 0.095, -0.090), c + (0.030, 0.095, -0.090), 0.020), 0.012)
        d = union(d, ellipsoid(p, c + (0, 0.035, -0.098), (0.055, 0.070, 0.014)), 0.02)
        return d + noise(p, 26, 63) * 0.003

    sculpt('Jaw', jaw, c - (0.12, 0.06, 0.15), c + (0.12, 0.14, 0.0), 0.0050 * v, 1900, [skinny, m['flesh']], lambda q: np.where(np.abs(q[:, 0]) < 0.034, 1, 0), 'Jaw')
    rng = np.random.default_rng(66)
    for row, (n, reach) in enumerate(((13, 1.0), (9, 0.74))):
        for i in range(n):
            a = (i / (n - 1) - 0.5) * 2.5
            x, y = math.sin(a) * 0.056 * reach, 0.028 + math.cos(a) * 0.080 * reach
            long = rng.uniform(0.034, 0.062) * (1.15 if abs(a) < 0.9 else 0.8)
            up, low = c + (x, y, -0.012), c + (x * 0.94, y - 0.002, -0.082)
            tooth(up, up + (x * 0.10, 0.010, -long), 0.0058, [m['bone']], 'Head', 0.006)
            tooth(low, low + (x * 0.10, 0.010, long), 0.0058, [m['bone']], 'Jaw', 0.006)
    tube('Tongue', [c + (0.010 * math.sin(t * 6), -0.02 + 0.10 * t, -0.080 + 0.012 * math.sin(t * 4)) for t in np.linspace(0, 1, 8)], [0.020, 0.026, 0.026, 0.024, 0.020, 0.015, 0.010, 0.003], [m['flesh']], 'Jaw', 10)
    for s in (-1, 1):
        ball('Eye', c + (s * 0.036, 0.072, 0.052), 0.0135, [glow], 'Head', None, 14)

    # The mask, in two halves with a jagged edge
    def shell(p):
        q = p - vec(*c)
        d = ellipsoid(p, c + (0, 0.004, 0.006), (0.108, 0.122, 0.146))
        d = union(d, ellipsoid(p, c + (0, 0.054, -0.066), (0.070, 0.084, 0.082)), 0.04)
        d = union(d, capsule(p, c + (0, 0.118, 0.042), c + (0, 0.142, 0.000), 0.010, 0.017), 0.022)
        for s in (-1, 1):
            d = union(d, ellipsoid(p, c + (s * 0.052, 0.086, -0.008), (0.032, 0.026, 0.026)), 0.03)
        d = np.abs(d) - 0.0052
        d = np.maximum(d, -(q[..., 1] + 0.030) + noise(p, 24, 71) * 0.012)
        for s in (-1, 1):
            d = cut(d, ellipsoid(p, c + (s * 0.041, 0.115, 0.046), (0.0185, 0.05, 0.0085)), 0.004)
        return d

    smile = lambda q: 0.004 + 9.0 * (q[:, 0] - c[0]) ** 2
    def paint(q):
        z = q[:, 2] - c[2]
        x = np.abs(q[:, 0])
        front_ = q[:, 1] > c[1] + 0.05
        mouth = front_ & (np.abs(z + 0.060 - smile(q)) < 0.0075 * (1 - (x / 0.056) ** 2)) & (x < 0.055)
        cheek = front_ & (np.hypot(x - 0.062, z + 0.012) < 0.019)
        brow = front_ & (np.abs(z - 0.076 + 5 * (x - 0.042) ** 2) < 0.0038) & (np.abs(x - 0.042) < 0.024)
        return np.where(mouth, 2, np.where(cheek, 1, np.where(brow, 3, 0)))

    for s, side in ((1, 'R'), (-1, 'L')):
        half = lambda p, s=s: np.maximum(shell(p), -(p[..., 0] * s) + 0.0012 + noise(p * vec(0, 1, 1), 46, 73) * 0.006)
        lo, hi = c - (0.14, 0.06, 0.18), c + (0.14, 0.19, 0.18)
        if s > 0:
            lo[0] = -0.012
        else:
            hi[0] = 0.012
        sculpt('Mask' + side, half, lo, hi, 0.0038 * v, 3000, [mask, blush, lips, m['dark']], paint, 'Mask' + side)

    # An officer's cap that sits askew
    tilt = place(c + (0.012, -0.018, 0.108), x=-7, y=13)
    lathe('Cap', [(0.0, 0.092), (0.10, 0.090), (0.152, 0.072), (0.158, 0.060), (0.120, 0.036), (0.116, 0.0), (0.108, 0.0), (0.108, 0.03)], [cloth], 'Head', tilt, 34, rough_disc(81, 0.006))
    lathe('Band', [(0.1185, 0.004), (0.1215, 0.006), (0.1215, 0.030), (0.1185, 0.032)], [lips], 'Head', tilt, 34)
    visor = [(0.118 * math.sin(a), 0.118 * math.cos(a), 0.004) for a in np.linspace(-1.05, 1.05, 13)] + [((0.118 + 0.062 * math.cos(a / 1.05 * 1.45)) * math.sin(a), (0.118 + 0.062 * math.cos(a / 1.05 * 1.45)) * math.cos(a), -0.020) for a in np.linspace(-1.05, 1.05, 13)]
    pts = [tuple(tilt @ Vector(q)) for q in visor]
    pts += [(x, y, z - 0.004) for x, y, z in pts]
    faces = [(i, i + 1, i + 14, i + 13) for i in range(12)] + [(i + 26, i + 39, i + 40, i + 27) for i in range(12)] + [(i + 13, i + 14, i + 40, i + 39) for i in range(12)]
    add_mesh('Visor', pts, faces, [m['dark']], None, 'Head')
    ball('Emblem', tuple(tilt @ Vector((0, 0.124, 0.040))), 0.015, [brass], 'Head', None, 12)

    bones = {'Root': ((0, 0, 0.98), (0, 0, 1.10), None), 'Spine': ((0, 0, 1.08), (0, 0.03, 1.45), 'Root'), 'Neck': ((0, 0.04, 1.42), (0, 0.10, 1.66), 'Spine'),
             'Head': ((0, 0.10, 1.68), (0, 0.10, 1.90), 'Neck'), 'Jaw': (tuple(c + (0, -0.02, -0.045)), tuple(c + (0, 0.09, -0.09)), 'Head')}
    for side, s in (('R', 1), ('L', -1)):
        bones['Mask' + side] = (tuple(c + (s * 0.106, 0.0, 0.0)), tuple(c + (s * 0.106, 0.0, 0.12)), 'Head')
        bones.update(arm_bones(side, *A[side]))
        bones.update(leg_bones(side, *L[side]))
        w = np.array((s * A[side][2][0], A[side][2][1], A[side][2][2]))
        bones['Hand' + side] = (tuple(w), tuple(w + (0, 0, -0.12)), 'Fore' + side)
        f = np.array((s * L[side][2][0], L[side][2][1], L[side][2][2]))
        bones['Foot' + side] = (tuple(f), tuple(f + (0, 0.12, 0)), 'Shin' + side)
    return bones


def crawler():
    """What the Sub-Levels made of a caterpillar mascot: a starved body on four long arms, with a face that hangs upside down."""
    m = common()
    hide = skin('Hide', hexa('6F7A5A'), hexa('12140C'), rough=0.62, grime=1.0, stains=0.8, stain=(0.10, 0.02, 0.02), bump=0.6, scale=1.6)
    pale = skin('Pale', hexa('A89C80'), hexa('2A1E16'), rough=0.45, grime=0.9, stains=0.6, bump=0.45, scale=2)
    band = skin('Band', hexa('8E1A14'), hexa('1C0606'), rough=0.9, grime=0.9, weave=0.5, bump=0.5)
    lamp = skin('IrisGreen', (0.5, 0.95, 0.35), rough=0.2, grime=0, glow=(0.35, 1.0, 0.25))
    v = 1.5 if DRAFT else 1

    def body(p):
        # Vertebrae push through a back that runs from the hips to the shoulders
        d = ellipsoid(p, (0, -0.62, 0.78), (0.20, 0.24, 0.17))
        d = union(d, capsule(p, (0, -0.60, 0.80), (0, 0.05, 0.96), 0.115, 0.15), 0.12)
        d = union(d, ellipsoid(p, (0, 0.18, 0.96), (0.26, 0.30, 0.22)), 0.12)
        for s in (-1, 1):
            d = union(d, ellipsoid(p, (s * 0.24, 0.24, 0.98), (0.12, 0.13, 0.12)), 0.08)
            d = union(d, ellipsoid(p, (s * 0.15, -0.62, 0.76), (0.12, 0.14, 0.12)), 0.08)
        for i in range(12):
            y = -0.70 + i * 0.09
            top = np.interp(y, [-0.7, -0.4, 0.05, 0.4], [0.93, 0.93, 1.12, 1.17])
            d = union(d, ellipsoid(p, (0, y, top), (0.035, 0.030, 0.055)), 0.035)
        ribs = smooth(p[..., 1], -0.12, 0.0) * smooth(p[..., 1], 0.42, 0.30) * smooth(np.abs(p[..., 0]), 0.03, 0.10)
        d = d - 0.020 * ribs * np.sin(p[..., 1] * 78 + p[..., 2] * 14)
        return d + noise(p, 6, 201) * 0.014 + noise(p, 17, 202) * 0.005 + cracks(p, 4, 0.024, 203, 0.03, 0.5)

    sculpt('Body', body, (-0.48, -0.98, 0.50), (0.48, 0.62, 1.30), 0.0105 * v, 9000, [hide, pale], lambda c: np.where(c[:, 2] < 0.80 + noise(c.astype(np.float32), 7, 204) * 0.08, 1, 0), lambda q: {'Spine': smooth(q[:, 1], -0.40, -0.12), 'Root': 1 - smooth(q[:, 1], -0.40, -0.12)})
    # The torn collar of the park uniform
    tube('Collar', [(0.20 * math.cos(a), 0.44 + 0.05 * math.sin(a), 1.00 + 0.19 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 26)], 0.034, [band], 'Spine', 8, False)
    for i in range(9):
        a = i / 9 * 6.28
        tube('Rag', [(0.20 * math.cos(a), 0.45, 1.0 + 0.19 * math.sin(a)), (0.23 * math.cos(a), 0.47, 0.90 + 0.19 * math.sin(a)), (0.24 * math.cos(a), 0.46, 0.80 + 0.18 * math.sin(a))], [0.026, 0.020, 0.004], [band], 'Spine', 5)
    # A long bent neck
    sculpt('Neck', lambda p: union(capsule(p, (0, 0.38, 1.02), (0, 0.62, 1.16), 0.085, 0.062), capsule(p, (0, 0.62, 1.16), (0, 0.80, 1.10), 0.062, 0.058), 0.05) + 0.008 * np.sin(p[..., 1] * 90) + noise(p, 16, 205) * 0.006,
           (-0.18, 0.24, 0.86), (0.18, 0.94, 1.32), 0.0080 * v, 1800, [hide], None, 'Neck')
    head = Head((0, 0.92, 1.05), 0.80, [(-0.165, 0.10, 0.098), (0.150, 0.085, 0.125), (0.02, 0.215, 0.055)], grin=1.7, mouth=-0.15, brow=0.030, hole=(-0.30, 0.02, 0.25, 0.10), seed=220, open=38, cheeks=0.8, bones=('Head', 'Jaw'),
                flay=((0.24, 0.24, -0.06), (0.20, 0.30, 0.24)), bulge=(0.55, 0.70, 0.62))
    head.build(m, hide, teeth=17, fang=0.150, spread=78, iris=[lamp, lamp, lamp], tris=9000)
    head.needles(m, 21, 0.100, 11)
    head.strands(m, 13, 12)
    # Broken feelers
    for s, bend in ((-1, 0.10), (1, -0.05)):
        tube('Feeler', [(s * (0.10 + 0.16 * t), 0.90 - 0.10 * t, 1.33 + 0.36 * t - 0.34 * t * t * (1.6 if s > 0 else 1)) for t in np.linspace(0, 1, 12)], np.linspace(0.026, 0.008, 12), [hide], 'Head', 7)
        ball('Bulb', (s * 0.26, 0.80, 1.35 + bend * 0.2), 0.036, [pale], 'Head', None, 12)
    # Four limbs that end in long hands. The front pair is much longer.
    F = ((0.27, 0.24, 0.98), (0.66, 0.36, 1.10), (0.62, 0.66, 0.22))
    B = ((0.17, -0.62, 0.78), (0.56, -0.74, 0.98), (0.50, -0.86, 0.22))
    for upper, lower, pts, k in (('Arm', 'Fore', F, 1.35), ('Leg', 'Shin', B, 1.05)):
        for side, s in (('R', 1), ('L', -1)):
            a, b, c = [np.array((s * q[0], q[1], q[2])) for q in pts]
            seed = 240 + ord(side) + len(upper) * 7 + int(k * 10)

            def limb(p):
                d = union(capsule(p, a, b, 0.074, 0.050), capsule(p, b, c, 0.052, 0.034), 0.03)
                d = union(d, ellipsoid(p, b, (0.066, 0.066, 0.066)), 0.03)
                return d + 0.004 * np.sin(p[..., 2] * 80) + noise(p, 13, seed) * 0.008 + cracks(p, 7, 0.012, seed + 1, 0.04, 0.3)

            pts3 = np.array([a, b, c])
            # The plane that halves the angle at the joint
            axis = (b - a) / np.linalg.norm(b - a) + (c - b) / np.linalg.norm(c - b)
            axis /= np.linalg.norm(axis)

            def weights(q, b=b, axis=axis, upper=upper, lower=lower, side=side):
                w = 1 - smooth((q - b) @ axis, -0.05, 0.03)
                return {upper + side: w, lower + side: 1 - w}

            sculpt(upper + side, limb, pts3.min(0) - 0.12, pts3.max(0) + 0.12, 0.0090 * v, 2000, [hide], None, weights)

            def paw(p):
                d = union(capsule(p, c, c + (0, 0.03, -0.10), 0.034, 0.044), ellipsoid(p, c + (0, 0.06, -0.14), (0.062 * k, 0.075 * k, 0.036)), 0.03)
                for i in range(4):
                    t = (i - 1.5) * 0.36
                    k0, k1 = c + (t * 0.09 * k, 0.09 * k, -0.135), c + (t * 0.23 * k, 0.21 * k, -0.105)
                    k2 = c + (t * 0.30 * k, 0.33 * k, -0.200)
                    d = union(d, union(capsule(p, k0, k1, 0.020, 0.017), capsule(p, k1, k2, 0.017, 0.010), 0.008), 0.014)
                return d + noise(p, 26, seed + 2) * 0.003

            sculpt('Paw' + upper + side, paw, c + (-0.22 * k, -0.10, -0.25), c + (0.22 * k, 0.38 * k, 0.05), 0.0072 * v, 1700, [pale], None, lower + side)
            for i in range(4):
                t = (i - 1.5) * 0.36
                tip = c + (t * 0.30 * k, 0.33 * k, -0.198)
                tooth(tip, tip + (t * 0.02, 0.075, -0.018), 0.012, [m['bone']], lower + side, 0.012)
    bones = {'Root': ((0, -0.62, 0.78), (0, -0.40, 0.82), None), 'Spine': ((0, -0.36, 0.86), (0, 0.24, 1.0), 'Root'), 'Neck': ((0, 0.38, 1.02), (0, 0.80, 1.10), 'Spine'),
             'Head': ((0, 0.84, 1.06), (0, 1.1, 1.06), 'Neck'), 'Jaw': (tuple(head.world((0, -0.04, -0.10))), tuple(head.world((0, 0.3, -0.25))), 'Head')}
    for side, s in (('R', 1), ('L', -1)):
        for upper, lower, pts, parent in (('Arm', 'Fore', F, 'Spine'), ('Leg', 'Shin', B, 'Root')):
            a, b, c = [(s * q[0], q[1], q[2]) for q in pts]
            bones[upper + side] = (a, b, parent)
            bones[lower + side] = (b, c, upper + side)
    return bones


def warden():
    """The Overseer's guard: a bear mascot bolted into riot armour, with a search lamp for an eye and a stun baton."""
    m = common()
    felt = skin('Felt', hexa('4B3A2C'), hexa('0E0906'), rough=0.95, grime=1.0, stains=0.7, stain=(0.09, 0.02, 0.015), weave=0.5, bump=0.55)
    plate = skin('Armour', hexa('3E4650'), hexa('0D0E10'), rough=0.42, metal=0.8, grime=0.8, rust=0.7, bump=0.3)
    stripe = skin('Stripe', hexa('B08A1E'), hexa('2A1C06'), rough=0.55, metal=0.4, grime=0.9, rust=0.6, bump=0.25)
    cloth = skin('Cloth', hexa('1E2127'), hexa('070708'), rough=0.95, grime=1.0, weave=0.6, bump=0.5)
    lamp = skin('SearchLamp', (1.0, 0.95, 0.8), rough=0.1, grime=0, glow=(1.0, 0.85, 0.55))
    red = skin('IrisRed', (0.9, 0.08, 0.02), rough=0.2, grime=0, glow=(1.0, 0.07, 0.02))
    arc = skin('Arc', (0.4, 0.7, 1.0), rough=0.2, grime=0, glow=(0.35, 0.65, 1.0))
    v = 1.5 if DRAFT else 1

    def body(p):
        d = ellipsoid(p, (0, 0, 1.02), (0.36, 0.29, 0.30))
        d = union(d, capsule(p, (0, 0, 1.05), (0, -0.03, 1.50), 0.31, 0.36), 0.14)
        d = union(d, ellipsoid(p, (0, -0.12, 1.72), (0.42, 0.29, 0.26)), 0.14)
        for s in (-1, 1):
            d = union(d, ellipsoid(p, (s * 0.44, -0.02, 1.66), (0.17, 0.17, 0.16)), 0.10)
        d = d + 0.010 * np.sin(p[..., 2] * 40 + noise(p, 4, 5) * 5) * smooth(p[..., 2], 1.15, 0.95)
        return d + noise(p, 5, 301) * 0.018 + noise(p, 15, 302) * 0.005 + cracks(p, 3.2, 0.028, 303, 0.032, 0.5)

    sculpt('Body', body, (-0.72, -0.52, 0.64), (0.72, 0.46, 2.04), 0.0125 * v, 8000, [felt], None, 'Spine')

    def vest(p):
        d = np.abs(body(p) - 0.035) - 0.016
        d = np.maximum(d, 1.10 - p[..., 2] + 0.10 * np.abs(p[..., 0]))
        d = np.maximum(d, p[..., 2] - 1.80 + 0.35 * np.maximum(0.26 - np.abs(p[..., 0]), 0))
        d = np.maximum(d, np.abs(p[..., 0]) - 0.36)
        for z in (1.28, 1.46, 1.63):  # overlapping plates
            d = d + 0.012 * np.exp(-((p[..., 2] - z) / 0.010) ** 2)
        gash = capsule(p, (-0.30, 0.42, 1.62), (0.06, 0.50, 1.24), 0.030) + noise(p, 16, 306) * 0.02
        return cut(d, gash, 0.008) + noise(p, 12, 305) * 0.004

    sculpt('Vest', vest, (-0.46, -0.56, 1.02), (0.46, 0.50, 1.88), 0.0115 * v, 6500, [plate, stripe], lambda c: np.where((np.abs(c[:, 2] - 1.37) < 0.035) & (c[:, 1] > 0), 1, 0), 'Spine')
    for s in (-1, 1):
        def pauldron(p, s=s):
            q = turn(p, (s * 0.50, -0.02, 1.70), y=s * 24)
            d = np.abs(ellipsoid(q, (0, 0, 0), (0.235, 0.235, 0.19))) - 0.016
            d = np.maximum(d, -q[..., 2] - 0.03 + noise(p, 13, 307) * 0.03)
            return d + 0.010 * np.exp(-((q[..., 2] - 0.07) / 0.008) ** 2)
        sculpt('Pauldron', pauldron, (s * 0.50 - 0.32, -0.34, 1.52), (s * 0.50 + 0.32, 0.30, 1.98), 0.0105 * v, 2200, [plate, stripe], lambda c: np.where(c[:, 2] > 1.83, 1, 0), 'Arm' + ('R' if s > 0 else 'L'))
        for i in range(5):
            a = -1.0 + i * 0.5
            ball('Bolt', (s * (0.50 + 0.21 * math.cos(a) * 0.9), -0.02 + 0.24 * math.sin(a), 1.70), 0.017, [m['metal']], 'Arm' + ('R' if s > 0 else 'L'), None, 10)
    # Belt with pouches and a ring of keys
    tube('Belt', [(0.375 * math.cos(a), 0.305 * math.sin(a), 1.06) for a in np.linspace(0, 2 * math.pi, 30)], 0.036, [m['dark']], 'Root', 8, False)
    for a in (0.7, 1.1, 2.1, 2.6):
        c0 = np.array([0.40 * math.cos(a), 0.33 * math.sin(a), 1.02])
        sculpt('Pouch', lambda p, c0=c0: box(p, c0, (0.055, 0.045, 0.065), 0.02) + noise(p, 18, 308) * 0.005, c0 - 0.11, c0 + 0.11, 0.0095 * v, 300, [cloth], None, 'Root')
    for i in range(6):
        a = i / 6 * 6.28
        tube('Key', [(-0.40, 0.10 + 0.03 * math.cos(a), 0.96), (-0.42, 0.10 + 0.05 * math.cos(a), 0.88 + 0.02 * math.sin(a)), (-0.42, 0.10 + 0.06 * math.cos(a), 0.80 + 0.02 * math.sin(a))], [0.006, 0.008, 0.013], [stripe], 'Root', 5)

    head = Head((0, 0.10, 2.10), 0.98, [(-0.155, 0.075, 0.105), (0.160, 0.085, 0.135)], grin=0.55, mouth=-0.165, snout=0.07, brow=0.060, hole=(-0.28, 0.02, 0.30, 0.12), seed=320, open=27, cheeks=1.1, flay=((-0.22, 0.26, -0.10), (0.20, 0.26, 0.17)), bulge=(0.55, 0.74))
    head.build(m, felt, teeth=11, fang=0.125, spread=62, iris=[red, lamp], tris=9000)
    head.needles(m, 13, 0.075, 15)
    head.strands(m, 9, 16)

    def helmet(p):
        q = head.local(p)
        d = np.abs(head.shell(q) - 0.040) - 0.018
        d = np.maximum(d, 0.215 - q[..., 2] - 0.42 * np.maximum(-q[..., 1], 0) + noise(p, 9, 309) * 0.02)
        return cut(d, length(q - vec(-0.24, 0.10, 0.36)) - 0.11 - noise(p, 14, 310) * 0.03, 0.008) + 0.008 * np.exp(-(q[..., 0] / 0.012) ** 2)

    sculpt('Helmet', helmet, (-0.52, -0.42, 2.04), (0.52, 0.62, 2.62), 0.0105 * v, 4200, [plate, stripe], lambda c: np.where(np.abs(c[:, 0]) < 0.045, 1, 0), 'Head')
    for s in (-1, 1):  # round ears stick out through the steel
        sculpt('Ear', lambda p, s=s: cut(ellipsoid(p, (s * 0.35, 0.02, 2.47), (0.125, 0.060, 0.135)), ellipsoid(p, (s * 0.36, 0.085, 2.46), (0.075, 0.045, 0.085)), 0.02) + noise(p, 14, 311) * 0.012, (s * 0.35 - 0.18, -0.10, 2.28), (s * 0.35 + 0.18, 0.18, 2.66), 0.0095 * v, 900, [felt], None, 'Head')
    c1 = head.world((0.160, 0.34, 0.085))
    lathe('LampRim', [(0.115, -0.05), (0.150, -0.04), (0.158, 0.05), (0.145, 0.065), (0.122, 0.05)], [m['metal']], 'Head', place(tuple(c1), x=-90), 28)

    A = {'R': ((0.52, -0.02, 1.62), (0.68, -0.05, 1.18), (0.64, 0.12, 0.78)), 'L': ((0.52, -0.02, 1.62), (0.69, -0.08, 1.16), (0.66, 0.08, 0.76))}
    L = {'R': ((0.20, 0, 0.94), (0.235, 0.04, 0.52), (0.225, 0, 0.16)), 'L': ((0.20, 0, 0.94), (0.235, 0.03, 0.52), (0.23, -0.02, 0.16))}
    for side in 'LR':
        arm(side, side, felt, felt, m['bone'], *A[side], r=(0.150, 0.110, 0.120), hand=1.45, fingers=4, seed=330 + ord(side), reach=0.20)
        leg(side, side, cloth, m['dark'], plate, *L[side], r=(0.170, 0.125, 0.130), foot=1.30, seed=340 + ord(side))
        s = 1 if side == 'R' else -1
        for (a, b), r, bone, z0, z1 in (((A[side][1], A[side][2]), 0.150, 'Fore', 0.84, 1.12), ((L[side][1], L[side][2]), 0.165, 'Shin', 0.22, 0.50)):
            a, b = np.array((s * a[0], a[1], a[2])), np.array((s * b[0], b[1], b[2]))
            sculpt('Guard', lambda p, a=a, b=b, r=r, z0=z0, z1=z1: np.maximum(np.maximum(np.abs(capsule(p, a, b, r)) - 0.013, z0 - p[..., 2]), np.maximum(p[..., 2] - z1, -0.02 - (p[..., 1] - a[1]))) + noise(p, 15, 312) * 0.004,
                   np.minimum(a, b) - 0.2, np.maximum(a, b) + 0.2, 0.0105 * v, 1300, [plate], None, bone + side)
    # The baton in the right hand
    hand = np.array(A['R'][2]) + (0.0, 0.05, -0.17)
    tube('Baton', [hand + (0, -0.16, 0.05), hand + (0, 0.10, -0.02), hand + (0, 0.62, -0.16)], [0.028, 0.026, 0.030], [m['dark']], 'ForeR', 12)
    for i in range(3):
        c0 = hand + np.array([0, 0.40 + i * 0.085, -0.10 - i * 0.022])
        tube('Coil', [c0 + (0.036 * math.cos(a), 0, 0.036 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 13)], 0.010, [arc], 'ForeR', 6, False)
    return biped_bones(head, A, L, 0.92, 1.80)


def prototype():
    """The first mascot. Everything the park built later was grown from it: three metres of felt, steel and borrowed faces."""
    m = common()
    felt = skin('OldFelt', hexa('5C4A44'), hexa('0F0808'), rough=0.9, grime=1.0, stains=0.9, stain=(0.14, 0.02, 0.02), weave=0.4, bump=0.6)
    patch = skin('Patch', hexa('A37A22'), hexa('1C1006'), rough=0.95, grime=1.0, stains=0.8, weave=0.6, bump=0.5)
    blue = skin('Blue', hexa('3C5568'), hexa('0A0E12'), rough=0.95, grime=1.0, stains=0.6, weave=0.6, bump=0.5)
    core_ = skin('Core', (1.0, 0.4, 0.15), rough=0.2, grime=0.1, glow=(1.0, 0.28, 0.06))
    white = skin('IrisWhite', (1, 0.95, 0.85), rough=0.2, grime=0, glow=(1.0, 0.85, 0.6))
    red = skin('IrisRed', (0.9, 0.08, 0.02), rough=0.2, grime=0, glow=(1.0, 0.07, 0.02))
    v = 1.5 if DRAFT else 1

    def chest(p):
        return ellipsoid(p, (0.02, 0.34, 1.98), (0.17, 0.24, 0.26)) + noise(p, 11, 401) * 0.03

    def body(p):
        d = ellipsoid(p, (0, 0, 1.36), (0.30, 0.23, 0.24))
        d = union(d, capsule(p, (0, 0, 1.36), (0, -0.05, 1.85), 0.17, 0.24), 0.14)
        d = union(d, ellipsoid(p, (0, -0.02, 2.05), (0.44, 0.31, 0.38)), 0.14)
        d = union(d, ellipsoid(p, (0.10, -0.26, 2.28), (0.32, 0.22, 0.22)), 0.14)
        for s in (-1, 1):
            d = union(d, ellipsoid(p, (s * 0.46, -0.02, 2.24), (0.16, 0.16, 0.15)), 0.10)
        side = np.abs(p[..., 0])
        d = d - 0.022 * smooth(p[..., 2], 1.70, 1.80) * smooth(p[..., 2], 2.36, 2.24) * smooth(side, 0.05, 0.12) * np.sin((p[..., 2] + side * 0.3) * 56)
        d = d + noise(p, 4.5, 402) * 0.022 + noise(p, 13, 403) * 0.006 + cracks(p, 2.8, 0.034, 404, 0.034, 0.5)
        return cut(d, chest(p), 0.015)

    def zones(c):
        n = noise(c.astype(np.float32), 2.1, 405)
        return np.where(chest(c) < 0.012, 1, np.where(n > 0.42, 2, np.where(n < -0.42, 3, 0)))

    sculpt('Body', body, (-0.74, -0.60, 1.02), (0.74, 0.46, 2.62), 0.0130 * v, 10000, [felt, m['flesh'], patch, blue], zones, 'Spine')
    ball('Heart', (0.02, 0.20, 1.98), 0.115, [core_], 'Spine', None, 22)
    for i in range(7):  # steel ribs around the heart
        z = 1.78 + i * 0.065
        tube('Rib', [(0.02 + math.sin(a) * 0.19, 0.14 + math.cos(a) * 0.20, z + 0.02 * math.sin(a * 2)) for a in np.linspace(-1.5, 1.5, 14) if abs(a) > 0.22 or i % 2], 0.014, [m['metal'] if i % 2 else m['bone']], 'Spine', 7)
    rng = np.random.default_rng(406)
    for i in range(12):
        x, drop = rng.uniform(-0.14, 0.17), rng.uniform(0.25, 0.75)
        tube('Cable', [(x + 0.05 * math.sin(k * 6 + i), 0.16 + 0.20 * min(k * 2.4, 1), 1.84 - drop * k * k + 0.03 * math.sin(k * 9 + i)) for k in np.linspace(0, 1, 14)], rng.uniform(0.010, 0.026) * (1 - 0.5 * np.linspace(0, 1, 14)), [m['flesh'] if i % 2 else m['dark']], 'Spine', 7)
    # Pipes on the back
    for i, x in enumerate((-0.24, -0.08, 0.10, 0.27)):
        tube('Pipe', [(x, -0.34, 1.80), (x * 1.2, -0.52, 2.10), (x * 1.3, -0.56, 2.50 + 0.12 * (i % 2)), (x * 1.6, -0.62, 2.72 + 0.16 * (i % 2))], [0.045, 0.050, 0.050, 0.056], [m['metal']], 'Spine', 10)

    sculpt('Neck', lambda p: capsule(p, (0, 0.02, 2.30), (0, 0.18, 2.70), 0.120, 0.095) + 0.012 * np.sin(p[..., 2] * 70) + noise(p, 13, 407) * 0.008, (-0.22, -0.16, 2.16), (0.22, 0.38, 2.86), 0.0100 * v, 1900, [m['flesh']], None, 'Neck')
    head = Head((0, 0.24, 2.92), 1.02, [(-0.165, 0.10, 0.125), (0.170, 0.09, 0.100), (0.10, 0.245, 0.055), (-0.045, 0.255, 0.045)], grin=1.9, mouth=-0.14, brow=0.045, hole=(0.27, 0.06, 0.29, 0.15), seed=420, open=40, cheeks=0.95, flay=((-0.20, 0.24, -0.08), (0.24, 0.32, 0.27)), bulge=(0.62, 0.62, 0.6, 0.6))
    head.build(m, felt, teeth=19, fang=0.175, spread=80, iris=[white, red, red, red], tris=11000)
    head.needles(m, 27, 0.115, 21)
    head.strands(m, 15, 22)
    # Horns of bent steel: one whole, one broken
    tube('Horn', [(-0.20, 0.16, 3.20), (-0.36, 0.08, 3.40), (-0.44, 0.06, 3.62), (-0.36, 0.12, 3.82)], [0.070, 0.055, 0.036, 0.006], [m['metal']], 'Head', 12)
    tube('Horn', [(0.20, 0.16, 3.20), (0.34, 0.08, 3.36), (0.40, 0.05, 3.46)], [0.070, 0.056, 0.048], [m['metal']], 'Head', 12)
    # Two borrowed faces grow out of the shoulders. They share the bone of the back.
    for c0, size, eyes, coat, seed in (((-0.50, 0.17, 2.46), 0.52, [(-0.14, 0.09, 0.10), (0.15, 0.10, 0.11)], patch, 440), ((0.54, 0.12, 2.40), 0.46, [(-0.15, 0.09, 0.11), (0.14, 0.08, 0.09)], blue, 460)):
        small = Head(c0, size, eyes, grin=1.2, mouth=-0.16, brow=0.04, seed=seed, open=30, bones=('Spine', 'Spine'), bulge=(0.6, 0.6))
        small.build(m, coat, teeth=9, fang=0.12, spread=66, iris=[red, red], tris=3200, voxel=0.0095)

    A = {'R': ((0.52, 0, 2.20), (0.80, -0.14, 1.62), (0.76, 0.12, 0.98)), 'L': ((0.52, 0, 2.20), (0.78, -0.10, 1.60), (0.80, 0.16, 0.94))}
    L = {'R': ((0.17, 0, 1.30), (0.23, 0.10, 0.70), (0.21, -0.02, 0.15)), 'L': ((0.17, 0, 1.30), (0.24, 0.08, 0.70), (0.22, -0.04, 0.15))}
    for side in 'LR':
        arm(side, side, felt if side == 'R' else blue, m['flesh'] if side == 'R' else m['metal'], m['bone'], *A[side], r=(0.125, 0.082, 0.090), hand=1.85, fingers=5, seed=430 + ord(side), reach=0.27)
        leg(side, side, felt if side == 'L' else patch, m['dark'], m['metal'], *L[side], r=(0.150, 0.100, 0.100), foot=1.35, seed=450 + ord(side), claws=m['bone'])
    # Two thin extra arms of bare steel, folded at the ribs
    for s in (-1, 1):
        elbow = np.array([s * 0.62, 0.22, 1.62])
        wrist = np.array([s * 0.34, 0.56, 1.74])
        tube('Extra', [(s * 0.34, 0.10, 1.90), elbow, wrist], [0.040, 0.034, 0.026], [m['metal']], 'Extra' + ('R' if s > 0 else 'L'), 9)
        ball('Joint', tuple(elbow), 0.052, [m['metal']], 'Extra' + ('R' if s > 0 else 'L'), None, 14)
        for i in range(4):
            t = (i - 1.5) * 0.05
            tube('Claw', [wrist, wrist + (t, 0.09, 0.05 + abs(t)), wrist + (t * 1.7 - s * 0.03, 0.20, -0.02)], [0.016, 0.012, 0.003], [m['bone']], 'Extra' + ('R' if s > 0 else 'L'), 6)
    bones = biped_bones(head, A, L, 1.28, 2.25)
    face, chin = bones.pop('Head'), bones.pop('Jaw')  # a parent must come before its children
    bones['Neck'] = ((0, 0.02, 2.30), (0, 0.18, 2.70), 'Spine')
    bones['Head'], bones['Jaw'] = (face[0], face[1], 'Neck'), chin
    for side, s in (('R', 1), ('L', -1)):
        bones['Extra' + side] = ((s * 0.34, 0.10, 1.90), (s * 0.62, 0.22, 1.62), 'Spine')
    return bones


BUILD = {'Crawler': crawler, 'Warden': warden, 'Prototype': prototype, 'Mimic': mimic, 'Bubu': bubu, 'Kucing': kucing, 'Dino': dino, 'Raja': raja, 'Ulat': ulat, 'UlatSegment': ulat_segment}


def main():
    kit.start()
    bones = BUILD[NAME]()
    body = join(NAME)
    print('SCULPT', NAME, 'tris', len(body.data.polygons), 'verts', len(body.data.vertices), flush=True)
    arm_obj = rig(body, bones)
    top = max(v.co.z for v in body.data.vertices)
    if PREVIEW:
        os.makedirs(PREVIEW, exist_ok=True)
        shots = {'full': ((0, 0, top * 0.5), max(top, 2.2) * 2.1, 18), 'face': ((0, 0.9, 1.05), 1.9, -14) if NAME == 'Crawler' else ((0, 0.1, top * 0.835), top * 0.75, -14)}
        for label, (target, dist, yaw) in shots.items():
            preview(os.path.join(PREVIEW, NAME + '_' + label + '.png'), target, dist, yaw, 560 if DRAFT else 720)
        if NAME in animate.SETS:
            for label, seconds, pose in animate.SETS[NAME]:
                animate.apply(arm_obj, pose(seconds * {'Idle_Twitch': 0.24, 'Jumpscare_Attack': 0.5, 'Disguise_Reveal': 0.62}.get(label, 0.30)))
                preview(os.path.join(PREVIEW, NAME + '_' + label + '.png'), (0, 0.3, top * 0.5), max(top, 1.9) * 2.6, 32, 360, samples=8)
            animate.rest(arm_obj)
    if DRAFT:
        return
    if NAME in animate.SETS:
        animate.add_actions(arm_obj, animate.SETS[NAME])
    # The five story mascots fill the screen during an attack, so they get 4K textures.
    size = int(args[args.index('--size') + 1]) if '--size' in args else 4096 if NAME in animate.SETS else 1024
    bake(body, skins, os.path.join(OUT, 'Textures'), FILES.get(NAME, 'Mascot' + NAME), size)
    body.data.materials.clear()
    body.data.materials.append(bpy.data.materials.new('Mascot'))
    body.data.polygons.foreach_set('material_index', [0] * len(body.data.polygons))
    export(os.path.join(OUT, FILES.get(NAME, 'Mascot' + NAME) + '.fbx'), [arm_obj, body])
    print('MASCOT DONE', NAME, flush=True)


main()
