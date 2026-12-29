import math, random
from base import *
V = Vector
def M():
    """Short names of this scene for the materials of palette.json."""
    return {k: mat(v) for k, v in dict(walnut='wood_walnut', dark='wood_dark', light='wood_light', pale='skin', green='paint_green', cream='paint_cream', black='paint_black',
        white='paint_white', red='paint_red', beak='paint_ochre', bordeaux='velvet', carpet='velvet', coat='cloth_dark', shirt='cloth_light', leather='leather', strap='leather_dark',
        brass='brass', steel='iron', paper='paper', feather='feather', glass='glass', bulb='glass_glow').items()}

def chicken(m):
    o = [lathe('body', (0, 0, .20), [(.02, -.115), (.085, -.10), (.135, -.045), (.145, .01), (.12, .07), (.07, .115), (.02, .13)], m['feather'], 18, rot=(math.radians(62), 0, 0), scale=(.86, 1, 1.18), sub=1)]
    o.append(limb('neck', (0, -.10, .25), (0, -.155, .40), .062, .036, m['feather']))
    o.append(ball('head', (0, -.165, .425), .043, m['feather'], (1, 1.1, 1)))
    o.append(lathe('beak', (0, -.205, .42), [(.017, 0), (.011, .022), (.001, .042)], m['beak'], 8, rot=(math.radians(100), 0, 0)))
    for i, (y, z, r) in enumerate(((-.185, .468, .013), (-.165, .478, .017), (-.143, .472, .014))): o.append(ball(f'comb{i}', (0, y, z), r, m['red'], (.45, 1, 1.25), 10))
    o.append(ball('wattle', (0, -.2, .388), .013, m['red'], (.6, .8, 1.5), 10))
    for s in (-1, 1):
        o.append(ball(f'eye{s}', (s * .037, -.18, .435), .0085, m['black'], n=10))
        o.append(ball(f'wing{s}', (s * .112, .015, .215), .1, m['feather'], (.28, 1.1, .7), 14))
        o.append(tube(f'leg{s}', [(s * .045, .01, .1), (s * .047, 0, .05), (s * .047, .004, .008)], .0085, m['beak']))
        for k in (-.5, 0, .5): o.append(tube(f'toe{s}{k}', [(s * .047, .004, .008), (s * .047 + k * .045, -.045, .006)], .006, m['beak']))
    for k in range(5): o.append(ball(f'tail{k}', ((k - 2) * .018, .165 - abs(k - 2) * .01, .30 - abs(k - 2) * .012), .062, m['feather'], (.16, .55, 1.15), 10))
    return group('chicken', o)

def bottle(m, glass='glass_bottle'):
    g = mat(glass)
    return group('bottle', [lathe('b', (0, 0, 0), [(.032, 0), (.037, .006), (.037, .16), (.03, .19), (.0135, .222), (.0135, .272), (.0165, .274), (.0165, .288), (.0125, .289)], g, 24),
        lathe('l', (0, 0, .055), [(.0376, 0), (.0376, .075)], m['cream'], 24), lathe('w', (0, 0, .255), [(.0178, 0), (.0178, .036), (.013, .042)], m['bordeaux'], 16)])

def cuckoo(m):
    o = [box('case', (0, 0, .23), (.24, .14, .28), m['walnut'], .01), lathe('dial', (0, -.075, .22), [(.075, 0), (.075, .012), (.068, .016)], m['cream'], 28, rot=(math.radians(90), 0, 0)),
         lathe('rim', (0, -.074, .22), [(.084, 0), (.084, .014), (.075, .02), (.073, .012)], m['brass'], 28, rot=(math.radians(90), 0, 0))]
    for s in (-1, 1): o.append(box(f'roof{s}', (s * .083, -.01, .425), (.215, .2, .024), m['dark'], .006, (0, s * math.radians(42), 0)))
    o.append(box('door', (0, -.076, .36), (.06, .012, .06), m['bordeaux'], .004)); o.append(ball('bird', (0, -.1, .362), .02, m['beak'], (.8, 1.2, .9), 12))
    for a, L, w in ((.9, .048, .006), (-1.4, .062, .005)): o.append(box(f'hand{a}', (math.sin(a) * L / 2, -.094, .22 + math.cos(a) * L / 2), (w, .003, L), m['black'], .001, (0, a, 0)))
    for x in (-.05, .05):
        o.append(tube(f'chain{x}', [(x, -.02, .1), (x, -.02, .03)], .003, m['brass'])); o.append(lathe(f'cone{x}', (x, -.02, -.05), [(.006, 0), (.017, .012), (.019, .06), (.007, .085)], m['brass'], 12))
    return group('cuckoo', o)

