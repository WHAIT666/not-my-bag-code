"""What hangs and lies in the corridors: signs, bells, frosted glass over the doors, rail, runner, clock and notices."""
from pecas import *

def runner_carpet_2m():
    """1.10 m wide, and 2 m long from its origin. A brass rod holds each joint."""
    o = [top('field', -.40, .40, 0, 2, .009, 'carpet')]
    for s in (-1, 1):
        for a, b, mt in ((.40, .43, 'paint_cream'), (.43, .53, 'velvet'), (.53, .55, 'paint_cream')): o.append(top(f'edge{s}{a}', *sorted((s * a, s * b)), 0, 2, .009, mt))
    return o + [quads('rod', [(x, -y, z) for y, z in ((.0, .009), (.008, .012), (.016, .009)) for x in (-.55, .55)], [(2, 3, 1, 0), (4, 5, 3, 2)], 'brass_bright')]

def handrail_2m():
    o = [rod('rail', [(-1, -.071, .036), (1, -.071, .036)], .0155, 'brass_bright', 8, False)]
    for x in (-.5, .5):
        o += [turned(f'plate{x}', (x, 0, .029), [(.028, 0), (.026, .008)], 'brass_old', 6, (Q, 0, 0), caps=(False, True)), rod(f'arm{x}', [(x, -.004, .026), (x, -.045, .016), (x, -.071, .024)], .008, 'brass_old', 4, False)]
    return o

def door_transom():
    """0.90 x 0.10 x 0.40 of frosted glass, the same from both sides. It glows with the lamps of the room."""
    o = []
    for s in (0, 1):
        f = frame(f'rim{s}', -.45, .45, 0, .40, [(0, .046), (0, .035), (.022, .030), (.030, .010), (.030, .004)], 'room_wood', 'glass_frosted', (1,))
        # Rays, as over the doors of the good hotels.
        for k, a in enumerate((-62, -34, 0, 34, 62)):
            c, d = math.sin(math.radians(a)), math.cos(math.radians(a)); t = min(.345 / d, .41 / max(abs(c), .01)); w = .006
            f.append(quads(f'ray{s}{k}', [(c * .11 - d * w, -.013, .03 + d * .11 + c * w), (c * .11 + d * w, -.013, .03 + d * .11 - c * w), (c * t + d * w, -.013, .03 + d * t - c * w), (c * t - d * w, -.013, .03 + d * t + c * w)], [(0, 1, 2, 3)], 'brass_bright'))
        arc = [(math.sin(a), math.cos(a)) for a in (Q * (i / 4 - 1) for i in range(9))]
        f.append(quads(f'sun{s}', [(x * r, -.012, .03 + z * r) for r in (.10, .115) for x, z in arc], [(i, i + 1, 10 + i, 9 + i) for i in range(8)], 'brass_bright'))
        o.append(group(f'side{s}', f, (0, -.05, 0), (0, 0, s * math.pi)))
    return o

def bell_light():
    """0.12 x 0.12 x 0.20. A brass bell with a small lamp for its clapper. The part called lit shows while somebody rings."""
    o = [turned('plate', (0, -.050, .155), [(.036, 0), (.030, .009)], 'brass_old', 6, (Q, 0, 0), (1, 1.3, 1), (False, True)), rod('arm', [(0, -.056, .165), (0, -.080, .185), (0, -.083, .160)], .006, 'brass_old', 3, False)]
    o.append(turned('bell', (0, -.083, .02), [(.036, .046), (.033, .060), (.022, .080), (.019, .120), (.004, .140)], 'brass_bright', 8, caps=(False, False)))
    bulb = [(.004, .022), (.020, .034), (.024, .052)]
    return o + [turned('dark', (0, -.083, .02), bulb, 'glass_bottle', 6, caps=(True, False)), part('lit', [turned('bulb', (0, 0, 0), [(r + .0015, z - .0015) for r, z in bulb], 'glass_glow', 6, caps=(True, False))], (0, -.083, .02))]

