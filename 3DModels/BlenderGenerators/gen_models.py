"""Blender (4.3) generator for the Ashgrove key models.
Run: blender -b --python gen_models.py -- <out_dir> <model> [<model> ...]
Models: drowned, doll, key, phone, keypad
Each model: built from shaped parts -> joined -> smart UV -> procedural materials baked (colour + AO)
-> FBX export (+ preview renders). Blender: Z up, models face -Y.
"""
import bpy, bmesh, math, random, sys, os
from mathutils import Vector, Matrix, Euler

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
MODELS = argv[1:]
os.makedirs(OUT, exist_ok=True)
random.seed(7)

# ----------------------------------------------------------------------------- scene helpers
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 24
    sc.render.bake.margin = 4
    sc.unit_settings.system = 'METRIC'

def activate(obj, select_only=True):
    if select_only:
        bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

def apply_mods(obj):
    activate(obj)
    for m in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)

def set_mat(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)

def shade_flat(obj):
    for p in obj.data.polygons:
        p.use_smooth = False

def shade_smooth(obj):
    for p in obj.data.polygons:
        p.use_smooth = True

def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name; o.data.name = name
    return o

def add_cyl(name, r, depth, loc, rot=(0, 0, 0), verts=8, r2=None, cap=True):
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot,
                                            end_fill_type='NGON' if cap else 'NOTHING')
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=depth, location=loc, rotation=rot,
                                        end_fill_type='NGON' if cap else 'NOTHING')
    o = bpy.context.active_object; o.name = name
    return o

def add_box(name, size, loc, rot=(0, 0, 0), bevel=0.0, seg=1):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object; o.name = name
    o.scale = size
    activate(o); bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0:
        m = o.modifiers.new("Bevel", 'BEVEL'); m.width = bevel; m.segments = seg; m.limit_method = 'ANGLE'
    return o

def add_sphere(name, r, loc, scale=(1, 1, 1), seg=10, rings=7):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings, radius=r, location=loc)
    o = bpy.context.active_object; o.name = name
    o.scale = scale
    activate(o); bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return o

def finalize(o):
    activate(o)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# ----------------------------------------------------------------------------- materials
def new_mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bsdf.inputs['Roughness'].default_value = 0.9
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    tc = nt.nodes.new('ShaderNodeTexCoord')
    return m, nt, bsdf, tc

def noise(nt, tc, scale, detail=4.0, rough=0.55, coord='Object'):
    n = nt.nodes.new('ShaderNodeTexNoise')
    n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail; n.inputs['Roughness'].default_value = rough
    nt.links.new(tc.outputs[coord], n.inputs['Vector'])
    return n.outputs['Fac']

def ramp(nt, fac, c0, c1, p0=0.3, p1=0.7):
    r = nt.nodes.new('ShaderNodeValToRGB')
    r.color_ramp.elements[0].position = p0; r.color_ramp.elements[0].color = (*c0, 1)
    r.color_ramp.elements[1].position = p1; r.color_ramp.elements[1].color = (*c1, 1)
    nt.links.new(fac, r.inputs['Fac'])
    return r.outputs['Color']

def mix(nt, a, b, fac, blend='MIX'):
    m = nt.nodes.new('ShaderNodeMixRGB'); m.blend_type = blend
    if isinstance(fac, float): m.inputs['Fac'].default_value = fac
    else: nt.links.new(fac, m.inputs['Fac'])
    for sock, val in ((m.inputs['Color1'], a), (m.inputs['Color2'], b)):
        if isinstance(val, tuple): sock.default_value = (*val, 1)
        else: nt.links.new(val, sock)
    return m.outputs['Color']

def voronoi_edges(nt, tc, scale, width=0.04):
    v = nt.nodes.new('ShaderNodeTexVoronoi'); v.feature = 'DISTANCE_TO_EDGE'
    v.inputs['Scale'].default_value = scale
    nt.links.new(tc.outputs['Object'], v.inputs['Vector'])
    mr = nt.nodes.new('ShaderNodeMapRange')
    mr.inputs['From Min'].default_value = 0.0; mr.inputs['From Max'].default_value = width
    mr.inputs['To Min'].default_value = 1.0; mr.inputs['To Max'].default_value = 0.0
    nt.links.new(v.outputs['Distance'], mr.inputs['Value'])
    return mr.outputs['Result']

def height_fac(nt, tc, z0, z1):
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['Object'], sep.inputs['Vector'])
    mr = nt.nodes.new('ShaderNodeMapRange')
    mr.inputs['From Min'].default_value = z0; mr.inputs['From Max'].default_value = z1
    nt.links.new(sep.outputs['Z'], mr.inputs['Value'])
    return mr.outputs['Result']

def wave(nt, tc, scale, direction='Z', distortion=2.0, bands=True):
    w = nt.nodes.new('ShaderNodeTexWave')
    w.wave_type = 'BANDS'; w.bands_direction = direction
    w.inputs['Scale'].default_value = scale; w.inputs['Distortion'].default_value = distortion
    nt.links.new(tc.outputs['Object'], w.inputs['Vector'])
    return w.outputs['Fac']

def solid_mat(name, color, var=0.08, scale=60.0):
    m, nt, bsdf, tc = new_mat(name)
    c0 = tuple(max(0, c * (1 - var)) for c in color); c1 = tuple(min(1, c * (1 + var)) for c in color)
    nt.links.new(ramp(nt, noise(nt, tc, scale), c0, c1), bsdf.inputs['Base Color'])
    return m

# ----------------------------------------------------------------------------- baking
def bake_textures(obj, name, size=1024, ao_distance=0.2, ao_strength=0.55, shrink=None):
    """Smart-UV the object, bake base colour and AO into one image, assign it to every material."""
    activate(obj)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.012, correct_aspect=True)
    if shrink:
        bm = bmesh.from_edit_mesh(obj.data); uvl = bm.loops.layers.uv.active
        for f in bm.faces:
            k = shrink.get(obj.material_slots[f.material_index].material.name)
            if k:
                for l in f.loops: l[uvl].uv *= k
        bmesh.update_edit_mesh(obj.data)
        bpy.context.scene.tool_settings.use_uv_select_sync = True
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    col = bpy.data.images.new(name + "_col", size, size, alpha=False)
    ao = bpy.data.images.new(name + "_ao", size, size, alpha=False)
    def target(img):
        for slot in obj.material_slots:
            nt = slot.material.node_tree
            n = nt.nodes.get("BakeTarget") or nt.nodes.new('ShaderNodeTexImage')
            n.name = "BakeTarget"; n.image = img
            for x in nt.nodes: x.select = False
            n.select = True; nt.nodes.active = n
    target(col)
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_clear=True, margin=4)
    bpy.context.scene.world = bpy.context.scene.world or bpy.data.worlds.new("W")
    bpy.context.scene.world.light_settings.distance = ao_distance
    target(ao)
    bpy.ops.object.bake(type='AO', use_clear=True, margin=4)
    # combine colour * AO
    import numpy as np
    c = np.array(col.pixels[:]).reshape(-1, 4)
    a = np.array(ao.pixels[:]).reshape(-1, 4)[:, :1]
    c[:, :3] *= (1.0 - ao_strength) + ao_strength * a
    col.pixels[:] = c.ravel()
    path = os.path.join(OUT, name + "_tex.png")
    col.filepath_raw = path; col.file_format = 'PNG'; col.save()
    # every material samples the baked atlas (for previews / FBX)
    for slot in obj.material_slots:
        nt = slot.material.node_tree
        bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
        tex = nt.nodes["BakeTarget"]; tex.image = col
        nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    return path

