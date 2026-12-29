"""What people serve with: the tray and its cover, the soup, the napkin of each seat, the hand of a passenger with its bell,
the sheet that two people stretch, and the lamp over a door that calls."""
from objetos import *

def tray_cloche():
    """0.66 x 0.42 with its handles, and 0.34 high, so that it hides no more than the chin of whoever carries it. The same whatever is under it. 0 is under the middle of the tray. Part: lid."""
    oval = (1, .750, 1); rim = [(.040, .000), (.262, .000), (.284, .010), (.298, .015), (.301, .019), (.298, .0225), (.284, .018), (.262, .0085), (.040, .0080)]
    o = [turn('tray', (0, 0, 0), rim, 'silver', 28, scale=oval), turn('cloth', (0, .0082, 0), [(.225, 0), (.225, .0016)], 'cloth_white', 18, scale=oval)]
    for s in (-1, 1):
        o += [rope(f'grip{s}', [(s * .285, .018, .058), (s * .318, .026, .052), (s * .330, .029, 0), (s * .318, .026, -.052), (s * .285, .018, -.058)], .0075, 'silver', 2, 1)]
    # A dome with a bead at the foot, two engraved lines, and a knob like an onion.
    dome = [(.281, .0195), (.287, .021), (.288, .027), (.281, .031), (.279, .060), (.277, .064), (.2765, .069), (.274, .073), (.268, .135), (.250, .200), (.216, .258), (.166, .302), (.108, .327), (.052, .337), (.034, .3385)]
    lid = [ring('dome', (0, 0, 0), dome, 'silver', 26), ring('inside', (0, 0, 0), [(.030, .333), (.164, .297), (.246, .197), (.275, .060), (.281, .0195)], 'silver', 20)]
    for q in lid: q.scale = (.96, .72, .87)
    lid.append(turn('knob', (0, 0, 0), [(.034, .3375), (.030, .3425), (.011, .3460), (.010, .3530), (.021, .3610), (.0235, .3690), (.018, .3770), (.006, .3815)], 'silver', 12)); lid[-1].location = Vector((0, 0, -.0440))
    for q in o: q.scale = Vector(q.scale) * .96
    o.append(part('lid', lid)); return o

def soup():
    """A plate of soup, with a spoon that waits. It stands on the tray."""
    o = [turn('plate', (0, .010, 0), [(.066, 0), (.070, .006), (.112, .013), (.137, .020), (.139, .023), (.135, .0245), (.108, .018), (.064, .010)], 'china', 20), ring('line', (0, .010, 0), [(.1160, .0195), (.1240, .0218)], 'velvet', 20),
         turn('bowl', (0, .020, 0), [(.040, 0), (.044, .009), (.076, .026), (.098, .050), (.105, .070), (.107, .0725), (.103, .0725), (.095, .055)], 'china', 20), ring('bowlline', (0, .020, 0), [(.0925, .0450), (.1000, .0560)], 'velvet', 20), turn('broth', (0, .020, 0), [(.094, .055), (.0985, .0610), (.060, .0625), (.02, .0620)], 'soup', 16)]
    for k, (x, z, r) in enumerate(((.030, .030, .013), (-.036, .012, .016), (.004, -.044, .012), (-.018, .052, .010), (.054, -.018, .011))): o.append(turn(f'bit{k}', (x, .0795, z), [(r, 0), (r * .8, .005), (r * .3, .0065)], ('frog', 'paint_ochre', 'frog_belly')[k % 3], 6))
    o += [ball3('spoon', (.128, .046, .050), .021, 'silver', (1.25, .28, .8), 12, 5), rope('stem', [(.108, .046, .042), (.060, .100, .026), (.030, .128, .018)], .0042, 'silver', 2)]
    for q in o[-2:]: q.location = Vector(q.location) + Vector(P(-.012, -.004, -.004))
    return o

def napkin(seat):
    """Folded to stand, in the colour of whoever served, with their shape. Part: shelf, for where there is nothing to stand on."""
    cloth, w, h = mat(f'seat_{seat}'), .062, .138
    def fold(side):
        def at(u, v):
            """Two wings that lean on each other, open at the back, with a soft fold in the middle of each."""
            t = 1 - v; wide = w * (1 - .80 * t ** 1.25); a = 2 * u - 1; return a * wide, h * t * (1 - .10 * a * a), side * (.030 * v ** .8 * (1 - .55 * a * a) + .004) + .003 * math.sin(a * 7) * v
        return at
    o = [sheet('front', fold(1), 6, 4, cloth, thick=.0025), sheet('back', lambda u, v: fold(-1)(1 - u, v), 4, 3, cloth, thick=.0025)]
    lie = lambda q, h_: P(q.x, .045 + q.y, .030 * ((h - .045 - q.y) / h) ** .8 * (1 - .55 * (q.x / w) ** 2) + .0045 + h_)
    line_ = [Vector(q) * .0265 / .026 for q in LINES[seat]]; line_ = line_ if sum(a.x * b.y - b.x * a.y for a, b in zip(line_, line_[1:] + line_[:1])) > 0 else line_[::-1]; c = sum(line_, Vector((0, 0))) / len(line_); n = len(line_)
    line_ = [a.lerp(b, k / 3) for a, b in zip(line_, line_[1:] + line_[:1]) for k in range(3)] if n < 12 else line_; n = len(line_)
    o.append(add('mark', [lie(c, .0030)] + [lie(c.lerp(q, .5), .0030) for q in line_] + [lie(q, .0024) for q in line_], [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)] + [(1 + k, 1 + n + k, 1 + n + (k + 1) % n, 1 + (k + 1) % n) for k in range(n)], mat('napkin_ink'), smooth=False))
    shelf = [brick3('board', (0, -.007, -.002), (.170, .014, .100), 'wood_walnut', .004)] + [plate(f'bracket{s}', [(-.004, 0), (.004, 0), (.004, -.05), (-.004, -.05)], .010, -.048, 'brass') for s in (-1, 1)]
    for q, s in zip(shelf[1:], (-1, 1)): q.location = Vector(P(s * .055, -.013, 0))
    o.append(part('shelf', shelf)); return o

