# The 3D pilot: a stand of four Beiyang infantrymen of February 1912 — advancing at the port, kneeling to aim with the
# bayonet fixed, the colour bearer with the five-colour flag, and a man at the order — on a base of trodden earth, grass
# and stones. Each man is a real human body (MakeHuman's CC0 base mesh through MPFB, posed on its 163-bone rig) in the
# winter uniform with his kit, built by mh_soldier.py; see docs/battle-plans/README.md ("3D pilot") for the research.
#
# Exported with four levels of detail, each a single mesh with vertex colours (one draw call per level as a three.js
# InstancedMesh): "stand_lod1", "stand_lod2" and "stand_lod3" in <out.glb> (each part decimated on its own, the small
# ones left out further away: down to about 1,500 triangles), and "stand_lod0", the full detail (about 190,000), in
# <out>_lod0.glb, which the game loads only when the camera comes close. Compress both afterwards with gltfpack (see the
# README); the game loads them with the meshopt decoder.
#
#   /Applications/Blender.app/Contents/MacOS/Blender --background --python tools/blender/infantry_stand.py -- <out.glb> [preview-dir]
#
# (Not --factory-startup: MPFB must be loaded from the user's extensions.)
import importlib.util
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

_here = os.path.dirname(os.path.abspath(__file__))


def _load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(_here, name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


MH = _load("mh_soldier")
B = MH.B
C = B.C

EARTH = (0.20, 0.15, 0.09)
EARTH_DARK = (0.13, 0.095, 0.06)
GRASS = [(0.16, 0.20, 0.07), (0.20, 0.22, 0.08), (0.24, 0.22, 0.10), (0.13, 0.16, 0.06)]  # winter grass, half dead
STONE = [(0.30, 0.29, 0.27), (0.24, 0.23, 0.22), (0.36, 0.34, 0.31)]

# the four men: pose, place on the base (m), facing (degrees from −Y), bayonet
MEN = [("port", (-0.95, 0.25), 6, False), ("aim", (-0.25, -0.30), -4, True), ("colours", (0.42, 0.28), 4, False), ("order", (1.0, -0.12), -8, False)]
# levels of detail: fraction of LOD0's triangles kept
LODS = [1.0, 0.17, 0.035, 0.0075]


def base(rng):
    """A base of trodden earth, bevelled, with tufts of winter grass and a few stones."""
    parts = []
    W, D, H = 2.9, 1.6, 0.10
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(W, D, H), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, 0, -H / 2), verts=bm.verts)
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.03, segments=3, affect='EDGES', profile=0.6)
    top = [f for f in bm.faces if f.normal.z > 0.9]
    bmesh.ops.subdivide_edges(bm, edges=list({e for f in top for e in f.edges}), cuts=18, use_grid_fill=True)
    # a gently uneven top
    for v in bm.verts:
        if v.co.z > -0.005:
            v.co.z += 0.008 * math.sin(v.co.x * 5.1) * math.cos(v.co.y * 6.3) + 0.004 * math.sin(v.co.x * 13 + v.co.y * 9)
    ob = B.from_bm(bm, "base")

    def earth(co, _n):
        k = 0.5 + 0.5 * math.sin(co.x * 9.0 + co.y * 7.0) * math.cos(co.y * 11.0)
        return tuple(a + (b - a) * k for a, b in zip(EARTH, EARTH_DARK)) if co.z > -0.02 else EARTH_DARK

    B.paint(ob, None, earth)
    parts.append(ob)
    # tufts: clusters of thin blades
    bm = bmesh.new()
    cols = []
    for _ in range(150):
        cx, cy = rng.uniform(-W / 2 + 0.08, W / 2 - 0.08), rng.uniform(-D / 2 + 0.08, D / 2 - 0.08)
        col = rng.choice(GRASS)
        for _ in range(rng.randint(5, 9)):
            a = rng.uniform(0, 2 * math.pi)
            h = rng.uniform(0.035, 0.09)
            lean = rng.uniform(0.1, 0.45)
            bx, by = cx + rng.uniform(-0.02, 0.02), cy + rng.uniform(-0.02, 0.02)
            w = 0.004
            v1 = bm.verts.new((bx - w * math.sin(a), by + w * math.cos(a), 0.0))
            v2 = bm.verts.new((bx + w * math.sin(a), by - w * math.cos(a), 0.0))
            v3 = bm.verts.new((bx + math.cos(a) * h * lean, by + math.sin(a) * h * lean, h))
            bm.faces.new((v1, v2, v3))
            cols.append(col)
    gr = B.from_bm(bm, "grass")
    attr = gr.data.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for poly, col in zip(gr.data.polygons, cols):
        for li in poly.loop_indices:
            attr.data[li].color = (col[0], col[1], col[2], 1.0)
    gr.data.color_attributes.active_color = attr
    parts.append(gr)
    for _ in range(14):
        st = B.prim("sphere", rng.choice(STONE), (rng.uniform(-W / 2 + 0.1, W / 2 - 0.1), rng.uniform(-D / 2 + 0.1, D / 2 - 0.1), 0.004),
                    (rng.uniform(0.03, 0.08), rng.uniform(0.025, 0.06), rng.uniform(0.015, 0.035)), u=8, v=6)
        parts.append(st)
    return parts


