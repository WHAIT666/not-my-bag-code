"""What the twelve items share. Axes of escultura.py: X left, Y up, Z front, and 0 is where a hand takes the thing: for
a large one, between the two hands. Each function of objetos1.py and objetos2.py gives the pieces of one item."""
from boneco import *
Q = math.pi / 2

# The six shapes of boneco.py, drawn finer: here they are ten times larger than on an armband.
LINES = list(SHAPES.values())
LINES[0] = [(.022 * math.sin(a), .022 * math.cos(a)) for a in (2 * math.pi * k / 32 for k in range(32))]
LINES[5] = [(.0262 * math.sin(a) ** 3, .0017 * (13 * math.cos(a) - 5 * math.cos(2 * a) - 2 * math.cos(3 * a) - math.cos(4 * a)) + .003) for a in (2 * math.pi * k / 36 for k in range(36))]

def P(x, y, z): return x, -z, y
def ball3(name, at, r, m, scale=(1, 1, 1), n=10, k=5): return spot(name, at, r, m, scale, n, k)
def turn(name, at, profile, m, n=16, face='up', scale=(1, 1, 1), tilt=(0, 0, 0)):
    """A profile of (radius, height), turned around the way it looks: up, front or left."""
    r = {'up': (0, 0, 0), 'front': (Q, 0, 0), 'left': (0, Q, 0)}[face]; return lathe(name, P(*at), profile, mat(m), n, tuple(a + math.radians(b) for a, b in zip(r, tilt)), scale)
def ring(name, at, profile, m, n=16, face='up'):
    """The same without the two ends, for what is hollow or lies on something."""
    o = turn(name, at, profile, m, n, face); me = o.data; k = len(me.polygons); b = bmesh.new(); b.from_mesh(me); b.faces.ensure_lookup_table()
    bmesh.ops.delete(b, geom=[b.faces[k - 2], b.faces[k - 1]], context='FACES_ONLY'); b.to_mesh(me); b.free(); return o
def brick3(name, at, size, m, bevel=.004, tip=0, segs=1):
    """tip is in degrees, seen from the front."""
    return box(name, P(*at), (size[0], size[2], size[1]), mat(m), bevel, (0, -math.radians(tip), 0), segs=segs)
def rope(name, pts, r, m, res=4, round_=1):
    """A thin one casts no shadow, because the engine pulls shadows in by more than its thickness, and it would lie in its own."""
    o = tube(name, [P(*q) for q in pts], r, mat(m), res); o.data.bevel_resolution = round_ if r > .003 else 0; o['fine'] = r < .0066; return o
def plate(name, line, depth, back, m, bend=30):
    """A flat shape seen from the front, as thick as from back to depth."""
    if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(line, line[1:] + line[:1])) < 0: line = line[::-1]
    n = len(line); X = [(x, y, z) for z in (depth, back) for x, y in line]
    return mesh(name, X, [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(k, n + k, n + (k + 1) % n, (k + 1) % n) for k in range(n)], [mat(m)], bend=bend)
def moves(name, objs, at):
    """A part that turns around this point. Its pieces are written where they are, and not from the point."""
    for o in objs: o.location = Vector(o.location) - Vector(P(*at))
    return part(name, objs, P(*at))
def make(name, pieces):
    fine = [o for o in pieces if o.get('fine')]; return group(name, [o for o in pieces if o not in fine] + ([part('fine', fine)] if fine else []))
def turned_body(name, keys, m, n=20, steps=9):
    """The same rings as stack(), as a plain mesh: for large calm shapes, which carve() breaks when it has few triangles."""
    at, low, high = rings(keys); X = []
    for j in range(steps):
        y = mix_(low, high, j / (steps - 1)); rx, rz, z, x = (float(q) for q in at(np.float32(y))); X += [(x + rx * math.sin(a), y, z + rz * math.cos(a)) for a in (2 * math.pi * k / n for k in range(n))]
    F = [(j * n + k, j * n + (k + 1) % n, (j + 1) * n + (k + 1) % n, (j + 1) * n + k) for j in range(steps - 1) for k in range(n)] + [tuple(reversed(range(n))), tuple(range((steps - 1) * n, steps * n))]
    return mesh(name, X, F, [mat(m)], bend=60)
