"""Sculpting helpers for headless Blender: distance fields, meshes, materials, baking, rig and export.

Coordinates in the scripts are (x, front, up) in metres. Blender uses (x, -front, up).
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

try:
    import openvdb
except ImportError:
    import pyopenvdb as openvdb

F = np.float32


# ------------------------------------------------------------ distance fields
def vec(*v):
    return np.array(v, F)


def length(p):
    return np.sqrt(np.sum(p * p, axis=-1))


def turn(p, center, x=0, y=0, z=0):
    """Moves points into the local frame of a shape rotated by degrees around center."""
    from mathutils import Euler
    m = np.array(Euler([math.radians(a) for a in (x, y, z)]).to_matrix(), F)
    return (p - vec(*center)) @ m


def ellipsoid(p, c, r):
    q = p - vec(*c)
    r = vec(*r)
    k0 = length(q / r)
    k1 = length(q / (r * r))
    return k0 * (k0 - 1) / np.maximum(k1, 1e-6)


def capsule(p, a, b, ra, rb=None):
    rb = ra if rb is None else rb
    a, b = vec(*a), vec(*b)
    ab = b - a
    t = np.clip(((p - a) @ ab) / max(float(ab @ ab), 1e-9), 0, 1)
    return length(p - a - t[..., None] * ab) - (ra + (rb - ra) * t)


def box(p, c, half, bevel=0.02):
    q = np.abs(p - vec(*c)) - vec(*half) + bevel
    return length(np.maximum(q, 0)) + np.minimum(np.max(q, axis=-1), 0) - bevel


def union(a, b, k=0.0):
    if k <= 0:
        return np.minimum(a, b)
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def cut(a, b, k=0.0):
    return -union(-a, b, k)


def both(a, b, k=0.0):
    return -union(-a, -b, k)


def noise(p, freq, seed=0):
    """Smooth value noise in -1..1."""
    grid = np.random.default_rng(seed).uniform(-1, 1, (32, 32, 32)).astype(F)
    q = p * freq + 100.0
    i = np.floor(q).astype(np.int32)
    f = (q - i).astype(F)
    f = f * f * (3 - 2 * f)
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                out = out + w * grid[(i[..., 0] + dx) % 32, (i[..., 1] + dy) % 32, (i[..., 2] + dz) % 32]
    return out


def cracks(p, freq, depth, seed=0, width=0.035, amount=0.0):
    """Thin winding grooves where the noise crosses zero, only in some areas."""
    line = np.exp(-(noise(p, freq, seed) / width) ** 2)
    area = np.clip(noise(p, freq * 0.5, seed + 9) * 3 + amount, 0, 1)
    return line * area * depth


# --------------------------------------------------------------------- parts
parts = []
moves = []  # (first part, last part, matrix in script axes), applied after the materials are chosen


def add_mesh(name, verts, faces, mats, face_mat=None, weights=None, smooth=True):
    """weights: a bone name, or a function of the points that returns {bone: values}."""
    verts = np.asarray(verts, F)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(float(v[0]), float(-v[1]), float(v[2])) for v in verts], [], [tuple(int(i) for i in f) for f in faces])
    mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for m in mats:
        mesh.materials.append(m)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj['weights'] = len(parts)
    parts.append((obj, weights, face_mat, smooth))
    return obj


def finish_part(obj, weights, face_mat, smooth):
    mesh = obj.data
    if face_mat is not None:
        c = np.array([p.center for p in mesh.polygons], F)
        c[:, 1] *= -1
        ids = np.asarray(face_mat(c), int)
        mesh.polygons.foreach_set('material_index', ids)
    mesh.polygons.foreach_set('use_smooth', [smooth] * len(mesh.polygons))
    v = np.array([p.co for p in mesh.vertices], F)
    v[:, 1] *= -1
    table = {weights: np.ones(len(v))} if isinstance(weights, str) else weights(v)
    total = np.maximum(sum(np.asarray(w) for w in table.values()), 1e-6)
    for bone, w in table.items():
        group = obj.vertex_groups.new(name=bone)
        w = np.asarray(w) / total
        for i in np.nonzero(w > 0.004)[0]:
            group.add([int(i)], float(w[i]), 'REPLACE')


def sculpt(name, field, lo, hi, voxel, tris, mats, face_mat=None, weights='Spine'):
    """Turns a distance function into a mesh with about the given number of triangles."""
    axes = [np.arange(l, h + voxel, voxel, dtype=F) for l, h in zip(lo, hi)]
    grid_shape = tuple(len(a) for a in axes)
    p = np.stack(np.meshgrid(*axes, indexing='ij'), -1).reshape(-1, 3)
    d = np.concatenate([field(c) for c in np.array_split(p, max(1, len(p) // 400000))]).reshape(grid_shape)
    d = np.clip(d, -4 * voxel, 4 * voxel).astype(F)
    for ax in range(3):
        edge = [slice(None)] * 3
        for side in (0, -1):
            edge[ax] = side
            d[tuple(edge)] = np.maximum(d[tuple(edge)], voxel)
    vdb = openvdb.FloatGrid(float(4 * voxel))
    vdb.copyFromArray(d)
    points, quads = vdb.convertToQuads(0.0)
    points = np.asarray(points) * voxel + np.array(lo)
    obj = add_mesh(name, points, quads, mats, face_mat, weights)
    count = len(quads) * 2
    if count > tris:
        mod = obj.modifiers.new('d', 'DECIMATE')
        mod.ratio = tris / count
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier='d')
    return obj


def tube(name, path, radius, mats, weights, sides=8, caps=True):
    """A round tube along points. radius is a number or one value per point."""
    path = np.asarray(path, float)
    n = len(path)
    radius = np.broadcast_to(radius, n)
    verts, faces = [], []
    up = np.array([0.0, 0.0, 1.0])
    side = None
    for i in range(n):
        t = path[min(i + 1, n - 1)] - path[max(i - 1, 0)]
        t = t / max(np.linalg.norm(t), 1e-9)
        if side is None:
            ref = up if abs(t @ up) < 0.9 else np.array([1.0, 0, 0])
            side = np.cross(t, ref)
        side = side - t * (side @ t)
        side /= max(np.linalg.norm(side), 1e-9)
        other = np.cross(t, side)
        for s in range(sides):
            a = s * 2 * math.pi / sides
            verts.append(path[i] + radius[i] * (math.cos(a) * side + math.sin(a) * other))
    for i in range(n - 1):
        for s in range(sides):
            a, b = i * sides + s, i * sides + (s + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    if caps:
        faces.append(tuple(range(sides))[::-1])
        faces.append(tuple(range((n - 1) * sides, n * sides)))
    return add_mesh(name, verts, faces, mats, None, weights)


def lathe(name, profile, mats, weights, place=None, sides=40, shape=None, face_mat=None):
    """Spins (radius, up) points. shape(verts) can bend it, place is a 4x4 matrix in script axes."""
    verts, faces = [], []
    for r, z in profile:
        for s in range(sides):
            a = s * 2 * math.pi / sides
            verts.append((math.cos(a) * r, math.sin(a) * r, z))
    for i in range(len(profile) - 1):
        for s in range(sides):
            a, b = i * sides + s, i * sides + (s + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    verts = np.array(verts, float)
    if shape:
        verts = shape(verts)
    if place is not None:
        verts = np.array([place @ Vector(v) for v in verts])
    return add_mesh(name, verts, faces, mats, face_mat, weights)


def place(position, x=0, y=0, z=0, scale=1.0):
    from mathutils import Euler
    s = Matrix.Diagonal((*((scale,) * 3 if np.isscalar(scale) else scale), 1))
    return Matrix.Translation(position) @ Euler([math.radians(a) for a in (x, y, z)]).to_matrix().to_4x4() @ s


def tooth(root, tip, width, mats, weights, bend=0.0):
    """One curved tooth, slightly flattened."""
    root, tip = np.array(root, float), np.array(tip, float)
    t = np.linspace(0, 1, 6)[:, None]
    path = root + (tip - root) * t
    path[:, 1] += np.sin(t[:, 0] * math.pi) * bend
    return tube('Tooth', path, width * np.array([0.85, 1.0, 0.92, 0.7, 0.42, 0.06]), mats, weights, 7)


def ball(name, center, r, mats, weights, face_mat=None, segments=24):
    prof = [(max(math.sin(a), 0.001) * r, -math.cos(a) * r) for a in np.linspace(0, math.pi, segments // 2 + 1)]
    return lathe(name, prof, mats, weights, place(center, x=-90), segments, None, face_mat)


# ----------------------------------------------------------------- materials
class Skin:
    """A procedural material with separate outputs, so that each one can be baked."""

    def __init__(self, name, color, dark=None, rough=0.85, metal=0.0, grime=0.6, stain=None, stains=0.0, weave=0.0, bump=0.35, glow=None, scale=1.0, rust=0.0):
        self.mat = bpy.data.materials.new(name)
        self.mat.use_nodes = True
        t = self.tree = self.mat.node_tree
        t.nodes.clear()
        n, link = t.nodes, t.links

        def node(kind, **kw):
            x = n.new('ShaderNode' + kind)
            for k, v in kw.items():
                setattr(x, k, v)
            return x

        def rgb(c):
            return (*[((v + 0.055) / 1.055) ** 2.4 if v > 0.04 else v / 12.92 for v in c], 1)

        def tex(s, detail=8, roughness=0.6, distortion=0.0, offset=0):
            m = node('Mapping')
            m.inputs['Location'].default_value = (offset, offset * 2, offset)
            link.new(coord.outputs['Object'], m.inputs['Vector'])
            x = node('TexNoise')
            x.inputs['Scale'].default_value = s * scale
            x.inputs['Detail'].default_value = detail
            x.inputs['Roughness'].default_value = roughness
            x.inputs['Distortion'].default_value = distortion
            link.new(m.outputs[0], x.inputs['Vector'])
            return x.outputs[0]

        def ramp(value, a, b, invert=False):
            x = node('MapRange', clamp=True, interpolation_type='SMOOTHSTEP')
            link.new(value, x.inputs[0])
            x.inputs[1].default_value, x.inputs[2].default_value = a, b
            x.inputs[3].default_value, x.inputs[4].default_value = (1, 0) if invert else (0, 1)
            return x.outputs[0]

        def math_(op, a, b):
            x = node('Math', operation=op)
            for i, v in enumerate((a, b)):
                if isinstance(v, (int, float)):
                    x.inputs[i].default_value = v
                else:
                    link.new(v, x.inputs[i])
            return x.outputs[0]

        def mix(fac, a, b, blend='MIX'):
            x = node('Mix', data_type='RGBA', blend_type=blend)
            for sock, v in ((x.inputs[0], fac), (x.inputs[6], a), (x.inputs[7], b)):
                if isinstance(v, tuple) or isinstance(v, (int, float)):
                    sock.default_value = v
                else:
                    link.new(v, sock)
            return x.outputs[2]

        coord = node('TexCoord')
        dark = dark or tuple(c * 0.35 for c in color)
        patches = ramp(tex(3.2, 6, 0.65, 0.6), 0.35, 0.68)
        fine = tex(38, 4, 0.7)
        base = mix(patches, rgb(color), rgb(tuple(c * 0.72 for c in color)))
        base = mix(math_('MULTIPLY', ramp(fine, 0.4, 0.7), 0.35), base, rgb(tuple(min(c * 1.18, 1) for c in color)))
        # Dirt collects in the creases and drips downwards.
        ao = node('AmbientOcclusion', samples=8)
        ao.inputs['Distance'].default_value = 0.14
        crease = ramp(ao.outputs['AO'], 0.35, 0.95, True)
        dirt = math_('MULTIPLY', math_('MAXIMUM', crease, ramp(tex(5.5, 9, 0.72, 1.2, 4), 0.5, 0.72)), grime)
        base = mix(dirt, base, rgb(dark))
        rough_out, metal_out = rough, metal
        if rust > 0:
            r = math_('MULTIPLY', ramp(tex(7, 10, 0.75, 0.4, 11), 0.62 - rust * 0.3, 0.70 - rust * 0.2), 1.0)
            base = mix(r, base, mix(ramp(tex(24, 6, 0.7), 0.35, 0.65), rgb((0.36, 0.15, 0.06)), rgb((0.17, 0.08, 0.05))))
            rough_out = math_('ADD', math_('MULTIPLY', r, 0.9 - rough), rough)
            metal_out = math_('MULTIPLY', math_('SUBTRACT', 1.0, r), metal)
        if stains > 0:
            s = ramp(tex(4.2, 7, 0.6, 2.2, 23), 0.66 - stains * 0.2, 0.70 - stains * 0.18)
            base = mix(math_('MULTIPLY', s, 0.92), base, rgb(stain or (0.13, 0.02, 0.015)))
            rough_out = math_('SUBTRACT', rough_out, math_('MULTIPLY', s, 0.35))
        shade = node('MapRange', clamp=True)
        link.new(ao.outputs['AO'], shade.inputs[0])
        shade.inputs[3].default_value = 0.30
        gray = node('CombineColor')
        for i in range(3):
            link.new(shade.outputs[0], gray.inputs[i])
        base = mix(1.0, base, gray.outputs[0], 'MULTIPLY')

        height = math_('ADD', math_('MULTIPLY', tex(16, 8, 0.7), 0.8), math_('MULTIPLY', fine, 0.35))
        if weave > 0:
            w = node('TexVoronoi')
            w.inputs['Scale'].default_value = 130 * scale
            link.new(coord.outputs['Object'], w.inputs['Vector'])
            height = math_('ADD', height, math_('MULTIPLY', w.outputs['Distance'], weave))
        b = node('Bump')
        b.inputs['Strength'].default_value = bump
        b.inputs['Distance'].default_value = 0.012
        link.new(height, b.inputs['Height'])

        def value(v):
            if not isinstance(v, (int, float)):
                return v
            x = node('Value')
            x.outputs[0].default_value = v
            return x.outputs[0]

        g = node('RGB')
        g.outputs[0].default_value = rgb(glow) if glow else (0, 0, 0, 1)
        self.maps = {'albedo': base, 'rough': value(rough_out), 'metal': value(metal_out), 'glow': g.outputs[0]}
        self.shader = node('BsdfPrincipled')
        link.new(base, self.shader.inputs['Base Color'])
        link.new(self.maps['rough'], self.shader.inputs['Roughness'])
        link.new(self.maps['metal'], self.shader.inputs['Metallic'])
        link.new(b.outputs[0], self.shader.inputs['Normal'])
        if glow:
            link.new(g.outputs[0], self.shader.inputs['Emission Color'])
            self.shader.inputs['Emission Strength'].default_value = 5
        self.emit = node('Emission')
        self.out = node('OutputMaterial')
        self.image = node('TexImage')
        self.use('surface')

    def use(self, channel):
        links = self.tree.links
        if channel == 'surface':
            links.new(self.shader.outputs[0], self.out.inputs[0])
        else:
            links.new(self.maps[channel], self.emit.inputs[0])
            links.new(self.emit.outputs[0], self.out.inputs[0])


# ----------------------------------------------------- bake, rig and export
def start():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts.clear()
    moves.clear()
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.use_denoising = False


def join(name):
    for part in parts:
        finish_part(*part)
    flip = Matrix.Diagonal((1, -1, 1, 1))
    for objects, matrix in moves:
        for o in objects:
            o.data.transform(flip @ matrix @ flip)
    bpy.ops.object.select_all(action='DESELECT')
    for part in parts:
        part[0].select_set(True)
    body = parts[0][0]
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    body.name = body.data.name = name
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.002, area_weight=0.2)
    bpy.ops.object.mode_set(mode='OBJECT')
    return body


def pixels(image):
    a = np.empty(len(image.pixels), F)
    image.pixels.foreach_get(a)
    return a.reshape(-1, 4)


def bake(body, skins, folder, name, size=1024):
    scene = bpy.context.scene
    scene.render.bake.margin = 6
    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    os.makedirs(folder, exist_ok=True)
    result = {}
    for channel in ('albedo', 'rough', 'metal', 'glow', 'normal'):
        image = bpy.data.images.new(name + '_' + channel, size, size, alpha=False)
        if channel not in ('albedo', 'glow'):
            image.colorspace_settings.name = 'Non-Color'
        for s in skins:
            s.use('surface' if channel == 'normal' else channel)
            s.image.image = image
            s.tree.nodes.active = s.image
        scene.cycles.samples = 6 if channel in ('albedo', 'normal') else 1
        bpy.ops.object.bake(type='NORMAL' if channel == 'normal' else 'EMIT')
        result[channel] = image
    for s in skins:
        s.use('surface')
    # URP Lit reads metallic from red and smoothness from alpha.
    mask = bpy.data.images.new(name + '_mask', size, size, alpha=True)
    mask.colorspace_settings.name = 'Non-Color'
    mask.alpha_mode = 'CHANNEL_PACKED'
    data = pixels(result['metal']).copy()
    data[:, 3] = 1 - pixels(result['rough'])[:, 0]
    mask.pixels.foreach_set(data.ravel())
    result['mask'] = mask
    for channel in ('albedo', 'normal', 'mask', 'glow'):
        image = result[channel]
        image.filepath_raw = os.path.join(folder, name + '_' + channel + '.png')
        image.file_format = 'PNG'
        image.save()


def rig(body, bones):
    """bones: {name: (head, tail, parent)}"""
    arm = bpy.data.objects.new('Rig', bpy.data.armatures.new('Rig'))
    bpy.context.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for name, (head, tail, parent) in bones.items():
        b = arm.data.edit_bones.new(name)
        b.head = (head[0], -head[1], head[2])
        b.tail = (tail[0], -tail[1], tail[2])
        if parent:
            b.parent = arm.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    body.parent = arm
    body.modifiers.new('Rig', 'ARMATURE').object = arm
    missing = [g.name for g in body.vertex_groups if g.name not in bones]
    if missing:
        raise RuntimeError('weights without a bone: ' + ', '.join(missing))
    return arm


def export(path, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, mesh_smooth_type='FACE', use_tspace=False)


def preview(path, target, distance, yaw=20, size=640, height=0.1, fov=32, samples=24):
    """A quick look with a warm key light, a red rim and a cold fill."""
    scene = bpy.context.scene
    target = Vector((target[0], -target[1], target[2]))
    world = scene.world or bpy.data.worlds.new('W')
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (0.012, 0.014, 0.018, 1)
    made = []

    def lamp(pos, color, power, radius=0.4):
        data = bpy.data.lights.new('L', 'AREA')
        data.color, data.energy, data.size = color, power, radius
        o = bpy.data.objects.new('L', data)
        o.location = target + Vector(pos) * distance / 3
        o.rotation_euler = (target - o.location).to_track_quat('-Z', 'Y').to_euler()
        bpy.context.collection.objects.link(o)
        made.append(o)

    s = (distance / 3) ** 2
    lamp((-1.2, -2.4, 0.9), (1, 0.86, 0.68), 60 * s)
    lamp((1.9, 1.4, 1.2), (1, 0.12, 0.06), 90 * s)
    lamp((-2.0, 1.2, 1.0), (0.3, 0.5, 1), 45 * s)
    cam = bpy.data.objects.new('C', bpy.data.cameras.new('C'))
    bpy.context.collection.objects.link(cam)
    made.append(cam)
    a = math.radians(yaw)
    cam.location = target + Vector((math.sin(a) * distance, -math.cos(a) * distance, height * distance))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.angle = math.radians(fov)
    scene.camera = cam
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    scene.cycles.use_denoising = False
    for o in made:
        bpy.data.objects.remove(o)
