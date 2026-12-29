"""Furniture of the second carriage: the restaurant, where the trials are, and the luggage room."""
from pecas import *

def plate(name, x, y, z, r=.095):
    """A deep white plate on a dark mat, or it would be lost on the cloth."""
    return [top(f'{name}mat', x - .185, x + .185, .035, .305, z + .0006, 'velvet'), top(f'{name}hem', x - .192, x + .192, .028, .312, z, 'brass_bright'),
        turned(name, (x, y, z), [(r * .60, 0), (r * .97, .0115), (r, .0145), (r * .97, .0152), (r * .68, .0065), (r * .60, .0050)], 'china', 28, caps=(False, True)),
        turned(f'{name}line', (x, y, z), [(r * .87, .0126), (r * .81, .0108)], 'velvet', 28, caps=(False, False))]

def trial_table():
    """5.68 x 0.50 x 0.76. The suspects sit behind it, and the camera looks from the front. The middle stays free for the item."""
    X = 2.84; o = [shell('top', -X, X, .0, .50, .690, .738, 'room_wood', .012, back=True), shell('apron', -X + .10, X - .10, .05, .435, .60, .690, 'room_wood', .004, back=True)]
    # Cream cloth, with a hem that falls in front, and a bordeaux runner where the item is shown.
    n = 24; xs = [-X + .06 + (2 * X - .12) * i / n for i in range(n + 1)]
    rows = [[(x, -(.505 - .010 + (.004 if i % 2 else -.002) * k), z + (.012 if i % 2 else 0) * (k > 0)) for i, x in enumerate(xs)] for z, k in ((.535, 1), (.739, 0))]
    rows = [[(x, max(y, -.4995), z) for x, y, z in r] for r in rows]
    o += [sheet('hem', rows, 'linen', split=80), top('cloth', -X + .06, X - .06, .0, .495, .739, 'linen'), flat('hemline', -X + .06, X - .06, .565, .573, .4997, 'velvet')]
    o += [top('runner', -.42, .42, .0, .4955, .7405, 'velvet'), flat('runnerfall', -.42, .42, .515, .7405, .4999, 'velvet'), *[flat(f'gold{s}', *sorted((s * .385, s * .405)), .515, .7405, .49995, 'brass_bright') for s in (-1, 1)], flat('fringe', -.42, .42, .505, .520, .49995, 'brass_bright')]
    for k in range(5):
        x = (k - 2) * 1.32
        o += [turned(f'leg{k}{y}', (x, -y, 0), [(.036, 0), (.022, .07), (.046, .40), (.046, .62)], 'room_wood', 4 if y < .2 else 6, caps=(False, False)) for y in (.10, .39)]
        o.append(block(f'cross{k}', x - .016, x + .016, .10, .39, .115, .150, 'room_wood', 0))
    o.append(block('stretcher', -2.70, 2.70, .23, .26, .12, .155, 'room_edge', 0))
    for k, x in enumerate((-2.35, -1.55, -.80, .80, 1.55, 2.35)):
        o += plate(f'pl{k}', x, -.17, .7395, .105)
        for s, w in ((-1, .007), (1, .005)): o.append(top(f'cut{k}{s}', x + s * .140 - w, x + s * .140 + w, .085, .255, .7415, 'iron_dull'))
    return o

def trial_bench():
    """5.68 x 0.40 x 0.45, without a back."""
    X = 2.84; o = [shell('frame', -X, X, .02, .38, .30, .365, 'room_wood', .008, back=True)]
    w = 2 * X / 5
    o += [cushion(f'pad{k}', -X + k * w + .006, -X + (k + 1) * w - .006, .0, .40, .36, .436, 'room_cloth', .028, .012) for k in range(5)]
    for k in range(4):
        x = -2.6 + k * 5.2 / 3; o.append(shell(f'foot{k}', x - .035, x + .035, .05, .35, 0, .30, 'room_wood', .006, back=True))
    return o

