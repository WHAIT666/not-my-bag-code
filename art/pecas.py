"""Cheap building blocks for furniture and for the train, on top of base.py. Every face costs, so nothing here draws a back.

A piece has its back on y=0 and its front towards -Y. Paths and profiles are given in (y, z), and y counts out from the wall."""
from base import *

Q = math.pi / 2

def m(name): return mat(name)

def edge_of(name):
    """The worn material that the palette gives to the edges of this one."""
    return mat(PALETTE[name]['edge']) if PALETTE[name].get('edge') else mat(name)

def quads(name, verts, faces, material, worn=(), smooth=False):
    """A mesh from plain faces. The faces numbered in worn take the worn edge of the material."""
    o = add(name, verts, faces, mat(material), smooth=smooth)
    if worn:
        o.data.materials.append(edge_of(material))
        for i in worn: o.data.polygons[i].material_index = 1
    return o

def strip(name, x0, x1, path, material, worn=(), ends=False, smooth=False):
    """A moulding: a path of (out, z), from the bottom up, pulled along X."""
    v = [(x, -y, z) for x in (x0, x1) for y, z in path]; n = len(path)
    f = [(i, n + i, n + i + 1, i + 1) for i in range(n - 1)]
    if ends: f += [tuple(range(n)), tuple(reversed(range(n, 2 * n)))]
    return quads(name, v, f, material, worn, smooth)

def frame(name, x0, x1, z0, z1, profile, material, fill=None, worn=()):
    """A mitred frame around a rectangle on the wall. The profile is (inset, out) from the outer edge in. fill closes the middle.
    The four sides are pieces of their own, so the grain follows each."""
    ring = lambda i: [(x0 + i, z0 + i), (x1 - i, z0 + i), (x1 - i, z1 - i), (x0 + i, z1 - i)]
    o = []
    for s in range(4):
        v = [(x, -y, z) for i, y in profile for x, z in (ring(i)[s], ring(i)[(s + 1) % 4])]
        o.append(quads(f'{name}{s}', v, [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(len(profile) - 1)], material, worn))
    if fill:
        i, y = profile[-1]; o.append(quads(f'{name}fill', [(x, -y, z) for x, z in ring(i)], [(0, 1, 2, 3)], fill))
    return o

def flat(name, x0, x1, z0, z1, out, material):
    """A single upright face, looking away from the wall."""
    return quads(name, [(x0, -out, z0), (x1, -out, z0), (x1, -out, z1), (x0, -out, z1)], [(0, 1, 2, 3)], material)

def top(name, x0, x1, y0, y1, z, material, down=False):
    """A single level face. y counts out from the wall."""
    v = [(x0, -y1, z), (x1, -y1, z), (x1, -y0, z), (x0, -y0, z)]
    return quads(name, v, [(3, 2, 1, 0) if down else (0, 1, 2, 3)], material)

def planks(name, x0, x1, z0, z1, count, out, material, groove=.006, deep=.006):
    """Upright boards with a V between them."""
    v, f = [], []; w = (x1 - x0) / count
    o = []
    for k in range(count):
        a = x0 + k * w
        pts = [(a, out - deep), (a + groove, out), (a + w - groove, out), (a + w, out - deep)]
        o.append(quads(f'{name}{k}', [(x, -y, z) for z in (z0, z1) for x, y in pts], [(i, i + 1, i + 5, i + 4) for i in range(3)], material))
    return o

