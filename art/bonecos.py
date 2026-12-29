"""The four passengers: a widow, a travelling salesman, a conductor of orchestras and a nurse. Invented, like nobody real."""
from boneco import *
BOX = lambda x, a, b, z: ((-x, a, -z), (x, b, z))

def scarf(r=.072, y=1.232, thick=.021, knot=(0, 1.205, .088), tails=((-.028, 1.105, .125), (.024, 1.075, .128)), wide=.022):
    """The other place of the player's colour."""
    ring = join(.012, stack([(y - thick * 1.5, r + .012, r + .012), (y, r + .010, r + .008), (y + thick * 1.3, r - .006, r - .008)], flat=.012)); ring = pleats(ring, 9, .002, 0, 1, .4)
    parts = [ring, egg(knot, (.024, .021, .018))] + [both(.004, line([knot, ((knot[0] + t[0]) / 2 + .004, (knot[1] + t[1]) / 2, max(knot[2], t[2]) + .004), t], [wide * .55, wide, wide * 1.1], .01), half((0, 0, t[2] + .011), (0, 0, 1))) for t in tails]
    return on('Chest', [carve('scarf', join(.006, *parts), (-.14, .98, -.12), (.14, 1.30, .19), mat('player'), 340, .004)])

def lace(at, size, tails, lean=0):
    """The player's colour for whoever looks from behind: a small bow, and its two ends."""
    at = Vector(at); T = E(lean); put = lambda x, y, z: at + T @ Vector((x * size, y * size, z * size)); turn = lambda s: E(lean, 0, s * 16)
    # Each loop is fat at its end and pressed in the middle, as cloth is that somebody pulled tight.
    loop = lambda s: cut(.004, join(.008, egg(put(s * .018, .001, 0), Vector((.018, .010, .008)) * size, turn(s)), egg(put(s * .034, .005, 0), Vector((.016, .019, .011)) * size, turn(s))), egg(put(s * .033, .005, -.013), Vector((.013, .008, .006)) * size, turn(s)))
    corner = Vector((.056, .034, .024)) * size; bow = carve('lace', join(.003, loop(1), loop(-1), egg(at, Vector((.009, .012, .013)) * size)), at - corner, at + corner, mat('player'), 130, .0025)
    def end(t):
        t = Vector(t)
        def f(u, v): q = at.lerp(t, v); w = (.006 + .011 * v ** .7) * size; a = 1 - 2 * u; return (q.x + a * w, q.y - .008 * v * (1 - abs(a)) * -1.4, q.z - .006 * math.sin(math.pi * v) - .003 * a * a)
        return f
    return on('Head', [bow] + [sheet(f'end{i}', end(t), 2, 4, mat('player'), thick=.003) for i, t in enumerate(tails)])

# What the sleeves are made of. The hands that a player sees of themselves are made of the same: see hands().
ARMS = {'widow': dict(cloth='cloth_black', up=.046, low=.04, puff=.012), 'salesman': dict(cloth='cloth_brown', up=.062, low=.053),
    'conductor': dict(cloth='cloth_black', up=.049, low=.042, cuff='cloth_white'), 'nurse': dict(cloth='cloth_blue', up=.052, low=.045, cuff='cloth_white')}

