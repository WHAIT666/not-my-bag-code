"""Everything that goes by outside the windows. One material without light draws it all, so a piece carries only the plain colours of
the palette, which the game puts in its corners: see Scenery.cs. The shape against the sky is what counts. The sky, the hills, the
ground, the river, the stone of the tunnel and the weather are drawn by Outside.shader, and are not here."""
from pecas import *

BARK, PINE, LEAF, WALL, STONE, ROOF, WOOD, IRON, SIGN, LETTER, DIAL, LAMP, STRAW = ('outside_' + n for n in ('bark', 'pine', 'leaf', 'wall', 'stone', 'roof', 'wood', 'iron', 'sign', 'letter', 'dial', 'lamp', 'straw'))
T = 2 * math.pi

def cube(name, x0, x1, y0, y1, z0, z1, material, bottom=False):
    v = [(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]
    return quads(name, v, [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)] + ([(3, 2, 1, 0)] if bottom else []), material)

def stick(name, a, b, r0, r1, material, n=4):
    """A tapered bar without ends. With two sides it is a flat strip, seen from both, for twigs."""
    a, b = Vector(a), Vector(b); turn = (b - a).to_track_quat('Z', 'Y')
    v = [tuple(p + turn @ Vector((r * math.cos(T * i / n), r * math.sin(T * i / n), 0))) for p, r in ((a, r0), (b, r1)) for i in range(n)]
    return quads(name, v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n if n > 2 else 1)], material, smooth=True)

def pine(seed, tall, wide, tiers, n=9):
    """Skirts of branches that hang, each ragged at its edge."""
    r = random.Random(seed); o = [stick('trunk', (0, 0, -.3), (0, 0, tall * .4), .16, .10, BARK, 5)]
    for k in range(tiers):
        t = k / (tiers - 1); z = tall * (.14 + .72 * t); reach = wide * (1 - t) ** .8 + .22; rise = tall / tiers * (1.75 - .5 * t); lean = r.uniform(-.08, .08), r.uniform(-.08, .08); turn = r.random() * T
        v = [(lean[0], lean[1], z + rise)]
        for i in range(2 * n):
            far = reach * (r.uniform(.86, 1.16) if i % 2 == 0 else r.uniform(.50, .64)); a = turn + T * i / (2 * n)
            v.append((far * math.cos(a), far * math.sin(a), z - (reach * .30 if i % 2 == 0 else 0) + r.uniform(-.06, .06)))
        o.append(quads(f'tier{k}', v, [(0, 1 + i, 1 + (i + 1) % (2 * n)) for i in range(2 * n)], PINE, smooth=True))
    return o

def bare(seed, tall, spread=.62):
    r = random.Random(seed); o = []
    def grow(at, way, long, thick, level):
        end = at + way * long; o.append(stick(f'b{len(o)}', at, end, thick, thick * .62, BARK, (5, 4, 3, 2)[level]))
        if level == 3: return
        for k in range((5, 4, 3)[level]):
            side = Vector((r.gauss(0, 1), r.gauss(0, 1), 0)).normalized(); up = way.lerp(side, spread * r.uniform(.7, 1.15)); up.z += .18
            grow(at + way * long * (1 if k == 0 else r.uniform(.55, .98)), up.normalized(), long * r.uniform(.52, .74), thick * .55, level + 1)
    grow(Vector((0, 0, -.2)), Vector((r.uniform(-.06, .06), .02, 1)).normalized(), tall * .40, .19, 0); return o