def clock_stopped():
    """0.40 across. It has said twenty-seven minutes to four for as long as anybody remembers."""
    o = [turned('case', (0, 0, .2), [(.198, .0), (.200, .030), (.190, .052), (.172, .060)], 'wood_walnut', 16, (Q, 0, 0), caps=(False, False)), turned('rim', (0, 0, .2), [(.174, .056), (.172, .074), (.160, .078), (.152, .062)], 'brass_bright', 16, (Q, 0, 0), caps=(False, False)),
         turned('dial', (0, 0, .2), [(.156, .060), (.002, .060)], 'paint_cream', 16, (Q, 0, 0), caps=(False, False))]
    def hand_(name, a, back, r, w, out): d, n = (math.sin(a), math.cos(a)), (math.cos(a), -math.sin(a)); return quads(name, [(d[0] * t + n[0] * s, -out, .2 + d[1] * t + n[1] * s) for t, s in ((-back, -w * .6), (-back, w * .6), (r, w * .35), (r, -w * .35))], [(0, 1, 2, 3)], 'paint_black')
    for k in range(12): o.append(hand_(f'tick{k}', math.pi / 6 * k, -(.118 if k % 3 else .108), .142, .010 if k % 3 else .018, .0615))
    return o + [hand_('hour', math.radians(106), .02, .080, .016, .064), hand_('minute', math.radians(198), .03, .125, .011, .066), turned('pin', (0, 0, .2), [(.010, .062), (.006, .070)], 'brass_old', 6, (Q, 0, 0), caps=(False, True)), quads('crest', [(-.05, -.02, .392), (.05, -.02, .392), (.03, -.02, .3995), (-.03, -.02, .3995)], [(0, 1, 2, 3)], 'brass_old')]

def notice_board():
    """0.80 x 0.05 x 0.70. Printed words come with the texts of the game; until then the lines only look like them."""
    o = frame('nb', -.40, .40, 0, .70, [(0, .004), (.006, .040), (.040, .040), (.050, .014)], 'wood_walnut', 'velvet_green', (1,))
    def sheet_(name, x, z, w, h, mt, lines, tilt=0, title='paint_black'):
        c, s = math.cos(tilt), math.sin(tilt); at = lambda a, b, y: (x + a * c - b * s, -y, z + a * s + b * c)
        f = [quads(name, [at(-w / 2, -h / 2, .016), at(w / 2, -h / 2, .016), at(w / 2, h / 2, .016), at(-w / 2, h / 2, .016)], [(0, 1, 2, 3)], mt)]
        for k in range(lines):
            b = h / 2 - h * (k + 1) / (lines + 1); L, t = (w * .30, .008) if k == 0 else (w * (.40 if k % 3 else .36), .0032)
            f.append(quads(f'{name}{k}', [at(-L, b - t, .0166), at(L, b - t, .0166), at(L, b + t, .0166), at(-L, b + t, .0166)], [(0, 1, 2, 3)], title if k == 0 else 'paint_black'))
        return f + [quads(f'{name}pin', [at(-.009, h / 2 - .018, .0166), at(.009, h / 2 - .018, .0166), at(0, h / 2 - .004, .0166), at(0, h / 2 - .013, .024)], [(0, 1, 3), (1, 2, 3), (2, 0, 3)], 'brass_bright')]
    o += sheet_('rules', -.18, .37, .27, .46, 'paper', 8, .015, 'paint_bordeaux') + sheet_('times', .16, .46, .28, .26, 'paint_cream', 5, -.03) + sheet_('lost', .10, .18, .17, .19, 'paper', 3, .05, 'paint_bordeaux') + sheet_('soup', .28, .20, .12, .16, 'paint_cream', 2, -.06)
    return o

# Outlines on a plaque of 32 cm, as (across, up) from its middle.
def arc(r, a, b, n, cx=0, cz=0): return [(cx + r * math.cos(math.radians(a + (b - a) * i / n)), cz + r * math.sin(math.radians(a + (b - a) * i / n))) for i in range(n + 1)]
def band_(pts, w):
    """A thick line through points, as quads."""
    q = []
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        L = math.hypot(x1 - x0, z1 - z0); nx, nz = -(z1 - z0) / L * w / 2, (x1 - x0) / L * w / 2
        q.append([(x0 - nx, z0 - nz), (x1 - nx, z1 - nz), (x1 + nx, z1 + nz), (x0 + nx, z0 + nz)])
    return q