def passenger_hand():
    """Somebody behind the curtain, of whom only a hand is ever seen, and who does not like to wait. 0 is where the wrist comes out of the curtain.
    Parts: hand, which turns there and strikes, and bell."""
    skin, cuff = mat('skin'), mat('cloth_white'); x0 = 0
    # Palm down, over the bell, with one finger out. The arm comes from between the curtains.
    palm = join(.012, egg((0, .070, .150), (.042, .020, .050), E(16)), egg((.012, .066, .120), (.030, .020, .034), E(10)))
    others = [line([(x, .072, .180), (x * 1.12, .066, .216), (x * 1.15, .038, .236), (x * 1.12, .020, .226)], [.0125, .0115, .0105, .0085], .004) for x in (-.030, -.010, .030)]
    index = line([(.010, .078, .180), (.0105, .074, .222), (.0110, .052, .252), (.0110, .026, .262)], [.0130, .0118, .0108, .0088], .004); thumb = line([(-.034, .064, .128), (-.056, .050, .156), (-.056, .034, .182)], [.0135, .0120, .0088], .005)
    hand_ = [carve('fingers', join(.006, palm, *others, index, thumb), (-.08, -.0, .07), (.06, .12, .285), skin, 700, .0035)]
    nail = lambda p: size((p - V(.011, .036, .268)) * V(1.1, .75, 1)) - .0072
    hand_ += [limb('wrist', P(.008, .062, .02), P(.004, .068, .118), .026, .025, skin, 12, False), turn('cuff', (.008, .0605, -.03), [(.040, 0), (.041, .085), (.038, .092), (.031, .092)], 'cloth_white', 16, 'front', tilt=(4, 0, 0)), turn('sleeve', (.008, .058, -.075), [(.050, 0), (.052, .086), (.046, .092)], 'cloth_plum', 16, 'front', tilt=(4, 0, 0)), ball3('link', (.050, .062, .040), .0072, 'brass', n=8, k=4)]
    o = [moves('hand', hand_, (.008, .058, -.06))]
    bell = [turn('base', (0, 0, 0), [(.052, 0), (.054, .004), (.052, .010), (.040, .014)], 'wood_dark', 22), turn('dome', (0, 0, 0), [(.047, .0150), (.0480, .0175), (.0455, .029), (.036, .041), (.022, .048), (.009, .0505)], 'brass', 24), turn('button', (0, 0, 0), [(.0045, .049), (.0045, .057), (.0085, .0585), (.0085, .0625), (.004, .0655)], 'brass', 10)]
    for q in bell: q.location = Vector(P(.011, -.062, .262))
    o.append(part('bell', [group('bellset', bell)], (0, 0, 0)))
    # A small shelf of its own, because not every wall has a sill.
    o += [brick3('board', (0, -.069, .150), (.270, .014, .300), 'wood_walnut', .005)] + [rope(f'arm{s}', [(s * .10, -.170, .006), (s * .10, -.150, .110), (s * .10, -.078, .235)], .0075, 'brass', 3) for s in (-1, 1)]
    return o

def sheet_stretched():
    """One metre from hand to hand, along the front, and 0.80 wide. The game makes it as long as it must be. 0 is in the middle."""
    def at(u, v):
        x, z = .5 - u, (v - .5) * .80; hang = -.105 * (1 - (2 * u - 1) ** 2) * (1 - .35 * (2 * v - 1) ** 2); pull = 1 - .24 * (1 - abs(2 * u - 1)) ** .7 if abs(v - .5) > .3 else 1
        fold = .013 * math.cos(v * 21 + 2.5 * math.sin(u * 5)) * abs(2 * u - 1) ** 1.5 + .008 * math.sin(u * 11 + v * 6); return x, hang + fold, z * pull
    return [sheet('linen', lambda u, v: at(1 - u, v), 14, 10, mat('linen_sheet'), thick=.004)]

