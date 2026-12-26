"""Keyframes the actions of Bubu (MascotEnemy) and of the Mimic, and puts them on NLA tracks for the FBX export.

A pose is {bone: (nod, roll, yaw, (x, front, up))} in degrees and metres, in armature axes.
Nod > 0 leans forward, bends a knee or opens the jaw. Nod < 0 raises an arm or bends an elbow.
"""
import math

import bpy
from mathutils import Euler, Matrix, Vector

FPS = 30
NECK = 7


def s(turns):
    return math.sin(2 * math.pi * turns)


def ease(t, a, b):
    t = min(max((t - a) / (b - a), 0), 1)
    return t * t * (3 - 2 * t)


def snap(t, start, hold):
    """A jerk: there in one frame, held, then released quickly."""
    return ease(t, start, start + 0.034) * (1 - ease(t, start + hold, start + hold + 0.07))


def legs(right, left):
    """(hip, knee) for both legs, and how far the hips must sink to keep a foot on the floor."""
    def reach(hip, knee):
        return 0.32 * math.cos(math.radians(hip)) + 0.38 * math.cos(math.radians(hip + knee))
    sink = max(reach(*right), reach(*left)) - 0.70
    return {'LegR': (right[0],), 'ShinR': (right[1],), 'LegL': (left[0],), 'ShinL': (left[1],)}, sink


def idle_twitch(t):
    """4 s. Hunched, with a broken neck that jerks at uneven moments."""
    j = [snap(t, a, h) for a, h in ((0.50, 0.10), (0.70, 0.35), (1.55, 0.06), (1.68, 0.06), (1.81, 0.55), (2.95, 0.12), (3.20, 0.30))]
    breath = s(t / 2)
    pose, sink = legs((-15, 27), (-9, 19))
    pose.update({
        'Root': (0, 0, 0, (0.02 * s(t / 4), 0, sink)),
        'Spine': (24 + 2.5 * breath + 4 * j[4], 5 + 2 * s(t / 4), 3 * j[1] - 5 * j[4]),
        'Head': (-17 - 2 * breath + 14 * j[2] + 12 * j[3] - 9 * j[1], 15 + 27 * j[0] - 46 * j[1] + 32 * j[4] - 38 * j[5] + 24 * j[6], -16 * j[1] + 24 * j[4] - 12 * j[6], (0, 0.05, 0.05 + 0.03 * breath + 0.06 * j[4])),
        'Jaw': (-7 + 3 * s(t * 11) + 2 * s(t * 7) + 15 * j[1] + 19 * j[4],),
        'ArmR': (-14 - 3 * breath - 9 * j[1], -5, 0), 'ForeR': (-20 - 15 * j[4], 0, 0),
        'ArmL': (-11 - 2 * breath, 7, 0), 'ForeL': (-30 - 18 * j[0] - 9 * j[5], 0, 0)})
    return pose


def walk_limp(t):
    """1.2 s. The left leg is dragged behind, so the body drops at every step."""
    p = t / 1.2
    pose, sink = legs((-6 - 27 * math.cos(2 * math.pi * p), 10 + 34 * max(0, -s(p))), (11 + 14 * math.cos(2 * math.pi * p), 7 + 5 * max(0, s(p))))
    pose.update({
        'Root': (0, 3 * s(p), 6 * s(p + 0.1), (0.035 * s(p), 0, sink)),
        'Spine': (22 + 5 * s(p + 0.15), 11 + 7 * s(p + 0.05), -7 * s(p)),
        'Head': (-9 + 7 * s(p + 0.35), 24 + 8 * s(p + 0.3), 7 * s(p + 0.25), (0, 0.03, 0.03 + 0.03 * s(p + 0.3))),
        'Jaw': (-2 + 7 * s(p + 0.45) + 1.5 * s(p * 9),),
        'ArmR': (-12 + 15 * s(p + 0.3), -7, 0), 'ForeR': (-14 + 9 * s(p + 0.42), 0, 0),
        'ArmL': (-14 + 6 * s(p + 0.55), 11, 0), 'ForeL': (-7 + 6 * s(p + 0.7), 0, 0)})
    return pose


