"""Shared helpers for every model of the game. Metres, Z up, front is -Y (it becomes +Z in Unity).

A model is a tree of simple pieces. Everything under group() is merged into one mesh; everything under part() stays
its own object, turning around the part's origin. export() writes the FBX that tools/art.ps1 gives to Unity."""
import bpy, datetime, json, math, pathlib, random, zlib
import numpy as np
from mathutils import Vector, Matrix

HERE = pathlib.Path(__file__).resolve().parent
ART = HERE.parent / 'unity/Assets/Game/Art'
PALETTE = {m['name']: m for m in json.loads((HERE / 'palette.json').read_text(encoding='utf-8'))['materials']}

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def save(path, data):
    """Leaves an identical file alone, so nothing is imported again without a reason."""
    if not path.exists() or path.read_bytes() != data:
        path.parent.mkdir(parents=True, exist_ok=True); path.write_bytes(data)
    print(f'[art] {path.relative_to(ART).as_posix()}')

def lin(h):
    c = [int(h[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c) + (1,)

def mat(name):
    """A material of palette.json. Blender shows only its plain colour: the texture is added in Unity, by name."""
    if name in bpy.data.materials: return bpy.data.materials[name]
    if name not in PALETTE: raise KeyError(f"material '{name}' is not in art/palette.json")
    p = PALETTE[name]; m = bpy.data.materials.new(name); m.use_nodes = True
    c = lin(p['colour']); b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = c; b.inputs['Roughness'].default_value = p['rough']; b.inputs['Metallic'].default_value = p.get('metal', 0)
    if p.get('emit'): b.inputs['Emission Color'].default_value = c; b.inputs['Emission Strength'].default_value = p['emit']
    if p.get('alpha', 1) < 1: b.inputs['Alpha'].default_value = p['alpha']; m.surface_render_method = 'BLENDED'
    return m

def add(name, verts, faces, m, smooth=True, bevel=0, segs=2, sub=0):
    """The bevel of wood and paint takes the worn material that the palette names as its edge."""
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.validate(); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(m)
    for p in me.polygons: p.use_smooth = smooth
    if bevel:
        v = o.modifiers.new('b', 'BEVEL'); v.width = bevel; v.segments = segs; v.limit_method = 'ANGLE'; v.harden_normals = True
        edge = PALETTE[m.name].get('edge')
        if edge: me.materials.append(mat(edge)); v.material = 1
    if sub:
        s = o.modifiers.new('s', 'SUBSURF'); s.levels = s.render_levels = sub
    return o

def box(name, at, size, m, bevel=.008, rot=(0, 0, 0), taper=1, segs=2):
    x, y, z = (s / 2 for s in size)
    v = [(sx * x * (taper if sz > 0 else 1), sy * y * (taper if sz > 0 else 1), sz * z) for sz in (-1, 1) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    f = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    o = add(name, v, f, m, smooth=bevel > 0, bevel=min(bevel, min(size) * .45), segs=segs); o.location = at; o.rotation_euler = rot; return o

def lathe(name, at, profile, m, n=24, rot=(0, 0, 0), scale=(1, 1, 1), sub=0):
    v, f = [], []
    for r, z in profile: v += [(max(r, 1e-4) * math.cos(a), max(r, 1e-4) * math.sin(a), z) for a in (2 * math.pi * i / n for i in range(n))]
    for j in range(len(profile) - 1): f += [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for i in range(n)]
    f += [tuple(reversed(range(n))), tuple((len(profile) - 1) * n + i for i in range(n))]
    o = add(name, v, f, m, sub=sub); o.location = at; o.rotation_euler = rot; o.scale = scale
    e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(42); return o

def ball(name, at, r, m, scale=(1, 1, 1), n=20):
    k = 10
    return lathe(name, at, [(r * math.sin(math.pi * i / k), -r * math.cos(math.pi * i / k)) for i in range(k + 1)], m, n, scale=scale)

def limb(name, a, b, r0, r1, m, n=16, round_=True):
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    p = [(r0 * .45, -r0 * .25), (r0 * .85, 0), (r0, r0 * .35), ((r0 + r1) / 2 * 1.04, L / 2), (r1, L - r1 * .35), (r1 * .85, L), (r1 * .45, L + r1 * .25)] if round_ else [(r0, 0), (r1, L)]
    o = lathe(name, a, p, m, n); o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = d.to_track_quat('Z', 'Y'); return o

def tube(name, pts, r, m, res=8):
    c = bpy.data.curves.new(name, 'CURVE'); c.dimensions = '3D'; c.bevel_depth = r; c.bevel_resolution = 3; c.resolution_u = res; c.use_fill_caps = True
    s = c.splines.new('BEZIER'); s.bezier_points.add(len(pts) - 1)
    for p, q in zip(s.bezier_points, pts): p.co = q; p.handle_left_type = p.handle_right_type = 'AUTO'
    o = bpy.data.objects.new(name, c); bpy.context.scene.collection.objects.link(o); c.materials.append(m); return o

def group(name, objs, at=(0, 0, 0), rot=(0, 0, 0), scale=1):
    e = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(e)
    for o in objs:
        if o.parent is None: o.parent = e
    e.location = at; e.rotation_euler = rot; e.scale = (scale,) * 3; return e

def light(kind, at, power, colour, size=.1, rot=(0, 0, 0), **k):
    d = bpy.data.lights.new(kind, kind); d.energy = power; d.color = lin(colour)[:3]
    if kind != 'SUN': d.shadow_soft_size = size
    for a, b in k.items(): setattr(d, a, b)
    o = bpy.data.objects.new(kind, d); bpy.context.scene.collection.objects.link(o); o.location = at; o.rotation_euler = rot; return o

def camera(at, look, fov):
    c = bpy.data.cameras.new('c'); c.angle = math.radians(fov); o = bpy.data.objects.new('c', c); bpy.context.scene.collection.objects.link(o)
    o.location = at; o.rotation_euler = (Vector(look) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.scene.camera = o; return o

def loft(name, at, size, radius, profile, m, n=4, cuts=0, keep=None, cap=(True, True)):
    """A rounded box built from rings, for hollow things. profile is (inset, z) from the outside bottom, over the rim and
    down the inside. cuts adds a line that far from each corner, and keep(centre) chooses which faces stay."""
    X, Y = size[0] / 2, size[1] / 2; v, f = [], []
    for inset, z in profile:
        x, y, r = X - inset, Y - inset, max(radius - inset, .002); ring = []
        for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            arc = [(sx * (x - r) + r * math.cos(a), sy * (y - r) + r * math.sin(a)) for a in (math.pi / 2 * (k + i / n) for i in range(n + 1))]
            if cuts:
                a, b = (sx * x, sy * (Y - cuts)), (sx * (X - cuts), sy * y)
                arc = [a, *arc, b] if k % 2 == 0 else [b, *arc, a]
            ring += arc
        v += [(p, q, z) for p, q in ring]
    c = len(ring)
    for j in range(len(profile) - 1): f += [(j * c + i, j * c + (i + 1) % c, (j + 1) * c + (i + 1) % c, (j + 1) * c + i) for i in range(c)]
    if cap[0]: f.append(tuple(reversed(range(c))))
    if cap[1]: f.append(tuple((len(profile) - 1) * c + i for i in range(c)))
    if keep: f = [q for q in f if keep(sum((Vector(v[i]) for i in q), Vector()) / len(q))]
    o = add(name, v, f, m); o.location = at
    e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(50); return o

def band(name, x, path, width, thick, m):
    """A flat strip laid on a path of (y, z), such as a strap. The outside is on the left of the path seen from +X."""
    P = [Vector(q) for q in path]; v = []
    for i, q in enumerate(P):
        d = (P[min(i + 1, len(P) - 1)] - q).normalized() + (q - P[max(i - 1, 0)]).normalized(); out = q + Vector((d.y, -d.x)).normalized() * thick
        v += [(x + s * width / 2, *c) for c in (q, out) for s in (-1, 1)]
    f = [(1, 0, 2, 3), tuple(len(v) - 4 + i for i in (0, 1, 3, 2))]
    for a in range(0, len(v) - 4, 4): f += [(a, a + 1, a + 5, a + 4), (a + 3, a + 2, a + 6, a + 7), (a + 2, a, a + 4, a + 6), (a + 1, a + 3, a + 7, a + 5)]
    return add(name, v, f, m, bevel=thick * .3, segs=1)

def part(name, objs, at=(0, 0, 0), rot=(0, 0, 0)):
    """A piece that moves in the game, such as a lid. Its children are placed from its hinge, which is at."""
    e = group(name, objs, at, rot); e['part'] = 1; return e

def unwrap(me, seed):
    """Box projection in metres, one unit of UV per metre, with U (the grain) along the longest side of the piece."""
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    order = [int(i) for i in np.argsort(-np.round(np.ptp(co, axis=0), 4), kind='stable')]
    uv = np.empty((len(me.loops), 2), np.float32); shift = random.Random(seed); shift = shift.random(), shift.random()
    for p in me.polygons:
        side = max(range(3), key=lambda i: round(abs(p.normal[i]), 3))
        a, b = (i for i in order if i != side)
        at = co[list(p.vertices)]; s = slice(p.loop_start, p.loop_start + p.loop_total)
        uv[s, 0] = at[:, a] + shift[0]; uv[s, 1] = at[:, b] + shift[1]
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', uv.ravel())

def tidy():
    for me in [x for x in bpy.data.meshes if not x.users]: bpy.data.meshes.remove(me)

def steady_fbx():
    """The exporter writes the clock, and identifiers that Python shuffles in every run. Both are fixed here."""
    from io_scene_fbx import export_fbx_bin as fbx, fbx_utils
    fbx_utils.hash = lambda key: zlib.crc32(repr(key).encode()); fbx_utils._keys_to_uuids.clear(); fbx_utils._uuids_to_keys.clear()
    fbx.plain_header = header = getattr(fbx, 'plain_header', fbx.fbx_header_elements)
    fbx.fbx_header_elements = lambda out, data, time=None: header(out, data, datetime.datetime(2026, 1, 1))

def export(name, root, folder=''):
    """Writes Art/Resources/Art/<folder>/<name>.fbx and removes the model from the scene."""
    steady_fbx()

    def up(o):
        while o not in pieces: o = o.parent
        return o
    bpy.context.view_layer.update(); view = bpy.context.evaluated_depsgraph_get(); home = root.matrix_world.inverted()
    tree = [root, *root.children_recursive]; pieces = {o: [] for o in tree if o == root or o.get('part')}
    for o in tree:
        if o.type not in ('MESH', 'CURVE'): continue
        me = bpy.data.meshes.new_from_object(o.evaluated_get(view), preserve_all_data_layers=True, depsgraph=view)
        at, turn, scale = o.matrix_world.decompose()
        me.transform(Matrix.Diagonal((*scale, 1))); unwrap(me, zlib.crc32(o.name.encode()))
        me.transform(up(o).matrix_world.inverted() @ Matrix.LocRotScale(at, turn, None)); pieces[up(o)].append(me)
    plan = [(o.name, home @ o.matrix_world, None if o == root else up(o.parent).name, [bpy.data.objects.new('_', me) for me in made] or [bpy.data.objects.new('_', None)]) for o, made in pieces.items()]
    for o in tree: bpy.data.objects.remove(o)
    tidy()

    done = {}
    for own, where, above, each in plan:
        o = each[0]
        for x in each: bpy.context.scene.collection.objects.link(x)
        if len(each) > 1:
            with bpy.context.temp_override(active_object=o, object=o, selected_objects=each, selected_editable_objects=each): bpy.ops.object.join()
        o.name = own; done[own] = o
        if o.type == 'MESH':
            tidy(); o.data.name = own; used = {p.material_index for p in o.data.polygons}
            for i in reversed(range(len(o.data.materials))):
                if i not in used: o.data.materials.pop(index=i)
        if above: o.parent = done[above]; o.matrix_local = done[above].matrix_world.inverted() @ where
        bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    for o in done.values(): o.select_set(True)
    draft = pathlib.Path(bpy.app.tempdir) / 'model.fbx'
    bpy.ops.export_scene.fbx(filepath=str(draft), use_selection=True, object_types={'EMPTY', 'MESH'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        apply_scale_options='FBX_SCALE_UNITS', mesh_smooth_type='OFF', use_triangles=True, bake_anim=False, path_mode='STRIP')
    save(ART / 'Resources/Art' / folder / f'{name}.fbx', draft.read_bytes())
    print(f"{name}: {sum(len(p.vertices) - 2 for o in done.values() if o.type == 'MESH' for p in o.data.polygons)} triangles, parts {', '.join(done)}")
    for o in done.values(): bpy.data.objects.remove(o)
    tidy()