def blob(name, at, size, seed, material=LEAF, rows=5, n=8, tufts=24):
    r = random.Random(seed); v = [(at[0], at[1], at[2] - size[2])]
    for j in range(1, rows):
        for i in range(n):
            a, b, k = T * (i + .5 * (j % 2)) / n, math.pi * j / rows, r.uniform(.80, 1.16); v.append((at[0] + size[0] * k * math.sin(b) * math.cos(a), at[1] + size[1] * k * math.sin(b) * math.sin(a), at[2] - size[2] * k * math.cos(b)))
    v.append((at[0], at[1], at[2] + size[2])); last = len(v) - 1; ring = lambda j, i: 1 + j * n + i % n
    f = [(0, ring(0, i + 1), ring(0, i)) for i in range(n)] + [(last, ring(rows - 2, i), ring(rows - 2, i + 1)) for i in range(n)]
    # Single leaves of branches that stick out, or a crown would be a ball against the sky.
    for k in range(tufts):
        a, b = r.random() * T, math.acos(r.uniform(-.55, 1)); d = Vector((math.sin(b) * math.cos(a), math.sin(b) * math.sin(a), math.cos(b))); on = Vector(at) + Vector(c * s for c, s in zip(d, size)) * .86
        side = d.cross(Vector((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1)))).normalized() * min(size) * r.uniform(.24, .42); tip = on + (d + side.normalized() * r.uniform(-.7, .7)) * min(size) * r.uniform(.14, .34)
        i = len(v); v += [tuple(on + side), tuple(on - side), tuple(tip)]; f.append((i, i + 1, i + 2))
    return quads(name, v, f + [(ring(j, i), ring(j, i + 1), ring(j + 1, i + 1), ring(j + 1, i)) for j in range(rows - 2) for i in range(n)], material, smooth=True)

def broad(seed):
    r = random.Random(seed); o = [stick('trunk', (0, 0, -.2), (.1, 0, 2.6), .24, .15, BARK, 5), stick('arm', (.05, 0, 1.6), (1.2, .3, 3.2), .12, .07, BARK, 3), stick('arm2', (.05, 0, 1.8), (-1.1, -.4, 3.4), .11, .06, BARK, 3)]
    return o + [blob(f'crown{k}', at, size, seed + k, rows=4, n=7, tufts=20) for k, (at, size) in enumerate((((0, 0, 4.6), (1.9, 1.8, 1.5)), ((1.5, .4, 3.7), (1.3, 1.2, 1.0)), ((-1.4, -.5, 3.8), (1.4, 1.3, 1.1)), ((.3, .9, 3.6), (1.2, 1.1, .9))))]

def poplar(): return [stick('trunk', (0, 0, -.2), (0, 0, 1.6), .16, .12, BARK, 5), blob('crown', (0, 0, 5.0), (.80, .80, 4.1), 5, rows=8, n=6, tufts=36)]
def bush(): return [blob('a', (0, 0, .45), (.95, .7, .65), 21, rows=4, n=6, tufts=16), blob('b', (.85, .15, .3), (.6, .5, .45), 22, rows=3, n=6, tufts=9)]
def hedge():
    """4 m, and a little over at both ends, so that one goes into the next."""
    return [blob(f'h{k}', (-1.6 + 1.07 * k, 0, .55), (.85, .55, .75 + .1 * (k % 2)), 30 + k, rows=3, n=6, tufts=9) for k in range(4)]

def fence():
    return [stick(f'post{x}', (x, 0, -.2), (x, 0, 1.12), .055, .05, WOOD) for x in (-2, 0)] + [cube(f'rail{z}', -2, 2, -.075, -.035, z, z + .09, WOOD, True) for z in (.42, .86)]

def haystack(): return [turned('stack', (0, 0, -.05), [(1.25, 0), (1.42, .7), (1.15, 1.6), (.5, 2.5), (.08, 3.0)], STRAW, 9, caps=(False, True)), stick('pole', (0, 0, 2.6), (.03, 0, 3.5), .05, .04, WOOD, 3)]

ARMS, WIRES = (6.05, 5.45), (-.72, -.38, .38, .72)
def telegraph_pole():
    """The wires run along X. Its insulators catch the moon."""
    o = [stick('pole', (0, 0, -.3), (0, 0, 6.6), .13, .09, WOOD, 6), stick('stay', (0, .1, 4.4), (0, 1.9, -.1), .02, .02, IRON, 3)]
    for z in ARMS: o += [cube(f'arm{z}', -.05, .05, -.88, .88, z - .11, z, WOOD, True)] + [cube(f'cup{z}{y}', -.045, .045, y - .045, y + .045, z, z + .13, DIAL) for y in WIRES]
    return o

