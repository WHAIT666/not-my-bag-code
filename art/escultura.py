"""Carved shapes. A shape is a function that says how far points are from its surface, with less than 0 inside, so that
pieces melt into each other, cut each other and take paint along any line. Axes of esqueleto.py: X left, Y up, Z front."""
import bmesh
from base import *

def V(*p): return np.array(p, np.float32)
def size(p): return np.sqrt((p * p).sum(-1))

def ball_(c, r): c = V(*c); return lambda p: size(p - c) - r
def egg(c, r, turn=None):
    """An ellipsoid. turn is a 3x3 matrix, such as those of E()."""
    c, r = V(*c), V(*r); T = np.array(turn, np.float32) if turn else None
    def f(p):
        q = p - c; q = q @ T if turn else q; k = size(q / r); return k * (k - 1) / np.maximum(size(q / (r * r)), 1e-6)
    return f
def rod(a, b, ra, rb=None):
    a, b = V(*a), V(*b); d = b - a; L2 = float(d @ d); rb = ra if rb is None else rb
    def f(p):
        t = np.clip(((p - a) @ d) / L2, 0, 1); return size(p - a - t[..., None] * d) - (ra + (rb - ra) * t)
    return f
def line(pts, radii, k=.004):
    """Rods one after the other."""
    r = radii if hasattr(radii, '__len__') else [radii] * len(pts); return join(k, *(rod(a, b, p, q) for a, b, p, q in zip(pts, pts[1:], r, r[1:])))
def brick(c, half, r=.004, turn=None):
    c, h = V(*c), V(*half) - r; T = np.array(turn, np.float32) if turn else None
    def f(p):
        q = p - c; q = np.abs(q @ T if turn else q) - h; return size(np.maximum(q, 0)) + np.minimum(q.max(-1), 0) - r
    return f
def rings(keys):
    """A smooth line through rings, each (y, half width, half depth[, z of the middle[, x of the middle]]): gives the last four at any height."""
    K = np.array([tuple(k) + (0,) * (5 - len(k)) for k in keys], np.float32); K = K[np.argsort(K[:, 0])]; ys = K[:, 0]; d = np.gradient(K, axis=0) / np.maximum(np.gradient(ys), 1e-5)[:, None]
    def at(y):
        y = np.clip(y, ys[0], ys[-1]); i = np.clip(np.searchsorted(ys, y) - 1, 0, len(ys) - 2); h = ys[i + 1] - ys[i]; t = ((y - ys[i]) / h)[..., None]; h = h[..., None]
        return (K[i] * (2 * t ** 3 - 3 * t * t + 1) + d[i] * h * (t ** 3 - 2 * t * t + t) + K[i + 1] * (3 * t * t - 2 * t ** 3) + d[i + 1] * h * (t ** 3 - t * t))[..., 1:]
    return at, float(ys[0]), float(ys[-1])
def stack(keys, square=2.0, flat=.006):
    """A body of rings, round (2) or more square."""
    at, low, high = rings(keys)
    def f(p):
        k = at(p[..., 1]); rx, rz = np.maximum(k[..., 0], .002), np.maximum(k[..., 1], .002); a = np.abs(p[..., 0] - k[..., 3]) / rx; b = np.abs(p[..., 2] - k[..., 2]) / rz
        side = ((a ** square + b ** square) ** (1 / square) - 1) * np.minimum(rx, rz); end = np.maximum(low - p[..., 1], p[..., 1] - high)
        return blend(side, end, -flat) if flat else np.maximum(side, end)
    return f
def front(f, x, y, out=0):
    """The point of a shape that somebody in front sees there, or a little before it."""
    z = np.arange(.32, -.1, -.0005, np.float32); hit = f(np.stack([np.full_like(z, x), np.full_like(z, y), z], -1)) < 0; return Vector((x, y, float(z[hit.argmax()]) + out))

def blend(a, b, k):
    """The smaller one, or the larger one with k below 0, with a round seam."""
    if k < 0: return -blend(-a, -b, -k)
    if k == 0: return np.minimum(a, b)
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h)
def _all(k, fs, sign):
    def f(p):
        d = fs[0](p)
        for g in fs[1:]: d = blend(d, g(p), k * sign) if k else (np.minimum if sign > 0 else np.maximum)(d, g(p))
        return d
    return f
