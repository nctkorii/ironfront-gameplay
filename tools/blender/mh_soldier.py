# A Beiyang infantryman of February 1912 on a real human body: the MakeHuman base mesh through MPFB (its core assets are
# CC0: free to use, no attribution needed), shaped as a man of 25, East Asian, lean and fit, 1.68 m; rigged with MPFB's
# default 163-bone skeleton and posed (spine, legs, head by direction; the arms by two-bone IK so that the hands close on
# what they hold; fingers curled round it); baked; then dressed — the body under the uniform becomes the uniform (the
# dark blue winter tunic and trousers, the puttees wound up the shin, leather shoes), each region found by the bone that
# moves it and eased out and smoothed into cloth — and equipped: stand collar, brass buttons, shoulder straps, cuffs,
# leather belt with cartridge pouches, bayonet in its frog, water bottle, bread bag, blanket roll, the peaked cap with
# red piping and the five-colour cockade, and the Hanyang 88 (or the colours). Face, hands, eyes and cropped hair are
# the person's own.
#
# Needs MPFB (extensions.blender.org/add-ons/mpfb, installed as a user extension). Uses beiyang_soldier.py for the rifle,
# the flag, the colours and the small parts. Research and sources: docs/battle-plans/README.md, "3D pilot".
import importlib.util
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

_here = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("beiyang_soldier", os.path.join(_here, "beiyang_soldier.py"))
B = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(B)
C = B.C


def _mpfb():
    for mod in ("bl_ext.user_default.mpfb", "bl_ext.blender_org.mpfb"):
        # (enabled in this session if it is not yet: headless, Blender may not have it registered)
        if mod not in bpy.context.preferences.addons:
            try:
                bpy.ops.preferences.addon_enable(module=mod)
            except Exception:
                continue
        try:
            hs = __import__(mod + ".services.humanservice", fromlist=["HumanService"])
            ts = __import__(mod + ".services.targetservice", fromlist=["TargetService"])
            return hs.HumanService, ts.TargetService
        except ImportError:
            continue
    raise RuntimeError("MPFB is not installed (extensions.blender.org/add-ons/mpfb)")


def upd():
    bpy.context.view_layer.update()


# ---- the man ------------------------------------------------------------------------------------------------------------
def make_human(height=0.62, muscle=0.62, weight=0.42, seed_face=0.0):
    """A man of 25, East Asian, lean and fit; returns (basemesh, rig)."""
    HumanService, TargetService = _mpfb()
    macro = TargetService.get_default_macro_info_dict()
    macro.update({"gender": 1.0, "age": 0.5, "muscle": muscle, "weight": weight, "proportions": 0.55, "height": height})
    macro["race"] = {"asian": 1.0, "caucasian": 0.0, "african": 0.0}
    human = HumanService.create_human(macro_detail_dict=macro, feet_on_ground=True, scale=0.1)
    rig = HumanService.add_builtin_rig(human, "default", import_weights=True)
    for pb in rig.pose.bones:
        pb.rotation_mode = 'XYZ'
    return human, rig


# ---- posing ---------------------------------------------------------------------------------------------------------------
def aim(rig, name, d):
    """Swing a bone (keeping its twist) so that it points along d (world)."""
    upd()
    pb = rig.pose.bones[name]
    cur = pb.matrix.copy()
    q = cur.col[1].xyz.normalized().rotation_difference(Vector(d).normalized())
    hd = cur.translation.copy()
    pb.matrix = Matrix.Translation(hd) @ q.to_matrix().to_4x4() @ Matrix.Translation(-hd) @ cur


def down(fwd=0.0, side=0.0):
    """A direction pointing down, swung forward (towards −Y) by `fwd` degrees and out to the figure's left (+X) by `side`."""
    f, s = math.radians(fwd), math.radians(side)
    v = Vector((0, -math.sin(f), -math.cos(f)))
    return (Matrix.Rotation(-s, 3, 'Y') @ v).normalized()


def up(fwd=0.0, side=0.0):
    f, s = math.radians(fwd), math.radians(side)
    v = Vector((0, -math.sin(f), math.cos(f)))
    return (Matrix.Rotation(s, 3, 'Y') @ v).normalized()


def bone_len(rig, n):
    return rig.data.bones[n].length


def curl(rig, side, amount=1.0, thumb=1.0):
    for f in range(2, 6):
        for k, a in ((1, 52), (2, 78), (3, 55)):
            rig.pose.bones[f"finger{f}-{k}.{side}"].rotation_euler = (math.radians(a * amount), 0, 0)
    for k, a in ((1, 18), (2, 28), (3, 30)):
        rig.pose.bones[f"finger1-{k}.{side}"].rotation_euler = (math.radians(a * thumb), 0, 0)


def hand_centre(rig, side):
    """Where a shaft held in this (curled) hand runs: between the knuckles and the fingertips, and its direction."""
    upd()
    P = rig.pose.bones
    kn = [P[f"finger{f}-1.{side}"].head for f in range(2, 6)]
    tips = [P[f"finger{f}-3.{side}"].tail for f in range(2, 6)]
    c = (sum(kn, Vector()) / 4 + sum(tips, Vector()) / 4) / 2
    a = (kn[0] - kn[3]).normalized()
    return c, a