def figure(text, high=.232):
    """A number in the letter of the posters and of the screens, as faces around its middle."""
    c = bpy.data.curves.new('figure', 'FONT'); c.font = bpy.data.fonts.load(str(HERE.parent / 'unity/Assets/Game/UI/Resources/Fonts/LeagueGothic.ttf')); c.body = text; c.resolution_u = 4
    o = bpy.data.objects.new('figure', c); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.update(); me = o.to_mesh(); me.calc_loop_triangles()
    X = [q.co.copy() for q in me.vertices]; lo, hi = (Vector([f(q[i] for q in X) for i in (0, 1)]) for f in (min, max)); k = high / (hi.y - lo.y); mid = (lo + hi) / 2
    faces = [[((X[i].x - mid.x) * k, (X[i].y - mid.y) * k) for i in t.vertices] for t in me.loop_triangles]; bpy.data.objects.remove(o); bpy.data.curves.remove(c); return [f if (f[1][0] - f[0][0]) * (f[2][1] - f[0][1]) > (f[1][1] - f[0][1]) * (f[2][0] - f[0][0]) else f[::-1] for f in faces]
SIGNS = {
    **{n: figure(n) for n in '123'},
    'cutlery': [[(-.062, -.12), (-.038, -.12), (-.036, .02), (-.064, .02)], [(-.080, .02), (-.020, .02), (-.024, .042), (-.076, .042)]] + [[(x, .04), (x + .011, .04), (x + .011, .12), (x, .12)] for x in (-.080, -.0555, -.031)] + [[(.030, -.12), (.058, -.12), (.056, .0), (.032, .0)], [(.028, .0), (.066, .0), (.072, .07), (.056, .12), (.028, .12)]],
    'suitcase': [[(-.11, -.085), (-.075, -.085), (-.075, .045), (-.11, .045)], [(-.065, -.085), (.065, -.085), (.065, .045), (-.065, .045)], [(.075, -.085), (.11, -.085), (.11, .045), (.075, .045)]] + band_([(-.042, .045), (-.042, .092), (.042, .092), (.042, .045)], .020),
    'envelope': [[(-.115, -.075), (-.012, .010), (-.115, .068)], [(.115, .068), (.012, .010), (.115, -.075)], [(-.10, -.080), (.10, -.080), (.0, .004)], [(-.10, .078), (.0, -.008), (.10, .078)]],
    'moon': [[(p[0], p[1]) for p in q] for q in (lambda o, i: [[o[k], o[k + 1], i[k + 1], i[k]] for k in range(8)])(arc(.112, 65, 295, 8), arc(.094, 98, 262, 8, .052, 0))],
}

def room_plaque():
    """A sign across the corridor, 0.40 m out from the wall and 0.42 high. Parts called sign_* : the game shows only that of the room."""
    o = [rod('bar', [(0, -.045, .385), (0, -.395, .385)], .010, 'brass_bright', 4, True), block('board', -.011, .011, .070, .390, .030, .350, 'room_sign', 0)]
    o += [rod(f'chain{y}', [(0, -y, .345), (0, -y, .385)], .005, 'brass_old', 3, False) for y in (.12, .34)]
    for s in (-1, 1):
        o.append(group(f'rim{s}', frame(f'rm{s}', -.146, .146, .044, .336, [(0, .0114), (.007, .0114)], 'brass_bright'), (0, -.230, 0), (0, 0, s * Q)))
    for name, faces in SIGNS.items():
        ink = 'sign_ink' if name in ('1', '2', '3', 'moon') else 'paint_black'; sides = []
        for s in (-1, 1): sides.append(group(f'g{name}{s}', [quads(f'{name}{s}{k}', [(x, -.0116, z) for x, z in f], [tuple(range(len(f)))], ink) for k, f in enumerate(faces)], (0, 0, 0), (0, 0, s * Q)))
        o.append(part('sign_' + name, sides, (0, -.230, .190)))
    return o

def make(piece): reset(); export(piece.__name__, group(piece.__name__, piece()), 'Furniture')
for piece in (runner_carpet_2m, handrail_2m, door_transom, bell_light, clock_stopped, notice_board): make(piece)
reset()
export('room_plaque', group('room_plaque', room_plaque()), 'Furniture')
