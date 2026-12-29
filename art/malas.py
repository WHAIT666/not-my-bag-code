"""The bags of the six players: one suitcase, dyed and marked for each seat. All of it fits in the box of Match/Bags.cs,
0.70 x 0.45 x 0.36. Parts: lid, on its hinge, and the chalk of the inspector on the front,
chalk, and on the lid, chalk_lid. The second has the hinge of the lid, and the game hangs it from there."""
from objetos import *
from mathutils.bvhtree import BVHTree

X, FRONT, BACK, H = .345, -.181, .2165, .292     # Blender's axes here: X, -Y to the front, Z up.
CY, SIZE = (FRONT + BACK) / 2, (X * 2, BACK - FRONT)


def emblem(name, seat, big, at, face):
    """The shape of the seat in cream leather, on a darker piece that is a little larger, sewn all around. face: front or up."""
    line_ = [Vector(q) * big / .026 for q in LINES[seat]]
    if sum(a.x * b.y - b.x * a.y for a, b in zip(line_, line_[1:] + line_[:1])) < 0: line_ = line_[::-1]
    middle = sum(line_, Vector((0, 0))) / len(line_); n = len(line_)
    def wider(by):
        """Every side moves out by the same, so that thin points stay points."""
        out = []
        for i in range(n):
            a, b, c = line_[i - 1], line_[i], line_[(i + 1) % n]; u, v = (b - a).normalized(), (c - b).normalized(); nu, nv = Vector((u.y, -u.x)), Vector((v.y, -v.x)); k = (nu + nv).normalized(); out.append(b + k * by / max(k.dot(nu), .42))
        return out
    put = (lambda q, h: (at[0] + q.x, at[1] - h, at[2] + q.y)) if face == 'front' else (lambda q, h: (at[0] + q.x, at[1] + q.y, at[2] + h)); o = []
    for tag, by, top, m in (('under', .0125, .0030, 'leather_dark'), ('over', 0, .0062, 'leather_cream')):
        edge = wider(by); inner = wider(by - .0022); v = [put(q, 0) for q in edge] + [put(q, top * .7) for q in edge] + [put(q, top) for q in inner]
        o.append(add(name + tag, v, [tuple(range(2 * n, 3 * n))] + [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in (0, 1) for i in range(n)], mat(m), smooth=False))
    path = wider(.0062); total = sum((b - a).length for a, b in zip(path, path[1:] + path[:1])); step_ = total / round(total / .0135); walked, v, f = 0, [], []
    for a, b in zip(path, path[1:] + path[:1]):
        d = (b - a).length; u = (b - a) / d
        while walked < d:
            c = a + u * walked; w = Vector((-u.y, u.x)) * .0010; e = u * .0036; i = len(v); v += [put(q, .0036) for q in (c - e - w, c + e - w, c + e + w, c - e + w)]; f.append((i, i + 1, i + 2, i + 3)); walked += step_
        walked -= d
    return o + [add(name + 'sewn', v, f, mat('thread'), smooth=False)]

def chalk(name, bvh, start, look, u, v, half_, seed, low=None):
    """Two crossed strokes, laid on whatever is under them, with the gaps that chalk leaves on leather."""
    r = random.Random(seed); look, u, v = Vector(look), Vector(u), Vector(v); X_, F = [], []; lanes, wide = 4, .0275
    for a, b in (((-1, -1), (1, 1)), ((-.94, 1.04), (1.02, -.96))):
        a, b = Vector((a[0] * half_[0], a[1] * half_[1])), Vector((b[0] * half_[0], b[1] * half_[1])); d = b - a; n = int(d.length / .0125); side = Vector((-d.y, d.x)).normalized(); bow = r.uniform(-.010, .010); grid = {}
        for i in range(n + 1):
            t = i / n; c = a + d * t + side * (bow * math.sin(math.pi * t) + r.uniform(-.0012, .0012)); w = wide * (.62 + .38 * min(1, t * 9, (1 - t) * 6))
            for k in range(lanes + 1):
                q = c + side * (w * (k / lanes - .5) + r.uniform(-.0011, .0011)); p = Vector(start) + u * q.x + v * q.y; hit, normal, *_ = bvh.ray_cast(p, look)
                if hit is not None: grid[i, k] = len(X_); X_.append(hit - look * .0016)
        gap = [False] * lanes
        for i in range(n):
            for k in range(lanes):
                gap[k] = r.random() < ((.62 if gap[k] else .12) if k in (0, lanes - 1) else (.40 if gap[k] else .035))
                corners_ = [(i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1)]
                if all(q in grid for q in corners_) and not gap[k]:
                    p = [X_[grid[q]] for q in corners_]
                    if max((x - y).length for x in p for y in p) < .035: F.append(tuple(grid[q] for q in corners_))
    n = (X_[F[0][1]] - X_[F[0][0]]).cross(X_[F[0][2]] - X_[F[0][1]])
    return add(name, X_, F if n.dot(look) < 0 else [q[::-1] for q in F], mat('chalk'), smooth=False)

def tree(objs):
    bpy.context.view_layer.update(); view = bpy.context.evaluated_depsgraph_get(); v, f = [], []
    for o in objs:
        me = o.evaluated_get(view).to_mesh(); i = len(v); v += [o.matrix_world @ q.co for q in me.vertices]; f += [tuple(i + k for k in p.vertices) for p in me.polygons]
    return BVHTree.FromPolygons(v, f)

