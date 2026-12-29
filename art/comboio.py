"""The train itself, in modules that TrainDressing.cs lays along the walls of any plan. 60 cm wide, unless they say otherwise.
Materials called room_* are changed for those of each room by TrainModels.cs, which finds them in the model called swatches."""
from pecas import *

W, CHAIR, TOP, CEILING = .6, .95, 2.5, 2.8
HALF = .05   # half the thickness of a wall between two rooms

def base(name, wood):
    """Skirting and chair rail, the same in every room so that they meet in the corners. The rail is worn where hands go."""
    return [strip(f'{name}skirt', 0, W, [(.022, 0), (.022, .1), (.012, .118), (.004, .118)], wood, (1,)),
            strip(f'{name}rail', 0, W, [(.006, .868), (.022, .878), (.034, .892), (.036, .918), (.027, .934), (.027, .95), (.002, .95)], wood, (2, 3))]

def wainscot_panel():
    o = base('wp', 'room_wood')
    o += frame('wpf', 0, W, .118, .87, [(0, .010), (.055, .010), (.062, .016), (.075, .012), (.082, .004), (.092, .004), (.128, .013)], 'room_wood', 'room_wood', (1,))
    return o + [strip('wpb', -.014, .014, [(.0, .118), (.015, .118), (.015, .87)], 'room_wood')]

def wainscot_board(): return base('wb', 'room_wood') + planks('wbp', 0, W, .115, .875, 5, .012, 'room_paint', .007, .008)

def paper_top(name, z0):
    """Picture rail and frieze, that also go over the windows."""
    return [strip(f'{name}rail', 0, W, [(.003, 2.300), (.012, 2.306), (.018, 2.322), (.012, 2.338), (.003, 2.344)], 'room_wood', (1,)),
            flat(f'{name}frieze', 0, W, 2.344, TOP, .003, 'room_paint'), flat(f'{name}wall', 0, W, z0, 2.301, .003, 'room_wall')]

def batten(name, z0, z1, x=0, w=.036, out=.010):
    a, b = x - w / 2, x + w / 2
    return quads(name, [(px, -y, z) for z in (z0, z1) for px, y in ((a, .002), (a + .006, out), (b - .006, out), (b, .002))], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6)], 'room_wood', (0, 2))

def upper_paper(): return paper_top('up', .95) + [batten('upb', .95, 2.301), *diamond('upd', 0, 2.42)]
def upper_paper_open(): return paper_top('uo', .95)
def header_paper(): return paper_top('hp', 2.2)

def diamond(name, x, z, r=.026, out=.012, material='brass_old'):
    """A small stud where two panels meet."""
    return [quads(name, [(x - r, -.003, z), (x, -.003, z - r), (x + r, -.003, z), (x, -.003, z + r), (x, -out, z)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], material)]

def veneer(name, z0, z1):
    """Polished panels with a thin inlaid line."""
    o = frame(f'{name}f', 0, W, z0, z1, [(0, .010), (.042, .010), (.050, .003), (.060, .003)], 'room_wood', None, (1,))
    o += frame(f'{name}v', .060, W - .060, z0 + .060, z1 - .060, [(0, .003), (.022, .003)], 'room_wall')
    o += frame(f'{name}i', .082, W - .082, z0 + .082, z1 - .082, [(0, .0032), (.006, .0032)], 'brass_bright')
    return o + [flat(f'{name}c', .088, W - .088, z0 + .088, z1 - .088, .003, 'room_wall')]

def upper_veneer(): return veneer('uv', .95, 2.2) + header_veneer()
def header_veneer():
    return [flat('hvf', 0, W, 2.2, TOP, .008, 'room_wood'), strip('hvr', 0, W, [(.008, 2.2), (.016, 2.206), (.016, 2.222), (.008, 2.23)], 'room_wood', (1,)), flat('hvb', 0, W, 2.442, 2.45, .009, 'brass_bright'), *diamond('hvd', 0, 2.34, .03, .02)]

def upper_board(): return planks('ub', 0, W, .95, 2.2, 5, .010, 'room_wall', .007, .007) + header_board()
def header_board(): return planks('hb', 0, W, 2.2, TOP, 5, .010, 'room_wall', .007, .007) + [strip('hbr', 0, W, [(.008, 2.27), (.022, 2.27), (.026, 2.275), (.026, 2.32), (.022, 2.325), (.008, 2.325)], 'room_wood', (1, 3))]