def preview(objs, name, angles=((0, 0), (35, 0)), size=(480, 640), target_z=None, dist=None, frame=None, center=None):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.film_transparent = False
    if sc.world is None: sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.18, 0.2, 0.24)
    mins = Vector((1e9, 1e9, 1e9)); maxs = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if o.type != 'MESH': continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mins = Vector(map(min, mins, w)); maxs = Vector(map(max, maxs, w))
    ext = (maxs - mins).length
    center = Vector(center) if center is not None else (mins + maxs) / 2
    cam_data = bpy.data.cameras.new("PreviewCam"); cam = bpy.data.objects.new("PreviewCam", cam_data)
    sc.collection.objects.link(cam); sc.camera = cam; cam_data.lens = 50
    if frame is not None: sc.frame_set(frame)
    paths = []
    for i, (yaw, pitch) in enumerate(angles):
        d = dist or ext * 1.9
        yr, pr = math.radians(yaw), math.radians(pitch)
        offset = Vector((math.sin(yr) * math.cos(pr), -math.cos(yr) * math.cos(pr), math.sin(pr))) * d
        cam.location = center + offset
        direction = center - cam.location
        cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(OUT, f"{name}_prev{i}.png"); sc.render.filepath = p
        bpy.ops.render.render(write_still=True); paths.append(p)
    bpy.data.objects.remove(cam)
    sc.render.engine = 'CYCLES'
    return paths

def export_fbx(objs, name, anim=False):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True,
                             object_types={'ARMATURE', 'MESH'} if anim else {'MESH'},
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
                             bake_anim=anim, bake_anim_use_all_actions=anim, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                             path_mode='STRIP')
    return path

# ----------------------------------------------------------------------------- sculpted heads, eyes, hair cards
TEXDIR = os.path.join(os.path.dirname(OUT), "tex")

def image_mat(name, img_file, alpha=False):
    m, nt, bsdf, tc = new_mat(name)
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(os.path.join(TEXDIR, img_file))
    tex.interpolation = 'Linear'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    if alpha:
        nt.links.new(tex.outputs['Alpha'], bsdf.inputs['Alpha'])
        m.blend_method = 'CLIP' if hasattr(m, 'blend_method') else None
    return m

def head_xform(p, center, R, scale, taper=None, jaw=None):
    p = p.copy()
    if jaw and p.z < jaw[0] and p.y < 0.25:
        t = (jaw[0] - p.z) * min(1.0, (0.25 - p.y) * 1.5)
        p.z -= jaw[1] * t
    if taper and p.z < taper[0]:
        t = min(1.0, (taper[0] - p.z) / (1 + taper[0]))
        p.x *= 1 - taper[1] * t; p.y *= 1 - taper[2] * t
    return Vector((p.x * scale[0], p.y * scale[1], p.z * scale[2])) * R + Vector(center)

def sculpt_head(name, mat, center, R, scale, feats, taper=None, jaw=None, segs=40, rings=30):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=1.0, location=(0, 0, 0))
    o = bpy.context.active_object; o.name = name
    me = o.data
    unit = {}
    for v in me.vertices:
        p = v.co.copy()
        disp = 0.0
        for c, r, amt in feats:
            rv = r if isinstance(r, tuple) else (r, r, r)
            d2 = ((p.x - c[0]) / rv[0]) ** 2 + ((p.y - c[1]) / rv[1]) ** 2 + ((p.z - c[2]) / rv[2]) ** 2
            disp += amt * math.exp(-d2 * 2.0)
        p = p * (1.0 + disp)
        unit[v.index] = p.copy()
        v.co = head_xform(p, center, R, scale, taper, jaw)
    uvl = me.uv_layers.active.data
    for loop in me.loops:
        u = unit[loop.vertex_index]
        uvl[loop.index].uv = (u.x * 0.5 + 0.5, u.z * 0.5 + 0.5)
    set_mat(o, mat); shade_smooth(o)
    return o

def eyeball(name, mat, wc, rad):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=rad, location=wc)
    o = bpy.context.active_object; o.name = name
    finalize(o)
    uvl = o.data.uv_layers.active.data
    for loop in o.data.loops:
        v = o.data.vertices[loop.vertex_index].co
        uvl[loop.index].uv = ((v.x - wc[0]) / (2 * rad) + 0.5, (v.z - wc[2]) / (2 * rad) + 0.5)
    set_mat(o, mat); shade_smooth(o)
    return o

def card_strips(name, mat, paths, widths, u_ranges):
    """Each path is a list of world points (root -> tip). Builds camera-independent ribbons with UVs."""
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    for pts, w0, (u0, u1) in zip(paths, widths, u_ranges):
        prev = None
        n = len(pts)
        for i, p in enumerate(pts):
            tan = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
            outward = Vector((p.x, p.y + 0.0, 0)).normalized() if (p.x * p.x + p.y * p.y) > 1e-6 else Vector((1, 0, 0))
            side = tan.cross(outward).normalized()
            if side.length < 0.1: side = Vector((1, 0, 0))
            w = w0 * (1.0 - 0.45 * i / (n - 1))
            a = bm.verts.new(p - side * w * 0.5); b = bm.verts.new(p + side * w * 0.5)
            v = 1.0 - i / (n - 1)
            if prev:
                f = bm.faces.new((prev[0], prev[1], b, a))
                for loop, (uu, vv) in zip(f.loops, ((u0, prev[2]), (u1, prev[2]), (u1, v), (u0, v))):
                    loop[uv].uv = (uu, vv)
            prev = (a, b, v)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    set_mat(o, mat); shade_smooth(o)
    return o

# ============================================================================= THE DROWNED (monster)
SKEL = {
    'pelvis': ((0, 0.0, 1.02), 0.115), 'spine': ((0, -0.03, 1.27), 0.105), 'chest': ((0, -0.09, 1.5), 0.13),
    'upper': ((0, -0.15, 1.68), 0.115), 'neck': ((0, -0.23, 1.84), 0.042), 'head': ((0, -0.29, 1.97), 0.092),
    'headtop': ((0, -0.3, 2.09), 0.078),
}
for s, sx in (('L', 1), ('R', -1)):
    SKEL.update({
        f'sho.{s}': ((0.18 * sx, -0.13, 1.7), 0.055), f'elb.{s}': ((0.26 * sx, -0.17, 1.27), 0.038),
        f'wri.{s}': ((0.29 * sx, -0.21, 0.86), 0.028), f'palm.{s}': ((0.296 * sx, -0.22, 0.79), 0.032),
        f'hip.{s}': ((0.1 * sx, 0.0, 0.98), 0.075), f'kne.{s}': ((0.115 * sx, -0.05, 0.53), 0.048),
        f'ank.{s}': ((0.12 * sx, 0.02, 0.08), 0.033), f'toe.{s}': ((0.12 * sx, -0.12, 0.025), 0.028),
    })
    for f, dx in enumerate((-0.022, 0.0, 0.022)):
        SKEL[f'fm{f}.{s}'] = (((0.296 + dx) * sx, -0.235, 0.68 - abs(dx)), 0.011)
        SKEL[f'ft{f}.{s}'] = (((0.298 + dx * 1.2) * sx, -0.25, 0.56 - abs(dx) * 2), 0.007)

EDGES = [('pelvis', 'spine'), ('spine', 'chest'), ('chest', 'upper'), ('upper', 'neck'), ('neck', 'head'), ('head', 'headtop')]
for s in 'LR':
    EDGES += [('upper', f'sho.{s}'), (f'sho.{s}', f'elb.{s}'), (f'elb.{s}', f'wri.{s}'), (f'wri.{s}', f'palm.{s}'),
              ('pelvis', f'hip.{s}'), (f'hip.{s}', f'kne.{s}'), (f'kne.{s}', f'ank.{s}'), (f'ank.{s}', f'toe.{s}')]
    for f in range(3):
        EDGES += [(f'palm.{s}', f'fm{f}.{s}'), (f'fm{f}.{s}', f'ft{f}.{s}')]