def counter():
    """2.00 x 0.68 x 0.90. The trays stand on it, so nothing else may."""
    X = 1.0; o = [shell('body', -X + .03, X - .03, .05, .60, .10, .845, 'room_wood', .006), shell('kick', -X + .06, X - .06, .05, .56, 0, .10, 'paint_black', .004), shell('slab', -X, X, .05, .68, .862, .90, 'enamel', .010, bottom=True)]
    o += [strip('mould', -X + .01, X - .01, [(.60, .80), (.622, .815), (.640, .845), (.640, .862)], 'room_wood', (1,), ends=True), strip('gold', -X + .028, X - .028, [(.601, .775), (.607, .775), (.607, .787), (.601, .787)], 'brass_bright')]
    for k in range(4):
        a = -X + .075 + k * .4625; o += frame(f'panel{k}', a, a + .4625 - .05, .15, .755, [(0, .601), (.0, .609), (.035, .609), (.044, .602), (.054, .602), (.090, .610)], 'room_wood', 'room_wall', (1,))
        o += frame(f'line{k}', a + .11, a + .4625 - .16, .26, .645, [(0, .6108), (.007, .6108)], 'brass_bright')
    # A rail for feet, polished by shoes, and a towel on its hook.
    o += [rod('rail', [(-X + .05, -.655, .16), (X - .05, -.655, .16)], .017, 'brass_bright', 7)] + [rod(f'stay{x}', [(x, -.58, .13), (x, -.655, .16)], .011, 'brass_old', 4, False) for x in (-.86, 0, .86)]
    o += [quads('towel', [(x, -y, z) for y, z in ((.645, .50), (.650, .835), (.645, .858)) for x in (.60, .69, .78)], [(0, 1, 4, 3), (1, 2, 5, 4), (3, 4, 7, 6), (4, 5, 8, 7)], 'linen'), flat('towelline', .60, .78, .53, .55, .6475, 'velvet')]
    for s in (-1, 1): o.append(group(f'side{s}', frame(f'end{s}', -.60 if s > 0 else .08, -.08 if s > 0 else .60, .15, .755, [(0, X - .03), (0, X - .022), (.04, X - .022), (.05, X - .029), (.09, X - .022)], 'room_wood', 'room_wood', (1,)), (0, 0, 0), (0, 0, s * Q)))
    return o

def soup_tureen():
    """0.36 across and 0.20 high, handles included. The lid leaves a gap for the ladle."""
    y = -.18; body = [(.080, 0), (.086, .004), (.085, .012), (.074, .022), (.100, .035), (.126, .056), (.139, .082), (.142, .105), (.137, .126), (.146, .131), (.146, .135)]
    o = [turned('body', (0, y, 0), body, 'china', 32, caps=(False, False)), turned('line', (0, y, 0), [(.1378, .078), (.1412, .088), (.1428, .098)], 'velvet', 32, caps=(False, False)), turned('lid', (0, y, 0), [(.146, .1345), (.139, .142), (.118, .153), (.088, .1635), (.050, .1725), (.018, .177)], 'china', 32, caps=(False, False)),
        turned('knob', (0, y, .174), [(.012, 0), (.008, .006), (.015, .011), (.017, .016), (.012, .022), (.005, .0245)], 'brass_bright', 14, caps=(False, True))]
    for s in (-1, 1): o.append(rod(f'ear{s}', [(s * .132, y, .116), (s * .156, y, .124), (s * .170, y, .116), (s * .172, y, .096), (s * .158, y, .080), (s * .136, y, .074)], .008, 'brass_bright', 8, False))
    return o + [rod('ladle', [(.075, y - .085, .120), (.100, y - .110, .165), (.112, y - .125, .192)], .0055, 'brass_old', 4)]

