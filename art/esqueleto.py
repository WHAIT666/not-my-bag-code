"""The one skeleton of every puppet, and the way of a puppet to Unity: rigid pieces that follow one bone each.

Models are built as in base.py: Z up, front -Y, the left hand of the puppet at +X. Poses and joints use the axes of the
file that Unity reads: X to the puppet's left, Y up, Z to the front. Every bone rests without any turn, so in Unity a
bone's own axes are those of the body."""
from base import *

FPS, SHADOW = 30, 1100
TURN = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))     # from the axes of base.py to those of the file

JOINTS = {'Root': (None, (0, 0, 0)), 'Hips': ('Root', (0, .86, 0)), 'Spine': ('Hips', (0, .93, 0)), 'Chest': ('Spine', (0, 1.04, 0)), 'Neck': ('Chest', (0, 1.235, -.005)),
    'Head': ('Neck', (0, 1.295, 0)), 'Jaw': ('Head', (0, 1.365, .01)), 'Lids': ('Head', (0, 1.455, .085)), 'Tray': ('Chest', (0, 1.02, .36)), 'Coat': ('Hips', (.13, .86, .10))}
for S, s in (('L', 1), ('R', -1)):
    JOINTS |= {f'Shoulder.{S}': ('Chest', (s * .06, 1.185, 0)), f'UpperArm.{S}': (f'Shoulder.{S}', (s * .195, 1.185, 0)), f'Forearm.{S}': (f'UpperArm.{S}', (s * .195, .955, 0)),
        f'Hand.{S}': (f'Forearm.{S}', (s * .195, .745, 0)), f'Fingers.{S}': (f'Hand.{S}', (s * .195, .652, -.012)), f'Index.{S}': (f'Hand.{S}', (s * .195, .655, .038)),
        f'Prop.{S}': (f'Hand.{S}', (s * .155, .665, 0)), f'Thigh.{S}': ('Hips', (s * .085, .84, 0)), f'Shin.{S}': (f'Thigh.{S}', (s * .085, .465, 0)), f'Foot.{S}': (f'Shin.{S}', (s * .085, .085, 0))}
PARENT = {b: p for b, (p, _) in JOINTS.items()}
AT = {b: Vector(q) for b, (_, q) in JOINTS.items()}
assert len(JOINTS) == 30

def joint(bone):
    """Where a joint is, in the axes of base.py."""
    x, y, z = AT[bone]; return Vector((x, -z, y))

def on(bone, objs):
    """These pieces follow this bone."""
    for o in objs: o['bone'] = bone
    return objs

def skeleton():
    data = bpy.data.armatures.new('Puppet'); rig = bpy.data.objects.new('Puppet', data); bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode='EDIT')
    for name, (parent, at) in JOINTS.items():
        b = data.edit_bones.new(name); b.head = at; b.tail = Vector(at) + Vector((0, .05, 0)); b.roll = 0
        if parent: b.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    # The file has other axes than Blender. Turning the object back means that its bones arrive in Unity without any turn.
    rig.matrix_world = TURN.inverted(); return rig

def write(name, folder, things, **more):
    steady_fbx(); bpy.ops.object.select_all(action='DESELECT')
    for o in things: o.select_set(True)
    bpy.context.view_layer.objects.active = things[0]; draft = pathlib.Path(bpy.app.tempdir) / 'model.fbx'
    bpy.ops.export_scene.fbx(filepath=str(draft), use_selection=True, object_types={'ARMATURE', 'MESH'}, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
        add_leaf_bones=False, use_armature_deform_only=False, mesh_smooth_type='OFF', use_triangles=True, path_mode='STRIP', **more)
    save(ART / 'Resources/Art' / folder / f'{name}.fbx', draft.read_bytes())

