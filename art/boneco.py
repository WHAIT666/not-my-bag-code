"""What all the puppets share: how a face is cut, eyes, hands with their three marks, arms, legs, scarf and armband."""
from escultura import *
from esqueleto import *

WAVE = 2 * math.pi
SIDES = ((1, 'L'), (-1, 'R'))
EYE, EX, ER = AT['Lids'], .045, .0305

def lid(s, low, tilt, by=0):
    """Everything above the edge of an eyelid, in front of the axis of both eyes."""
    c = V(s * EX, *EYE.yz); n = E(0, 0, s * tilt) @ E(-low) @ Vector((0, 1, 0)); n = V(*n); return lambda p: -((p - c) @ n) + by

def eyes(iris='wood_dark', low=28, tilt=0, shade='face', look=(0, 0), big=.0165, small=.0085, lash=.0035):
    """low is where the eyelid ends, in degrees above the middle. The bone Lids closes it with 65 degrees more."""
    balls, lids = [], []
    for s, S in SIDES:
        c = Vector((s * EX, *EYE.yz)); front = E(-look[1], look[0]) @ Vector((0, 0, ER)) + c; r = ER + .0024; corner = Vector((r + .004,) * 3)
        balls.append(carve(f'eye{S}', ball_(c, ER), c - corner, c + corner, mat('paint_white'), 110, .0035, [(ball_(front, big), mat(iris)), (ball_(front, small), mat('satin'))]))
        lids.append(carve(f'lid{S}', both(.0006, ball_(c, r), lid(s, low, tilt)), c - corner, c + corner, mat(shade), 150, .003, [(lambda p, g=lid(s, low, tilt, -lash): -g(p), mat('hair_dark'), .012)]))
    hide(balls, half((0, 0, EYE.z + .004), (0, 0, 1))); return on('Head', balls) + on('Lids', lids)

def brows(skull, brow, m, thick=.0055): return on('Head', [carve('brows', both(.002, grow(skull, thick), lambda p: -grow(skull, -.004)(p), brow), (-.12, 1.44, .0), (.12, 1.57, .16), mat(m), 170, .0025)])

def face(skull, mouth, wide, m='face', bend=0, tris=2600, paint=(), lips=None, gap=.0013, back=.03, line='wood_dark'):
    """A head with a jaw of its own, cut out as a carver does it: two lines go down from the corners of the mouth."""
    top = where(lambda x, y, z: y - mouth - bend * x * x); jaw = both(.002, top, where(lambda x, y, z: np.abs(x) - wide), where(lambda x, y, z: back - z), where(lambda x, y, z: 1.2 - y))
    holes = [ball_((s * EX, *EYE.yz), ER + .0042) for s, _ in SIDES]; m = mat(m); dark = mat(line); paint = [(g, mat(q), *more) for g, q, *more in paint]; lo, hi = (-.19, 1.2, -.19), (.19, 1.68, .22)
    lipstick = [(lips[0], mat(lips[1]), .010)] if lips else []
    whole = cut(.0015, cut(0, skull, grow(jaw, gap)), *holes)
    head = carve('face', whole, lo, hi, m, tris, .004, [*paint, *lipstick, (grow(jaw, gap + .0012), dark, .035), *((grow(h, .0003), dark, .03) for h in holes)])
    low = carve('jaw', both(0, grow(skull, -.0005), jaw), (-wide - .02, 1.2, 0), (wide + .02, mouth + .03, .2), m, 260, .003, [*lipstick, (lambda p: -grow(jaw, .0008)(p), dark, .035)])
    return on('Head', [head]) + on('Jaw', [low])

def corners(at, r): at, r = Vector(at), Vector(r if hasattr(r, '__len__') else (r,) * 3); return at - r, at + r
def spot(name, at, r, m, scale=(1, 1, 1), n=8, k=4):
    """A plain ball, for buttons and joints. at is in the axes of the poses."""
    x, y, z = at; return lathe(name, (x, -z, y), [(r * math.sin(math.pi * i / k), -r * math.cos(math.pi * i / k)) for i in range(k + 1)], mat(m), n, scale=(scale[0], scale[2], scale[1]))

