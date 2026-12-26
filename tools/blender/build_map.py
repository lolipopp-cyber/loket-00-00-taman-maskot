"""Builds the five sectors of Taman Maskot as one FBX, and the matching marker file for the game.

blender --background --factory-startup --python tools/blender/build_map.py -- MAP.fbx MAP.json
Coordinates in this script are Unity coordinates: (x, up, z) in metres. The conversion is in to_blender().
Static geometry is split into chunks of about 10 m, so that occlusion culling and the light limit work well.
Objects that move in the game are called D_NAME and have their pivot at their place in the map.

  Zone 1 lobby      x -18..18   z 0..32    12 m high, balcony at 5 m
  Zone 2 factory    x -60..-20  z 0..32     8 m high
  Generator room    x -60..-46  z 34..46    5 m high
  Zone 3 tunnel     x -46..-2   z 40..54    3 m high, climbs from 0 to 5 m
  Zone 4 control    x -12..12   z 34..46    floor at 5 m, window to the lobby
  Sub-levels        x -58..-8   z 72..104   floor at -8 m, two ramps up to the tunnel
  Overseer wing     x -1..22    z 46..70    floor at 5 m
  Prototype core    around (44, 40), radius 20, floor at 5 m
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

import sculpt_kit as kit
from sculpt_kit import capsule, cut, ellipsoid, noise, sculpt, union

OUT, MARKERS = sys.argv[sys.argv.index('--') + 1:][:2]
rng = np.random.default_rng(1998)
kit.start()

# metres covered by one repeat of the 2K texture
TILE = {'Concrete': 3.0, 'Plaster': 2.6, 'Floor': 4.0, 'Tiles': 2.2, 'Rust': 2.0, 'Plate': 1.6, 'PaintedMetal': 2.2, 'Grate': 1.5,
        'Corrugated': 2.6, 'Fabric': 1.6, 'Wood': 1.6, 'LabTiles': 2.0, 'BluePlate': 2.0, 'Damaged': 3.0, 'Moss': 3.0, 'Dark': 1.0, 'Glass': 3.0, 'Glow': 1.0, 'Screen': 1.0}
mats = {name: bpy.data.materials.new(name) for name in TILE}
SLOTS = list(TILE)
CELL = 10.0
chunks = {}
moving = {}
data = {'points': {}, 'lights': [], 'mannequins': [], 'hides': [], 'steam': [], 'props': []}


def to_blender(p):
    return Vector((-p[0], -p[2], p[1]))


AXES = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))  # Unity axes to Blender axes


class Mesh:
    def __init__(self, origin=(0, 0, 0)):
        self.bm, self.origin = bmesh.new(), origin


def target(center, into, zone='Z'):
    if into:
        return moving[into]
    key = (zone, math.floor(center[0] / CELL), math.floor(center[1] / 6.5), math.floor(center[2] / CELL))
    if key not in chunks:
        chunks[key] = Mesh()
    return chunks[key]


def dynamic(name, origin):
    moving[name] = Mesh(origin)
    return name


def tag(mesh, before, mat, smooth):
    index = SLOTS.index(mat)
    for f in mesh.bm.faces:
        if f not in before:
            f.material_index = index
            f.smooth = smooth


zone = 'Z1'


def box(lo, hi, mat, into=None, turn=None, bevel=0.0):
    """An upright box between two corners. Long boxes are split at the chunk size. turn: degrees around x, up, z."""
    lo, hi = np.minimum(lo, hi).astype(float), np.maximum(lo, hi).astype(float)
    if into is None and turn is None:
        for axis in (0, 2):
            if hi[axis] - lo[axis] > CELL * 1.2:
                n = math.ceil((hi[axis] - lo[axis]) / CELL)
                cuts = np.linspace(lo[axis], hi[axis], n + 1)
                for a, b in zip(cuts, cuts[1:]):
                    p, q = lo.copy(), hi.copy()
                    p[axis], q[axis] = a, b
                    box(p, q, mat)
                return
    center, size = (lo + hi) / 2, hi - lo
    mesh = target(center, into, zone)
    before = set(mesh.bm.faces)
    rot = Euler([math.radians(a) for a in (turn[0], turn[2], -turn[1])]).to_matrix().to_4x4() if turn else Matrix()
    m = Matrix.Translation(to_blender(center)) @ rot @ Matrix.Diagonal((size[0], size[2], size[1], 1))
    made = bmesh.ops.create_cube(mesh.bm, size=1, matrix=m)
    if bevel and min(size) > bevel * 3:
        bmesh.ops.bevel(mesh.bm, geom=list({e for v in made['verts'] for e in v.link_edges}), offset=bevel, segments=1, affect='EDGES')
    tag(mesh, before, mat, False)


def tube(path, r, mat, into=None, sides=10, caps=True):
    path = [to_blender(p) for p in path]
    middle = sum((Vector(p) for p in path), Vector()) / len(path)
    mesh = target((-middle.x, middle.z, -middle.y), into, zone)
    before = set(mesh.bm.faces)
    rings, side = [], None
    radius = [float(v) for v in np.broadcast_to(r, len(path))]
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        if side is None:
            side = t.cross(Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0)))
        side = (side - t * side.dot(t)).normalized()
        up = t.cross(side)
        rings.append([mesh.bm.verts.new(p + radius[i] * (math.cos(a) * side + math.sin(a) * up)) for a in np.linspace(0, 2 * math.pi, sides + 1)[:-1]])
    for a, b in zip(rings, rings[1:]):
        for s in range(sides):
            mesh.bm.faces.new((a[s], a[(s + 1) % sides], b[(s + 1) % sides], b[s]))
    if caps:
        mesh.bm.faces.new(rings[0][::-1])
        mesh.bm.faces.new(rings[-1])
    tag(mesh, before, mat, True)


def rock(center, r, mat):
    mesh = target(center, None, zone)
    before = set(mesh.bm.faces)
    made = bmesh.ops.create_icosphere(mesh.bm, subdivisions=1, radius=r, matrix=Matrix.Translation(to_blender(center)))
    for v in made['verts']:
        v.co += Vector(rng.uniform(-0.35, 0.35, 3) * r)
        v.co.z = max(v.co.z, center[1] - r * 0.4)
    tag(mesh, before, mat, False)


def debris(x, y, z, spread, count, mat='Concrete', size=(0.05, 0.22)):
    for _ in range(count):
        a, d = rng.uniform(0, 6.28), spread * math.sqrt(rng.random())
        r = rng.uniform(*size)
        rock((x + math.cos(a) * d, y + r * 0.3, z + math.sin(a) * d), r, mat)


def wall(axis, at, a, b, y0, y1, mat, holes=(), thick=0.4, base=None, base_top=None):
    """A wall along x or z. holes: (from, to, bottom, top). base: another material up to base_top."""
    def piece(p, q, lo, hi, m):
        if q - p < 0.01 or hi - lo < 0.01:
            return
        if base and m is mat and lo < base_top < hi:
            piece(p, q, lo, base_top, base)
            piece(p, q, base_top, hi, mat)
            return
        m = base if base and hi <= base_top + 0.01 else m
        if axis == 'x':
            box((p, lo, at - thick / 2), (q, hi, at + thick / 2), m)
        else:
            box((at - thick / 2, lo, p), (at + thick / 2, hi, q), m)
    x = a
    for p, q, lo, hi in sorted(holes):
        piece(x, p, y0, y1, mat)
        piece(p, q, y0, lo, mat)
        piece(p, q, hi, y1, mat)
        x = q
    piece(x, b, y0, y1, mat)


def frame(axis, at, a, b, y0, y1, mat='Rust', w=0.25, depth=0.62):
    """A steel frame around an opening."""
    def bar(p, q, lo, hi):
        if axis == 'x':
            box((p, lo, at - depth / 2), (q, hi, at + depth / 2), mat, bevel=0.02)
        else:
            box((at - depth / 2, lo, p), (at + depth / 2, hi, q), mat, bevel=0.02)
    bar(a - w, a, y0, y1 + w)
    bar(b, b + w, y0, y1 + w)
    bar(a, b, y1, y1 + w)


def lamp(x, y, z, power, reach, color='#FFC98A', flicker=0.0, drop=0.6, tubular=True):
    """A fixture and its light. drop: how far it hangs below the ceiling."""
    if tubular:
        for s in (-0.55, 0.55):
            tube([(x + s, y + drop, z), (x + s, y + 0.06, z)], 0.012, 'Dark', sides=5)
        box((x - 0.75, y, z - 0.13), (x + 0.75, y + 0.09, z + 0.13), 'PaintedMetal', bevel=0.02)
        box((x - 0.68, y - 0.035, z - 0.05), (x + 0.68, y, z + 0.05), 'Glow')
    data['lights'].append(dict(pos=[x, y - 0.25, z], power=power, reach=reach, color=color, flicker=flicker))


def point(name, x, y, z, yaw=0):
    data['points'][name] = [x, y, z, yaw]


def rail(points, y, height=1.05):
    for k in (height, height * 0.55):
        tube([(p[0], y + k, p[1]) for p in points], 0.035, 'Rust', sides=6)
    for (x0, z0), (x1, z1) in zip(points, points[1:]):
        n = max(1, round(math.hypot(x1 - x0, z1 - z0) / 1.6))
        for i in range(n + 1):
            t = i / n
            tube([(x0 + (x1 - x0) * t, y, z0 + (z1 - z0) * t), (x0 + (x1 - x0) * t, y + height, z0 + (z1 - z0) * t)], 0.03, 'Rust', sides=6)


def pillar(x, z, height, r=0.62, seed=0, wound=2.4):
    """Eight sides, chipped edges and one deep wound with bare steel."""
    mesh = target((x, 1, z), None, zone)
    levels = np.concatenate([np.linspace(0, 5, 19), np.linspace(5.6, height, 9)])
    local = np.random.default_rng(seed)
    face = local.uniform(0, 6.28)
    rows = []
    for y in levels:
        row = []
        for s in range(16):
            a = s / 16 * 2 * math.pi
            flat = r / math.cos((a + math.pi / 8) % (math.pi / 4) - math.pi / 8)
            hurt = math.exp(-((y - wound) / 0.55) ** 2) * max(0, math.cos(a - face)) ** 3
            d = flat - 0.30 * hurt - local.uniform(0, 0.035) * (1 + 3 * hurt)
            row.append(mesh.bm.verts.new(to_blender((x + math.cos(a) * d, y, z + math.sin(a) * d))))
        rows.append(row)
    before = set(mesh.bm.faces)
    for a, b in zip(rows, rows[1:]):
        for s in range(16):
            mesh.bm.faces.new((a[s], a[(s + 1) % 16], b[(s + 1) % 16], b[s]))
    tag(mesh, before, 'Concrete', False)
    bmesh.ops.recalc_face_normals(mesh.bm, faces=[f for f in mesh.bm.faces if f not in before])
    for k in (-0.22, 0, 0.22):
        a = face + k * 1.6
        tube([(x + math.cos(a) * (r - 0.2), wound - 0.7, z + math.sin(a) * (r - 0.2)), (x + math.cos(a) * (r - 0.06), wound + k * 0.3, z + math.sin(a) * (r - 0.06)), (x + math.cos(a) * (r - 0.2), wound + 0.7, z + math.sin(a) * (r - 0.2))], 0.014, 'Rust', sides=5)
    box((x - r - 0.14, 0, z - r - 0.14), (x + r + 0.14, 0.35, z + r + 0.14), 'Concrete', bevel=0.05)
    box((x - r - 0.12, 0.35, z - r - 0.12), (x + r + 0.12, 0.42, z + r + 0.12), 'PaintedMetal')
    debris(x + math.cos(face) * 0.95, 0, z + math.sin(face) * 0.95, 0.5, 9)


def pipes(path, count=3, gap=0.22, r=0.07, mat='Rust'):
    """Parallel pipes next to each other, with flanges."""
    path = np.array(path, float)
    along = path[1] - path[0]
    side = np.array([-along[2], 0, along[0]]) / max(np.hypot(along[0], along[2]), 1e-6)
    for i in range(count):
        p = path + side * (i - (count - 1) / 2) * gap
        tube(p, r * (1 + 0.35 * (i % 2)), mat if i % 2 == 0 else 'PaintedMetal', sides=9)
        for a, b in zip(p, p[1:]):
            n = int(np.linalg.norm(b - a) // 3)
            for k in range(1, n + 1):
                c = a + (b - a) * k / (n + 1)
                d = (b - a) / np.linalg.norm(b - a) * 0.05
                tube([c - d, c + d], r * 1.75, 'Rust', sides=9)


# ------------------------------------------------------------ zone 1: lobby
def lobby():
    box((-18, -0.3, 0), (18, 0, 32), 'Tiles')
    box((-18.4, 12, -0.4), (18.4, 12.3, 32.4), 'Corrugated')
    wall('x', -0.2, -18.4, 18.4, 0, 12, 'Plaster', [(-3.5, 3.5, 0, 5)], base='Concrete', base_top=5)
    wall('x', 32.2, -18.4, 18.4, 0, 12, 'Plaster', [(-8, 8, 6.1, 9)], base='Concrete', base_top=5)
    wall('z', -18.2, 0, 32, 0, 12, 'Plaster', [(10, 15, 0, 4)], base='Concrete', base_top=5)
    wall('z', 18.2, 0, 32, 0, 12, 'Plaster', base='Concrete', base_top=5)
    # Skirting, a painted band and pilasters
    for z, s in ((0, 1), (32, -1)):
        for a, b in ((-18, -3.8), (3.8, 18)) if z == 0 else ((-18, 18),):
            box((a, 0, z), (b, 0.28, z + s * 0.07), 'PaintedMetal')
            box((a, 1.5, z), (b, 1.62, z + s * 0.05), 'PaintedMetal')
    for x, s in ((-18, 1), (18, -1)):
        for a, b in ((0, 9.7), (15.3, 32)) if x < 0 else ((0, 32),):
            box((x, 0, a), (x + s * 0.07, 0.28, b), 'PaintedMetal')
            box((x, 1.5, a), (x + s * 0.05, 1.62, b), 'PaintedMetal')
        for z in (4, 20, 28):
            box((x, 0, z - 0.35), (x + s * 0.28, 12, z + 0.35), 'Concrete', bevel=0.04)
    # The shut entrance behind the player
    frame('x', -0.2, -3.5, 3.5, 0, 5)
    box((-3.5, 0, -0.35), (3.5, 5, -0.15), 'Corrugated')
    for x in (-2.4, 0, 2.4):
        box((x - 0.09, 0, -0.15), (x + 0.09, 5, -0.02), 'Rust')
    box((-3.2, 1.9, -0.08), (3.2, 2.15, 0.06), 'Rust', bevel=0.03)

    # Roof steel
    for z in (4, 12, 20, 28):
        box((-18, 11.35, z - 0.12), (18, 11.45, z + 0.12), 'Rust')
        box((-18, 11.9, z - 0.12), (18, 12, z + 0.12), 'Rust')
        for i in range(24):
            x = -18 + i * 1.5
            tube([(x, 11.42, z), (x + 0.75, 11.92, z), (x + 1.5, 11.42, z)], 0.03, 'Rust', sides=5)
    pipes([(-16.5, 11, 0.2), (-16.5, 11, 31.8)], 3)
    pipes([(16.5, 11, 0.2), (16.5, 11, 31.8)], 2)

    # Balcony on three sides
    box((-18, 4.65, 0), (-13.5, 5, 32), 'Concrete')
    box((13.5, 4.65, 0), (18, 5, 32), 'Concrete')
    box((-13.5, 4.65, 27.6), (13.5, 5, 32), 'Concrete')
    for lo, hi in (((-13.5, 4.5, 0), (-13.32, 5.06, 27.6)), ((13.32, 4.5, 0), (13.5, 5.06, 27.6)), ((-13.5, 4.5, 27.42), (13.5, 5.06, 27.6))):
        box(lo, hi, 'Rust')
    rail([(-13.42, 0.1), (-13.42, 27.5), (13.42, 27.5), (13.42, 16.6)], 5)
    rail([(13.42, 13.9), (13.42, 0.1)], 5)
    for z in (4, 12, 20, 28):
        for x in (-14.3, 14.3):
            pillar(x, z, 12, seed=int(z + x * 3 + 90), wound=rng.uniform(1.6, 3.4))
    for x in (-6, 6):
        pillar(x, 28.4, 12, seed=int(x + 40), wound=2.9)

    # Stairs up to the east balcony
    steps, rise, run = 25, 0.2, 0.32
    for i in range(steps):
        z = 5.9 + i * run
        box((11, i * rise, z), (13.3, (i + 1) * rise, z + run + 0.03), 'Concrete')
        box((11, (i + 1) * rise - 0.03, z - 0.02), (13.3, (i + 1) * rise + 0.008, z + 0.05), 'Rust')
    top = 5.9 + steps * run
    box((11, 4.65, top), (13.5, 5, 16.6), 'Concrete')
    for x in (10.93, 13.36):
        tube([(x, 1.05, 5.9), (x, 6.05, top)], 0.035, 'Rust', sides=6)
        for i in range(0, steps + 1, 4):
            tube([(x, i * rise, 5.9 + i * run), (x, i * rise + 1.05, 5.9 + i * run)], 0.03, 'Rust', sides=6)
    rail([(10.95, top), (10.95, 16.55), (13.4, 16.55)], 5)
    for x in (11.2, 13.1):
        tube([(x, 0, 15.8), (x, 4.65, 15.8)], 0.09, 'Rust', sides=8)

    booth(0, 12.5)
    statue(0, 22.8)
    crt(6.6, 7.2)

    # Queue rails and scattered things
    for z in (5.2, 6.8):
        rail([(-7.5, z), (-2.2, z)], 0, 0.95)
    for x, z, n in ((-10, 17, 18), (8, 20, 16), (-3, 28, 12), (10, 3.2, 12), (-15.5, 23, 12), (-8.5, 2, 8)):
        debris(x, 0, z, 1.4, n)
    debris(3, 0, 21, 2.6, 26, size=(0.08, 0.4))
    for x, z in ((-11.8, 27), (9.3, 25.4), (16.6, 9)):
        crate(x, 0, z, 0.9, rng.uniform(0, 40))
    # A fallen slab of the balcony
    box((-12.6, 0.05, 8.2), (-9.9, 0.32, 10.6), 'Concrete', turn=(0, 24, 9), bevel=0.03)
    debris(-11.2, 0, 9.4, 1.7, 14, size=(0.08, 0.3))

    for x, z, f in ((-7, 6, 0), (7, 6, 0.25), (-7, 18, 0.5), (7, 18, 0)):
        lamp(x, 8.6, z, 26, 14, flicker=f, drop=2.7)
    lamp(0, 9.4, 25, 20, 13, '#FF8A60', 0.2, drop=1.9)
    for x, z, f in ((-16, 6, 0.6), (-16, 25, 0), (16, 9, 0), (16, 24, 0.7), (0, 30, 0.3)):
        lamp(x, 3.9, z, 7, 8, '#B9D2C6', f, drop=0.7)
    lamp(16, 8.4, 20, 9, 10, '#FFB070', 0.1, drop=2.6)
    point('start', 0, 0.05, 2.2, 0)
    point('lever1', 17.75, 6.25, 26, 270)
    point('tv', 6.6, 1.25, 7.2, 235)
    point('tvview', 4.9, 0.05, 6.0, 55)


def crate(x, y, z, s, yaw=0):
    box((x - s / 2, y, z - s / 2), (x + s / 2, y + s, z + s / 2), 'Wood', turn=(0, yaw, 0))
    r = Matrix.Rotation(math.radians(-yaw), 2)
    for k in (0.04, s - 0.12):
        for sx, sz, w, d in ((0, s / 2 + 0.02, s + 0.08, 0.04), (0, -s / 2 - 0.02, s + 0.08, 0.04), (s / 2 + 0.02, 0, 0.04, s), (-s / 2 - 0.02, 0, 0.04, s)):
            c = r @ Vector((sx, sz))
            box((x + c.x - w / 2, y + k, z + c.y - d / 2), (x + c.x + w / 2, y + k + 0.09, z + c.y + d / 2), 'Wood', turn=(0, yaw, 0))


def ring(cx, cz, r0, r1, y0, y1, mat, sides, skip=()):
    """Wall segments of a polygon ring."""
    mesh = target((cx, y0, cz), None, zone)
    before = set(mesh.bm.faces)
    for s in range(sides):
        if s in skip:
            continue
        corners = []
        for y in (y0, y1):
            for r, k in ((r0, s), (r1, s), (r1, s + 1), (r0, s + 1)):
                a = (k - 0.5) / sides * 2 * math.pi
                corners.append(mesh.bm.verts.new(to_blender((cx + math.sin(a) * r, y, cz - math.cos(a) * r))))
        for f in ((0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            mesh.bm.faces.new([corners[i] for i in f])
    new = [f for f in mesh.bm.faces if f not in before]
    bmesh.ops.recalc_face_normals(mesh.bm, faces=new)
    tag(mesh, before, mat, False)


def booth(cx, cz):
    """The round ticket booth. Side 0 looks at the entrance, the door is at the back."""
    n, door = 12, (6,)
    ring(cx, cz, 3.25, 3.45, 0, 1.0, 'PaintedMetal', n, door)
    ring(cx, cz, 3.20, 3.50, 0, 0.18, 'Rust', n, door)
    ring(cx, cz, 2.95, 3.75, 1.0, 1.08, 'Wood', n, door)
    ring(cx, cz, 3.34, 3.36, 1.45, 2.55, 'Glass', n, door + (2, 9))
    ring(cx, cz, 3.22, 3.48, 2.55, 3.0, 'PaintedMetal', n)
    ring(cx, cz, 0.0, 3.9, 3.0, 3.16, 'Rust', n)
    ring(cx, cz, 0.0, 2.6, 3.16, 3.45, 'Corrugated', n)
    for s in range(n):
        a = (s - 0.5) / n * 2 * math.pi
        x, z = cx + math.sin(a) * 3.35, cz - math.cos(a) * 3.35
        tube([(x, 1.0, z), (x, 2.6, z)], 0.05, 'Rust', sides=6)
    tube([(cx, 0, cz), (cx, 6.5, cz)], 0.16, 'Rust', sides=10)
    # Clock on top, stopped at 00:00
    for s in (-1, 1):
        tube([(cx, 5.6, cz + s * 0.20), (cx, 5.6, cz + s * 0.30)], [0.85, 0.85], 'Rust', sides=24)
        tube([(cx, 5.6, cz + s * 0.30), (cx, 5.6, cz + s * 0.315)], [0.74, 0.74], 'Plaster', sides=24)
        box((cx - 0.03, 5.6, cz + s * 0.32), (cx + 0.03, 6.2, cz + s * 0.335), 'Dark')
        box((cx - 0.045, 5.6, cz + s * 0.335), (cx + 0.045, 6.0, cz + s * 0.35), 'Dark')
    for s in (0, 3, 8):
        a = s / n * 2 * math.pi
        x, z = cx + math.sin(a) * 2.6, cz - math.cos(a) * 2.6
        box((x - 0.24, 1.08, z - 0.2), (x + 0.24, 1.5, z + 0.2), 'Dark', turn=(0, -math.degrees(a), 0), bevel=0.03)
    lamp(cx, 2.75, cz, 5, 6, '#FF9A50', 0.35, drop=0.2)


def adopt(obj, mat):
    """Moves a sculpted object into the chunk of its centre."""
    kit.parts.pop()
    mesh = obj.data
    c = sum((v.co for v in mesh.vertices), Vector()) / len(mesh.vertices)
    goal = target((-c.x, c.z, -c.y), None, zone + 'S')
    before = set(goal.bm.faces)
    goal.bm.from_mesh(mesh)
    bpy.data.objects.remove(obj)
    tag(goal, before, mat, True)


def statue(cx, cz):
    """The founder of the park: a 7 m mascot. One arm and half of the face are gone."""
    ring(cx, cz, 0, 2.9, 0, 0.5, 'Concrete', 10)
    ring(cx, cz, 0, 2.4, 0.5, 1.0, 'Tiles', 10)
    ox, oz = -cx, cz - 0  # the sculpting kit uses (x, front, up) with a mirrored x
    flip = -1  # it looks at the entrance

    def at(p):
        return np.stack([(p[..., 0] - ox) * flip, (p[..., 1] - oz) * flip, p[..., 2] - 1.0], -1)

    def body(p):
        q = at(p)
        d = ellipsoid(q, (0, 0, 2.5), (1.35, 1.10, 1.6))
        d = union(d, capsule(q, (0.62, 0, 1.4), (0.7, 0.1, 0.2), 0.52, 0.45), 0.35)
        d = union(d, capsule(q, (-0.62, 0, 1.4), (-0.7, 0.1, 0.2), 0.52, 0.45), 0.35)
        d = union(d, ellipsoid(q, (0.72, 0.42, 0.16), (0.55, 0.78, 0.3)), 0.12)
        d = union(d, ellipsoid(q, (-0.72, 0.42, 0.16), (0.55, 0.78, 0.3)), 0.12)
        d = union(d, capsule(q, (-1.1, 0.1, 3.1), (-2.0, 0.6, 3.5), 0.42, 0.34), 0.25)
        d = union(d, capsule(q, (-2.0, 0.6, 3.5), (-2.3, 0.9, 4.5), 0.33, 0.28), 0.12)
        d = union(d, ellipsoid(q, (-2.35, 0.95, 4.85), (0.42, 0.34, 0.45)), 0.12)
        d = union(d, capsule(q, (1.05, 0, 3.1), (1.5, 0.05, 2.95), 0.42, 0.38), 0.25)
        d = np.maximum(d, q[..., 0] - 1.42 + noise(q, 3, 5) * 0.25)  # the torn shoulder
        head = ellipsoid(q, (0, 0.1, 5.0), (1.45, 1.25, 1.25))
        head = union(head, ellipsoid(q, (-1.05, 0, 6.05), (0.5, 0.3, 0.5)), 0.15)
        head = union(head, ellipsoid(q, (1.05, 0, 6.05), (0.5, 0.3, 0.5)), 0.15)
        head = union(head, ellipsoid(q, (0, 1.05, 4.7), (0.62, 0.5, 0.42)), 0.2)
        head = cut(head, ellipsoid(q, (-0.52, 1.15, 5.3), (0.27, 0.3, 0.33)), 0.05)
        head = cut(head, ellipsoid(q, (0, 1.35, 4.28), (0.85, 0.6, 0.24)), 0.06)
        # Half of the face has fallen off
        gone = ellipsoid(q, (1.25, 0.9, 5.65), (1.05, 1.15, 1.15)) + noise(q, 2.6, 8) * 0.30
        head = cut(head, gone, 0.03)
        d = union(d, head, 0.18)
        return d + noise(p, 2.2, 3) * 0.05 + noise(p, 7, 4) * 0.02 + kit.cracks(p, 1.4, 0.09, 6, 0.03, 0.4)

    adopt(sculpt('Statue', body, (ox - 2.9, oz - 2.0, 0.9), (ox + 2.9, oz + 2.0, 7.9), 0.07, 16000, []), 'Concrete')

    def arm(p):
        d = capsule(p, (-3.2, 18.9, 0.35), (-4.6, 19.5, 0.32), 0.40, 0.30)
        d = union(d, ellipsoid(p, (-5.0, 19.7, 0.38), (0.5, 0.42, 0.42)), 0.12)
        return np.maximum(d, -p[..., 2] - 0.05) + noise(p, 3, 9) * 0.06

    adopt(sculpt('FallenArm', arm, (-5.8, 18.1, -0.1), (-2.4, 20.5, 1.0), 0.06, 2600, []), 'Concrete')
    for x, y, z in ((1.0, 6.2, 22.4), (1.4, 5.4, 22.0), (1.5, 4.0, 22.8)):
        tube([(-x - 0.3, y, z), (-x - 0.75, y + 0.2, z - 0.3), (-x - 0.9, y - 0.2, z - 0.5)], 0.025, 'Rust', sides=5)


def crt(x, z):
    """An old television on a cabinet. The tape goes into the recorder below. It is turned by 235 degrees."""
    yaw = 235
    r = lambda dx, dy, dz: (x + dx * math.cos(math.radians(yaw)) + dz * math.sin(math.radians(yaw)), dy, z - dx * math.sin(math.radians(yaw)) + dz * math.cos(math.radians(yaw)))

    def part(dx, dy, dz, w, h, d, mat, into=None, bevel=0.02):
        c = np.array(r(dx, dy, dz))
        box(c - np.array([w, h, d]) / 2, c + np.array([w, h, d]) / 2, mat, into, (0, yaw, 0), bevel)

    part(0, 0.36, 0, 1.25, 0.72, 0.62, 'Wood')
    part(0, 0.74, 0, 1.35, 0.05, 0.70, 'Wood')
    part(0, 0.84, 0.05, 0.62, 0.13, 0.42, 'Dark')
    part(0.05, 0.86, 0.265, 0.24, 0.035, 0.02, 'Glow')
    for s in (-1, 1):
        part(s * 0.44, 1.30, 0.10, 0.12, 0.78, 0.5, 'Wood')
    part(0, 1.65, 0.10, 1.0, 0.10, 0.5, 'Wood')
    part(0, 0.95, 0.10, 1.0, 0.10, 0.5, 'Wood')
    part(0, 1.30, -0.12, 0.84, 0.68, 0.36, 'Dark', bevel=0.08)
    part(0, 1.30, 0.17, 0.78, 0.62, 0.16, 'Dark')
    for s in (-1, 1):
        tube([r(s * 0.03, 1.70, 0), r(s * 0.32, 2.25, -0.05)], 0.008, 'Rust', sides=5)
    # The picture is a slightly curved grid with its own 0..1 UV
    name = dynamic('D_Screen', r(0, 1.30, 0.29))
    mesh = moving[name]
    uv = mesh.bm.loops.layers.uv.new('UVMap')
    n = 8
    grid = [[mesh.bm.verts.new(to_blender(r((i / n - 0.5) * 0.74, 1.30 + (j / n - 0.5) * 0.56, 0.29 - 0.05 * ((i / n - 0.5) ** 2 + (j / n - 0.5) ** 2) * 2))) for i in range(n + 1)] for j in range(n + 1)]
    for j in range(n):
        for i in range(n):
            f = mesh.bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
            f.material_index, f.smooth = SLOTS.index('Screen'), True
            for loop, (u, v) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                loop[uv].uv = (1 - u / n, v / n)
    mesh.keep_uv = True


# ---------------------------------------------------------- zone 2: factory
def rack(x, z, length, along='x', levels=4, seed=0):
    """Industrial shelving, 1.2 m deep and about 5 m high, full of crates and drums."""
    local = np.random.default_rng(seed)
    deep, step = 1.2, 1.45
    n = max(1, round(length / 2.7))
    bay = length / n
    P = (lambda a, y, b: (x + a, y, z + b)) if along == 'x' else (lambda a, y, b: (x + b, y, z + a))

    def bar(a0, y0, b0, a1, y1, b1, mat):
        box(P(a0, y0, b0), P(a1, y1, b1), mat)

    height = levels * step - 0.3
    for i in range(n + 1):
        a = i * bay
        for b in (-deep / 2, deep / 2):
            bar(a - 0.05, 0, b - 0.05, a + 0.05, height, b + 0.05, 'PaintedMetal')
        tube([P(a, 0.3, -deep / 2), P(a, 1.6, deep / 2), P(a, 2.9, -deep / 2), P(a, 4.2, deep / 2)], 0.018, 'Rust', sides=5)
    for k in range(levels):
        y = 0.18 + k * step
        if y > height:
            continue
        for b in (-deep / 2, deep / 2):
            bar(0, y - 0.13, b - 0.03, length, y, b + 0.03, 'Rust')
        bar(0, y, -deep / 2, length, y + 0.035, deep / 2, 'Grate')
        for i in range(n):
            a = i * bay + 0.25
            while a < (i + 1) * bay - 0.75:
                kind = local.random()
                s = local.uniform(0.55, 0.95)
                if kind < 0.60:
                    b = local.uniform(-0.12, 0.12)
                    bar(a, y + 0.035, b - s / 2, a + s, y + 0.035 + s * local.uniform(0.7, 1.05), b + s / 2, 'Wood')
                elif kind < 0.80:
                    c = P(a + 0.32, y + 0.035, 0)
                    tube([c, (c[0], c[1] + 0.9, c[2])], 0.29, local.choice(['PaintedMetal', 'Rust']), sides=12)
                elif kind < 0.90:
                    bar(a, y + 0.035, -0.4, a + s, y + 0.30, 0.4, 'Fabric')
                a += s + local.uniform(0.08, 0.35)


def conveyor(x0, x1, z):
    box((x0, 0.86, z - 0.5), (x1, 0.93, z + 0.5), 'Fabric')
    for s in (-1, 1):
        box((x0, 0.72, z + s * 0.56 - 0.05), (x1, 1.0, z + s * 0.56 + 0.05), 'Rust')
    x = x0 + 0.3
    while x < x1:
        tube([(x, 0.80, z - 0.52), (x, 0.80, z + 0.52)], 0.055, 'Rust', sides=8)
        x += 0.55
    x = x0 + 0.5
    while x < x1:
        for s in (-1, 1):
            box((x - 0.05, 0, z + s * 0.5 - 0.05), (x + 0.05, 0.8, z + s * 0.5 + 0.05), 'PaintedMetal')
        x += 2.4
    for x in (x0, x1):
        tube([(x, 0.80, z - 0.55), (x, 0.80, z + 0.55)], 0.13, 'Rust', sides=12)


def factory():
    global zone
    # Passage from the lobby
    box((-20, -0.3, 10), (-18, 0, 15), 'Plate')
    box((-20, 4, 9.8), (-18, 4.3, 15.2), 'Concrete')
    for z in (9.8, 15):
        box((-20, 0, z), (-18, 4, z + 0.2), 'Concrete')
    frame('z', -18.2, 10, 15, 0, 4)
    zone = 'Z2'
    frame('z', -19.8, 10, 15, 0, 4)
    box((-60, -0.3, 0), (-20, 0, 32), 'Floor')
    box((-60.4, 8, -0.4), (-19.6, 8.3, 32.4), 'Corrugated')
    wall('x', -0.2, -60.4, -19.6, 0, 8, 'Corrugated', base='Concrete', base_top=2.6)
    wall('x', 32.2, -60.4, -19.6, 0, 8, 'Corrugated', [(-56, -52, 0, 3.6)], base='Concrete', base_top=2.6)
    wall('z', -60.2, 0, 32, 0, 8, 'Corrugated', base='Concrete', base_top=2.6)
    wall('z', -19.8, 0, 32, 0, 8, 'Corrugated', [(10, 15, 0, 4)], base='Concrete', base_top=2.6)
    for x in np.arange(-56, -20, 8.0):
        for y in (7.3, 7.9):
            box((x - 0.1, y - 0.05, 0), (x + 0.1, y + 0.05, 32), 'Rust')
        for i in range(21):
            z = i * 1.5
            tube([(x, 7.3, z), (x, 7.9, z + 0.75), (x, 7.3, min(z + 1.5, 32))], 0.03, 'Rust', sides=5)
        for z in (0.2, 31.8):
            box((x - 0.2, 0, z - 0.2), (x + 0.2, 8, z + 0.2), 'Rust', bevel=0.02)
    pipes([(-59.4, 6.4, 0.3), (-59.4, 6.4, 31.7)], 4)
    pipes([(-59.6, 6.0, 31.3), (-20.2, 6.0, 31.3)], 3)

    # The maze between the racks. Every row has gaps, and two racks stand across.
    for i, (z, runs) in enumerate(((4.6, ((-56, 11), (-42, 8), (-31, 6))), (9.0, ((-57, 5.5), (-48.5, 11), (-34.5, 8))), (13.6, ((-56, 8), (-45, 5.5), (-37, 8))),
                                   (18.2, ((-57.5, 8), (-46.5, 11), (-32.5, 8))), (22.8, ((-54.5, 5.5), (-46.5, 8), (-35.5, 11))))):
        for j, (x, n) in enumerate(runs):
            rack(x, z, n, 'x', 4 if (i + j) % 3 else 3, 10 * i + j)
    rack(-41, 14.9, 2.7, 'z', 3, 71)
    rack(-50, 19.4, 2.7, 'z', 3, 72)
    conveyor(-47, -24, 27.6)
    for x, s, yaw in ((-44, 0.7, 8), (-38.2, 0.6, 30), (-33, 0.75, -12), (-27, 0.65, 5)):
        crate(x, 0.93, 27.6, s, yaw)
    for x, z, s, yaw in ((-23, 3, 1.2, 10), (-23.1, 4.4, 0.9, 40), (-22.4, 20, 1.2, 0), (-22.6, 21.4, 1.1, 25), (-22.4, 23.0, 0.9, 5), (-58.4, 26.5, 1.2, 12), (-58.5, 28.0, 1.0, 50), (-37.5, 30.2, 1.1, 20), (-29, 30.3, 1.2, 0)):
        crate(x, 0, z, s, yaw)
    crate(-23, 1.2, 3.1, 0.8, 35)
    crate(-22.4, 1.2, 20.1, 0.85, 15)
    for x, z in ((-21.4, 17.2), (-21.9, 17.9), (-21.2, 18.4), (-49.4, 30.6), (-48.7, 30.9), (-59.2, 2.2), (-58.6, 1.6)):
        tube([(x, 0, z), (x, 0.92, z)], 0.30, 'Rust' if x < -40 else 'PaintedMetal', sides=14)
    for x, z in ((-40, 7), (-52, 16), (-30, 20.4), (-26, 12)):
        debris(x, 0, z, 1.0, 8)
    for x, z, f in ((-25, 13, 0), (-33, 6.8, 0.4), (-44, 6.8, 0), (-54, 11.2, 0.7), (-40, 16, 0), (-30, 25.2, 0.2), (-44, 25.2, 0.5), (-54, 27.5, 0), (-54, 20.5, 0.3)):
        lamp(x, 5.6, z, 13, 10.5, '#FFD29A' if f < 0.4 else '#D5E0C0', f, drop=1.7)
    point('lever2', -59.75, 1.35, 11.3, 90)
    point('card1', 0, 1.12, 9.2, 180)
    point('pad1', -17.45, 0, 8.4, 90)
    point('card2', -23, 0.94, 4.4, 90)
    point('reader2', -51.4, 1.35, 31.95, 180)
    point('tape', -39.3, 1.15, 28.45, 0)
    box((-39.9, 0, 28.25), (-38.7, 1.05, 28.75), 'Wood', bevel=0.02)  # a desk next to the belt
    point('bubu', -33, 0, 15.9, 0)


# --------------------------------------------------------- generator room
def generator():
    global zone
    zone = 'Z3'
    for x in (-56.2, -52):
        box((x, 0, 32.4), (x + 0.2, 3.6, 34), 'Concrete')
    box((-56.2, 3.6, 32.4), (-51.8, 3.9, 34), 'Concrete')
    box((-56, -0.3, 32), (-52, 0, 34), 'Plate')
    frame('x', 32.2, -56, -52, 0, 3.6)
    box((-60, -0.3, 34), (-46, 0, 46), 'Plate')
    box((-60.4, 5, 33.6), (-45.6, 5.3, 46.4), 'Concrete')
    wall('x', 33.8, -60.4, -45.6, 0, 5, 'Concrete', [(-56, -52, 0, 3.6)])
    wall('x', 46.2, -60.4, -45.6, 0, 5, 'Concrete')
    wall('z', -60.2, 34, 46, 0, 5, 'Concrete')
    wall('z', -45.8, 34, 46, 0, 5, 'Concrete', [(40, 43.2, 0, 2.9)])
    frame('z', -45.8, 40, 43.2, 0, 2.9)
    # The generator: a drum on a frame, with a fan housing and pipes
    box((-58.8, 0, 38.2), (-53.6, 0.35, 41.2), 'Rust', bevel=0.04)
    tube([(-58.2, 1.35, 39.7), (-55.4, 1.35, 39.7)], 1.0, 'PaintedMetal', sides=20)
    for x in (-58.0, -57.1, -56.2, -55.5):
        tube([(x - 0.06, 1.35, 39.7), (x + 0.06, 1.35, 39.7)], 1.08, 'Rust', sides=20)
    box((-55.3, 0.35, 38.6), (-53.9, 2.3, 40.8), 'Plate', bevel=0.05)
    pipes([(-57, 2.3, 39.7), (-57, 4.6, 39.7), (-57, 4.6, 45.6)], 2, 0.3, 0.1)
    pipes([(-59.5, 0.4, 34.4), (-59.5, 4.4, 34.4), (-59.5, 4.4, 45.4)], 3)
    crate(-47, 0, 35.2, 1.1, 14)
    crate(-48.3, 0, 34.9, 0.8, 40)
    for x, z in ((-59.3, 44.8), (-58.6, 45.2)):
        tube([(x, 0, z), (x, 0.92, z)], 0.3, 'Rust', sides=14)
    lamp(-52, 3.9, 41.5, 11, 10, '#FFB46A', 0.3, drop=1.1)
    lamp(-57, 3.9, 36.2, 6, 7, '#C9D6C0', 0.7, drop=1.1)
    point('lever3', -50, 1.35, 45.75, 180)
    data['mannequins'].append([-55.0, 0, 35.8, 45])


# ----------------------------------------------------------- zone 3: tunnel
RAMP = (-24.0, -8.0)


def tunnel():
    global zone
    w, h = 3.2, 3.0

    def corridor(lo, hi, y0=0.0, walls='', roof=True):
        box((lo[0], y0 - 0.3, lo[1]), (hi[0], y0, hi[1]), 'Grate')
        if roof:
            box((lo[0], y0 + h, lo[1]), (hi[0], y0 + h + 0.2, hi[1]), 'Concrete')
        for side in walls:
            if side == 'S':
                box((lo[0], y0 - 0.3, lo[1] - 0.3), (hi[0], y0 + h + 0.2, lo[1]), 'Concrete')
            if side == 'N':
                box((lo[0], y0 - 0.3, hi[1]), (hi[0], y0 + h + 0.2, hi[1] + 0.3), 'Concrete')
            if side == 'W':
                box((lo[0] - 0.3, y0 - 0.3, lo[1]), (lo[0], y0 + h + 0.2, hi[1]), 'Concrete')
            if side == 'E':
                box((hi[0], y0 - 0.3, lo[1]), (hi[0] + 0.3, y0 + h + 0.2, hi[1]), 'Concrete')

    # Thresholds below the two doors
    box((-46, -0.3, 40), (-45.6, 0, 43.2), 'Plate')
    box((-5.2, 4.7, 46), (-2, 5, 46.4), 'Plate')
    corridor((-45.6, 40), (-33.2, 43.2), 0, 'SN')
    corridor((-33.2, 40), (-30, 43.2), 0, 'SE')
    corridor((-33.2, 43.2), (-30, 50.8), 0, 'WE')
    corridor((-33.2, 50.8), (-30, 54), 0, 'W')
    corridor((-30, 50.8), (RAMP[0], 54), 0, 'S')
    for a, b in ((-30, -28.2), (-25, RAMP[0])):
        box((a, -0.3, 54), (b, h + 0.2, 54.3), 'Concrete')
    corridor((RAMP[1], 50.8), (-5.2, 54), 5, 'SN')
    corridor((-5.2, 50.8), (-2, 54), 5, 'NE')
    corridor((-5.2, 46.4), (-2, 50.8), 5, 'WE')
    # The climb, as sloped slabs
    n = 4
    for i in range(n):
        a, b = (RAMP[0] + (RAMP[1] - RAMP[0]) * k / n for k in (i, i + 1))
        ya, yb = 5 * i / n, 5 * (i + 1) / n
        for lo, hi, z0, z1, mat in ((-0.3, 0, 50.8, 54, 'Plate'), (h, h + 0.2, 50.8, 54, 'Concrete'), (-0.3, h + 0.2, 50.5, 50.8, 'Concrete'), (-0.3, h + 0.2, 54, 54.3, 'Concrete')):
            mesh = target(((a + b) / 2, (ya + yb) / 2, 52), None, zone)
            before = set(mesh.bm.faces)
            v = [mesh.bm.verts.new(to_blender((x, y + k, z))) for z in (z0, z1) for x, y in ((a, ya), (b, yb)) for k in (lo, hi)]
            for f in ((0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)):
                mesh.bm.faces.new([v[k] for k in f])
            bmesh.ops.recalc_face_normals(mesh.bm, faces=[f for f in mesh.bm.faces if f not in before])
            tag(mesh, before, mat, False)
    # Pipes along the walls and below the roof
    pipes([(-45.4, 2.72, 40.5), (-30.5, 2.72, 40.5), (-30.5, 2.72, 51.2), (RAMP[0], 2.72, 51.2), (RAMP[1], 7.72, 53.5), (-5.6, 7.72, 53.5)], 3, 0.2, 0.065)
    pipes([(-45.4, 0.35, 42.95), (-33.5, 0.35, 42.95)], 1, 0.2, 0.1)
    pipes([(-32.95, 1.3, 43.6), (-32.95, 1.3, 53.0)], 1, 0.2, 0.11)
    pipes([(-29.6, 0.4, 51.05), (RAMP[0], 0.4, 51.05), (RAMP[1], 5.4, 51.05), (-5.4, 5.4, 51.05)], 1, 0.2, 0.09)
    for x in np.arange(-44, -34, 3.2):
        frame('z', x, 40.05, 43.15, 0, 2.85, 'Rust', 0.08, 0.18)
    for z in (45, 51.2):
        frame('x', z, -33.15, -30.05, 0, 2.85, 'Rust', 0.08, 0.18)
    red = '#FF2A18'
    for x, y, z, f in ((-43.5, 2.55, 41.6, 0), (-36, 2.55, 41.6, 0.5), (-31.6, 2.55, 46, 0), (-31.6, 2.55, 52.4, 0.4), (-26, 2.55, 52.4, 0), (-16, 5.05, 52.4, 0.2), (-7, 7.55, 52.4, 0), (-3.6, 7.55, 48.6, 0.3)):
        box((x - 0.12, y, z - 0.12), (x + 0.12, y + 0.14, z + 0.12), 'Dark')
        tube([(x, y, z), (x, y - 0.14, z)], [0.09, 0.05], 'Glow', sides=10)
        data['lights'].append(dict(pos=[x, y - 0.3, z], power=5, reach=7, color=red, flicker=f))
    for x, y, z, yaw in ((-37.5, 0.35, 42.85, 180), (-32.8, 1.3, 50.3, 90), (-20.0, 1.65, 51.15, 0), (-12.0, 4.15, 51.15, 0)):
        data['steam'].append([x, y, z, yaw])
    point('chase', -47.5, 0, 41.6, 90)


# ----------------------------------------------------- zone 4: control room
def control():
    global zone
    zone = 'Z4'
    y = 5.0
    box((-12, y - 0.3, 34), (12, y, 46), 'Plate')
    box((-12.4, y + 6, 33.6), (12.4, y + 6.3, 46.4), 'Corrugated')
    wall('x', 33.8, -12.4, 12.4, y, y + 6, 'Concrete', [(-8, 8, 6.1, 9)])
    wall('x', 46.2, -12.4, 12.4, y, y + 6, 'Concrete', [(-5.2, -2, y, y + 2.9), (5.8, 8.6, y, y + 2.7)])
    frame('x', 46.2, 5.8, 8.6, y, y + 2.7)
    wall('z', -12.2, 34, 46, y, y + 6, 'Concrete')
    wall('z', 12.2, 34, 46, y, y + 6, 'Concrete', [(37, 43, y, y + 4.6)])
    # Window to the lobby
    box((-8, 6.0, 32), (8, 6.1, 34), 'Rust')
    box((-8, 9.0, 32), (8, 9.1, 34), 'Rust')
    for x in (-8.1, 8):
        box((x, 6, 32.4), (x + 0.1, 9.1, 33.6), 'Concrete')
    for x in np.linspace(-8, 8, 7):
        box((x - 0.05, 6.1, 33.0), (x + 0.05, 9, 33.12), 'Rust')
    box((-8, 6.1, 33.05), (8, 9, 33.07), 'Glass')
    frame('x', 46.2, -5.2, -2, y, y + 2.9)
    frame('z', 12.2, 37, 43, y, y + 4.6, w=0.4, depth=0.9)
    # The desk below the window
    for x0, x1 in ((-7, -2.4), (-1.6, 3.2), (4.0, 7.4)):
        box((x0, y, 34.5), (x1, y + 0.82, 35.5), 'PaintedMetal', bevel=0.03)
        box((x0, y + 0.86, 34.35), (x1, y + 0.94, 35.45), 'Plate', turn=(-12, 0, 0))
        x = x0 + 0.25
        while x < x1 - 0.2:
            k = rng.random()
            if k < 0.35:
                tube([(x, y + 0.9, 35.0), (x, y + 1.15, 35.05)], [0.018, 0.018], 'Rust', sides=6)
                tube([(x, y + 1.13, 35.05), (x, y + 1.2, 35.06)], [0.04, 0.04], 'Dark', sides=8)
            else:
                box((x - 0.05, y + 0.95, 35.0), (x + 0.05, y + 1.02, 35.1), 'Glow' if k > 0.75 else 'Dark')
            x += rng.uniform(0.2, 0.4)
    # Switch cabinets and monitors
    for z in (36.2, 38, 39.8, 41.6, 43.4):
        box((-12, y, z - 0.8), (-11.2, y + 2.3, z + 0.8), 'PaintedMetal' if int(z) % 2 else 'Rust', bevel=0.03)
        for k in range(3):
            box((-11.2, y + 0.6 + k * 0.55, z - 0.5), (-11.17, y + 0.8 + k * 0.55, z + 0.5), 'Dark')
    for x in (2.5, 4.4):
        box((x - 0.8, y, 45.2), (x + 0.8, y + 1.9, 46), 'Rust', bevel=0.03)
        box((x - 0.6, y + 1.05, 45.16), (x + 0.6, y + 1.65, 45.2), 'Dark')
    pipes([(-11.6, y + 5.2, 34.5), (-11.6, y + 5.2, 45.5)], 4)
    pipes([(-11.5, y + 5.4, 45.5), (11.5, y + 5.4, 45.5)], 3)
    # Behind the exit gate
    box((12, y - 0.3, 37), (24.4, y, 43), 'Floor')
    box((12.4, y + 4.4, 36.8), (24.6, y + 4.9, 43.2), 'Concrete')
    for z in (36.8, 43):
        box((12.4, y - 0.3, z), (24.6, y + 4.9, z + 0.2), 'Concrete')
    for x, z, f in ((-7, 40, 0.3), (0, 40, 0), (7, 40, 0.1)):
        lamp(x, y + 4, z, 10, 9.5, '#FFC48C', f, drop=2)
    point('door', -1.3, 6.35, 45.75, 180)
    point('main', 10.4, 6.35, 45.75, 180)
    alarm_lamp(18, y + 4.2, 40, '#FFB46A', 8, 9, 0.2)
    point('exit', 15, 5, 40, 90)
    point('control', -3.6, 5, 44.6, 180)


# --------------------------------------------------------------- sector tools
def slope(x0, x1, z0, z1, y0, y1, h=3.0, floor='Plate', side='Concrete', n=4):
    """A sloped corridor along z with floor, roof and both walls."""
    for i in range(n):
        a, b = (z0 + (z1 - z0) * k / n for k in (i, i + 1))
        ya, yb = (y0 + (y1 - y0) * k / n for k in (i, i + 1))
        for lo, hi, p, q, mat in ((-0.3, 0, x0, x1, floor), (h, h + 0.25, x0, x1, side), (-0.3, h + 0.25, x0 - 0.3, x0, side), (-0.3, h + 0.25, x1, x1 + 0.3, side)):
            mesh = target(((p + q) / 2, (ya + yb) / 2, (a + b) / 2), None, zone)
            before = set(mesh.bm.faces)
            v = [mesh.bm.verts.new(to_blender((x, y + k, z))) for x in (p, q) for z, y in ((a, ya), (b, yb)) for k in (lo, hi)]
            for f in ((0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5)):
                mesh.bm.faces.new([v[k] for k in f])
            bmesh.ops.recalc_face_normals(mesh.bm, faces=[f for f in mesh.bm.faces if f not in before])
            tag(mesh, before, mat, False)


def alarm_lamp(x, y, z, color='#FF2A18', power=5, reach=7, flicker=0.0):
    box((x - 0.12, y, z - 0.12), (x + 0.12, y + 0.14, z + 0.12), 'Dark')
    tube([(x, y, z), (x, y - 0.14, z)], [0.09, 0.05], 'Glow', sides=10)
    data['lights'].append(dict(pos=[x, y - 0.3, z], power=power, reach=reach, color=color, flicker=flicker))


def specimen(x, y, z, seed, broken=False):
    """A glass tank on a steel foot. Something with a mascot's head hangs inside."""
    local = np.random.default_rng(seed)
    tube([(x, y, z), (x, y + 0.45, z)], [0.95, 0.85], 'Rust', sides=18)
    tube([(x, y + 0.45, z), (x, y + 0.55, z)], 0.90, 'PaintedMetal', sides=18)
    tube([(x, y + 2.75, z), (x, y + 3.05, z)], [0.90, 0.70], 'Rust', sides=18)
    tube([(x, y + 3.05, z), (x, y + 3.98, z)], 0.16, 'Rust', sides=8)
    for a in np.linspace(0, 2 * math.pi, 5)[:-1] + local.uniform(0, 1.5):
        px, pz = x + math.cos(a) * 0.84, z + math.sin(a) * 0.84
        tube([(px, y + 0.5, pz), (px, y + 2.8, pz)], 0.035, 'PaintedMetal', sides=6)
    if broken:
        debris(x, y, z + 0.8, 1.1, 10, 'Glass', (0.04, 0.14))
        ring(x, z, 0.76, 0.79, y + 0.5, y + 1.0, 'Glass', 16, tuple(local.choice(16, 7, False)))
        return
    ring(x, z, 0.76, 0.79, y + 0.5, y + 2.8, 'Glass', 16)
    lean = local.uniform(-0.12, 0.12)
    tube([(x, y + 0.9, z), (x + lean, y + 1.35, z), (x + lean, y + 1.75, z)], [0.10, 0.26, 0.15], 'Fabric', sides=10)
    tube([(x + lean, y + 1.72, z), (x + lean, y + 1.95, z), (x + lean, y + 2.25, z), (x + lean, y + 2.38, z)], [0.12, 0.27, 0.25, 0.08], 'Fabric', sides=12)
    for s in (-1, 1):
        tube([(x + lean + s * 0.16, y + 2.25, z), (x + lean + s * 0.24, y + 2.55, z)], [0.10, 0.05], 'Fabric', sides=8)
        tube([(x + lean + s * 0.2, y + 1.6, z), (x + s * 0.36, y + 1.2, z + 0.1), (x + s * 0.3, y + 0.8, z + 0.05)], [0.07, 0.06, 0.03], 'Fabric', sides=7)
        tube([(x + s * 0.07, y + 0.95, z), (x + s * 0.12, y + 0.62, z)], [0.09, 0.05], 'Fabric', sides=7)
    tube([(x + lean, y + 2.35, z), (x, y + 2.8, z)], 0.02, 'Dark', sides=5)


