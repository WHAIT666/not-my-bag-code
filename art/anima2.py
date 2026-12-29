"""What people do with their hands, how they sit, and how somebody takes a verdict. The hands stay in sight in all of it."""
from anima1 import *

def serve(p):
    """The left hand keeps the tray, the right one puts things in front."""
    a = WAVE * p; go = .5 - .5 * cos(a); q = idle(p); q['Spine'] = E(4 + 5 * go); q['Chest'] = E(3 + 5 * go, 10 * go); q.face('Head', E(10 + 5 * go, -3 * go))
    hands(q, (.16, .97, .24), (-.35, .03, 1), (0, 1, 0), (.5, -1, -.4), 12, 2, sides=SIDES[:1])
    return hands(q, (mix(.06, .13, go), .99 + .10 * sin(pi * go), mix(.27, .44, go)), (-.1, -.12, 1), (-.45, -.9, 0), (.9, -.5, -.6), mix(46, 14, go), sides=SIDES[1:])

def hand_over(p):
    """An offer with both hands. It looks the same with something large and with a closed hand."""
    go = between(p, (0, 0), (.42, 1), (.68, 1), (1, .15)); q = idle(0); q['Spine'] = E(2 + 7 * go); q['Chest'] = E(9 * go, 5 * go); q.face('Head', E(5 * go))
    hands(q, (.10, mix(.96, 1.0, go), mix(.24, .42, go)), (-.25, .05, 1), (-.4, 1, 0), (.7, -1, -.3), 26, sides=SIDES[:1])
    return hands(q, (.085, mix(.99, 1.06, go), mix(.24, .455, go)), (-.12, .06, 1), (-1, .5, 0), (.8, -.8, -.4), mix(62, 30, go), sides=SIDES[1:])

def carry_small(p):
    """Something small that everybody may see: it stands on both palms, in front of the chest. ItemModels.Hold puts it there."""
    a = WAVE * p; q = idle(p); q['Chest'] = E(-3 - .8 * sin(2 * a)); q.face('Head', E(9, 2 * sin(a)))
    return hands(q, (.128, 1.035 + .003 * sin(2 * a), .272), (-.62, .10, .78), (.10, 1, .05), (.7, -1, -.35), 14, 8).upright('R')

def point(p):
    """The arm comes up behind the head and stops hard. The game turns the shoulder to where the player looks."""
    up = between(p, (0, 0), (.12, -.12), (.26, 1.06), (.34, 1), (1, 1)); q = idle(0); q.face('Head', E(-1))
    at = Vector((.25, .74, .05)).lerp(Vector((.115, 1.185, .435)), max(up, 0)) + Vector((0, 0, .15 * min(up, 0)))
    q['Shoulder.R'] = E(0, 9 * up, -4 * up); return hands(q, at, Vector((0, -1, .1)).lerp(Vector((.02, 0, 1)), up), Vector((-1, 0, 0)).lerp(Vector((-.75, -.7, 0)), up), (.8, -.8, -.35), mix(20, 92, up), mix(14, -2, up), sides=SIDES[1:])

def show_hands(p):
    """Palms, then backs, for each kind of dirt to be seen on its place."""
    up = between(p, (0, 0), (.2, 1), (1, 1)); turn = between(p, (0, 0), (.50, 0), (.68, 1), (1, 1)); q = idle(0); q['Chest'] = E(-4 * up); q.face('Head', E(-3 * up, 0, 3 * up * (1 - 2 * turn))); a = pi * turn
    at = Vector((.25, .74, .05)).lerp(Vector((.235, 1.10, .25)), up) + Vector((0, .02 * sin(pi * turn), 0)); palm = Vector((-1, 0, 0)).lerp(Vector((-sin(a) - .06, 0, cos(a))), up)
    return hands(q, at, E(0, 0, -178 * (1 - up)) @ Vector((-.05, 1, .10 * up)) if up < 1 else (.06, 1, .12), palm, (.75, -1, -.35), mix(20, -3, up), mix(14, -3, up), 7 * up)