SPAN = 40
def telegraph_wires():
    """One span, hanging between two poles. The shader keeps a wire from getting thinner than a pixel."""
    o = []
    for z in ARMS:
        for y in WIRES:
            p = [(x, y, z + .11 - (.75 if y in (-.38, .72) else .62) * (1 - (2 * x / SPAN) ** 2)) for x in (SPAN * (i / 8 - .5) for i in range(9))]
            o.append(quads(f'w{z}{y}', [(x, a + .012 * math.cos(T * k / 3), b + .012 * math.sin(T * k / 3)) for x, a, b in p for k in range(3)], [(3 * i + k, 3 * i + 3 + k, 3 * i + 3 + (k + 1) % 3, 3 * i + (k + 1) % 3) for i in range(8) for k in range(3)], IRON, smooth=True))
    return o

def gable(name, x0, x1, y0, y1, z0, eaves, ridge, material=WALL, over=.35, cover=ROOF):
    """A house with its ridge along X."""
    my, o = (y0 + y1) / 2, []
    o.append(quads(name, [(x, y, z) for x in (x0, x1) for y, z in ((y0, z0), (y1, z0), (y1, eaves), (my, ridge), (y0, eaves))], [(0, 4, 3, 2, 1), (5, 6, 7, 8, 9), (0, 5, 9, 4), (1, 2, 7, 6)], material))
    fall = (ridge - eaves) / (my - y0); low = eaves - over * fall; t = .13
    for s, y in ((0, y0 - over), (1, y1 + over)):
        a, b = x0 - over, x1 + over; v = [(x, p, q + h) for h in (0, t) for x, p, q in ((a, y, low), (b, y, low), (b, my, ridge), (a, my, ridge))]
        f = [(4, 5, 6, 7), (3, 2, 1, 0), (0, 1, 5, 4), (1, 2, 6, 5), (3, 0, 4, 7)]; o.append(quads(f'{name}roof{s}', v, f if s == 0 else [tuple(reversed(q)) for q in f], cover))
    return o

def pane(name, x, y, z, w, h, side=0, glow=LAMP):
    """A lit window with its cross, on a wall that looks to -Y (0), +X (1), +Y (2) or -X (3)."""
    d = .03; f = [quads('lit', [(-w / 2, -d, 0), (w / 2, -d, 0), (w / 2, -d, h), (-w / 2, -d, h)], [(0, 1, 2, 3)], glow)]
    f += [cube('up', -.03, .03, -d - .03, -d, 0, h, WOOD), cube('across', -w / 2, w / 2, -d - .03, -d, h * .58, h * .58 + .06, WOOD), cube('ledge', -w / 2 - .08, w / 2 + .08, -.12, 0, -.09, 0, STONE), cube('lintel', -w / 2 - .08, w / 2 + .08, -.08, 0, h, h + .1, WOOD)]
    return group(name, f, (x, y, z), (0, 0, side * Q))

def chimney(x, y, z0, z1): return [cube(f'chimney{x}', x - .28, x + .28, y - .22, y + .22, z0, z1, STONE), cube(f'cap{x}', x - .34, x + .34, y - .28, y + .28, z1, z1 + .12, STONE, True)]

def house_a():
    """Low and long. Somebody is awake in two of its rooms."""
    return gable('h', -3.6, 3.6, -2.3, 2.3, -.3, 2.7, 5.0) + chimney(-2.2, .4, 4.0, 5.9) + [pane('w1', -2.0, -2.3, 1.0, .85, 1.1), pane('w2', 1.9, -2.3, 1.0, .85, 1.1), pane('w3', 3.6, .3, 1.0, .8, 1.0, 1), pane('w4', 0, 2.3, 1.0, .85, 1.1, 2),
        cube('door', -.5, .5, -2.36, -2.3, 0, 2.05, WOOD), cube('step', -.8, .8, -2.9, -2.3, -.3, .05, STONE)] + gable('shed', 3.6, 5.6, -1.4, 1.6, -.3, 1.7, 2.7, WOOD, .2)

