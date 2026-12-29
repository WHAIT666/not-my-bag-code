"""Furniture of the first carriage: the cabins Um, Dois and Três, and what every room with bags has.
Sizes are those of content/furniture.json: width, depth out from the wall, height. The first 5 cm behind a wall between rooms are hidden."""
from pecas import *

def hand(name, at, rot=(0, 0, 0)):
    """The hand of a puppet, as big as those of the players: held up at the opening, calling."""
    o = [block(f'{name}palm', -.045, .045, -.05, .05, -.016, .016, 'skin', .012), turned(f'{name}cuff', (0, .05, 0), [(.040, 0), (.044, .07)], 'cloth_light', 8, (-Q, 0, 0), caps=(True, False))]
    for k in (-1, 0, 1): o.append(rod(f'{name}f{k}', [(k * .030, -.045, 0), (k * .034, -.080, .004), (k * .034, -.108, .022)], [.0145, .014, .011], 'skin', 4))
    o.append(rod(f'{name}t', [(.040, .01, .004), (.068, -.030, .014)], [.015, .012], 'skin', 4))
    return part(name, o, at, rot)

def service_curtain():
    """0.80 x 0.12 x 1.20. A passenger waits behind it. The curtains and the hand are parts."""
    o = frame('nich', -.40, .40, 0, 1.2, [(0, .04), (0, .098), (.010, .110), (.052, .110), (.070, .092), (.070, .06)], 'room_wood', 'paint_black', (1, 3))
    o += [strip('ledge', -.36, .36, [(.05, .262), (.106, .270), (.118, .278), (.118, .292), (.110, .298), (.05, .298)], 'wood_light', (2, 3), ends=True)]
    o += frame('under', -.33, .33, .07, .262, [(0, .062), (.03, .062), (.05, .078)], 'room_wood', 'room_wood', (1,))
    o += [rod('rod', [(-.33, -.092, 1.105), (.33, -.092, 1.105)], .008, 'brass_old', 5, False), strip('valance', -.33, .33, [(.090, 1.092), (.100, 1.096), (.100, 1.13), (.07, 1.135)], 'room_wood', (1,))]
    for s in (-1, 1):
        rows = [pleats(min(s * .335, s * .012), max(s * .335, s * .012), z, .062, deep, 5, s > 0) for z, deep in ((-.795, .030), (-.35, .026), (0, .018))]
        o.append(part('curtain_left' if s < 0 else 'curtain_right', [sheet(f'cloth{s}', [[(x - s * .335, y, z) for x, y, z in r] for r in rows], 'velvet_ochre', split=80)], (s * .335, 0, 1.10)))
    bell = [turned('dome', (0, 0, 0), [(.026, 0), (.026, .005), (.022, .018), (.010, .027), (.004, .029), (.004, .036)], 'brass_bright', 8)]
    o += [block('clip', -.29, -.19, .080, .110, .298, .306, 'brass_bright', .003)]
    return o + [part('bell', bell, (.235, -.088, .298)), hand('hand', (0, -.078, .365), (-Q, 0, 0))]

def service_hatch():
    """0.50 x 0.08 x 0.50. The flap turns on its left side, and behind it there is only dark."""
    o = frame('hat', -.25, .25, 0, .5, [(0, .045), (0, .066), (.008, .074), (.040, .074), (.055, .066), (.055, .056)], 'room_wood', 'paint_black', (1, 3))
    flap = [group('door', frame('flap', 0, .38, -.19, .19, [(0, .0), (0, .010), (.045, .010), (.052, .004), (.060, .004), (.085, .010)], 'room_wood', 'room_wood', (1,)))]
    flap += [turned('knob', (.355, -.010, 0), [(.010, 0), (.007, .004), (.010, .007)], 'brass_bright', 6, (Q, 0, 0), caps=(False, True))]
    for z in (-.13, .13): o.append(block(f'hinge{z}', -.215, -.185, .066, .079, .25 + z - .025, .25 + z + .025, 'brass_old', 0))
    return o + [part('flap', flap, (-.19, -.060, .25))]

