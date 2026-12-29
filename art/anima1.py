"""How puppets stand, walk, run, crouch and carry. Each clip is a function from 0 to 1 that gives a pose."""
from esqueleto import *
sin, cos, pi = math.sin, math.cos, math.pi
WAVE = 2 * pi
SIDES = ((1, 'L'), (-1, 'R'))
ANKLE = AT['Foot.L'].y
TOE = .13       # The foot rolls over this point of the sole, in front of the ankle.

def ease(t): t = min(max(t, 0), 1); return t * t * (3 - 2 * t)
def mix(a, b, t): return a + (b - a) * t
def between(t, *keys):
    """keys are (time, value), numbers or tuples. Slow at each one."""
    for (t0, a), (t1, b) in zip(keys, keys[1:]):
        if t <= t1:
            u = ease((t - t0) / (t1 - t0)); return tuple(mix(p, q, u) for p, q in zip(a, b)) if isinstance(a, tuple) else mix(a, b, u)
    return keys[-1][1]

def step(phase, speed, seconds, ground, lift, roll, forward):
    """Place of the ankle and pitch of the foot. On the ground the sole goes back at exactly the speed of the body."""
    way = speed * seconds; front = way * ground / 2 + forward
    def standing(u):
        pitch = roll * ease((u - .45) / .55); toe = Vector((0, 0, front - way * ground * u + TOE))
        return toe + E(pitch) @ Vector((0, ANKLE, -TOE)), pitch
    phase %= 1
    if phase < ground: return standing(phase / ground)
    u = (phase - ground) / (1 - ground); (a, p0), (b, _) = standing(1), standing(0); slope = -way * (1 - ground)
    z = (2 * u ** 3 - 3 * u * u + 1) * a.z + (u ** 3 - 2 * u * u + u) * slope + (3 * u * u - 2 * u ** 3) * b.z + (u ** 3 - u * u) * slope
    return Vector((0, mix(a.y, b.y, ease(u)) + lift * sin(pi * u) ** .85, z)), mix(p0, 0, ease(u * 1.35)) - 16 * sin(pi * u) * u

def going(p, speed, seconds, ground, height, bob, lift, roll, lean, twist, swing, bend, forward=0, wide=.085, out=9):
    q = Pose(hips=(.012 * sin(WAVE * (p - ground / 2 + .25)), height - AT['Hips'].y - bob * cos(2 * WAVE * (p - ground / 2)), 0))
    turn = cos(WAVE * (p - .02))
    q['Hips'] = E(lean * .35, -twist * turn * .5, 2.5 * sin(WAVE * p)); q['Spine'] = E(lean * .4, twist * turn * .4); q['Chest'] = E(lean * .25, twist * turn * .9, -2 * sin(WAVE * p))
    for s, S in SIDES:
        at, pitch = step(p + (0 if s > 0 else .5), speed, seconds, ground, lift, roll, forward); q.leg(s, at + Vector((s * wide, 0, 0)), pitch, s * 5)
        # Loose arms: the forearm comes a little after the upper arm, as on strings.
        fore = -s * cos(WAVE * p); late = -s * cos(WAVE * (p - .11))
        q[f'Shoulder.{S}'] = E(0, 0, s * 2 * late); q[f'UpperArm.{S}'] = E(-swing * fore - bend * .12 + lean * .5, 0, s * out); q[f'Forearm.{S}'] = E(-bend - swing * .45 * (1 + late) * .7, 0, s * -3)
        q[f'Hand.{S}'] = E(-6 * late, 0, 0); q.curl(s, 24, 14)
    q.face('Head', E(3 * cos(2 * WAVE * (p - .1)) + lean * .15, 0, -2.5 * sin(WAVE * (p - .06)))); return q

def idle(p):
    a = WAVE * p; q = Pose(hips=(.007 * sin(a), -.0045 - .002 * cos(2 * a), 0))
    q['Hips'] = E(0, 0, -.8 * sin(a)); q['Spine'] = E(1.5 + .6 * sin(2 * a)); q['Chest'] = E(-1 - 1.2 * sin(2 * a), 0, .8 * sin(a))
    for s, S in SIDES:
        q.leg(s, (s * .088, ANKLE, .008 * s), 0, s * 7); q[f'Shoulder.{S}'] = E(0, 0, s * .9 * sin(2 * a - .5)); q[f'UpperArm.{S}'] = E(-3 + 1.4 * sin(a + s), 0, s * 11); q[f'Forearm.{S}'] = E(-13 - 1.5 * sin(a - .6 + s), 0, -s * 4)
        q[f'Hand.{S}'] = E(-3, 0, s * 2 * sin(a)); q.curl(s, 20 + 3 * sin(a), 12)
    q.face('Head', E(1 + 1.2 * sin(2 * a - .7), 3 * sin(a), 1.4 * sin(a - .4))); return q

def walk(p): return going(p, 3.5, .5, .34, .785, .022, .10, 38, 5, 9, 27, 14, forward=-.03)
def run(p): return going(p, 5.5, 13 / FPS, .25, .780, .035, .20, 44, 13, 12, 44, 58, forward=-.03)