def bag(seat):
    dyed, dark, brass = mat(f'leather_{seat}'), mat('leather_dark'), mat('brass'); at = (0, CY, 0); lid_at = (0, CY, H); big = (SIZE[0] + .005, SIZE[1] + .005); top = .058
    corner = lambda c: abs(c.x) > X - .060 and abs(c.y - 0) > SIZE[1] / 2 - .060
    def cap(name, z, profile):
        o = loft(name, (0, CY, z), big, .0365, profile, brass, 3, cuts=.0615, keep=corner, cap=(False, False)); return o
    def rivets(name, z, down):
        out = []
        for x in (-1, 1): out += [lathe(f'{name}{x}{y}', (x * (X - .040), FRONT - .0025 if y < 0 else BACK + .0025, z), [(.0068, 0), (.0040, .0034)], brass, 6, rot=(-y * Q * -1, 0, 0) if y < 0 else (-Q, 0, 0)) for y in (-1, 1)]
        return out
    body = [loft('shell', at, SIZE, .034, [(.026, 0), (.008, .008), (0, .028), (0, .262), (0, H), (.011, H)], dyed, 3, cap=(True, False)), loft('lining', at, SIZE, .034, [(.011, H), (.013, .022), (.022, .013)], mat('velvet'), 3, cap=(False, True)),
            cap('caps', 0, [(.026, -.0012), (.0075, .0068), (0, .027), (0, .056)]), *rivets('rivet', .040, 0)]
    lid = [loft('lidshell', lid_at, SIZE, .034, [(.011, 0), (0, 0), (0, .034), (.009, .050), (.026, top)], dyed, 3, cap=(False, True)), loft('lidlining', lid_at, SIZE, .034, [(.022, .046), (.013, .036), (.011, 0)], mat('velvet'), 3, cap=(True, False)),
           cap('lidcaps', H, [(0, .012), (0, .0345), (.0085, .0510), (.026, top + .0014)])]
    y0, y1 = FRONT, BACK
    for x in (-.232, .232):
        body.append(band(f'strap{x}', x, [(y0, .262), (y0, .028), (y0 + .008, .008), (y0 + .026, .001), (y1 - .026, .001), (y1 - .008, .008), (y1, .028), (y1, .285)], .040, .0045, dark)); body[-1].modifiers.clear()
        lid.append(band(f'lidstrap{x}', x, [(y1, H + .004), (y1, H + .034), (y1 - .009, H + .050), (y1 - .026, H + top), (y0 + .026, H + top), (y0 + .009, H + .050), (y0, H + .034), (y0, H - .040)][::1], .040, .0045, dark))
        v, f = [], []
        for s in (-1, 1):
            for i in range(17): y = y0 + .040 + i * .0208; k = len(v); v += [(x + s * .0148 + dx, y + dy, H + top + .0049) for dx, dy in ((-.0009, -.0052), (.0009, -.0052), (.0009, .0052), (-.0009, .0052))]; f.append((k, k + 1, k + 2, k + 3))
        lid.append(add(f'sewn{x}', v, f, mat('thread'), smooth=False))
        body += [box(f'buckle{x}{dx}{dz}', (x + dx, y0 - .0078, .214 + dz), (sx, .0062, sz), brass, 0) for dx, dz, sx, sz in ((0, -.021, .056, .0068), (0, .021, .056, .0068), (-.0250, 0, .0068, .048), (.0250, 0, .0068, .048), (0, 0, .0048, .044))]
    for x in (-.138, .138):
        body += [box(f'lock{x}', (x, y0 - .003, .262), (.048, .0075, .044), brass, .003, segs=1), lathe(f'key{x}', (x, y0 - .0062, .254), [(.0085, 0), (.0085, .0025), (.005, .004)], mat('iron'), 6, rot=(Q, 0, 0))]
        lid.append(box(f'hasp{x}', (x, y0 - .0045, H + .006), (.028, .0080, .044), brass, .003, segs=1))
    # The handle stands up a little, over the shape, and stays inside of the box.
    body += [box(f'mount{x}', (x * .076, y0 - .003, .236), (.026, .0075, .034), brass, .003, segs=1) for x in (-1, 1)]
    grip = tube('handle', [(-.076, y0 - .004, .238), (-.064, y0 - .030, .232), (0, y0 - .032, .226), (.064, y0 - .030, .232), (.076, y0 - .004, .238)], .0092, dark, 3); grip.data.bevel_resolution = 1; body.append(grip)
    # The pure colour of the seat, as thin as a ribbon, all around the seam, and on the label.
    lid.append(loft('piping', (0, CY, H), (SIZE[0] + .0030, SIZE[1] + .0030), .0355, [(.0022, .0005), (0, .0030), (0, .0070), (.0022, .0095)], mat(f'seat_{seat}'), 3, cap=(False, False)))
    front_ = emblem('front', seat, .0660, (0, y0, .1130), 'front'); over = emblem('top', seat, .1180, (0, CY, H + top), 'up'); body += front_; lid += over
    marks = [chalk('strokes', tree(body[:1] + front_[:2]), (0, y0 - .3, .137), (0, 1, 0), (1, 0, 0), (0, 0, 1), (.200, .112), 5 + seat)]
    above = [chalk('lidstrokes', tree(lid[:1] + over[:2] + [o for o in lid if o.name.startswith('lidstrap')]), (0, CY, H + .4), (0, 0, -1), (1, 0, 0), (0, 1, 0), (.185, .160), 15 + seat)]
    hinge = (0, y1, H)
    for o in lid + above: o.location = Vector(o.location) - Vector(hinge)
    return group(f'bag_{seat}', body + [part('chalk', marks), part('lid', lid, hinge), part('chalk_lid', above, hinge)])

for seat in range(6):
    reset()
    export(f'bag_{seat}', bag(seat), 'Bags')
