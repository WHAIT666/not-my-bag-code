"""Furniture of the third carriage: the mail and the sleeping room."""
from pecas import *

def pigeonholes():
    """1.40 x 0.30 x 2.10. Every letter on the train passes here, and some have waited for years."""
    X, D, r = .70, .30, random.Random(11); o = [shell('low', -X + .01, X - .01, .0, D - .005, .07, .64, 'room_wood', .006), shell('foot', -X + .03, X - .03, .0, D - .03, 0, .07, 'paint_black', .004)]
    for k in range(3):
        a = -X + .03 + k * .448; o += frame(f'door{k}', a, a + .440, .095, .615, [(0, .2955 - .001), (0, .299), (.045, .299), (.054, .293), (.064, .293), (.10, .299)], 'room_wood', 'room_paint', (1,))
        o.append(turned(f'knob{k}', (a + (.40 if k < 2 else .04), -.292, .37), [(.004, 0), (.008, .008)], 'brass_bright', 6, (Q, 0, 0), caps=(False, True)))
    o += [shell('desk', -X, X, .0, D, .64, .672, 'room_wood', .008), flat('back', -X + .02, X - .02, .672, 2.03, .030, 'wood_dark')]
    o.append(strip('crown', -X, X, [(.20, 2.012), (.225, 2.02), (.250, 2.045), (.270, 2.055), (.270, 2.080), (.0, 2.098)], 'room_wood', (3,), ends=True))
    cols, rows, z0, z1, d = 8, 7, .70, 2.015, .215
    w, h = (2 * X - .04) / cols, (z1 - z0) / rows
    for k in range(cols + 1):
        x = -X + .02 + k * w; t = .020 if k in (0, cols) else .007
        o.append(quads(f'v{k}', [(x + s * t, -y, z) for z in (.672, z1) for s, y in ((-1, .03), (-1, d), (1, d), (1, .03))], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6)], 'room_wood', (1,)))
    for j in range(rows + 1):
        z = z0 + j * h; o.append(quads(f'h{j}', [(x, -y, zz) for x in (-X + .02, X - .02) for y, zz in ((.03, z - .006), (d - .003, z - .006), (d - .003, z + .006), (.03, z + .006))], [(0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3)], 'room_wood', (1,)))
        # Brass strip for the names under each row.
        if j < rows: o.append(quads(f'tag{j}', [(-X + .02 + k * w + w / 2 + s * .032, -(d + .0012), z + e * .0055) for k in range(cols) for s, e in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [tuple(range(4 * k, 4 * k + 4)) for k in range(cols)], 'brass_bright'))
    for k in range(cols):
        for j in range(rows):
            for n in range(r.choice((0, 1, 1, 2, 2, 3))):
                x = -X + .02 + k * w + r.uniform(.028, w - .05); lean = r.uniform(-.018, .018); high = r.uniform(.075, h - .045); out = r.uniform(.13, .20); t = r.uniform(.006, .016); z = z0 + j * h + .006
                v = [(x + s * t + (lean if up else 0), -y, z + (high if up else 0)) for up in (0, 1) for s, y in ((-1, .06), (-1, out), (1, out), (1, .06))]
                o.append(quads(f'l{k}{j}{n}', v, [(1, 2, 6, 5), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6)], r.choice(('paper', 'paper', 'paint_cream', 'paint_white', 'paint_bordeaux', 'cloth_ash'))))
    # A bundle on the desk.
    o += [block('pile', -.42, -.26, .06, .26, .672, .715, 'paper', 0), strip('tie', -.348, -.338, [(.262, .672), (.262, .717), (.05, .717)], 'velvet'), block('book', .18, .40, .05, .25, .672, .70, 'leather', 0), block('pages', .184, .404, .056, .253, .677, .695, 'paint_cream', 0)]
    return o

def stamp(name, x, y, z, head, r=.020):
    return [block(f'{name}b', x - .022, x + .022, y - .030, y + .030, z, z + .016, head, 0), turned(f'{name}h', (x, -y, z + .016), [(.010, 0), (.008, .018), (r * .85, .036), (r * .9, .052), (r * .4, .060)], 'wood_light', 5, caps=(False, True))]