def run_chase(t):
    """0.6 s. A staggering sprint with the arms out and the mouth wide open."""
    p = t / 0.6
    c = math.cos(2 * math.pi * p)
    pose, sink = legs((-14 - 44 * c, 14 + 66 * max(0, -s(p + 0.04))), (-14 + 44 * c, 14 + 58 * max(0, s(p + 0.04))))
    pose.update({
        'Root': (0, 4 * s(p), 9 * s(p + 0.1), (0.05 * s(p), 0, sink + 0.05 * abs(s(p + 0.12)))),
        'Spine': (39 + 5 * s(2 * p), 9 * s(p + 0.08) + 3, -11 * s(p)),
        'Head': (-25 + 5 * s(2 * p + 0.3), 13 * s(p + 0.3) + 7, 8 * s(p + 0.2), (0, 0.07, 0.06 + 0.02 * s(2 * p))),
        'Jaw': (23 + 5 * s(p * 7),),
        'ArmR': (-95 + 17 * s(p), -5, -7), 'ForeR': (-29 + 12 * s(p + 0.2), 0, 0),
        'ArmL': (-87 - 19 * s(p), 7, 9), 'ForeL': (-37 - 12 * s(p + 0.2), 0, 0)})
    return pose


def jumpscare_attack(t):
    """1.2 s. A short crouch, then both hands and the open mouth go for the camera."""
    dip = ease(t, 0, 0.05) * (1 - ease(t, 0.05, 0.13))
    k = ease(t, 0.05, 0.20)
    crush = ease(t, 0.45, 1.1)
    shake = k * (1 - 0.35 * crush)
    pose, sink = legs((-15 - 38 * k - 20 * dip, 27 + 22 * k + 40 * dip), (-9 + 27 * k - 20 * dip, 19 + 13 * k + 40 * dip))
    pose.update({
        'Root': (0, 0, 0, (0, 0.30 * k, sink + 0.16 * math.sin(math.pi * ease(t, 0.05, 0.36)))),
        'Spine': (24 + 9 * k + 10 * dip + 3 * shake * s(t * 9), 4 * shake * s(t * 7 + 0.2), 5 * shake * s(t * 6)),
        'Head': (-17 - 14 * k + 4 * shake * s(t * 13), 15 + 33 * k + 9 * crush + 7 * shake * s(t * 11), 6 * shake * s(t * 15), (0, 0.05 + 0.10 * k + 0.05 * crush, 0.05 + 0.07 * k)),
        'Jaw': (-7 + 37 * k + 6 * crush + 7 * shake * s(t * 14),),
        'ArmR': (-14 - 97 * k + 4 * shake * s(t * 8), -5 - 3 * k, 3 * k + 9 * crush), 'ForeR': (-20 - 4 * k - 16 * crush + 5 * shake * s(t * 12), 0, 9 * k + 10 * crush),
        'ArmL': (-11 - 90 * k + 4 * shake * s(t * 8 + 0.4), 7, -3 * k - 9 * crush), 'ForeL': (-30 + 2 * k - 18 * crush + 5 * shake * s(t * 12 + 0.3), 0, -9 * k - 10 * crush)})
    return pose


ACTIONS = (('Idle_Twitch', 4.0, idle_twitch), ('Walk_Limp', 1.2, walk_limp), ('Run_Chase', 0.6, run_chase), ('Jumpscare_Attack', 1.2, jumpscare_attack))



# ---------------------------------------------------------------- the Mimic
def stretch(k, neck=None):
    """Slides the hidden bones out of the uniform. k: 0 is the disguise, 1 is the full length."""
    n = k if neck is None else neck
    return {'HandR': (0, 0, 0, (0.013 * k, 0.07 * k, -0.25 * k)), 'HandL': (0, 0, 0, (-0.005 * k, 0.08 * k, -0.25 * k)),
            'FootR': (0, 0, 0, (0, -0.02 * k, -0.28 * k)), 'FootL': (0, 0, 0, (-0.006 * k, -0.03 * k, -0.28 * k)), 'Neck': (0, 0, 0, (0, 0.09 * n, 0.27 * n))}


def long_legs(right, left, k):
    """(hip, knee) for both legs. The soles stay level and one foot stays on the floor."""
    def reach(hip, knee):
        return 0.44 * math.cos(math.radians(hip)) + (0.42 + 0.28 * k) * math.cos(math.radians(hip + knee))
    pose = stretch(k)
    for side, (hip, knee) in (('R', right), ('L', left)):
        pose['Leg' + side], pose['Shin' + side] = (hip,), (knee,)
        pose['Foot' + side] = (-(hip + knee) * 0.8, 0, 0, pose['Foot' + side][3])
    return pose, max(reach(*right), reach(*left)) - 0.86