def arm_to(rig, side, grip, axis, pole, iterations=3):
    """Two-bone IK: shoulder and elbow so that the hand, closed round a shaft at `grip` along `axis`, holds it."""
    s = side
    ua, ub, la, lb = f"upperarm01.{s}", f"upperarm02.{s}", f"lowerarm01.{s}", f"lowerarm02.{s}"
    L1 = bone_len(rig, ua) + bone_len(rig, ub)
    L2 = bone_len(rig, la) + bone_len(rig, lb)
    target = grip.copy()
    a = axis.normalized()
    for it in range(iterations):
        upd()
        S = rig.pose.bones[ua].head.copy()
        # the fingers point away from the shoulder, square to the shaft
        f = grip - S
        f = (f - a * f.dot(a)).normalized()
        W = target - f * 0.085
        d = min((W - S).length, L1 + L2 - 1e-4)
        dv = (W - S).normalized()
        t = (L1 * L1 - L2 * L2 + d * d) / (2 * d)
        h = math.sqrt(max(0.0, L1 * L1 - t * t))
        n = pole - dv * pole.dot(dv)
        n = n.normalized() if n.length > 1e-6 else Vector((0, 0, -1))
        E = S + dv * t + n * h
        Wp = S + dv * d
        aim(rig, ua, E - S)
        aim(rig, ub, E - S)
        aim(rig, la, Wp - E)
        aim(rig, lb, Wp - E)
        # the hand: the middle finger's frame — along f, its bending axis along the shaft — whichever way twists less
        upd()
        P = rig.pose.bones
        wr = P[f"wrist.{s}"]
        fr = rig.data.bones[f"finger3-1.{s}"].matrix_local
        wrest = rig.data.bones[f"wrist.{s}"].matrix_local
        rel = fr.inverted() @ wrest  # wrist in the finger's rest frame
        best = None
        for sg in (1, -1):
            X = a * sg
            Y = f
            Z = X.cross(Y).normalized()
            X = Y.cross(Z).normalized()
            F = Matrix((X, Y, Z)).transposed().to_4x4()
            Wm = F @ rel
            tw = Wm.col[0].xyz.dot(P[lb].matrix.col[0].xyz)
            if best is None or tw > best[0]:
                best = (tw, Wm)
        Wm = best[1]
        Wm.translation = wr.matrix.translation
        wr.matrix = Wm
        # then correct for where the hand actually closes
        c, _ = hand_centre(rig, s)
        target = target + (grip - c)
    return hand_centre(rig, s)


POSES = {
    # advancing, the rifle at the port: left foot forward
    "port": {"legs": {"L": (down(24, 3), down(10, 2), Vector((0, -1, -0.2))), "R": (down(-14, -3), down(-40, -2), Vector((0, -0.55, -1.0)))},
             "lean": 4, "twist": 6, "head": (-4, 6)},
    # kneeling, aiming: right knee and toes on the ground, the left foot flat, body turned side-on
    "aim": {"legs": {"L": (down(84, 8), down(2, 4), Vector((0, -1, -0.35))), "R": (down(-4, -10), Vector((0, 1, -0.06)), Vector((0, 0.35, -1.0)))},
            "lean": 8, "twist": -38, "head": (10, 38)},
    # the colour bearer, standing
    "colours": {"legs": {"L": (down(6, 4), down(2, 3), Vector((0.12, -1, -0.3))), "R": (down(-3, -4), down(-6, -3), Vector((-0.12, -1, -0.3)))},
                "lean": -2, "twist": -6, "head": (-4, -4)},
    # at the order, standing easy
    "order": {"legs": {"L": (down(2, 5), down(0, 4), Vector((0.18, -1, -0.32))), "R": (down(0, -4), down(0, -3), Vector((-0.12, -1, -0.32)))},
              "lean": 0, "twist": -3, "head": (-3, -6)},
}


def pose_body(rig, spec):
    for pb in rig.pose.bones:
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
    upd()
    # the spine: leaning forward a little, turned (shared over the spine bones)
    lean, twist = spec["lean"], spec["twist"]
    for n in ("spine05", "spine04", "spine03", "spine02", "spine01"):
        pb = rig.pose.bones[n]
        pb.rotation_euler = (math.radians(lean / 5), math.radians(twist / 5), 0)
    hx, hy = spec["head"]
    for n in ("neck01", "neck02", "neck03"):
        rig.pose.bones[n].rotation_euler = (math.radians(hx / 3), math.radians(hy / 3), 0)
    upd()
    for s, (thigh, shin, foot) in spec["legs"].items():
        for n in (f"upperleg01.{s}", f"upperleg02.{s}"):
            aim(rig, n, thigh)
        for n in (f"lowerleg01.{s}", f"lowerleg02.{s}"):
            aim(rig, n, shin)
        aim(rig, f"foot.{s}", foot)
        # toes flat on the ground
        for t in range(1, 6):
            aim(rig, f"toe{t}-1.{s}", Vector((foot.x * 0.2, -1, -0.05)))
    upd()


def chest_frame(rig):
    m = rig.pose.bones["spine01"].matrix
    x = m.col[0].xyz.normalized()
    z = Vector((0, 0, 1))
    y = z.cross(x).normalized()
    return Matrix((x, y, z)).transposed()  # +X the man's left, +Y his back, +Z up (he faces −Y)


def ground_z(rig):
    upd()
    P = rig.pose.bones
    pts = []
    for s in ("L", "R"):
        for n in (f"foot.{s}", f"toe3-1.{s}", f"lowerleg02.{s}"):
            pts += [P[n].head.z, P[n].tail.z]
    return min(pts)