def widow(only='all'):
    skull = join(.03, egg((0, 1.475, -.008), (.095, .118, .108)), egg((0, 1.385, .028), (.066, .108, .072)))
    skull = cut(.018, join(.02, skull, twin(egg((.05, 1.408, .064), (.026, .015, .026))), egg((0, 1.292, .064), (.032, .02, .022))), twin(egg((.047, 1.455, .128), (.034, .024, .03))), twin(egg((.068, 1.35, .074), (.014, .03, .018))))
    skull = join(.008, skull, line([(0, 1.468, .096), (0, 1.435, .121), (0, 1.408, .143), (0, 1.401, .138)], [.0075, .009, .0095, .008]), twin(egg((.0085, 1.4, .126), (.007, .0065, .011))))
    skull = join(.005, skull, twin(rod((.004, 1.369, .108), (.015, 1.364, .102), .006, .004)), twin(rod((0, 1.351, .108), (.013, 1.353, .102), .0065, .004)))
    brow = drawn(twin(line([(.02, 1.489, 0), (.042, 1.511, 0), (.066, 1.505, 0), (.08, 1.488, 0)], [.0055, .007, .0055, .003]))); 
    lips = twin(join(.003, egg((.007, 1.3665, .11), (.0125, .007, .02)), egg((0, 1.3525, .11), (.0135, .0075, .02))))
    head = face(skull, 1.3605, .026, bend=-9, tris=940, paint=[(ball_((-.036, 1.35, .09), .0036), 'hair_dark')], lips=(lips, 'paint_bordeaux')) + brows(skull, brow, 'hair_dark') + eyes('hair_grey', low=8, tilt=-8, shade='cloth_plum')
    if only == 'head': return {'body': head}
    wave = lambda f: (lambda p: f(p) - .004 * np.sin(p[..., 1] * 210 + 14 * np.abs(p[..., 0])))
    hair = wave(join(.012, cut(.008, egg((0, 1.478, -.014), (.109, .124, .117)), egg((0, 1.405, .118), (.074, .118, .10)), where(lambda x, y, z: 1.375 + .3 * (z + .05) - y)), twin(egg((.046, 1.565, .066), (.05, .024, .034), E(0, 0, -24))), twin(egg((.097, 1.47, .028), (.020, .055, .034)))))
    bun = pleats(egg((0, 1.395, -.115), (.052, .046, .04)), 5, .003, 0, .1)
    tip = E(0, 0, 11) @ E(-6); hat = turned(join(.008, stack([(1.583, .135, .135), (1.592, .139, .139), (1.60, .10, .10)], flat=.004), stack([(1.59, .092, .092), (1.62, .085, .085), (1.655, .078, .078), (1.665, .06, .06)], flat=.01)), (0, 1.59, 0), tip)
    def veil(u, v):
        a = math.radians(mix_(126, 78, v ** .7) * (2 * u - 1)) + math.pi; y = mix_(1.598, 1.115, v); k = v ** .8; fold = 1 + .045 * k * math.cos(u * 60); return (mix_(.128, .245, k) * fold * math.sin(a), y - .03 * k * abs(math.cos(a / 2)) ** 4, mix_(.128, .225, k) * fold * math.cos(a) - .035 * k)
    head += on('Head', [carve('hair', join(.004, hair, bun), *BOX(.14, 1.3, 1.62, .17), mat('hair_grey'), 340, .005), carve('hat', hat, *BOX(.16, 1.55, 1.70, .16), mat('cloth_black'), 260, .0045), sheet('veil', veil, 24, 5, mat('cloth_black')),
        carve('ribbon', turned(stack([(1.603, .0965, .0965), (1.628, .0895, .0895)], flat=.003), (0, 1.59, 0), tip), *BOX(.12, 1.58, 1.66, .12), mat('player'), 90, .005), spot('jet', (.07, 1.632, .066), .017, 'velvet'), carve('plume', line([(.075, 1.628, .055), (.105, 1.664, .02), (.10, 1.678, -.04), (.075, 1.662, -.105), (.06, 1.63, -.15)], [.006, .015, .019, .016, .004], .01), (0, 1.58, -.2), (.16, 1.72, .1), mat('cloth_black'), 150, .005)])
    hide(head[:1], hair, hat)
    chest = join(.02, stack([(1.0, .098, .082), (1.05, .108, .092, .008), (1.10, .122, .106, .016), (1.15, .136, .100, .010), (1.19, .134, .080), (1.215, .09, .065), (1.232, .062, .056)]), rod((0, 1.2, 0), (0, 1.262, 0), .054, .05), twin(rod((.05, 1.188, 0), (.165, 1.175, 0), .046, .044)))
    waist = stack([(.905, .108, .092), (.95, .094, .08), (1.0, .097, .082), (1.045, .104, .088)]); belt = stack([(.945, .101, .087), (.972, .101, .087)], flat=.003)
    hips = stack([(.685, .222, .206), (.76, .200, .184), (.84, .162, .144), (.90, .122, .106), (.94, .100, .085)]); body = on('Chest', [carve('chest', chest, *BOX(.19, .98, 1.28, .16), mat('cloth_black'), 300, .005)])
    body += on('Spine', [carve('waist', waist, *BOX(.14, .89, 1.06, .12), mat('cloth_black'), 130, .006), carve('belt', belt, *BOX(.14, .93, .99, .12), mat('velvet'), 80, .005)]) + on('Hips', [carve('hips', hips, *BOX(.24, .67, .96, .23), mat('cloth_black'), 200, .006)])
    black, dark = mat('cloth_black'), mat('cloth_black')
    for s, S in SIDES:
        body += on(f'Thigh.{S}', [bell(f'over{S}', [(.41, .222, .205), (.55, .202, .187), (.70, .180, .164), (.80, .150, .13)], s, black, dark, 11, .005, rows=3)])
        body += on(f'Shin.{S}', [bell(f'under{S}', [(.105, .262, .245), (.20, .236, .22), (.35, .208, .192), (.47, .186, .168)], s, black, dark, 11, .007, rows=3)]) + shoe(s, 'leather_dark', thin=.88)
    body += on('Chest', [carve('cameo', egg((0, 1.203, .114), (.016, .021, .008)), *corners((0, 1.203, .114), .03), mat('paint_white'), 90, .004), carve('frame', egg((0, 1.203, .110), (.021, .026, .008)), *corners((0, 1.203, .110), .035), mat('brass'), 70, .004)])
    return whole(head + body + neck(.036) + scarf(.068, knot=(0, 1.203, .092), tails=((-.034, 1.10, .118), (.034, 1.09, .118)), wide=.026) + lace((0, 1.600, -.155), 1.35, ((-.030, 1.480, -.192), (.034, 1.455, -.199)), 8), **ARMS['widow'])