def shrug(p):
    up = between(p, (0, 0), (.28, 1.08), (.40, 1), (.66, 1), (1, 0)); q = idle(0); q['Spine'] = E(-2 * up); q['Chest'] = E(-2 * up)
    for s, S in SIDES: q[f'Shoulder.{S}'] = E(0, 0, s * 17 * up)
    q.face('Head', E(-3 * up, 0, 11 * up)); at = Vector((.25, .74, .05)).lerp(Vector((.385, 1.005, .17)), up)
    return hands(q, at, Vector((0, -1, .1)).lerp(Vector((.75, .12, .65)), up), Vector((-1, 0, .1)).lerp(Vector((-.1, 1, .25)), up), (.35, -1, -.5), mix(20, 6, up), mix(14, 0, up), 6 * up)

def sit(p):
    """On a bench of 45 cm, with both hands flat on a table of 76."""
    a = WAVE * p; q = Pose(hips=(0, .55 - AT['Hips'].y, 0)); q['Spine'] = E(5 + .6 * sin(a)); q['Chest'] = E(4 - 1.1 * sin(a)); q.face('Head', E(2 + 1.1 * sin(a - .7), 4 * sin(a), 1.2 * sin(a)))
    for s, S in SIDES: q.leg(s, (s * .115, ANKLE, .345), 0, s * 9)
    return hands(q, (.185, .792, .325), (-.30, -.04, 1), (0, -1, 0), (1, .1, -.6), 0, -2, 5)

def convicted(p):
    """A start, and then the strings go loose."""
    start = between(p, (0, 0), (.09, 1), (.2, 0)); fall = between(p, (0, 0), (.14, 0), (.42, 1.08), (.54, .97), (.64, 1), (1, 1)); left = max(0, 1 - max(0, p - .4) / .6) * (p > .3); swing = 13 * left ** 2 * sin((p - .3) * 26)
    q = Pose(hips=(0, -.005 + .003 * start - .125 * fall, -.05 * fall)); q['Hips'] = E(6 * fall); q['Spine'] = E(-4 * start + 13 * fall, 0, 3 * fall); q['Chest'] = E(-6 * start + 15 * fall, 0, 3 * fall)
    for s, S in SIDES:
        q.leg(s, planted(s, mix(.088, .10, fall), .008 * s, 0, 7 - 5 * fall), 0, s * (7 - 5 * fall), E(0, s * (8 - 16 * fall)) @ Vector((0, 0, 1))); q[f'Shoulder.{S}'] = E(0, 6 * s * fall, s * (12 * start - 9 * fall))
        q.face(f'UpperArm.{S}', E(-14 * start - 6 * fall + swing, 0, s * mix(11, 5, fall))); q.face(f'Forearm.{S}', E(-13 - 26 * start - 4 * fall + swing * 1.7, 0, s * mix(6, -2, fall))); q.face(f'Hand.{S}', E(-8 + 6 * fall + swing * 2.2, s * -52 * fall, 0)); q.curl(s, mix(20, 30, fall), 14 + 8 * fall)
    q.face('Head', E(-8 * start + 40 * fall, 0, 9 * fall)); return q

def lantern(p):
    """Only for the inspector: the left hand holds a light in front. The lantern hangs from Prop.L."""
    a = WAVE * p; q = idle(p); q['Chest'] = E(2, -7); q.face('Head', E(6, 4 * sin(a))); return hands(q, (.235, 1.085 + .005 * sin(a), .315), (-.25, -.10, 1), (-.35, -1, 0), (.8, -.9, -.3), 88, 88, sides=SIDES[:1]).upright('L')

SET2 = {'serve': (1, serve), 'hand_over': (.6, hand_over), 'carry_small': (2, carry_small), 'point': (1.2, point), 'show_hands': (1.5, show_hands), 'shrug': (1, shrug), 'sit': (2, sit), 'convicted': (1.5, convicted), 'lantern': (2, lantern)}