def machine(x, y, z, w, d, h, seed):
    """A cabinet with vents, dials and cable stubs."""
    local = np.random.default_rng(seed)
    box((x - w / 2, y, z - d / 2), (x + w / 2, y + h, z + d / 2), 'BluePlate', bevel=0.03)
    box((x - w / 2 - 0.03, y, z - d / 2 - 0.03), (x + w / 2 + 0.03, y + 0.12, z + d / 2 + 0.03), 'Rust', bevel=0.02)
    for s in (-1, 1):
        for k in range(5):
            box((x - w * 0.36, y + 0.3 + k * 0.11, z + s * (d / 2 + 0.012) - 0.012), (x + w * 0.36, y + 0.35 + k * 0.11, z + s * (d / 2 + 0.012) + 0.012), 'Dark')
        for k in range(4):
            px, py = x + local.uniform(-0.38, 0.38) * w, y + h * local.uniform(0.6, 0.92)
            box((px - 0.04, py - 0.03, z + s * d / 2 - 0.02), (px + 0.04, py + 0.03, z + s * d / 2 + 0.02), 'Glow' if local.random() < 0.45 else 'Dark')


# ------------------------------------------------------ sector 3: sub-levels
def labs():
    """Eight metres below the foundry. Two ramps join it to the tunnel."""
    global zone
    zone = 'Z5'
    y, h = -8.0, 4.0
    slope(-33.2, -30, 54, 72, 0, y)
    slope(-28.2, -25, 54, 72, 0, y)
    x0, x1, z0, z1 = -58.0, -8.0, 72.0, 104.0
    box((x0, y - 0.3, z0), (x1, y, 76), 'Damaged')
    box((x0, y - 0.3, 76), (-40, y, z1), 'LabTiles')
    box((-40, y - 0.3, 76), (-24, y, z1), 'Grate')
    box((-24, y - 0.3, 76), (x1, y, z1), 'LabTiles')
    box((x0 - 0.3, y + h, z0 - 0.3), (x1 + 0.3, y + h + 0.3, z1 + 0.3), 'Concrete')
    wall('x', z0 - 0.15, x0 - 0.3, x1 + 0.3, y, y + h, 'Moss', [(-33.2, -30, y, y + 3.0), (-28.2, -25, y, y + 3.0)], thick=0.3)
    wall('x', z1 + 0.15, x0 - 0.3, x1 + 0.3, y, y + h, 'Moss', thick=0.3)
    wall('z', x0 - 0.15, z0, z1, y, y + h, 'Moss', thick=0.3)
    wall('z', x1 + 0.15, z0, z1, y, y + h, 'Moss', thick=0.3)
    # The rooms, each with several ways out, so that a chase never ends in a corner
    holes = [(-55, -52.4, y, y + 2.7), (-45, -42.4, y, y + 2.7), (-36, -33.4, y, y + 2.7), (-28.6, -26, y, y + 2.7), (-21, -18.4, y, y + 2.7), (-12.6, -10, y, y + 2.7)]
    wall('x', 76, x0, x1, y, y + h, 'LabTiles', holes, thick=0.3)
    for a, b, _, _ in holes:
        frame('x', 76, a, b, y, y + 2.7, 'BluePlate', 0.14, 0.42)
    for x in (-40, -24):
        gaps = [(79, 81.6, y, y + 2.7), (91, 93.6, y, y + 2.7), (100, 102.6, y, y + 2.7)]
        wall('z', x, 76, z1, y, y + h, 'LabTiles', gaps, thick=0.3)
        for a, b, _, _ in gaps:
            frame('z', x, a, b, y, y + 2.7, 'BluePlate', 0.14, 0.42)
    # Specimen hall
    k = 0
    for z in (81.5, 86.5, 91.5, 96.5):
        for x in (-54.6, -50.2, -45.8):
            specimen(x, y, z, 300 + k, broken=k in (4, 9))
            k += 1
    # Pump hall: tall machines and pipes through the room
    for i, (x, z) in enumerate(((-36.6, 84), (-32, 84), (-27.4, 84), (-36.6, 89.4), (-27.4, 89.4), (-36.6, 96), (-32, 96), (-27.4, 96))):
        machine(x, y, z, 1.9, 1.3, 2.5, 400 + i)
        pipes([(x, y + 2.5, z), (x, y + 3.6, z)], 2, 0.35, 0.09)
    pipes([(-39.5, y + 3.55, 84), (-24.5, y + 3.55, 84)], 3)
    pipes([(-39.5, y + 3.55, 96), (-24.5, y + 3.55, 96)], 3)
    tube([(-32, y, 90), (-32, y + 0.7, 90)], [1.9, 1.75], 'Rust', sides=22)
    tube([(-32, y + 0.7, 90), (-32, y + 0.74, 90)], 1.5, 'Dark', sides=22)
    # Surgery and records
    for x, z in ((-19.5, 82), (-19.5, 87), (-13, 84.5)):
        box((x - 0.45, y + 0.78, z - 1.05), (x + 0.45, y + 0.88, z + 1.05), 'BluePlate', bevel=0.03)
        for sx in (-0.36, 0.36):
            for sz in (-0.9, 0.9):
                tube([(x + sx, y, z + sz), (x + sx, y + 0.8, z + sz)], 0.03, 'Rust', sides=6)
        box((x - 0.36, y + 0.88, z - 0.8), (x + 0.36, y + 1.0, z + 0.85), 'Fabric', turn=(0, 4, 0), bevel=0.04)
        tube([(x, y + h, z), (x, y + 2.35, z), (x + 0.3, y + 2.1, z)], 0.03, 'Rust', sides=6)
        tube([(x + 0.3, y + 2.12, z), (x + 0.3, y + 2.0, z)], [0.12, 0.32], 'PaintedMetal', sides=14)
    for z in (94, 97.2, 100.4):
        rack(-21.5, z, 5.4, 'x', 2, int(z))
    for i in range(5):
        machine(-9.1, y, 79.5 + i * 2.2, 1.4, 1.6, 2.1, 430 + i)
    # The corridor
    for x in np.arange(-56, -9, 6.0):
        frame('z', x, 72.05, 75.8, y, y + 3.7, 'Rust', 0.1, 0.24)
    pipes([(x0 + 0.2, y + 3.6, 72.6), (x1 - 0.2, y + 3.6, 72.6)], 3)
    for x, z, r in ((-49, 74, 0.9), (-15, 74.3, 1.1), (-42.4, 98.5, 1.0), (-30.4, 99.5, 1.2), (-15.5, 91, 1.0), (-56.5, 101, 0.9)):
        debris(x, y, z, r, 9)
    cold, green = '#BFE3FF', '#8CFFB0'
    for x, z, c, f in ((-52, 74, cold, 0.5), (-38, 74, cold, 0), (-20, 74, cold, 0.3), (-52.4, 84, green, 0), (-48, 89, green, 0.2), (-52.4, 94, green, 0), (-44, 101, cold, 0.6),
                       (-34.3, 80, cold, 0.4), (-32, 87, '#FFB46A', 0), (-29.7, 93, cold, 0.5), (-34, 100.5, '#FFB46A', 0), (-19.5, 84.5, '#E8F4FF', 0), (-13, 80, cold, 0.4), (-14, 90, '#E8F4FF', 0.6), (-13, 99, cold, 0)):
        lamp(x, y + 3.3, z, 10, 9.5, c, f, drop=0.7)
    for z in (59, 66):
        for x in (-31.6, -26.6):
            alarm_lamp(x, 2.55 - (z - 54) * 8 / 18, z, power=6, reach=8, flicker=0.2)
    point('labswitch', -30.25, -0.2, 58.2, 270)
    point('labs', -31.6, y, 73.8, 0)
    point('valve1', -57.75, y + 1.35, 89, 90)
    point('valve2', -32, y + 1.35, 103.75, 180)
    point('valve3', -8.25, y + 1.35, 96, 270)
    point('pad3', -16.2, y, 103.45, 180)
    point('card3', -13, y + 1.06, 84.2, 180)
    point('reader3', -23.9, y + 1.35, 72.25, 0)
    point('crawler', -48, y, 98.8, 180)
    point('escape3', -26.6, 0, 52.4, 90)