BONES = [  # name, head joint, tail joint, parent
    ('root', None, None, None),
    ('hips', 'pelvis', 'spine', 'root'), ('spine', 'spine', 'chest', 'hips'), ('chest', 'chest', 'upper', 'spine'),
    ('neck', 'upper', 'neck', 'chest'), ('head', 'neck', 'headtop', 'neck'),
]
for s in 'LR':
    BONES += [(f'shoulder.{s}', 'upper', f'sho.{s}', 'chest'), (f'upperarm.{s}', f'sho.{s}', f'elb.{s}', f'shoulder.{s}'),
              (f'forearm.{s}', f'elb.{s}', f'wri.{s}', f'upperarm.{s}'), (f'hand.{s}', f'wri.{s}', f'fm1.{s}', f'forearm.{s}'),
              (f'fingers.{s}', f'fm1.{s}', f'ft1.{s}', f'hand.{s}'),
              (f'thigh.{s}', f'hip.{s}', f'kne.{s}', 'hips'), (f'shin.{s}', f'kne.{s}', f'ank.{s}', f'thigh.{s}'),
              (f'foot.{s}', f'ank.{s}', f'toe.{s}', f'shin.{s}')]

def P(name): return Vector(SKEL[name][0])

def build_drowned():
    reset()
    names = [n for n in SKEL.keys() if n not in ('head', 'headtop')]
    skin_edges = [(a, b) for a, b in EDGES if a in names and b in names]
    me = bpy.data.meshes.new("DrownedSkin")
    me.from_pydata([SKEL[n][0] for n in names], [(names.index(a), names.index(b)) for a, b in skin_edges], [])
    body = bpy.data.objects.new("Body", me); bpy.context.scene.collection.objects.link(body)
    activate(body)
    sk = body.modifiers.new("Skin", 'SKIN'); sk.branch_smoothing = 0.6
    for i, n in enumerate(names):
        r = SKEL[n][1]
        rx = r * (1.25 if n in ('chest', 'upper') else 1.0)
        body.data.skin_vertices[0].data[i].radius = (rx, r)
        if n == 'pelvis': body.data.skin_vertices[0].data[i].use_root = True
    sub = body.modifiers.new("Sub", 'SUBSURF'); sub.levels = 1; sub.render_levels = 1
    apply_mods(body)
    # gaunt look: pull ribs/belly in, sharpen shoulders, random lumpy surface
    for v in body.data.vertices:
        co = v.co
        if 1.15 < co.z < 1.55 and abs(co.x) < 0.16:
            co.y += 0.012 * math.sin(co.z * 60.0)  # rib ridges
        co.x += random.uniform(-0.004, 0.004); co.y += random.uniform(-0.004, 0.004)
    dec = body.modifiers.new("Dec", 'DECIMATE'); dec.ratio = 0.55
    apply_mods(body)

    m, nt, bsdf, tc = new_mat("Skin")
    base = ramp(nt, noise(nt, tc, 7.0, 6.0, 0.6), (0.30, 0.33, 0.36), (0.60, 0.62, 0.63), 0.25, 0.75)
    veins = voronoi_edges(nt, tc, 14.0, 0.035)
    c = mix(nt, base, (0.22, 0.18, 0.26), veins, 'MIX')
    rot = ramp(nt, noise(nt, tc, 3.0, 3.0), (0, 0, 0), (1, 1, 1), 0.55, 0.75)
    c = mix(nt, c, (0.20, 0.22, 0.17), rot)
    low = height_fac(nt, tc, 0.45, 0.0)  # muddy feet
    c = mix(nt, c, (0.12, 0.1, 0.08), low)
    nt.links.new(c, bsdf.inputs['Base Color'])
    set_mat(body, m)
    shade_smooth(body)

    parts = [body]
    HC, HR, HS = P('head'), 0.1, (0.8, 0.92, 1.1)

    # nightgown: flared, hunched tube with a torn hem
    dress_m, nt, bsdf, tc = new_mat("Dress")
    base = ramp(nt, noise(nt, tc, 4.0, 5.0), (0.42, 0.42, 0.40), (0.68, 0.67, 0.62), 0.3, 0.75)
    folds = wave(nt, tc, 9.0, 'X', 4.0)
    c = mix(nt, base, (0.3, 0.3, 0.28), ramp(nt, folds, (0, 0, 0), (0.45, 0.45, 0.45), 0.4, 1.0))
    stains = ramp(nt, noise(nt, tc, 5.5, 3.0), (0, 0, 0), (1, 1, 1), 0.6, 0.8)
    c = mix(nt, c, (0.36, 0.3, 0.22), stains)
    wet = height_fac(nt, tc, 0.95, 0.4)
    c = mix(nt, c, (0.16, 0.15, 0.13), wet)
    nt.links.new(c, bsdf.inputs['Base Color'])
    bm = bmesh.new()
    sides, rings = 16, 9
    prof = [(1.63, 0.15, -0.15), (1.5, 0.16, -0.10), (1.34, 0.145, -0.05), (1.18, 0.17, -0.02), (1.02, 0.2, 0.0),
            (0.86, 0.23, -0.01), (0.7, 0.26, -0.02), (0.56, 0.29, -0.03), (0.42, 0.31, -0.03)]
    vr = []
    for ri, (z, r, yo) in enumerate(prof):
        row = []
        for i in range(sides):
            a = 2 * math.pi * i / sides
            rr = r * (1 + 0.06 * math.sin(a * 5 + ri)) * (0.85 if ri == 0 else 1.0)
            zz = z
            if ri == len(prof) - 1: zz += random.uniform(-0.16, 0.04)
            if ri == len(prof) - 2: zz += random.uniform(-0.04, 0.02)
            row.append(bm.verts.new((math.cos(a) * rr * (1.15 if ri < 2 else 1.0), yo + math.sin(a) * rr * 0.85, zz)))
        vr.append(row)
    for ri in range(rings - 1):
        for i in range(sides):
            j = (i + 1) % sides
            if ri == rings - 2 and random.random() < 0.18: continue  # torn holes
            bm.faces.new((vr[ri][i], vr[ri][j], vr[ri + 1][j], vr[ri + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    dme = bpy.data.meshes.new("Dress"); bm.to_mesh(dme); bm.free()
    dress = bpy.data.objects.new("Dress", dme); bpy.context.scene.collection.objects.link(dress)
    set_mat(dress, dress_m); shade_smooth(dress)
    # straps over the shoulders
    for sx in (1, -1):
        s = add_box("Strap", (0.04, 0.2, 0.012), (0.12 * sx, -0.14, 1.69), (math.radians(-10), 0, 0)); set_mat(s, dress_m); parts.append(s)
    parts.append(dress)

    # dark scalp under the hair cards (baked)
    cap_m, nt, bsdf, tc = new_mat("HairCap")
    nt.links.new(ramp(nt, wave(nt, tc, 60.0, 'X', 6.0), (0.012, 0.012, 0.014), (0.05, 0.05, 0.056), 0.2, 0.9), bsdf.inputs['Base Color'])
    cap = sculpt_head("Scalp", cap_m, HC, HR * 1.05, HS, [], segs=24, rings=16)
    activate(cap); bpy.ops.object.mode_set(mode='EDIT'); bm = bmesh.from_edit_mesh(cap.data)
    def unit_of(co):
        d = (co - Vector(HC)) / (HR * 1.05)
        return Vector((d.x / HS[0], d.y / HS[1], d.z / HS[2]))
    kill = [v for v in bm.verts if (unit_of(v.co).y < -0.45 and unit_of(v.co).z < 0.62) or unit_of(v.co).z < -0.25]
    bmesh.ops.delete(bm, geom=kill, context='VERTS'); bmesh.update_edit_mesh(cap.data); bpy.ops.object.mode_set(mode='OBJECT')
    parts.append(cap)

    model = join(parts, "Drowned")
    for p in model.data.polygons:
        p.use_smooth = model.data.materials[p.material_index].name in ("Skin", "Dress")
    tex = bake_textures(model, "Drowned", 1024, ao_distance=0.25, ao_strength=0.6)

    # ---------------- sculpted head, milky eyes, wet hair cards (own textures, not baked)
    face_m = image_mat("Face", "DrownedFace.png")
    eye_m = image_mat("Eyes", "DrownedEye.png")
    hair_m = image_mat("HairCards", "DrownedHair.png", alpha=True)
    feats = []
    for sx in (1, -1):
        feats += [((0.72 * sx, -0.45, 0.3), 0.3, -0.07), ((0.55 * sx, -0.75, -0.02), 0.2, 0.05),
                  ((0.48 * sx, -0.7, -0.4), 0.25, -0.12), ((0.36 * sx, -0.85, 0.1), 0.24, -0.2),
                  ((0.36 * sx, -0.9, 0.36), (0.22, 0.15, 0.1), 0.05)]
    feats += [((0, -1.0, -0.05), (0.07, 0.2, 0.18), 0.08), ((0, -0.95, -0.56), (0.17, 0.3, 0.22), -0.35), ((0, -0.9, -0.88), 0.25, 0.03)]
    head = sculpt_head("Head", face_m, HC, HR, HS, feats, taper=(-0.05, 0.35, 0.15), jaw=(-0.35, 0.35))
    extra = [head]
    for sx in (1, -1):
        wc = head_xform(Vector((0.36 * sx, -0.6, 0.1)), HC, HR, HS)
        extra.append(eyeball("Eye", eye_m, wc, 0.17 * HR * HS[0]))
    rnd = random.Random(3)
    def U(x, y, z): return head_xform(Vector((x, y, z)), HC, HR, HS)
    paths, widths, urs = [], [], []
    for sx in (1, -1):
        for k in range(10):
            y0 = -0.66 + k * 0.15
            pts = [U(sx * math.sin(math.radians(6 + i * 14)) * (1.1 + 0.02 * i), y0, math.cos(math.radians(6 + i * 14)) * (1.1 + 0.02 * i) + 0.02) for i in range(7)]
            last = pts[-1]; length = 0.5 + rnd.random() * 0.3 - (0.12 if y0 < -0.4 else 0)
            for j in range(1, 7):
                t = j / 6
                pts.append(last + Vector((sx * 0.025 * t + rnd.uniform(-0.01, 0.01), (-0.03 if y0 < -0.3 else 0.03) * t, -length * t)))
            paths.append(pts); widths.append(rnd.uniform(0.07, 0.1)); u0 = rnd.choice((0.0, 0.25, 0.5)); urs.append((u0, u0 + 0.5))
    for k in range(9):
        x0 = -0.75 + k * 0.19
        pts = [U(x0 * 0.5, 0.45, 0.92), U(x0 * 0.8, 0.95, 0.5), U(x0 * 0.85, 1.12, 0.0)]
        last = pts[-1]; length = 0.6 + rnd.random() * 0.3
        for j in range(1, 7):
            t = j / 6; pts.append(last + Vector((rnd.uniform(-0.01, 0.01), 0.05 * t, -length * t)))
        paths.append(pts); widths.append(rnd.uniform(0.08, 0.11)); u0 = rnd.choice((0.0, 0.25, 0.5)); urs.append((u0, u0 + 0.5))
    for x0, length in ((0.12, 0.3), (-0.22, 0.24)):
        pts = [U(x0 * 0.4, -0.55, 1.02), U(x0, -1.1, 0.55), U(x0 * 1.1, -1.2, 0.05)]
        last = pts[-1]
        for j in range(1, 5):
            t = j / 4; pts.append(last + Vector((0, -0.01 * t, -length * t)))
        paths.append(pts); widths.append(0.035); urs.append((0.3, 0.55))
    extra.append(card_strips("HairCards", hair_m, paths, widths, urs))
    model = join([model] + extra, "Drowned")

    # ---------------- armature
    arm_data = bpy.data.armatures.new("DrownedRig")
    arm = bpy.data.objects.new("DrownedRig", arm_data); bpy.context.scene.collection.objects.link(arm)
    activate(arm); bpy.ops.object.mode_set(mode='EDIT')
    eb = {}
    for name, h, t, parent in BONES:
        b = arm_data.edit_bones.new(name)
        if name == 'root':
            b.head = (0, 0, 0); b.tail = (0, 0.0, 0.25)
        else:
            b.head = P(h); b.tail = P(t)
        if parent: b.parent = eb[parent]
        d = (b.tail - b.head).normalized()
        b.align_roll(Vector((0, 0, 1)) if abs(d.z) < 0.5 else Vector((0, -1, 0)))
        eb[name] = b
    bpy.ops.object.mode_set(mode='OBJECT')

    # deterministic skinning: nearest-bone-segment weights (2 influences), hair/face -> head
    segs = {}
    for name, h, t, parent in BONES:
        if name == 'root': continue
        segs[name] = (P(h), P(t))
    def seg_dist(p, a, b):
        ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
        return (a + ab * t - p).length
    groups = {n: model.vertex_groups.new(name=n) for n in segs}
    head_mats = {"Face", "Eyes", "HairCards", "HairCap"}
    dress_bones = {'hips', 'spine', 'chest', 'thigh.L', 'thigh.R', 'shin.L', 'shin.R', 'shoulder.L', 'shoulder.R'}
    vmat = {}
    for poly in model.data.polygons:
        for vi in poly.vertices:
            vmat[vi] = model.data.materials[poly.material_index].name
    for v in model.data.vertices:
        mname = vmat.get(v.index, "Skin")
        if mname in head_mats and v.co.z > 1.62:
            groups['head'].add([v.index], 1.0, 'REPLACE'); continue
        if mname in head_mats:
            groups['neck'].add([v.index], 0.5, 'REPLACE'); groups['chest'].add([v.index], 0.5, 'REPLACE'); continue
        allowed = dress_bones if mname == "Dress" else segs.keys()
        ds = sorted((seg_dist(v.co, *segs[n]), n) for n in allowed)
        (d0, n0), (d1, n1) = ds[0], ds[1]
        w0 = 1.0 / (d0 ** 4 + 1e-6); w1 = 1.0 / (d1 ** 4 + 1e-6)
        if d1 > d0 * 2.2: w1 = 0.0
        s = w0 + w1
        groups[n0].add([v.index], w0 / s, 'REPLACE')
        if w1 > 0: groups[n1].add([v.index], w1 / s, 'REPLACE')
    model.parent = arm
    am = model.modifiers.new("Armature", 'ARMATURE'); am.object = arm

    # ---------------- animations
    bpy.context.scene.render.fps = 24
    activate(arm); bpy.ops.object.mode_set(mode='POSE')
    pb = arm.pose.bones
    for b in pb: b.rotation_mode = 'XYZ'
    arm.animation_data_create()

    def key_pose(frame, pose):
        for b in pb:
            r = pose.get(b.name, (0, 0, 0))
            b.rotation_euler = Euler([math.radians(x) for x in r], 'XYZ')
            b.keyframe_insert("rotation_euler", frame=frame)
        loc = pose.get('_hips_loc', (0, 0, 0))
        pb['hips'].location = loc; pb['hips'].keyframe_insert("location", frame=frame)

    def make_action(name, length, fn, step=1):
        act = bpy.data.actions.new(name); act.use_fake_user = True
        arm.animation_data.action = act
        for f in range(0, length + 1, step):
            key_pose(f + 1, fn(f / length))
        return act

    def chase(p):
        s = math.sin(2 * math.pi * p); c = math.cos(2 * math.pi * p)
        sR = math.sin(2 * math.pi * (p + 0.5))
        jitter = 7 * math.sin(2 * math.pi * p * 3) * (1 if p > 0.6 else 0.3)
        return {
            'hips': (3, 0, 5 * s), '_hips_loc': (0, 0.025 * abs(math.sin(2 * math.pi * p)), 0),
            'spine': (7 + 3 * math.sin(4 * math.pi * p), 0, -3 * s), 'chest': (6, 2 * s, -3 * s),
            'neck': (-16 + 3 * c, 0, 0), 'head': (-6 + jitter, 8 * math.sin(2 * math.pi * p * 2), 10 * math.sin(2 * math.pi * p + 1)),
            'thigh.L': (30 * s - 3, 0, 0), 'thigh.R': (30 * sR - 3, 0, 0),
            'shin.L': (-8 - 45 * max(0.0, math.sin(2 * math.pi * p + 0.9)), 0, 0),
            'shin.R': (-8 - 45 * max(0.0, math.sin(2 * math.pi * (p + 0.5) + 0.9)), 0, 0),
            'foot.L': (10 * c, 0, 0), 'foot.R': (-10 * c, 0, 0),
            'upperarm.L': (-24 * s + 14, 0, -8), 'upperarm.R': (-24 * sR + 14, 0, 8),
            'forearm.L': (20 + 12 * math.sin(2 * math.pi * p + 1.2), 0, 0), 'forearm.R': (20 + 12 * math.sin(2 * math.pi * (p + 0.5) + 1.2), 0, 0),
            'hand.L': (15, 0, 0), 'hand.R': (15, 0, 0), 'fingers.L': (22, 0, 0), 'fingers.R': (22, 0, 0),
        }

    def idle(p):
        s = math.sin(2 * math.pi * p)
        twitch = 1.0 if 0.62 < p < 0.66 else 0.0
        return {
            'hips': (4, 0, 0), 'spine': (12 + 2 * s, 0, 0), 'chest': (8 + 2 * s, 0, 0),
            'neck': (-14, 0, 0), 'head': (-6 + 25 * twitch, 4 * s, 18 * math.sin(2 * math.pi * p * 0.5) - 30 * twitch),
            'thigh.L': (4, 0, 0), 'thigh.R': (-2, 0, 0), 'shin.L': (-8, 0, 0), 'shin.R': (-5, 0, 0),
            'upperarm.L': (6 + 3 * s, 0, -4), 'upperarm.R': (5 - 3 * s, 0, 4),
            'forearm.L': (10, 0, 0), 'forearm.R': (12, 0, 0), 'fingers.L': (20 + 10 * twitch, 0, 0), 'fingers.R': (18, 0, 0),
        }

    walk = make_action("Chase", 20, chase)
    idl = make_action("Idle", 48, idle, step=2)
    bpy.ops.object.mode_set(mode='OBJECT')

    # previews: rest/idle and chase poses
    arm.animation_data.action = idl
    preview([model], "Drowned_idle", angles=((0, 4), (40, 8), (180, 4)), frame=1)
    preview([model], "Drowned_face", angles=((0, 0), (25, -10)), size=(480, 480), dist=0.75, frame=1, center=(0, -0.29, 1.95))
    arm.animation_data.action = walk
    preview([model], "Drowned_chase", angles=((90, 0),), frame=6)
    preview([model], "Drowned_chase2", angles=((90, 0),), frame=16)
    arm.animation_data.action = idl
    export_fbx([arm, model], "Drowned", anim=True)
    return tex

# ============================================================================= DOLL
def build_doll():
    reset()
    parts = []
    # ---------------- materials (baked into one atlas)
    por_m, nt, bsdf, tc = new_mat("Porcelain")
    base = ramp(nt, noise(nt, tc, 90.0, 3.0), (0.84, 0.78, 0.72), (0.93, 0.88, 0.82), 0.3, 0.75)
    dirt = ramp(nt, noise(nt, tc, 30.0, 4.0), (0, 0, 0), (1, 1, 1), 0.58, 0.8)
    nt.links.new(mix(nt, base, (0.5, 0.42, 0.34), dirt), bsdf.inputs['Base Color'])

    dress_m, nt, bsdf, tc = new_mat("DollDress")
    base = ramp(nt, noise(nt, tc, 45.0, 4.0), (0.52, 0.16, 0.2), (0.68, 0.27, 0.31), 0.3, 0.75)
    vor = nt.nodes.new('ShaderNodeTexVoronoi'); vor.inputs['Scale'].default_value = 260.0
    nt.links.new(tc.outputs['Object'], vor.inputs['Vector'])
    dots = ramp(nt, vor.outputs['Distance'], (1, 1, 1), (0, 0, 0), 0.08, 0.14)  # tiny floral dots
    c = mix(nt, base, (0.78, 0.6, 0.55), dots)
    folds = ramp(nt, wave(nt, tc, 55.0, 'X', 3.0), (0, 0, 0), (0.35, 0.35, 0.35), 0.5, 1.0)
    c = mix(nt, c, (0.2, 0.07, 0.08), folds)
    stain = ramp(nt, noise(nt, tc, 22.0, 5.0), (0, 0, 0), (1, 1, 1), 0.55, 0.78)
    c = mix(nt, c, (0.36, 0.22, 0.18), stain)
    wet = height_fac(nt, tc, 0.085, 0.055)
    nt.links.new(mix(nt, c, (0.24, 0.11, 0.1), wet), bsdf.inputs['Base Color'])

    lace_m, nt, bsdf, tc = new_mat("Lace")
    holes = voronoi_edges(nt, tc, 520.0, 0.05)
    base = ramp(nt, noise(nt, tc, 60.0, 3.0), (0.72, 0.68, 0.58), (0.88, 0.85, 0.76), 0.3, 0.75)
    nt.links.new(mix(nt, (0.25, 0.22, 0.18), base, holes), bsdf.inputs['Base Color'])

    hair_m, nt, bsdf, tc = new_mat("DollHair")
    nt.links.new(ramp(nt, wave(nt, tc, 420.0, 'Z', 4.0), (0.22, 0.1, 0.04), (0.55, 0.3, 0.12), 0.2, 0.9), bsdf.inputs['Base Color'])
    ribbon = solid_mat("Ribbon", (0.24, 0.05, 0.07), 0.2, 300)
    stocking = solid_mat("Stocking", (0.78, 0.75, 0.68), 0.12, 160)
    shoe = solid_mat("Shoe", (0.03, 0.028, 0.03), 0.3, 300)

    # ---------------- body
    neck = add_cyl("Neck", 0.0165, 0.028, (0, 0, 0.236), verts=12); set_mat(neck, por_m); parts.append(neck)

    def lathe(name, mat, prof, sides=32, pleats=0, pleat_amp=0.0, ruffle=0, ruffle_amp=0.0, yscale=0.92):
        bm = bmesh.new(); rows = []
        last = len(prof) - 1
        for ri, (z, r) in enumerate(prof):
            t = ri / max(1, last)
            row = []
            for i in range(sides):
                a = 2 * math.pi * i / sides
                ruf = ruffle_amp * math.sin(a * ruffle) if ri == last else 0.0
                rr = r * (1 + pleat_amp * t * math.sin(a * pleats)) * (1 + ruf)
                zz = z + (0.4 * r * ruf if ri == last else 0.0)
                row.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr * yscale, zz)))
            rows.append(row)
        for ri in range(len(rows) - 1):
            for i in range(sides):
                j = (i + 1) % sides
                bm.faces.new((rows[ri][i], rows[ri][j], rows[ri + 1][j], rows[ri + 1][i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        set_mat(o, mat); shade_smooth(o)
        return o

    parts.append(lathe("Bodice", dress_m, [(0.226, 0.022), (0.214, 0.032), (0.196, 0.033), (0.178, 0.028), (0.164, 0.027)], sides=24))
    sk_prof = []
    for i in range(8):
        t = i / 7
        sk_prof.append((0.168 - t * 0.108, 0.029 + 0.063 * t ** 0.75))
    skirt = lathe("Skirt", dress_m, sk_prof, sides=40, pleats=20, pleat_amp=0.07)
    sol = skirt.modifiers.new("Sol", 'SOLIDIFY'); sol.thickness = 0.002; apply_mods(skirt); parts.append(skirt)
    parts.append(lathe("Petticoat", lace_m, [(0.066, 0.088), (0.052, 0.095)], sides=48, ruffle=24, ruffle_amp=0.06))
    parts.append(lathe("Collar", lace_m, [(0.233, 0.017), (0.222, 0.036)], sides=36, ruffle=18, ruffle_amp=0.12))
    parts.append(lathe("Sash", ribbon, [(0.172, 0.0295), (0.162, 0.0305)], sides=24))
    for sx in (1, -1):  # bow at the back
        bpy.ops.mesh.primitive_torus_add(major_radius=0.012, minor_radius=0.004, major_segments=12, minor_segments=6,
                                         location=(0.012 * sx, 0.03, 0.168), rotation=(math.radians(90), 0, math.radians(90)))
        lp = bpy.context.active_object; lp.scale = (1, 0.55, 1); finalize(lp); set_mat(lp, ribbon); parts.append(lp)
        tail = add_box("BowTail", (0.008, 0.002, 0.04), (0.007 * sx, 0.031, 0.145), (0, math.radians(14 * sx), 0)); set_mat(tail, ribbon); parts.append(tail)
    knot = add_sphere("Knot", 0.006, (0, 0.032, 0.168), seg=8, rings=6); set_mat(knot, ribbon); parts.append(knot)
    for sx in (1, -1):
        puff = add_sphere("Puff", 0.019, (0.04 * sx, 0, 0.212), (1.0, 0.95, 0.85), 16, 10)
        for v in puff.data.vertices:
            a = math.atan2(v.co.y, v.co.x - 0.04 * sx)
            d = v.co - Vector((0.04 * sx, 0, 0.212))
            v.co = Vector((0.04 * sx, 0, 0.212)) + d * (1 + 0.08 * math.sin(a * 8))
        set_mat(puff, dress_m); shade_smooth(puff); parts.append(puff)
        cuff = add_cyl("Cuff", 0.012, 0.006, (0.05 * sx, -0.002, 0.198), (0, math.radians(-25 * sx), 0), 14); set_mat(cuff, lace_m); parts.append(cuff)
        arm = add_cyl("Arm", 0.0085, 0.052, (0.058 * sx, -0.006, 0.172), (math.radians(-10), math.radians(-22 * sx), 0), 10, r2=0.0075); set_mat(arm, por_m); shade_smooth(arm); parts.append(arm)
        hand = add_sphere("Hand", 0.0105, (0.069 * sx, -0.012, 0.142), (0.75, 0.55, 1.15), 10, 8); set_mat(hand, por_m); shade_smooth(hand); parts.append(hand)
        thumb = add_sphere("Thumb", 0.0045, (0.064 * sx, -0.018, 0.146), (0.7, 0.7, 1.2), 8, 6); set_mat(thumb, por_m); parts.append(thumb)
        leg = add_cyl("Leg", 0.0105, 0.05, (0.021 * sx, 0, 0.042), verts=12, r2=0.009); set_mat(leg, stocking); shade_smooth(leg); parts.append(leg)
        sh = add_box("Shoe", (0.024, 0.042, 0.016), (0.021 * sx, -0.007, 0.009), bevel=0.006, seg=3); set_mat(sh, shoe); parts.append(sh)
        strap = add_box("Strap", (0.026, 0.004, 0.003), (0.021 * sx, -0.004, 0.019)); set_mat(strap, shoe); parts.append(strap)

    # ---------------- hair: cap + ringlets + bow (baked)
    HC, HR, HS = (0, 0.002, 0.288), 0.05, (0.86, 0.9, 1.0)
    cap = sculpt_head("HairCap", hair_m, HC, HR * 1.07, HS, [], segs=28, rings=18)
    activate(cap); bpy.ops.object.mode_set(mode='EDIT'); bm = bmesh.from_edit_mesh(cap.data)

    def unit_of(co):
        d = (co - Vector(HC)) / (HR * 1.07)
        return Vector((d.x / HS[0], d.y / HS[1], d.z / HS[2]))

    kill = []
    for v in bm.verts:
        u = unit_of(v.co)
        if (u.y < -0.3 and u.z < 0.55 - 0.25 * abs(u.x)) or u.z < -0.35:
            kill.append(v)
    bmesh.ops.delete(bm, geom=kill, context='VERTS'); bmesh.update_edit_mesh(cap.data); bpy.ops.object.mode_set(mode='OBJECT')
    parts.append(cap)
    rnd = random.Random(5)
    for k in range(15):
        ang = math.radians(200) - math.radians(-35 + k * (250 / 14))
        root = Vector((math.cos(ang) * HR * 0.9, math.sin(ang) * HR * 0.92 + 0.002, HC[2] - 0.012))
        if root.y < -0.02:
            continue
        length = rnd.uniform(0.055, 0.085); turns = 3.2; rr = 0.0065; tube = 0.0042
        bm = bmesh.new(); pts = []; n = 36; rv = 6
        for i in range(n + 1):
            t = i / n
            a = 2 * math.pi * turns * t
            c = root + Vector((math.cos(ang), math.sin(ang), 0)) * 0.006 * t + Vector((0, 0, -length * t))
            pts.append(c + Vector((math.cos(a) * rr, math.sin(a) * rr, 0)))
        verts = []
        for i, p in enumerate(pts):
            tan = (pts[min(i + 1, n)] - pts[max(i - 1, 0)]).normalized()
            nrm = tan.orthogonal().normalized(); bn = tan.cross(nrm)
            w = tube * (1 - 0.5 * i / n)
            verts.append([bm.verts.new(p + (nrm * math.cos(2 * math.pi * j / rv) + bn * math.sin(2 * math.pi * j / rv)) * w) for j in range(rv)])
        for i in range(n):
            for j in range(rv):
                jj = (j + 1) % rv
                bm.faces.new((verts[i][j], verts[i][jj], verts[i + 1][jj], verts[i + 1][j]))
        me = bpy.data.meshes.new("Ringlet"); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new("Ringlet", me); bpy.context.scene.collection.objects.link(o)
        set_mat(o, hair_m); shade_smooth(o); parts.append(o)
    for sx in (1, -1):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.012, minor_radius=0.0042, major_segments=14, minor_segments=6,
                                         location=(0.03 + 0.013 * sx, -0.004, 0.331), rotation=(math.radians(90), math.radians(18 * sx), 0))
        lp = bpy.context.active_object; lp.scale = (1.15, 0.75, 1); finalize(lp); set_mat(lp, ribbon); parts.append(lp)
    bk = add_sphere("BowKnot", 0.0065, (0.03, -0.006, 0.331), seg=8, rings=6); set_mat(bk, ribbon); parts.append(bk)

    for o in parts:
        if o.modifiers:
            apply_mods(o)
    model = join(parts, "Doll")
    for p in model.data.polygons:
        p.use_smooth = True
    tex = bake_textures(model, "Doll", 1024, ao_distance=0.025, ao_strength=0.5, shrink={"DollHair": 0.25, "Ribbon": 0.5, "Shoe": 0.5})

    # ---------------- porcelain head with painted face + glass eyes
    face_m = image_mat("Face", "DollFace.png")
    eye_m = image_mat("Eyes", "DollEye.png")
    feats = []
    for sx in (1, -1):
        feats += [((0.38 * sx, -0.86, 0.06), 0.24, -0.11), ((0.48 * sx, -0.75, -0.28), 0.3, 0.05)]
    feats += [((0, -1.0, -0.14), (0.08, 0.15, 0.1), 0.05), ((0, -0.85, -0.62), 0.25, 0.03),
              ((0, -0.95, -0.43), (0.08, 0.1, 0.05), -0.015), ((0, -0.7, 0.5), 0.5, 0.03)]
    head = sculpt_head("Head", face_m, HC, HR, HS, feats, taper=(-0.1, 0.22, 0.12))
    extra = [head]
    for sx in (1, -1):
        wc = head_xform(Vector((0.38 * sx, -0.68, 0.06)), HC, HR, HS)
        extra.append(eyeball("Eye", eye_m, wc, 0.215 * HR * HS[0]))
    bangs_m = image_mat("HairCards", "DollHairStrands.png", alpha=True)
    paths, widths, urs = [], [], []
    for k in range(9):
        x0 = -0.56 + k * 0.14
        pts = [head_xform(Vector((x0 * 0.6, -0.35, 1.02)), HC, HR, HS), head_xform(Vector((x0 * 0.9, -0.78, 0.8)), HC, HR, HS),
               head_xform(Vector((x0 * 1.0, -1.0, 0.6)), HC, HR, HS), head_xform(Vector((x0 * 1.05, -1.06, 0.5 + 0.04 * (k % 2))), HC, HR, HS)]
        paths.append(pts); widths.append(0.011); u0 = (k % 4) * 0.2; urs.append((u0, u0 + 0.3))
    extra.append(card_strips("Bangs", bangs_m, paths, widths, urs))
    model = join([model] + extra, "Doll")
    preview([model], "Doll", angles=((0, 5), (35, 10), (160, 5)))
    preview([model], "Doll_face", angles=((0, 0), (30, 5)), size=(480, 480), dist=0.22, center=(0, 0, 0.285))
    export_fbx([model], "Doll")
    return tex

# ============================================================================= KEY (lies flat, long axis X)
def build_key():
    reset()
    parts = []
    brass_m, nt, bsdf, tc = new_mat("Brass")
    base = ramp(nt, noise(nt, tc, 220.0, 5.0), (0.42, 0.3, 0.1), (0.78, 0.6, 0.26), 0.3, 0.8)
    tarnish = ramp(nt, noise(nt, tc, 90.0, 3.0), (0, 0, 0), (1, 1, 1), 0.55, 0.75)
    c = mix(nt, base, (0.2, 0.22, 0.12), tarnish)
    nt.links.new(c, bsdf.inputs['Base Color'])
    string_m = solid_mat("String", (0.55, 0.5, 0.4), 0.15, 400)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.016, minor_radius=0.0035, major_segments=16, minor_segments=6, location=(-0.046, 0, 0.0035))
    ring = bpy.context.active_object; set_mat(ring, brass_m); parts.append(ring)
    for ang in (0, 120, 240):
        a = math.radians(ang + 90)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.006, minor_radius=0.0022, major_segments=10, minor_segments=5,
                                         location=(-0.046 + math.cos(a) * 0.0065, math.sin(a) * 0.0065, 0.0035))
        t = bpy.context.active_object; set_mat(t, brass_m); parts.append(t)
    rot = (0, math.radians(90), 0)
    for x, r in ((-0.029, 0.0048), (-0.024, 0.0042), (-0.019, 0.0048)):
        c = add_cyl("Collar", r, 0.003, (x, 0, 0.0035), rot, 10); set_mat(c, brass_m); parts.append(c)
    sh = add_cyl("Shaft", 0.0032, 0.072, (0.016, 0, 0.0035), rot, 8); set_mat(sh, brass_m); parts.append(sh)
    for x, l in ((0.038, 0.016), (0.044, 0.011), (0.049, 0.015)):
        t = add_box("Bit", (0.0045, l, 0.004), (x, -l / 2 - 0.002, 0.0035)); set_mat(t, brass_m); parts.append(t)
    tip = add_sphere("Tip", 0.0036, (0.052, 0, 0.0035), seg=8, rings=5); set_mat(tip, brass_m); parts.append(tip)
    strg = add_cyl("String", 0.0012, 0.03, (-0.07, 0.008, 0.0015), (0, math.radians(90), math.radians(25)), 5); set_mat(strg, string_m); parts.append(strg)
    model = join(parts, "Key")
    tex = bake_textures(model, "Key", 256, ao_distance=0.006, ao_strength=0.6)
    # paper tag with its own 0..1 UVs (text texture is generated separately)
    bpy.ops.mesh.primitive_plane_add(size=1, location=(-0.098, 0.018, 0.0008), rotation=(0, 0, math.radians(25)))
    tag = bpy.context.active_object; tag.name = "Tag"; tag.scale = (0.045, 0.028, 1)
    finalize(tag)
    tag_m = solid_mat("Tag", (0.8, 0.74, 0.6), 0.05); set_mat(tag, tag_m)
    sol = tag.modifiers.new("Sol", 'SOLIDIFY'); sol.thickness = 0.0012; apply_mods(tag)
    preview([model, tag], "Key", angles=((0, 70), (30, 35)), size=(480, 360))
    export_fbx([model, tag], "Key")
    return tex

