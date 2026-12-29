"""The other six: alarm clock, fish in a newspaper, frog in a jar, sack of coal, ham and the bust of a minister."""
from objetos import *

def alarm():
    """Two brass bells and a hammer between them. Parts: hammer, and the bells that shake with it."""
    o = [turn('case', (0, 0, -.026), [(.046, 0), (.056, .006), (.058, .020), (.058, .040), (.060, .044), (.060, .048), (.055, .050)], 'paint_green', 20, 'front'), turn('back', (0, 0, -.026), [(.020, -.004), (.040, -.002), (.046, .002)], 'brass', 12, 'front'),
         ring('rim', (0, 0, .026), [(.0605, -.004), (.0620, .002), (.0585, .007), (.0520, .0055), (.0505, .002)], 'brass', 20, 'front'), turn('dial', (0, 0, .0245), [(.0525, 0), (.0525, .0032)], 'dial', 20, 'front')]
    for k in range(12): a = math.pi / 6 * k; r = .0425; o.append(brick3(f'hour{k}', (math.sin(a) * r, math.cos(a) * r, .0280), (.0052 if k % 3 == 0 else .0034, .012 if k % 3 == 0 else .007, .0012), 'paint_black', 0, tip=-30 * k))
    for name, a, L, w, z in (('hour', -52, .025, .0072, .0300), ('minute', 62, .038, .0052, .0315)):
        q = math.radians(a); at = lambda t, s: (math.sin(q) * t + math.cos(q) * s, math.cos(q) * t - math.sin(q) * s); o.append(plate(name, [at(-.007, -w / 2), at(-.007, w / 2), at(L * .7, w * .6), at(L, 0), at(L * .7, -w * .6)], z, z - .0014, 'paint_black'))
    o.append(turn('pin', (0, 0, .0285), [(.0048, 0), (.0048, .0045), (.002, .0058)], 'brass', 8, 'front'))
    bells = []
    for s in (-1, 1):
        o += [limb(f'foot{s}', P(s * .030, -.045, .0), P(s * .047, -.079, .004), .0072, .0088, mat('brass'), 8), limb(f'stem{s}', P(s * .022, .050, .002), P(s * .033, .072, .002), .0045, .0045, mat('brass'), 8, False)]
        bells.append(turn(f'bell{s}', (s * .0325, .0665, .002), [(.0335, 0), (.0345, .003), (.0325, .012), (.0250, .021), (.0130, .0265), (.0045, .0275), (.0050, .0315), (.0035, .034)], 'brass', 14, tilt=(0, s * 24, 0)))
    o.append(moves('bells', bells, (0, .062, .002)))
    o.append(moves('hammer', [limb('rod', P(0, .050, .002), P(0, .093, .002), .0028, .0028, mat('iron'), 6, False), turn('head', (-.009, .094, .002), [(.0062, 0), (.0068, .003), (.0068, .015), (.0062, .018)], 'iron', 10, 'left')], (0, .050, .002)))
    o.append(rope('handle', [(-.030, .098, .002), (-.024, .117, .002), (0, .124, .002), (.024, .117, .002), (.030, .098, .002)], .0034, 'brass', 2))
    return o