def sorting_table():
    """1.20 x 0.60 x 0.78, stamps included. The ink never quite comes off the blotter."""
    X, z = .60, .70; o = [shell('top', -X, X, .0, .60, z - .035, z, 'room_wood', .010, back=True), shell('apron', -X + .05, X - .05, .04, .56, z - .15, z - .035, 'room_wood', .004, back=True)]
    o += legs('leg', X - .07, .07, .52, z - .10, .036, 'room_wood', ((.6, 0), (.7, .06), (1, .9), (1, 1)), 4) + [block('bar', -X + .08, X - .08, .28, .32, .14, .17, 'wood_worn', 0)]
    for s in (-1, 1): o += frame(f'dr{s}', *sorted((s * .03, s * .50)), z - .138, z - .048, [(0, .5605), (0, .568), (.008, .571)], 'room_wood', 'room_wood', (1,)) + [turned(f'kn{s}', (s * .265, -.571, z - .093), [(.005, 0), (.011, .010), (.006, .018)], 'brass_bright', 6, (Q, 0, 0), caps=(False, True))]
    o += [top('blotter', -.28, .24, .10, .52, z + .001, 'velvet_green'), block('pad', .28, .42, .20, .30, z, z + .018, 'iron_dull', 0), top('ink', .288, .412, .208, .292, z + .0185, 'paint_black')]
    o += stamp('s1', .50, .16, z, 'velvet', .021) + stamp('s2', .50, .26, z, 'brass_old', .018) + stamp('s3', .13, .24, z, 'velvet', .022)
    # The parcel of the moment, and letters already stamped.
    for k, (x, y, t) in enumerate(((-.06, -.36, .2), (-.05, -.35, -.12), (-.16, -.24, .45))):
        c, s = math.cos(t), math.sin(t); at = lambda a, b, u=0: (x + a * c - b * s, y + a * s + b * c, z + .002 + k * .002 + u)
        o += [quads(f'let{k}', [at(-.075, -.05), at(.075, -.05), at(.075, .05), at(-.075, .05)], [(0, 1, 2, 3)], 'paint_cream' if k % 2 else 'paper'), quads(f'mark{k}', [at(.03, .012, .0006), at(.064, .012, .0006), at(.064, .042, .0006), at(.03, .042, .0006)], [(0, 1, 2, 3)], 'paint_bordeaux')]
    o += [block(f'pile{k}', -.53 + k * .012, -.36 + k * .008, .16 - k * .01, .40, z + k * .022, z + k * .022 + .020, mt, 0) for k, mt in enumerate(('paper', 'paint_cream', 'paper'))] + [strip('tie', -.450, -.441, [(.402, z), (.402, z + .067), (.13, .067 + z)], 'velvet')]
    return o

def sack(name, x, y, r, h, lean=(0, 0), fat=1.0, tag='paint_bordeaux'):
    """A full mail sack, tied at the neck. It sags to one side."""
    n = 10; rows = []
    for k, (a, z) in enumerate(((.90, 0), (1.06, .13), (1.04, .42), (.92, .64), (.62, .80), (.22, .88), (.40, 1.0))):
        lump = lambda i: 1 + (.09 * math.sin(3 * 2 * math.pi * i / n + k * 1.3) + .05 * math.cos(5 * i + k * 2.4)) * (k in (1, 2, 3, 4)) + .16 * (i % 2) * (k == 6)
        rows.append([(x + lean[0] * z + r * a * lump(i) * math.cos(2 * math.pi * i / n), y + lean[1] * z + r * a * lump(i) * fat * math.sin(2 * math.pi * i / n), h * z) for i in range(n)])
    o = [sheet(name, rows, 'cloth_sack', closed=True, split=80)]
    c = (x + lean[0] * .88, y + lean[1] * .88, h * .88); o.append(turned(f'{name}rope', c, [(r * .20, -.012), (r * .24, 0), (r * .20, .012)], 'leather_dark', 7, caps=(False, False)))
    # The stripe of the royal mail, painted on the belly.
    band = lambda z, up: [(px * 1.0 + (px - x) * .012, py + (py - y) * .012, pz) for px, py, pz in ((p[0] + (q[0] - p[0]) * up, p[1] + (q[1] - p[1]) * up, p[2] + (q[2] - p[2]) * up) for p, q in zip(rows[z], rows[z + 1]))]
    a, b = band(1, .45), band(1, .75); return o + [quads(f'{name}band', a + b, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], tag, smooth=True)]