def export_rig(name, meshes, folder='People', shadow=True):
    """meshes: {name of the mesh: pieces}. Each piece carries the bone that on() gave it. What the game shows and hides is a mesh of its own."""
    rig = skeleton(); bpy.context.view_layer.update(); view = bpy.context.evaluated_depsgraph_get(); made = []; count = {}; old = []
    for label, pieces in meshes.items():
        each = []
        for o in pieces:
            for q in [o, *o.children_recursive]:
                old.append(q)
                if q.type not in ('MESH', 'CURVE'): continue
                up = q
                while 'bone' not in up: up = up.parent
                me = bpy.data.meshes.new_from_object(q.evaluated_get(view), preserve_all_data_layers=True, depsgraph=view); at, turn, scale = q.matrix_world.decompose()
                me.transform(Matrix.Diagonal((*scale, 1))); unwrap(me, zlib.crc32(q.name.encode())); me.transform(TURN @ Matrix.LocRotScale(at, turn, None))
                x = bpy.data.objects.new(label, me); bpy.context.scene.collection.objects.link(x); x.vertex_groups.new(name=up['bone']).add(range(len(me.vertices)), 1, 'REPLACE'); each.append(x)
        o = each[0]
        if len(each) > 1:
            with bpy.context.temp_override(active_object=o, object=o, selected_objects=each, selected_editable_objects=each): bpy.ops.object.join()
        used = {p.material_index for p in o.data.polygons}
        for i in reversed(range(len(o.data.materials))):
            if i not in used: o.data.materials.pop(index=i)
        o.name = o.data.name = label; o.parent = rig; o.modifiers.new('rig', 'ARMATURE').object = rig; made.append(o); count[label] = sum(len(p.vertices) - 2 for p in o.data.polygons)
    for o in old: bpy.data.objects.remove(o)
    tidy()
    for o in made: o.name = o.data.name = o.name.split('.')[0]
    # Every lamp draws a shadow six times. A plain copy with one material casts it for the whole body.
    if shadow: made.append(shade(made[0], rig, count['body']))
    write(name, folder, [rig, *made], bake_anim=False)
    print(f"{name}: {sum(count.values())} triangles, {count}")
    for o in [rig, *made]: bpy.data.objects.remove(o)
    tidy()

def shade(body, rig, count):
    o = body.copy(); o.data = body.data.copy(); o.modifiers.clear(); bpy.context.scene.collection.objects.link(o); d = o.modifiers.new('d', 'DECIMATE'); d.ratio = SHADOW / count
    bpy.context.view_layer.update(); view = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(view), preserve_all_data_layers=True, depsgraph=view); o.modifiers.clear(); o.data = me
    while len(me.materials) > 1: me.materials.pop(index=len(me.materials) - 1)
    # A little thinner than the body, or its coarse corners would come out of the clothes and darken them.
    for v, n in [(v, v.normal.copy()) for v in me.vertices]: v.co -= n * .008
    me.polygons.foreach_set('material_index', [0] * len(me.polygons)); o.name = me.name = 'shadow'; o.parent = rig; o.modifiers.new('rig', 'ARMATURE').object = rig; tidy(); return o

# Poses. A pose is {bone: turn from its rest, in the axes of its parent}, with the place of the hips apart.

def E(x=0, y=0, z=0):
    """Degrees: x leans to the front, y turns to the puppet's left, z tips to its right."""
    x, y, z = (math.radians(a) for a in (x, y, z)); return Matrix.Rotation(y, 3, 'Y') @ Matrix.Rotation(x, 3, 'X') @ Matrix.Rotation(z, 3, 'Z')