def cornice():
    """The curve from the wall to the ceiling. It is the same everywhere, or the corners would not meet."""
    curve = [(.022 + .25 * (1 - math.cos(a)), 2.545 + .235 * math.sin(a)) for a in (Q * i / 6 for i in range(7))]
    return [strip('cob', 0, W, [(.0, 2.488), (.020, 2.494), (.030, 2.510), (.026, 2.530), (.022, 2.545)], 'room_wood', (1,)), strip('coc', 0, W, curve, 'ceiling', smooth=True),
            strip('cot', 0, W, [(.266, 2.779), (.290, 2.7785), (.292, 2.792)], 'room_wood')]

def ceiling_panel():
    """1.2 x 1.2 m, hanging at the height of the ceiling. The middle is its origin."""
    o = frame('cp', -.6, .6, -.6, .6, [(0, .0), (.03, .0), (.036, .010), (.050, .012), (.060, .0)], 'ceiling', 'ceiling')
    return lying(o, 0, True)

def ceiling_board():
    return lying(planks('cb', -.6, .6, -.6, .6, 8, 0, 'room_paint', .008, -.008) + [strip('cbr', -.6, .6, [(0, -.05), (.035, -.045), (.035, .045), (0, .05)], 'room_wood')], 0, True)

def lying(objs, z, down=False):
    """What was drawn on a wall, laid on the floor or on the ceiling."""
    return [group('lying', objs, (0, 0, z), (Q if down else -Q, 0, 0))]

def boards(name, seed, rows, material, other, joint=.005):
    """1.2 x 1.2 m of floor. The gaps are dark, and every board has its own grain."""
    r = random.Random(seed); o = [top(f'{name}gap', -.6, .6, -.6, .6, -.008, 'paint_black')]; w = 1.2 / rows
    for k in range(rows):
        y0 = -.6 + k * w; cut = -.6 + 1.2 * r.uniform(.2, .8)
        for i, (a, b) in enumerate(((-.6, cut - joint / 2), (cut + joint / 2, .6))):
            o.append(top(f'{name}{k}_{i}', a, b, y0 + joint / 2, y0 + w - joint / 2, 0, other if r.random() < .18 else material))
    return o

def rug():
    """2.0 x 1.4 m, thin enough to walk over. The fringe is at both ends."""
    o = [top('rg', -.93, .93, -.63, .63, .006, 'room_rug'), top('rgb', -.98, .98, -.68, .68, .0055, 'paint_cream'), top('rgc', -1.0, 1.0, -.7, .7, .005, 'room_cloth')]
    return o + [quads(f'fr{s}', [(s * (1.0 + (k % 2) * .035), -.7 + k * 1.4 / 40, .004 - (k % 2) * .003) for k in range(41)], [(k, k + 1, k + 2) if s > 0 else (k + 2, k + 1, k) for k in range(0, 39, 2)], 'cloth_light') for s in (-1, 1)]

def floor_boards(): return boards('fb', 3, 9, 'wood_floor', 'wood_walnut')
def floor_worn():
    o = boards('fw', 5, 5, 'wood_grey', 'wood_worn_dark', .009)
    return o + [turned(f'fwn{x}{y}', (x, y, 0), [(.009, 0), (.006, .0015)], 'iron_dull', 6, caps=(False, True)) for x in (-.55, .55) for y in (-.48, -.24, 0, .24, .48)]
def floor_parquet():
    o = [top('fqgap', -.6, .6, -.6, .6, -.006, 'paint_black')]
    for i in range(4):
        for j in range(4):
            for k in range(3):
                a, b, c = -.6 + i * .3, -.6 + j * .3, k * .1; g = .0015
                box_ = (a + g, a + .3 - g, b + c + g, b + c + .1 - g) if (i + j) % 2 else (a + c + g, a + c + .1 - g, b + g, b + .3 - g)
                o.append(top(f'fq{i}{j}{k}', *box_, 0, 'wood_light' if (i * 5 + j * 3 + k) % 4 else 'wood_floor'))
    return o
def floor_tiles(): return [top('ft', -.6, .6, -.6, .6, 0, 'tile_white')]