def mail_sacks():
    """0.60 x 0.60 x 0.75: three of them, one lying on the others."""
    o = sack('a', -.130, -.165, .142, .70, (.05, -.02)) + sack('b', .140, -.185, .134, .54, (-.05, .01), 1, 'paint_petrol')
    third = [group('lay', sack('c', 0, 0, .125, .44, (0, .03), .9), (-.24, -.445, .128), (0, math.radians(82), 0))]
    other = [block('parcel', -.24, .02, .36, .585, .0, .19, 'paper', .006), strip('string', -.12, -.108, [(.587, 0), (.587, .192), (.355, .192)], 'linen'), strip('string2', -.242, .022, [(.587, .09), (.588, .10)], 'linen'), block('small', .06, .24, .40, .56, .0, .12, 'paint_cream', .005), strip('string3', .144, .154, [(.562, 0), (.562, .122), (.395, .122)], 'velvet')]
    return o + [part('only_0', third), part('only_1', other)]

def parcel_scale():
    """0.60 x 0.50 x 0.90. A parcel is still on it."""
    o = [shell('base', -.24, .24, .06, .48, .03, .12, 'paint_slate', .012, back=True), *[turned(f'foot{x}{y}', (x, -y, 0), [(.022, 0), (.028, .03)], 'iron_dull', 6, caps=(False, False)) for x in (-.19, .19) for y in (.11, .43)]]
    o += [shell('tray', -.29, .29, .13, .50, .135, .158, 'brass_bright', .006, back=True, bottom=True), block('neck', -.07, .07, .20, .40, .118, .137, 'iron_dull', 0)]
    o += [shell('column', -.055, .055, .055, .125, .12, .60, 'paint_slate', .010, back=True), *frame('gold', -.040, .040, .20, .56, [(0, .1255), (.005, .1255)], 'brass_bright')]
    o += [turned('head', (0, -.055, .72), [(.150, .0), (.165, .012), (.165, .062), (.150, .072)], 'paint_slate', 16, (Q, 0, 0), caps=(True, False)), turned('rim', (0, -.055, .72), [(.152, .071), (.150, .080), (.136, .080), (.130, .070)], 'brass_bright', 16, (Q, 0, 0), caps=(False, False)), turned('dial', (0, -.055, .72), [(.134, .0715), (.01, .0715)], 'paint_cream', 16, (Q, 0, 0), caps=(False, False))]
    for k in range(9): a = math.radians(-130 + k * 32.5); o.append(quads(f'tick{k}', [(r * math.sin(a) + w * math.cos(a), -.1272, .72 + r * math.cos(a) - w * math.sin(a)) for r, w in ((.092, -.003), (.092, .003), (.120, .004), (.120, -.004))], [(0, 1, 2, 3)], 'paint_black'))
    a = math.radians(-38); o.append(quads('needle', [(r * math.sin(a) + w * math.cos(a), -.1285, .72 + r * math.cos(a) - w * math.sin(a)) for r, w in ((-.03, -.007), (-.03, .007), (.108, .0))], [(0, 1, 2)], 'paint_red')); o.append(turned('pin', (0, -.127, .72), [(.012, 0), (.007, .010)], 'brass_bright', 6, (Q, 0, 0), caps=(False, True)))
    o += [quads('crown', [(-.05, -.09, .884), (.05, -.09, .884), (.028, -.09, .8995), (-.028, -.09, .8995)], [(0, 1, 2, 3)], 'brass_old')]
    o += [block('parcel', -.17, .13, .17, .42, .158, .37, 'paper', .007)] + [strip(f'st{x}', x - .005, x + .005, [(.4215, .158), (.4215, .3718), (.17, .3718)], 'linen') for x in (-.02,)] + [strip('sth', -.1715, .1315, [(.4215, .255), (.4218, .265)], 'linen')]
    return o + [flat('label', .02, .11, .29, .345, .4212, 'paint_cream'), flat('stampred', .08, .105, .318, .340, .4216, 'paint_bordeaux'), rod('knot', [(-.055, -.31, .378), (-.02, -.30, .392), (.015, -.31, .378)], .005, 'linen', 3)]