def pose_and_props(rig, name, bayonet=False):
    """Pose the man and place what he holds; returns the props (separate objects, in the rig's space)."""
    spec = POSES[name]
    pose_body(rig, spec)
    R = chest_frame(rig)
    P = rig.pose.bones
    sh_l, sh_r = P["upperarm01.L"].head.copy(), P["upperarm01.R"].head.copy()
    pole_l = R @ Vector((0.6, 0.6, -1.0))
    pole_r = R @ Vector((-0.6, 0.6, -1.0))
    fwd = R @ Vector((0, -1, 0))
    props = []
    gz = ground_z(rig)
    if name in ("port", "aim"):
        if name == "port":
            g_r = P["spine04"].head + R @ Vector((-0.08, -0.22, 0.02))
            g_l = sh_l + R @ Vector((-0.06, -0.24, -0.02))
        else:
            aimdir = Vector((math.sin(math.radians(40)), -math.cos(math.radians(40)), -0.03)).normalized()
            butt = sh_r + R @ Vector((0.03, -0.06, -0.02))
            g_r = butt + aimdir * 0.31
            g_l = butt + aimdir * 0.68
        axis = (g_l - g_r).normalized()
        for _ in range(2):
            c_r, _ = arm_to(rig, "R", g_r, axis, pole_r)
            c_l, _ = arm_to(rig, "L", g_l, axis, pole_l + (Vector((0, 0, 0.5)) if name == "aim" else Vector()))
            axis = (c_l - c_r).normalized()
            g_r, g_l = c_r, c_l
        rp, grips = B.rifle(bayonet=bayonet)
        B.mount(rp, grips, c_r, axis, up=(fwd if name == "port" else Vector((0, 0, 1))))
        props += rp
        curl(rig, "R"), curl(rig, "L")
    elif name == "order":
        curl(rig, "R", 0.95)
        curl(rig, "L", 0.3, 0.3)
        aim(rig, "upperarm01.L", down(2, 8))
        aim(rig, "upperarm02.L", down(2, 8))
        aim(rig, "lowerarm01.L", down(14, 4))
        aim(rig, "lowerarm02.L", down(14, 4))
        foot = P["foot.R"].head
        butt = Vector((foot.x - 0.10, foot.y - 0.10, gz + 0.004))
        g = P["spine05"].head + R @ Vector((-0.17, -0.12, -0.02))
        for _ in range(3):
            axis = (g - butt).normalized()
            c, _ = arm_to(rig, "R", g, axis, pole_r)
            g = c
        axis = (c - butt).normalized()
        rp, grips = B.rifle(bayonet=False)
        B.mount(rp, grips, butt, axis, up=fwd, key="wrist")
        # (mounted by the stock's wrist at the butt's place: slide it up the axis so the butt stands there)
        for p in rp:
            B.place(p, Matrix.Translation(axis * 0.33))
        props += rp
    else:  # the colours
        curl(rig, "R"), curl(rig, "L")
        base = P["spine05"].head + R @ Vector((0.0, -0.32, 0))
        base.z = gz + 0.01
        top = base + R @ Vector((0.05, -0.12, 0)) + Vector((0, 0, 2.35))
        axis = (top - base).normalized()
        g_r = base + axis * ((P["spine04"].head.z - 0.02 - base.z) / axis.z)
        g_l = base + axis * ((sh_l.z - 0.05 - base.z) / axis.z)
        for _ in range(2):
            c_r, _ = arm_to(rig, "R", g_r, axis, pole_r)
            c_l, _ = arm_to(rig, "L", g_l, axis, pole_l)
            g_r, g_l = c_r, c_l
        # the pole runs through both hands
        axis = (c_l - c_r).normalized()
        base = c_r - axis * ((c_r.z - gz - 0.01) / axis.z)
        top = base + axis * 2.4
        props += B.flag(base, top, ["red", "yellow", "blue", "white", "black"])
        back = P["spine02"].head + R @ Vector((-0.02, 0.17, -0.06))
        rp, grips = B.rifle(bayonet=False)
        B.mount(rp, grips, back, R @ Vector((0.32, 0.06, 1.0)), up=R @ Vector((0, 1, 0)))
        props += rp
    upd()
    return props


# ---- baking and dressing --------------------------------------------------------------------------------------------------
SKIN_BONES = ("head", "jaw", "neck", "eye", "levator", "oris", "orbicularis", "oculi", "temporalis", "risorius", "special",
              "tongue", "wrist", "metacarpal", "finger")


def bake(human, rig):
    """The posed body as a plain mesh with the original's vertex groups (helpers dropped, the eyes kept)."""
    mask = next((m for m in human.modifiers if m.type == 'MASK'), None)
    if mask:
        mask.show_viewport = False
    upd()
    dg = bpy.context.evaluated_depsgraph_get()
    ev = human.evaluated_get(dg)
    posed = [v.co.copy() for v in ev.data.vertices]
    me = human.data.copy()
    ob = bpy.data.objects.new("soldier_body", me)
    bpy.context.scene.collection.objects.link(ob)
    for g in human.vertex_groups:
        ob.vertex_groups.new(name=g.name)
    if me.shape_keys:
        ob.shape_key_clear()
    mw = human.matrix_world
    for v, p in zip(me.vertices, posed):
        v.co = mw @ p
    if mask:
        mask.show_viewport = True
    # keep the body and the eyes
    gi = {g.name: g.index for g in ob.vertex_groups}
    keep = {gi["body"], gi["helper-l-eye"], gi["helper-r-eye"]}
    bm = bmesh.new()
    bm.from_mesh(me)
    dl = bm.verts.layers.deform.active
    drop = [v for v in bm.verts if not any(k in v[dl] and v[dl][k] > 0.5 for k in keep)]
    bmesh.ops.delete(bm, geom=drop, context='VERTS')
    bm.to_mesh(me)
    bm.free()
    return ob