def house_b():
    """Two floors, with a light under the roof."""
    return gable('h', -2.6, 2.6, -2.6, 2.6, -.3, 4.7, 7.6) + chimney(1.3, -.6, 6.0, 8.3) + [pane('w1', -1.3, -2.6, .95, .8, 1.15), pane('w2', 1.3, -2.6, 3.0, .8, 1.1), pane('w3', 2.6, 0, 5.2, .7, .85, 1), pane('w4', -2.6, 0, 3.0, .8, 1.1, 3), pane('w5', .4, 2.6, 3.0, .8, 1.1, 2),
        cube('door', .7, 1.7, -2.66, -2.6, 0, 2.1, WOOD)] + gable('wing', -5.4, -2.6, -1.8, 1.9, -.3, 2.3, 4.0)

def house_c():
    """A dark barn. Nobody is there."""
    return gable('barn', -4.6, 4.6, -3.0, 3.0, -.3, 3.0, 6.4, WOOD, .45) + [cube('door', -1.4, 1.4, -3.06, -3.0, 0, 2.7, BARK), cube('loft', -.55, .55, -3.05, -3.0, 3.0 - .2, 2.95, BARK)]

def church():
    o = gable('nave', -7.5, 3.5, -3.4, 3.4, -.3, 5.4, 9.2) + [cube('tower', 3.5, 7.7, -2.1, 2.1, -.3, 12.2, WALL)] + [cube('band', 3.3, 7.9, -2.3, 2.3, 12.0, 12.4, STONE, True)]
    o.append(quads('spire', [(3.4, -2.2, 12.4), (7.8, -2.2, 12.4), (7.8, 2.2, 12.4), (3.4, 2.2, 12.4), (4.3, -1.3, 14.2), (6.9, -1.3, 14.2), (6.9, 1.3, 14.2), (4.3, 1.3, 14.2), (5.6, 0, 21.0)], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 8), (5, 6, 8), (6, 7, 8), (7, 4, 8)], ROOF))
    o += [cube('cross', 5.55, 5.65, -.05, .05, 20.9, 22.2, IRON), cube('arm', 5.2, 6.0, -.05, .05, 21.6, 21.7, IRON, True), turned('clock', (5.6, -2.12, 10.2), [(.8, 0), (.8, .05)], DIAL, 12, (Q, 0, 0), caps=(False, True))]
    for x in (-5.6, -3.0, -.4): o.append(pane(f'n{x}', x, -3.4, 1.9, .75, 2.3))
    return o + [cube(f'bell{y}', 5.0, 6.2, *sorted((y * 2.13, y * 2.08)), 7.3, 9.0, BARK) for y in (-1, 1)]

def street_lamp():
    return [stick('post', (0, 0, -.2), (0, 0, 3.3), .07, .045, IRON, 5), turned('glass', (0, 0, 3.3), [(.10, 0), (.17, .34)], LAMP, 6, caps=(True, True)), turned('hat', (0, 0, 3.64), [(.24, 0), (.05, .16), (.02, .26)], IRON, 6, caps=(True, True))]

def signal():
    """A semaphore, by the line. The arm hangs: the way is clear."""
    o = [stick('mast', (0, 0, -.2), (0, 0, 6.4), .11, .08, IRON, 5), cube('arm', -.05, .0, -1.35, -.05, 5.2, 5.5, LETTER, True), turned('lamp', (0, -.16, 4.7), [(.09, 0), (.09, .22)], LAMP, 6, caps=(True, True)), stick('tip', (0, 0, 6.4), (0, 0, 6.9), .10, .01, IRON, 5)]
    return o + [stick(f'rung{k}', (0, .14, .5 + k * .55), (.3, .14, .5 + k * .55), .015, .015, IRON, 3) for k in range(8)] + [stick(f'side{x}', (x, .14, 0), (x, .14, 4.8), .018, .018, IRON, 3) for x in (0, .3)]