def suitcase(m, shell='leather', open_=0):
    """Hollow, 72 x 46 x 33.5 cm. The lid is a part of its own and turns around the hinge at the back."""
    X, Y, H, L = .36, .23, .255, mat(shell); size = (.72, .46); wide = (.725, .465); lid_at = (0, -Y, 0)
    corner = lambda c: abs(c.x) > X - .061 and abs(c.y) > Y - .061
    def cap(name, at, profile):
        o = loft(name, at, wide, .0375, profile, m['brass'], cuts=.0625, keep=corner, cap=(False, False))
        t = o.modifiers.new('t', 'SOLIDIFY'); t.thickness = .003; return o
    def rivets(name, at, z):
        dome = [(.0065, 0), (.0055, .0022), (.0025, .0036)]; q = math.pi / 2
        return [lathe(f'{name}{x:.2f}{y:.2f}{k}', (at[0] + p[0], at[1] + p[1], z), dome, m['brass'], 8, rot=r) for x in (-1, 1) for y in (-1, 1)
                for k, p, r in ((0, (x * (X - .045), y * (Y + .002)), (-y * q, 0, 0)), (1, (x * (X + .002), y * (Y - .045)), (0, x * q, 0)))]
    def stitches(name, x, spots, flat):
        size = (.0016, .0075, .0014) if flat else (.0016, .0014, .0075)
        return [box(f'{name}{x:.2f}{s}{i}', (x + s * .0155, y, z), size, m['shirt'], 0) for s in (-1, 1) for i, (y, z) in enumerate(spots)]

    o = [loft('shell', (0, 0, 0), size, .035, [(.03, 0), (.009, .009), (0, .03), (0, .25), (.002, H), (.012, H)], L, cap=(True, False)),
         loft('lining', (0, 0, 0), size, .035, [(.012, H), (.014, .25), (.016, .024), (.024, .014)], m['bordeaux'], cap=(False, True)),
         cap('caps', (0, 0, 0), [(.03, -.0015), (.009, .0075), (0, .029), (0, .06)]), *rivets('rivet', (0, 0), .042)]
    lid = [loft('lidshell', lid_at, size, .035, [(.012, 0), (.002, 0), (0, .005), (0, .05), (.009, .071), (.03, .08)], L, cap=(False, True)),
           loft('lidlining', lid_at, size, .035, [(.024, .066), (.016, .056), (.014, .005), (.012, 0)], m['bordeaux'], cap=(True, False)),
           cap('lidcaps', lid_at, [(0, .02), (0, .051), (.009, .0725), (.03, .0815)]), *rivets('lidrivet', (0, -Y), .036)]
    for x in (-.24, .24):
        o.append(band(f'strap{x}', x, [(-Y, .25), (-Y, .03), (-Y + .009, .009), (-Y + .03, 0), (Y - .03, 0), (Y - .009, .009), (Y, .03), (Y, .25)], .042, .005, m['strap']))
        lid.append(band(f'lidstrap{x}', x, [(0, .005), (0, .05), (-.009, .071), (-.03, .08), (-.43, .08), (-.451, .071), (-.46, .05), (-.46, .005)], .042, .005, m['strap']))
        o += stitches('stitch', x, [(-Y - .0052, .04 + i * .0135) for i in range(9)], False); lid += stitches('lidstitch', x, [(-.045 - i * .0137, .0852) for i in range(28)], True)
        for dx, dz, sx, sz in ((0, -.022, .06, .007), (0, .022, .06, .007), (-.0275, 0, .007, .051), (.0275, 0, .007, .051), (0, 0, .005, .046)):
            o.append(box(f'buckle{x}{dx}{dz}', (x + dx, -Y - .009, .2 + dz), (sx, .007, sz), m['brass'], .002))
    for x in (-.15, .15):
        o.append(box(f'lock{x}', (x, -Y - .003, .222), (.05, .008, .05), m['brass'], .003)); o.append(lathe(f'key{x}', (x, -Y - .006, .212), [(.009, 0), (.009, .003), (.006, .005)], m['steel'], 12, rot=(math.pi / 2, 0, 0)))
        lid.append(box(f'hasp{x}', (x, -.46 - .005, .012), (.03, .009, .05), m['brass'], .003))
        o.append(box(f'mount{x}', (x * .5, -Y - .003, .165), (.028, .008, .036), m['brass'], .003))
    o.append(box('slat', (0, -Y - .003, .068), (.425, .014, .05), m['light'], .004))
    for y in (-.315, -.145): lid.append(box(f'lidslat{y}', (0, y, .083), (.425, .062, .014), m['light'], .004))
    # Dark piping where the two halves meet, as a saddler would close the seam.
    for name, z, home, at in (('piping', H - .004, o, (0, 0, 0)), ('lidpiping', .004, lid, lid_at)):
        home.append(loft(name, at, (.727, .467), .0385, [(.003, z - .0035), (.0008, z - .0022), (0, z), (.0008, z + .0022), (.003, z + .0035)], m['strap'], cap=(False, False)))
    o.append(tube('handle', [(-.075, -Y - .004, .165), (-.06, -Y - .045, .168), (.06, -Y - .045, .168), (.075, -Y - .004, .165)], .0105, m['strap']))
    o.append(box('label', (0, -Y - .001, .213), (.11, .003, .042), m['paper'], 0, (0, math.radians(2), 0)))
    o.append(part('lid', lid, (0, Y, H), (-open_, 0, 0)))
    return group('suitcase', o)