def classify(ob):
    """What covers each vertex: skin, hair, brows, lips, eyes, tunic, trousers, puttees, shoes."""
    gi = {g.index: g.name for g in ob.vertex_groups}
    groups = {g.name: g.index for g in ob.vertex_groups}
    me = ob.data
    out = []
    eye_l, eye_r = [], []
    for v in me.vertices:
        names = {gi[g.group]: g.weight for g in v.groups}
        if names.get("helper-l-eye", 0) > 0.5:
            eye_l.append(v.co.copy())
        if names.get("helper-r-eye", 0) > 0.5:
            eye_r.append(v.co.copy())
    ecl = sum(eye_l, Vector()) / max(1, len(eye_l))
    ecr = sum(eye_r, Vector()) / max(1, len(eye_r))
    for v in me.vertices:
        names = {gi[g.group]: g.weight for g in v.groups}
        if names.get("helper-l-eye", 0) > 0.5 or names.get("helper-r-eye", 0) > 0.5:
            out.append("eye")
            continue
        if names.get("lips", 0) > 0.3:
            out.append("lips")
            continue
        if names.get("fingernails", 0) > 0.3:
            out.append("nail")
            continue
        if names.get("scalp", 0) > 0.3:
            out.append("hair")
            continue
        bones = {n: w for n, w in names.items() if not n.startswith(("helper", "joint", "Left", "Right", "Mid", "body", "Helper", "Joint")) and n not in ("ears", "lips", "scalp", "nipple", "nippleTip", "genitals", "fingernails", "toenails")}
        top = max(bones.items(), key=lambda kv: kv[1])[0] if bones else "spine01"
        if top.startswith(SKIN_BONES):
            # eyebrows: a band above each eye
            for ec in (ecl, ecr):
                d = v.co - ec
                if 0.018 < d.z < 0.032 and abs(d.x) < 0.032 and d.y < 0.0:
                    out.append("brow")
                    break
            else:
                out.append("skin")
        elif top.startswith(("upperleg", "pelvis")):
            out.append("trousers")
        elif top.startswith("lowerleg"):
            out.append("puttee")
        elif top.startswith(("foot", "toe")):
            out.append("shoe")
        else:
            out.append("tunic")
    return out, (ecl, ecr)


def dress(ob, cover, rig):
    """The uniform out of the body: each clothed region eased out from the skin and smoothed into cloth; colours."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.normal_update()
    hip_z = (rig.pose.bones["upperleg01.L"].head.z + rig.pose.bones["upperleg01.R"].head.z) / 2
    # the tunic's skirt comes down over the top of the thighs
    for i, v in enumerate(bm.verts):
        if cover[i] == "trousers" and v.co.z > hip_z - 0.10:
            cover[i] = "tunic"
    P = rig.pose.bones
    waist_z = P["spine04"].head.z + (P["spine04"].tail.z - P["spine04"].head.z) * 0.3
    knee_z = (P["lowerleg01.L"].head.z + P["lowerleg01.R"].head.z) / 2
    hem_z = hip_z - 0.10
    joints = [P[n].head for n in ("lowerarm01.L", "lowerarm01.R", "lowerleg01.L", "lowerleg01.R", "upperarm01.L", "upperarm01.R")]

    def ease(kind, co):
        """How far the cloth stands off the skin: the tunic's skirt flares towards its hem, the sleeves hang a little
        loose, the trousers are full in the thigh and gathered into the puttees at the knee."""
        if kind == "tunic":
            e = 0.012
            if co.z < waist_z:
                e += min(1.0, (waist_z - co.z) / max(0.01, waist_z - hem_z)) * 0.032
            return e
        if kind == "trousers":
            t = max(0.0, min(1.0, (co.z - knee_z) / max(0.05, hip_z - knee_z)))
            return 0.007 + 0.020 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.8
        return {"puttee": 0.005}.get(kind)

    smooth = {"tunic": 6, "trousers": 8, "puttee": 3}
    from mathutils import noise
    for i, v in enumerate(bm.verts):
        e = ease(cover[i], v.co)
        if e:
            v.co += v.normal * e
    # smoothing: cloth hides the muscles; shoes hide the toes
    for kind, n in smooth.items():
        vs = [bm.verts[i] for i in range(len(bm.verts)) if cover[i] == kind]
        # (not the region's edge, where it meets skin or another garment)
        inner = [v for v in vs if all(cover[e.other_vert(v).index] == kind for e in v.link_edges)]
        if inner:
            for _ in range(n):
                bmesh.ops.smooth_vert(bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    # folds: the wool creases most at the elbows, behind the knees and under the belt
    bm.normal_update()
    for i, v in enumerate(bm.verts):
        if cover[i] not in ("tunic", "trousers"):
            continue
        near = min((v.co - j).length for j in joints)
        k = 0.0011 + 0.0042 * max(0.0, 1 - near / 0.12) + 0.0025 * max(0.0, 1 - abs(v.co.z - waist_z) / 0.05)
        q = v.co * 38.0
        n = noise.noise(Vector((q.x * 0.6, q.y * 0.6, q.z * 1.4))) + 0.5 * noise.noise(q * 2.1)
        v.co += v.normal * (k * n)
    bm.to_mesh(me)
    bm.free()
    col = {"tunic": C["tunic"], "trousers": C["trousers"], "puttee": C["puttee"], "shoe": C["shoe"], "skin": C["skin"],
           "hair": C["hair"], "brow": C["hair"], "lips": C["skin_dark"], "nail": (0.55, 0.38, 0.30), "eye": C["sclera"]}
    # the puttees' turns painted on the leg too, as spiral bands (what shows of them when the ribbon is left out, far off)
    shins = {s: (P[f"lowerleg02.{s}"].tail, P[f"lowerleg01.{s}"].head) for s in ("L", "R")}

    def band(co):
        best = None
        for a, b in shins.values():
            ab = b - a
            t = (co - a).dot(ab) / max(ab.length_squared, 1e-9)
            d = (a + ab * max(0.0, min(1.0, t)) - co).length
            if best is None or d < best[0]:
                best = (d, a, ab, t)
        _, a, ab, t = best
        ax = ab.normalized()
        x0 = ax.cross(Vector((0, 1, 0))).normalized()
        y0 = ax.cross(x0)
        r = (co - a) - ax * (co - a).dot(ax)
        ang = math.atan2(r.dot(y0), r.dot(x0))
        ph = (t * 10 - ang / (2 * math.pi)) % 1.0
        return 0.62 + 0.38 * min(1.0, ph / 0.12) if ph < 0.12 else 1.0

    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            k = cover[vi]
            c = col[k]
            if k == "puttee":
                f = band(me.vertices[vi].co)
                c = (c[0] * f, c[1] * f, c[2] * f)
            attr.data[li].color = (c[0], c[1], c[2], 1.0)
    me.color_attributes.active_color = attr
    for f in me.polygons:
        f.use_smooth = True
    return ob


def irises(ob, cover, eyes):
    """The irises: the front of each eyeball dark."""
    me = ob.data
    attr = me.color_attributes["Col"]
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            if cover[vi] != "eye":
                continue
            co = me.vertices[vi].co
            ec = min(eyes, key=lambda e: (co - e).length)
            d = (co - ec).normalized()
            if d.y < -0.80:
                attr.data[li].color = (C["iris"][0], C["iris"][1], C["iris"][2], 1.0)


# ---- fitted kit ------------------------------------------------------------------------------------------------------------
def section(ob, cover, centre, normal, half=0.012, kinds=("tunic",), maxr=0.3):
    """The body's cross-section near a plane (within `maxr` of its centre: one limb, not the body beside it): centre and
    half-extents along the plane's own X and Y axes."""
    n = normal.normalized()
    x = Vector((1, 0, 0)) - n * n.x
    x.normalize()
    y = n.cross(x)
    pts = [v.co for i, v in enumerate(ob.data.vertices) if cover[i] in kinds and abs((v.co - centre).dot(n)) < half
           and ((v.co - centre) - n * (v.co - centre).dot(n)).length < maxr]
    if not pts:
        return centre, 0.15, 0.1, x, y
    c = sum(pts, Vector()) / len(pts)
    rx = max(abs((p - c).dot(x)) for p in pts)
    ry = max(abs((p - c).dot(y)) for p in pts)
    return c, rx, ry, x, y