def join(k, *fs): return _all(k, fs, 1)
def both(k, *fs): return _all(k, fs, -1)
def cut(k, f, *gs): return _all(k, [f, *(lambda p, g=g: -g(p) for g in gs)], -1)
def grow(f, by): return lambda p: f(p) - by
def shell(f, thick): return lambda p: np.abs(f(p)) - thick / 2
def twin(f):
    """The same on both sides. Write it for the left, where X is above 0."""
    def g(p): q = p.copy(); q[..., 0] = np.abs(q[..., 0]); return f(q)
    return g
def where(g): return lambda p: g(p[..., 0], p[..., 1], p[..., 2])
def half(at, look):
    """Everything behind a plane that looks this way."""
    a, n = V(*at), V(*look); n = n / size(n); return lambda p: (p - a) @ n
def pleats(f, n, deep, y0, y1, turn=0):
    """Folds that go from nothing at y0 to their full depth at y1."""
    return lambda p: f(p) - deep * np.clip((p[..., 1] - y0) / (y1 - y0), 0, 1) * np.cos(n * np.arctan2(p[..., 0], p[..., 2]) + turn)
def turned(f, at, turn):
    at, T = V(*at), np.array(turn, np.float32); return lambda p: f((p - at) @ T + at)

def _net(f, lo, hi, step):
    lo, hi = V(*lo), V(*hi); n = np.ceil((hi - lo) / step).astype(int) + 1
    grid = lambda n, step: np.stack(np.meshgrid(*(lo[i] + step * np.arange(n[i], dtype=np.float32) for i in range(3)), indexing='ij'), -1)
    # First every fourth point, and then all of them only where the surface can be.
    rough = f(grid(n // 4 + 2, step * 4).reshape(-1, 3)).reshape(n // 4 + 2); near = [np.arange(k) + 2 >> 2 for k in n]; F = rough[np.ix_(*near)].astype(np.float32); close = np.abs(F) < step * 9
    F[close] = f(np.stack([lo[i] + step * w.astype(np.float32) for i, w in enumerate(np.nonzero(close))], -1)); s = F < 0
    c = tuple(n - 1); total = np.zeros((*c, 3), np.float32); hits = np.zeros(c, np.int16)
    def at(a, o): return a[o[0]:o[0] + c[0], o[1]:o[1] + c[1], o[2]:o[2] + c[2]]
    for d in range(3):
        for u in (0, 1):
            for v in (0, 1):
                a = [0, 0, 0]; a[(d + 1) % 3], a[(d + 2) % 3] = u, v; b = list(a); b[d] = 1; fa, fb = at(F, a), at(F, b); on_ = (fa < 0) != (fb < 0)
                t = np.where(on_, fa / np.where(on_, fa - fb, 1), 0); q = np.zeros((*c, 3), np.float32); q[..., :] = a; q[..., d] = t; total += q * on_[..., None]; hits += on_
    live = hits > 0; index = np.full(c, -1); index[live] = np.arange(live.sum()); base = np.stack(np.nonzero(live), -1); X = lo + step * (base + total[live] / hits[live][:, None]); quads = []
    for d in range(3):
        a, b = (d + 1) % 3, (d + 2) % 3; i = [slice(1, -1)] * 3; i[d] = slice(0, -1); j = list(i); j[d] = slice(1, None); inside, out = s[tuple(i)], s[tuple(j)]
        w = np.stack(np.nonzero(inside != out), -1); flip = inside[tuple(w.T)]; w += [1 if e != d else 0 for e in range(3)]; ring = []
        for u, v in ((0, 0), (1, 0), (1, 1), (0, 1)): q = w.copy(); q[:, a] -= u; q[:, b] -= v; ring.append(index[tuple(q.T)])
        q = np.stack(ring, -1); q[~flip] = q[~flip][:, ::-1]; quads.append(q)
    return X, np.concatenate(quads)

def slope(f, p, e=.0012):
    g = np.stack([f(p + e * V(*(i == j for j in range(3)))) - f(p - e * V(*(i == j for j in range(3)))) for i in range(3)], -1); return g / np.maximum(size(g), 1e-9)[:, None], size(g) / (2 * e)

def _paint(X, T, M, g, colour):
    """Cuts the triangles along g = 0, so that the edge of the paint is a clean line."""
    s = g(X); s = np.where(np.abs(s) < 2e-4, -2e-4, s); X = list(X); made = {}; out, kinds = [], []; edges = []
    def middle(a, b):
        k = (min(a, b), max(a, b))
        if k not in made: made[k] = len(X); X.append(X[a] + (X[b] - X[a]) * (s[a] / (s[a] - s[b])))
        return made[k]
    for t, m in zip(T, M):
        inside = [s[v] < 0 for v in t]; n = sum(inside)
        if n in (0, 3): out.append(t); kinds.append(colour if n else m); continue
        i = inside.index(True) if n == 1 else inside.index(False); a, b, c = t[i], t[(i + 1) % 3], t[(i + 2) % 3]; p, q = middle(a, b), middle(a, c); one, two = (colour, m) if n == 1 else (m, colour)
        out += [(a, p, q), (p, b, c), (p, c, q)]; kinds += [one, two, two]
    return np.array(X, np.float32), np.array(out), np.array(kinds)

def _finer(X, T, M, f, g, longest):
    """More triangles beside the edge of the paint, or a round spot would have corners."""
    for _ in range(4):
        s = g(X); E = np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1); E, back = np.unique(E, axis=0, return_inverse=True); L = size(X[E[:, 0]] - X[E[:, 1]]); a, b = s[E[:, 0]], s[E[:, 1]]
        split = (L > abs(longest)) & ((a * b < 0) | (longest < 0) & (np.minimum(np.abs(a), np.abs(b)) < L * .4))
        if not split.any(): break
        new = np.full(len(E), -1); new[split] = len(X) + np.arange(split.sum()); N = (X[E[split, 0]] + X[E[split, 1]]) / 2; n, k = slope(f, N); N -= n * np.clip(f(N) / np.maximum(k, .3), -.002, .002)[:, None]; X = np.concatenate([X, N])
        w = new[back.reshape(3, -1)].T; out, kinds = [], []
        for (p, q, r), (i, j, k), m in zip(T.tolist(), w.tolist(), M.tolist()):
            n = (i >= 0) + (j >= 0) + (k >= 0)
            while n in (1, 2) and not (i >= 0 and (n == 1 or j >= 0)): p, q, r, i, j, k = q, r, p, j, k, i
            t = [(p, q, r)] if n == 0 else [(p, i, r), (i, q, r)] if n == 1 else [(i, q, j), (p, i, j), (p, j, r)] if n == 2 else [(p, i, k), (i, q, j), (k, j, r), (i, j, k)]
            out += t; kinds += [m] * len(t)
        T, M = np.array(out), np.array(kinds)
    return X, T, M

def carve(name, f, lo, hi, m, tris=1000, step=.004, paint=(), soft=.0016, crisp=.009):
    """A shape between two corners as a mesh of about that many triangles. paint: (shape, material[, longest
    side of a triangle at its edge, below 0 for a thin line]), each over the ones before."""
    X, Q = _net(f, lo, hi, step)
    for _ in range(3):
        n, k = slope(f, X); X = X - n * np.clip(f(X) / np.maximum(k, .3), -step, step)[:, None]
    me = bpy.data.meshes.new(name); me.from_pydata(X.tolist(), [], Q.tolist()); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, tris / (len(Q) * 2)); bpy.context.view_layer.update(); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); e.calc_loop_triangles()
    X = np.empty(len(e.vertices) * 3, np.float32); e.vertices.foreach_get('co', X); X = X.reshape(-1, 3); T = np.empty(len(e.loop_triangles) * 3, np.int32); e.loop_triangles.foreach_get('vertices', T); T = T.reshape(-1, 3)
    bpy.data.objects.remove(o); bpy.data.meshes.remove(me); M = np.zeros(len(T), int); mats = [m]
    for g, colour, *own in paint:
        mats.append(colour); X, T, M = _paint(*_finer(X, T, M, f, g, own[0] if own else crisp), g, len(mats) - 1)
    n, _ = slope(f, X, soft); me = bpy.data.meshes.new(name); me.from_pydata(np.stack([X[:, 0], -X[:, 2], X[:, 1]], -1).tolist(), [], T.tolist())
    for q in mats: me.materials.append(q)
    me.polygons.foreach_set('material_index', M); me.polygons.foreach_set('use_smooth', np.ones(len(T), bool)); me.update()
    me.normals_split_custom_set_from_vertices(np.stack([n[:, 0], -n[:, 2], n[:, 1]], -1).tolist())
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o