# ------------------------------------------------- sector 4: the overseer wing
def overseer():
    """Servers, holding cells and the office behind the control room."""
    global zone
    zone = 'Z6'
    y, h = 5.0, 4.4
    x0, x1, z0, z1 = -1.4, 22.0, 46.6, 70.0
    box((x0, y - 0.3, z0 - 0.4), (x1, y, z1), 'Plate')
    box((x0 - 0.3, y + h, z0 - 0.2), (x1 + 0.3, y + h + 0.3, z1 + 0.3), 'Concrete')
    wall('x', z0 + 0.0, 12.0, x1 + 0.3, y, y + h, 'Concrete', thick=0.3)
    wall('x', z1 + 0.15, x0 - 0.3, x1 + 0.3, y, y + h, 'Concrete', thick=0.3)
    wall('z', x0 - 0.0, z0, z1, y, y + h, 'Concrete', thick=0.3)
    wall('z', x1 + 0.15, z0, z1, y, y + h, 'Concrete', thick=0.3)
    # The server hall: rows of cabinets
    for row, z in enumerate((49.6, 52.6, 55.6)):
        for i in range(9):
            x = 1.6 + i * 2.2
            if (row, i) in ((0, 3), (1, 6), (2, 2), (1, 2), (0, 7)):
                continue
            machine(x, y, z, 1.9, 0.9, 2.3, 500 + row * 10 + i)
    pipes([(x0 + 0.3, y + 4.0, 51.1), (x1 - 0.3, y + 4.0, 51.1)], 4)
    pipes([(x0 + 0.3, y + 4.0, 54.1), (x1 - 0.3, y + 4.0, 54.1)], 4)
    # Holding cells on both ends, the office in the middle
    gaps = [(0.4, 2.8, y, y + 2.6), (8.0, 11.4, y, y + 2.6), (17.6, 20.0, y, y + 2.6)]
    wall('x', 60, x0, x1, y, y + h, 'Concrete', gaps, thick=0.3)
    for a, b, _, _ in gaps:
        frame('x', 60, a, b, y, y + 2.6, 'Rust', 0.16, 0.44)
    for x in (4.2, 15.6):
        wall('z', x, 60, z1, y, y + h, 'Concrete', [(66.2, 68.8, y, y + 2.6)], thick=0.3)
        frame('z', x, 66.2, 68.8, y, y + 2.6, 'Rust', 0.14, 0.42)
    for a, b in ((x0 + 0.2, 4.0), (15.8, x1 - 0.2)):  # bars that hang open
        for k in np.arange(a + 0.2, b, 0.32):
            if (k - a) % 2.4 > 1.1:
                tube([(k, y, 64.6), (k, y + h, 64.6)], 0.028, 'Rust', sides=6)
        box((a, y + 2.7, 64.55), (b, y + 2.8, 64.65), 'Rust')
        box((a + 0.3, y + 0.42, 62.6), (a + 2.2, y + 0.5, 63.5), 'Rust', bevel=0.02)
        box((a + 0.3, y + 0.5, 62.6), (a + 2.2, y + 0.64, 63.5), 'Fabric', bevel=0.04)
    # The Director's desk and a wall of dead screens
    box((7.2, y + 0.72, 66.0), (12.6, y + 0.82, 67.3), 'Wood', bevel=0.02)
    for x in (7.5, 12.3):
        box((x - 0.2, y, 66.1), (x + 0.2, y + 0.72, 67.2), 'Wood', bevel=0.02)
    for r in range(3):
        for c in range(6):
            x = 6.3 + c * 1.45
            box((x - 0.64, y + 0.95 + r * 1.05, 69.55), (x + 0.64, y + 1.90 + r * 1.05, 70.0), 'Dark', bevel=0.04)
            box((x - 0.54, y + 1.05 + r * 1.05, 69.52), (x + 0.54, y + 1.80 + r * 1.05, 69.56), 'Glow' if (r * 5 + c * 3) % 7 == 2 else 'Dark')
    crate(18.6, y, 58.2, 0.9, 20)
    crate(0.4, y, 58.4, 0.8, 35)
    for x, z in ((10.5, 58.3), (18.4, 67.8), (1.2, 68.6)):
        debris(x, y, z, 0.9, 8)
    for x, z, c, f in ((3, 51.1, '#9FD0FF', 0.2), (11, 51.1, '#9FD0FF', 0), (18.5, 54.1, '#9FD0FF', 0.5), (6, 58, '#FFC48C', 0), (15.5, 58, '#FFC48C', 0.4), (1.4, 63, '#D5E0C0', 0.6), (18.8, 63, '#D5E0C0', 0.2), (9.9, 64, '#FF8A60', 0)):
        lamp(x, y + 3.6, z, 10, 9.5, c, f, drop=0.8)
    point('lever4', 21.75, y + 1.35, 53, 270)
    point('lever5', 0.6, y + 1.35, 69.75, 180)
    point('lever6', 21.75, y + 1.35, 68, 270)
    point('pad4', 9.9, y, 68.95, 180)
    point('warden', 11, y, 58.2, 0)