def sideboard():
    """1.60 x 0.50 x 0.90, with plates and glasses on it. Part: spot, where the game puts something else at every station."""
    X = .80; z = .74; o = [shell('body', -X + .025, X - .025, .05, .455, .09, .71, 'room_wood', .008), shell('foot', -X + .05, X - .05, .05, .42, 0, .09, 'paint_black', .004), shell('slab', -X, X, .05, .50, .71, z, 'room_wood', .010)]
    for a, b in ((-.75, -.27), (.27, .75)): o += frame(f'door{a}', a, b, .125, .68, [(0, .456), (0, .466), (.045, .466), (.054, .459), (.064, .459), (.10, .466)], 'room_wood', 'room_wall', (1,))
    for k in range(3): o += frame(f'drawer{k}', -.25, .25, .125 + k * .188, .125 + k * .188 + .178, [(0, .456), (0, .466), (.010, .469)], 'room_wood', 'room_wood', (1,)) + [rod(f'pull{k}', [(-.06, -.468, .215 + k * .188), (-.05, -.486, .208 + k * .188), (.05, -.486, .208 + k * .188), (.06, -.468, .215 + k * .188)], .0065, 'brass_bright', 3, False)]
    o += [turned(f'knob{s}', (s * .30, -.466, .42), [(.006, 0), (.013, .010), (.008, .020)], 'brass_bright', 6, (Q, 0, 0), caps=(False, True)) for s in (-1, 1)]
    o.append(top('cloth', -.70, .70, .10, .44, z + .001, 'linen'))
    for k, (x, y, n) in enumerate(((-.62, -.27, 7), (-.385, -.25, 4))):
        # Every plate shows its own edge.
        edge = [q for j in range(n) for q in ((.099, .012 * j + .004), (.104, .012 * j + .009), (.104, .012 * j + .012))]; h = n * .012
        o.append(turned(f'stack{k}', (x, y, z), [(.060, 0), *edge, (.096, h + .001), (.062, h - .004)], 'china', 22, caps=(False, True)))
    for k, (x, y) in enumerate(((-.20, -.20), (-.12, -.31), (-.04, -.19))): o.append(turned(f'glass{k}', (x, y, z), [(.030, .001), (.029, .003), (.006, .010), (.0055, .062), (.022, .072), (.033, .092), (.034, .150)], 'glass_bottle' if k == 2 else 'glass', 16, caps=(True, False)))
    o += [block('box', .47, .73, .16, .36, z, z + .050, 'wood_dark', 0), top('boxfelt', .482, .718, .172, .348, z + .0505, 'velvet')]
    for k in range(3): o.append(top(f'fork{k}', .51 + k * .075, .528 + k * .075, .19, .33, z + .0515, 'brass_bright'))
    return o + [part('spot', [], (.24, -.26, z + .001))]

def case(name, x0, x1, y0, y1, z0, z1, skin, trim, bands=(), label=None, handle=True, corners=True, front=True):
    """A trunk or a suitcase that nobody opens."""
    o = [shell(f'{name}b', x0, x1, y0, y1, z0, z1, skin, .010, back=True)]; L = x1 - x0; H = z1 - z0
    o.append(strip(f'{name}seam', x0 - .002, x1 + .002, [(y1, z0 + H * .66), (y1 + .004, z0 + H * .67), (y1 + .004, z0 + H * .71), (y1, z0 + H * .72)], trim))
    for k, a in enumerate(bands):
        x = x0 + L * a; o.append(quads(f'{name}s{k}', [(x + d, -y, z) for y, z in ((y1 + .005, z0 + .004), (y1 + .005, z1 - .004), (y1 - .008, z1 + .005), (y0, z1 + .005)) for d in (-.020, .020)], [(0, 1, 3, 2), (2, 3, 5, 4), (4, 5, 7, 6)], 'wood_light' if trim != 'leather_dark' else 'leather_dark'))
    if corners:
        for k, (x, s) in enumerate(((x0, 1), (x1, -1))):
            for j, z in enumerate((z0, z1 - .05)): o.append(quads(f'{name}c{k}{j}', [(x + s * a, -(y1 + .0055), zz) for a, zz in ((-.004, z - .002), (.045, z - .002), (.045, z + .052), (-.004, z + .052))] + [(x - s * .0045, -(y1 - .045), zz) for zz in (z - .002, z + .052)], [(0, 1, 2, 3) if s > 0 else (3, 2, 1, 0), (4, 0, 3, 5) if s > 0 else (5, 3, 0, 4)], 'brass_old'))
    c = (x0 + x1) / 2
    if handle: o.append(rod(f'{name}h', [(c - .055, -y1, z0 + H * .42), (c - .045, -y1 - .018, z0 + H * .38), (c + .045, -y1 - .018, z0 + H * .38), (c + .055, -y1, z0 + H * .42)], .007, 'leather_dark', 4, False))
    o.append(block(f'{name}l', c - .018, c + .018, y1, y1 + .008, z0 + H * .62, z0 + H * .78, 'brass_bright', 0))
    for k, (dx, dz, w, h, tilt, paper, ink) in enumerate(label or ()):
        co, si = math.cos(tilt), math.sin(tilt); at = lambda a, b, out: (c + dx * L + a * co - b * si, -(y1 + out), z0 + dz * H + a * si + b * co)
        o.append(quads(f'{name}lab{k}', [at(-w, -h, .0012), at(w, -h, .0012), at(w, h, .0012), at(-w, h, .0012)], [(0, 1, 2, 3)], paper))
        # A stripe or a triangle is enough to look like the label of a hotel.
        o.append(quads(f'{name}ink{k}', [at(-w * .8, -h * .7, .0018), at(w * .8, -h * .7, .0018), at(0, h * .8, .0018)] if k % 2 else [at(-w, -h * .3, .0018), at(w, -h * .3, .0018), at(w, h * .25, .0018), at(-w, h * .25, .0018)], [(0, 1, 2) if k % 2 else (0, 1, 2, 3)], ink))
    return o