def bridge_truss():
    """A bay of 6 m that stands beside the line. The wide bay keeps it under three a second."""
    a, top_ = 3.0, 4.3; o = [cube('low', -a, a, -.16, .16, -.75, -.25, IRON, True), cube('high', -a, a, -.14, .14, top_ - .3, top_, IRON, True), cube('post', -.13, .13, -.12, .12, -.3, top_, IRON)]
    for s in (-1, 1): o += [stick(f'slope{s}', (0, 0, top_ - .1), (s * a, 0, -.3), .10, .10, IRON, 4), stick(f'back{s}', (0, .06, .1), (s * a, .06, top_ - .3), .045, .045, IRON, 3)]
    return o + [cube(f'plate{x}{z}', x - .3, x + .3, -.17, -.12, z - .28, z + .28, IRON) for x in (0,) for z in (.0, top_ - .3)] + [cube('rail', -a, a, -.2, -.16, .95, 1.02, IRON, True)]

def bridge_deck():
    """6 m of sleepers over the water, 2.6 m wide."""
    return [cube(f's{k}', -2.75 + k * .6, -2.5 + k * .6, -1.3, 1.3, -.17, 0, WOOD, True) for k in range(10)] + [cube(f'beam{y}', -3, 3, y - .14, y + .14, -.75, -.17, IRON, True) for y in (-.72, .72)]


# The station. Platforms are 1.02 m over the ground, and their edge is y=0, towards the train.
EDGE = 1.02
def platform():
    return [cube(f'pier{x}', x - .14, x + .14, -.05, .02, -.3, EDGE - .10, ROOF) for x in (-2, 0, 2)] + [cube('foot', -3, 3, -.05, .02, -.3, .12, ROOF), cube('slab', -3, 3, 0, 7.5, -.3, EDGE - .10, STONE), cube('floor', -3, 3, .40, 7.5, EDGE - .10, EDGE, STONE), cube('lip', -3, 3, -.06, .40, EDGE - .10, EDGE + .004, LETTER, True)]

def canopy():
    """6 m of roof on one iron column, with a pointed valance as every station of the line has."""
    o = [stick('column', (0, 4.2, EDGE), (0, 4.2, EDGE + 3.3), .10, .075, IRON, 8), turned('foot', (0, 4.2, EDGE), [(.20, 0), (.18, .3), (.11, .42)], IRON, 8, caps=(False, False)), turned('head', (0, 4.2, EDGE + 2.9), [(.09, 0), (.19, .25)], IRON, 8, caps=(False, False))]
    for s in (-1, 1):
        o += [stick(f'arm{s}', (0, 4.2, EDGE + 2.6), (0, 4.2 + s * 1.7, EDGE + 3.45), .035, .035, IRON, 4), stick(f'along{s}', (0, 4.2, EDGE + 2.6), (s * 1.3, 4.2, EDGE + 3.3), .03, .03, IRON, 4)]
        ring = [(4.2 + s * (.95 + .22 * math.cos(T * k / 8)), EDGE + 3.28 + .22 * math.sin(T * k / 8)) for k in range(9)]
        o += [stick(f'ring{s}{k}', (0, *ring[k]), (0, *ring[k + 1]), .02, .02, IRON, 3) for k in range(8)]
    z = EDGE + 3.4; y0, y1 = 1.5, 7.2; v = [(x, y, q + h) for h in (0, .1) for x in (-3, 3) for y, q in ((y0, z + .25), (4.2, z), (y1, z + .25))]
    o.append(quads('roof', v, [(6, 7, 10, 9), (7, 8, 11, 10), (3, 4, 1, 0), (4, 5, 2, 1), (0, 6, 9, 3), (5, 11, 8, 2)], ROOF))
    for y in (y0, y1):
        for k in range(12):
            a, b = -3 + k * .5, -2.5 + k * .5; f = [(0, 1, 2, 3, 4)]; o.append(quads(f'v{y}{k}', [(a, y, z + .27), (a, y, z + .04), ((a + b) / 2, y, z - .10), (b, y, z + .04), (b, y, z + .27)], f + [tuple(reversed(f[0]))], LETTER))
    return o