def berth_upper():
    """1.90 x 0.75 x 0.40, folded up under the ceiling. Seen mostly from below."""
    hull = [(.0, .004), (.52, .004), (.62, .022), (.69, .062), (.728, .12), (.735, .19), (.735, .25)]
    o = [strip('hull', -.94, .94, hull, 'room_wood', smooth=True, ends=True), strip('lip', -.95, .95, [(.70, .25), (.744, .252), (.75, .262), (.744, .275), (.70, .278)], 'room_wood', (1, 2), ends=True)]
    # Panels let into the bottom.
    for a, b in ((-.88, -.30), (-.27, .27), (.30, .88)): o.append(group('below', frame(f'pan{a}', a, b, .09, .48, [(0, -.0035), (.012, .002), (.024, .002), (.034, -.003)], 'room_wood', 'room_wood', (1,)), (0, 0, 0), (Q, 0, 0)))
    for x in (-.62, .62):
        path = [(.735 + .004, .25), (.735 + .004, .12), (.695, .056), (.625, .017), (.52, -.0), (.03, .0)]
        o.append(quads(f'strap{x}', [(x + d, -y, z) for y, z in path for d in (-.024, .024)], [(2 * i + 2, 2 * i + 3, 2 * i + 1, 2 * i) for i in range(5)], 'leather'))
        o += [*frame(f'buck{x}', x - .034, x + .034, .135, .195, [(0, .739), (0, .746), (.010, .746)], 'brass_old'), block(f'plate{x}', x - .035, x + .035, .02, .09, .0, .008, 'brass_old', 0)]
    o.append(quads('inlay', [(x, -.7365, z) for z in (.218, .224) for x in (-.9, .9)], [(0, 1, 3, 2)], 'brass_old'))
    # Bedding rolled behind the lip, and the curtain on its rail.
    o += [turned('roll', (-.86, -.56, .275), [(.03, 0), (.10, .02), (.105, .5), (.10, 1.0), (.03, 1.02)], 'cloth_light', 9, (0, Q, 0)), turned('blanket', (-.62, -.56, .278), [(.109, 0), (.109, .16)], 'room_cloth', 9, (0, Q, 0), caps=(False, False))]
    o.append(rod('rail', [(-.94, -.735, .385), (.94, -.735, .385)], .010, 'brass_old', 6))
    for s in (-1, 1): o += [rod(f'post{s}', [(s * .93, -.735, .27), (s * .93, -.735, .385)], .008, 'brass_old', 5, False)]
    o.append(sheet('curtain', [pleats(.42, .92, z, .722, .024, 7) for z in (.283, .38)], 'room_cloth', split=80))
    return o

def berth_ladder():
    """0.40 x 0.08 x 1.90, hooked on the wall. The rungs are worn in the middle, where feet go."""
    o = []
    for s in (-1, 1): o += [shell(f'side{s}', *sorted((s * .16, s * .198)), .042, .078, .03, 1.84, 'room_wood', .007), block(f'foot{s}', *sorted((s * .156, s * .2)), .040, .080, 0, .045, 'leather_dark', 0)]
    for k in range(6):
        z = .22 + k * .30; o += [rod(f'rung{k}', [(-.165, -.060, z), (.165, -.060, z)], .015, 'wood_worn' if k < 3 else 'wood_light', 6, False)]
    return o + [rod('hook', [(-.18, -.044, 1.80), (-.18, -.050, 1.885), (.18, -.050, 1.885), (.18, -.044, 1.80)], .010, 'brass_old', 4, False)]

def bowler(name, at, rot=(0, 0, 0)):
    o = [turned(f'{name}h', (0, 0, 0), [(.118, .016), (.128, .006), (.112, .0), (.088, .006), (.087, .05), (.074, .086), (.040, .106)], 'paint_black', 12, scale=(.92, 1.08, 1), caps=(False, True)),
         turned(f'{name}b', (0, 0, 0), [(.0895, .010), (.0895, .032)], 'velvet', 12, scale=(.92, 1.08, 1), caps=(False, False))]
    return group(name, o, at, rot)