def ring(rgb, c, rx, ry, x, y, r, seg=40, vs=6, name="ring", height=None):
    """A ring round a body section: a torus (or, with `height`, a band) of section r."""
    bm = bmesh.new()
    n = x.cross(y)
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        ctr = c + x * (rx * math.cos(a)) + y * (ry * math.sin(a))
        out = (x * (math.cos(a) / max(rx, 1e-3)) + y * (math.sin(a) / max(ry, 1e-3))).normalized()
        if height:
            rr = [ctr + out * r * 0.0 + n * (-height / 2), ctr + out * r + n * (-height / 2), ctr + out * r + n * (height / 2), ctr + n * (height / 2)]
        else:
            rr = [ctr + out * (r * math.cos(2 * math.pi * k / vs)) + n * (r * math.sin(2 * math.pi * k / vs) * 1.6) for k in range(vs)]
        rings.append([bm.verts.new(p) for p in rr])
    m = len(rings[0])
    for i in range(seg):
        A, Bq = rings[i], rings[(i + 1) % seg]
        for k in range(m if not height else m - 1):
            bm.faces.new((A[k], Bq[k], Bq[(k + 1) % m], A[(k + 1) % m]))
    return B.from_bm(bm, name, rgb)


def surface_point(bvh, origin, direction):
    hit = bvh.ray_cast(origin, direction)
    return hit[0], hit[1]


