# A detailed Beiyang infantryman of February 1912, built from code in Blender: an anatomically proportioned, posed human
# body (a jointed skeleton turned into flesh and cloth by the Skin modifier, then subdivided), a modelled head (skull,
# jaw, brow, nose, lips, eyes, ears, cropped hair), hands with fingers closed on the rifle, and his uniform and kit — the
# winter dress in dark blue with stand collar and brass buttons, a peaked cap with red piping and the five-colour
# cockade, leather belt with cartridge pouches, bayonet frog, water bottle and bread bag, a blanket roll across the body,
# long puttees and leather shoes — and a Hanyang 88 rifle (1,250 mm: stock, receiver, bolt, protruding magazine, barrel
# without a jacket, bands, sights, cleaning rod, sling, the long bayonet).
#
# Sources for the figure (see docs/battle-plans/README.md, "3D pilot"): body proportions after the Drillis–Contini
# segment ratios and the 7½-head artists' canon; the uniform after the late-Qing (1905-pattern) Beiyang everyday dress
# (dark blue in winter, khaki in summer) and the early Republican army (red cap piping, five-colour emblem, no side
# pockets on enlisted tunics, peaked caps and long puttees); the rifle after the Hanyang 88's published dimensions.
# Original geometry throughout: no game's or modeller's assets.
#
# Used by tools/blender/infantry_stand.py (the stand of four). Run alone in Blender to build one soldier to look at:
#   Blender --background --factory-startup --python tools/blender/beiyang_soldier.py
import math

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

H = 1.68  # the soldier's height (m): a tall northern recruit

# ---- colours (linear RGB, written as vertex colours) ---------------------------------------------------------------
C = {
    "tunic": (0.035, 0.045, 0.075),     # dark blue wool, winter dress
    "trousers": (0.03, 0.04, 0.068),
    "puttee": (0.06, 0.065, 0.075),     # grey-blue puttees
    "shoe": (0.025, 0.015, 0.01),       # black-brown leather
    "skin": (0.42, 0.25, 0.15),
    "skin_dark": (0.30, 0.16, 0.09),    # lips, creases
    "hair": (0.012, 0.010, 0.010),
    "sclera": (0.75, 0.72, 0.66),
    "iris": (0.03, 0.018, 0.012),
    "cap": (0.03, 0.038, 0.065),
    "piping": (0.55, 0.03, 0.02),       # red
    "visor": (0.01, 0.01, 0.012),       # black leather
    "brass": (0.55, 0.38, 0.10),
    "leather": (0.13, 0.065, 0.025),    # brown belts and pouches
    "canvas": (0.30, 0.25, 0.16),       # bread bag
    "blanket": (0.20, 0.17, 0.12),      # grey-brown blanket roll
    "wood": (0.22, 0.10, 0.04),
    "steel": (0.04, 0.042, 0.048),
    "blade": (0.30, 0.31, 0.33),
    "tin": (0.16, 0.17, 0.15),          # water bottle
    "red": (0.62, 0.04, 0.03), "yellow": (0.80, 0.55, 0.05), "blue": (0.03, 0.10, 0.42), "white": (0.80, 0.80, 0.76), "black": (0.01, 0.01, 0.01),
}


def rot(x=0.0, y=0.0, z=0.0):
    return Euler((math.radians(x), math.radians(y), math.radians(z)), 'XYZ').to_matrix()


# ---- the skeleton ----------------------------------------------------------------------------------------------------
# (name, parent, offset from the parent in the parent's frame at rest, skin radius (across, front-back), what covers it)
# Rest pose: standing straight, arms hanging, facing −Y. Heights after Drillis–Contini (fractions of H): shoulder 0.818,
# chest 0.72, elbow 0.63, wrist 0.485, hip joint 0.53, knee 0.285, ankle 0.039; shoulders 0.259 H across, hips 0.191 H.
def skeleton():
    J = []

    def j(name, parent, off, r, cover):
        J.append((name, parent, Vector(off), r, cover))

    j("pelvis", None, (0, 0, 0.555 * H), (0.165, 0.118), "tunic")
    j("waist", "pelvis", (0, 0.005, 0.075 * H), (0.148, 0.108), "tunic")
    j("chest", "waist", (0, -0.005, 0.10 * H), (0.172, 0.12), "tunic")
    j("upchest", "chest", (0, 0.006, 0.072 * H), (0.158, 0.105), "tunic")
    j("neck", "upchest", (0, 0.012, 0.042 * H), (0.056, 0.058), "skin")
    j("neck_top", "neck", (0, -0.006, 0.042 * H), (0.05, 0.052), "skin")
    for s, sx in (("L", 1), ("R", -1)):
        j(f"clav_{s}", "upchest", (sx * 0.055 * H, 0.004, -0.004 * H), (0.075, 0.065), "tunic")
        j(f"shoulder_{s}", f"clav_{s}", (sx * 0.062 * H, 0.004, -0.012 * H), (0.062, 0.064), "tunic")
        j(f"elbow_{s}", f"shoulder_{s}", (0, 0, -0.186 * H), (0.046, 0.048), "tunic")
        j(f"cuff_{s}", f"elbow_{s}", (0, 0, -0.128 * H), (0.041, 0.04), "tunic")
        j(f"wrist_{s}", f"cuff_{s}", (0, 0, -0.018 * H), (0.028, 0.022), "skin")
        j(f"palm_{s}", f"wrist_{s}", (0, -0.003, -0.05 * H), (0.040, 0.016), "skin")
        # fingers: index, middle, ring, little — three phalanges each; the thumb from the base of the palm
        for f, (fx, l1, l2, l3, rr) in enumerate([(0.019, 0.026, 0.017, 0.014, 0.0095), (0.006, 0.029, 0.019, 0.015, 0.0098),
                                                  (-0.007, 0.027, 0.018, 0.014, 0.0092), (-0.019, 0.021, 0.014, 0.012, 0.0082)]):
            j(f"f{f}a_{s}", f"palm_{s}", (sx * fx, -0.002, -0.012 * H), (rr, rr * 0.9), "skin")
            j(f"f{f}b_{s}", f"f{f}a_{s}", (0, 0, -l1), (rr * 0.92, rr * 0.85), "skin")
            j(f"f{f}c_{s}", f"f{f}b_{s}", (0, 0, -l2), (rr * 0.85, rr * 0.8), "skin")
            j(f"f{f}d_{s}", f"f{f}c_{s}", (0, 0, -l3), (rr * 0.72, rr * 0.7), "skin")
        j(f"th0_{s}", f"wrist_{s}", (sx * 0.018, -0.012, -0.012), (0.014, 0.013), "skin")
        j(f"th1_{s}", f"th0_{s}", (sx * 0.012, -0.014, -0.03), (0.011, 0.0105), "skin")
        j(f"th2_{s}", f"th1_{s}", (sx * 0.004, -0.008, -0.026), (0.0098, 0.0095), "skin")
        j(f"th3_{s}", f"th2_{s}", (0, -0.004, -0.02), (0.0082, 0.008), "skin")
        j(f"hip_{s}", "pelvis", (sx * 0.052 * H, 0, -0.03 * H), (0.098, 0.096), "trousers")
        j(f"thigh_{s}", f"hip_{s}", (0, 0, -0.13 * H), (0.082, 0.082), "trousers")
        j(f"knee_{s}", f"thigh_{s}", (0, 0, -0.115 * H), (0.058, 0.062), "trousers")
        j(f"calf_{s}", f"knee_{s}", (0, 0.004, -0.085 * H), (0.056, 0.06), "puttee")
        j(f"ankle_{s}", f"calf_{s}", (0, -0.004, -0.161 * H), (0.04, 0.042), "puttee")
        j(f"heel_{s}", f"ankle_{s}", (0, 0.035, -0.025 * H), (0.04, 0.042), "shoe")
        j(f"ball_{s}", f"ankle_{s}", (sx * 0.004, -0.118 * H, -0.024 * H), (0.047, 0.03), "shoe")
        j(f"toe_{s}", f"ball_{s}", (sx * 0.004, -0.04, -0.001), (0.038, 0.026), "shoe")
    return J