def salesman(only='all'):
    skull = join(.04, egg((0, 1.47, -.005), (.112, .118, .112)), egg((0, 1.365, .022), (.108, .085, .088)))
    skull = cut(.016, join(.018, skull, twin(egg((.066, 1.392, .078), (.036, .03, .03))), egg((0, 1.297, .076), (.042, .024, .026)), egg((0, 1.268, .03), (.072, .024, .055))), twin(egg((.047, 1.458, .132), (.033, .026, .03))))
    skull = join(.008, skull, rod((0, 1.458, .108), (0, 1.425, .135), .013, .017), ball_((0, 1.412, .15), .024), twin(egg((.019, 1.405, .136), (.012, .011, .014))), twin(egg((.112, 1.43, -.005), (.011, .03, .02), E(0, -20))))
    brow = drawn(twin(line([(.018, 1.507, 0), (.045, 1.526, 0), (.078, 1.512, 0)], [.008, .0095, .005])))
    tache = twin(line([(.004, 1.384, .128), (.03, 1.377, .13), (.062, 1.366, .112), (.092, 1.378, .092), (.103, 1.402, .087), (.094, 1.413, .09)], [.0125, .0145, .012, .0085, .0055, .003], .006)); lips = egg((0, 1.352, .115), (.034, .01, .03))
    head = face(skull, 1.361, .036, bend=9, tris=940, paint=[(twin(egg((.07, 1.402, .1), (.022, .018, .03))), 'skin_warm', .016), (egg((0, 1.408, .172), (.017, .014, .014)), 'skin_blush', .016)], lips=(lips, 'skin_blush')) + brows(skull, brow, 'hair_red') + eyes('wood_walnut', low=22, tilt=5)
    head += on('Head', [carve('tache', tache, (-.12, 1.34, .06), (.12, 1.43, .15), mat('hair_red'), 280, .0035), carve('teeth', brick((0, 1.3595, .094), (.026, .006, .008), .002), (-.04, 1.34, .07), (.04, 1.38, .12), mat('paint_white'), 60, .003)])
    if only == 'head': return {'body': head}
    hair = both(.005, grow(skull, .009), where(lambda x, y, z: np.maximum(np.maximum(z - .035 + .5 * (1.5 - y), 1.385 - y), y - 1.555)))
    crown, n, hat = [(.004, 1.70), (.05, 1.697), (.085, 1.683), (.107, 1.655), (.118, 1.62), (.119, 1.572), (.135, 1.564), (.160, 1.562), (.166, 1.558), (.160, 1.553), (.108, 1.556)], 22, []
    for r, y in crown: hat += [(r * math.sin(a), y + 9 * max(abs(r * math.sin(a)) - .112, 0) ** 2 * (r > .12), 1.09 * r * math.cos(a)) for a in (WAVE * k / n for k in range(n))]
    rounds = [tuple(range(n))] + [(j * n + k, (j + 1) * n + k, (j + 1) * n + (k + 1) % n, j * n + (k + 1) % n) for j in range(len(crown) - 1) for k in range(n)]
    head += on('Head', [carve('hair', hair, *BOX(.14, 1.38, 1.6, .15), mat('hair_red'), 170, .005), mesh('bowler', hat, rounds, [mat('satin')], bend=60), carve('band', stack([(1.572, .1255, .1335), (1.602, .1245, .1325)], flat=.003), *BOX(.15, 1.56, 1.62, .16), mat('player'), 100, .005)])
    hide(head[:1], hair, stack([(1.565, .12, .128), (1.70, .11, .118)]), tache)
    belly = join(.05, stack([(.86, .186, .17, .014), (.93, .205, .208, .035), (1.02, .204, .206, .036), (1.10, .184, .165, .020), (1.17, .160, .110, .004), (1.19, .148, .095), (1.215, .10, .075), (1.235, .07, .062)]), twin(rod((.05, 1.182, 0), (.172, 1.166, 0), .058, .058)))
    opening = where(lambda x, y, z: np.maximum(np.abs(x) - np.interp(y, [.84, .93, 1.0, 1.21], [.115, .062, .058, .070]), .04 - z)); vee = where(lambda x, y, z: np.maximum(np.abs(x) - np.interp(y, [1.09, 1.21], [0, .05]), -z))
    coat = join(.002, belly, cut(.004, grow(belly, .011), opening)); lapel = both(.003, grow(belly, .020), twin(where(lambda x, y, z: np.maximum(np.maximum(np.abs(x - np.interp(y, [1.0, 1.10, 1.14, 1.22], [.066, .096, .112, .078])) - np.interp(y, [.99, 1.09, 1.13, 1.135, 1.21], [0, .031, .035, .022, .018]), .03 - z), y - 1.212))))
    body = on('Chest', [carve('coat', both(.004, coat, where(lambda x, y, z: .895 + .02 * np.maximum(z, 0) / .2 - y)), *BOX(.24, .87, 1.26, .27), mat('cloth_brown'), 520, .005, [(both(0, opening, grow(belly, .004)), mat('cloth_ochre')), (both(0, vee, grow(belly, .004)), mat('cloth_light'))], crisp=.08), carve('lapels', lapel, *BOX(.22, .97, 1.24, .27), mat('cloth_brown'), 300, .0045)])
    body += on('Chest', [spot(f'button{i}', front(belly, 0, 1.08 - i * .05, .002), .0095, 'brass', (1, 1, .6), 10) for i in range(3)])
    skirt = stack([(.655, .232, .222, .004), (.74, .222, .212, .010), (.84, .212, .208, .02), (.92, .204, .200, .03)]); gap = where(lambda x, y, z: np.maximum(np.abs(x) - np.interp(y, [.64, .86, .95], [.16, .085, .06]), -z)); vest = stack([(.80, .150, .150, .03), (.84, .182, .182, .034), (.93, .192, .194, .036)])
    body += on('Hips', [carve('skirt', cut(.004, skirt, gap), *BOX(.26, .63, .94, .25), mat('cloth_brown'), 300, .006), carve('vest', both(0, vest, where(lambda x, y, z: .05 - z)), *BOX(.22, .78, .97, .25), mat('cloth_ochre'), 150, .006)])
    links = [front(belly, x, y, .004) for x, y in ((0, 1.005), (.03, .975), (.07, .97), (.105, .995))]; chain = tube('chain', [(q.x, -q.z, q.y) for q in links], .0042, mat('brass'), 4); chain.data.bevel_resolution = 1
    body += on('Chest', [chain, spot('watch', front(belly, .108, .99, .012), .016, 'brass', (1, 1, .5), 12)])
    body += on('Chest', [carve('pocket', both(.002, brick((-.112, 1.107, .142), (.026, .014, .03), .004, E(0, -30)), where(lambda x, y, z: y - 1.118 - .006 * np.sin(x * 260))), (-.17, 1.08, .08), (-.06, 1.14, .20), mat('player'), 90, .004)])
    for s, S in SIDES: body += leg(s, 'cloth_grey', .092, .068, .058, hem=.10) + shoe(s, 'leather', spat='paint_white', thin=1.12)
    bow = twin(egg((.036, 1.212, .108), (.034, .022, .013), E(0, 0, 8)))
    return whole(head + body + neck(.048) + scarf(.080, y=1.228, knot=(0, 1.212, .112), tails=((-.055, 1.232, .098), (.055, 1.232, .098)), wide=.026), **ARMS['salesman'])