def block(name, x0, x1, y0, y1, z0, z1, material, bevel=.006, taper=1, rot=None, segs=1):
    """A box given by its limits, y counting out from the wall. Bevelled it costs 44 triangles, and with bevel=0 it costs 12."""
    o = box(name, ((x0 + x1) / 2, -(y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), mat(material), bevel, rot or (0, 0, 0), taper, segs)
    return o

def shell(name, x0, x1, y0, y1, z0, z1, material, bevel=.006, bottom=False, back=False, worn=True):
    """A box without the faces that nobody sees, with a flat bevel around the top and the front corners. 22 triangles or less."""
    b = min(bevel, (x1 - x0) * .4, (y1 - y0) * .4, (z1 - z0) * .4)
    ring = [(x0, y0), (x0, y1 - b), (x0 + b, y1), (x1 - b, y1), (x1, y1 - b), (x1, y0)]
    inner = [(x0 + b, y0), (x0 + b, y1 - b), (x0 + b, y1 - b), (x1 - b, y1 - b), (x1 - b, y1 - b), (x1 - b, y0)]
    v = [(x, -y, z0) for x, y in ring] + [(x, -y, z1 - b) for x, y in ring] + [(x, -y, z1) for x, y in inner]
    f = [(i, i + 1, i + 7, i + 6) for i in range(5)] + [(6, 7, 13, 12), (7, 8, 14, 13), (8, 9, 15, 14), (9, 10, 16, 15), (10, 11, 17, 16), (12, 13, 15, 17)]
    edges = [1, 3, 5, 6, 7, 8, 9]
    if back: f.append((5, 0, 6, 12, 17, 11))
    if bottom: f.append((5, 4, 3, 2, 1, 0))
    # Corners of the inner ring share a place, so two of the faces above are triangles.
    f = [tuple(dict.fromkeys({13: 13, 14: 13, 15: 15, 16: 15}.get(i, i) for i in q)) for q in f]
    return quads(name, v, f, material, [i for i in edges if worn and i < len(f)])

def turned(name, at, profile, material, n=10, rot=(0, 0, 0), scale=(1, 1, 1), caps=(True, True), smooth=38):
    """Something turned on a lathe, with few sides. The profile is (radius, z)."""
    v, f = [], []
    for r, z in profile: v += [(max(r, 1e-4) * math.cos(a), max(r, 1e-4) * math.sin(a), z) for a in (2 * math.pi * (i + .5) / n for i in range(n))]
    for j in range(len(profile) - 1): f += [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for i in range(n)]
    if caps[0]: f.append(tuple(reversed(range(n))))
    if caps[1]: f.append(tuple((len(profile) - 1) * n + i for i in range(n)))
    o = add(name, v, f, mat(material)); o.location = at; o.rotation_euler = rot; o.scale = scale
    e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(smooth); return o

def rod(name, points, r, material, n=6, caps=True):
    """A bar bent through the points."""
    P = [Vector(p) for p in points]; v, f = [], []; side = None
    for i, p in enumerate(P):
        d = ((P[min(i + 1, len(P) - 1)] - p).normalized() + (p - P[max(i - 1, 0)]).normalized()).normalized()
        side = (side - d * side.dot(d)).normalized() if side else d.orthogonal().normalized()
        up = d.cross(side); w = r[i] if isinstance(r, (list, tuple)) else r
        v += [p + (side * math.cos(a) + up * math.sin(a)) * w for a in (2 * math.pi * (k + .5) / n for k in range(n))]
    for j in range(len(P) - 1): f += [(j * n + k, j * n + (k + 1) % n, (j + 1) * n + (k + 1) % n, (j + 1) * n + k) for k in range(n)]
    if caps: f += [tuple(reversed(range(n))), tuple((len(P) - 1) * n + k for k in range(n))]
    o = add(name, [tuple(p) for p in v], f, mat(material)); e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(62); return o

def sheet(name, rows, material, closed=False, smooth=True, split=60):
    """Cloth: rows of points of the same length, from the bottom up, seen from the front."""
    n = len(rows[0]); v = [tuple(p) for r in rows for p in r]
    f = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(rows) - 1) for i in range(n if closed else n - 1)]
    o = add(name, v, f, mat(material), smooth=smooth)
    e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(split); return o

def pleats(x0, x1, z, out, deep, folds, phase=0):
    """One row of a hanging curtain: a wave seen from above."""
    n = folds * 2
    return [(x0 + (x1 - x0) * i / n, -(out + (deep if (i + phase) % 2 else 0)), z) for i in range(n + 1)]

def cushion(name, x0, x1, y0, y1, z0, z1, material, r=.03, crown=.02):
    """Upholstery: rounded all around, and a little higher in the middle."""
    X, Y, cx, cy = (x1 - x0) / 2, (y1 - y0) / 2, (x0 + x1) / 2, -(y0 + y1) / 2; rows = []
    for inset, z in ((0, z0), (0, z1 - r), (r * .3, z1 - r * .3), (r, z1)):
        x, y, c = X - inset, Y - inset, max(r - inset, .004)
        rows.append([(cx + sx * (x - (0 if k else c)), cy + sy * (y - (c if k else 0)), z) for sx, sy, order in ((1, -1, (0, 1)), (1, 1, (1, 0)), (-1, 1, (0, 1)), (-1, -1, (1, 0))) for k in order])
    v = [p for q in rows for p in q] + [(cx, cy, z1 + crown)]; n = 8
    f = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(3) for i in range(n)] + [(3 * n + i, 3 * n + (i + 1) % n, 4 * n) for i in range(n)]
    o = add(name, v, f, mat(material)); return o

def shape(name, points, at, thick, material, both=True):
    """A flat outline in (x, z) with a thickness, such as a number on a plaque. at is the middle of its back."""
    v = [(at[0] + x, at[1] - t, at[2] + z) for t in (0, thick) for x, z in points]; n = len(points)
    f = [tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    if both: f.append(tuple(reversed(range(n))))
    return quads(name, v, f, material)

def moved(objs, at=(0, 0, 0), rot=(0, 0, 0), name='set'):
    """Several pieces placed together."""
    return group(name, objs, at, rot)

def legs(name, x, y0, y1, z, r, material, shape_=((.55, 0), (.75, .04), (1, .8), (1, 1)), n=4):
    """Four legs, thin at the foot."""
    return [turned(f'{name}{sx}{y}', (sx * x, -y, 0), [(r * a, z * b) for a, b in shape_], material, n, caps=(False, False), smooth=50) for sx in (-1, 1) for y in (y0, y1)]

def diamond_(name, x, y, z, r, material='brass_old', high=.007):
    return quads(name, [(x - r, y, z), (x, y, z - r), (x + r, y, z), (x, y, z + r), (x, y - high, z)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], material)

def disc(name, x, y, z, r, material, n=8):
    """A flat round thing that lies on something."""
    return quads(name, [(x + r * math.cos(2 * math.pi * k / n), y + r * math.sin(2 * math.pi * k / n), z) for k in range(n)], [tuple(range(n))], material)