class Pose(dict):
    def __init__(self, turns=(), hips=(0, 0, 0)):
        super().__init__(turns); self.hips = Vector(hips); self.missed = 0

    def world(self, bone):
        """Turn and place of a joint."""
        if bone is None: return Matrix.Identity(3), Vector()
        up, at = self.world(PARENT[bone]); step = AT[bone] - (AT[PARENT[bone]] if PARENT[bone] else Vector())
        return up @ self.get(bone, Matrix.Identity(3)), at + up @ step + (up @ self.hips if bone == 'Hips' else Vector())

    def face(self, bone, turn):
        """Turns a joint so that it looks this way in the world."""
        self[bone] = self.world(PARENT[bone])[0].inverted() @ turn

    def bend(self, a, b, c, goal, pole, sign):
        """Two bones that reach for a point. The joint between them goes to the side of the pole."""
        goal, pole = Vector(goal), Vector(pole); start = self.world(a)[1]; la, lb = (AT[b] - AT[a]).length, (AT[c] - AT[b]).length
        d = goal - start; far = d.length; reach = min(max(far, abs(la - lb) + .004), la + lb - .0005); self.missed = max(self.missed, abs(far - reach))
        d.normalize(); side = (pole - d * pole.dot(d)).normalized(); cos = (la * la + reach * reach - lb * lb) / (2 * la * reach)
        middle = start + d * la * cos + side * la * math.sqrt(max(0, 1 - cos * cos)); hinge = side.cross(d) * sign
        for bone, p, q in ((a, start, middle), (b, middle, start + d * reach)):
            y = (p - q).normalized(); x = (hinge - y * hinge.dot(y)).normalized(); self.face(bone, Matrix((x, y, x.cross(y))).transposed())

    def leg(self, s, ankle, pitch=0, yaw=0, knee=None):
        S = 'L' if s > 0 else 'R'; self.bend(f'Thigh.{S}', f'Shin.{S}', f'Foot.{S}', ankle, knee or E(0, yaw) @ Vector((0, 0, 1)), 1); self.face(f'Foot.{S}', E(pitch, yaw))

    def arm(self, s, wrist, elbow, fingers, palm):
        """fingers and palm are the directions in which they look."""
        S = 'L' if s > 0 else 'R'; self.bend(f'UpperArm.{S}', f'Forearm.{S}', f'Hand.{S}', wrist, elbow, -1)
        y = -Vector(fingers).normalized(); x = Vector(palm) * -s; x = (x - y * x.dot(y)).normalized(); self.face(f'Hand.{S}', Matrix((x, y, x.cross(y))).transposed())

    def upright(self, S):
        """What this hand holds stands straight, whatever the hand does."""
        self.face(f'Prop.{S}', Matrix.Identity(3)); return self

    def curl(self, s, fingers, index=None, spread=0):
        """Degrees that the fingers close towards the palm."""
        S = 'L' if s > 0 else 'R'; self[f'Fingers.{S}'] = E(-spread, 0, -s * fingers); self[f'Index.{S}'] = E(spread, 0, -s * (fingers if index is None else index))

def export_clips(name, clips, folder='Clips'):
    """clips: {name: (seconds, function that gives the pose at 0 to 1)}. All in one file, which is the only way for their names to arrive."""
    rig = skeleton(); bpy.context.scene.render.fps = FPS; rig.animation_data_create()
    for b in rig.pose.bones: b.rotation_mode = 'QUATERNION'
    for clip, (seconds, pose_at) in clips.items():
        action = bpy.data.actions.new(clip); action.use_fake_user = True; rig.animation_data.action = action; frames = round(seconds * FPS); before = {}; missed = 0
        for f in range(frames + 1):
            pose = pose_at(f / frames); missed = max(missed, pose.missed)
            for b in rig.pose.bones:
                q = pose.get(b.name, Matrix.Identity(3)).to_quaternion()
                if b.name in before and before[b.name].dot(q) < 0: q.negate()
                before[b.name] = b.rotation_quaternion = q; b.keyframe_insert('rotation_quaternion', frame=f)
            rig.pose.bones['Hips'].location = pose.hips; rig.pose.bones['Hips'].keyframe_insert('location', frame=f)
        print(f'{clip}: {frames} frames, a hand or foot is {missed * 1000:.0f} mm short at worst')
    rig.animation_data.action = None
    for b in rig.pose.bones: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
    write(name, folder, [rig], bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)
    bpy.data.objects.remove(rig)