def hands(q, wrist, fingers, palm, elbow=(.5, -.5, -1), curl=20, index=None, spread=0, sides=SIDES):
    """Both hands at once, written for the left one: X is mirrored for the right one."""
    m = lambda v, s: Vector((v[0] * s, v[1], v[2]))
    for s, S in sides: q.arm(s, m(wrist, s), m(elbow, s), m(fingers, s), m(palm, s)); q.curl(s, curl, index, spread)
    return q

def crouch(p):
    """Low enough for the 1.10 m of the game. At 0 and at one half both feet are on the floor: there somebody who stops can rest."""
    q = going(p, 1.8, .6, .56, .352, .010, .06, 26, 46, 5, 10, 60, forward=.02, wide=.105)
    a = WAVE * p; hands(q, (.20, .47 + .010 * sin(a), .40 + .02 * cos(a)), (-.25, -.35, 1), (-.8, -.5, 0), (.9, -.4, -.7), 30); q.face('Head', E(4 + 2 * cos(2 * a), 0, -1.5 * sin(a))); return q

def planted(s, x, z, pitch, yaw): return Vector((s * x, 0, z)) + E(0, s * yaw) @ (Vector((0, 0, TOE)) + E(pitch) @ Vector((0, ANKLE, -TOE)))

def squat(down, lean, look):
    """Down on one knee, almost, in front of a bag."""
    q = Pose(hips=(0, mix(-.005, -.42, down), mix(0, -.05, down))); q['Hips'] = E(lean * .3); q['Spine'] = E(lean * .4); q['Chest'] = E(lean * .3)
    q.leg(1, planted(1, mix(.095, .13, down), mix(.012, .14, down), 0, 14), 0, 14, E(0, 14 + 14 * down) @ Vector((0, 0, 1))); q.leg(-1, planted(-1, mix(.095, .12, down), mix(-.012, -.16, down), 42 * down, 12), 42 * down, -12, E(0, -12 - 12 * down) @ Vector((0, 0, 1)))
    q.face('Head', E(look)); return q

def open_bag(p):
    """Down to the bag, both catches, up with the lid. The last pose is the one of somebody busy with an open bag."""
    q = squat(ease(p / .22), 44 * ease(p / .26), mix(1, 26, ease(p / .2)) - 6 * between(p, (.45, 0), (.6, 1), (.75, 0)))
    click = max(0, sin((p - .28) * 60)) * .012 if .28 < p < .38 else 0
    at = between(p, (0, (.25, .72, .06)), (.20, (.20, .47, .34)), (.28, (.13, .41, .455)), (.40, (.13, .40, .455)), (.60, (.15, .66, .54)), (.70, (.17, .67, .53)), (.86, (.19, .44, .445)), (1, (.19, .44, .445)))
    return hands(q, (at[0], at[1] - click, at[2]), between(p, (0, (0, -1, 0)), (.2, (-.2, -.7, .7)), (.4, (-.15, -.35, 1)), (.6, (-.1, .5, 1)), (.72, (-.1, .4, 1)), (.88, (-.1, -.75, .75)), (1, (-.1, -.75, .75))),
        between(p, (0, (-1, 0, 0)), (.25, (-.5, -.8, -.2)), (.42, (-.4, -1, 0)), (.6, (-.6, .2, 1)), (.72, (-.6, .2, 1)), (.88, (-.8, -.4, -.4)), (1, (-.8, -.4, -.4))), (.9, 0, -.8), between(p, (0, 20), (.3, 8), (.6, 46), (.72, 46), (.9, 28), (1, 28)))

def bag_put_take(p):
    """The same for putting and for taking, played only when everybody can see the item anyway."""
    q = squat(1, mix(44, 50, sin(pi * p)), 26); down = between(p, (0, 0), (.42, 1), (.58, 1), (1, 0))
    return hands(q, (mix(.17, .15, down), mix(.62, .41, down), mix(.40, .45, down)), (-.1, mix(.1, -.9, down), .8), (-1, mix(.1, -.2, down), 0), (.9, 0, -.8), 24)

def carry_large(p):
    a = WAVE * p; q = idle(p); q['Chest'] = E(-5 - .8 * sin(2 * a)); q.face('Head', E(1, 2 * sin(a)))
    return hands(q, (.178, .985 + .004 * sin(2 * a), .235), (-.10, .10, 1), (-1, .25, 0), (.8, -.8, -.5), 16, 6).upright('R')

def carry_tray(p):
    a = WAVE * p; q = idle(p); q['Chest'] = E(-3 - .8 * sin(2 * a)); q.face('Head', E(1, 2 * sin(a)))
    return hands(q, (.185, .975 + .003 * sin(2 * a), .225), (-.28, .03, 1), (0, 1, 0), (.5, -1, -.4), 12, 2)

SET1 = {'idle': (2, idle), 'walk': (.5, walk), 'run': (13 / FPS, run), 'crouch': (.6, crouch), 'open_bag': (2, open_bag), 'bag_put_take': (.5, bag_put_take), 'carry_large': (2, carry_large), 'carry_tray': (2, carry_tray)}