# ------------------------------------------------- sector 5: the prototype core
def core():
    global zone
    zone = 'Z7'
    y, cx, cz = 5.0, 44.0, 40.0
    ring(cx, cz, 7.6, 20.6, y - 0.4, y, 'Damaged', 24)
    ring(cx, cz, 7.4, 7.9, y - 0.45, y + 0.12, 'Rust', 24)
    ring(cx, cz, 0, 7.6, y - 9.3, y - 9, 'Rust', 24)
    ring(cx, cz, 7.6, 7.9, y - 9, y - 0.4, 'Concrete', 24)
    ring(cx, cz, 20.0, 20.6, y, y + 4.4, 'Concrete', 24, (6, 18))
    ring(cx, cz, 20.0, 20.6, y + 4.4, y + 14, 'Moss', 24)
    ring(cx, cz, 0, 20.6, y + 14, y + 14.4, 'Corrugated', 24)
    ring(cx, cz, 19.7, 20.1, y + 4.4, y + 4.9, 'Rust', 24)
    rim = [(cx + math.sin(a) * 8.1, cz - math.cos(a) * 8.1) for a in np.linspace(0, 2 * math.pi, 25)]
    rail(rim, y)
    # The core: a spine of rings, cables and hanging mascot heads above the pit
    for i, r in enumerate((3.4, 2.6, 2.0, 2.4, 3.0)):
        k = y - 5 + i * 3.6
        tube([(cx, k - 0.35, cz), (cx, k + 0.35, cz)], [r, r * 0.92], 'Rust', sides=26)
        tube([(cx, k + 0.35, cz), (cx, k + 0.55, cz)], r * 0.7, 'Glow', sides=26)
    tube([(cx, y - 9, cz), (cx, y + 14, cz)], 1.1, 'BluePlate', sides=20)
    local = np.random.default_rng(77)
    for i in range(16):
        a, r = i / 16 * 2 * math.pi, local.uniform(3.6, 6.2)
        x, z, low = cx + math.cos(a) * r, cz + math.sin(a) * r, y + local.uniform(1.8, 7)
        tube([(x, y + 14, z), (x + 0.3, (y + 14 + low) / 2, z), (x, low + 0.4, z)], 0.035, 'Dark', sides=5)
        tube([(x, low + 0.45, z), (x, low + 0.2, z), (x, low - 0.12, z), (x, low - 0.32, z)], [0.10, 0.34, 0.32, 0.12], 'Fabric', sides=12)
        for s in (-1, 1):
            tube([(x + s * 0.2, low + 0.3, z), (x + s * 0.3, low + 0.62, z)], [0.12, 0.05], 'Fabric', sides=7)
    # Buttresses break the view and give cover
    for i in range(8):
        a = (i + 0.5) / 8 * 2 * math.pi
        x, z = cx + math.cos(a) * 14, cz + math.sin(a) * 14
        box((x - 0.8, y, z - 0.8), (x + 0.8, y + 14, z + 0.8), 'Concrete', bevel=0.12)
        box((x - 0.95, y, z - 0.95), (x + 0.95, y + 0.4, z + 0.95), 'Rust', bevel=0.03)
        box((x - 0.86, y + 2.4, z - 0.86), (x + 0.86, y + 2.55, z + 0.86), 'Rust')
        tube([(x + 0.9, y + 0.4, z), (x + 0.9, y + 13.8, z)], 0.09, 'Rust', sides=8)
        debris(x + 1.4, y, z + 0.6, 0.8, 5)
    for i in range(12):  # cabinets along the wall
        a = (i + 0.5) / 12 * 2 * math.pi
        if abs(math.sin(a)) < 0.3:
            continue
        machine(cx + math.cos(a) * 18.2, y, cz + math.sin(a) * 18.2, 1.5, 1.2, 2.2, 600 + i)
    # The way out
    box((63.4, y - 0.3, 37), (78, y, 43), 'Floor')
    box((63.8, y + 4.4, 36.8), (78, y + 4.7, 43.2), 'Concrete')
    for z in (36.8, 43):
        box((63.6, y - 0.3, z), (78, y + 4.7, z + 0.2), 'Concrete')
    box((78, y - 0.3, 36.8), (78.2, y + 4.7, 43.2), 'Glow')
    for i in range(8):
        a = i / 8 * 2 * math.pi + 0.2
        alarm_lamp(cx + math.cos(a) * 17, y + 5.2, cz + math.sin(a) * 17, '#FF5A30' if i % 2 else '#FFB46A', 14, 12, 0.25 * (i % 3 == 1))
    for dx, dz in ((0, 9), (0, -9), (9, 0), (-9, 0)):
        alarm_lamp(cx + dx, y + 7, cz + dz, '#FF3A20', 14, 13)
    point('lock1', 44, y + 1.35, 21.0, 0)
    point('lock2', 57.6, y + 1.35, 54.0, 225)
    point('lock3', 30.4, y + 1.35, 54.0, 135)
    point('core', 44, y + 1.35, 58.9, 180)
    point('prototype', 58, y, 40, 270)
    point('core_in', 25.5, y, 40, 90)
    point('way_out', 71, y, 40, 90)