def fish():
    """A mackerel that was too long for its newspaper: the tail stays out at one end, and a stare at the other."""
    f = join(.010, egg((-.012, 0, 0), (.115, .036, .026)), egg((-.092, -.001, 0), (.052, .028, .022))); f = join(.008, f, rod((.080, .002, 0), (.122, .004, 0), .015, .010))
    tail = join(.004, line([(.112, .004, 0), (.134, .024, 0), (.158, .046, 0)], [.010, .011, .003]), line([(.112, .004, 0), (.134, -.014, 0), (.152, -.034, 0)], [.010, .010, .003]))
    body = join(.006, f, both(.002, tail, lambda p: np.abs(p[..., 2]) - .0055)); body = cut(.002, body, rod((-.150, -.008, 0), (-.122, -.011, 0), .0035, .0015))
    back = lambda p: .006 + .007 * np.cos(p[..., 0] * 210) - p[..., 1]; gill = lambda p: np.abs(size((p - V(-.052, .0, 0)) * V(1, .8, 0)) - .046) - .0022 + 1 * (p[..., 0] > -.075)
    o = [carve('mackerel', body, (-.16, -.05, -.04), (.17, .06, .04), mat('fish'), 330, .003, [(back, mat('fish_back'), .05), (gill, mat('fish_back'), .03)])]
    for s in (-1, 1): o += [ball3(f'eye{s}', (-.112, .008, s * .0165), .0085, 'paint_white', (1, 1, .5), 10, 4), ball3(f'pupil{s}', (-.112, .008, s * .0195), .0050, 'satin', (1, 1, .5), 8, 4)]
    # The paper goes around once and a half, with a corner that stands up.
    wide = lambda x: (.044 - 9 * max(0, abs(x) - .02) ** 2.0 * (1.1 if x > 0 else .4), .036 - 7 * max(0, abs(x) - .02) ** 2.0 * (1.0 if x > 0 else .4))
    def paper(u, v):
        x = mix_(-.066, .090, u) + .010 * math.sin(v * 9 + 1) * (abs(u - .5) * 2) ** 3; a = math.radians(mix_(250, -130, v)); ry, rz = wide(x); k = 1 + .10 * v + .035 * math.cos(u * 17 + v * 5) * (v > .1); lift = .016 * max(0, v - .86) / .14
        return x, math.sin(a) * (ry * k + lift), math.cos(a) * (rz * k + lift)
    o.append(sheet('paper', paper, 5, 14, mat('newsprint'), thick=.0022))
    for x in (-.030, .046):
        ry, rz = wide(x); o.append(rope(f'string{x}', [(x + .002 * math.sin(3 * a), math.sin(a) * (ry * 1.13 + .002), math.cos(a) * (rz * 1.13 + .002)) for a in (2 * math.pi * k / 8 for k in range(9))], .0021, 'burlap', 1))
    o += [rope('along', [(-.030, .040, .024), (.008, .043, .028), (.046, .038, .024)], .0021, 'burlap', 2), rope('bow1', [(.004, .046, .030), (-.010, .060, .034), (-.020, .052, .040), (.004, .046, .031)], .0019, 'burlap', 2), rope('bow2', [(.004, .046, .030), (.020, .060, .032), (.028, .050, .040), (.004, .046, .031)], .0019, 'burlap', 2)]
    return o