def hand(s, skin='skin', fine=1):
    """Rest: fingers down, palm to the thigh, thumb in front. The three other fingers are one piece."""
    x, S = s * .195, 'L' if s > 0 else 'R'; i = -s; m = mat(skin)
    palm = join(.012, brick((x, .702, .001), (.0165, .040, .043), .0145), rod((x, .748, 0), (x, .72, 0), .024, .03), line([(x + i * .004, .722, .034), (x + i * .014, .69, .064), (x + i * .018, .658, .074)], [.0175, .0145, .0125], .008))
    three = join(.0025, *(line([(x, .640 + d, z), (x + i * .003, .610 + d, z * 1.04), (x + i * .010, .578 + d - e, z * 1.02)], [.0134, .0128, .0112]) for z, d, e in ((-.036, .001, -.008), (-.0125, -.001, .001), (.011, -.001, .003))))
    index = line([(x, .640, .036), (x + i * .003, .609, .039), (x + i * .008, .574, .041)], [.0134, .0128, .011])
    f, h, one = f'Fingers.{S}', f'Hand.{S}', f'Index.{S}'; low, high = (x - .05, .53, -.07), (x + .05, .80, .10)
    pieces = on(h, [carve(f'palm{S}', palm, low, high, m, 240 * fine, .0035), rod_(f'pin{S}', (x, .652, -.046), (x, .652, .046), .0088, 'wood_dark', 8 * fine), spot(f'wrist{S}', AT[h], .027, 'wood_dark', n=10 * fine, k=5 * fine)])
    pieces += on(f, [carve(f'three{S}', three, low, high, m, 240 * fine, .003)]) + on(one, [carve(f'index{S}', index, low, high, m, 120 * fine, .003)])
    wave = where(lambda a, y, z: y - .609 - .005 * np.sin(z * 170 + a * 90)); blot = join(.012, egg((x, .70, .0), (.05, .021, .034)), egg((x, .722, -.021), (.05, .013, .017)), egg((x, .678, .024), (.05, .012, .019)), egg((x, .672, -.026), (.05, .012, .010)))
    ink = on(f, [carve(f'ink3{S}', both(.001, grow(three, .0014), wave), low, high, mat('stain_ink'), 100 * fine, .003)]) + on(one, [carve(f'ink1{S}', both(.001, grow(index, .0014), wave), low, high, mat('stain_ink'), 44 * fine, .003)])
    wet = on(h, [carve(f'wet{S}', both(.001, grow(palm, .0014), blot), low, high, mat('paint_bordeaux'), 130 * fine, .003)])
    return pieces, ink, wet

def rod_(name, a, b, r, m, n=12, r2=None):
    a, b = (Vector((q[0], -q[2], q[1])) for q in (a, b)); return limb(name, a, b, r, r if r2 is None else r2, mat(m), n, round_=False)

def arm(s, cloth, up=.053, low=.047, cuff='cloth_light', puff=0, joint_='wood_light', glove='skin', fine=1):
    """Sleeve in two halves with the wooden elbow between them, 8 cm of cuff, and a hand. fine: more triangles, for the eyes of whoever has these hands."""
    x, S = s * .195, 'L' if s > 0 else 'R'; box_ = lambda a, b, r: ((x - r, a, -r), (x + r, b, r)); c = mat(cloth)
    sleeve = join(.02, stack([(.972, low + .001, low + .003), (1.0, low + .003, low + .005), (1.10, up, up + .004), (1.17, up + .002, up + .004), (1.19, up * .8, up * .8)]), egg((s * -.004, 1.172 + puff * .6, 0), (up + .004 + puff, up * .92 + puff, up + .006 + puff))); sleeve = shift(sleeve, x)
    fore = shift(stack([(.822, low - .001, low + .001), (.834, low + .002, low + .004), (.90, low + .001, low + .003), (.936, low - .001, low + .001), (.944, low * .8, low * .8)]), x); band = shift(stack([(.752, .0435, .0435), (.80, .041, .041), (.84, .038, .038)]), x)
    pieces = on(f'UpperArm.{S}', [carve(f'sleeve{S}', sleeve, *box_(.96, 1.28, .11 + puff), c, 160, .005), spot(f'elbow{S}', AT[f'Forearm.{S}'], .0385, joint_, n=12, k=5)])
    pieces += on(f'Forearm.{S}', [carve(f'fore{S}', fore, *box_(.81, .96, .08), c, 120 * fine, .0045), carve(f'cuff{S}', band, *box_(.745, .85, .06), mat(cuff), 90 * fine, .004), spot(f'stud{S}', (x + s * .042, .775, .006), .007, 'brass', n=6 * fine)])
    def dust(u, v): a = -s * WAVE * u; r = .0455 - .0035 * v; return (x + r * math.sin(a), mix_(.7505, .796 + .009 * math.sin(a * 5) + .006 * math.sin(a * 11 + 1), v if s > 0 else 1 - v), r * math.cos(a))
    coal = on(f'Forearm.{S}', [sheet(f'coal{S}', dust, 18, 1, mat('stain_coal'), thick=.004)]); a, ink, wet = hand(s, glove, fine); return pieces + a, ink, wet, coal