# ---------------------------------------------------------- moving objects
def movers():
    def slats(name, x0, x1, h, thick=0.12, mat='Corrugated'):
        for i in range(math.ceil(h / 0.3)):
            box((x0, moving[name].origin[1] + i * 0.3, moving[name].origin[2] - thick / 2), (x1, moving[name].origin[1] + min(h, (i + 1) * 0.3) - 0.015, moving[name].origin[2] + thick / 2), mat, name, bevel=0.012)
        box((x0, moving[name].origin[1], moving[name].origin[2] - 0.1), (x1, moving[name].origin[1] + 0.16, moving[name].origin[2] + 0.1), 'Rust', name, bevel=0.02)

    def slab(name, axis, a, b, h, ribs=3):
        """A heavy steel door with ribs and bolts, across a passage."""
        ox, oy, oz = moving[name].origin
        P = (lambda s, y, d: (s, oy + y, oz + d)) if axis == 'x' else (lambda s, y, d: (ox + d, oy + y, s))
        box(P(a, 0, -0.07), P(b, h, 0.07), 'PaintedMetal', name, bevel=0.02)
        for i in range(ribs):
            y = h * (i + 0.5) / ribs
            box(P(a, y - 0.08, -0.13), P(b, y + 0.08, 0.13), 'Rust', name, bevel=0.02)
        for s in (a + 0.09, b - 0.09):
            box(P(s - 0.09, 0, -0.12), P(s + 0.09, h, 0.12), 'Rust', name, bevel=0.02)
        for i in range(int((b - a) / 0.4)):
            for d in (-0.13, 0.13):
                c = np.array(P(a + 0.3 + i * 0.4, h * 0.5 / ribs, d))
                box(c - 0.025, c + 0.025, 'Dark', name)

    slats(dynamic('D_Shutter', (-54, 0, 32.6)), -56, -52, 3.6)
    slab(dynamic('D_TunnelDoor', (-45.8, 0, 41.6)), 'z', 40, 43.2, 2.9)
    slab(dynamic('D_CrouchGate', (-31.6, 1.28, 48)), 'x', -33.2, -30, 1.75, 2)
    slab(dynamic('D_ControlDoor', (-3.6, 5, 46.2)), 'x', -5.2, -2, 2.9)
    slab(dynamic('D_ExitN', (12.2, 5, 41.5)), 'z', 40, 43, 4.6, 5)
    slab(dynamic('D_ExitS', (12.2, 5, 38.5)), 'z', 37, 40, 4.6, 5)
    slab(dynamic('D_FoundryGate', (-19, 0, 12.5)), 'z', 10, 15, 4, 4)
    slab(dynamic('D_LabDoor', (-31.6, 0, 54.15)), 'x', -33.2, -30, 3.0)
    slab(dynamic('D_Bulkhead', (-30, 0, 52.4)), 'z', 50.8, 54, 3.0)
    slab(dynamic('D_LabExit', (-26.6, -8, 71.85)), 'x', -28.2, -25, 3.0)
    slab(dynamic('D_CoreExit', (64, 5, 40)), 'z', 37, 43, 4.4, 4)
    for i, (x, y) in enumerate(((-40.5, 0), (-27.4, 0), (-6.6, 5))):
        z0 = 40 if i == 0 else 50.8
        name = dynamic('D_Barrier%d' % i, (x, y, z0 + 1.6))
        for k, (a, b, t) in enumerate(((0.12, 0.34, 3), (0.42, 0.64, -4))):
            box((x - 0.04, y + a, z0 + 0.05), (x + 0.04, y + b, z0 + 3.15), 'Wood', name, (t, 0, 0))
        for z in (z0 + 0.35, z0 + 2.85):
            box((x - 0.16, y, z - 0.06), (x + 0.16, y + 0.70, z + 0.06), 'Rust', name, bevel=0.015)
    # A power lever: the plate faces +z, the handle turns around its pivot
    name = dynamic('D_LeverBase', (0, 0, 0))
    box((-0.32, -0.45, 0), (0.32, 0.45, 0.06), 'PaintedMetal', name, bevel=0.015)
    box((-0.17, -0.30, 0.06), (0.17, 0.30, 0.15), 'Rust', name, bevel=0.02)
    for x in (-0.27, 0.27):
        for y in (-0.4, 0.4):
            box((x - 0.025, y - 0.025, 0.05), (x + 0.025, y + 0.025, 0.085), 'Dark', name)
    box((-0.05, 0.33, 0.06), (0.05, 0.42, 0.10), 'Glow', name)
    name = dynamic('D_LeverHandle', (0, 0, 0.13))
    for x in (-0.1, 0.1):
        tube([(x, 0, 0.13), (x, 0.05, 0.36)], 0.018, 'Rust', name, 7)
    tube([(-0.16, 0.055, 0.37), (0.16, 0.055, 0.37)], 0.034, 'Wood', name, 10)
    # An access card on a torn neck strap
    name = dynamic('D_Card', (0, 0, 0))
    box((-0.054, 0, -0.086), (0.054, 0.006, 0.086), 'Plaster', name, bevel=0.0015)
    box((-0.054, 0.0062, 0.052), (0.054, 0.0072, 0.076), 'Glow', name)
    box((-0.040, 0.0062, -0.030), (0.004, 0.0072, 0.036), 'Dark', name)
    tube([(0, 0.004, 0.082), (0.05, 0.010, 0.15), (0.16, 0.008, 0.17), (0.20, 0.006, 0.05), (0.13, 0.006, -0.06), (0.22, 0.005, -0.14)], 0.007, 'Fabric', name, 6)
    # A card reader: the slot faces +z
    name = dynamic('D_Reader', (0, 0, 0))
    box((-0.13, -0.22, 0), (0.13, 0.22, 0.07), 'PaintedMetal', name, bevel=0.012)
    box((-0.10, 0.03, 0.07), (0.10, 0.17, 0.085), 'Dark', name, bevel=0.005)
    box((-0.08, 0.05, 0.085), (0.08, 0.15, 0.088), 'Glow', name)
    box((0.055, -0.19, 0.07), (0.10, 0.0, 0.115), 'Rust', name, bevel=0.006)
    box((0.020, -0.19, 0.07), (0.042, 0.0, 0.115), 'Rust', name, bevel=0.006)
    tube([(-0.05, -0.22, 0.03), (-0.06, -0.60, 0.03), (-0.02, -1.30, 0.02)], 0.014, 'Dark', name, 6)
    # A coolant valve: the pipe and its bolts, then the wheel that turns around +z
    name = dynamic('D_ValveBase', (0, 0, 0))
    tube([(-0.55, 0, 0.12), (0.55, 0, 0.12)], 0.12, 'Rust', name, 16)
    for x in (-0.55, -0.24, 0.24, 0.55):
        tube([(x - 0.03, 0, 0.12), (x + 0.03, 0, 0.12)], 0.175, 'PaintedMetal', name, 16)
    tube([(0, 0, 0.12), (0, 0, 0.32)], [0.10, 0.06], 'Rust', name, 12)
    name = dynamic('D_ValveWheel', (0, 0, 0.36))
    tube([(0.24 * math.cos(a), 0.24 * math.sin(a), 0.36) for a in np.linspace(0, 2 * math.pi, 29)], 0.026, 'PaintedMetal', name, 8, caps=False)
    for i in range(5):
        a = i / 5 * 2 * math.pi
        tube([(0, 0, 0.36), (0.23 * math.cos(a), 0.23 * math.sin(a), 0.36)], 0.017, 'Rust', name, 6)
    tube([(0, 0, 0.30), (0, 0, 0.40)], [0.05, 0.035], 'Rust', name, 10)
    # The console of the core
    name = dynamic('D_Console', (0, 0, 0))
    box((-0.95, -1.35, -0.45), (0.95, -0.42, 0.18), 'BluePlate', name, bevel=0.03)
    box((-0.98, -0.44, -0.48), (0.98, -0.30, 0.30), 'Rust', name, (14, 0, 0), 0.02)
    box((-0.90, -0.30, -0.50), (0.90, 0.62, -0.36), 'PaintedMetal', name, bevel=0.03)
    for i, x in enumerate((-0.58, 0.0, 0.58)):
        box((x - 0.25, 0.10, -0.36), (x + 0.25, 0.50, -0.33), 'Dark', name, bevel=0.01)
        box((x - 0.21, 0.14, -0.33), (x + 0.21, 0.46, -0.325), 'Glow' if i != 1 else 'Dark', name)
    for i in range(9):
        x = -0.72 + i * 0.18
        tube([(x, -0.26, 0.12), (x, -0.20, 0.13)], 0.022, 'Glow' if i % 3 == 0 else 'Dark', name, 8)
    for x in (-0.7, 0.7):
        tube([(x, -1.30, -0.30), (x * 1.3, -1.32, -0.75), (x * 1.6, -1.30, -1.4)], 0.05, 'Dark', name, 8)
    name = dynamic('D_Tape', (0, 0, 0))
    box((-0.095, 0, -0.052), (0.095, 0.026, 0.052), 'Dark', name, bevel=0.004)
    box((-0.06, 0.026, -0.03), (0.06, 0.028, 0.03), 'Plaster', name)