# what each kind of part becomes at each level of detail after the first: the fraction of its triangles kept (0: left out)
KEEP = {
    #            LOD1   LOD2   LOD3
    "body":     (0.12, 0.030, 0.0075),
    "boot":     (0.25, 0.08, 0.0),
    "cap":      (0.30, 0.10, 0.04),
    "visor":    (0.40, 0.25, 0.0),
    "blanket":  (0.25, 0.08, 0.0),
    "flag":     (0.30, 0.10, 0.05),
    "flagpole": (1.0, 1.0, 0.6),
    "rifle":    (0.40, 0.25, 0.0),
    "kit":      (0.30, 0.12, 0.0),
    "puttee":   (0.0, 0.0, 0.0),    # (the ribbon close up only: further out the leg itself, painted in spiral bands, carries them)
    "piping":   (0.40, 0.0, 0.0),
    "small":    (0.60, 0.0, 0.0),
    "base":     (0.25, 0.04, 0.01),
    "grass":    (0.30, 0.0, 0.0),
    "stone":    (0.50, 0.0, 0.0),
}


def kind(ob):
    n = ob.name
    if n.startswith("soldier_body"):
        return "body"
    for k in ("boot", "visor", "blanket", "flagpole", "flag", "base", "grass", "puttee", "piping"):
        if n.startswith(k):
            return k
    if n.startswith(("cap",)):
        return "cap"
    if n.startswith(("stock", "rod", "sling", "blade")):
        return "rifle"
    if n.startswith("sphere") and ob.dimensions.length > 0.06:
        return "stone"
    tri = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    return "small" if max(ob.dimensions) < 0.05 or tri < 40 else "kit"


def decimated(parts, k):
    """Copies of the parts for level of detail k (1–3): small things left out, each kept part decimated on its own."""
    out = []
    for p in parts:
        ratio = KEEP[kind(p)][k - 1]
        if ratio <= 0:
            continue
        if kind(p) == "flag" and "flag_at" in p and k >= 2:
            # the flag made again, coarser: a stripe to each row of faces
            made = B.flag(Vector(p["flag_at"]), Vector(p["flag_top"]), list(p["flag_rows"]), nx=6 if k == 2 else 3, ny=5)
            for o in made[:-1]:
                bpy.data.objects.remove(o, do_unlink=True)  # (the pole and finial are decimated from the originals)
            made[-1]["kind"] = "flag"
            for f in made[-1].data.polygons:
                f.use_smooth = True
            out.append(made[-1])
            continue
        ob = p.copy()
        ob.data = p.data.copy()
        ob["kind"] = kind(p)
        bpy.context.scene.collection.objects.link(ob)
        if ratio < 0.999:
            mod = ob.modifiers.new("decimate", 'DECIMATE')
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
            bpy.ops.object.select_all(action='DESELECT')
            ob.select_set(True)
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.modifier_apply(modifier="decimate")
        if len(ob.data.polygons):
            out.append(ob)
        else:
            bpy.data.objects.remove(ob, do_unlink=True)
    return out