def bunk_wall():
    """3.50 along the wall, 0.80 deep and 2.35 high. Two beds below, one above, and the ladder to a fourth where only a blanket sleeps."""
    X, D = 1.75, .80; o = []
    # Drawn with the wall behind and the room in front, and turned at the end.
    for x in (-X + .03, 0, X - .03): o += [shell(f'post{x}', x - .03, x + .03, .73, D - .004, 0, 2.31, 'room_wood', .010, back=True), flat(f'line{x}', x - .010, x + .010, .10, 2.20, D - .0035, 'brass_bright')]
    o += [strip('crown', -X, X, [(.70, 2.235), (.775, 2.245), (.796, 2.265), (.796, 2.30), (.780, 2.315), (.780, 2.345), (.70, 2.348)], 'room_wood', (2, 3), ends=True), top('roof', -X, X, .0, .75, 2.345, 'room_wood'), top('soffit', -X + .03, X - .03, .0, .74, 2.25, 'room_paint', True), flat('behind', -X + .01, X - .01, .30, 2.25, .045, 'room_wall')]
    for s in (-1, 1): o.append(quads(f'end{s}', [(s * (X - .006), -y, z) for z in (0, 2.3) for y in (0, .76)], [(0, 1, 3, 2) if s < 0 else (1, 0, 2, 3)], 'room_wood'))
    o.append(quads('wall', [(sx * .012, -y, z) for sx in (-1, 1) for z in (.05, 2.25) for y in (.01, .74)], [(0, 1, 3, 2)[::1], (5, 4, 6, 7)], 'room_wood'))
    def bed(name, a, b, z, blanket, used=True, slept=0):
        """Rail, mattress, pillow, and a blanket with the sheet turned over it."""
        f = [strip(f'{name}rail', a, b, [(.70, z - .10), (.766, z - .10), (.778, z - .085), (.778, z + .05), (.766, z + .065), (.735, z + .065)], 'room_wood', (3, 4)), top(f'{name}under', a, b, .0, .77, z - .10, 'room_wood', True)]
        f.append(cushion(f'{name}mat', a + .02, b - .02, .02, .745, z - .02, z + .10, 'linen', .035, .006))
        f.append(cushion(f'{name}pillow', a + .05, a + .44, .10, .66, z + .09, z + .20, 'paint_white', .05, .03))
        if used:
            n = 7; g = [a + .50 + (b - .03 - a - .50) * i / n for i in range(n + 1)]; bump = lambda i, j: abs(.034 * math.sin(i * 1.7 + slept) + .020 * math.cos(j * 2.1 + i)) if slept else .010 * abs(math.sin(i * 2.2 + j))
            rows = [[(x, -y, z + h + (bump(i, j) if 0 < j < 4 else 0)) for i, x in enumerate(g)] for j, (y, h) in enumerate(((.757, .0), (.756, .118), (.55, .126), (.30, .126), (.03, .118)))]
            f += [sheet(f'{name}blanket', rows, blanket, split=80)]
            f += [quads(f'{name}fold', [(x, -y, z + h) for x, u in ((a + .44, .0), (a + .60, .006)) for y, h in ((.759, .03), (.759, .124 + u), (.40, .140 + u + bump(0, 2)), (.03, .126 + u))], [(k, 4 + k, 5 + k, 1 + k) for k in range(3)], 'linen', smooth=True)]
        return f
    o += bed('ba', -X + .06, -.03, .42, 'room_cloth', True, 1) + bed('bb', .03, X - .06, .42, 'cloth_ash', True, 0) + bed('bc', .03, X - .06, 1.42, 'room_cloth', True, 2)
    # The fourth: bare boards, a folded blanket and a ladder to reach it.
    o += [strip('drail', -X + .06, -.03, [(.70, 1.32), (.766, 1.32), (.778, 1.335), (.778, 1.47), (.766, 1.485), (.735, 1.485)], 'room_wood', (3, 4)), top('dtop', -X + .06, -.03, .0, .74, 1.44, 'wood_light'), top('dunder', -X + .06, -.03, .0, .77, 1.32, 'room_wood', True)]
    o += [cushion(f'fold{k}', -1.45 + k * .01, -.95 - k * .012, .16, .60 - k * .01, 1.44 + k * .055, 1.495 + k * .055, mt, .022, .004) for k, mt in enumerate(('cloth_ash', 'room_cloth', 'cloth_ash'))]
    o += [block('chest', -X + .10, -.08, .20, .725, .03, .30, 'room_wood', 0), block('chest2', .08, X - .10, .20, .725, .03, .30, 'room_wood', 0)]
    for a, b in ((-1.62, -.90), (-.84, -.12), (.12, .84), (.90, 1.62)): o += frame(f'dr{a}', a, b, .055, .280, [(0, .726), (0, .735), (.030, .735), (.038, .729), (.055, .733)], 'room_wood', 'room_wood', (1,)) + [rod(f'pl{a}', [((a + b) / 2 - .05, -.736, .185), ((a + b) / 2 - .04, -.752, .175), ((a + b) / 2 + .04, -.752, .175), ((a + b) / 2 + .05, -.736, .185)], .007, 'brass_bright', 3, False)]
    for s in (-1, 1): o.append(rod(f'lad{s}', [(-.42 + s * .14, -.789, .02), (-.42 + s * .14, -.789, 1.52)], .010, 'brass_bright', 5))
    o += [rod(f'rung{k}', [(-.56, -.789, .30 + k * .24), (-.28, -.789, .30 + k * .24)], .010, 'wood_worn', 5, False) for k in range(5)]
    # Curtains, each as its sleeper left it.
    def curtain(name, a, b, z0, z1, folds, mt='room_cloth'):
        return [sheet(name, [pleats(a, b, z, .700, d, folds, k % 1) for k, (z, d) in enumerate(((z0, .034), ((z0 + z1) / 2, .030), (z1, .022)))], mt, split=80)]
    for k, (a, b, z) in enumerate(((-X + .06, -.03, 1.29), (.03, X - .06, 1.29), (.03, X - .06, 2.215), (-X + .06, -.03, 2.215))): o.append(rod(f'rod{k}', [(a, -.714, z), (b, -.714, z)], .008, 'brass_bright', 5, False))
    o += curtain('ca', -1.69, -1.38, .50, 1.29, 6) + curtain('cb', .60, 1.69, .50, 1.29, 13) + curtain('cc', 1.36, 1.69, 1.50, 2.215, 6) + curtain('cd', -1.69, -1.44, 1.50, 2.215, 5) + curtain('ce', .035, .20, 1.50, 2.215, 3)
    # A number for each bed, and somebody's hot water bottle.
    for k, (x, z) in enumerate(((-.20, 1.40), (.20, 1.40))): o += [turned(f'no{k}', (x, -.7785, z), [(.034, 0), (.030, .006)], 'brass_bright', 8, (Q, 0, 0), caps=(False, True))]
    o += [cushion('bottle', -.52, -.34, .30, .56, .555, .60, 'velvet', .02, .01)]
    return [group('turned', o, (.40, -X, 0), (0, 0, -Q))]