def net_rack():
    """1.80 x 0.45 x 0.45, over a window. The suitcases on it are not the same on both racks."""
    o = [rod('front', [(-.89, -.425, .085), (.89, -.425, .085)], .012, 'brass_bright', 6), rod('low', [(-.89, -.40, .025), (.89, -.40, .025)], .008, 'brass_old', 4, False)]
    for x in (-.80, 0, .80): o += [rod(f'arm{x}', [(x, -.004, .012), (x, -.40, .020), (x, -.432, .090), (x, -.425, .13)], [.011, .009, .009, .006], 'brass_old', 4, False), block(f'plate{x}', x - .02, x + .02, .0, .010, .0, .10, 'brass_old', 0)]
    o += [rod(f'slat{k}', [(-.89, -.05 - k * .068, .020), (.89, -.05 - k * .068, .020)], .006, 'cloth_sack', 3, False) for k in range(5)]
    # The net in front, knotted in diamonds.
    n = 18; o += [quads(f'net{s}', [p for k in range(n) for p in ((-.89 + 1.78 * k / n, -.4135, .030 if s else .082), (-.89 + 1.78 * (k + 1) / n, -.4135, .082 if s else .030), (-.89 + 1.78 * (k + 1) / n, -.4135, .088 if s else .036), (-.89 + 1.78 * k / n, -.4135, .036 if s else .088))], [(4 * k, 4 * k + 1, 4 * k + 2, 4 * k + 3) for k in range(n)], 'cloth_sack') for s in (0, 1)]
    a = case('a', -.78, -.22, .06, .39, .028, .235, 'leather', 'leather_dark', (.2, .8), corners=False) + case('b', -.70, -.30, .08, .37, .242, .40, 'paint_petrol', 'brass_old', corners=False) + [turned('roll', (.05, -.23, .125), [(.05, 0), (.095, .01), (.095, .60), (.05, .61)], 'cloth_ash', 8, (0, Q, 0))]
    b = case('c', .16, .80, .05, .39, .028, .26, 'paint_bordeaux', 'brass_old', (.18, .82), corners=False) + case('d', -.62, -.12, .06, .38, .028, .20, 'leather', 'leather_dark', (.25, .75), corners=False) + [turned('hatbox', (-.37, -.22, .205), [(.135, 0), (.135, .10), (.142, .10), (.142, .145)], 'paint_cream', 10, caps=(False, True))]
    return o + [part('only_0', a), part('only_1', b)]