def kit(ob, cover, rig, eyes):
    """Collar, buttons, shoulder straps, cuffs, belt and pouches, bayonet, water bottle, bread bag, blanket roll, cap."""
    P = rig.pose.bones
    parts = []
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    R = chest_frame(rig)
    fwd = R @ Vector((0, -1, 0))
    up_ = Vector((0, 0, 1))
    # the stand collar round the base of the neck
    nk = P["neck01"]
    c, rx, ry, x, y = section(ob, cover, nk.head + (nk.tail - nk.head) * 0.4, nk.tail - nk.head, kinds=("skin", "tunic"), maxr=0.09)
    parts.append(ring(C["tunic"], c + (nk.tail - nk.head).normalized() * 0.006, rx + 0.006, ry + 0.006, x, y, 0.004, height=0.042, name="collar"))
    # five brass buttons down the front, on the cloth
    top = P["spine01"].head + (P["spine01"].tail - P["spine01"].head) * 0.6
    bot = P["spine04"].head
    for i in range(5):
        p = top.lerp(bot, i / 4.0)
        loc, nrm = surface_point(bvh, p + fwd * 0.4, -fwd)
        if loc:
            parts.append(B.place(B.prim("sphere", C["brass"], (0, 0, 0), (0.013, 0.013, 0.008), u=10, v=6),
                                 Matrix.Translation(loc + nrm * 0.002) @ B.frame_at(loc, nrm, up_).to_4x4() @ Matrix.Rotation(math.radians(90), 4, 'X')))
    # shoulder straps, from the collar to the shoulder point, on the cloth
    for s in ("L", "R"):
        a, b = P[f"clavicle.{s}"].head, P[f"shoulder01.{s}"].tail
        mid = (a + b) / 2
        loc, nrm = surface_point(bvh, mid + up_ * 0.3, -up_)
        if loc:
            parts.append(B.place(B.prim("cube", C["tunic"], (0, 0, 0), (0.042, (b - a).length * 1.1, 0.006), bevel=0.002),
                                 Matrix.Translation(loc + nrm * 0.003) @ B.frame_at(loc, (b - a), nrm).to_4x4()))
        # the cuff at the end of the sleeve
        la = P[f"lowerarm02.{s}"]
        c, rx, ry, x, y = section(ob, cover, la.tail - (la.tail - la.head) * 0.12, la.tail - la.head, maxr=0.07)
        parts.append(ring(C["tunic"], c, rx + 0.002, ry + 0.002, x, y, 0.006, height=0.03, name="cuff"))
    # the belt round the waist, the buckle in front
    wz = P["spine04"].head + (P["spine04"].tail - P["spine04"].head) * 0.3
    c, rx, ry, x, y = section(ob, cover, wz, up_, half=0.01, maxr=0.24)
    parts.append(ring(C["leather"], c, rx + 0.006, ry + 0.006, x, y, 0.008, height=0.045, name="belt"))
    front = c + fwd * (ry + 0.012)
    W = Matrix.Translation(front) @ B.frame_at(front, -fwd, up_).to_4x4()
    parts.append(B.place(B.prim("cube", C["brass"], (0, 0, 0), (0.05, 0.008, 0.044), bevel=0.003), W))
    # cartridge pouches, three a side, round the front of the belt
    for sx in (1, -1):
        for k in range(3):
            ang = sx * (0.42 + 0.30 * k)
            dirv = (R @ Vector((math.sin(ang), -math.cos(ang), 0))).normalized()
            p = c + dirv * ((rx * abs(math.sin(ang)) + ry * abs(math.cos(ang))) + 0.024)
            M = Matrix.Translation(p) @ B.frame_at(p, -dirv, up_).to_4x4()
            for o in (B.prim("cube", C["leather"], (0, 0, -0.012), (0.038, 0.032, 0.06), bevel=0.004),
                      B.prim("cube", C["leather"], (0, 0.002, 0.016), (0.042, 0.036, 0.014), bevel=0.003),
                      B.prim("sphere", C["brass"], (0, -0.019, 0.006), (0.006, 0.004, 0.006), u=8, v=4)):
                # (frame_at puts +Y towards the body: flip so the lid's stud faces out)
                o.data.transform(Matrix.Rotation(math.pi, 4, 'Z'))
                parts.append(B.place(o, M))
    # bayonet frog and scabbard on the left hip, water bottle and bread bag on the right
    L = c + R @ Vector((rx + 0.02, 0.02, -0.02))
    parts.append(B.place(B.prim("cube", C["leather"], (0, 0, -0.04), (0.03, 0.028, 0.09), bevel=0.004), Matrix.Translation(L)))
    parts.append(B.rod(C["leather"], L + Vector((0, 0.01, -0.05)), L + Vector((0, 0.13, -0.50)), 0.03, seg=10, d2=0.016))
    Rr = c + R @ Vector((-(rx + 0.03), 0.02, -0.10))
    parts.append(B.place(B.prim("cyl", C["tin"], (0, 0, 0), (0.05, 0.11, 0.15), seg=18), Matrix.Translation(Rr) @ R.to_4x4()))
    parts.append(B.place(B.prim("cyl", C["wood"], (0, 0, 0.09), (0.02, 0.02, 0.03), seg=8), Matrix.Translation(Rr) @ R.to_4x4()))
    bag = c + R @ Vector((-(rx * 0.55), ry + 0.06, -0.10))
    parts.append(B.place(B.prim("cube", C["canvas"], (0, 0, 0), (0.18, 0.06, 0.15), bevel=0.012), Matrix.Translation(bag) @ R.to_4x4()))
    parts.append(B.place(B.prim("cube", C["canvas"], (0, -0.03, 0.05), (0.18, 0.01, 0.07), bevel=0.004), Matrix.Translation(bag) @ R.to_4x4()))
    # the blanket roll: over the left shoulder, across the chest and back, under the right arm
    sh = P["shoulder01.L"].head
    hipR = P["spine04"].head + R @ Vector((-0.17, 0, 0))
    ctr = (sh + hipR) / 2 + R @ Vector((0, 0.01, 0))
    ax = (sh - hipR).normalized()
    nrm = ax.cross(R @ Vector((0, 1, 0))).normalized()
    half = (sh - hipR).length / 2 + 0.05
    bmb = bmesh.new()
    rings_ = []
    back = (R @ Vector((0, 1, 0))).normalized()
    back = (back - ax * back.dot(ax)).normalized()
    for i in range(56):
        a = 2 * math.pi * i / 56
        u = (ax * (math.cos(a) * half) + back * (math.sin(a) * 0.12)).normalized()
        # lying on the body: from inside the chest out to its surface, then the roll's own radius beyond it
        hit, _n = surface_point(bvh, ctr, u)
        dist = (hit - ctr).length if hit else half
        rings_.append(ctr + u * (dist + 0.034))
    roll = B.tube(rings_ + [rings_[0]], [0.036] * (len(rings_) + 1), C["blanket"], seg=14, closed_ends=False, name="blanket")
    parts.append(roll)
    # the cap, fitted to the head: band, crown, red piping, visor, chin strap, five-colour cockade
    hd = P["head"]
    hax = (hd.tail - hd.head).normalized()
    brow = (eyes[0] + eyes[1]) / 2 + hax * 0.045
    c, rx, ry, x, y = section(ob, cover, brow, hax, half=0.012, kinds=("skin", "hair", "brow"), maxr=0.13)
    parts += cap(c, rx + 0.009, ry + 0.010, hax, fwd)
    return parts


def loft(rings, rgb, close_top=True, close_bottom=True, name="loft"):
    """A closed solid through rings of points (each the same count), capped at either end."""
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rings]
    n = len(rings[0])
    for i in range(len(vs) - 1):
        for k in range(n):
            bm.faces.new((vs[i][k], vs[i][(k + 1) % n], vs[i + 1][(k + 1) % n], vs[i + 1][k]))
    if close_bottom:
        bm.faces.new(list(reversed(vs[0])))
    if close_top:
        bm.faces.new(vs[-1])
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    return B.from_bm(bm, name, rgb)