def frog():
    """A frog that has seen better ponds. Part: frog."""
    glass = [(.044, -.074), (.050, -.071), (.052, -.064), (.052, .040), (.048, .054), (.041, .062), (.041, .068)]
    o = [turn('glass', (0, 0, 0), glass, 'glass_jar', 16), ring('foot', (0, 0, 0), [(.036, -.0735), (.046, -.0735), (.0505, -.0705)], 'glass_jar', 16), turn('water', (0, 0, 0), [(.048, -.070), (.050, -.064), (.050, -.046)], 'pond', 16), turn('stone', (.004, -.066, -.004), [(.030, 0), (.036, .008), (.030, .019), (.012, .023)], 'paint_slate_dark', 10, scale=(1, .85, 1))]
    # A cloth over the mouth of the jar, tied with string, with holes for the air.
    n = 22; X = [(0, .076, 0)]; F = []
    for r, y, wave in ((.028, .0755, 0), (.041, .0725, 0), (.0440, .064, .0004), (.0455, .056, .001), (.054, .046, .0040), (.060, .037, .0065)): X += [((r + wave * math.cos(a * 9)) * math.sin(a), y + wave * .5 * math.sin(a * 5), (r + wave * math.cos(a * 9)) * math.cos(a)) for a in (2 * math.pi * k / n for k in range(n))]
    F += [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)] + [(1 + j * n + k, 1 + (j + 1) * n + k, 1 + (j + 1) * n + (k + 1) % n, 1 + j * n + (k + 1) % n) for j in range(5) for k in range(n)]
    m = len(X); F += [tuple(reversed([m - n + k for k in range(n)]))]; o.append(mesh('cover', X, F, [mat('cloth_cover')], bend=75))
    o.append(turn('string', (0, .0555, 0), [(.0455, 0), (.0480, .0015), (.0480, .0040), (.0455, .0055)], 'burlap', 12)); o += [rope('end1', [(.010, .058, .047), (.018, .046, .056), (.016, .030, .060)], .0016, 'burlap', 2), rope('end2', [(.008, .058, .047), (.004, .044, .056), (.007, .034, .060)], .0016, 'burlap', 2)]
    o += [brick3(f'hole{k}', (x, .0762, z), (.0055, .0008, .0055), 'void', 0) for k, (x, z) in enumerate(((.012, .006), (-.010, .010), (.002, -.012)))]
    y = -.045; body = join(.012, egg((0, y + .018, -.006), (.024, .019, .027), E(-32)), egg((0, y + .033, .010), (.0225, .0135, .019), E(-8)), *(ball_((s * .0135, y + .0465, .006), .0088) for s in (-1, 1)))
    legs = join(.005, *(line([(s * .015, y + .010, -.014), (s * .033, y + .016, -.002), (s * .024, y + .002, -.012), (s * .034, y + .0005, .012)], [.0095, .0080, .0055, .0042], .004) for s in (-1, 1)), *(line([(s * .014, y + .020, .012), (s * .022, y + .010, .018), (s * .020, y + .001, .025)], [.0062, .0046, .0050], .003) for s in (-1, 1)))
    belly = lambda p: np.maximum(p[..., 1] - (y + .030) + .25 * (p[..., 2] - .01), .004 - p[..., 2]); mouth = lambda p: np.maximum(np.abs(p[..., 1] - (y + .0305) + 9 * p[..., 0] ** 2) - .0009, .012 - p[..., 2])
    f = [carve('green', join(.005, body, legs), (-.045, y - .008, -.045), (.045, y + .065, .042), mat('frog'), 430, .0025, [(belly, mat('frog_belly'), .03), (mouth, mat('satin'), .014)])]
    for s in (-1, 1): f += [ball3(f'eye{s}', (s * .0160, y + .0480, .0110), .0078, 'paint_ochre', (1, 1, 1), 10, 5), ball3(f'pupil{s}', (s * .0172, y + .0480, .0178), .0040, 'satin', (1.4, .75, .5), 8, 4)]
    o.append(moves('frog', f, (0, y, 0))); return o