LABELS = [(-.28, .30, .055, .038, .12, 'paint_cream', 'paint_bordeaux'), (.27, .34, .045, .045, -.18, 'paint_ochre', 'paint_black'), (.05, .20, .050, .030, -.05, 'paper', 'paint_petrol'), (-.33, .28, .040, .050, .3, 'paint_petrol', 'paint_cream')]
def trunk_stack():
    """1.20 x 0.50 x 1.05: four trunks that have been everywhere. The cage stands on the highest."""
    o = case('a', -.585, .585, .01, .475, .003, .40, 'paint_green', 'wood_worn', (.12, .5, .88), LABELS[:2]) + case('b', -.55, .10, .02, .46, .408, .73, 'leather', 'leather_dark', (.2, .8), LABELS[1:3])
    o += case('c', .13, .57, .03, .45, .408, .66, 'paint_bordeaux', 'brass_old', (), LABELS[2:4]) + case('d', -.42, .52, .03, .44, .738, 1.043, 'wood_walnut', 'brass_old', (.15, .85), LABELS[3:] + LABELS[:1])
    return o + [block('wedge', .20, .50, .08, .40, .665, .735, 'paper', 0), strip('string', .34, .36, [(.402, .664), (.402, .736)], 'cloth_sack')]

def birdcage():
    """0.40 x 0.40 x 0.55. The door is open and nobody is at home."""
    y = -.20; n = 9; dome = ((.170, .055), (.170, .33), (.120, .435), (.030, .490))
    o = [turned('base', (0, y, 0), [(.180, 0), (.192, .012), (.192, .035), (.178, .050)], 'wood_light', 10, caps=(False, True)), rod('ring', [(-.012, y, .490), (.026, y, .515), (0, y, .543), (-.026, y, .515)], .005, 'brass_bright', 3, False), turned('cap', (0, y, .480), [(.036, 0), (.010, .018)], 'brass_bright', 6, caps=(False, True))]
    for k in range(n):
        a = 2 * math.pi * (k + .5) / n
        if k == 6: continue
        o.append(rod(f'bar{k}', [(r * math.cos(a), y + r * math.sin(a), z) for r, z in dome], .0045, 'brass_bright', 3, False))
    for z in (.33,): o.append(quads(f'hoop{z}', [(.171 * math.cos(2 * math.pi * k / n), y + .171 * math.sin(2 * math.pi * k / n), z + d) for d in (0, .007) for k in range(n)], [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], 'brass_bright'))
    return o + [rod('perch', [(-.06, y, .25), (.06, y, .25)], .005, 'wood_worn', 4), rod('swing1', [(-.05, y, .25), (0, y, .48)], .002, 'brass_old', 3, False), rod('swing2', [(.05, y, .25), (0, y, .48)], .002, 'brass_old', 3, False), turned('cup', (.09, y + .07, .05), [(.022, 0), (.030, .022)], 'enamel', 6, caps=(False, False))]

def trunk_pair():
    """0.55 x 0.60 x 0.80. In one corner two trunks, in the other a trunk and a drum."""
    o = case('a', -.265, .265, .05, .55, .003, .42, 'wood_walnut', 'brass_old', (.15, .85), LABELS[1:3])
    first = case('b', -.24, .22, .08, .50, .43, .79, 'paint_mustard', 'brass_old', (.5,), LABELS[3:])
    drum = [turned('drum', (0, -.30, .43), [(.205, 0), (.205, .26)], 'paint_petrol', 14, caps=(False, False)), turned('skin', (0, -.30, .43), [(.212, .245), (.215, .275), (.200, .285)], 'paint_cream', 14, caps=(False, True)), turned('low', (0, -.30, .43), [(.215, .0), (.215, .030), (.205, .034)], 'paint_bordeaux', 14, caps=(False, False))]
    zig = [((.2065) * math.cos(2 * math.pi * k / 14), -.30 + .2065 * math.sin(2 * math.pi * k / 14), .43 + (.034 if k % 2 else .245)) for k in range(15)]
    drum.append(rod('rope', zig, .004, 'cloth_light', 3, False)); drum += [rod(f'stick{s}', [(s * .04 - .10, -.36, .724), (s * .05 + .12, -.24, .728)], .008, 'wood_light', 4) for s in (-1, 1)]
    return o + [part('only_0', first), part('only_1', drum)]