def sofa_cabin():
    """1.05 x 0.55 x 0.95, with a hat that somebody forgot."""
    X = .525
    o = [shell('plinth', -X + .02, X - .02, .02, .50, .10, .27, 'room_wood', .008), *frame('front', -X + .07, X - .07, .125, .245, [(0, .5005), (.012, .508), (.022, .502)], 'room_wood', None, (0,))]
    o += legs('leg', X - .05, .06, .46, .11, .026, 'room_wood', ((.6, 0), (1, .5), (.8, 1)), 6)
    o += [cushion(f'seat{s}', *sorted((s * .004, s * (X - .075))), .10, .535, .265, .43, 'room_cloth', .035, .022) for s in (-1, 1)]
    # Back: a wooden frame, worn on top where hands hold on.
    o += [shell('backboard', -X + .015, X - .015, .0, .075, .27, .90, 'room_wood', .010), strip('top', -X, X, [(.0, .885), (.085, .890), (.100, .905), (.100, .930), (.080, .948), (.0, .950)], 'room_wood', (2, 3), ends=True)]
    n = 16; o.append(sheet('back', [[(-X + .075 + (2 * X - .15) * i / n, -(out + (.026 if i % 2 else 0)), z) for i in range(n + 1)] for z, out in ((.40, .125), (.62, .118), (.84, .088), (.878, .070))], 'room_cloth', split=100))
    for s in (-1, 1):
        a, b = sorted((s * (X - .075), s * X))
        o += [shell(f'arm{s}', a, b, .0, .50, .10, .56, 'room_wood', .010), cushion(f'pad{s}', a + .003, b - .003, .07, .50, .55, .615, 'room_cloth', .022, .010)]
        o += [turned(f'scroll{s}', (s * (X - .0375), -.497, .575), [(.036, 0), (.036, .010), (.022, .020)], 'room_wood', 8, (Q, 0, 0), caps=(False, True))]
    o += [diamond_(f'nail{k}', -X + .10 + k * (2 * X - .2) / 7, -.502, .258, .009) for k in range(8)]
    return o + [bowler('hat', (.24, -.33, .452), (math.radians(4), math.radians(-6), .5))]

def portrait():
    """0.65 x 0.04 x 0.60. A director of the line, very serious."""
    o = frame('fr', -.325, .325, 0, .6, [(0, .004), (.012, .038), (.050, .034), (.066, .014)], 'brass_old', 'paint_petrol')
    f = lambda n, pts, mt, y: quads(n, [(x, -y, z) for x, z in pts], [tuple(range(len(pts)))], mt)
    return o + [f('coat', [(-.22, .066), (.22, .066), (.13, .22), (-.13, .22)], 'paint_black', .0150), f('shirt', [(0, .09), (.050, .235), (-.050, .235)], 'paint_white', .0155),
        f('head', [(-.045, .215), (.045, .215), (.070, .27), (.066, .40), (-.066, .40), (-.070, .27)], 'skin', .0160), f('moustache', [(-.062, .268), (.062, .268), (0, .305)], 'wood_dark', .0165),
        f('crown', [(-.082, .39), (.082, .39), (.060, .50), (-.060, .50)], 'paint_black', .0170), f('brim', [(-.115, .375), (.115, .375), (.105, .393), (-.105, .393)], 'paint_black', .0175)]

def book(name, x0, x1, y0, y1, z0, z1, material):
    return [block(f'{name}c', x0, x1, y0, y1, z0, z1, material, 0)]

def console_small():
    """0.60 x 0.38 x 0.70, under the window."""
    o = [shell('top', -.30, .30, .0, .38, .668, .70, 'room_wood', .010, bottom=True), shell('apron', -.27, .27, .02, .345, .565, .668, 'room_wood', .006, bottom=True), shell('shelf', -.265, .265, .03, .335, .170, .192, 'room_wood', .006, bottom=True)]
    o += frame('drawer', -.20, .20, .582, .655, [(0, .346), (.0, .353), (.008, .356)], 'room_wood', 'room_wood', (1,)) + [turned('knob', (0, -.356, .618), [(.006, 0), (.006, .008), (.013, .012), (.009, .020)], 'brass_bright', 7, (Q, 0, 0), caps=(False, True))]
    o += legs('leg', .252, .045, .325, .565, .024, 'room_wood', ((.5, 0), (.62, .08), (1, .9), (1, 1)), 4)
    o += book('a', -.20, -.03, .10, .30, .192, .226, 'leather') + book('b', -.19, -.04, .11, .29, .226, .256, 'paint_bordeaux') + book('c', .05, .085, .09, .28, .192, .335, 'leather_dark') + book('d', .088, .118, .08, .29, .192, .36, 'room_paint') + book('e', .121, .16, .09, .28, .192, .345, 'paint_cream')
    return o + [quads('cloth', [(-.13, -.001, .7006 - .0002), (.13, -.001, .7004), (.13, -.3795, .7004), (-.13, -.3795, .7004)], [(0, 3, 2, 1)], 'room_cloth')]