def build():
    rng = random.Random(1912)
    for o in list(bpy.context.scene.collection.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    # (the names are the ones the game looks for: nothing else may hold them)
    for o in list(bpy.data.objects):
        if o.name.startswith("stand_lod"):
            bpy.data.objects.remove(o, do_unlink=True)
    for me in list(bpy.data.meshes):
        if me.name.startswith("stand_lod") and me.users == 0:
            bpy.data.meshes.remove(me)
    meshes = base(rng)
    for i, (pose, (x, y), turn, bay) in enumerate(MEN):
        # (four different men: height, build)
        parts = MH.soldier(pose, at=Vector((x, y, 0.0)), turn=math.radians(turn), bayonet=bay,
                           height=0.58 + 0.06 * ((i * 7) % 3) / 2, muscle=0.58 + 0.04 * (i % 2), weight=0.40 + 0.03 * ((i * 5) % 3) / 2)
        meshes += [p for p in parts if p.type == 'MESH']
    smooth = ("soldier_body", "boot", "puttee", "blanket", "cap", "flag", "base")
    for p in meshes:
        sm = p.name.startswith(smooth)
        for f in p.data.polygons:
            f.use_smooth = sm
    levels = [decimated(meshes, k) for k in (1, 2, 3)]
    if os.environ.get("STAND_DEBUG") or getattr(bpy.app, "_stand_debug", False):
        import collections
        for k, lv in enumerate([meshes] + levels):
            agg = collections.Counter()
            for o in lv:
                agg[kind(o) if k == 0 else o.get("kind", "?")] += sum(len(f.vertices) - 2 for f in o.data.polygons)
            print("LOD", k, sum(agg.values()), agg.most_common(8))
    lods = [B.join(meshes, "stand_lod0")] + [B.join(lv, f"stand_lod{k}") for k, lv in enumerate(levels, 1)]
    mat = bpy.data.materials.get("stand") or bpy.data.materials.new("stand")
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.85
    if not any(n.type == "VERTEX_COLOR" for n in mat.node_tree.nodes):
        vc = mat.node_tree.nodes.new("ShaderNodeVertexColor")
        vc.layer_name = "Col"
        mat.node_tree.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    for ob in lods:
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.to_mesh(ob.data)
        bm.free()
        ob.data.validate(clean_customdata=False)
        ob.data.materials.clear()
        ob.data.materials.append(mat)
        ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    return lods


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def export(lods, out):
    """Two files: <out> with levels 1–3 (always loaded), and <out>_lod0 with the full detail (loaded close up only)."""
    os.makedirs(os.path.dirname(out), exist_ok=True)
    full = out[:-4] + "_lod0.glb"
    for path, obs in ((out, lods[1:]), (full, lods[:1])):
        bpy.ops.object.select_all(action='DESELECT')
        for ob in obs:
            ob.select_set(True)
        bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True, export_apply=True, export_vertex_color='ACTIVE',
                                  export_materials='EXPORT', export_normals=True, export_draco_mesh_compression_enable=False)
    return full


def render(ob, path, others):
    for o in others:
        o.hide_render = o is not ob
    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_WORKBENCH'
    scn.display.shading.light = 'STUDIO'
    scn.display.shading.color_type = 'VERTEX'
    scn.display.shading.show_shadows = True
    scn.display.shading.show_cavity = True
    scn.render.resolution_x, scn.render.resolution_y = 1280, 720
    cam = bpy.data.objects.get("preview_cam")
    if cam is None:
        cam = bpy.data.objects.new("preview_cam", bpy.data.cameras.new("preview_cam"))
        scn.collection.objects.link(cam)
    cam.location = (3.3, -5.4, 2.5)
    cam.rotation_euler = (Vector((0.1, 0.1, 1.08)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 40
    scn.camera = cam
    scn.render.filepath = path
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(argv[0] if argv else "infantry_stand.glb")
    lods = build()
    print("TRIS", {o.name: tris(o) for o in lods})
    full = export(lods, out)
    print("GLB", out, os.path.getsize(out), "bytes;", full, os.path.getsize(full), "bytes")
    if len(argv) > 1:
        prev = os.path.abspath(argv[1])
        os.makedirs(prev, exist_ok=True)
        for ob in lods:
            render(ob, os.path.join(prev, f"blender-stand-{ob.name.split('_')[-1]}.png"), lods)
        print("PREVIEW", prev)