def boots():
    """0.25 x 0.30 x 0.28. One of them was kicked aside."""
    def boot(name):
        leg = [(.040, .050), (.046, .10), (.052, .20), (.057, .262)]; f = [turned(f'{name}leg', (0, .055, 0), leg, 'leather', 7, scale=(.92, 1.1, 1), caps=(False, False)), turned(f'{name}in', (0, .055, 0), [(.054, .262), (.045, .15)], 'paint_black', 7, scale=(.92, 1.1, 1), caps=(False, True))]
        foot = [[(x * w, y, z) for x, z in ((-1, .014), (-1.0, .045 * h), (-.6, .085 * h), (.6, .085 * h), (1.0, .045 * h), (1, .014))] for y, w, h in ((.108, .036, .9), (.02, .040, 1.05), (-.07, .046, .75), (-.118, .040, .58), (-.140, .020, .40))]
        v = [p for q in foot for p in q]; f.append(quads(f'{name}foot', v, [(j * 6 + i, (j + 1) * 6 + i, (j + 1) * 6 + i + 1, j * 6 + i + 1) for j in range(4) for i in range(5)] + [(0, 1, 2, 3, 4, 5), tuple(range(24, 30))[::-1]], 'leather', smooth=True))
        f += [block(f'{name}sole', -.043, .043, -.0, .138, .008, .018, 'leather_dark', 0), block(f'{name}heel', -.038, .038, -.112, -.045, .0, .026, 'leather_dark', 0), rod(f'{name}lace', [(-.02, -.012, .095), (.02, -.004, .125), (-.02, .004, .155)], .003, 'linen', 3, False)]
        return f
    return [group('left', boot('a'), (-.074, -.160, 0), (0, 0, math.radians(-4))), group('right', boot('b'), (.050, -.158, 0), (0, 0, math.radians(12)))]