def linen_trunk():
    """0.60 x 0.35 x 0.40. People take the folded sheet from here: it is a part, and so is the lid."""
    x, y0, y1 = .282, .010, .336
    o = [shell('body', -x, x, y0, y1, .02, .285, 'room_paint', .008, back=True)]
    lid = [shell('lidbox', -x - .004, x + .004, .0, .330, .0, .062, 'room_paint', .014, back=True)]
    def corner(sx, y, z0, z1, home, name): home.append(shell(name, *sorted((sx * (x - .030), sx * (x + .0065))), *y, z0, z1, 'brass_old', .004, back=True, worn=False))
    for s in (-1, 1):
        for k, y in enumerate(((y0 - .004, y0 + .030), (y1 - .030, y1 + .005))): corner(s, y, .016, .062, o, f'co{s}{k}')
        o.append(rod(f'grip{s}', [(s * (x + .001), -.115, .19), (s * (x + .009), -.135, .172), (s * (x + .009), -.215, .172), (s * (x + .001), -.235, .19)], .007, 'leather', 4, False))
    for a in (-.17, .17):
        o.append(strip(f'slat{a}', a - .022, a + .022, [(y1, .02), (y1 + .007, .024), (y1 + .007, .285)], 'wood_light', (), ends=True))
        lid.append(quads(f'lidslat{a}', [(a + d, -y, z) for y, z in ((.335, .0), (.335, .056), (.322, .068), (.010, .068), (-.002, .056)) for d in (-.022, .022)], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(4)], 'wood_light'))
    o += [strip('band', -x - .002, x + .002, [(y1, .262), (y1 + .005, .264), (y1 + .005, .282), (y1, .284)], 'brass_old'), block('lock', -.032, .032, y1, y1 + .009, .205, .268, 'brass_bright', 0), turned('foot', (0, -.175, 0), [(.2, 0), (.2, .02)], 'paint_black', 4, scale=(1.3, .75, 1), caps=(False, False))]
    o.append(part('lid', lid, (0, -y0, .285)))
    # Folded in three, with the round of each fold in front.
    fold = [strip(f'fold{k}', -.165 + k * .006, .168 - k * .004, [(-.100, k * .0145), (.092, k * .0145), (.103 - k * .004, k * .0145 + .0035), (.103 - k * .004, k * .0145 + .0100), (.092, k * .0145 + .0135), (-.100, k * .0145 + .0135)], 'linen', ends=True) for k in range(3)] + [quads('hem', [(-.153, -.045, .0436), (.160, -.045, .0436), (.160, -.062, .0436), (-.153, -.062, .0436)], [(0, 3, 2, 1)], 'room_cloth')]
    return o + [part('sheet', fold, (0, -.175, .3555))]

def card(name, x, y, z, turn, face=None):
    """One playing card, 9 cm long: backs are red, and a face shows one big pip."""
    c, s = math.cos(turn), math.sin(turn); at = lambda a, b, h=0: (x + a * c - b * s, y + a * s + b * c, z + h)
    o = [quads(name, [at(-.031, -.045), at(.031, -.045), at(.031, .045), at(-.031, .045)], [(0, 1, 2, 3)], 'paint_white' if face else 'paint_bordeaux')]
    if face: o.append(quads(f'{name}pip', [at(-.013, 0, .0006), at(0, -.019, .0006), at(.013, 0, .0006), at(0, .019, .0006)], [(0, 1, 2, 3)], face))
    return o

def card_table():
    """0.60 x 0.60 x 0.72. The game stopped in the middle, and one of them was winning."""
    o = [shell('top', -.30, .30, .0, .60, .655, .688, 'room_wood', .010, back=True), top('felt', -.255, .255, .045, .555, .6884, 'velvet_green'), shell('apron', -.265, .265, .035, .565, .585, .655, 'room_wood', .004, back=True)]
    o += legs('leg', .24, .06, .54, .60, .030, 'room_wood', ((.55, 0), (.45, .05), (.95, .92), (1, 1)), 4)
    z = .6892
    for k, (x, y, t) in enumerate(((-.11, -.47, .35), (-.085, -.475, .12), (-.06, -.47, -.12), (-.035, -.46, -.34))): o += card(f'near{k}', x, y, z + k * .0006, t)
    for k, (x, y, t) in enumerate(((.12, -.12, 2.8), (.09, -.13, 3.1), (.06, -.125, 3.4))): o += card(f'far{k}', x, y, z + k * .0006, t)
    for k, (x, y, t, f) in enumerate(((-.07, -.31, .1, 'paint_red'), (.0, -.30, -.15, 'paint_black'), (.07, -.32, .3, 'paint_red'))): o += card(f'open{k}', x, y, z, t, f)
    o += [block('deck', .135, .195, .27, .36, z - .001, z + .014, 'paint_bordeaux', 0), top('decktop', .137, .193, .272, .358, z + .0143, 'paint_white')]
    o += [turned('ashtray', (-.20, -.20, z), [(.040, 0), (.048, .016), (.044, .024), (.034, .010)], 'glass_bottle', 7, caps=(False, True)), rod('cigar', [(-.185, -.19, z + .021), (-.13, -.165, z + .024)], .0055, 'leather_dark', 4)]
    # The stake: a small pile of coins for whoever was winning.
    for k, (x, y) in enumerate(((.20, -.46), (.215, -.490), (.180, -.49))): o.append(turned(f'coin{k}', (x, y, z), [(.013, 0), (.013, .006 + .005 * k)], 'brass_bright', 6, caps=(False, True)))
    return o