def window_frame():
    """The opening is 1.6 x 1.25 m from 0.95 m up, in an outer wall 10 cm thick, which is behind y=0."""
    a, z0, z1 = .8, .95, 2.2; o = []
    # Reveal, all the way to the outside.
    o += [quads('reveal', [(x, y, z) for y in (0, .1) for x, z in ((-a, z0), (a, z0), (a, z1), (-a, z1))], [(4, 7, 3, 0), (7, 6, 2, 3), (6, 5, 1, 2), (5, 4, 0, 1)], 'room_wood')]
    casing = [(-.075, .002), (-.075, .018), (-.066, .026), (-.02, .026), (-.008, .016), (.0, .016), (.0, 0)]
    o += frame('casing', -a, a, z0, z1, casing, 'room_wood', None, (1,))
    def sash(name, lo, hi, y):
        # out is negative here: the sash is behind the wall.
        return frame(name, -a, a, lo, hi, [(0, y), (.045, y), (.058, y - .012), (.058, y - .026)], 'room_wood', None, (1,))
    o += sash('low', z0, 1.86, -.028) + sash('high', 1.84, z1, -.040)
    for lo, hi, y in ((1.0, 1.82, -.05), (1.88, 2.16, -.062)): o.append(flat(f'glass{lo}', -a + .05, a - .05, lo, hi, y, 'glass'))
    # Sill, worn where people lean, and the roller blind.
    # Its ends slope back to the wall, as those of the casing do and for the same reason.
    path = [(.0, .905), (.05, .915), (.068, .925), (.070, .945), (.060, .957), (-.03, .957)]; n = len(path); o.append(strip('sill', -.875, .875, path, 'room_wood', (2, 3)))
    for s in (-1, 1): o.append(quads(f'sillend{s}', [(s * .875, -y, z) for y, z in path] + [(s * (.875 + max(y, 0) * .8 + .002), -min(y, .001), z) for y, z in path], [(i + 1, i, n + i, n + i + 1) if s < 0 else (i, i + 1, n + i + 1, n + i) for i in range(n - 1)], 'room_wood', (2, 3)))
    o.append(turned('blind', (-.76, -.004, 2.155), [(.026, 0), (.026, 1.52)], 'cloth_light', 8, (0, Q, 0)))
    o.append(flat('blindcloth', -.75, .75, 2.02, 2.15, -.018, 'cloth_light')); o.append(rod('blindbar', [(-.755, .016, 2.02), (.755, .016, 2.02)], .009, 'room_wood', 6))
    o.append(rod('blindcord', [(0, .012, 2.02), (0, .010, 1.95)], .003, 'cloth_light', 4)); o.append(turned('blindring', (0, .008, 1.935), [(.016, -.004), (.016, .004)], 'brass_old', 8, (Q, 0, 0)))
    for x in (-.35, .35):
        o += [block(f'lift{x}', x - .05, x + .05, -.028, -.018, 1.0 - .012, 1.0 + .012, 'brass_bright', .004), block(f'catch{x}', x - .02, x + .02, -.028, -.012, 1.835, 1.865, 'brass_old', .004)]
    return o

def drape(name, side, tied=1.30, z0=.98, z1=2.36):
    """Half a curtain, held back by a cord."""
    rows = []
    for z, inner, outer, deep in ((z0, .60, .945, .034), (tied, .755, .90, .026), (tied + .24, .61, .93, .034), (z1, .46, .94, .032)):
        r = pleats(inner, outer, z, .030, deep, 6); rows.append(r if side > 0 else [(-x, y, z) for x, y, z in reversed(r)])
    return sheet(name, rows, 'room_cloth', split=80)

def window_curtains():
    o = [rod('rod', [(-.94, -.052, 2.375), (.94, -.052, 2.375)], .012, 'brass_bright', 6, False)]
    for s in (-1, 1):
        o += [drape(f'drape{s}', s), turned(f'knob{s}', (s * .945, -.052, 2.375), [(.010, -.01), (.021, .0), (.010, .012)], 'brass_old', 6, (0, s * Q, 0)), rod(f'arm{s}', [(s * .90, 0, 2.375), (s * .90, -.052, 2.375)], .007, 'brass_old', 4, False)]
        o.append(rod(f'tie{s}', [(s * .945, -.004, 1.36), (s * .90, -.066, 1.31), (s * .745, -.054, 1.30), (s * .74, -.012, 1.33)], .010, 'brass_bright', 4, False))
    return o

