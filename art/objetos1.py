"""The six items of the first version: cheese, bottle, inkwell, bucket of paint, cuckoo clock and chicken."""
from objetos import *

def cheese():
    """A wedge with its rind, 0.17 wide and thick enough for its holes."""
    a = math.radians(21); side = lambda s: half((-.105, 0, 0), (-math.sin(a), 0, s * math.cos(a)))
    wedge = both(.005, stack([(-.043, .172, .172), (.045, .172, .172)], flat=.008), lambda p: size((p - V(-.105, 0, 0)) * V(1, 0, 1)) - .185, side(1), side(-1), half((-.092, 0, 0), (-1, 0, 0)))
    holes = [ball_(c, r) for c, r in (((.034, .010, .056), .020), ((-.018, -.014, .038), .014), ((.004, .049, .010), .019), ((.050, .050, -.024), .015), ((.030, -.010, -.055), .018), ((-.030, .012, -.034), .013))]
    rind = lambda p: .1775 - size((p - V(-.105, 0, 0)) * V(1, 0, 1))
    return [carve('wedge', cut(.002, wedge, *holes), (-.12, -.06, -.09), (.10, .06, .09), mat('cheese'), 460, .003, [(join(0, *(grow(h, .0005) for h in holes)), mat('cheese_hole'), .012), (rind, mat('cheese_rind'), .1)])]

def bottle():
    """Dark green glass with wine in it, a label and wax on the cork."""
    glass = [(.004, -.118), (.030, -.130), (.039, -.126), (.041, -.116), (.041, .048), (.038, .068), (.026, .092), (.0165, .108), (.0150, .118), (.0148, .160)]
    o = [turn('glass', (0, 0, 0), glass, 'glass_bottle', 14), turn('wine', (0, 0, 0), [(.0365, -.120), (.0375, .046), (.034, .066), (.020, .092)], 'velvet', 12),
         turn('lip', (0, 0, 0), [(.0150, .138), (.0195, .140), (.0195, .149), (.0155, .151)], 'cheese_rind', 10), turn('wax', (0, 0, 0), [(.0160, .128), (.0178, .150), (.0172, .167), (.010, .171)], 'cheese_rind', 10)]
    o.append(ring('label', (0, 0, 0), [(.0416, -.085), (.0416, .012)], 'label', 22)); o += [ring(f'line{y}', (0, 0, 0), [(.0419, y), (.0419, y + .004)], 'velvet', 22) for y in (-.080, .003)]
    for y, w, h in ((-.012, .026, .008), (-.026, .019, .004), (-.066, .022, .003), (-.073, .016, .003)):
        o.append(mesh(f'word{y}', [(.0420 * math.sin(a), y + dy, .0420 * math.cos(a)) for dy in (0, h) for a in (w / .042 * t for t in (-1, -.33, .33, 1))], [(k, k + 1, 5 + k, 4 + k) for k in range(3)], [mat('paint_black')]))
    # An anchor instead of a castle: this one came by sea.
    o.append(mesh('sign', [(.0421 * math.sin(x / .042), y, .0421 * math.cos(x / .042)) for x, y in ((-.0015, -.036), (.0015, -.036), (.0015, -.054), (.010, -.049), (.007, -.0575), (0, -.061), (-.007, -.0575), (-.010, -.049), (-.0015, -.054))], [tuple(range(8, -1, -1))], [mat('paint_black')], bend=80))
    return o