# ============================================================================= ROTARY TELEPHONE (dial faces -Y)
def build_phone():
    reset()
    parts = []
    bak_m, nt, bsdf, tc = new_mat("Bakelite")
    base = ramp(nt, noise(nt, tc, 140.0, 2.0), (0.028, 0.026, 0.03), (0.05, 0.047, 0.052), 0.35, 0.75)
    nt.links.new(base, bsdf.inputs['Base Color'])
    chrome = solid_mat("Chrome", (0.6, 0.6, 0.63), 0.12, 90)
    label = solid_mat("Label", (0.82, 0.78, 0.68), 0.05, 200)
    # base plate + tapered body with a sloped dial face
    plate = add_box("Plate", (0.22, 0.2, 0.024), (0, 0, 0.012), bevel=0.006, seg=2); set_mat(plate, bak_m); parts.append(plate)
    bm = bmesh.new()
    w, d, h = 0.19, 0.17, 0.085
    pts = [(-w / 2, -d / 2, 0.024), (w / 2, -d / 2, 0.024), (w / 2, d / 2, 0.024), (-w / 2, d / 2, 0.024),
           (-w * 0.38, -d * 0.22, 0.024 + h), (w * 0.38, -d * 0.22, 0.024 + h), (w * 0.4, d * 0.42, 0.024 + h * 1.05), (-w * 0.4, d * 0.42, 0.024 + h * 1.05)]
    vs = [bm.verts.new(p) for p in pts]
    for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
        bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("Body"); bm.to_mesh(me); bm.free()
    body = bpy.data.objects.new("Body", me); bpy.context.scene.collection.objects.link(body)
    bev = body.modifiers.new("Bevel", 'BEVEL'); bev.width = 0.012; bev.segments = 3; bev.limit_method = 'ANGLE'
    set_mat(body, bak_m); parts.append(body)
    # dial on the sloped front face
    fn = (Vector(pts[5]) - Vector(pts[1])).cross(Vector(pts[0]) - Vector(pts[1])).normalized()  # outward normal of the front face
    fc = (Vector(pts[0]) + Vector(pts[1]) + Vector(pts[4]) + Vector(pts[5])) / 4
    rot = fn.to_track_quat('Z', 'Y').to_euler()
    dial = add_cyl("Dial", 0.048, 0.008, fc + fn * 0.006, rot, 24); set_mat(dial, chrome)
    cutters = []
    for i in range(10):
        a = math.radians(60 + i * 27)
        local = Vector((math.cos(a) * 0.033, math.sin(a) * 0.033, 0))
        p = fc + fn * 0.006 + (rot.to_matrix() @ local)
        cutters.append(add_cyl("Hole", 0.0075, 0.03, p, rot, 10))
    cut = join(cutters, "Cutter")
    bo = dial.modifiers.new("Bool", 'BOOLEAN'); bo.operation = 'DIFFERENCE'; bo.object = cut; bo.solver = 'EXACT'
    apply_mods(dial); bpy.data.objects.remove(cut)
    parts.append(dial)
    inner = add_cyl("DialBack", 0.045, 0.004, fc + fn * 0.002, rot, 24); set_mat(inner, label); parts.append(inner)
    lab = add_cyl("Label", 0.017, 0.004, fc + fn * 0.0105, rot, 16); set_mat(lab, label); parts.append(lab)
    stop = add_box("FingerStop", (0.004, 0.018, 0.004), fc + fn * 0.012 + (rot.to_matrix() @ Vector((0.04, -0.03, 0))), rot); set_mat(stop, chrome); parts.append(stop)
    # cradle prongs + hook buttons
    for sx in (1, -1):
        pr = add_cyl("Prong", 0.007, 0.03, (0.06 * sx, 0.01, 0.124), verts=8); set_mat(pr, bak_m); parts.append(pr)
        btn = add_box("Hook", (0.012, 0.012, 0.012), (0.035 * sx, 0.02, 0.118)); set_mat(btn, chrome); parts.append(btn)
    # handset resting on the cradle (along X)
    grip = add_cyl("Grip", 0.015, 0.13, (0, 0.01, 0.15), (0, math.radians(90), 0), 10); set_mat(grip, bak_m); parts.append(grip)
    for sx in (1, -1):
        neck = add_cyl("CupNeck", 0.014, 0.04, (0.072 * sx, 0.01, 0.137), (0, math.radians(90 + 35 * sx), 0), 10); set_mat(neck, bak_m); parts.append(neck)
        cup = add_cyl("Cup", 0.027, 0.03, (0.09 * sx, 0.01, 0.118), (0, 0, 0), 14, r2=0.022)
        b2 = cup.modifiers.new("Bevel", 'BEVEL'); b2.width = 0.005; b2.segments = 2; b2.limit_method = 'ANGLE'
        set_mat(cup, bak_m); parts.append(cup)
    # coiled cord
    bm = bmesh.new(); prev = None
    start, end = Vector((-0.1, 0.01, 0.1)), Vector((-0.1, 0.06, 0.03))
    turns, n = 9, 72
    ring_v = 5
    rings = []
    for i in range(n + 1):
        t = i / n
        cpos = start.lerp(end, t) + Vector((-0.02 * math.sin(math.pi * t), 0, 0))
        ang = 2 * math.pi * turns * t
        p = cpos + Vector((math.cos(ang) * 0.006, math.sin(ang) * 0.006, 0))
        rings.append(p)
    verts = []
    for i, p in enumerate(rings):
        tan = (rings[min(i + 1, n)] - rings[max(i - 1, 0)]).normalized()
        nrm = tan.orthogonal().normalized(); bin_ = tan.cross(nrm)
        verts.append([bm.verts.new(p + (nrm * math.cos(2 * math.pi * k / ring_v) + bin_ * math.sin(2 * math.pi * k / ring_v)) * 0.0018) for k in range(ring_v)])
    for i in range(n):
        for k in range(ring_v):
            j = (k + 1) % ring_v
            bm.faces.new((verts[i][k], verts[i][j], verts[i + 1][j], verts[i + 1][k]))
    me = bpy.data.meshes.new("Cord"); bm.to_mesh(me); bm.free()
    cord = bpy.data.objects.new("Cord", me); bpy.context.scene.collection.objects.link(cord)
    set_mat(cord, bak_m); parts.append(cord)
    for o in parts:
        if o.modifiers: apply_mods(o)
    model = join(parts, "Telephone")
    for p in model.data.polygons: p.use_smooth = True
    tex = bake_textures(model, "Telephone", 512, ao_distance=0.02, ao_strength=0.6)
    preview([model], "Telephone", angles=((20, 25), (-40, 15), (180, 30)), size=(480, 400))
    export_fbx([model], "Telephone")
    return tex