def casing(o, name, x, top_, material='room_wood'):
    """The two sides and the head of a doorway, outside the opening."""
    # It slopes back to the wall: a square edge would stay black, in the margin of the wall's own shadow.
    side = [(.0, .002), (.0, .030), (.012, .042), (.06, .042), (.078, .030), (.092, .018), (.102, .002)]
    for s in (-1, 1):
        v = [(s * (x + a), -y, z) for z in (0, top_) for a, y in side]; n = len(side)
        o.append(quads(f'{name}{s}', v, [(i, i + 1, n + i + 1, n + i) if s > 0 else (i + 1, i, n + i, n + i + 1) for i in range(n - 1)], material, (1,)))
        o.append(shell(f'{name}foot{s}', *sorted((s * (x - .002), s * (x + .108))), 0, .050, 0, .17, material, .008))

def lining(name, x, z0, z1, slot):
    """The sides of the opening, half as deep as the wall, from under the casing. A sliding door leaves a slot, closed at the back and
    around the edges: whoever looks along the wall would see the next room through any thread that is left open."""
    deep = .02 if slot else HALF + .001; o = []
    for s in (-1, 1):
        order = (2, 3, 1, 0) if s < 0 else (0, 1, 3, 2)
        o.append(quads(f'{name}{s}', [(s * x, y, z) for y in (-.004, deep) for z in (z0, z1)], [order], 'room_wood'))
        if slot:
            o.append(quads(f'{name}slot{s}', [(s * (x + .01), y, z) for y in (deep, HALF + .001) for z in (z0, z1)], [order], 'paint_black'))
            o.append(quads(f'{name}edge{s}', [(s * a, deep, z) for a in (x, x + .01) for z in (z0, z1)], [order], 'room_wood'))
    return o

def threshold(x): return strip('threshold', -x - .015, x + .015, [(.004, .0), (.0, .006), (-HALF, .006)], 'brass_bright')

def door_frame_room():
    """Half of a doorway to the corridor, for one side of the wall. It leaves the place of door_transom open, from 2.05 to 2.45 m."""
    x = .45; o = lining('lin', x, 0, 2.0, True) + lining('lit', x, 2.05, 2.45, False) + [threshold(x)]
    casing(o, 'cas', x, 2.45)
    o.append(strip('bar', -x, x, [(-HALF, 1.998), (-.02, 1.998), (.0, 1.998), (.020, 2.004), (.026, 2.02), (.020, 2.044), (.0, 2.052), (-HALF, 2.052)], 'room_wood', (3, 4)))
    o.append(top('lintel', -x, x, -HALF, 0, 2.448, 'room_wood', True))
    o.append(strip('head', -x - .115, x + .115, [(.0, 2.44), (.044, 2.442), (.050, 2.45), (.050, 2.476), (.062, 2.488), (.062, 2.505), (.0, 2.515)], 'room_wood', (1, 4), ends=True))
    return o

def door_frame_plain(slot=True):
    x = .45; o = lining('pin', x, 0, 2.0, slot) + [threshold(x)]
    casing(o, 'pas', x, 2.05)
    o.append(top('pintel', -x, x, -HALF, 0, 1.999, 'room_wood', True)); o.append(strip('phead', -x - .115, x + .115, [(.0, 1.999), (.042, 1.999), (.042, 2.05), (.054, 2.064), (.054, 2.085), (.0, 2.095)], 'room_wood', (1, 3), ends=True))
    o += frame('pover', -x - .09, x + .09, 2.09, TOP, [(0, .010), (.05, .010), (.058, .003), (.07, .003), (.11, .010)], 'room_wood', 'room_wood', (1,))
    return o + diamond('pstud', 0, 2.295, .035, .026)

def arch_frame():
    """An opening without a door: the same, closed all around and with a brass kerb."""
    return door_frame_plain(False) + [strip('kerb', -.45, .45, [(.03, 0), (.02, .007), (-HALF, .007)], 'iron_dull')]