def sheet_held():
    """What one person holds up while the other end has nobody. It hangs from two hands. 0 is between them."""
    def at(u, v):
        a = 2 * u - 1; sag = -.055 * (1 - a * a) * (1 - v); wide = .235 * (1 + .30 * v); fold = (.030 * v + .008) * math.cos(a * 11 + .8 * math.sin(v * 3)); return a * wide, sag - .66 * v - .03 * v * math.cos(a * 5), .012 + fold + .05 * v
    return [sheet('linen', at, 18, 9, mat('linen_sheet'), thick=.004)]

def sheet_heap():
    """The bed as the passenger left it: a sheet thrown over the trunk, 0.62 wide."""
    def at(u, v):
        x, t = (2 * u - 1) * .315, v; over = max(0, t - .62) / .38; z = -.150 + .352 * min(t, .62) / .62 + .006 * math.sin(u * 15) * over
        y = .058 + .030 * math.sin(u * 9 + t * 5) * (1 - over) + .022 * math.sin(u * 4 - t * 11 + 1) * (1 - over) - .235 * over ** 1.25 * (1 + .12 * math.sin(u * 7)); edge = max(0, abs(2 * u - 1) - .88) / .12
        return x, y - .05 * edge * (1 - over), z + .024 * over + .009 * over * math.cos(u * 26)
    pillow = join(.02, brick((-.09, .085, -.085), (.135, .024, .062), .022, E(4, 0, 9)), egg((-.09, .092, -.085), (.12, .042, .058), E(0, 0, 9)))
    return [sheet('linen', at, 18, 14, mat('linen_sheet'), thick=.005), carve('pillow', pillow, (-.26, .02, -.18), (.08, .17, .02), mat('cloth_light'), 170, .007)]

def bell_lamp():
    """Over the door, 0.13 out from the wall: a brass arm, a cage and a glass that glows while somebody rings. 0 is on the wall. Part: glass."""
    o = [turn('plate', (0, 0, 0), [(.044, 0), (.045, .006), (.036, .011), (.018, .014)], 'brass', 12, 'front'), rope('arm', [(0, 0, .010), (0, -.004, .046), (0, .026, .074), (0, .044, .074)], .0075, 'brass', 4, 1),
         turn('cup', (0, .040, .074), [(.012, 0), (.032, .006), (.0375, .014), (.0375, .024), (.034, .027)], 'brass', 12), turn('cap', (0, .152, .074), [(.0315, 0), (.0330, .004), (.022, .014), (.008, .019), (.0075, .027), (.0105, .033), (.004, .041)], 'brass', 10)]
    o += [rope(f'cage{k}', [(math.sin(a) * .0345, .062, .074 + math.cos(a) * .0345), (math.sin(a) * .0435, .105, .074 + math.cos(a) * .0435), (math.sin(a) * .0315, .154, .074 + math.cos(a) * .0315)], .0026, 'brass', 2, 0) for k in range(6) for a in (math.pi / 3 * k + .5,)]
    o.append(part('glass', [turn('bulb', (0, 0, 0), [(.026, .064), (.0335, .076), (.0375, .105), (.0340, .134), (.026, .152)], 'bell_glow', 12)], (0, 0, 0)))
    o[-1].location = (0, 0, 0)
    for q in o[-1].children: q.location = Vector(P(0, 0, .074))
    return o

def evidence_stand():
    """What the item on trial stands on, 0.045 high, with a cushion. Parts: for_clock and for_ham, which do not stand by themselves."""
    o = [brick3('board', (0, .013, 0), (.380, .026, .260), 'wood_dark', .009, segs=2), brick3('line', (0, .0265, 0), (.352, .003, .232), 'brass', .001), brick3('cushion', (0, .036, 0), (.340, .018, .220), 'velvet', .008, segs=3)]
    clock = [rope(f'post{s}', [(s * .108, .040, -.004), (s * .108, .213, -.004)], .0072, 'brass', 1) for s in (-1, 1)] + [brick3(f'fork{s}', (s * .108, .2165, -.004), (.026, .007, .120), 'brass', .002) for s in (-1, 1)] + [turn(f'foot{s}', (s * .108, .043, -.004), [(.017, 0), (.015, .005), (.008, .008)], 'brass', 12) for s in (-1, 1)]
    x, y = .0525, .045 + .387; ham = [rope('post', [(x, .040, -.092), (x, y - .02, -.092), (x, y, -.084), (x, y, -.036)], .0080, 'brass', 3), turn('foot', (x, .043, -.092), [(.020, 0), (.018, .005), (.009, .009)], 'brass', 12), rope('hoop', [(x + math.sin(a) * .036, y, math.cos(a) * .036) for a in (2 * math.pi * k / 12 for k in range(13))], .0070, 'brass', 2)]
    return o + [part('for_clock', clock), part('for_ham', ham)]

for piece in (evidence_stand, tray_cloche, soup, passenger_hand, sheet_stretched, sheet_held, sheet_heap, bell_lamp):
    reset()
    export(piece.__name__, make(piece.__name__, piece()), 'Service')
for seat in range(6):
    reset()
    export(f'napkin_{seat}', make(f'napkin_{seat}', napkin(seat)), 'Service')