def solve(J, pose, root=Vector((0, 0, 0)), root_rot=None):
    """Forward kinematics: world position and orientation of every joint for a pose {joint: (x, y, z) degrees}."""
    pos, rw = {}, {}
    for name, parent, off, _, _ in J:
        local = rot(*pose.get(name, (0, 0, 0)))
        if parent is None:
            rw[name] = (root_rot or Matrix.Identity(3)) @ local
            pos[name] = root + (root_rot or Matrix.Identity(3)) @ off
        else:
            pos[name] = pos[parent] + rw[parent] @ off
            rw[name] = rw[parent] @ local
    return pos, rw


# ---- mesh helpers -----------------------------------------------------------------------------------------------------
def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def paint(ob, rgb, fn=None):
    """Vertex colours (corner attribute 'Col'): one colour, or fn(world position, normal) → colour per vertex."""
    me = ob.data
    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    mw = ob.matrix_world
    for poly in me.polygons:
        for li in poly.loop_indices:
            c = rgb
            if fn:
                v = me.vertices[me.loops[li].vertex_index]
                c = fn(mw @ v.co, poly.normal)
            attr.data[li].color = (c[0], c[1], c[2], 1.0)
    me.color_attributes.active_color = attr
    return ob


def from_bm(bm, name, rgb=None, fn=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    if rgb is not None or fn is not None:
        paint(ob, rgb if rgb is not None else (1, 1, 1), fn)
    return ob


def prim(kind, rgb, loc=(0, 0, 0), scale=(1, 1, 1), rotm=None, **kw):
    bm = bmesh.new()
    if kind == "cube":
        bmesh.ops.create_cube(bm, size=1.0)
        if kw.get("bevel"):
            bmesh.ops.bevel(bm, geom=bm.edges[:] + bm.verts[:], offset=kw["bevel"], segments=kw.get("segs", 2), affect='EDGES', profile=0.5)
    elif kind == "cyl":
        bmesh.ops.create_cone(bm, cap_ends=True, segments=kw.get("seg", 16), radius1=kw.get("r1", 0.5), radius2=kw.get("r2", 0.5), depth=1.0)
    elif kind == "sphere":
        bmesh.ops.create_uvsphere(bm, u_segments=kw.get("u", 12), v_segments=kw.get("v", 8), radius=0.5)
    elif kind == "torus":
        R, r, us, vs = kw.get("R", 0.5), kw.get("r", 0.1), kw.get("us", 24), kw.get("vs", 8)
        rings = []
        for i in range(us):
            a = 2 * math.pi * i / us
            ring = []
            for k in range(vs):
                b = 2 * math.pi * k / vs
                ring.append(bm.verts.new(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b))))
            rings.append(ring)
        for i in range(us):
            for k in range(vs):
                a, b = rings[i], rings[(i + 1) % us]
                bm.faces.new((a[k], b[k], b[(k + 1) % vs], a[(k + 1) % vs]))
    m = Matrix.LocRotScale(Vector(loc), (rotm or Matrix.Identity(3)).to_quaternion(), Vector(scale))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts[:])
    return from_bm(bm, kind, rgb)


def rod(rgb, a, b, d, seg=12, d2=None, taper=1.0):
    """A cylinder from point a to point b, diameter d (an oval section with d2 across the other way), narrowing by `taper`."""
    a, b = Vector(a), Vector(b)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=0.5, radius2=0.5 * taper, depth=1.0)
    L = (b - a).length
    R = frame_at(a, b - a)  # +Y along the rod
    m = Matrix.Translation((a + b) / 2) @ R.to_4x4() @ Matrix.Rotation(math.radians(-90), 4, 'X') @ Matrix.Diagonal((d, d2 or d, L, 1))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts[:])
    return from_bm(bm, "rod", rgb)