def conductor(only='all'):
    skull = join(.03, egg((0, 1.485, -.012), (.092, .108, .108)), egg((0, 1.375, .024), (.062, .11, .072)))
    skull = cut(.016, join(.016, skull, twin(egg((.052, 1.412, .064), (.024, .013, .03))), egg((0, 1.288, .066), (.036, .022, .026)), twin(rod((.022, 1.490, .094), (.076, 1.497, .068), .012, .01))), twin(egg((.047, 1.452, .13), (.034, .025, .034))), twin(egg((.066, 1.352, .072), (.015, .032, .022))))
    skull = join(.007, skull, line([(0, 1.472, .098), (0, 1.452, .132), (0, 1.418, .163), (0, 1.396, .16)], [.0085, .0115, .0125, .0095]), twin(egg((.0115, 1.402, .134), (.009, .008, .016), E(12))), twin(egg((.094, 1.43, -.012), (.009, .03, .019), E(0, -20))))
    brow = drawn(twin(line([(.026, 1.492, 0), (.046, 1.507, 0), (.070, 1.513, 0), (.086, 1.500, 0)], [.0075, .0095, .0085, .004])))
    skull = join(.005, skull, twin(rod((.002, 1.366, .104), (.024, 1.359, .094), .005, .003)), twin(rod((0, 1.350, .104), (.022, 1.350, .094), .006, .003))); lips = twin(join(.003, egg((.008, 1.3645, .105), (.022, .0055, .02)), egg((0, 1.350, .108), (.020, .0065, .02))))
    head = face(skull, 1.3575, .034, bend=-10, tris=940, paint=[], lips=(lips, 'skin_blush')) + brows(skull, brow, 'hair_white') + eyes('wood_dark', low=17, tilt=7, shade='skin_warm', big=.0155)
    if only == 'head': return {'body': head}
    # A lion's mane, combed back in long locks from a high forehead and turned out over the collar.
    cap = cut(.008, egg((0, 1.487, -.03), (.108, .122, .118)), egg((0, 1.435, .105), (.086, .128, .092)), where(lambda x, y, z: 1.35 - y)); locks = []
    for a, b, c, d, r in (((.018, 1.583, .040), (.030, 1.652, .004), (.040, 1.640, -.085), (.045, 1.535, -.150), .036), ((.058, 1.566, .036), (.092, 1.622, -.002), (.108, 1.592, -.080), (.092, 1.480, -.142), .036),
            ((.086, 1.525, .020), (.138, 1.552, -.014), (.150, 1.492, -.072), (.118, 1.400, -.122), .033), ((.094, 1.475, .004), (.142, 1.478, -.030), (.146, 1.408, -.070), (.142, 1.335, -.092), .030), ((.040, 1.50, -.110), (.050, 1.42, -.140), (.052, 1.345, -.132), (.066, 1.300, -.150), .036)):
        locks.append(line([a, b, c, d], [r * .72, r, r * .95, r * .30], .014))
    mane = join(.009, cap, *(twin(q) for q in locks), line([(-.030, 1.590, .052), (-.052, 1.668, .030), (-.062, 1.672, -.050), (-.05, 1.60, -.12)], [.022, .030, .028, .012], .012))
    head += on('Head', [carve('mane', mane, *BOX(.21, 1.25, 1.73, .21), mat('hair_white'), 800, .005)])
    # A pointed beard that goes with the jaw, and an eyeglass on a cord.
    beard = both(.004, line([(0, 1.322, .088), (0, 1.290, .102), (0, 1.243, .116)], [.021, .018, .003], .01), where(lambda x, y, z: y - 1.338)); c = Vector((EX, EYE.y - .002, EYE.z + .034))
    head += on('Jaw', [carve('beard', beard, (-.04, 1.22, .04), (.04, 1.36, .15), mat('hair_white'), 110, .003)])
    rim = tube('eyeglass', [(c.x + .029 * math.sin(a), -c.z, c.y + .029 * math.cos(a)) for a in (WAVE * k / 10 for k in range(11))], .0024, mat('brass'), 2); rim.data.bevel_resolution = 0
    cord = tube('cord', [(c.x + .029, -c.z, c.y - .004), (.088, -.105, 1.36), (.082, -.112, 1.29)], .0016, mat('satin'), 4); cord.data.bevel_resolution = 0; head += on('Head', [rim, cord])
    hide(head[:1], mane)
    trunk = stack([(.88, .118, .096), (.96, .112, .092, .004), (1.06, .136, .106, .010), (1.14, .160, .108, .008), (1.185, .164, .088), (1.212, .10, .068), (1.232, .066, .058)], 2.3); trunk = join(.02, trunk, twin(rod((.05, 1.182, 0), (.170, 1.176, 0), .046, .047))); opening = where(lambda x, y, z: np.maximum(np.abs(x) - np.interp(y, [.87, .92, 1.05, 1.21], [.085, .055, .050, .058]), .03 - z))
    vest = where(lambda x, y, z: np.maximum(y - 1.045 - 1.6 * np.abs(x), -z)); coat = join(.002, trunk, cut(.003, grow(trunk, .010), opening)); silk = both(.003, grow(trunk, .017), twin(where(lambda x, y, z: np.maximum(np.maximum(np.abs(x - np.interp(y, [.94, 1.10, 1.21], [.058, .078, .070])) - np.interp(y, [.93, 1.08, 1.13, 1.205], [0, .024, .027, .010]), .02 - z), y - 1.205))))
    body = on('Chest', [carve('coat', coat, *BOX(.2, .86, 1.26, .15), mat('cloth_black'), 400, .005, [(both(0, opening, grow(trunk, .004)), mat('cloth_white'))], crisp=.08), carve('silk', silk, *BOX(.16, .92, 1.23, .16), mat('satin'), 200, .0045)] + [spot(f'stud{i}', front(trunk, 0, 1.0 - i * .038, .002), .0075, 'brass', n=8) for i in range(3)])
    def blade(s): return lambda u, v: ((.070 + .006 * (1 - v)) * math.sin(a := s * math.radians(8 + 172 * u if s > 0 else 180 - 172 * u)), mix_(1.292 + .012 * math.cos(a), 1.205, v), (.066 + .004 * (1 - v)) * math.cos(a) + (.012 * (1 - v) if abs(a) < .5 else 0))
    body += on('Neck', [sheet(f'collar{S}', blade(s), 14, 2, mat('cloth_white'), thick=.005) for s, S in SIDES])
    seat = stack([(.79, .118, .104), (.86, .124, .104), (.93, .118, .098)], 2.3); body += on('Hips', [carve('seat', seat, *BOX(.15, .77, .95, .13), mat('cloth_black'), 200, .006)])
    def tail(s): return lambda u, v: (s * mix_(mix_(.004, .125, k := u if s < 0 else 1 - u), mix_(.022, .094, k), v ** 1.5), mix_(.93, .345 - .03 * (1 - k), v), -(mix_(.108, .062, k ** 2) + .012 + .075 * v ** 1.3 + .008 * math.sin(k * 9) * v))
    body += on('Hips', [sheet(f'tail{S}', tail(-s), 5, 6, mat('cloth_black'), mat('satin'), .009) for s, S in SIDES]) + on('Chest', [rod_('baton', q := front(coat, -.092, 1.10, -.004), q + Vector((-.022, .135, .006)), .005, 'paint_white', 8, .003), spot('cork', q, .012, 'wood_light', n=8)])
    for s, S in SIDES: body += leg(s, 'cloth_black', .066, .046, .043, hem=.10) + shoe(s, 'satin', thin=.9)
    return whole(head + body + neck(.036) + scarf(.078, y=1.215, knot=(.012, 1.185, .102), tails=((-.036, .985, .125), (.040, 1.03, .125)), wide=.027) + lace((0, 1.375, -.192), 1.5, ((-.036, 1.255, -.196), (.040, 1.235, -.198))), **ARMS['conductor'])

