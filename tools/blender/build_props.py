"""Builds the corridor props as one FBX. Each object becomes a prefab in ProjectSetup.

blender --background --factory-startup --python tools/blender/build_props.py -- OUT.fbx [PREVIEW.png]
Coordinates are (x, front, up) in metres. Wall props have their back at front = 0.
Material names match the ones in Assets/Resources/Materials. UVs use 1 unit per metre.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

args = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
rng = np.random.default_rng(3)
COLORS = {'Rust': (0.25, 0.12, 0.07), 'Paint': (0.30, 0.36, 0.33), 'PaintRed': (0.32, 0.07, 0.05), 'Wood': (0.20, 0.12, 0.06), 'Dark': (0.02, 0.02, 0.02), 'Glass': (0.2, 0.3, 0.3), 'Paper': (0.6, 0.55, 0.4)}
mats = {}
for name, color in COLORS.items():
    mats[name] = bpy.data.materials.new(name)
    mats[name].diffuse_color = (*color, 1)
    mats[name].use_nodes = True
    mats[name].node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*color, 1)
objects = []


class Prop:
    def __init__(self, name):
        self.name, self.bm, self.slots = name, bmesh.new(), []

    def slot(self, mat):
        if mat not in self.slots:
            self.slots.append(mat)
        return self.slots.index(mat)

    def take(self, before, mat, smooth=False):
        i = self.slot(mat)
        for f in self.bm.faces:
            if f not in before:
                f.material_index = i
                f.smooth = smooth

    def box(self, center, size, mat, turn=(0, 0, 0), bevel=0.008):
        before = set(self.bm.faces)
        m = Matrix.Translation((center[0], -center[1], center[2])) @ Euler([math.radians(a) for a in turn]).to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1))
        made = bmesh.ops.create_cube(self.bm, size=1, matrix=m)
        if bevel and min(size) > bevel * 3:
            edges = list({e for v in made['verts'] for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=1, affect='EDGES')
        self.take(before, mat)

    def tube(self, path, r, mat, sides=8):
        before = set(self.bm.faces)
        path = [Vector((p[0], -p[1], p[2])) for p in path]
        rings, side = [], None
        for i, p in enumerate(path):
            t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            if side is None:
                side = t.cross(Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0)))
            side = (side - t * side.dot(t)).normalized()
            up = t.cross(side)
            rings.append([self.bm.verts.new(p + r * (math.cos(a) * side + math.sin(a) * up)) for a in np.linspace(0, 2 * math.pi, sides + 1)[:-1]])
        for a, b in zip(rings, rings[1:]):
            for s in range(sides):
                self.bm.faces.new((a[s], a[(s + 1) % sides], b[(s + 1) % sides], b[s]))
        self.bm.faces.new(rings[0][::-1])
        self.bm.faces.new(rings[-1])
        self.take(before, mat, True)

    def sheet(self, points, mat):
        before = set(self.bm.faces)
        self.bm.faces.new([self.bm.verts.new((p[0], -p[1], p[2])) for p in points])
        self.take(before, mat)

    def done(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=[f for f in self.bm.faces if mats[self.slots[f.material_index]].name not in ('Glass', 'Paper')])
        uv = self.bm.loops.layers.uv.new('UVMap')
        for f in self.bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            name = self.slots[f.material_index]
            for loop in f.loops:
                c = loop.vert.co
                u, v = ((c.y, c.z), (c.x, c.z), (c.x, c.y))[ax]
                loop[uv].uv = (u, v) if name != 'Glass' else (c.x * 0.9 + 0.5, c.z * 0.9 - 0.9)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        for s in self.slots:
            mesh.materials.append(mats[s])
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(obj)
        objects.append(obj)
        print(self.name, sum(len(p.vertices) - 2 for p in mesh.polygons), 'tris')


# Abandoned ticket booth, 1.9 m wide
p = Prop('Booth')
p.box((0, 0.30, 0.50), (1.9, 0.60, 1.0), 'PaintRed')
for i in range(6):
    p.box((-0.78 + i * 0.312, 0.61, 0.50), (0.26, 0.03, 0.78), 'Wood')
p.box((0, 0.38, 1.03), (2.0, 0.86, 0.07), 'Wood')
for x in (-0.92, 0.92):
    p.box((x, 0.32, 1.66), (0.09, 0.56, 1.25), 'PaintRed')
p.box((0, 0.32, 2.36), (2.0, 0.66, 0.30), 'PaintRed')
p.box((0, 0.66, 2.36), (1.55, 0.03, 0.20), 'Dark')
p.box((0, 0.03, 1.66), (1.8, 0.04, 1.25), 'Dark')
p.sheet([(-0.88, 0.50, 1.07), (0.88, 0.50, 1.07), (0.88, 0.50, 2.22), (-0.88, 0.50, 2.22)], 'Glass')
for i in range(8):
    x = -0.77 + i * 0.22
    if i == 5:  # one bar is bent out
        p.tube([(x, 0.53, 1.07), (x + 0.05, 0.60, 1.35), (x + 0.16, 0.74, 1.62), (x + 0.13, 0.80, 1.80)], 0.011, 'Rust', 6)
    else:
        p.tube([(x, 0.53, 1.07), (x, 0.53, 2.22)], 0.011, 'Rust', 6)
p.box((0, 0.53, 1.62), (1.76, 0.025, 0.03), 'Rust', bevel=0)
p.box((-0.45, 0.68, 1.085), (0.34, 0.24, 0.03), 'Rust')
p.box((0.50, 0.24, 1.17), (0.34, 0.26, 0.22), 'Paint', (0, 0, 14))
for i in range(5):
    p.box((rng.uniform(-0.3, 0.8), rng.uniform(0.55, 0.75), 1.072 + i * 0.002), (0.10, 0.05, 0.002), 'Paper', (0, 0, rng.uniform(0, 180)), 0)
p.done()

# Waiting bench. One seat hangs down.
p = Prop('Bench')
for x in (-0.82, 0.0, 0.82):
    p.box((x, 0.36, 0.20), (0.05, 0.05, 0.40), 'Rust')
    p.box((x, 0.36, 0.02), (0.06, 0.52, 0.04), 'Rust')
    p.tube([(x, 0.40, 0.38), (x, 0.16, 0.42), (x, 0.07, 0.86)], 0.018, 'Rust', 6)
p.tube([(-0.95, 0.34, 0.39), (0.95, 0.34, 0.39)], 0.026, 'Rust')
for i, x in enumerate((-0.68, -0.22, 0.24, 0.70)):
    if i == 2:
        p.box((x, 0.47, 0.24), (0.42, 0.42, 0.03), 'PaintRed', (52, 6, 0), 0.012)
        continue
    p.box((x, 0.37, 0.435), (0.42, 0.42, 0.03), 'PaintRed', (3, 0, 0), 0.012)
    p.box((x, 0.115, 0.70), (0.42, 0.03, 0.40), 'PaintRed', (-13, 0, 4 if i == 3 else 0), 0.012)
p.done()

# Broken chair, on its side
p = Prop('Chair')
p.box((0, 0.42, 0.24), (0.40, 0.03, 0.40), 'Wood', (8, 0, 12), 0.01)
p.box((0.10, 0.62, 0.05), (0.40, 0.36, 0.03), 'Wood', (4, 3, 20), 0.01)
for a, b in (((-0.18, 0.40, 0.06), (-0.26, 0.86, 0.10)), ((0.17, 0.44, 0.08), (0.22, 0.92, 0.04)), ((-0.17, 0.42, 0.42), (-0.30, 0.80, 0.50))):
    p.tube([a, b], 0.016, 'Rust', 6)
p.done()

# Fluorescent fitting. The tube itself is added in the game, because it flickers.
p = Prop('Lamp')
p.box((0, 0, -0.045), (1.45, 0.24, 0.06), 'Paint')
for s in (-1, 1):
    p.box((s * 0.66, 0, -0.10), (0.05, 0.20, 0.07), 'Dark')
    p.tube([(s * 0.5, 0, 0), (s * 0.5, 0, 0.05)], 0.01, 'Rust', 5)
p.sheet([(-0.70, 0.12, -0.075), (0.70, 0.12, -0.075), (0.66, 0.20, -0.14), (-0.66, 0.20, -0.14)], 'Paint')
p.sheet([(0.70, -0.12, -0.075), (-0.70, -0.12, -0.075), (-0.66, -0.20, -0.14), (0.66, -0.20, -0.14)], 'Paint')
p.tube([(0.60, 0.05, -0.08), (0.66, 0.10, -0.30), (0.62, 0.06, -0.48)], 0.006, 'Dark', 5)
p.done()

# Pipes for one 4 m cell. They run along x next to the ceiling.
p = Prop('Pipes')
for y, z, r in ((0.13, 2.80, 0.075), (0.32, 2.86, 0.045), (0.13, 2.60, 0.035)):
    p.tube([(-2, y, z), (2, y, z)], r, 'Rust', 10)
    for x in (-1.2, 0.9):
        p.tube([(x, y, z), (x + 0.10, y, z)], r * 1.35, 'Rust', 10)
for x in (-1.6, 0.3, 1.7):
    p.box((x, 0.20, 2.955), (0.05, 0.40, 0.03), 'Dark')
    p.box((x, 0.02, 2.78), (0.05, 0.03, 0.44), 'Dark')
p.tube([(-0.55, 0.13, 2.80), (-0.55, 0.30, 2.80)], 0.022, 'Rust', 6)
p.tube([(-0.55 + 0.10 * math.cos(a), 0.30, 2.80 + 0.10 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 15)], 0.012, 'PaintRed', 6)
p.tube([(1.35, 0.13, 2.80), (1.35, 0.13, 0.0)], 0.045, 'Rust', 9)
p.box((1.35, 0.06, 1.5), (0.16, 0.10, 0.04), 'Dark')
p.done()

# Loose cables that hang from the ceiling
p = Prop('Cables')
for i in range(5):
    y, sag, r = -0.25 + i * 0.12, rng.uniform(0.25, 0.75), rng.uniform(0.010, 0.020)
    p.tube([(x * 2, y + 0.08 * math.sin(x * 4 + i), 2.96 - sag * (1 - x * x)) for x in np.linspace(-1, 1, 15)], r, 'Dark', 6)
for i in range(3):
    x, l = rng.uniform(-1.3, 1.3), rng.uniform(0.5, 1.15)
    p.tube([(x + 0.05 * math.sin(t * 5 + i), 0.1 * math.sin(t * 3 + i), 2.98 - l * t) for t in np.linspace(0, 1, 9)], 0.011, 'Dark', 6)
    p.box((x + 0.05 * math.sin(5 + i), 0.1 * math.sin(3 + i), 2.96 - l), (0.03, 0.03, 0.06), 'Rust', bevel=0)
p.done()

# Rubble, tickets and paper on the floor
p = Prop('Debris')
for i in range(20):
    a, d = rng.uniform(0, 6.28), rng.uniform(0.0, 0.8)
    s = rng.uniform(0.03, 0.14) * (1.1 - d)
    p.box((math.cos(a) * d, math.sin(a) * d * 0.7, s * 0.22), (s * 1.4, s, s * 0.6), 'Paint', tuple(rng.uniform(-25, 25, 2)) + (rng.uniform(0, 180),), 0)
for i in range(11):
    a, d = rng.uniform(0, 6.28), rng.uniform(0.2, 1.1)
    c = Vector((math.cos(a) * d, math.sin(a) * d * 0.8, 0.006 + 0.001 * i))
    t, w = rng.uniform(0, 3.14), rng.uniform(0.05, 0.11)
    u, v = Vector((math.cos(t), math.sin(t), 0)) * w, Vector((-math.sin(t), math.cos(t), 0)) * w * 1.4
    p.sheet([c - u - v, c + u - v, c + u + v + Vector((0, 0, 0.02)), c - u + v], 'Paper')
p.done()

# Shutter over a closed counter
p = Prop('Shutter')
p.box((0, 0.05, 1.32), (1.9, 0.10, 0.08), 'Rust')
p.box((0, 0.05, 2.42), (1.9, 0.14, 0.18), 'Rust')
for i in range(13):
    p.box((0.0, 0.05 + 0.006 * math.sin(i * 2), 2.30 - i * 0.075), (1.72, 0.03, 0.066), 'Paint', (18, 0.5 * math.sin(i), 0), 0)
for s in (-1, 1):
    p.box((s * 0.90, 0.06, 1.85), (0.08, 0.12, 1.12), 'Rust')
p.box((0, 0.12, 1.25), (1.9, 0.26, 0.05), 'Wood')
p.done()

# Stopped clock. The hands show 00:00.
p = Prop('Clock')
p.tube([(0, 0.0, 2.35), (0, 0.10, 2.35)], 0.26, 'Rust', 28)
p.tube([(0, 0.10, 2.35), (0, 0.105, 2.35)], 0.23, 'Paper', 28)
for i in range(12):
    a = i * math.pi / 6
    p.box((math.sin(a) * 0.195, 0.108, 2.35 + math.cos(a) * 0.195), (0.012, 0.006, 0.04), 'Dark', (0, math.degrees(a), 0), 0)
p.box((0, 0.112, 2.42), (0.018, 0.006, 0.15), 'Dark', (0, 1.5, 0), 0)
p.box((0, 0.116, 2.44), (0.010, 0.006, 0.19), 'Dark', (0, -2, 0), 0)
p.done()

# Terminal cabinet. Screen, keys and lamp glow come from the game.
p = Prop('Terminal')
p.box((0, 0, 0.55), (0.90, 0.50, 1.10), 'Paint', bevel=0.02)
p.box((0, 0.255, 0.42), (0.70, 0.02, 0.60), 'Rust', bevel=0.004)
for i in range(6):
    p.box((0, 0.27, 0.22 + i * 0.07), (0.52, 0.012, 0.022), 'Dark', bevel=0)
p.box((0, -0.05, 1.42), (0.82, 0.42, 0.66), 'Paint', (-4, 0, 0), 0.03)
for x, z, w, h in ((0, 1.70, 0.74, 0.06), (0, 1.16, 0.74, 0.06), (-0.35, 1.43, 0.06, 0.56), (0.35, 1.43, 0.06, 0.56)):
    p.box((x, 0.18, z), (w, 0.07, h), 'Dark', bevel=0.006)
p.box((0, 0.27, 1.08), (0.74, 0.30, 0.05), 'Dark', (14, 0, 0))
for r in range(3):
    for c in range(8):
        p.box((-0.27 + c * 0.077, 0.20 + r * 0.068, 1.118 - r * 0.017), (0.055, 0.048, 0.022), 'Paper' if (r + c) % 5 else 'PaintRed', (14, 0, 0), 0)
p.tube([(0.40, -0.10, 1.70), (0.46, -0.16, 1.95), (0.42, -0.10, 2.30), (0.30, -0.20, 2.98)], 0.014, 'Dark', 6)
p.tube([(-0.36, -0.12, 1.70), (-0.38, -0.18, 2.10), (-0.20, -0.20, 2.98)], 0.018, 'Dark', 6)
p.done()

# Locker with an open slatted front: the player looks out between the slats
p = Prop('Locker')
p.box((0, -0.32, 1.05), (0.95, 0.04, 2.1), 'Rust')
p.box((0, 0, 2.10), (0.97, 0.72, 0.05), 'Paint')
p.box((0, 0, 0.05), (0.95, 0.70, 0.10), 'Paint')
for s in (-1, 1):
    p.box((s * 0.46, 0, 1.05), (0.04, 0.70, 2.1), 'Paint')
    p.box((s * 0.43, 0.34, 1.05), (0.07, 0.04, 2.1), 'Rust')
for i in range(17):
    z = 0.20 + i * 0.112
    if 1.45 < z < 1.72:
        continue
    p.box((0, 0.335, z), (0.82, 0.018, 0.085), 'Rust', (28, 0, 0), 0)
p.box((0.36, 0.375, 1.08), (0.04, 0.04, 0.16), 'Rust')
p.box((0, 0.36, 1.86), (0.24, 0.012, 0.10), 'Dark', bevel=0)
p.done()

# Exit door in its frame
p = Prop('Door')
p.box((0, -0.25, 1.15), (1.30, 0.12, 2.26), 'PaintRed')
for s in (-1, 1):
    p.box((s * 0.73, -0.22, 1.18), (0.14, 0.26, 2.36), 'Rust')
    p.box((s * 0.30, -0.18, 1.62), (0.42, 0.03, 0.80), 'Rust')
    p.box((s * 0.30, -0.18, 0.62), (0.42, 0.03, 0.72), 'Rust')
p.box((0, -0.22, 2.36), (1.62, 0.28, 0.14), 'Rust')
p.tube([(-0.50, -0.14, 1.08), (0.50, -0.14, 1.08)], 0.028, 'Paint', 8)
for s in (-1, 1):
    p.box((s * 0.50, -0.17, 1.08), (0.07, 0.10, 0.12), 'Dark')
p.box((0, -0.20, 2.53), (0.98, 0.14, 0.30), 'Dark')
p.done()

# Closed ticket cabin to hide in. The slot at eye height is open.
p = Prop('HideBooth')
p.box((0, -0.40, 1.15), (1.30, 0.05, 2.3), 'Wood')
p.box((0, 0, 2.32), (1.40, 0.95, 0.08), 'PaintRed')
p.box((0, 0, 0.04), (1.34, 0.88, 0.08), 'Rust')
for s in (-1, 1):
    p.box((s * 0.65, 0, 1.15), (0.05, 0.84, 2.3), 'PaintRed')
    p.box((s * 0.60, 0.40, 1.15), (0.12, 0.05, 2.3), 'Rust')
p.box((0, 0.40, 0.70), (1.10, 0.05, 1.32), 'Wood')
for i in range(4):
    p.box((-0.40 + i * 0.267, 0.432, 0.70), (0.22, 0.015, 1.18), 'PaintRed')
for i in range(3):
    p.box((0, 0.40, 1.40 + i * 0.035), (1.10, 0.02, 0.022), 'Rust', (28, 0, 0), 0)
for i in range(6):
    p.box((0, 0.40, 1.76 + i * 0.075), (1.10, 0.02, 0.06), 'Rust', (28, 0, 0), 0)
for x in (-0.28, 0.27):
    p.tube([(x, 0.40, 1.45), (x + 0.01, 0.41, 1.76)], 0.008, 'Rust', 6)
p.box((0, 0.44, 2.27), (0.90, 0.03, 0.14), 'Dark')
p.box((-0.44, 0.46, 1.10), (0.05, 0.05, 0.18), 'Rust')
p.sheet([(0.05, 0.442, 0.80), (0.33, 0.442, 0.83), (0.31, 0.445, 1.20), (0.03, 0.442, 1.17)], 'Paper')
p.done()

# Main electrical panel with three empty fuse holders. The door hangs open.
p = Prop('FuseBox')
p.box((0, 0.10, 1.35), (0.96, 0.20, 1.20), 'Paint', bevel=0.015)
p.box((0, 0.205, 1.35), (0.84, 0.02, 1.08), 'Dark', bevel=0)
p.box((-0.72, 0.33, 1.35), (0.60, 0.025, 1.18), 'PaintRed', (0, 0, 42))
for i in range(3):
    x = -0.24 + i * 0.24
    p.box((x, 0.222, 1.47), (0.15, 0.02, 0.44), 'Rust', bevel=0.004)
    for s in (-1, 1):
        p.box((x, 0.245, 1.47 + s * 0.165), (0.09, 0.05, 0.05), 'Paint', bevel=0.006)
for i in range(6):
    p.box((-0.30 + i * 0.12, 0.225, 1.02), (0.07, 0.035, 0.12), 'Rust', (12 if i % 3 else -14, 0, 0), 0.004)
for x, z in ((-0.30, 1.95), (0.0, 1.95), (0.28, 1.95)):
    p.tube([(x, 0.10, z), (x + 0.03, 0.12, 2.4), (x * 0.6, 0.10, 2.98)], 0.028, 'Dark', 8)
p.tube([(0.20, 0.22, 0.86), (0.26, 0.34, 0.62), (0.16, 0.30, 0.38), (0.30, 0.36, 0.20)], 0.012, 'Dark', 6)
p.tube([(-0.10, 0.22, 0.86), (-0.16, 0.32, 0.58), (-0.05, 0.36, 0.44)], 0.010, 'PaintRed', 6)
p.sheet([(-0.20, 0.219, 1.74), (0.20, 0.219, 1.74), (0.20, 0.219, 1.84), (-0.20, 0.219, 1.84)], 'Paper')
p.done()

# Fuse, lying along x. The glass glows in the game.
p = Prop('Fuse')
for s in (-1, 1):
    p.tube([(s * 0.10, 0, 0), (s * 0.155, 0, 0)], 0.040, 'Rust', 12)
    p.box((s * 0.18, 0, 0), (0.06, 0.012, 0.035), 'Rust', bevel=0)
p.done()

# Desk of the night guard: monitors, papers, a mug and a drawer that hangs out
p = Prop('GuardDesk')
p.box((0, 0.36, 0.75), (1.70, 0.70, 0.05), 'Wood')
for s in (-1, 1):
    p.box((s * 0.66, 0.36, 0.37), (0.34, 0.62, 0.72), 'Paint')
for i in range(3):
    p.box((0.66, 0.68 + (0.13 if i == 1 else 0), 0.16 + i * 0.22), (0.29, 0.03 + (0.26 if i == 1 else 0), 0.19), 'Paint')
for x, turn in ((-0.58, 8), (-0.05, -6)):
    p.box((x, 0.20, 1.00), (0.46, 0.34, 0.40), 'Rust', (0, 0, turn), 0.02)
    p.box((x, 0.385, 1.01), (0.36, 0.02, 0.29), 'Dark', (0, 0, turn), 0)
p.box((-0.32, 0.18, 1.36), (0.44, 0.32, 0.32), 'Paint', (3, 0, -10), 0.02)
p.box((-0.35, 0.345, 1.36), (0.32, 0.02, 0.23), 'Dark', (3, 0, -10), 0)
p.tube([(0.70, 0.20, 0.775), (0.70, 0.20, 0.87)], 0.04, 'PaintRed', 10)
for i in range(6):
    p.box((rng.uniform(-0.6, 0.1), rng.uniform(0.48, 0.66), 0.777 + i * 0.002), (0.21, 0.15, 0.002), 'Paper', (0, 0, rng.uniform(0, 180)), 0)
p.done()

# Dead bumper car with a grin painted on its front, 1.7 m long along x
p = Prop('RideCar')
p.box((0, 0, 0.17), (1.76, 1.10, 0.16), 'Dark', bevel=0.06)
p.box((0.06, 0, 0.36), (1.46, 0.92, 0.26), 'PaintRed', bevel=0.09)
p.box((0.58, 0, 0.54), (0.46, 0.80, 0.18), 'PaintRed', (0, 12, 0), 0.07)
p.box((-0.34, 0, 0.50), (0.44, 0.74, 0.12), 'Dark', bevel=0.04)
p.box((-0.62, 0, 0.72), (0.14, 0.80, 0.50), 'PaintRed', (0, -14, 0), 0.05)
p.tube([(0.36, 0, 0.55), (0.14, 0, 0.78)], 0.018, 'Rust', 6)
p.tube([(0.14 + 0.05 * math.sin(a), 0.15 * math.cos(a), 0.78 + 0.13 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 15)], 0.014, 'Dark', 6)
p.tube([(-0.72, 0.18, 0.40), (-0.76, 0.18, 1.5), (-0.62, 0.16, 2.35)], 0.018, 'Rust', 6)
for s in (-1, 1):
    p.tube([(0.79, s * 0.24, 0.50), (0.84, s * 0.24, 0.50)], 0.09, 'Paper', 14)
    p.tube([(0.835, s * 0.22, 0.49), (0.85, s * 0.22, 0.49)], 0.035, 'Dark', 10)
for i in range(9):
    y = -0.32 + i * 0.08
    p.box((0.80, y, 0.31 + 0.9 * y * y), (0.03, 0.05, 0.10), 'Paper', (rng.uniform(-14, 14), 0, 0), 0)
p.done()

# Carousel horse on its pole. The head is broken back and the mouth is torn open.
p = Prop('RideHorse')
p.tube([(0, 0, 0), (0, 0, 2.98)], 0.030, 'Rust', 10)
p.tube([(0, 0, 0), (0, 0, 0.05)], 0.34, 'Rust', 18)
for x, r0, r1 in ((-0.42, 0.17, 0.22), (-0.22, 0.22, 0.20), (0.0, 0.20, 0.21), (0.20, 0.21, 0.19)):
    p.tube([(x, 0, 1.02), (x + 0.23, 0, 1.03)], (r0 + r1) / 2, 'Paper', 14)
p.tube([(0.36, 0, 1.08), (0.52, 0, 1.30), (0.58, 0, 1.54)], 0.115, 'Paper', 12)
p.box((0.72, 0, 1.64), (0.42, 0.17, 0.15), 'Paper', (0, -16, 0), 0.05)
p.box((0.70, 0, 1.47), (0.34, 0.13, 0.07), 'Paper', (0, 22, 0), 0.02)
for i in range(6):
    for s in (-1, 1):
        p.box((0.66 + i * 0.045, s * 0.06, 1.565 + i * 0.010), (0.022, 0.02, 0.055), 'Wood', bevel=0)
for s in (-1, 1):
    p.tube([(0.64, s * 0.080, 1.70), (0.64, s * 0.095, 1.70)], 0.034, 'Dark', 10)
    p.box((0.53, s * 0.06, 1.77), (0.05, 0.04, 0.13), 'Paper', (s * 12, -10, 0), 0.01)
    p.tube([(0.30, s * 0.12, 0.92), (0.52, s * 0.14, 0.72), (0.44, s * 0.14, 0.42)], 0.045, 'Paper', 8)
    p.tube([(-0.36, s * 0.12, 0.92), (-0.50, s * 0.14, 0.66), (-0.66, s * 0.14, 0.38)], 0.050, 'Paper', 8)
p.box((-0.04, 0, 1.235), (0.40, 0.36, 0.05), 'PaintRed', bevel=0.02)
for s in (-1, 1):
    p.box((-0.04, s * 0.205, 1.08), (0.30, 0.02, 0.28), 'PaintRed', bevel=0.006)
for i in range(7):
    p.tube([(0.46 - i * 0.02, 0.03 * (i % 3 - 1), 1.68 - i * 0.07), (0.34 - i * 0.02, 0.06 * (i % 3 - 1), 1.56 - i * 0.075)], 0.020, 'Dark', 5)
p.tube([(-0.44, 0, 1.08), (-0.62, 0.03, 0.96), (-0.66, 0.05, 0.62)], 0.035, 'Dark', 6)
p.done()

if len(args) > 1:
    # Lay everything out in a row for one look
    from sculpt_kit import preview
    bpy.context.scene.render.engine = 'CYCLES'
    for i, o in enumerate(objects):
        o.location = ((i % 6 - 2.5) * 2.6, -(i // 6) * 0.1, -(i // 6) * 3.3)
    preview(args[1], (0, 0, 0), 17, 0, 1100, 0.05, 54, 20)
    for o in objects:
        o.location = (0, 0, 0)
bpy.ops.object.select_all(action='SELECT')
os.makedirs(os.path.dirname(args[0]), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=args[0], use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', bake_anim=False, mesh_smooth_type='FACE')
print('PROPS DONE')