def tube(points, radii, rgb, seg=10, closed_ends=True, name="tube"):
    """A tube swept along points (world), radius per point (or (rx, ry) for an oval section)."""
    bm = bmesh.new()
    rings = []
    up = Vector((0, 0, 1))
    for i, p in enumerate(points):
        d = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        a = up.cross(d)
        if a.length < 1e-4:
            a = Vector((1, 0, 0)).cross(d)
        a.normalize()
        b = d.cross(a).normalized()
        rr = radii[i] if isinstance(radii[i], tuple) else (radii[i], radii[i])
        ring = [bm.verts.new(p + a * (math.cos(t) * rr[0]) + b * (math.sin(t) * rr[1])) for t in (2 * math.pi * k / seg for k in range(seg))]
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(seg):
            bm.faces.new((rings[i][k], rings[i + 1][k], rings[i + 1][(k + 1) % seg], rings[i][(k + 1) % seg]))
    if closed_ends:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    return from_bm(bm, name, rgb)


def frame_at(pos, fwd, up=Vector((0, 0, 1))):
    """A rotation whose +Y is `fwd` and +Z is as near `up` as possible."""
    y = fwd.normalized()
    x = y.cross(up)
    if x.length < 1e-5:
        x = y.cross(Vector((1, 0, 0)))
    x.normalize()
    z = x.cross(y).normalized()
    return Matrix((x, y, z)).transposed()


def place(ob, m4):
    ob.data.transform(m4)
    return ob


# ---- the body ---------------------------------------------------------------------------------------------------------
def body(J, pos, subdiv):
    """The clothed body and limbs from the skeleton: Skin modifier, subdivided, coloured by what covers each part."""
    names = [n for n, *_ in J]
    idx = {n: i for i, n in enumerate(names)}
    verts = [pos[n] for n in names]
    edges = [(idx[p], idx[n]) for n, p, *_ in J if p is not None]
    me = bpy.data.meshes.new("body")
    me.from_pydata(verts, edges, [])
    ob = link(bpy.data.objects.new("body", me))
    sk = ob.modifiers.new("skin", 'SKIN')
    sk.branch_smoothing = 0.6
    sk.use_x_symmetry = False
    # (the radii are half-sizes: across the body, and front to back)
    for i, (n, p, off, r, cover) in enumerate(J):
        sv = me.skin_vertices[0].data[i]
        sv.radius = r
        sv.use_root = p is None
    sd = ob.modifiers.new("sub", 'SUBSURF')
    sd.levels = subdiv
    sd.render_levels = subdiv
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier="skin")
    bpy.ops.object.modifier_apply(modifier="sub")
    ob.select_set(False)
    # colour by the nearest bone: tunic, sleeves, trousers, puttees, shoes, skin
    segs = [(pos[p], pos[n], cover if cover != "skin" or not n.startswith("neck") else "skin") for n, p, off, r, cover in J if p is not None]

    def cover_at(co, _n):
        best, bd = "tunic", 1e9
        for a, b, cv in segs:
            ab = b - a
            t = max(0.0, min(1.0, (co - a).dot(ab) / max(ab.length_squared, 1e-9)))
            d = (a + ab * t - co).length
            if d < bd:
                best, bd = cv, d
        # the tunic's skirt comes down over the top of the thighs
        if best == "trousers" and co.z > pos["pelvis"].z - 0.06 * H:
            best = "tunic"
        return C[best]

    return paint(ob, None, cover_at)