def hand(m, at, side, fingers_down=True):
    o = [ball('palm', at, .056, m['pale'], (.62, .9, 1.05), 14)]
    x, y, z = at; d = -1 if fingers_down else 1
    for k in range(3): o.append(limb(f'f{k}', (x, y + (k - 1) * .032, z + d * .045), (x - side * .012, y + (k - 1) * .036, z + d * .108), .0165, .0135, m['pale'], 10))
    o.append(limb('thumb', (x - side * .01, y - .045, z), (x - side * .012, y - .088, z + d * .045), .0165, .0135, m['pale'], 10)); return o

def puppet(m, coat='coat', hat='bowler', holding=None, scarf='bordeaux', trousers='black'):
    c, p = m[coat], m['pale']; o = []
    # Head: a turned wooden egg with a hinged jaw, carved nose and painted eyes.
    o.append(lathe('head', (0, 0, 1.545), [(.03, -.115), (.075, -.10), (.102, -.05), (.114, .01), (.112, .06), (.09, .115), (.05, .145), (.01, .155)], p, 28, scale=(.92, 1, 1), sub=1))
    o.append(box('jaw', (0, -.083, 1.462), (.078, .05, .052), p, .014)); 
    for s in (-1, 1):
        o.append(box(f'jawline{s}', (s * .043, -.088, 1.468), (.004, .052, .066), m['dark'], .001))
        o.append(ball(f'eyew{s}', (s * .041, -.099, 1.575), .0225, m['white'], (1, .5, 1.12), 16)); o.append(ball(f'eyeb{s}', (s * .039, -.1105, 1.572), .0095, m['black'], (1, .5, 1.15), 12))
        o.append(box(f'lid{s}', (s * .041, -.112, 1.594), (.05, .016, .013), p, .004, (0, s * .12, 0))); o.append(box(f'brow{s}', (s * .042, -.113, 1.623), (.05, .013, .0115), m['dark'], .004, (0, s * -.2, 0)))
        o.append(ball(f'ear{s}', (s * .108, .004, 1.55), .028, p, (.4, .8, 1.2), 12)); o.append(ball(f'cheek{s}', (s * .066, -.083, 1.522), .021, mat('skin_blush'), (.9, .35, .9), 12))
    o.append(lathe('nose', (0, -.103, 1.545), [(.021, 0), (.0185, .028), (.021, .05), (.011, .064)], p, 14, rot=(math.radians(82), 0, 0)))
    o.append(box('moustache', (0, -.118, 1.505), (.1, .02, .019), m['dark'], .008))
    o.append(limb('neck', (0, 0, 1.36), (0, 0, 1.45), .046, .042, p)); o.append(lathe('scarf', (0, 0, 1.345), [(.078, 0), (.092, .018), (.088, .05), (.06, .066)], m[scarf], 20))
    # Body: a coat cut from simple turned shapes, wide at the shoulders.
    o.append(lathe('torso', (0, 0, .80), [(.165, -.16), (.178, -.05), (.158, .10), (.168, .24), (.193, .40), (.187, .47), (.13, .545), (.06, .575)], c, 28, scale=(1.08, .72, 1), sub=1))
    o.append(box('shirt', (0, -.128, 1.235), (.085, .02, .17), m['shirt'], .01, (math.radians(-9), 0, 0))); o.append(box('tie', (0, -.142, 1.225), (.03, .014, .15), m[scarf], .006, (math.radians(-9), 0, 0)))
    for s in (-1, 1): o.append(box(f'lapel{s}', (s * .056, -.137, 1.20), (.045, .016, .24), m['black'], .006, (math.radians(-9), s * .24, 0)))
    for k in range(3): o.append(ball(f'button{k}', (.0, -.136 + k * .003, 1.05 - k * .085), .0125, m['brass'], (1, .5, 1), 12))
    for s in (-1, 1):
        o.append(limb(f'thigh{s}', (s * .085, 0, .68), (s * .092, -.008, .40), .076, .058, m[trousers])); o.append(ball(f'knee{s}', (s * .092, -.008, .395), .058, m[trousers], n=14))
        o.append(limb(f'shin{s}', (s * .092, -.008, .39), (s * .096, .004, .095), .056, .045, m[trousers])); o.append(box(f'shoe{s}', (s * .098, -.045, .045), (.098, .265, .088), m['leather'], .032, taper=.86))
        o.append(ball(f'shoulder{s}', (s * .205, 0, 1.28), .074, c, n=16))
    if holding:
        for s in (-1, 1):
            e = (s * .285, -.03, 1.03); h = (s * .125, -.30, 1.04)
            o.append(limb(f'upper{s}', (s * .21, 0, 1.27), e, .06, .05, c)); o.append(ball(f'elbow{s}', e, .052, c, n=14)); o.append(limb(f'fore{s}', e, (s * .16, -.24, 1.03), .05, .043, c))
            o.append(limb(f'cuff{s}', (s * .175, -.215, 1.03), (s * .152, -.255, 1.034), .048, .048, m['shirt'], round_=False))
            o += [x for x in (group(f'hand{s}', hand(m, (0, 0, 0), s, False), h, (math.radians(-20), 0, s * math.radians(25))),)]
        o.append(group('held', [holding], (0, -.315, .985)))
    else:
        for s in (-1, 1):
            e = (s * .262, .012, 1.02); w = (s * .272, -.045, .80)
            o.append(limb(f'upper{s}', (s * .21, 0, 1.27), e, .06, .05, c)); o.append(ball(f'elbow{s}', e, .052, c, n=14)); o.append(limb(f'fore{s}', e, w, .05, .043, c))
            o.append(limb(f'cuff{s}', (s * .2712, -.041, .815), (s * .273, -.05, .775), .047, .047, m['shirt'], round_=False)); o.append(group(f'hand{s}', hand(m, (0, 0, 0), s), (s * .274, -.058, .712)))
    if hat == 'bowler': o.append(lathe('hat', (0, .006, 1.632), [(.165, .012), (.17, .004), (.15, -.004), (.115, .004), (.114, .06), (.1, .105), (.06, .132), (.01, .138)], m['black'], 30, scale=(.94, 1.06, 1), sub=1)); o.append(lathe('band', (0, .006, 1.64), [(.1165, 0), (.1165, .026)], m[scarf], 30, scale=(.94, 1.06, 1)))
    if hat == 'cap': 
        o.append(lathe('hat', (0, .004, 1.622), [(.112, 0), (.115, .035), (.142, .075), (.135, .105), (.06, .118), (.01, .12)], c, 30, scale=(.95, 1.06, 1), sub=1)); o.append(lathe('band', (0, .004, 1.624), [(.117, 0), (.119, .032)], m['brass'], 30, scale=(.95, 1.06, 1)))
        o.append(box('visor', (0, -.13, 1.628), (.15, .09, .012), m['black'], .005, (math.radians(16), 0, 0)))
    return group('puppet', o)