def nightstand():
    """0.60 x 0.40 x 0.70, with a small lamp that is off."""
    z = .44; o = [shell('top', -.30, .30, .0, .40, z - .026, z, 'room_wood', .008, bottom=True), shell('body', -.26, .26, .02, .35, .10, z - .026, 'room_wood', .006)]
    o += frame('door', -.245, .245, .115, .285, [(0, .3505), (0, .358), (.026, .358), (.034, .352), (.05, .357)], 'room_wood', 'room_paint', (1,)) + frame('drawer', -.245, .245, .295, .400, [(0, .3505), (0, .358), (.010, .361)], 'room_wood', 'room_wood', (1,))
    o += [turned(f'kn{k}', (x, -.357, zz), [(.005, 0), (.011, .010), (.006, .018)], 'brass_bright', 6, (Q, 0, 0), caps=(False, True)) for k, (x, zz) in enumerate(((.0, .348), (.19, .20)))] + legs('leg', .23, .05, .32, .10, .022, 'room_wood', ((.6, 0), (1, 1)), 4)
    o += [turned('foot', (-.14, -.17, z), [(.055, 0), (.050, .012), (.012, .022), (.010, .10)], 'brass_old', 6, caps=(False, False)), turned('shade', (-.14, -.17, z + .10), [(.100, .0), (.085, .06), (.045, .125), (.020, .135)], 'glass_bottle', 9, caps=(False, True)), turned('rim', (-.14, -.17, z + .10), [(.102, -.004), (.102, .004)], 'brass_bright', 9, caps=(False, False))]
    return o + [block('novel', .07, .19, .12, .30, z, z + .028, 'paint_bordeaux', 0), rod('glasses', [(.09, -.20, z + .032), (.115, -.215, z + .033), (.145, -.215, z + .033), (.17, -.20, z + .032)], .003, 'brass_bright', 3, False), turned('watch', (.23, -.12, z), [(.024, 0), (.022, .008)], 'brass_bright', 7, caps=(False, True))]

def make(piece): reset(); export(piece.__name__, group(piece.__name__, piece()), 'Furniture')
for piece in (pigeonholes, sorting_table, mail_sacks, parcel_scale, bunk_wall, boots): make(piece)
reset()
export('nightstand', group('nightstand', nightstand()), 'Furniture')