def inkwell():
    """A square block of glass with a round well, a brass lid that stands open, and the pen still in it."""
    o = [box('glass', P(0, -.012, 0), (.084, .084, .046), mat('glass_ink'), .009, taper=.90, segs=2), turn('well', (0, 0, 0), [(.024, -.028), (.026, .0125), (.0265, .013)], 'stain_ink', 16),
         turn('neck', (0, 0, 0), [(.030, .009), (.030, .018), (.0265, .0215), (.0245, .0215), (.0235, .012)], 'brass', 14), turn('ink', (0, 0, 0), [(.0235, .013), (.0235, .0165)], 'stain_ink', 16),
         turn('lid', (0, .047, -.0385), [(.030, 0), (.0305, .006), (.024, .013), (.007, .017), (.0065, .021), (.009, .026), (.006, .031), (.001, .032)], 'brass', 14, 'front', tilt=(155, 0, 0)), turn('hinge', (-.012, .020, -.031), [(.0045, 0), (.0045, .024)], 'brass', 8, 'left')]
    def vane(u, v):
        """A goose feather that leans back and to the side."""
        t = 1 - v; w = .019 * math.sin(math.pi * min(t * .93 + .10, 1)) ** .6 * (2 * u - 1); lean = .030 * t + .055 * t * t
        return .008 + lean + w * .92, .058 + .124 * t - w * .42, -.002 + .006 * math.sin(math.pi * u) - .015 * t
    o += [rope('quill', [(.004, .010, .004), (.013, .062, -.002), (.050, .135, -.011), (.092, .182, -.019)], .0021, 'paint_cream', 4), sheet('vane', vane, 4, 7, mat('plumage'), thick=.0012)]
    # A run over the edge: it is a dirty thing, and says so.
    run = join(.004, rod((.012, .022, .018), (.017, .006, .042), .007, .006), rod((.017, .006, .042), (.018, -.022, .0445), .0055, .0062))
    return o + [carve('run', run, (0, -.035, .005), (.035, .035, .058), mat('stain_ink'), 110, .0022)]

def bucket():
    """0.32 across and 0.47 high with its handle up. The paint went over the rim more than once."""
    low, high, r0, r1 = -.165, .125, .108, .152; wide = lambda y: r0 + (r1 - r0) * (y - low) / (high - low)
    o = [ring('wall', (0, 0, 0), [(.001, low + .012), (r0 - .006, low + .012), (r0 - .003, low), (r0 + .003, low), (r0 + .004, low + .012), (wide(-.075), -.075), (wide(-.069) + .005, -.069), (wide(-.063), -.063), (wide(.045), .045), (wide(.051) + .005, .051), (wide(.057), .057),
              (r1, high), (r1 + .007, high + .002), (r1 + .007, high + .009), (r1, high + .011), (r1 - .004, high + .004), (wide(.08) - .004, .08)], 'zinc', 20), turn('paint', (0, 0, 0), [(.135, .070), (.143, .089), (.10, .091), (.03, .0885)], 'paint_wet', 16)]
    # Where each run ends, by the angle around the bucket from the front.
    runs = ((-.10, -.095, .20), (.30, .000, .17), (.62, .055, .12), (-.52, .025, .15), (-.95, .070, .15), (1.9, -.03, .22), (2.35, .06, .15), (-2.6, .02, .20), (-1.8, .075, .12))
    def end(p):
        a = np.arctan2(p[..., 0], p[..., 2]); y = np.full(a.shape, .128, np.float32)
        for at, to, half_ in runs: d = np.abs((a - at + np.pi) % (2 * np.pi) - np.pi) / half_; y = np.minimum(y, to + (.140 - to) * np.clip(d, 0, 1) ** 3.5)
        return y
    skin = stack([(low, r0, r0), (high + .010, r1 + .004, r1 + .004)], flat=0)
    coat = both(.003, grow(skin, .0065), lambda p: (end(p) - p[..., 1]) * .55, half((0, high + .0145, 0), (0, 1, 0)), lambda p: -(size(p * V(1, 0, 1)) - r1 + .010))
    o.append(carve('coat', coat, (-.17, -.12, -.17), (.17, .15, .17), mat('paint_wet'), 480, .004))
    arc = [(math.cos(a) * .163, .100 + math.sin(a) * .205, .004 * math.sin(3 * a)) for a in (math.pi * k / 8 for k in range(9))]
    o += [rope('handle', arc, .0062, 'iron', 3), turn('grip', (-.052, .3045, 0), [(.010, 0), (.0165, .008), (.0165, .096), (.010, .104)], 'wood_light', 10, 'left')]
    for s in (-1, 1): o += [turn(f'ear{s}', (s * .150 - .006, .098, 0), [(.026, 0), (.026, .012), (.014, .017)], 'iron', 10, 'left' if s > 0 else 'left')]
    # The brush says paint, and not water, from far away.
    a, b = Vector((.045, .075, .02)), Vector((.118, .250, .058)); d = (b - a).normalized()
    o += [limb('brush', P(*a), P(*b), .0125, .0165, mat('wood_light'), 8), limb('ferrule', P(*(a - d * .01)), P(*(a + d * .045)), .021, .019, mat('brass'), 8, False)]
    return o