def cabin(m, W=3.7, D=3.6, H=2.8):
    """Back wall at y=0 with a window; the side walls are at x=+-W/2; open towards the camera."""
    o = [box('floor', (0, -D / 2, -.05), (W, D, .1), m['dark'], 0), box('ceiling', (0, -D / 2, H + .05), (W, D, .1), m['cream'], 0), box('rug', (0, -D / 2 - .1, .008), (1.7, 2.6, .016), m['carpet'], .006)]
    w, h, z = 1.5, 1.05, 1.62
    for x0, x1, z0, z1 in ((-W / 2, -w / 2, 0, H), (w / 2, W / 2, 0, H), (-w / 2, w / 2, 0, z - h / 2), (-w / 2, w / 2, z + h / 2, H)): o.append(box('back', ((x0 + x1) / 2, .06, (z0 + z1) / 2), (x1 - x0, .12, z1 - z0), m['green'], 0))
    for s in (-1, 1): o.append(box('side', (s * (W / 2 + .05), -D / 2, H / 2), (.1, D, H), m['green'], 0))
    def panels(length, place):
        n = max(1, round(length / .62)); q = length / n
        for i in range(n): place((i + .5) * q - length / 2, q)
    def back(c, q):
        o.append(box('wain', (c, -.012, .52), (q - .012, .03, .92), m['walnut'], .006)); o.append(box('raise', (c, -.032, .52), (q - .16, .022, .70), m['walnut'], .018))
    panels(W, back)
    for s in (-1, 1):
        def side(c, q, s=s): o.append(box('wain', (s * (W / 2 - .012), c - D / 2, .52), (.03, q - .012, .92), m['walnut'], .006)); o.append(box('raise', (s * (W / 2 - .032), c - D / 2, .52), (.022, q - .16, .70), m['walnut'], .018))
        panels(D, side)
        for zz, t, mm in ((1.0, .05, 'dark'), (.05, .1, 'dark'), (2.62, .06, 'walnut')): o.append(box('rail', (s * (W / 2 - .025), -D / 2, zz), (.06, D, t), m[mm], .012))
        o.append(box('brassline', (s * (W / 2 - .06), -D / 2, 1.036), (.014, D, .014), m['brass'], .005))
    for zz, t, mm in ((1.0, .05, 'dark'), (.05, .1, 'dark'), (2.62, .06, 'walnut')): o.append(box('rail', (0, -.025, zz), (W, .06, t), m[mm], .012))
    f = .075
    for dx, dz, sx, sz in ((0, h / 2, w + f * 2, f), (0, -h / 2, w + f * 2, f), (-w / 2, 0, f, h), (w / 2, 0, f, h), (0, h * .18, w, .035)): o.append(box('frame', (dx, -.02, z + dz), (sx, .09, sz), m['walnut'], .014))
    o.append(box('sill', (0, -.07, z - h / 2 - .05), (w + .3, .16, .035), m['walnut'], .012)); g = box('glass', (0, .05, z), (w, .006, h), m['glass'], 0); g.visible_shadow = False; o.append(g)
    o.append(tube('rod', [(-1.02, -.1, 2.3), (1.02, -.1, 2.3)], .015, m['brass']))
    for s in (-1, 1):
        pts = []; n = 60
        for k in range(n + 1): u = k / n; pts.append((s * (.66 + .34 * u), -.1 + .035 * math.sin(u * math.pi * 11)))
        v = [(x, y, zz) for zz in (2.29, 1.9, 1.5, 1.08) for x, y in ((px * (1 if zz > 2 else 1.03 if zz > 1.3 else 1.05), py) for px, py in pts)]
        fc = [(r * (n + 1) + i, r * (n + 1) + i + 1, (r + 1) * (n + 1) + i + 1, (r + 1) * (n + 1) + i) for r in range(3) for i in range(n)]
        cu = add('curtain', v, fc, m['bordeaux']); q = cu.modifiers.new('t', 'SOLIDIFY'); q.thickness = .008; o.append(cu)
    return group('cabin', o)