def door_leaf():
    """0.90 x 0.06 x 2.00 m, the same from both sides. The middle of its foot is its origin."""
    x = .449; o = []
    def face(name):
        p = [(0, .030), (.07, .030), (.078, .024), (.09, .020), (.10, .020), (.14, .027)]
        f = frame(f'{name}low', -x, x, .30, .98, p, 'wood_mahogany', 'wood_mahogany', (1,)) + frame(f'{name}high', -x, x, .98, 2.0, p, 'wood_mahogany', 'wood_mahogany', (1,))
        f += [flat(f'{name}foot', -x, x, 0, .30, .030, 'wood_mahogany'), *frame(f'{name}kick', -x + .03, x - .03, .035, .265, [(0, .030), (.0, .033), (.004, .034)], 'brass_bright', 'brass_bright')]
        f += [quads(f'{name}pull', [(px, -y, z) for px, z, y in ((-.415, .98, .0325), (-.365, .98, .0325), (-.365, 1.20, .0325), (-.415, 1.20, .0325), (-.402, .993, .0325), (-.378, .993, .0325), (-.378, 1.187, .0325), (-.402, 1.187, .0325), (-.398, 1.0, .024), (-.382, 1.0, .024), (-.382, 1.18, .024), (-.398, 1.18, .024))],
            [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)] + [(4 + i, 4 + (i + 1) % 4, 8 + (i + 1) % 4, 8 + i) for i in range(4)] + [(8, 9, 10, 11)], 'brass_bright')]
        return f
    o = [group('front', face('fr')), group('back', face('bk'), rot=(0, 0, math.pi))]
    # The pulls are on the edge that comes out of the wall, on both sides.
    for g in o[1].children:
        if 'pull' in g.name: g.scale.x = -1; g.data.flip_normals()
    return o + [quads('edges', [(sx * x, sy * .030, z) for z in (0, 2.0) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [(1, 2, 6, 5), (3, 0, 4, 7), (4, 5, 6, 7)], 'wood_worn_dark')]

def globe(name, z, r, squash=.72, n=12, rows=5):
    return turned(name, (0, 0, z), [(r * math.sin(math.pi * (.10 + .86 * i / rows)), -r * squash * math.cos(math.pi * (.10 + .86 * i / rows))) for i in range(rows + 1)], 'glass_glow', n, caps=(True, False))

def ceiling_lamp():
    """Hangs from its origin, 30 cm down. The bulb is a part, because it shakes with the noise in the room."""
    o = [turned('rose', (0, 0, -.045), [(.03, 0), (.055, .008), (.075, .022), (.11, .032), (.118, .045)], 'brass_old', 12, caps=(False, False)),
         turned('stem', (0, 0, -.115), [(.016, 0), (.012, .02), (.012, .05), (.02, .075)], 'brass_old', 6, caps=(False, False)),
         turned('collar', (0, 0, -.128), [(.080, -.010), (.086, .0), (.078, .012), (.03, .03)], 'brass_old', 16, caps=(False, False)),
         turned('tip', (0, 0, -.300), [(.004, 0), (.012, .008), (.006, .018), (.018, .026)], 'brass_old', 6)]
    # The arms lie on the glass, from the collar to the tip: each point is one of the globe, a little outside of it.
    r, squash = .132, .60; way = [(.084, -.126)] + [(r * math.sin(math.pi * t) + .006 * math.sin(math.pi * t), -.200 - r * squash * math.cos(math.pi * t) - .008 * math.cos(math.pi * t)) for t in (.72, .60, .48, .36, .24, .14)] + [(.012, -.288)]
    for k in range(3):
        a = 2 * math.pi * k / 3; o.append(rod(f'arm{k}', [(math.cos(a) * d, math.sin(a) * d, z) for d, z in way], .0045, 'brass_old', 4, False))
    return o + [part('bulb', [globe('bowl', -.200, r, squash, 18, 7)])]

def wall_lamp():
    """14 cm out of the wall. The origin is the middle of its plate."""
    o = [turned('plate', (0, 0, 0), [(.050, 0), (.050, .006), (.040, .012), (.022, .018)], 'brass_old', 12, (Q, 0, 0), (1, 1.5, 1), (False, True)), rod('arm', [(0, -.012, -.02), (0, -.05, -.055), (0, -.082, -.045), (0, -.085, -.005)], .007, 'brass_old', 6, False),
         turned('cup', (0, -.085, -.012), [(.010, 0), (.030, .012), (.034, .022)], 'brass_old', 10, caps=(True, False))]
    shade = turned('shade', (0, -.085, .004), [(.030, 0), (.043, .025), (.050, .06), (.046, .09), (.053, .115)], 'glass_glow', 10, caps=(True, True))
    return o + [part('bulb', [shade])]

def gangway_bellows():
    """1.10 m along the train and 1.95 m across, from the middle of the passage: folded canvas over hoops, and steel plates on the floor."""
    o = []; folds = 7; L = 1.1; r = .28
    def hoop(inset):
        x, z = .975 - inset, 2.78 - inset; c = r - inset * .5
        return [(-x, 0), (-x, z - c)] + [(-x + c * (1 - math.cos(a)), z - c + c * math.sin(a)) for a in (Q * i / 3 for i in range(1, 4))] + [(x - c * (1 - math.sin(a)), z - c + c * math.cos(a)) for a in (Q * i / 3 for i in range(3))] + [(x, z - c), (x, 0)]
    rows = [[(-L / 2 + L * k / (2 * folds), y, z) for y, z in hoop(.012 if k % 2 == 0 else .085)] for k in range(2 * folds + 1)]
    n = len(rows[0]); v = [p for q in rows for p in q]
    f = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(2 * folds) for i in range(n - 1)]
    o.append(quads('canvas', v, f, 'leather_dark', smooth=True))
    # The ends of the carriages, around the doorways.
    for s in (-1, 1):
        for a, b, z0, z1 in ((-.975, -.45, 0, CEILING), (.45, .975, 0, CEILING), (-.45, .45, 2.0, CEILING)):
            o.append(quads(f'end{s}{a}', [(s * (L / 2 - .001), y, z) for z in (z0, z1) for y in (a, b)], [(0, 1, 3, 2) if s < 0 else (1, 0, 2, 3)], 'paint_green'))
    for s in (-1, 1): o.append(rod(f'hoop{s}', [(s * (L / 2 - .03), y, z) for y, z in hoop(.04)], .018, 'iron_dull', 5, False))
    o += [block(f'plate{s}', s * .02 if s > 0 else -.55, .55 if s > 0 else .02, -.86, .86, -.01, .004 + (s > 0) * .003, 'iron_dull', .003) for s in (-1, 1)]
    for s in (-1, 1):
        for k in range(6): o.append(quads(f'rib{s}{k}', [(s * .28 - .19, y, .0085) for y in (-.72 + k * .28, -.70 + k * .28)] + [(s * .28 + .19, y, .0085) for y in (-.70 + k * .28, -.72 + k * .28)], [(0, 3, 2, 1)], 'brass_old'))
    for y in (-1, 1): o.append(rod(f'grip{y}', [(-.45, y * .80, .98), (0, y * .80, .94), (.45, y * .80, .98)], .016, 'leather', 4, False))
    return o