def clock():
    """0.34 wide under the eaves and 0.52 high with its cones, from the Black Forest. Parts: pendulum, and the door with the bird."""
    case = [(-.112, -.105), (.112, -.105), (.112, .100), (0, .1985), (-.112, .100)]
    o = [plate('case', case, .058, -.070, 'wood_walnut'), brick3('sill', (0, -.108, -.002), (.262, .024, .158), 'wood_dark', .007), brick3('sill2', (0, -.126, -.004), (.226, .014, .138), 'wood_walnut', .005)]
    for s in (-1, 1):
        o += [brick3(f'roof{s}', (s * .0865, .1400, .004), (.232, .024, .190), 'wood_dark', .007, tip=-s * 41), brick3(f'pillar{s}', (s * .100, -.012, .060), (.022, .180, .016), 'wood_worn_dark', .006)]
        # Shingles, thick enough to break the line of the roof.
        o += [brick3(f'shingle{s}{k}', (s * (.030 + .052 * k + .010), .1955 - .0452 * k + .006, .004), (.056, .014, .196), 'wood_walnut', .004, tip=-s * 35) for k in range(3)]
    leaf = lambda c, r, t: egg(c, r, E(0, 0, t)); crest = join(.006, leaf((0, .215, .088), (.017, .040, .012), 0), leaf((.030, .196, .088), (.015, .036, .011), -52), leaf((-.030, .196, .088), (.015, .036, .011), 52), ball_((0, .190, .092), .016))
    crest = lambda p, f=crest: f(p) + .0018 * np.cos(p[..., 1] * 420 - np.abs(p[..., 0]) * 420); o.append(carve('crest', crest, (-.075, .165, .065), (.075, .262, .112), mat('wood_light'), 230, .003))
    dial = (0, .002, .058); o += [turn('rim', dial, [(.086, 0), (.086, .010), (.079, .017), (.073, .015), (.071, .008)], 'wood_light', 26, 'front'), turn('dial', dial, [(.073, 0), (.073, .0095)], 'dial', 26, 'front')]
    for k in range(12):
        a = math.pi / 6 * k; long_ = .017 if k % 3 == 0 else .010; r = .0615; o.append(brick3(f'hour{k}', (math.sin(a) * r, .002 + math.cos(a) * r, .0683), (.0062 if k % 3 == 0 else .0042, long_, .0016), 'paint_black', 0, tip=-30 * k))
    # Twenty-five to four, which has the long hand away from the short one.
    for name, a, L, w, z in (('hour', 107, .037, .0095, .0705), ('minute', 210, .056, .0068, .0725)):
        q = math.radians(a); at = lambda t, s: (math.sin(q) * t + math.cos(q) * s, .002 + math.cos(q) * t - math.sin(q) * s); o.append(plate(name, [at(-.010, -w * .4), at(-.010, w * .4), at(L * .62, w * .35), at(L * .72, w * .9), at(L, 0), at(L * .72, -w * .9), at(L * .62, -w * .35)], z, z - .002, 'paint_black'))
    o.append(turn('pin', (0, .002, .066), [(.0068, 0), (.0068, .0075), (.003, .0095)], 'brass', 8, 'front'))
    # A dark hole, and in front of it the door. The bird sits on the door, and comes out with it.
    o.append(plate('hole', [(-.0240, .093), (.0240, .093), (.0240, .130), (.012, .1440), (-.012, .1440), (-.0240, .130)], .0595, .0570, 'void'))
    door = [plate('leaf', [(-.0255, .092), (.0255, .092), (.0255, .130), (.013, .1455), (-.013, .1455), (-.0255, .130)], .0675, .0610, 'paint_bordeaux'), turn('knob', (-.017, .116, .067), [(.0035, 0), (.004, .004)], 'brass', 6, 'front')]
    o.append(moves('door', door, (.0255, .118, .061)))
    bird = [carve('cuckoo', join(.006, egg((0, .113, .030), (.012, .0125, .021), E(-14)), ball_((0, .126, .043), .0098)), (-.02, .095, .0), (.02, .14, .06), mat('paint_ochre'), 90, .0025), turn('bill', (0, .1255, .051), [(.0038, 0), (.0005, .012)], 'paint_red', 6, 'front')]
    o.append(moves('bird', bird, (0, .113, .030)))
    swing = [brick3('rod', (0, -.150, -.036), (.0055, .110, .004), 'wood_light', 0), carve('bob', both(.002, join(.004, egg((0, -.222, -.036), (.028, .034, .02)), egg((0, -.190, -.036), (.012, .022, .02))), brick((0, -.21, -.036), (.05, .06, .0055), .003)), (-.04, -.265, -.05), (.04, -.165, -.02), mat('brass'), 130, .0035)]
    o.append(moves('pendulum', swing, (0, -.095, -.036)))
    for s, drop in ((-1, 0), (1, .030)):
        x, top = s * .066, -.178 - drop; o.append(rope(f'chain{s}', [(x, -.120, .012), (x, top + .01, .012)], .0042, 'brass', 1))
        cone = stack([(top - .098, .006, .006), (top - .082, .020, .020), (top - .052, .0275, .0275), (top - .022, .022, .022), (top, .009, .009)], flat=.003); at = V(x, 0, .012)
        scales = lambda p, f=cone, at=at, y=top: f(p - at) - .0036 * np.cos((p[..., 1] - y) * 2 * math.pi / .0165) - .0022 * np.cos(6 * np.arctan2(p[..., 0] - at[0], p[..., 2] - at[2]))
        o.append(carve(f'cone{s}', scales, (x - .04, top - .110, -.03), (x + .04, top + .012, .055), mat('iron_warm'), 200, .003))
    return o