def shift(f, x=0, y=0, z=0): d = V(x, y, z); return lambda p: f(p - d)

def shoe(s, m='leather_dark', sole='wood_dark', spat=None, thin=1):
    x, S = s * .085, 'L' if s > 0 else 'R'; f = join(.03, egg((x + s * .004, .040, .088), (.050 * thin, .043, .096)), egg((x, .05, -.012), (.039 * thin, .057, .056)), rod((x, .06, 0), (x, .11, -.004), .036 * thin, .034 * thin))
    f = both(.004, f, where(lambda a, y, z: 5 * np.maximum(z - .10, 0) ** 2 - y), where(lambda a, y, z: y - .118)); heel = where(lambda a, y, z: y - .016 - 4.5 * np.maximum(z - .10, 0) ** 2)
    paint = ([(both(0, where(lambda a, y, z: .034 - y), where(lambda a, y, z: z + y * .55 - .088)), mat(spat))] if spat else []) + [(heel, mat(sole))]
    return on(f'Foot.{S}', [carve(f'shoe{S}', f, (x - .07, -.01, -.08), (x + .07, .13, .2), mat(m), 220, .004, paint, crisp=.05)])

def leg(s, cloth, up=.074, knee=.055, low=.05, joint_='wood_light', hem=.105, tris=150):
    x, S = s * .085, 'L' if s > 0 else 'R'; box_ = lambda a, b: ((x - .1, a, -.1), (x + .1, b, .1)); c = mat(cloth)
    thigh = shift(stack([(.478, knee * .97, knee), (.52, knee + .004, knee + .006), (.74, up, up + .004), (.85, up, up + .002), (.885, up * .7, up * .7)]), x); shin = shift(stack([(hem, low, low + .006), (hem + .03, low, low + .004), (.33, low + .003, low + .006), (.44, knee, knee + .001), (.452, knee * .85, knee * .85)]), x)
    return on(f'Thigh.{S}', [carve(f'thigh{S}', thigh, *box_(.46, .9), c, tris, .006), spot(f'knee{S}', AT[f'Shin.{S}'], .043, joint_, n=12, k=5)]) + on(f'Shin.{S}', [carve(f'shin{S}', shin, *box_(hem - .02, .47), c, tris, .006)])

def neck(r=.04): return on('Neck', [rod_('neck', (0, 1.205, -.004), (0, 1.33, 0), r + .003, 'face', 18, r)])

def _round(n, r): return [(r(2 * math.pi * i / n) * math.sin(2 * math.pi * i / n), r(2 * math.pi * i / n) * math.cos(2 * math.pi * i / n)) for i in range(n)]
SHAPES = {   # What goes with each colour of player, in the order of the seats.
    'circle': _round(20, lambda a: .021), 'square': [(-.0185, .0185), (.0185, .0185), (.0185, -.0185), (-.0185, -.0185)][::-1], 'star': _round(10, lambda a: .026 if round(a / math.pi * 5) % 2 == 0 else .0115),
    'triangle': _round(3, lambda a: .026), 'diamond': [(0, .029), (.0145, 0), (0, -.029), (-.0145, 0)],
    'heart': [(.026 * math.sin(a) ** 3 * .92, .0016 * (13 * math.cos(a) - 5 * math.cos(2 * a) - 2 * math.cos(3 * a) - math.cos(4 * a)) + .003) for a in (2 * math.pi * i / 20 for i in range(20))]}