def head(pos, rw, res):
    """The head: a modelled skull and face (brow, eye sockets, cheekbones, nose, lips, jaw, chin), eyes, ears, cropped hair."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=res * 2, v_segments=res, radius=1.0)
    # head-local frame: +Z up, −Y forward (the face); sizes in metres: breadth 0.152, length 0.192, chin to crown 0.225
    for v in bm.verts:
        x, y, z = v.co
        f = -y  # forward
        # cranium and face: narrower below the eyes, the jaw tapering to the chin
        sx, sy, sz = 0.076, 0.096, 0.112
        if z < 0:
            k = min(1.0, -z)
            sx *= 1 - 0.30 * k ** 1.4
            sy *= 1 - 0.12 * k
        p = Vector((x * sx, y * sy, z * sz))
        # the back of the skull fuller, the forehead flatter
        if f < 0:
            p.y += 0.008 * (-f) * max(0.0, z + 0.3)
        g = lambda cx, cz, wx, wz: math.exp(-(((x - cx) / wx) ** 2 + ((z - cz) / wz) ** 2))
        if f > 0.2:
            fw = (f - 0.2) / 0.8
            push = 0.0
            push += 0.010 * g(0, 0.30, 0.55, 0.10)                       # brow ridge
            push -= 0.011 * (g(0.36, 0.18, 0.17, 0.11) + g(-0.36, 0.18, 0.17, 0.11))  # eye sockets
            push += 0.007 * (g(0.55, -0.02, 0.18, 0.14) + g(-0.55, -0.02, 0.18, 0.14))  # cheekbones
            push += 0.026 * g(0, -0.10, 0.11, 0.22) * (1 if z < 0.2 else 0.5)  # nose
            push += 0.010 * g(0, -0.24, 0.10, 0.06)                       # nose tip
            push -= 0.004 * (g(0.12, -0.20, 0.06, 0.05) + g(-0.12, -0.20, 0.06, 0.05))  # nostrils
            push += 0.005 * g(0, -0.43, 0.30, 0.05)                       # upper lip
            push -= 0.003 * g(0, -0.49, 0.32, 0.018)                      # the line of the mouth
            push += 0.005 * g(0, -0.55, 0.26, 0.05)                       # lower lip
            push += 0.008 * g(0, -0.80, 0.24, 0.12)                       # chin
            p.y -= push * fw
        v.co = p
    # cropped hair and the skin: colours by height and side
    ob = from_bm(bm, "head")

    def col(co_w, _n):
        lo = mw_inv @ co_w
        x, y, z = lo
        f = -y / 0.096
        if z > 0.035 and f < 0.55 or z > 0.07:
            return C["hair"]
        if f > 0.6 and abs(z - 0.027) < 0.01 and 0.012 < abs(x) < 0.045:
            return C["hair"]  # eyebrows
        if f > 0.7 and -0.062 < z < -0.050 and abs(x) < 0.022:
            return C["skin_dark"]  # lips
        return C["skin"]

    m4 = Matrix.Translation(pos["neck_top"] + rw["neck_top"] @ Vector((0, -0.012, 0.085))) @ rw["neck_top"].to_4x4()
    mw_inv = Matrix.Identity(4)
    paint(ob, None, col)
    place(ob, m4)
    parts = [ob]
    # eyes: white with a dark iris, set into the sockets
    for sx in (1, -1):
        e = prim("sphere", C["sclera"], (sx * 0.031, -0.071, 0.017), (0.024, 0.02, 0.016), u=12, v=8)
        place(e, m4)
        ir = prim("sphere", C["iris"], (sx * 0.031, -0.0805, 0.017), (0.011, 0.004, 0.011), u=10, v=6)
        place(ir, m4)
        # ears: a curved shell with a rim, at the level between brow and nose
        ear = prim("sphere", C["skin"], (sx * 0.078, 0.004, -0.005), (0.012, 0.03, 0.058), u=12, v=8)
        place(ear, m4)
        rim = prim("torus", C["skin"], (sx * 0.082, 0.004, -0.004), (1, 0.55, 1.0), rot(0, 90, 0), R=0.024, r=0.005, us=14, vs=6)
        place(rim, m4)
        parts += [e, ir, ear, rim]
    return parts, m4


def cap(m4):
    """The peaked cap: band, crown, red piping round the crown and the top of the band, a black visor, chin strap, cockade."""
    parts = []
    T = m4 @ Matrix.Translation((0, 0.004, 0.052)) @ rot(-6, 0, 0).to_4x4()  # (worn level, a little back)
    band = prim("cyl", C["cap"], (0, 0, 0.0), (0.162, 0.20, 0.042), seg=28)
    crown = prim("cyl", C["cap"], (0, -0.004, 0.038), (0.188, 0.228, 0.034), seg=28, r1=0.47, r2=0.5)
    top = prim("cyl", C["cap"], (0, -0.004, 0.056), (0.19, 0.23, 0.006), seg=28)
    p1 = prim("torus", C["piping"], (0, 0, 0.021), (0.162 / 0.162, 0.20 / 0.162, 1), R=0.081, r=0.0028, us=32, vs=5)
    p2 = prim("torus", C["piping"], (0, -0.004, 0.058), (1, 0.23 / 0.19, 1), R=0.095, r=0.003, us=32, vs=5)
    parts += [band, crown, top, p1, p2]
    # the visor: a curved half-disc, angled down
    bm = bmesh.new()
    rows = []
    for i in range(9):
        a = math.pi * (0.08 + 0.84 * i / 8)
        row = []
        for k in range(4):
            r = 0.075 + 0.045 * k / 3
            x, y = math.cos(a) * 0.081 * r / 0.075, -math.sin(a) * 0.10 * r / 0.075
            row.append(bm.verts.new((x, y, -0.02 - 0.12 * (r - 0.075) * 4 - 0.004 * math.sin(a))))
        rows.append(row)
    for i in range(8):
        for k in range(3):
            bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
    sol = bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.004)
    parts.append(from_bm(bm, "visor", C["visor"]))
    strap = prim("torus", C["visor"], (0, -0.006, -0.012), (1, 1.2, 0.25), R=0.083, r=0.0025, us=24, vs=4)
    parts.append(strap)
    # the five-colour cockade (red, yellow, blue, white, black rings from the outside in)
    for i, c in enumerate(("red", "yellow", "blue", "white", "black")):
        d = rod(C[c], (0, -0.1005 - 0.0007 * i, 0.002), (0, -0.1012 - 0.0007 * i, 0.002), 0.024 - 0.0045 * i, seg=16)
        parts.append(d)
    for p in parts:
        place(p, T)
    return parts


def torso_kit(pos, rw, J):
    """Collar, buttons, shoulder straps, cuffs; the belt with buckle, cartridge pouches, bayonet frog, water bottle, bread bag."""
    parts = []
    R = rw["chest"]
    up = pos["upchest"]
    # stand collar
    nb = pos["neck"] + rw["neck"] @ Vector((0, 0, -0.012))
    col = prim("cyl", C["tunic"], (0, 0, 0), (0.122, 0.128, 0.04), seg=20, r1=0.5, r2=0.47)
    parts.append(place(col, Matrix.Translation(nb) @ rw["neck"].to_4x4()))
    # brass buttons down the front (five), and the tunic's front edge
    for i in range(5):
        t = i / 4
        p = pos["upchest"].lerp(pos["waist"], t) + R @ Vector((0, -0.0, 0))
        front = rw["chest"] @ Vector((0, -1, 0))
        depth = 0.1 * (1 - t) + 0.108 * t + 0.008
        b = prim("sphere", C["brass"], (0, 0, 0), (0.014, 0.008, 0.014), u=10, v=6)
        parts.append(place(b, Matrix.Translation(p + front * depth) @ rw["chest"].to_4x4()))
    # shoulder straps
    for s, sx in (("L", 1), ("R", -1)):
        a, b = pos[f"clav_{s}"], pos[f"shoulder_{s}"]
        mid = (a + b) / 2 + rw["upchest"] @ Vector((0, 0, 0.034))
        st = prim("cube", C["tunic"], (0, 0, 0), (0.115, 0.045, 0.008), bevel=0.003)
        parts.append(place(st, Matrix.Translation(mid) @ frame_at(mid, rw["upchest"] @ Vector((0, -1, 0))).to_4x4() @ rot(0, 0, 0).to_4x4()))
        # cuffs: a turned band at the end of each sleeve
        cf = prim("cyl", C["tunic"], (0, 0, 0), (0.088, 0.084, 0.03), seg=16)
        parts.append(place(cf, Matrix.Translation(pos[f"cuff_{s}"] + rw[f"cuff_{s}"] @ Vector((0, 0, 0.012))) @ rw[f"cuff_{s}"].to_4x4()))
    # the belt
    W = Matrix.Translation(pos["waist"] + rw["waist"] @ Vector((0, 0, -0.03))) @ rw["waist"].to_4x4()
    belt = prim("torus", C["leather"], (0, 0, 0), (1.0, 0.108 / 0.152, 2.4), R=0.152, r=0.012, us=40, vs=6)
    parts.append(place(belt, W))
    buckle = prim("cube", C["brass"], (0, -0.112, 0), (0.05, 0.012, 0.042), bevel=0.003)
    parts.append(place(buckle, W))
    # cartridge pouches: three a side, lids buttoned down
    for sx in (1, -1):
        for k in range(3):
            x = sx * (0.045 + 0.04 * k)
            ang = math.atan2(x, 0.11)
            y = -0.112 * math.cos(ang) - 0.012
            pch = prim("cube", C["leather"], (x, y, -0.012), (0.036, 0.032, 0.058), bevel=0.004)
            lid = prim("cube", C["leather"], (x, y - 0.002, 0.012), (0.04, 0.036, 0.014), bevel=0.003)
            stud = prim("sphere", C["brass"], (x, y - 0.019, 0.004), (0.006, 0.004, 0.006), u=8, v=4)
            for o in (pch, lid, stud):
                o.data.transform(Matrix.Rotation(-ang * 0.6, 4, 'Z'))
                parts.append(place(o, W))
    # bayonet frog and scabbard on the left hip, water bottle and bread bag on the right
    frog = prim("cube", C["leather"], (0.16, 0.02, -0.07), (0.03, 0.03, 0.09), bevel=0.004)
    scab = prim("cyl", C["leather"], (0.165, 0.06, -0.26), (0.03, 0.016, 0.42), rot(14, 0, 0), seg=10)
    tip = prim("sphere", C["steel"], (0.165, 0.11, -0.46), (0.03, 0.018, 0.03), u=8, v=6)
    bottle = prim("cyl", C["tin"], (-0.16, 0.02, -0.13), (0.11, 0.05, 0.15), rot(0, 0, 10), seg=18)
    stopper = prim("cyl", C["wood"], (-0.16, 0.02, -0.04), (0.02, 0.02, 0.03), seg=8)
    bag = prim("cube", C["canvas"], (-0.10, 0.10, -0.12), (0.18, 0.06, 0.15), bevel=0.012, segs=2)
    flap = prim("cube", C["canvas"], (-0.10, 0.07, -0.07), (0.18, 0.01, 0.07), bevel=0.004)
    for o in (frog, scab, tip, bottle, stopper, bag, flap):
        parts.append(place(o, W))
    # the blanket roll, over the left shoulder and under the right arm, with two ties
    c = (pos["chest"] + pos["upchest"]) / 2
    Rb = rw["chest"] @ rot(0, -38, 0)
    roll = prim("torus", C["blanket"], (0, 0, 0), (1.0, 0.70, 1.0), R=0.205, r=0.036, us=36, vs=10)
    parts.append(place(roll, Matrix.Translation(c + rw["chest"] @ Vector((0, 0.012, 0.0))) @ Rb.to_4x4()))
    for a in (0.6, 2.5):
        tie = prim("torus", C["leather"], (0.205 * math.cos(a), 0.205 * 0.70 * math.sin(a), 0), (1, 1, 1), rot(90, 0, math.degrees(a) + 90), R=0.039, r=0.004, us=12, vs=4)
        parts.append(place(tie, Matrix.Translation(c + rw["chest"] @ Vector((0, 0.012, 0.0))) @ Rb.to_4x4()))
    return parts


def puttees(pos, rw):
    """Long puttees: a cloth band wound up the leg from the ankle to below the knee, each turn overlapping the last."""
    parts = []
    for s in ("L", "R"):
        a, k = pos[f"ankle_{s}"], pos[f"knee_{s}"] + rw[f"knee_{s}"] @ Vector((0, 0, -0.03))
        axis = (k - a)
        L = axis.length
        R = frame_at(a, axis, rw[f"ankle_{s}"] @ Vector((0, -1, 0)))
        # (a frame with +Y along the shin)
        turns, steps = 9, 9 * 14
        bm = bmesh.new()
        prev = None
        for i in range(steps + 1):
            t = i / steps
            ang = 2 * math.pi * turns * t
            h = t * L
            calf = 0.058 * math.exp(-((t - 0.62) / 0.33) ** 2)
            r = 0.041 + 0.016 * t + calf * 0.32
            dirv = Vector((math.cos(ang) * r, 0, math.sin(ang) * r * 1.04))
            p0 = Vector((dirv.x, h - 0.012, dirv.z))
            p1 = Vector((dirv.x * 1.04, h + 0.02, dirv.z * 1.04))
            v0, v1 = bm.verts.new(p0), bm.verts.new(p1)
            if prev:
                bm.faces.new((prev[0], v0, v1, prev[1]))
            prev = (v0, v1)
        bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.002)
        ob = from_bm(bm, "puttee", C["puttee"])
        parts.append(place(ob, Matrix.Translation(a) @ R.to_4x4()))
        # the shoe's sole and heel
        heel, ball, toe = pos[f"heel_{s}"], pos[f"ball_{s}"], pos[f"toe_{s}"]
        fwd = (toe - heel)
        mid = (heel + toe) / 2
        Rf = frame_at(mid, fwd)
        sole = prim("cube", C["shoe"], (0, 0, 0), (0.09, fwd.length + 0.06, 0.016), bevel=0.006)
        parts.append(place(sole, Matrix.Translation(mid + Vector((0, 0, -0.028))) @ Rf.to_4x4()))
    return parts


# ---- the rifle --------------------------------------------------------------------------------------------------------
def rifle(bayonet=False, sling_slack=0.06):
    """The Hanyang 88 in its own frame: butt at the origin, muzzle along +Y (1.25 m), the sights up (+Z). Returns the
    parts and the points where the hands hold it (wrist of the stock, forend)."""
    parts = []
    # the stock: sections (y, height, width, z of centre) from the butt plate to the forend tip
    prof = [(0.0, 0.118, 0.040, -0.035), (0.04, 0.115, 0.042, -0.034), (0.14, 0.098, 0.040, -0.026), (0.24, 0.072, 0.036, -0.016),
            (0.30, 0.042, 0.030, -0.006), (0.34, 0.038, 0.030, -0.006), (0.37, 0.05, 0.034, -0.012), (0.44, 0.044, 0.036, -0.012),
            (0.58, 0.040, 0.036, -0.010), (0.80, 0.036, 0.032, -0.008), (0.95, 0.032, 0.028, -0.006)]
    bm = bmesh.new()
    rings = []
    seg = 12
    for y, h, w, zc in prof:
        ring = []
        for k in range(seg):
            a = 2 * math.pi * k / seg
            # a rounded rectangle section
            cx, cz = math.cos(a), math.sin(a)
            sx = math.copysign(abs(cx) ** 0.6, cx)
            sz = math.copysign(abs(cz) ** 0.6, cz)
            ring.append(bm.verts.new((sx * w / 2, y, zc + sz * h / 2)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(seg):
            bm.faces.new((rings[i][k], rings[i + 1][k], rings[i + 1][(k + 1) % seg], rings[i][(k + 1) % seg]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    parts.append(from_bm(bm, "stock", C["wood"]))
    # butt plate, receiver, bolt with its straight handle, the protruding magazine, trigger and guard
    parts.append(prim("cube", C["steel"], (0, -0.003, -0.035), (0.042, 0.006, 0.12)))
    parts.append(rod(C["steel"], (0, 0.335, 0.018), (0, 0.51, 0.018), 0.034, seg=14))      # receiver
    parts.append(rod(C["steel"], (0, 0.31, 0.034), (0, 0.42, 0.034), 0.02, seg=10))        # bolt
    parts.append(rod(C["steel"], (0, 0.35, 0.034), (-0.055, 0.35, 0.034), 0.008, seg=8))   # its straight handle
    parts.append(prim("sphere", C["steel"], (-0.06, 0.35, 0.034), (0.018, 0.018, 0.018), u=10, v=6))
    parts.append(prim("cube", C["steel"], (0, 0.43, -0.04), (0.032, 0.075, 0.06), bevel=0.004))
    parts.append(prim("torus", C["steel"], (0, 0.375, -0.04), (1, 1.4, 1), rot(0, 90, 0), R=0.022, r=0.003, us=16, vs=4))
    parts.append(prim("cube", C["steel"], (0, 0.37, -0.03), (0.004, 0.006, 0.03)))
    # the barrel (no jacket on the Hanyang), two bands, the front and rear sights, the cleaning rod
    parts.append(rod(C["steel"], (0, 0.51, 0.018), (0, 1.25, 0.018), 0.024, seg=14, taper=0.72))
    for y in (0.62, 0.86):
        parts.append(rod(C["steel"], (0, y - 0.007, 0.006), (0, y + 0.007, 0.006), 0.046, seg=14, d2=0.05))
    parts.append(prim("cube", C["steel"], (0, 1.235, 0.031), (0.004, 0.012, 0.012)))
    parts.append(prim("cube", C["steel"], (0, 0.58, 0.031), (0.024, 0.06, 0.012), bevel=0.002))
    parts.append(rod(C["steel"], (0, 0.60, -0.012), (0, 1.22, -0.012), 0.006, seg=6))          # cleaning rod
    # the sling: from the front band to the butt, hanging a little
    pts = [Vector((0.026, 0.86, -0.02)), Vector((0.03, 0.62, -0.02 - sling_slack)), Vector((0.03, 0.40, -0.03 - sling_slack * 1.3)),
           Vector((0.03, 0.18, -0.06 - sling_slack * 0.6)), Vector((0.026, 0.10, -0.085))]
    parts.append(tube(pts, [(0.003, 0.016)] * len(pts), C["leather"], seg=6, name="sling"))
    if bayonet:
        # the long Hanyang bayonet: crossguard, grip, blade
        parts.append(prim("cube", C["steel"], (0, 1.225, 0.0), (0.012, 0.012, 0.05)))
        parts.append(prim("cube", C["wood"], (0, 1.17, -0.02), (0.016, 0.11, 0.024), bevel=0.003))
        bm = bmesh.new()
        L = 0.52
        v = [bm.verts.new(c) for c in [(0, 1.23, -0.012), (0.004, 1.23, -0.03), (0, 1.23, -0.044), (-0.004, 1.23, -0.03),
                                       (0, 1.23 + L, -0.016)]]
        bm.faces.new((v[0], v[1], v[4]))
        bm.faces.new((v[1], v[2], v[4]))
        bm.faces.new((v[2], v[3], v[4]))
        bm.faces.new((v[3], v[0], v[4]))
        bm.faces.new((v[3], v[2], v[1], v[0]))
        parts.append(from_bm(bm, "blade", C["blade"]))
    grips = {"wrist": Vector((0, 0.33, -0.01)), "fore": Vector((0, 0.66, -0.012)), "muzzle": Vector((0, 1.15, 0.0))}
    return parts, grips


def mount(parts, grips, at, toward, up=Vector((0, 0, 1)), key="wrist"):
    """Put the rifle so that grip `key` is at `at`, the barrel pointing along `toward`, the sights as near `up` as possible."""
    R = frame_at(at, toward, up)
    M = Matrix.Translation(at - R @ grips[key]) @ R.to_4x4()
    for p in parts:
        place(p, M)
    return {k: M @ v for k, v in grips.items()}


# ---- poses ------------------------------------------------------------------------------------------------------------
# Joint rotations in degrees (x, y, z) in each joint's parent frame. For a limb that hangs down (arms, legs, fingers) a
# negative x swings it forward (hip and shoulder flexion, elbow flexion, finger curl), a positive x back (knee flexion);
# y swings it sideways (negative: towards +X, the left); z twists. For the spine (pointing up) a positive x leans forward.
# The arms are not posed by angles but reach for what they hold (two-bone IK, see arm_ik).
def curled(side, amount=1.0):
    d = {}
    for f in range(4):
        d[f"f{f}a_{side}"] = (-50 * amount, 0, 0)
        d[f"f{f}b_{side}"] = (-75 * amount, 0, 0)
        d[f"f{f}c_{side}"] = (-60 * amount, 0, 0)
        d[f"f{f}d_{side}"] = (-35 * amount, 0, 0)
    d[f"th1_{side}"] = (-25 * amount, 0, 0)
    d[f"th2_{side}"] = (-30 * amount, 0, 0)
    d[f"th3_{side}"] = (-20 * amount, 0, 0)
    return d


POSES = {
    # advancing, the rifle at the port across the chest: left foot forward, weight coming onto it
    "port": {**curled("L"), **curled("R"), "pelvis": (0, 0, 6), "waist": (4, 0, -3), "chest": (3, 0, -4), "neck": (-4, 0, 5),
             "hip_L": (-24, -2, 0), "knee_L": (10, 0, 0), "ankle_L": (6, 0, 0),
             "hip_R": (14, 2, 0), "knee_R": (24, 0, 0), "ankle_R": (-8, 0, 0), "ball_R": (-26, 0, 0)},
    # kneeling and aiming: right knee and toes on the ground, left foot flat, the rifle in the right shoulder
    "aim": {**curled("L", 0.85), **curled("R", 0.8), "pelvis": (0, 0, 28), "waist": (8, 0, -10), "chest": (6, 0, -14),
            "neck": (14, 0, -8), "neck_top": (8, 8, -6),
            "hip_L": (-82, -4, 0), "knee_L": (84, 0, 0), "ankle_L": (-2, 0, 0),
            "hip_R": (4, 6, 0), "knee_R": (86, 0, 0), "ankle_R": (58, 0, 0), "ball_R": (-62, 0, 0)},
    # the colour bearer: standing, both hands on the pole, his rifle slung across his back
    "colours": {**curled("L"), **curled("R"), "pelvis": (0, 0, -8), "chest": (-3, 0, 4), "neck": (-5, 0, 0),
                "hip_L": (-5, -3, 0), "knee_L": (4, 0, 0), "ankle_L": (1, 0, 0), "hip_R": (3, 3, 0), "knee_R": (2, 0, 0), "ankle_R": (-5, 0, 0)},
    # at the order, standing easy: the rifle grounded by the right foot, the right hand round the upper band; the left
    # arm hanging, the hand half closed
    "order": {**curled("R", 0.9), **curled("L", 0.35), "pelvis": (0, 0, -4), "neck": (-3, 0, -6),
              "hip_L": (-2, -5, 0), "knee_L": (3, 0, 0), "ankle_L": (-1, 0, 0), "hip_R": (0, 4, 0), "knee_R": (1, 0, 0), "ankle_R": (-1, 0, 0),
              "shoulder_L": (-4, -6, 0), "elbow_L": (-12, 0, 0)},
}


def descendants(J, root):
    out = {root}
    for n, p, *_ in J:
        if p in out:
            out.add(n)
    return out


def refk(J, pose, pos, rw, root):
    """Recompute everything below `root` from its (already set) position and orientation."""
    below = descendants(J, root) - {root}
    for n, p, off, *_ in J:
        if n in below:
            pos[n] = pos[p] + rw[p] @ off
            rw[n] = rw[p] @ rot(*pose.get(n, (0, 0, 0)))


def basis(zdir, xhint):
    """A rotation whose +Z is zdir and +X as near xhint as possible."""
    z = zdir.normalized()
    x = xhint - z * xhint.dot(z)
    if x.length < 1e-6:
        x = Vector((1, 0, 0)) - z * z.x
    x.normalize()
    y = z.cross(x)
    return Matrix((x, y, z)).transposed()


def arm_ik(J, pose, pos, rw, side, grip, axis, pole):
    """Close the hand of `side` round a shaft at `grip` running along `axis`: the hand's frame wraps it (the fingers curl
    round it, the palm against it), the wrist is placed accordingly, and shoulder and elbow are solved as a two-bone
    chain with the elbow towards `pole`."""
    off = {n: o for n, p, o, *_ in J}
    S = pos[f"shoulder_{side}"]
    L1 = off[f"elbow_{side}"].length
    L2 = off[f"cuff_{side}"].length + off[f"wrist_{side}"].length
    a = axis.normalized()
    # the fingers point (before they curl) away from the shoulder, square to the shaft
    f = grip - S
    f = (f - a * f.dot(a)).normalized()
    best = None
    for sgn in (1, -1):
        X = a * sgn
        Z = -f
        Y = Z.cross(X)
        Rh = Matrix((X, Y, Z)).transposed()
        # (the knuckles about 10 cm from the wrist, the shaft 3 cm off the palm, on the side the fingers curl to: −Y)
        W = grip + Y * 0.03 + Z * 0.10
        score = (W - S).length
        if best is None or score < best[0]:
            best = (score, Rh, W)
    _, Rh, W = best
    d = (W - S).length
    d = min(d, L1 + L2 - 1e-4)
    dirv = (W - S).normalized()
    t = (L1 * L1 - L2 * L2 + d * d) / (2 * d)
    h = math.sqrt(max(0.0, L1 * L1 - t * t))
    n = pole - dirv * pole.dot(dirv)
    n = n.normalized() if n.length > 1e-6 else Vector((0, 0, -1))
    E = S + dirv * t + n * h
    W = S + dirv * d
    rw[f"shoulder_{side}"] = basis(-(E - S), n.cross(E - S))
    pos[f"elbow_{side}"] = E
    rw[f"elbow_{side}"] = basis(-(W - E), n.cross(W - E))
    pos[f"cuff_{side}"] = E + rw[f"elbow_{side}"] @ off[f"cuff_{side}"]
    rw[f"cuff_{side}"] = rw[f"elbow_{side}"]
    pos[f"wrist_{side}"] = W
    rw[f"wrist_{side}"] = Rh
    refk(J, pose, pos, rw, f"wrist_{side}")


def flag(at, top, rgb_rows, width=0.92, height=0.62, waves=1.6, nx=28, ny=15):
    """The five-colour flag of 1912 on its pole: a pole from `at` to `top` with a finial, the cloth flying out to +X with a
    gentle wave (horizontal stripes: red, yellow, blue, white, black)."""
    pole = rod(C["wood"], at, top, 0.032, seg=10)
    pole.name = "flagpole"
    parts = [pole]
    axis = (top - at).normalized()
    parts.append(prim("sphere", C["brass"], tuple(top + axis * 0.03), (0.05, 0.05, 0.07), u=12, v=8))
    out = Vector((1, 0, 0.0))
    out = (out - axis * out.dot(axis)).normalized()
    side = axis.cross(out)
    bm = bmesh.new()
    grid = []
    for i in range(nx + 1):
        u = i / nx
        col = []
        for k in range(ny + 1):
            v = k / ny
            wave = 0.05 * math.sin(u * waves * 2 * math.pi + v * 0.6) * u ** 0.8
            sag = -0.06 * u * u
            p = top - axis * (0.04 + v * height) + out * (u * width) + side * wave + axis * sag
            col.append(bm.verts.new(p))
        grid.append(col)
    faces = []
    for i in range(nx):
        for k in range(ny):
            fc = bm.faces.new((grid[i][k], grid[i + 1][k], grid[i + 1][k + 1], grid[i][k + 1]))
            faces.append((fc, k))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.006)
    ob = from_bm(bm, "flag")
    rows = rgb_rows
    # each face its stripe (by its centre): crisp stripes, at any resolution
    me = ob.data
    attr = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for poly in me.polygons:
        v = (top - poly.center).dot(axis) - 0.04
        c = C[rows[max(0, min(len(rows) - 1, int(v / height * len(rows))))]]
        for li in poly.loop_indices:
            attr.data[li].color = (c[0], c[1], c[2], 1.0)
    me.color_attributes.active_color = attr
    # (what is needed to make it again at another resolution)
    ob["flag_at"], ob["flag_top"], ob["flag_rows"] = list(at), list(top), list(rgb_rows)
    parts.append(ob)
    return parts


def soldier(pose_name, subdiv=2, head_res=24, at=Vector((0, 0, 0)), turn=0.0, bayonet=False):
    """Build one soldier in a pose, standing at `at` facing −Y turned by `turn` (radians); returns his parts (separate)."""
    J = skeleton()
    pose = POSES[pose_name]
    pos, rw = solve(J, pose)
    R = rw["chest"]
    Rp = rw["pelvis"]
    fwd = R @ Vector((0, -1, 0))
    left_pole = R @ Vector((0.6, 0.5, -1.0))
    right_pole = R @ Vector((-0.6, 0.5, -1.0))
    props = []
    rp, grips = rifle(bayonet=bayonet)
    if pose_name == "port":
        wrist_at = pos["pelvis"] + R @ Vector((-0.07, -0.20, 0.13))
        toward = (pos["upchest"] + R @ Vector((0.16, -0.20, 0.10))) - wrist_at
        g = mount(rp, grips, wrist_at, toward, up=fwd)
        arm_ik(J, pose, pos, rw, "R", g["wrist"], toward, right_pole)
        arm_ik(J, pose, pos, rw, "L", g["fore"], toward, left_pole)
    elif pose_name == "aim":
        butt = pos["clav_R"] + R @ Vector((0.0, -0.07, -0.03))
        aim = Rp @ Vector((0, -1, 0))
        aim = (Matrix.Rotation(math.radians(-22), 3, 'Z') @ aim)
        aim.z = -0.03
        g = mount(rp, grips, butt, aim, up=Vector((0, 0, 1)), key="wrist")
        # (mounted by its wrist at the shoulder: slide it forward so that the butt plate sits in the shoulder)
        shift = aim.normalized() * 0.31
        for p in rp:
            place(p, Matrix.Translation(shift))
        g = {k: v + shift for k, v in g.items()}
        arm_ik(J, pose, pos, rw, "R", g["wrist"], aim, right_pole + Vector((0, 0, 0.4)))
        arm_ik(J, pose, pos, rw, "L", g["fore"], aim, left_pole)
    elif pose_name == "order":
        foot = pos["ball_R"] + Rp @ Vector((-0.11, 0.04, 0.0))
        foot.z = min(pos[f"heel_R"].z, pos["toe_R"].z) - 0.03
        up = Vector((0, 0, 1)) + Rp @ Vector((0.03, 0.05, 0))
        g = mount(rp, grips, foot, up, up=Rp @ Vector((0, -1, 0)), key="wrist")
        # (mounted by its wrist at the foot: lift it by the wrist's distance from the butt, so the butt is on the ground)
        shift = up.normalized() * 0.33 + Vector((0, 0, 0.035))
        for p in rp:
            place(p, Matrix.Translation(shift))
        g = {k: v + shift for k, v in g.items()}
        band = g["wrist"] + (g["muzzle"] - g["wrist"]) * ((0.86 - 0.33) / (1.15 - 0.33))
        arm_ik(J, pose, pos, rw, "R", band, up, right_pole)
    else:  # the colours: the flag in both hands, the rifle slung across the back
        base = pos["pelvis"] + Rp @ Vector((-0.02, -0.30, 0.0))
        base.z = min(pos["heel_R"].z, pos["toe_R"].z) - 0.03
        top = base + Vector((0.0, -0.18, 2.35))
        props += flag(base, top, ["red", "yellow", "blue", "white", "black"])
        axis = (top - base).normalized()
        h_lo, h_hi = 0.98, 1.34
        g_r = base + axis * ((h_lo - base.z) / axis.z)
        g_l = base + axis * ((h_hi - base.z) / axis.z)
        arm_ik(J, pose, pos, rw, "R", g_r, axis, right_pole)
        arm_ik(J, pose, pos, rw, "L", g_l, axis, left_pole)
        back = pos["chest"] + R @ Vector((-0.02, 0.16, -0.08))
        mount(rp, grips, back, R @ Vector((0.32, 0.06, 1.0)), up=R @ Vector((0, 1, 0)))
    parts = [body(J, pos, subdiv)]
    hp, hm = head(pos, rw, head_res)
    parts += hp
    parts += cap(hm)
    parts += torso_kit(pos, rw, J)
    parts += puttees(pos, rw)
    parts += rp + props
    # stand him on the ground (the kneeling man on his knee and toes), turned and placed
    feet = [pos[k].z for k in pos if k.startswith(("heel", "ball", "toe", "knee"))]
    dz = -min(feet) + (0.045 if pose_name != "aim" else 0.05)
    M = Matrix.Translation(at) @ Matrix.Rotation(turn, 4, 'Z') @ Matrix.Translation((0, 0, dz))
    for p in parts:
        place(p, M)
    return parts, pos, rw


def join(parts, name):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = ob.data.name = name
    return ob


if __name__ == "__main__":
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    s, _, _ = soldier("port")
    ob = join(s, "soldier")
    print("TRIS", sum(len(p.vertices) - 2 for p in ob.data.polygons))