def stool_cabin():
    """0.38 x 0.38 x 0.45, without a back, or it would hide the bag beside it."""
    y = -.19; o = [turned('seat', (0, y, .36), [(.170, 0), (.186, .015), (.186, .050), (.150, .080), (.05, .090)], 'room_cloth', 12, caps=(False, True), smooth=60)]
    o.append(turned('band', (0, y, .345), [(.172, 0), (.178, .018)], 'room_wood', 12, caps=(False, False)))
    for k in range(4): a = math.pi / 4 + Q * k; o.append(rod(f'leg{k}', [(math.cos(a) * .165, y + math.sin(a) * .165, 0), (math.cos(a) * .120, y + math.sin(a) * .120, .36)], [.012, .019], 'room_wood', 4, False))
    ring = [(math.cos(a) * .148, y + math.sin(a) * .148, .13) for a in (math.pi / 4 + Q * k for k in range(5))]
    return o + [rod(f'bar{k}', [ring[k], ring[k + 1]], .009, 'wood_worn', 3, False) for k in range(4)]

def coat_hooks():
    """0.60 x 0.12 x 0.30: a board with four hooks. What hangs on it is not the same in both places."""
    o = [shell('board', -.30, .30, .050, .068, .195, .285, 'room_wood', .008, bottom=True)]
    for k in range(4):
        x = -.225 + k * .15; o.append(rod(f'hook{k}', [(x, -.066, .255), (x, -.100, .240), (x, -.108, .272)], [.008, .006, .008], 'brass_bright', 4))
    def scarf(name, x, w, z0, material):
        rows = [[(x + (i / 4 - .5) * w * k, -.074 - (.016 if i % 2 else 0) - out, z) for i in range(5)] for z, k, out in ((z0, 1, 0), (.12, .95, .006), (.215, .78, .018), (.252, .35, .016))]
        return sheet(name, rows, material, split=80)
    hat = [turned('crown', (-.13, -.070, .155), [(.076, 0), (.074, .020), (.060, .036), (.02, .043)], 'cloth_ash', 10, (Q, 0, 0), caps=(False, True)), turned('brim', (-.13, -.066, .155), [(.112, .004), (.076, .008)], 'cloth_ash', 10, (Q, 0, 0), caps=(False, False)),
        turned('ribbon', (-.13, -.070, .155), [(.0775, .003), (.0768, .014)], 'paint_black', 10, (Q, 0, 0), caps=(False, False))]
    first = [*hat, scarf('sc0', .08, .11, .004, 'room_cloth')]
    second = [scarf('cape', -.17, .20, .002, 'cloth_dark'), scarf('towel', .075, .10, .03, 'cloth_light'), rod('stick', [(.235, -.085, .005), (.235, -.085, .270)], .008, 'wood_dark', 4)]
    return o + [part('only_0', first), part('only_1', second)]