def armband(r=.058, y=1.075):
    """The player's colour on the left arm. The badge of their seat is a mesh of its own, in front and behind."""
    x = .195; band = stack([(y - .036, r, r + .003), (y + .036, r + .002, r + .005)], flat=.003); badges = {}
    for i, (_, line_) in enumerate(SHAPES.items()):
        made = []; line_ = line_ if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(line_, line_[1:] + line_[:1])) > 0 else line_[::-1]
        for turn in (.55, -2.6):
            # Each side in three, or the plate would cut into the round arm.
            edge = [tuple(mix_(p, q, k / 3) for p, q in zip(a, b)) for a, b in zip(line_, line_[1:] + line_[:1]) for k in range(3 if len(line_) < 6 else 1)]; n = len(edge)
            def wrap(q, h): a = turn + q[0] / r; return (x + (r + h) * math.sin(a), y + q[1], (r + .003 + h) * math.cos(a))
            X = [wrap((0, 0), .0045)] + [wrap(q, .0045) for q in edge] + [wrap(q, -.004) for q in edge]
            F = [(0, 1 + k, 1 + (k + 1) % n) for k in range(n)] + [(1 + k, 1 + n + k, 1 + n + (k + 1) % n, 1 + (k + 1) % n) for k in range(n)]; made.append(mesh(f'badge{i}{turn}', X, F, [mat('satin')]))
        badges[f'badge_{i}'] = on('UpperArm.L', made)
    return on('UpperArm.L', [carve('band', shift(band, x), (x - .08, y - .05, -.08), (x + .08, y + .05, .08), mat('player'), 90, .004)]), badges

def whole(body, cloth, **more):
    """Adds arms and hands to a body, and gives the meshes that the game shows and hides."""
    out = {'body': body, 'stain_ink': [], 'stain_paint': [], 'stain_coal': []}
    for s, _ in SIDES:
        a, ink, wet, coal = arm(s, cloth, **more); out['body'] += a; out['stain_ink'] += ink; out['stain_paint'] += wet; out['stain_coal'] += coal
    band, badges = armband(more.get('up', .053) + .0035); out['body'] += band; return out | badges

def hands(cloth, **more):
    """Only what a player sees of their own arms, with the same marks. In place of the upper arm there is a plain sleeve, which the game
    stretches from the elbow to somewhere below the picture: see Match/MyHands.cs."""
    out = {'body': [], 'stain_ink': [], 'stain_paint': [], 'stain_coal': []}
    for s, S in SIDES:
        a, *marks = arm(s, cloth, fine=2, **more)
        for o in [o for o in a if o['bone'] == f'UpperArm.{S}']: a.remove(o); bpy.data.objects.remove(o)
        x = s * .195; out['body'] += a + on(f'UpperArm.{S}', [rod_(f'sleeve{S}', (x, .930, 0), (x, 1.185, 0), more['low'] + .003, cloth, 24, more['up'])])
        for key, made in zip(('stain_ink', 'stain_paint', 'stain_coal'), marks): out[key] += made
    return out

def cross(name, at, a, b, tilt=0, m='paint_green', wrap=9):
    """The nurse's sign: green, for a red cross on white belongs to the real one."""
    edge = [(-b, a), (b, a), (b, b), (a, b), (a, -b), (b, -b), (b, -a), (-b, -a), (-b, -b), (-a, -b), (-a, b), (-b, b)]; T = E(tilt); at = Vector(at)
    X = [at + T @ Vector((x, y, h - (x * x) * wrap)) for h in (.004, -.010) for x, y in edge]; n = 12
    return mesh(name, X, [(11, 8, 5, 2), (11, 2, 1, 0), (5, 4, 3, 2), (8, 7, 6, 5), (11, 10, 9, 8)] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], [mat(m)])