def cap(c, rx, ry, ax, fwd):
    """The peaked cap, fitted to the head at the brow: the band, the crown flaring out over it and its flat top (one closed
    solid), red piping round the top of the band and the edge of the crown, the black leather visor over the front third,
    the chin strap above it, and the five-colour cockade on the band."""
    parts = []
    x = ax.cross(-fwd).normalized()   # (the man's left)
    y = ax.cross(x).normalized()      # (forward)
    M = Matrix((x, -y, ax)).transposed()  # local: +X left, −Y forward, +Z up
    T = Matrix.Translation(c) @ M.to_4x4() @ Matrix.Rotation(math.radians(-4), 4, 'X')
    N = 48

    def ellipse(sc, z, dy=0.0):
        return [Vector((math.cos(2 * math.pi * k / N) * rx * sc, math.sin(2 * math.pi * k / N) * ry * sc + dy, z)) for k in range(N)]

    # band (0 → 4 cm), the crown's underside, its widest edge a little back, the slightly domed top
    rings = [ellipse(1.0, -0.004), ellipse(1.0, 0.040), ellipse(1.04, 0.046, 0.003), ellipse(1.15, 0.068, 0.006),
             ellipse(1.15, 0.074, 0.006), ellipse(1.10, 0.079, 0.006), ellipse(0.85, 0.082, 0.005), ellipse(0.45, 0.083, 0.004)]
    parts.append(loft(rings, C["cap"], name="cap"))
    parts.append(B.tube([p for p in ellipse(1.012, 0.040)] + [ellipse(1.012, 0.040)[0]], [0.0027] * (N + 1), C["piping"], seg=6, closed_ends=False, name="piping"))
    parts.append(B.tube([p for p in ellipse(1.158, 0.071, 0.006)] + [ellipse(1.158, 0.071, 0.006)[0]], [0.003] * (N + 1), C["piping"], seg=6, closed_ends=False, name="piping"))
    # the visor: the front 110 degrees, standing out 6 cm and angled down
    bm = bmesh.new()
    rows = []
    for i in range(13):
        a = math.radians(-145 + 110 * i / 12)  # (−90 is straight ahead: −Y)
        row = []
        for k in range(5):
            t = k / 4
            out = 0.062 * t * (0.55 + 0.45 * math.cos(math.radians(-90) - a) ** 2)
            row.append(bm.verts.new((math.cos(a) * (rx + out * 0.6), math.sin(a) * (ry + out), -0.004 - 0.024 * t - 0.004 * t * t)))
        rows.append(row)
    for i in range(12):
        for k in range(4):
            bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.0035)
    parts.append(B.from_bm(bm, "visor", C["visor"]))
    # chin strap, over the front of the band, buttoned at each side
    strap = [Vector((math.cos(math.radians(a)) * rx * 1.02, math.sin(math.radians(a)) * ry * 1.02, 0.004)) for a in range(-160, -15, 8)]
    parts.append(B.tube(strap, [(0.0012, 0.004)] * len(strap), C["visor"], seg=6, name="strap"))
    for a in (-160, -20):
        pt = Vector((math.cos(math.radians(a)) * rx * 1.03, math.sin(math.radians(a)) * ry * 1.03, 0.004))
        parts.append(B.prim("sphere", C["brass"], tuple(pt), (0.007, 0.007, 0.007), u=8, v=6))
    for i, cc in enumerate(("red", "yellow", "blue", "white", "black")):
        parts.append(B.rod(C[cc], (0, -ry - 0.0008 - 0.0007 * i, 0.021), (0, -ry - 0.0015 - 0.0007 * i, 0.021), 0.024 - 0.0045 * i, seg=20))
    for p in parts:
        B.place(p, T)
    return parts


def puttee_wraps(ob, cover, rig):
    """The puttee's band wound round the shin from the ankle to below the knee: a ribbon over the eased-out leg."""
    parts = []
    P = rig.pose.bones
    for s in ("L", "R"):
        a = P[f"lowerleg02.{s}"].tail + (P[f"lowerleg02.{s}"].head - P[f"lowerleg02.{s}"].tail) * 0.04
        k = P[f"lowerleg01.{s}"].head + (P[f"lowerleg01.{s}"].tail - P[f"lowerleg01.{s}"].head) * 0.12
        axis = k - a
        L = axis.length
        ax = axis.normalized()
        # (this leg's puttee only: within 9 cm of the shin's line)
        pts = [v.co for i, v in enumerate(ob.data.vertices) if cover[i] == "puttee" and ((v.co - a) - ax * (v.co - a).dot(ax)).length < 0.09]
        bm = bmesh.new()
        prev = None
        turns, steps = 10, 10 * 36
        x0 = ax.cross(Vector((0, 1, 0))).normalized()
        y0 = ax.cross(x0).normalized()
        for i in range(steps + 1):
            t = i / steps
            ang = 2 * math.pi * turns * t
            ctr = a + ax * (t * L)
            dirv = x0 * math.cos(ang) + y0 * math.sin(ang)
            # radius: the eased leg's surface along this direction, a little out
            near = [p for p in pts if abs((p - ctr).dot(ax)) < 0.012]
            r = max(((p - ctr) - ax * (p - ctr).dot(ax)).dot(dirv) for p in near) if near else 0.05
            r = max(r, 0.03) + 0.0022 + 0.0012 * (t * turns % 1.0)
            p0 = ctr + dirv * r - ax * 0.016
            p1 = ctr + dirv * (r + 0.0018) + ax * 0.020
            v0, v1 = bm.verts.new(p0), bm.verts.new(p1)
            if prev:
                bm.faces.new((prev[0], v0, v1, prev[1]))
            prev = (v0, v1)
        bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.0015)
        parts.append(B.from_bm(bm, "puttee", C["puttee"]))
    return parts