def station_lamp():
    """Hangs from the canopy or from a post of its own."""
    return [stick('chain', (0, 0, 0), (0, 0, -.35), .012, .012, IRON, 3), turned('shade', (0, 0, -.55), [(.30, 0), (.24, .06), (.07, .20)], IRON, 10, caps=(False, True)), turned('globe', (0, 0, -.72), [(.02, 0), (.12, .05), (.14, .14), (.11, .2)], LAMP, 8, caps=(True, False))]

def station_house():
    o = [cube('base', -7.6, 7.6, 9.4, 15.0, -.3, EDGE + .25, STONE)] + gable('hall', -7.5, 7.5, 9.5, 14.9, EDGE, EDGE + 4.0, EDGE + 6.6, over=.5) + gable('front', -2.4, 2.4, 9.2, 12.0, EDGE, EDGE + 4.9, EDGE + 6.4, over=.3) + chimney(-5.0, 12.6, 5.5, 8.6) + chimney(5.2, 12.0, 5.5, 8.4)
    for x in (-6.2, -4.2, 4.2, 6.2): o.append(pane(f'w{x}', x, 9.5, EDGE + .95, 1.0, 1.75))
    o += [pane(f'd{x}', x, 9.2, EDGE + .1, 1.05, 2.5) for x in (-.62, .62)] + [pane('up', 0, 9.2, EDGE + 3.4, 1.1, .95)]
    return o + [cube('board', -2.0, 2.0, 9.12, 9.18, EDGE + 2.75, EDGE + 3.2, SIGN)]

def station_bench():
    return [cube(f'seat{y}', -.95, .95, y, y + .12, EDGE + .43, EDGE + .47, WOOD, True) for y in (-.5, -.35, -.2)] + [cube(f'back{z}', -.95, .95, -.05, -.01, EDGE + z, EDGE + z + .13, WOOD, True) for z in (.62, .82)] + [cube(f'leg{x}', x - .03, x + .03, -.5, 0, EDGE, EDGE + .95, IRON) for x in (-.8, .8)]

def station_trolley():
    """Left loaded for a train that has already gone."""
    e = EDGE; o = [cube('bed', -.9, .9, -.45, .45, e + .42, e + .50, WOOD, True), cube('trunk', -.75, .15, -.38, .36, e + .5, e + 1.02, BARK), cube('case', .22, .78, -.3, .25, e + .5, e + .85, WOOD), cube('hat', -.55, .0, -.25, .2, e + 1.02, e + 1.3, STRAW), stick('handle', (.9, 0, e + .45), (1.45, 0, e + 1.15), .025, .025, IRON, 4)]
    return o + [turned(f'wheel{x}{y}', (x, y, e + .22), [(.22, -.03), (.22, .03)], IRON, 10, (Q, 0, 0)) for x in (-.62, .62) for y in (-.42, .42)]