LOOKS = ['wall_green', 'wall_bordeaux', 'wall_petrol', 'wall_violet', 'wall_cream', 'paint_green', 'paint_bordeaux', 'paint_petrol', 'paint_slate', 'paint_mustard', 'paint_violet', 'paint_cream', 'wood_light', 'wood_walnut', 'wood_mahogany', 'wood_dark', 'wood_rosewood', 'wood_smoke',
    'wood_worn', 'wood_worn_dark', 'velvet', 'velvet_green', 'velvet_petrol', 'velvet_violet', 'velvet_ochre', 'cloth_ash', 'carpet_green', 'carpet', 'carpet_violet', 'carpet_sand', 'ceiling', 'sign_ink', 'sign_green', 'sign_bordeaux', 'sign_petrol', 'sign_cream', 'sign_ochre', 'sign_slate', 'sign_violet', 'glass_glow', 'glass_frosted']

def swatches(): return [flat(f'sw{k}', k * .1, k * .1 + .08, 0, .08, 0, name) for k, name in enumerate(LOOKS)]

def make(piece, name=None, folder='Train'):
    reset(); export(name or piece.__name__, group(name or piece.__name__, piece()), folder)

for piece in (wainscot_panel, wainscot_board, upper_paper, upper_paper_open, header_paper, upper_veneer, header_veneer, upper_board, header_board, cornice, ceiling_panel, ceiling_board, floor_boards, floor_worn, floor_parquet, floor_tiles,
        window_frame, window_curtains, rug, door_frame_room, door_frame_plain, arch_frame, door_leaf, ceiling_lamp, wall_lamp, gangway_bellows):
    make(piece)
reset()
export('swatches', group('swatches', swatches()), 'Train')