def coal():
    """Crooked and heavy, 0.36 wide and 0.52 high, with two ears over the knot and a hole that gives it away."""
    lean = lambda y: .026 * math.sin((y + .22) * 5.5)
    keys = [(-.225, .115, .092, 0, lean(-.225) - .012), (-.200, .152, .120, .004, lean(-.2) - .008), (-.120, .174, .136, .008, lean(-.12)), (-.020, .160, .126, .006, lean(-.02)), (.070, .125, .100, 0, lean(.07)), (.130, .070, .060, -.004, lean(.13)), (.158, .036, .034, -.004, lean(.158)), (.176, .034, .032, -.004, lean(.176)), (.205, .055, .040, -.004, lean(.205))]
    lumps = [((.075, -.165, .075), .062), ((-.085, -.150, .070), .060), ((.0, -.080, .095), .058), ((.105, -.060, .045), .060), ((-.095, -.035, .050), .062), ((.040, .015, .060), .055), ((-.060, -.190, -.050), .060), ((.080, -.130, -.070), .062), ((-.050, -.060, -.085), .060)]
    sack = join(.030, stack(keys, flat=.02), *(ball_(c, r) for c, r in lumps)); x0 = lean(.19)
    ears = join(.008, *(line([(x0, .178, -.004), (x0 + s * .040, .218, -.002), (x0 + s * (.074 if s > 0 else .060), .262 if s > 0 else .240, .006)], [.026, .024, .010], .01) for s in (-1, 1)))
    creases = lambda p: .0050 * np.cos(9 * np.arctan2(p[..., 0] - .012, p[..., 2])) * np.clip(1 - np.abs(p[..., 1] - .150) / .085, 0, 1)
    whole = join(.012, sack, ears); whole = lambda p, f=whole: f(p) - creases(p); tear = egg((.050, -.062, .135), (.056, .038, .06), E(0, 0, -24)); hole = cut(.004, whole, tear)
    dust = lambda p: size((p - V(.056, -.115, .14)) * V(1, .60, .5)) - .068 - .010 * np.cos(p[..., 0] * 120) * np.cos(p[..., 1] * 90)
    o = [carve('sack', hole, (-.22, -.25, -.18), (.24, .30, .20), mat('burlap'), 780, .0055, [(both(0, dust, lambda p: .02 - p[..., 2]), mat('burlap_dirty'), .05), (grow(tear, .001), mat('coal'), .03)])]
    r = random.Random(4)
    def lump(name, at, big):
        c = Vector(at); X = []; k = 3
        for y, n, q in ((-.8, 4, .55), (-.1, 5, 1), (.7, 4, .62)): X += [c + Vector((math.cos(2 * math.pi * i / n + y) * q, y, math.sin(2 * math.pi * i / n + y) * q)) * big * r.uniform(.82, 1.12) for i in range(n)]
        me = bpy.data.meshes.new(name); b = bmesh.new(); [b.verts.new((v.x, -v.z, v.y)) for v in X]; bmesh.ops.convex_hull(b, input=b.verts); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(me); b.free()
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); me.materials.append(mat('coal')); return ob
    o += [lump(f'lump{k}', at, big) for k, (at, big) in enumerate((((.050, -.064, .118), .031), ((.082, -.072, .112), .025), ((.020, -.060, .122), .024), ((.058, -.034, .112), .022), ((.040, -.092, .124), .022), ((.070, -.098, .118), .018)))]
    cord = [(x0 - .012 + .042 * math.sin(a), .166 + .004 * math.sin(2 * a), -.004 + .040 * math.cos(a)) for a in (2 * math.pi * k / 10 for k in range(11))]
    return o + [rope('cord', cord, .0070, 'leather_dark', 2), rope('cord2', [(x, y - .011, z) for x, y, z in cord], .0062, 'leather_dark', 2), rope('loose', [(x0 - .014, .164, .036), (x0 - .030, .130, .066), (x0 - .024, .085, .088)], .0055, 'leather_dark', 3)]