def station_clock():
    """On a post, and right: it is the one inside the train that has stopped."""
    e = EDGE; o = [stick('post', (0, 0, e), (0, 0, e + 2.75), .08, .06, IRON, 6), turned('foot', (0, 0, e), [(.2, 0), (.1, .35)], IRON, 8, caps=(False, False)), turned('case', (0, .11, e + 3.15), [(.44, 0), (.46, .11), (.44, .22)], IRON, 20, (Q, 0, 0)), stick('tip', (0, 0, e + 3.6), (0, 0, e + 3.85), .05, .01, IRON, 5)]
    for s in (0, 1):
        f = [turned('dial', (0, 0, 0), [(.39, 0), (.002, .004)], DIAL, 20, (Q, 0, 0), caps=(False, False))]
        for k in range(12): a = T * k / 12; f.append(quads(f't{k}', [(math.sin(a) * r + math.cos(a) * w, -.012, math.cos(a) * r - math.sin(a) * w) for r, w in ((.30, -.012), (.30, .012), (.365, .012), (.365, -.012))], [(0, 1, 2, 3)], BARK))
        for a, r, w in ((math.radians(352), .20, .020), (math.radians(204), .30, .013)): f.append(quads(f'h{r}', [(math.sin(a) * q + math.cos(a) * p, -.016, math.cos(a) * q - math.sin(a) * p) for q, p in ((-.05, -w), (-.05, w), (r, w * .5), (r, -w * .5))], [(0, 1, 2, 3)], BARK))
        o.append(group(f'face{s}', f, (0, 0, e + 3.15), (0, 0, s * math.pi))); f[0].location = (0, 0, 0)
        for q in f: q.location.y -= .115
    return o

# Places that are on no map. The game picks one for each station: Landscape.Names is as long as this list.
NAMES = ('ORLAVA', 'VELMOND', 'SANTA BRUMA', 'MIRAVEL', 'KORVINA', 'PONTE SURDA', 'TARNHOLM', 'ALDEBRUK')
def station_name(text):
    """Enamel, as on every line of the time. The letters are those that come with Blender."""
    e = EDGE; c = bpy.data.curves.new('letters', 'FONT'); c.body = text; c.size = .62; c.align_x = 'CENTER'; c.align_y = 'CENTER'; c.resolution_u = 2; c.space_character = 1.12
    t = bpy.data.objects.new('letters', c); bpy.context.scene.collection.objects.link(t); bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(t.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(t); me.materials.clear(); me.materials.append(mat(LETTER))
    w = max(v.co.x for v in me.vertices) + .32; o = bpy.data.objects.new('letters', me); bpy.context.scene.collection.objects.link(o); o.rotation_euler = (Q, 0, 0); o.location = (0, -.062, e + 2.0)
    return [o, cube('board', -w, w, -.05, .05, e + 1.60, e + 2.40, SIGN, True), cube('rimlow', -w - .06, w + .06, -.07, .07, e + 1.54, e + 1.60, LETTER, True), cube('rimhigh', -w - .06, w + .06, -.07, .07, e + 2.40, e + 2.46, LETTER, True)] + [cube(f'rim{s}', *sorted((s * w, s * (w + .06))), -.07, .07, e + 1.6, e + 2.4, LETTER) for s in (-1, 1)] + [stick(f'post{s}', (s * (w - .25), .02, e), (s * (w - .25), .02, e + 2.75), .055, .05, IRON, 5) for s in (-1, 1)]

ALL = dict(tree_pine_a=lambda: pine(3, 8.4, 2.1, 7), tree_pine_b=lambda: pine(8, 10.5, 1.7, 8, 8), tree_bare_a=lambda: bare(4, 7.0), tree_bare_b=lambda: bare(11, 8.2, .48), tree_broad=lambda: broad(40), tree_poplar=poplar, bush=bush, hedge=hedge, fence=fence, haystack=haystack,
    telegraph_pole=telegraph_pole, telegraph_wires=telegraph_wires, house_a=house_a, house_b=house_b, house_c=house_c, church=church, street_lamp=street_lamp, signal=signal, bridge_truss=bridge_truss, bridge_deck=bridge_deck,
    platform=platform, canopy=canopy, station_lamp=station_lamp, station_house=station_house, station_bench=station_bench, station_trolley=station_trolley, station_clock=station_clock)
for i, text in enumerate(NAMES): ALL[f'station_name_{i}'] = lambda text=text: station_name(text)

for name, piece in ALL.items():
    reset()
    export(name, group(name, piece()), 'Outside')