# ============================================================================= KEYPAD (front faces -Y, world size)
def build_keypad():
    reset()
    parts = []
    paint_m, nt, bsdf, tc = new_mat("Paint")
    base = ramp(nt, noise(nt, tc, 30.0, 4.0), (0.16, 0.19, 0.17), (0.28, 0.32, 0.28), 0.3, 0.75)
    scratches = ramp(nt, wave(nt, tc, 120.0, 'X', 12.0), (0, 0, 0), (1, 1, 1), 0.85, 0.95)
    c = mix(nt, base, (0.42, 0.42, 0.4), scratches)
    rust = ramp(nt, noise(nt, tc, 12.0, 6.0), (0, 0, 0), (1, 1, 1), 0.58, 0.72)
    c = mix(nt, c, (0.32, 0.15, 0.06), rust)
    drip = height_fac(nt, tc, 0.0, -0.25)
    c = mix(nt, c, (0.2, 0.12, 0.07), ramp(nt, drip, (0, 0, 0), (0.6, 0.6, 0.6), 0.2, 1.0))
    nt.links.new(c, bsdf.inputs['Base Color'])
    steel = solid_mat("Steel", (0.45, 0.45, 0.46), 0.15, 300)
    rubber = solid_mat("Rubber", (0.06, 0.06, 0.065), 0.15, 200)
    body = add_box("Body", (0.3, 0.03, 0.5), (0, 0.0, 0), bevel=0.008, seg=2); set_mat(body, paint_m); parts.append(body)
    hood = add_box("Hood", (0.33, 0.08, 0.012), (0, -0.03, 0.255), (math.radians(-18), 0, 0), bevel=0.003); set_mat(hood, paint_m); parts.append(hood)
    # bezel around the display window (display sits at z=+0.18, 0.222 x 0.06)
    for (sx, sz, x, z) in ((0.25, 0.012, 0, 0.218), (0.25, 0.012, 0, 0.142), (0.012, 0.088, 0.119, 0.18), (0.012, 0.088, -0.119, 0.18)):
        b = add_box("Bezel", (sx, 0.01, sz), (x, -0.017, z), bevel=0.002); set_mat(b, rubber); parts.append(b)
    for x in (-0.125, 0.125):
        for z in (-0.225, 0.225):
            s = add_cyl("Screw", 0.007, 0.006, (x, -0.016, z), (math.radians(90), 0, 0), 8); set_mat(s, steel); parts.append(s)
    for i in range(5):
        g = add_box("Grille", (0.06, 0.006, 0.004), (0.0, -0.016, -0.205 + i * 0.008)); set_mat(g, rubber); parts.append(g)
    for o in parts:
        if o.modifiers: apply_mods(o)
    model = join(parts, "KeypadBody")
    tex = bake_textures(model, "KeypadBody", 512, ao_distance=0.02, ao_strength=0.6)
    preview([model], "KeypadBody", angles=((0, 0), (35, 15)), size=(360, 480))
    export_fbx([model], "KeypadBody")

    reset()
    key_m, nt, bsdf, tc = new_mat("KeyCap")
    nt.links.new(ramp(nt, noise(nt, tc, 150.0, 4.0), (0.32, 0.32, 0.3), (0.5, 0.5, 0.47), 0.3, 0.8), bsdf.inputs['Base Color'])
    cap = add_box("KeyCap", (0.056, 0.014, 0.056), (0, 0, 0), bevel=0.006, seg=3); set_mat(cap, key_m)
    apply_mods(cap)
    for p in cap.data.polygons: p.use_smooth = True
    bake_textures(cap, "KeyCap", 128, ao_distance=0.01, ao_strength=0.5)
    export_fbx([cap], "KeyCap")
    return tex

BUILDERS = {'drowned': build_drowned, 'doll': build_doll, 'key': build_key, 'phone': build_phone, 'keypad': build_keypad}
for name in MODELS:
    print(f"==== building {name}")
    print("TEX", BUILDERS[name]())
print("ALL DONE")