def washstand():
    """0.60 x 0.45 x 0.85: jug and basin on marble, a cupboard under them, and a towel on its side."""
    o = [shell('body', -.27, .27, .02, .40, .08, .60, 'room_wood', .008), shell('foot', -.25, .25, .04, .37, 0, .08, 'paint_black', .004)]
    for s in (-1, 1): o += frame(f'door{s}', *sorted((s * .008, s * .255)), .11, .47, [(0, .4005), (.0, .408), (.040, .408), (.048, .402), (.058, .402), (.080, .407)], 'room_wood', 'room_wood', (1,))
    o += frame('drawer', -.255, .255, .485, .585, [(0, .4005), (0, .408), (.010, .411)], 'room_wood', 'room_wood', (1,))
    o += [turned(f'knob{x}{z}', (x, -.408, z), [(.005, 0), (.011, .010), (.007, .018)], 'brass_bright', 6, (Q, 0, 0), caps=(False, True)) for x, z in ((-.035, .30), (.035, .30), (-.12, .535), (.12, .535))]
    o += [shell('marble', -.30, .30, .0, .45, .60, .632, 'enamel', .008), strip('back', -.30, .30, [(.022, .632), (.022, .72), (.014, .735), (.0, .735)], 'enamel', ends=True)]
    o += [turned('basin', (-.08, -.235, .632), [(.060, 0), (.140, .055), (.158, .074), (.148, .076), (.115, .040), (.05, .018)], 'enamel', 12, caps=(False, True)), disc('water', -.08, -.235, .632 + .046, .121, 'glass_bottle', 12)]
    jug = [(.050, 0), (.074, .030), (.082, .075), (.064, .130), (.042, .165), (.058, .214)]
    o += [turned('jug', (.195, -.20, .634), jug, 'enamel', 10, caps=(False, False)), turned('jugin', (.195, -.20, .634), [(.056, .213), (.040, .165)], 'paint_petrol', 10, caps=(False, True)), turned('jugline', (.195, -.20, .634), [(.0832, .062), (.0835, .085)], 'paint_petrol', 10, caps=(False, False)),
        rod('ear', [(.205, -.255, .820), (.212, -.312, .800), (.206, -.272, .700)], .008, 'enamel', 4, False)]
    o += [block('soap', .02, .075, .37, .405, .632, .650, 'paint_ochre', 0), quads('cloth', [(x, -y, z) for y, z in ((.449, .47), (.449, .6335), (.36, .6335)) for x in (.12, .25)], [(0, 1, 3, 2), (2, 3, 5, 4)], 'linen')]
    return o

def mirror_dull():
    """0.50 x 0.08 x 0.65, so old that it shows nothing but light: nobody may see who is behind them."""
    o = frame('mi', -.25, .25, .03, .60, [(0, .03), (.006, .066), (.034, .070), (.050, .050)], 'room_wood', 'mirror', (1,))
    o += [quads('crest', [(-.13, -.060, .598), (.13, -.060, .598), (.075, -.060, .632), (0, -.060, .648), (-.075, -.060, .632)], [(0, 1, 2, 3, 4)], 'room_wood'), diamond_('stud', 0, -.0605, .620, .014)]
    # Spots where the silver has gone.
    for k, (x, z, r) in enumerate(((-.185, .095, .020), (.180, .535, .026), (.190, .100, .012))): o.append(quads(f'spot{k}', [(x + r * math.cos(a), -.0505, z + r * .8 * math.sin(a)) for a in (2 * math.pi * i / 6 for i in range(6))], [tuple(range(6))], 'wood_dark'))
    return o + [block(f'arm{s}', *sorted((s * .20, s * .235)), .0, .050, 0, .05, 'brass_old', 0) for s in (-1, 1)]

def towel_rail():
    """0.40 x 0.10 x 0.15, and half of it is in the wall."""
    o = [rod('rail', [(-.185, -.088, .125), (.185, -.088, .125)], .008, 'brass_bright', 5, False)]
    for s in (-1, 1): o += [rod(f'arm{s}', [(s * .165, -.050, .125), (s * .165, -.088, .125)], .007, 'brass_old', 3, False), block(f'plate{s}', s * .165 - .02, s * .165 + .02, .050, .058, .100, .148, 'brass_old', 0)]
    n = 6; path = ((.0965, .002), (.0965, .118), (.0975, .134), (.080, .136)); wave = lambda i: .002 * (1 if i % 2 else -1)
    v = [(-.12 + .24 * i / n, -(y + (wave(i) if z < .11 else 0)), z) for y, z in path for i in range(n + 1)]; w = n + 1
    o.append(quads('towel', v, [(j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i) for j in range(3) for i in range(n)], 'linen', smooth=True))
    return o + [flat('stripe', -.1205, .1205, .028, .045, .0988, 'room_cloth')]

def make(piece): reset(); export(piece.__name__, group(piece.__name__, piece()), 'Furniture')
for piece in (service_curtain, service_hatch, berth_upper, berth_ladder, sofa_cabin, portrait, console_small, card_table, stool_cabin, coat_hooks, washstand, mirror_dull, towel_rail): make(piece)
reset()
export('linen_trunk', group('linen_trunk', linen_trunk()), 'Furniture')