def bench(m, L=2.0):
    o = [box('base', (0, 0, .2), (.62, L, .34), m['walnut'], .012), box('seat', (0, 0, .425), (.66, L - .03, .13), m['bordeaux'], .045), box('back', (.27, 0, .82), (.13, L - .03, .68), m['bordeaux'], .05, (0, math.radians(7), 0))]
    for y in range(-3, 4):
        for z in (.68, .88): o.append(ball('tuft', (.188 + (z - .82) * .12, y * L / 7.4 + (.08 if z > .8 else 0), z), .013, m['brass'], n=8))
    for s in (-1, 1): o.append(box('arm', (.02, s * L / 2, .47), (.62, .07, .56), m['walnut'], .025)); 
    return group('bench', o)

def wall_lamp(m):
    return group('lamp', [lathe('plate', (0, 0, 0), [(.055, 0), (.055, .012), (.03, .022)], m['brass'], 20, rot=(math.radians(90), 0, 0)), tube('arm', [(0, 0, 0), (0, -.09, -.03), (0, -.13, .035)], .009, m['brass']),
        lathe('shade', (0, -.13, .05), [(.045, 0), (.066, .012), (.08, .035), (.088, .07), (.082, .1), (.07, .12)], m['bulb'], 20), lathe('cup', (0, -.13, .03), [(.02, 0), (.047, .022)], m['brass'], 16)])