def ham():
    """The leg of a pig that ate well, hung by the foot: 0.28 wide and 0.54 high, and the cut looks to the front."""
    meat = join(.045, egg((-.010, -.085, 0), (.128, .125, .066), E(0, 0, 10)), egg((.030, .015, -.002), (.082, .100, .056), E(0, 0, -20)), rod((.040, .070, 0), (.052, .180, 0), .046, .027)); meat = join(.016, meat, rod((.052, .180, 0), (.054, .245, 0), .024, .023))
    face = half((-.018, -.095, .044), (-.10, -.10, 1)); leg = both(.010, meat, face); oval = lambda k: lambda p: np.maximum(size((p - V(-.022, -.100, .05)) @ np.array(E(0, 0, 10), np.float32) * V(1 / .110, 1 / .104, 0)) - k + .03 * np.cos(3 * np.arctan2(p[..., 1] + .10, p[..., 0])), .025 - p[..., 2])
    seam = lambda p: np.maximum(np.abs(np.abs(p[..., 0] + .020 + .3 * (p[..., 1] + .1)) - .030 * np.clip(1 - np.abs(p[..., 1] + .10) / .09, 0, 1)) - .0030, oval(.80)(p) * .05)
    spot_ = lambda k: lambda p: np.maximum(size((p - V(.010, -.052, 0)) * V(1, 1, 0)) - k, .02 - p[..., 2]); foot = lambda p: .204 - p[..., 1]; o = [carve('leg', leg, (-.17, -.24, -.10), (.15, .28, .10), mat('ham_skin'), 560, .005, [(oval(.98), mat('ham_fat'), .03), (oval(.80), mat('ham_meat'), .03), (seam, mat('ham_fat'), .03), (spot_(.021), mat('paint_white'), .012), (spot_(.010), mat('ham_meat'), .012), (foot, mat('ham_fat'), .04)])]
    toes = join(.003, *(both(.003, rod((.054 + s * .013, .240, .002), (.057 + s * .017, .288, .012), .0155, .0095), lambda p, s=s: s * (.0545 - p[..., 0]) + .0012) for s in (-1, 1)))
    o.append(carve('hoof', toes, (.01, .21, -.03), (.10, .31, .04), mat('hair_dark'), 150, .003)); y = .190
    o += [rope(f'cord{k}', [(.0525 + .0275 * math.sin(a), y + k * .010 + .002 * math.sin(a), .0275 * math.cos(a)) for a in (2 * math.pi * i / 8 for i in range(9))], .0055, 'paint_red', 1) for k in (0, 1)]
    # The seal of the smokehouse, on a string.
    o += [rope('string', [(.050, .188, .029), (.030, .160, .046), (.020, .135, .054)], .0025, 'paint_red', 3), turn('tag', (.018, .114, .0535), [(.022, 0), (.022, .004)], 'paint_cream', 14, 'front'), turn('stamp', (.018, .114, .0565), [(.013, 0), (.013, .0025)], 'paint_red', 12, 'front')]
    for q in o: q.location = Vector(q.location) * 1.05; q.scale = Vector(q.scale) * 1.05
    return o