def disguise_idle(t):
    """4 s. As stiff as a shop dummy. Once, the head turns a little too far."""
    j = snap(t, 2.4, 0.5)
    pose, sink = long_legs((-2, 4), (-1, 3), 0)
    pose.update({'Root': (0, 0, 0, (0, 0, sink)), 'Spine': (9 + 0.4 * s(t / 4), 2, 0), 'Neck': (4, 0, 0), 'Head': (3, 9 + 7 * j, 11 * j),
                 'ArmR': (3, -2, 0), 'ForeR': (-12, 0, 0), 'ArmL': (-7, 2, 0), 'ForeL': (-24, 0, 0)})
    return pose


def disguise_walk(t):
    """1.2 s. Straight knees, still arms, small steps: a doll that is being pushed."""
    p = t / 1.2
    c = math.cos(2 * math.pi * p)
    pose, sink = long_legs((-13 * c, 3 + 12 * max(0, -s(p))), (13 * c, 3 + 12 * max(0, s(p))), 0)
    pose.update({'Root': (0, 3 * s(p), 4 * s(p + 0.1), (0.02 * s(p), 0, sink)), 'Spine': (11, 3 - 3 * s(p), 0), 'Neck': (4, 0, 0), 'Head': (2, 11 + 2 * s(p + 0.2), 0),
                 'ArmR': (2 + 2 * c, -2, 0), 'ForeR': (-12, 0, 0), 'ArmL': (-7 - 2 * c, 2, 0), 'ForeL': (-24, 0, 0)})
    return pose


def terror(p, power=1.0):
    """One moment of the chase. p: 0..1 through the step."""
    c = math.cos(2 * math.pi * p)
    pose, sink = long_legs((-16 - 40 * c, 16 + 62 * max(0, -s(p + 0.04))), (-16 + 40 * c, 16 + 62 * max(0, s(p + 0.04))), 1)
    pose.update({'Root': (0, 5 * s(p), 9 * s(p + 0.1), (0.05 * s(p), 0, sink + 0.05 * abs(s(p + 0.12)))),
                 'Spine': (44 + 5 * s(2 * p), 9 * s(p + 0.08), -12 * s(p)), 'Head': (-46 + 5 * s(2 * p + 0.3), 14 * s(p + 0.3), 9 * s(p + 0.2)),
                 'Jaw': (34 + 7 * s(p * 5),), 'MaskR': (0, 0, 118 + 6 * s(3 * p)), 'MaskL': (0, 0, -118 + 6 * s(3 * p + 0.3)),
                 'ArmR': (-104 + 20 * s(p), -10, -6), 'ForeR': (-18 + 14 * s(p + 0.2), 0, 0), 'ArmL': (-96 - 22 * s(p), 12, 8), 'ForeL': (-26 - 14 * s(p + 0.2), 0, 0)})
    pose['Neck'] = (-14 + 4 * s(p), 6 * s(p + 0.2), 0, pose['Neck'][3])
    return pose


def terror_chase(t):
    return terror(t / 0.64)


def full(value):
    value = tuple(value)
    return value + (0, 0, 0, (0, 0, 0))[len(value):]


def blend(a, b, k):
    out = {}
    for bone in set(a) | set(b):
        x, y = full(a.get(bone, ())), full(b.get(bone, ()))
        out[bone] = tuple(x[i] + (y[i] - x[i]) * k for i in range(3)) + (tuple(u + (v - u) * k for u, v in zip(x[3], y[3])),)
    return out


def transform_reveal(t):
    """2.4 s. It shivers, the limbs grow, the mask cracks and swings open, then it leans into the chase."""
    shiver = ease(t, 0.05, 0.4) * (1 - ease(t, 1.9, 2.3))
    k, crack, wide = ease(t, 0.45, 1.35), ease(t, 0.95, 1.05), ease(t, 1.25, 1.6)
    pose, sink = long_legs((-4 - 10 * k, 6 + 18 * k), (8 * k, 5 + 10 * k), k)
    pose = {b: full(v) for b, v in pose.items()}
    pose.update({'Root': (0, 0, 0, (0, 0, sink)), 'Spine': (9 - 27 * k + 3 * shiver * s(t * 9), 2 + 5 * shiver * s(t * 6), 6 * shiver * s(t * 5)),
                 'Head': (3 - 8 * k + 5 * shiver * s(t * 12), 9 + 26 * ease(t, 0.3, 0.6) - 30 * ease(t, 1.0, 1.3) + 5 * shiver * s(t * 13), 7 * shiver * s(t * 15)),
                 'Jaw': (40 * wide,), 'MaskR': (0, 0, 12 * crack + 106 * wide), 'MaskL': (0, 0, -12 * crack - 106 * wide),
                 'ArmR': (3 - 20 * k, -2 - 38 * k, 0), 'ForeR': (-12 - 20 * k + 6 * shiver * s(t * 10), 0, 0), 'ArmL': (-7 - 16 * k, 2 + 42 * k, 0), 'ForeL': (-24 - 12 * k + 6 * shiver * s(t * 11), 0, 0)})
    pose['Neck'] = (4 - 14 * k, 0, 0, pose['Neck'][3])
    return blend(pose, terror(0.0), ease(t, 1.85, 2.4))