def boots(ob, cover, rig):
    """Leather ankle boots built round each foot: slices of the foot measured from heel to toe, a lofted upper a little
    outside them (rounded toe, the heel cupped, up over the ankle where the puttee begins), a welted sole, a heel block,
    and the lacing over the instep."""
    parts = []
    P = rig.pose.bones
    feet = {s: (P[f"foot.{s}"].head, P[f"foot.{s}"].tail) for s in ("L", "R")}

    def dist_seg(p, a, b):
        ab = b - a
        t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
        return (a + ab * t - p).length

    shoe_pts = [v.co.copy() for i, v in enumerate(ob.data.vertices) if cover[i] == "shoe"]
    for s, other in (("L", "R"), ("R", "L")):
        a, b = feet[s]
        pts = [p for p in shoe_pts if dist_seg(p, *feet[s]) < dist_seg(p, *feet[other])]
        if len(pts) < 20:
            continue
        toe = P[f"toe3-1.{s}"].tail
        f = toe - a
        f.z = 0
        f.normalize()
        up_ = Vector((0, 0, 1))
        side = f.cross(up_).normalized()
        z0 = min(p.z for p in pts)
        proj = [(p - a).dot(f) for p in pts]
        lo, hi = min(proj) - 0.010, max(proj) + 0.026
        N, M = 20, 24
        rings, outline = [], []
        top_cap = z0 + 0.125
        for k in range(N + 1):
            t = lo + (hi - lo) * k / N
            sl = [p for p, q in zip(pts, proj) if abs(q - t) < (hi - lo) / N * 0.9]
            if sl:
                sd = [(p - a).dot(side) for p in sl]
                cs, w = (max(sd) + min(sd)) / 2, (max(sd) - min(sd)) / 2 + 0.009
                top = min(max(p.z for p in sl) + 0.008, top_cap)
            else:
                cs, w, top = (rings_cs if rings else 0.0), 0.02, z0 + 0.04
            # the toe rounded off and the heel cupped
            u = (t - lo) / (hi - lo)
            if u > 0.90:
                w *= math.cos((u - 0.90) / 0.10 * math.pi / 2) ** 0.5 * 0.8 + 0.2
                top = z0 + (top - z0) * (0.6 + 0.4 * math.cos((u - 0.90) / 0.10 * math.pi / 2))
            if u < 0.08:
                w *= 0.55 + 0.45 * math.sin(u / 0.08 * math.pi / 2)
            rings_cs = cs
            c0 = a + f * t
            ring = []
            mid, hh = (z0 + top) / 2, (top - z0) / 2
            for m in range(M):
                th = 2 * math.pi * m / M
                cx, sy = math.cos(th), math.sin(th)
                xx = math.copysign(abs(cx) ** 0.7, cx)
                yy = math.copysign(abs(sy) ** (0.35 if sy < 0 else 0.9), sy)
                p = c0 + side * (cs + w * xx)
                p.z = mid + hh * yy
                ring.append(p)
            rings.append(ring)
            outline.append((c0 + side * (cs - w - 0.004), c0 + side * (cs + w + 0.004)))
        parts.append(loft(rings, C["shoe"], name="boot"))
        # the welted sole and the heel
        bm = bmesh.new()
        ring = [p for p, _ in outline] + [q for _, q in reversed(outline)]
        topv = [bm.verts.new(Vector((p.x, p.y, z0 + 0.002))) for p in ring]
        botv = [bm.verts.new(Vector((p.x, p.y, z0 - 0.010))) for p in ring]
        n = len(ring)
        bm.faces.new(topv)
        bm.faces.new(list(reversed(botv)))
        for k in range(n):
            bm.faces.new((topv[k], topv[(k + 1) % n], botv[(k + 1) % n], botv[k]))
        bmesh.ops.triangulate(bm, faces=[fc for fc in bm.faces if len(fc.verts) > 4])
        parts.append(B.from_bm(bm, "sole", (0.012, 0.008, 0.006)))
        hc = a + f * (lo + 0.045)
        hc.z = z0 - 0.020
        parts.append(B.place(B.prim("cube", (0.012, 0.008, 0.006), (0, 0, 0), (0.07, 0.075, 0.02), bevel=0.004), Matrix.Translation(hc) @ B.frame_at(hc, f).to_4x4()))
        # laces across the instep
        for k in range(4):
            t = lo + (hi - lo) * (0.30 + 0.07 * k)
            sl = [p for p, q in zip(pts, proj) if abs(q - t) < 0.012]
            if not sl:
                continue
            zt = min(max(p.z for p in sl) + 0.010, top_cap)
            cc = a + f * t
            cc.z = zt
            parts.append(B.rod((0.03, 0.025, 0.02), cc - side * 0.016, cc + side * 0.016, 0.003, seg=5))
    return parts


def soldier(name, at=Vector((0, 0, 0)), turn=0.0, bayonet=False, height=0.62, muscle=0.62, weight=0.42, keep_rig=False):
    """One soldier in a pose, standing at `at`, facing −Y turned by `turn` radians: a list of parts (separate objects)."""
    human, rig = make_human(height=height, muscle=muscle, weight=weight)
    props = pose_and_props(rig, name, bayonet=bayonet)
    body = bake(human, rig)
    cover, eyes = classify(body)
    shoes = boots(body, cover, rig)
    dress(body, cover, rig)
    irises(body, cover, eyes)
    parts = [body] + kit(body, cover, rig, eyes) + puttee_wraps(body, cover, rig) + shoes + props
    gz = min(min(v.co.z for v in body.data.vertices), min((p.matrix_world @ v.co).z for p in shoes for v in p.data.vertices) if shoes else 9)
    if not keep_rig:
        for o in (human, rig):
            bpy.data.objects.remove(o, do_unlink=True)
    M = Matrix.Translation(at) @ Matrix.Rotation(turn, 4, 'Z') @ Matrix.Translation((0, 0, -gz + (0.0 if name != "aim" else 0.0)))
    for p in parts:
        if p.type == 'MESH':
            B.place(p, M)
    return parts


if __name__ == "__main__":
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    ps = soldier("order")
    ob = B.join(ps, "soldier")
    print("TRIS", sum(len(p.vertices) - 2 for p in ob.data.polygons))