def bust():
    """His Excellency, the Minister of Something, who never lived. All of him is chin, whiskers and medals. 0.34 wide and 0.48 high."""
    m = mat('marble'); top = .016
    skull = join(.022, egg((0, .165 + top, .000), (.056, .062, .062)), egg((0, .105 + top, .012), (.062, .046, .054)), egg((0, .074 + top, .026), (.044, .024, .036)))
    skull = cut(.008, skull, twin(egg((.026, .150 + top, .062), (.019, .014, .016))), egg((0, .084 + top, .068), (.007, .010, .008)))
    skull = join(.006, skull, twin(ball_((.0245, .150 + top, .043), .0135)), line([(0, .158 + top, .056), (0, .136 + top, .080), (0, .124 + top, .078)], [.0085, .0125, .0135]), twin(rod((.010, .173 + top, .058), (.045, .180 + top, .038), .0085, .0055)), twin(egg((.058, .140 + top, -.004), (.010, .019, .013), E(0, -20))))
    whisker = twin(line([(.010, .116 + top, .072), (.034, .108 + top, .070), (.062, .112 + top, .050), (.084, .136 + top, .034), (.086, .158 + top, .032)], [.0100, .0130, .0125, .0095, .0045], .006)); side = twin(join(.010, egg((.060, .108 + top, .012), (.018, .040, .028)), egg((.060, .150 + top, -.016), (.018, .032, .034)), egg((.036, .150 + top, -.046), (.034, .046, .022))))
    curl = line([(-.034, .206 + top, .014), (-.008, .229 + top, .030), (.018, .224 + top, .048), (.018, .205 + top, .056)], [.008, .013, .013, .007], .006); locks = lambda p: join(.004, lambda q: side(q) - .0030 * np.cos(q[..., 1] * 260 + np.abs(q[..., 0]) * 120), curl)(p)
    neck = join(.012, stack([(.010, .050, .044), (.050 + top, .043, .040), (.085 + top, .040, .038)]), stack([(.036, .052, .050, .004), (.070 + top * .6, .050, .049, .006)], flat=.004)); neck = cut(.004, neck, where(lambda x, y, z: np.maximum(np.abs(x) - .3 * np.maximum(y - .035, 0) - .004, .03 - z)))
    keys = [(-.118, .036, .034, .002), (-.095, .070, .056, .003), (-.055, .122, .080, .006), (-.015, .157, .086, .006), (.015, .162, .076, .002), (.040, .132, .064), (.060, .078, .052), (.078, .050, .045)]; chest = stack(keys, flat=0)
    over = lambda by, g: both(0, grow(chest, by), g, lambda p: -grow(chest, -.004)(p)); sash = over(.0085, where(lambda x, y, z: np.abs((x * .72 + y * .69) + .020) - .021))
    lapel = over(.0050, twin(where(lambda x, y, z: np.maximum(np.maximum(np.abs(x - np.interp(y, [-.10, .0, .025, .06], [.012, .060, .078, .052])) - np.interp(y, [-.10, -.01, .018, .020, .06], [.004, .026, .030, .017, .014]), .01 - z), y - .055))))
    front_ = lambda x, y, out=0: front(chest, x, y, out)
    o = [carve('head', skull, (-.09, .06, -.08), (.09, .27, .11), m, 480, .003), carve('hair', locks, (-.11, .08, -.09), (.11, .30, .11), m, 430, .0034), carve('whiskers', whisker, (-.11, .11, .0), (.11, .21, .11), m, 260, .003), carve('neck', neck, (-.07, .0, -.06), (.07, .13, .07), m, 170, .004), turned_body('chest', keys, 'marble', 20, 9), carve('lapels', lapel, (-.13, -.12, .0), (.13, .08, .12), m, 200, .0035),
         carve('sash', sash, (-.23, -.14, -.12), (.23, .09, .14), mat('marble_veined'), 200, .0045), carve('tie', join(.004, twin(egg((.022, .046, .060), (.022, .013, .009), E(0, 0, 10))), ball_((0, .046, .064), .0085)), (-.05, .02, .04), (.05, .07, .08), m, 130, .003)]
    for t in (-1, 1): o += [ball3(f'eye{t}', (t * .0245, .1505 + top, .0475), .0125, 'marble', (1, .85, .8), 8, 4), ball3(f'pupil{t}', (t * .0240, .1500 + top, .0560), .0050, 'marble_shade', (1, 1, .55), 8, 4), brick3(f'brow{t}', (t * .0265, .1655 + top, .0535), (.036, .0085, .014), 'marble', .0035, tip=t * 14)]
    for k, (x, y) in enumerate(((.062, .000), (.092, -.006), (.078, -.036))):
        at = front_(x, y); q = turn(f'medal{k}', (at.x, at.y, at.z), [(.0125, 0), (.0125, .0065), (.007, .009)], 'brass', 10 if k else 8, 'front', tilt=(0, 0, 0)); o += [q, brick3(f'ribbon{k}', (at.x, at.y + .017, front_(at.x, at.y + .017).z + .003), (.012, .014, .007), 'velvet', .001)]
    o.append(turn('star', (-.026, -.020, front_(-.026, -.020).z + .003), [(.018, 0), (.018, .005), (.010, .009), (.004, .010)], 'brass', 8, 'front'))
    foot = [(.052, -.098), (.040, -.108), (.036, -.122), (.044, -.134), (.066, -.140), (.070, -.150)]
    o += [turn('column', (0, 0, .002), foot, 'marble', 14), box('plinth', P(0, -.170, .002), (.170, .140, .044), mat('marble_dark'), .006, segs=2), brick3('plaque', (0, -.170, .0735), (.092, .022, .003), 'brass', .001)]
    return o + [brick3(f'letters{k}', (x, -.170, .0755), (w, .0045, .0006), 'paint_black', 0) for k, (x, w) in enumerate(((-.026, .024), (.0, .018), (.026, .022)))]

for item in (alarm, fish, frog, coal, ham, bust):
    reset()
    export(item.__name__, make(item.__name__, item()), 'Items')