def hand_truck():
    """0.55 x 0.55 x 1.10, leaning on the wall."""
    o = [block('plate', -.21, .21, .30, .53, .02, .034, 'iron_dull', 0)]
    for s in (-1, 1):
        o += [rod(f'pole{s}', [(s * .17, -.33, .03), (s * .17, -.12, .90), (s * .185, -.085, 1.02)], .018, 'wood_light', 6), rod(f'grip{s}', [(s * .1815, -.093, .985), (s * .190, -.066, 1.085)], .023, 'leather', 6)]
        o += [turned(f'wheel{s}', (s * .215, -.20, .115), [(.060, -.020), (.112, -.020), (.112, .020), (.060, .020)], 'paint_black', 12, (0, Q, 0), caps=(False, False)), turned(f'hub{s}', (s * .215, -.20, .115), [(.088, -.021), (.020, -.026)], 'paint_bordeaux', 12, (0, -s * Q, 0), caps=(False, True)) ]
        o[-1].rotation_euler = (0, s * Q, 0); o[-1].data.transform(Matrix.Scale(-1, 4, (0, 0, 1))); o[-1].data.flip_normals()
    for k, t in enumerate((.18, .42, .66, .88)): o.append(block(f'bar{k}', -.17, .17, .33 - .21 * t - .012, .33 - .21 * t + .012, .03 + .87 * t - .02, .03 + .87 * t + .02, 'iron_dull' if k in (0, 3) else 'wood_light', 0))
    o += [rod('axle', [(-.235, -.20, .115), (.235, -.20, .115)], .012, 'iron_dull', 5)]
    # A strap, hanging where the last porter left it.
    return o + [quads('strap', [(x + dx, -y, z) for x, y, z in ((-.10, .215, .62), (-.115, .235, .40), (-.09, .26, .28)) for dx in (0, .035)], [(3, 1, 0, 2)[::-1], (5, 3, 2, 4)[::-1]], 'leather_dark')]

def crate_two():
    """0.70 x 0.45 x 0.45, too heavy for one: a rope at each end."""
    X = .325; o = [shell('body', -X + .012, X - .012, .015, .435, .02, .425, 'wood_grey', 0.004, back=True)]
    for k in range(3): z = .025 + k * .135; o += [strip(f'front{k}', -X, X, [(.434, z), (.443, z + .004), (.443, z + .121), (.434, z + .125)], 'wood_light', (0, 2), ends=True)]
    for s in (-1, 1):
        o += [block(f'post{s}', *sorted((s * (X - .055), s * X)), .436, .450, .0, .44, 'wood_grey', 0), top(f'lid{s}', *sorted((s * .004, s * X)), .008, .442, .4405, 'wood_light'), block(f'batten{s}', *sorted((s * .20, s * .26)), .010, .440, .434, .4495, 'wood_grey', 0)]
        o.append(rod(f'rope{s}', [(s * (X - .012), -.13, .33), (s * (X + .013), -.15, .27), (s * (X + .013), -.30, .27), (s * (X - .012), -.32, .33)], .011, 'cloth_sack', 4, False))
    # Two hands and an arrow would need words. A glass and an arrow do not.
    ink = 'paint_bordeaux'; o += [flat('stem', -.115, -.105, .13, .20, .4436, ink), flat('foot', -.135, -.085, .120, .130, .4436, ink), quads('cup', [(x, -.4436, z) for x, z in ((-.122, .20), (-.098, .20), (-.080, .275), (-.140, .275))], [(0, 1, 2, 3)], ink)]
    for x in (.07, .15): o += [flat(f'up{x}', x - .008, x + .008, .12, .22, .4436, ink), quads(f'tip{x}', [(x - .028, -.4436, .22), (x + .028, -.4436, .22), (x, -.4436, .275)], [(0, 1, 2)], ink)]
    return o

def make(piece): reset(); export(piece.__name__, group(piece.__name__, piece()), 'Furniture')
for piece in (trial_table, trial_bench, counter, soup_tureen, sideboard, net_rack, trunk_stack, birdcage, trunk_pair, hand_truck): make(piece)
reset()
export('crate_two', group('crate_two', crate_two()), 'Furniture')