def nurse(only='all'):
    skull = join(.035, egg((0, 1.475, -.005), (.108, .118, .11)), egg((0, 1.37, .024), (.092, .092, .082)))
    skull = cut(.016, join(.02, skull, twin(egg((.058, 1.402, .070), (.030, .020, .028))), twin(egg((.052, 1.318, .035), (.026, .026, .038))), egg((0, 1.293, .07), (.036, .022, .024))), twin(egg((.047, 1.456, .13), (.034, .025, .03))))
    skull = join(.008, skull, line([(0, 1.462, .104), (0, 1.432, .124), (0, 1.416, .142)], [.009, .011, .0135]), twin(egg((.0125, 1.411, .13), (.009, .008, .011))))
    brow = drawn(twin(line([(.014, 1.488, 0), (.046, 1.503, 0), (.08, 1.496, 0)], [.0065, .0085, .005]))); skull = join(.005, skull, twin(rod((.002, 1.368, .112), (.022, 1.363, .104), .006, .004)), twin(rod((0, 1.35, .112), (.018, 1.352, .106), .0065, .004)))
    lips = twin(join(.003, egg((.009, 1.3655, .114), (.0145, .0065, .02)), egg((0, 1.351, .114), (.017, .0075, .02))))
    head = face(skull, 1.3595, .031, bend=-7, tris=940, paint=[(twin(egg((.064, 1.4, .09), (.018, .015, .03))), 'skin_warm', .016)], lips=(lips, 'paint_bordeaux')) + brows(skull, brow, 'hair_dark') + eyes('paint_green', low=16, tilt=8)
    if only == 'head': return {'body': head}
    rolls = twin(join(.012, egg((.098, 1.475, .022), (.022, .05, .044)), egg((.100, 1.415, -.002), (.026, .034, .044)), line([(0, 1.553, .088), (.05, 1.545, .078), (.092, 1.515, .035)], [.021, .023, .020], .01))); nape = cut(.006, egg((0, 1.45, -.03), (.112, .10, .10)), half((0, 0, -.02), (0, 0, -1)))
    band = both(.003, grow(egg((0, 1.49, -.01), (.112, .124, .116)), .008), where(lambda x, y, z: 1.548 - .35 * np.maximum(-z, 0) - y)); peak = stack([(1.56, .118, .12, -.01), (1.61, .108, .10, -.018), (1.645, .08, .07, -.022), (1.66, .04, .035, -.022)])
    def wing(s): return lambda u, v: (s * mix_(.03, .275 - .035 * v, k := u if s < 0 else 1 - u), mix_(mix_(1.665, 1.690, k), mix_(1.545, 1.565 + .02 * k, k), v) - .045 * math.sin(k * math.pi) * (1 - .5 * v), .012 - .105 * k + mix_(-.05, .02, v) * (1 - k) - .035 * v * k)
    coif = join(.012, band, peak)
    head += on('Head', [carve('rolls', join(.006, rolls, nape), *BOX(.15, 1.33, 1.6, .15), mat('hair_dark'), 320, .005), carve('coif', coif, (-.29, 1.36, -.21), (.29, 1.72, .14), mat('cloth_white'), 400, .0055), cross('cross', front(coif, 0, 1.592, .001), .023, .008, -12, wrap=4), *(sheet(f'wing{S}', wing(-s), 7, 3, mat('cloth_white'), thick=.012) for s, S in SIDES)])
    hide(head[:1], coif, rolls, nape)
    trunk = stack([(.89, .132, .112), (.95, .125, .108), (1.04, .138, .118, .010), (1.11, .152, .132, .020), (1.16, .150, .110, .010), (1.19, .142, .086), (1.215, .095, .068), (1.235, .064, .057)]); trunk = join(.02, trunk, twin(rod((.05, 1.18, 0), (.165, 1.170, 0), .048, .048))); bib = where(lambda x, y, z: np.maximum(np.maximum(np.abs(x) - .082, y - 1.165), -z))
    body = on('Chest', [carve('dress', join(.002, trunk, both(.003, grow(trunk, .007), bib)), *BOX(.18, .87, 1.26, .17), mat('cloth_blue'), 380, .005, [(both(0, bib, lambda p: .003 - trunk(p)), mat('cloth_white'))], crisp=.08), cross('sign', front(trunk, 0, 1.055, .014), .029, .0105, 0, wrap=5)])
    apron = lambda f, w: join(.002, f, both(.003, grow(f, .007), where(lambda x, y, z: np.maximum(np.abs(x) - w, -z)))); edge = lambda f, w: (both(0, where(lambda x, y, z: np.maximum(np.abs(x) - w, -z)), lambda p: .003 - f(p)), mat('cloth_white'))
    hips = stack([(.685, .222, .206), (.76, .204, .184), (.84, .172, .150), (.90, .144, .122), (.945, .126, .104)]); body += on('Hips', [carve('hips', apron(hips, .115), *BOX(.24, .67, .96, .24), mat('cloth_blue'), 280, .006, [edge(hips, .115)], crisp=.08), carve('sash', stack([(.915, .143, .122), (.945, .138, .119)], flat=.003), *BOX(.16, .9, .96, .14), mat('cloth_white'), 140, .005)])
    for s, S in SIDES:
        body += on(f'Thigh.{S}', [bell(f'over{S}', [(.42, .205, .188), (.60, .194, .177), (.74, .180, .162), (.80, .155, .136)], s, mat('cloth_blue'), mat('cloth_blue'), columns=16, rows=3, other=(mat('cloth_white'), 32))]) + leg(s, 'cloth_white', .066, .05, .044, 'cloth_white', tris=90)
        body += on(f'Shin.{S}', [bell(f'under{S}', [(.27, .212, .195), (.36, .200, .183), (.47, .182, .165)], s, mat('cloth_blue'), mat('cloth_blue'), columns=16, rows=2, other=(mat('cloth_white'), 32))])
        body += shoe(s, 'leather_dark')
    def cape(u, v):
        ys = [1.243, 1.212, 1.185, 1.13, 1.0, .82, .655]; t = v * 6; i = min(int(t), 5); at = lambda q: mix_(q[i], q[i + 1], t - i); a = math.radians(at([128, 122, 118, 105, 92, 90, 92]) * (2 * u - 1)) + math.pi; fold = 1 + .035 * max(0, t - 2) / 4 * math.cos(u * 75)
        return (at([.086, .135, .205, .245, .272, .295, .318]) * fold * math.sin(a), at(ys), at([.080, .098, .118, .150, .185, .220, .245]) * fold * math.cos(a) + at([0, 0, 0, -.004, -.012, -.02, -.025]))
    body += on('Chest', [sheet('cape', cape, 20, 5, mat('cloth_navy'), mat('velvet'), .009)] + [spot(f'clasp{S}', (s * .062, 1.225, .068), .011, 'brass') for s, S in SIDES])
    return whole(head + body + neck(.042) + scarf(.078, y=1.236, knot=(0, 1.203, .100), tails=((-.032, 1.145, .125), (.032, 1.145, .125)), wide=.022) + lace((0, 1.425, -.148), 1.35, ((-.030, 1.320, -.158), (.034, 1.300, -.160))), **ARMS['nurse'])

if __name__ == '__main__':
    reset()
    for name, make in (('widow', widow), ('salesman', salesman), ('conductor', conductor), ('nurse', nurse)):
        export_rig('puppet_' + name, make())
        export_rig('hands_' + name, hands(**ARMS[name]), 'Hands', shadow=False)