def finish(name, mesh, keep=False):
    bm = mesh.bm
    if not getattr(mesh, 'keep_uv', False):
        uv = bm.loops.layers.uv.new('UVMap')
        bm.normal_update()
        for f in bm.faces:
            size = TILE[SLOTS[f.material_index]]
            n = [abs(c) for c in f.normal]
            axis = n.index(max(n))
            for loop in f.loops:
                c = loop.vert.co
                # Upright on every wall, so that streaks and planks run down
                loop[uv].uv = ((c.x, c.y) if axis == 2 else (c.x, c.z) if axis == 1 else (c.y, c.z))
                loop[uv].uv /= size
    origin = to_blender(mesh.origin)
    bmesh.ops.translate(bm, verts=bm.verts, vec=-origin)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    used = sorted({f.material_index for f in bm.faces})
    for f in bm.faces:
        f.material_index = used.index(f.material_index)
    out = bpy.data.meshes.new(name)
    bm.to_mesh(out)
    bm.free()
    for i in used:
        out.materials.append(mats[SLOTS[i]])
    obj = bpy.data.objects.new(name, out)
    obj.location = origin
    bpy.context.collection.objects.link(obj)
    return obj


lobby()
factory()
generator()
tunnel()
control()
labs()
overseer()
core()
movers()
# Shop dummies. The first one in the game's list (generator room) and one of the others is the Mimic.
data['mannequins'] += [[-9.2, 0, 15.5, 140], [9.6, 0, 11.6, 230], [-15.8, 0, 28.6, 150], [16.4, 5, 5.5, 330], [-28, 0, 7.0, 90], [-47.6, 0, 16.0, 270], [-51.5, 0, 25.2, 60]]
data['hides'] = [[-17.75, 0, 21.5, 90], [17.75, 0, 14.5, 270], [-24.5, 0, 0.35, 0], [-59.75, 0, 21.0, 90], [-20.35, 0, 27.0, 270], [-17.75, 5, 14, 90],
                 [-57.7, -8, 78.5, 90], [-40.45, -8, 87, 270], [-24.45, -8, 87, 270], [-23.55, -8, 90, 90], [-8.35, -8, 102, 270], [-50, -8, 72.4, 0],
                 [-1.0, 5, 53, 90], [21.7, 5, 49, 270], [14.5, 5, 59.6, 180], [5.6, 5, 60.4, 0], [30.8, 5, 26.8, 45], [57.2, 5, 26.8, 315]]

made = [finish('%s_%d_%d_%d' % key, mesh) for key, mesh in sorted(chunks.items())]
made += [finish(name, mesh) for name, mesh in moving.items()]
for o in made:
    o.select_set(True)
print('MAP objects', len(made), 'triangles', sum(len(o.data.polygons) for o in made), 'largest', max((len(o.data.polygons), o.name) for o in made), flush=True)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', bake_anim=False, mesh_smooth_type='FACE', use_tspace=False)
with open(MARKERS, 'w', encoding='utf-8') as f:
    # Unity's JsonUtility needs lists of objects
    json.dump(dict(points=[dict(name=k, pos=v[:3], yaw=v[3]) for k, v in data['points'].items()], lights=data['lights'],
                   mannequins=[dict(pos=v[:3], yaw=v[3]) for v in data['mannequins']], hides=[dict(pos=v[:3], yaw=v[3]) for v in data['hides']],
                   steam=[dict(pos=v[:3], yaw=v[3]) for v in data['steam']]), f, indent=1)
print('MAP DONE', flush=True)