def mimic_attack(t):
    """1.2 s. The hands close around the face of the player and the jaw drops."""
    k, crush = ease(t, 0.02, 0.18), ease(t, 0.45, 1.1)
    shake = k * (1 - 0.35 * crush)
    pose, sink = long_legs((-20, 34), (10, 22), 1)
    pose = {b: full(v) for b, v in pose.items()}
    pose.update({'Root': (0, 0, 0, (0, 0.2 * k, sink)), 'Spine': (30 + 4 * shake * s(t * 9), 4 * shake * s(t * 7), 5 * shake * s(t * 6)),
                 'Head': (-24 + 5 * shake * s(t * 13), 26 * k + 9 * crush + 7 * shake * s(t * 11), 6 * shake * s(t * 15)),
                 'Jaw': (34 + 14 * k + 8 * shake * s(t * 14),), 'MaskR': (0, 0, 104 + 14 * k + 5 * shake * s(t * 16)), 'MaskL': (0, 0, -104 - 14 * k + 5 * shake * s(t * 17)),
                 'ArmR': (-98 - 8 * k + 4 * shake * s(t * 8), -14 + 5 * k, 5 + 10 * crush), 'ForeR': (-20 - 16 * crush + 5 * shake * s(t * 12), 0, 8 * k + 12 * crush),
                 'ArmL': (-94 - 8 * k + 4 * shake * s(t * 8 + 0.4), 14 - 5 * k, -5 - 10 * crush), 'ForeL': (-22 - 16 * crush + 5 * shake * s(t * 12 + 0.3), 0, -8 * k - 12 * crush)})
    pose['Neck'] = (-8, 0, 0, pose['Neck'][3])
    return pose


SETS = {'Bubu': ACTIONS,
        'Mimic': (('Disguise_Idle', 4.0, disguise_idle), ('Disguise_Walk', 1.2, disguise_walk), ('Transform_Reveal', 2.4, transform_reveal), ('Terror_Chase', 0.64, terror_chase), ('Mimic_Attack', 1.2, mimic_attack))}


def apply(arm, pose):
    pose = dict(pose)
    head = (tuple(pose.get('Head', ())) + (0, 0, 0, (0, 0, 0))[len(pose.get('Head', ())):])
    # The spring follows the head and curves on the way.
    for i in range(NECK):
        k = i / (NECK - 1)
        pose['Neck%d' % i] = (head[0] * 0.5 * k, head[1] * 0.5 * k, 0, tuple(v * k for v in head[3]))
    for bone in arm.pose.bones:
        value = tuple(pose.get(bone.name, ()))
        nod, roll, yaw, move = value + (0, 0, 0, (0, 0, 0))[len(value):]
        rest = bone.bone.matrix_local.to_3x3()
        turn = Euler([math.radians(a) for a in (nod, roll, yaw)]).to_matrix()
        bone.rotation_mode = 'QUATERNION'
        q = (rest.inverted() @ turn @ rest).to_quaternion()
        if bone.rotation_quaternion.dot(q) < 0:
            q.negate()
        bone.rotation_quaternion = q
        bone.location = rest.inverted() @ Vector((move[0], -move[1], move[2]))


def rest(arm):
    for bone in arm.pose.bones:
        bone.matrix_basis = Matrix()


def add_actions(arm, actions=ACTIONS):
    scene = bpy.context.scene
    scene.render.fps = FPS
    data = arm.animation_data_create()
    for name, seconds, pose in actions:
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        data.action = action
        last = round(seconds * FPS)
        for frame in range(last + 1):
            apply(arm, pose(frame / FPS))
            for bone in arm.pose.bones:
                bone.keyframe_insert('rotation_quaternion', frame=frame)
                bone.keyframe_insert('location', frame=frame)
        slot = data.action_slot
        data.action = None
        track = data.nla_tracks.new()
        track.name = name
        strip = track.strips.new(name, 0, action)
        if strip.action_slot is None:
            strip.action_slot = slot
        track.mute = False
    rest(arm)
    print('ACTIONS', [(t.name, t.strips[0].frame_end) for t in data.nla_tracks], flush=True)