def drawn(f, back=.02):
    """A line drawn on the front, whatever the depth of the surface under it."""
    def g(p): q = p.copy(); q[..., 2] = 0; return np.maximum(f(q), back - p[..., 2])
    return g

def mesh(name, X, F, mats, kinds=None, bend=50):
    """Points in the axes of the poses, as an object with sharp edges where the surface bends by more than that."""
    me = bpy.data.meshes.new(name); me.from_pydata([(x, -z, y) for x, y, z in X], [], F); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for q in mats: me.materials.append(q)
    for p, k in zip(me.polygons, kinds or [0] * len(F)): p.material_index = k; p.use_smooth = True
    e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(bend); return o

def sheet(name, at, nu, nv, outer, inner=None, thick=.007, other=None):
    """Cloth: at(u, v) is a point for u and v from 0 to 1. Seen from outside, u goes to the right and v goes down.
    other: (material, first and last u) of a strip that has its own."""
    P = [[Vector(at(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]; X, back = [], []
    for j in range(nv + 1):
        for i in range(nu + 1):
            n = (P[j][min(i + 1, nu)] - P[j][max(i - 1, 0)]).cross(P[max(j - 1, 0)][i] - P[min(j + 1, nv)][i]).normalized(); X.append(P[j][i]); back.append(P[j][i] - n * thick)
    c, n = nu + 1, len(X); X += back; F, K = [], []
    for j in range(nv):
        for i in range(nu): a = j * c + i; F += [(a, a + c, a + c + 1, a + 1), (n + a, n + a + 1, n + a + c + 1, n + a + c)]; K += [2 if other and other[1] <= (i + .5) / nu <= other[2] else 0, 1]
    ring = [i for i in range(c)] + [j * c + nu for j in range(1, nv + 1)] + [nv * c + i for i in range(nu - 1, -1, -1)] + [j * c for j in range(nv - 1, 0, -1)]
    for a, b in zip(ring, ring[1:] + ring[:1]): F.append((a, b, n + b, n + a)); K.append(0)
    return mesh(name, X, F, [outer, inner or outer] + ([other[0]] if other else []), K)

def hide(objs, *fs):
    """Throws away the triangles that lie inside these shapes, such as the scalp under a hat."""
    for o in objs:
        me = o.data; X = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', X); X = X.reshape(-1, 3)
        X = np.stack([X[:, 0], X[:, 2], -X[:, 1]], -1); gone = np.min([f(X) for f in fs], 0) < -.002; b = bmesh.new(); b.from_mesh(me); b.verts.ensure_lookup_table()
        bmesh.ops.delete(b, geom=[f for f in b.faces if all(gone[v.index] for v in f.verts)], context='FACES'); b.to_mesh(me); b.free()
    return objs

def bell(name, keys, s, m, lining, folds=0, deep=.006, rows=3, lap=16, columns=16, other=None):
    """Half a skirt, for one leg, stuffed like a doll: the two halves lap over each other in front and behind, so that a step does not open them."""
    at, low, high = rings(keys); n = folds * 2 if folds else columns
    def cloth(u, v):
        y = mix_(high, low, v); rx, rz, z, _ = at(np.float32(y)); a = math.radians(mix_(-lap, 180 + lap, u)); a = a if s > 0 else -math.radians(mix_(180 + lap, -lap, u)); k = 1 + (deep if round(u * n) % 2 else -deep) * v * 10 if folds else 1
        return (float(rx) * k * math.sin(a), y, float(z) + float(rz) * k * math.cos(a))
    c = n + 1; X = [Vector(cloth(i / n, j / rows)) for j in range(rows + 1) for i in range(c)]; strip = lambda i: other and abs(mix_(-lap, 180 + lap, (i + .5) / n) if s > 0 else mix_(180 + lap, -lap, (i + .5) / n)) <= other[1]
    F = [(j * c + i, (j + 1) * c + i, (j + 1) * c + i + 1, j * c + i + 1) for j in range(rows) for i in range(n)]; K = [2 if strip(i) else 0 for j in range(rows) for i in range(n)]
    # Closed towards the other leg and below, for a raised knee would show an empty shell.
    F += [(j * c + n, (j + 1) * c + n, (j + 1) * c, j * c) for j in range(rows)] + [tuple(range(rows * c + n, rows * c - 1, -1)), tuple(range(c))]; K += [1] * (rows + 2)
    return mesh(name, X, F, [m, lining] + ([other[0]] if other else []), K)
def mix_(a, b, t): return a + (b - a) * t