def chicken():
    """0.42 from beak to tail. It is held across, so that its whole outline shows, and its tail is lighter than any coat. Parts: head, and legs, which the game hides where it sits."""
    white, dark = mat('plumage'), mat('feather_rust')
    body = join(.05, egg((.012, -.005, 0), (.120, .098, .092), E(0, 0, 8)), egg((.085, .022, 0), (.070, .080, .074)), egg((-.095, .045, 0), (.060, .050, .048), E(0, 0, -35)), egg((-.025, -.060, 0), (.070, .055, .068)))
    # Rows of feathers, only as deep as a knife goes.
    body = lambda p, f=body: f(p) - .0022 * np.cos(p[..., 0] * 175 + 2.2 * np.cos(p[..., 1] * 130) + 2.2 * np.cos(p[..., 2] * 130))
    o = [carve('body', body, (-.18, -.14, -.12), (.18, .13, .12), white, 620, .0045)]
    for s in (-1, 1):
        wing = join(.012, egg((.010, .008, s * .082), (.082, .055, .022), E(0, 0, 14)), *(rod((.010, .012 - .020 * k, s * .086), (-.118 + .018 * k, .040 - .032 * k, s * .068), .017, .0085) for k in range(4)))
        tips = lambda p, s=s: p[..., 0] + .052 + .012 * np.cos(p[..., 1] * 200) + (p[..., 1] * .3)
        o.append(carve(f'wing{s}', both(.004, wing, lambda p, s=s: np.abs(p[..., 2] - s * .078) - .027), (-.15, -.10, s * .08 - .035), (.12, .09, s * .08 + .035), white, 140, .004, [(tips, dark, .09)]))
    # The tail is a fan of six, and half of the outline.
    fan = [line([(-.095, .055, z * .5), (-.105 - .055 * math.cos(math.radians(a)), .062 + L * .62 * math.sin(math.radians(a)), z), (-.108 - .104 * math.cos(math.radians(a)), .062 + L * math.sin(math.radians(a)), z * 1.5)], [.016, .021, .011], .008) for a, L, z in ((24, .085, .008), (42, .120, -.008), (58, .142, .006), (74, .146, -.005), (92, .128, .002))]
    curl = line([(-.105, .070, .004), (-.146, .172, .004), (-.186, .190, .006), (-.213, .152, .006)], [.018, .018, .016, .007], .010)
    o.append(carve('tail', both(.004, join(.006, *fan, curl), lambda p: np.abs(p[..., 2]) - .024), (-.24, .02, -.04), (-.06, .225, .04), dark, 260, .004))
    # A hackle of flames, a face with an opinion, and a comb of five points.
    neck = join(.022, egg((.108, .058, 0), (.056, .052, .054)), rod((.112, .080, 0), (.136, .168, 0), .044, .029), egg((.142, .190, 0), (.036, .034, .029))); a = lambda p: np.arctan2(p[..., 2], p[..., 0] - .12)
    neck = lambda p, f=neck: f(p) - .0024 * np.cos(9 * a(p)) * np.clip((.16 - p[..., 1]) / .08, 0, 1)
    flames = lambda p: np.maximum(p[..., 1] - .148 + .010 * np.cos(9 * a(p)), .062 + .020 * np.cos(9 * a(p)) - p[..., 1])
    cheek = twin_z(egg((.158, .190, .024), (.021, .019, .013))); head = [carve('neck', neck, (.03, .0, -.08), (.20, .24, .08), white, 230, .0035, [(flames, dark, .03), (cheek, mat('paint_red'), .010)])]
    comb = join(.005, rod((.118, .222, 0), (.168, .216, 0), .010, .008), *(rod((x, .218, 0), (x - .004 + dx, y, 0), .0095, .0055) for x, y, dx in ((.108, .236, -.012), (.124, .250, -.006), (.141, .254, 0), (.156, .246, .004), (.170, .232, .006))))
    head += [carve('comb', both(.002, comb, lambda p: np.abs(p[..., 2]) - .008), (.08, .20, -.02), (.19, .27, .02), mat('paint_red'), 150, .003), carve('beak', join(.002, rod((.166, .184, 0), (.200, .172, 0), .0125, .002), rod((.166, .176, 0), (.190, .168, 0), .009, .002)), (.155, .16, -.02), (.21, .20, .02), mat('paint_ochre'), 60, .003)]
    head += [ball3(f'wattle{s}', (.166, .152, s * .008), .012, 'paint_red', (.75, 1.6, .55), 8, 4) for s in (-1, 1)]
    for s in (-1, 1): head += [ball3(f'eye{s}', (.158, .194, s * .0305), .0088, 'paint_ochre', (1, 1, .55), 10, 4), ball3(f'pupil{s}', (.160, .194, s * .0345), .0052, 'satin', (1, 1, .5), 8, 4), brick3(f'lid{s}', (.1575, .2020, s * .0335), (.022, .0055, .008), 'plumage', .002, tip=-16)]
    o.append(moves('head', head, (.105, .070, 0)))
    legs = []
    for s in (-1, 1):
        x = -.010 - .012 * s; legs += [limb(f'thigh{s}', P(x, -.070, s * .040), P(x + .006, -.118, s * .042), .032, .015, white, 8), rope(f'leg{s}', [(x + .006, -.115, s * .042), (x + .004, -.150, s * .043)], .0075, 'paint_ochre', 1, 0)]
        legs += [rope(f'toe{s}{k}', [(x + .004, -.148, s * .043), (x + .024 * c, -.160, s * .043 + .016 * d), (x + .030 * c, -.176, s * .043 + .018 * d)], .0052, 'paint_ochre', 1, 0) for k, (c, d) in enumerate(((1, 0), (.7, .9), (.7, -.9)))]
    for q in legs: q['fine'] = False
    o.append(moves('legs', legs, (0, -.10, 0)))
    return o

def twin_z(f):
    def g(p): q = p.copy(); q[..., 2] = np.abs(q[..., 2]); return f(q)
    return g

for item in (cheese, bottle, inkwell, bucket, clock, chicken):
    reset()
    export(item.__name__, make(item.__name__, item()), 'Items')
