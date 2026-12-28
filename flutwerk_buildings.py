# flutwerk_buildings.py — schöne Gebäude für Flutwerk, gebaut in Blender.
# Start:  blender --background --python flutwerk_buildings.py
# Ergebnis: flutwerk_buildings.glb + Bilder in blender_renders/
import bpy, math, random
from pathlib import Path
from mathutils import Vector

random.seed(7)
ROOT = Path(__file__).resolve().parent
OUT = ROOT / "blender_renders"
OUT.mkdir(exist_ok=True)

# ── leere Szene ──────────────────────────────────────────────────────────
try:
    bpy.ops.wm.read_factory_settings(use_empty=True)
except Exception:
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene

# ── Materialien ──────────────────────────────────────────────────────────
def _inp(bsdf, names, value):
    for n in names:
        if n in bsdf.inputs:
            bsdf.inputs[n].default_value = value
            return

def mat(name, base, rough=0.65, metallic=0.0, emissive=None, estr=0.0, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    _inp(bsdf, ["Base Color"], (*base, 1.0))
    _inp(bsdf, ["Roughness"], rough)
    _inp(bsdf, ["Metallic"], metallic)
    _inp(bsdf, ["Alpha"], alpha)
    if emissive:
        _inp(bsdf, ["Emission Color", "Emission"], (*emissive, 1.0))
        _inp(bsdf, ["Emission Strength"], estr)
    return m

M = {
    'ziegel':   mat("Ziegel",        (0.55, 0.24, 0.17), 0.85),
    'putz':     mat("Putz Creme",    (0.82, 0.76, 0.64), 0.8),
    'weiss':    mat("Modern Weiss",  (0.88, 0.89, 0.90), 0.55),
    'beton':    mat("Beton",         (0.55, 0.56, 0.57), 0.9),
    'beton_dk': mat("Beton Dunkel",  (0.30, 0.32, 0.34), 0.85),
    'schiefer': mat("Schiefer Dach", (0.16, 0.19, 0.23), 0.7),
    'ziegeldach': mat("Ziegeldach",  (0.48, 0.20, 0.14), 0.85),
    'kupfer':   mat("Kupfer Patina", (0.16, 0.42, 0.36), 0.4, 0.45),
    'gold':     mat("Gold",          (0.85, 0.58, 0.16), 0.25, 1.0),
    'metall':   mat("Metall Dunkel", (0.14, 0.17, 0.20), 0.35, 0.7),
    'stahl':    mat("Stahl",         (0.55, 0.58, 0.60), 0.3, 0.9),
    'glas':     mat("Glas Tag",      (0.16, 0.30, 0.40), 0.18, 0.55),
    'glas_dk':  mat("Glas Dunkel",   (0.07, 0.12, 0.18), 0.15, 0.6),
    'glas_an':  mat("Glas An",       (0.42, 0.26, 0.10), 0.4, 0.0, emissive=(1.0, 0.62, 0.26), estr=1.4),
    'licht_an': mat("Licht Warm",    (0.9, 0.75, 0.45), 0.5, 0.0, emissive=(1.0, 0.78, 0.42), estr=5.0),
    'warnrot':  mat("Warnrot",       (0.75, 0.08, 0.05), 0.4, 0.0, emissive=(1.0, 0.1, 0.05), estr=2.5),
    'gras':     mat("Rasen",         (0.30, 0.52, 0.26), 0.95),
    'asphalt':  mat("Asphalt",       (0.13, 0.14, 0.15), 0.95),
    'pflaster': mat("Pflaster",      (0.58, 0.58, 0.56), 0.9),
    'weiss_p':  mat("Fahrbahnweiss", (0.85, 0.85, 0.82), 0.8),
    'stamm':   mat("Stamm",          (0.32, 0.20, 0.12), 0.95),
    'blatt1':   mat("Blatt Hell",    (0.32, 0.55, 0.24), 0.9),
    'blatt2':   mat("Blatt Mittel",  (0.22, 0.45, 0.20), 0.9),
    'blatt3':   mat("Blatt Dunkel",  (0.15, 0.36, 0.17), 0.9),
    'rauch':    mat("Rauch",         (0.72, 0.72, 0.74), 1.0),
    'wasser':   mat("Wasser",        (0.10, 0.30, 0.42), 0.08, 0.4),
    'orange':   mat("Orange",        (0.85, 0.38, 0.10), 0.55),
    'teal':     mat("Teal",          (0.08, 0.45, 0.42), 0.5),
    'gelb':     mat("Gelb",          (0.88, 0.64, 0.14), 0.55),
    'tuerkis':  mat("Türkis Balkon", (0.30, 0.62, 0.62), 0.25, 0.3),
}

# ── Primitive-Helfer (liefern das Objekt zurück) ─────────────────────────
_uid = [0]
def _name(n):
    _uid[0] += 1
    return f"{n}_{_uid[0]}"

def box(name, dims, loc, material=None, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = _name(name)
    o.scale = (dims[0] / 2, dims[1] / 2, dims[2] / 2)
    if material: o.data.materials.append(material)
    return o

def cyl(name, r, h, loc, material=None, rot=(0, 0, 0), segs=20, taper=None):
    if taper is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=segs, radius=r, depth=h, location=loc, rotation=rot)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=segs, radius1=r, radius2=taper, depth=h, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = _name(name)
    for p in o.data.polygons: p.use_smooth = segs > 8
    if material: o.data.materials.append(material)
    return o

def spheroid(name, r, loc, material=None, scale=(1, 1, 1), seg=24):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=max(8, seg // 2), radius=r, location=loc)
    o = bpy.context.active_object
    o.name = _name(name)
    o.scale = scale
    for p in o.data.polygons: p.use_smooth = True
    if material: o.data.materials.append(material)
    return o

def blob(name, r, loc, material=None, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=r, location=loc)
    o = bpy.context.active_object
    o.name = _name(name)
    o.scale = scale
    if material: o.data.materials.append(material)
    return o

def prism(name, w, d, h, loc, material=None, along='x'):
    """Satteldach als Prisma. along='x': First verläuft entlang X."""
    if along == 'x':
        v = [(-w/2, -d/2, 0), (w/2, -d/2, 0), (w/2, d/2, 0), (-w/2, d/2, 0), (-w/2, 0, h), (w/2, 0, h)]
        f = [(0, 1, 5, 4), (2, 3, 4, 5), (3, 0, 4), (1, 2, 5), (2, 1, 0, 3)]
    else:
        v = [(-w/2, -d/2, 0), (w/2, -d/2, 0), (w/2, d/2, 0), (-w/2, d/2, 0), (0, -d/2, h), (0, d/2, h)]
        f = [(3, 2, 5, 4), (1, 0, 4, 5), (0, 3, 4), (2, 1, 5), (2, 1, 0, 3)]
    me = bpy.data.meshes.new(_name(name))
    me.from_pydata(v, [], f); me.update()
    o = bpy.data.objects.new(me.name, me)
    bpy.context.collection.objects.link(o)
    o.location = loc
    if material: me.materials.append(material)
    return o

def finish(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    sel = [o for o in objs if o and o.name in bpy.data.objects]
    for o in sel: o.select_set(True)
    bpy.context.view_layer.objects.active = sel[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    return o

# ── Fenster an einer Fassade ─────────────────────────────────────────────
# facade: 'front' (-Y), 'back' (+Y), 'left' (-X), 'right' (+X).
# x/y ist die Mitte der Wand, die Wandebene liegt bei ±w/2 bzw ±d/2 um (cx, cy).
def window(objs, facade, cx, cy, along, zc, w=1.25, h=1.85,
           frame=M['weiss'], lit_p=0.22, glass=None, thick=0.10):
    if glass is None:
        r = random.random()
        glass = M['glas_an'] if r < lit_p else (M['glas_dk'] if r < lit_p + 0.28 else M['glas'])
    if facade == 'front':
        n, dims, rot = (0, -1), (w, thick, h), (0, 0, 0)
        fpos = (along, cy - thick/2 - 0.02, zc); gpos = (along, cy - thick/2 - 0.045, zc)
    elif facade == 'back':
        n, dims, rot = (0, 1), (w, thick, h), (0, 0, 0)
        fpos = (along, cy + thick/2 + 0.02, zc); gpos = (along, cy + thick/2 + 0.045, zc)
    elif facade == 'left':
        dims, rot = (thick, w, h), (0, 0, 0)
        fpos = (cx - thick/2 - 0.02, along, zc); gpos = (cx - thick/2 - 0.045, along, zc)
    else:
        dims, rot = (thick, w, h), (0, 0, 0)
        fpos = (cx + thick/2 + 0.02, along, zc); gpos = (cx + thick/2 + 0.045, along, zc)
    objs.append(box("fenster_rahmen", (dims[0] + (0.18 if dims[0] > dims[1] else 0), dims[1] + (0.18 if dims[1] >= dims[0] else 0), dims[2] + 0.18), fpos, frame))
    objs.append(box("fenster_glas", dims, gpos, glass))
    # Sprossen-Kreuz vor dem Glas
    front = dims[0] > dims[1]
    vd = (0.07, thick + 0.05, h) if front else (thick + 0.05, 0.07, h)
    hd = (w, thick + 0.05, 0.07) if front else (thick + 0.05, w, 0.07)
    objs.append(box("fenster_sprosse_v", vd, (gpos[0], gpos[1], gpos[2]), M['metall']))
    objs.append(box("fenster_sprosse_h", hd, (gpos[0], gpos[1], gpos[2]), M['metall']))

def facade_row(objs, facade, cx, cy, w, d, zc, cols, spacing, **kw):
    start = -((cols - 1) * spacing) / 2
    for i in range(cols):
        along = start + i * spacing
        if facade in ('front', 'back'):
            window(objs, facade, cx, cy - d/2 if facade == 'front' else cy + d/2, cx + along, zc, **kw)
        else:
            window(objs, facade, cx - w/2 if facade == 'left' else cx + w/2, cy, cy + along, zc, **kw)

def balcony(objs, x, facade_y, zc, width=3.6, glass=M['glas']):
    objs.append(box("balkon_platte", (width, 1.5, 0.18), (x, facade_y - 0.75, zc - 1.25), M['beton']))
    objs.append(box("balkon_glas_v", (width, 0.06, 0.95), (x, facade_y - 1.47, zc - 0.72), glass))
    objs.append(box("balkon_rail", (width + 0.08, 0.10, 0.08), (x, facade_y - 1.47, zc - 0.22), M['metall']))
    for sx in (-1, 1):
        objs.append(box("balkon_glas_s", (0.06, 1.5, 0.95), (x + sx * (width/2 - 0.03), facade_y - 0.74, zc - 0.72), glass))

def tree(objs, x, y, s=1.0, z=0.0):
    objs.append(cyl("stamm", 0.16 * s, 2.2 * s, (x, y, z + 1.1 * s), M['stamm'], segs=8))
    mats = [M['blatt1'], M['blatt2'], M['blatt3']]
    for i, (dz, r) in enumerate([(3.1, 2.1), (4.4, 1.7), (5.5, 1.25)]):
        o = blob("krone", r * s, (x + random.uniform(-0.25, 0.25), y + random.uniform(-0.25, 0.25), z + dz * s), random.choice(mats))
        objs.append(o)

# ── 1 · Altbau (Ziegel, Balkone, Gauben) ─────────────────────────────────
def altbau(cx=-48, cy=0):
    o = []
    W, D, H = 20, 13, 11.4                      # 3 Geschosse à 3,8
    o.append(box("sockel", (W + 0.3, D + 0.3, 1.1), (cx, cy, 0.55), M['beton_dk']))
    o.append(box("koerper", (W, D, H), (cx, cy, 0.8 + H / 2), M['ziegel']))
    o.append(box("gesims", (W + 0.7, D + 0.7, 0.45), (cx, cy, 0.8 + H + 0.1), M['putz']))
    # Gurtbänder je Geschoss
    for f in range(3):
        o.append(box("gurtband", (W + 0.18, D + 0.18, 0.28), (cx, cy, 0.8 + (f + 1) * 3.8 - 0.4), M['putz']))
    # Fenster: vorne 7, hinten 7, Seiten 3
    for f in range(3):
        zc = 0.8 + f * 3.8 + 2.1
        facade_row(o, 'front', cx, cy, W, D, zc, 7, 2.55, h=2.0, lit_p=0.25)
        facade_row(o, 'back', cx, cy, W, D, zc, 7, 2.55, h=2.0, lit_p=0.18)
        facade_row(o, 'left', cx, cy, W, D, zc, 3, 3.2, h=2.0, lit_p=0.2)
        facade_row(o, 'right', cx, cy, W, D, zc, 3, 3.2, h=2.0, lit_p=0.2)
    # Balkone vorne (Staffel a) + Türen dahinter
    for bx in (-6.2, 0.0, 6.2):
        for f in range(1, 3):
            zc = 0.8 + f * 3.8 + 2.0
            window(o, 'front', cx, cy - D/2, cx + bx, zc, w=1.5, h=2.3, glass=M['glas_dk'])
            balcony(o, cx + bx, cy - D/2, zc, width=3.6)
            # Blumenkästen: grüne Kasten + Blüten
            o.append(box("blumenkasten", (2.6, 0.28, 0.26), (cx + bx, cy - D/2 - 1.55, zc - 0.52), M['blatt2']))
            for bi in range(5):
                o.append(blob("bluete", 0.16, (cx + bx - 1.05 + bi * 0.52, cy - D/2 - 1.58, zc - 0.32), random.choice([M['orange'], M['gelb'], M['weiss_p']])))
    # Eingang: dunkle Nische, Tür, Vordach, Stufen, Laternen
    o.append(box("eingang_nische", (2.4, 0.25, 3.4), (cx, cy - D/2 - 0.04, 0.8 + 1.7), M['beton_dk']))
    o.append(box("tuer", (1.5, 0.16, 2.9), (cx, cy - D/2 - 0.14, 0.8 + 1.45), M['teal']))
    o.append(box("vordach", (3.6, 1.5, 0.16), (cx, cy - D/2 - 0.8, 0.8 + 3.15), M['schiefer']))
    for sx in (-1, 1):
        o.append(cyl("vordach_stuetze", 0.06, 2.6, (cx + sx * 1.6, cy - D/2 - 1.42, 0.8 + 1.3), M['metall'], segs=8))
        o.append(spheroid("laterne", 0.17, (cx + sx * 1.45, cy - D/2 - 0.35, 0.8 + 2.5), M['licht_an'], seg=12))
    for i, (wd, st, sh) in enumerate([(3.4, 0.55, 0.18), (2.8, 1.05, 0.36)]):
        o.append(box("stufe", (wd, 1.1, 0.18), (cx, cy - D/2 - st, sh / 2 + i * 0.18), M['pflaster']))
    # Mansard-Dach mit Gauben
    o.append(prism("dach", W + 1.0, D + 1.2, 4.6, (cx, cy, 0.8 + H + 0.32), M['schiefer']))
    for gx in (-6.5, -2.2, 2.2, 6.5):
        gy = cy - D/2 + 1.15
        o.append(box("gaube", (1.5, 1.5, 1.7), (cx + gx, gy, 0.8 + H + 1.35), M['ziegel']))
        o.append(prism("gaubendach", 1.9, 1.9, 0.9, (cx + gx, gy, 0.8 + H + 2.2), M['schiefer'], along='y'))
        o.append(box("gaubenfenster", (0.95, 0.12, 1.2), (cx + gx, gy - 0.78, 0.8 + H + 1.35), M['glas_an']))
    o.append(box("kamin", (1.2, 1.2, 3.2), (cx + 5, cy + 1.5, 0.8 + H + 3.4), M['ziegel']))
    o.append(box("kamin_kappe", (1.5, 1.5, 0.3), (cx + 5, cy + 1.5, 0.8 + H + 5.05), M['beton']))
    return finish(o, "Altbau_Ziegel")

def pflanzkasten(o, x, y, z, w=4.0, matgruen=M['blatt2']):
    o.append(box("pflanzkasten", (w, 0.7, 0.55), (x, y, z), M['beton']))
    for i in range(int(w) + 1):
        o.append(blob("strauch", 0.42, (x - w/2 + 0.45 + i * (w - 0.9) / max(1, int(w)), y, z + 0.45), random.choice([M['blatt1'], M['blatt2']])))

# ── 2 · Moderner Wohnblock (Staffelung, Glasbalkone, Dachterrasse) ───────
def wohnblock(cx=-22, cy=0):
    o = []
    W, D, floors = 26, 14, 8
    fh, H = 3.35, 8 * 3.35
    # Sockel + Staffelung: unten breit, oben eingerückt, oberste Etage zurück
    o.append(box("sockel", (W + 1.2, D + 1.2, 0.9), (cx, cy, 0.45), M['beton']))
    o.append(box("unterbau", (W, D, 4 * fh), (cx, cy, 0.9 + 2 * fh), M['weiss']))
    o.append(box("oberbau", (W - 3, D - 2, 3 * fh), (cx + (-1.5), cy + 1, 0.9 + 4 * fh + 1.5 * fh), M['weiss']))
    o.append(box("penthouse", (W - 10, D - 5, fh), (cx - 3, cy + 2, 0.9 + 7 * fh + fh / 2), M['beton']))
    # horizontale Bänder + Fensterbänder vorne/hinten
    for f in range(floors):
        zc = 0.9 + f * fh + 1.75
        wdt = W if f < 4 else (W - 3 if f < 7 else W - 10)
        xo = cx if f < 4 else (cx - 1.5 if f < 7 else cx - 3)
        dpt = D if f < 4 else (D - 2 if f < 7 else D - 5)
        yo = cy if f < 4 else (cy + 1 if f < 7 else cy + 2)
        for sgn in (-1, 1):
            band_y = yo + sgn * (dpt / 2 + 0.06)
            for i in range(8):
                wx = xo - wdt/2 + (i + 0.5) * (wdt / 8)
                if f % 2 == 1 and i % 3 in (1, 2) and sgn == -1 and f >= 1:
                    continue  # Balkon-Tür statt Fenster
                o.append(box("bandfenster", (wdt / 8 - 0.55, 0.12, 1.75), (wx, band_y, zc),
                             M['glas_an'] if random.random() < 0.12 else M['glas']))
        # Seitenfenster
        for sgn in (-1, 1):
            for i in range(3):
                wy = yo - dpt/2 + (i + 0.5) * (dpt / 3)
                o.append(box("seitenfenster", (0.12, dpt / 3 - 0.7, 1.75), (xo + sgn * (wdt / 2 + 0.06), wy, zc),
                             M['glas'] if random.random() > 0.15 else M['glas_an']))
    # Glasbalkone, versetzt wie bei Skylines-Blöcken – Ebene folgt der Staffelung
    for f in range(1, 8):
        if f < 4:   fy, xoff, wdt = cy - D/2, cx, W
        elif f < 7: fy, xoff, wdt = cy + 1 - (D - 2)/2, cx - 1.5, W - 3
        else:       fy, xoff, wdt = cy + 2 - (D - 5)/2, cx - 3, W - 10
        zc = 0.9 + f * fh + 1.55
        for bi, frac in enumerate((-0.32, 0.03, 0.34)):
            if (f + bi) % 2 == 0:
                balcony(o, xoff + frac * wdt, fy, zc, width=4.2, glass=M['tuerkis'])
    # Eck-Treppenhausturm aus Glas
    o.append(box("treppenhaus", (3.2, 3.2, H * 0.72), (cx + W/2 - 1.2, cy - D/2 + 1.2, 0.9 + H * 0.36), M['glas']))
    o.append(box("treppen_rahmen", (3.5, 0.25, H * 0.72), (cx + W/2 - 1.2, cy - D/2 - 0.05, 0.9 + H * 0.36), M['metall']))
    # Dachterrasse auf Etage 4 (Vorsprung)
    o.append(box("terrasse_platte", (W - 3, 2.6, 0.25), (cx - 1.5, cy - (D - 2)/2 - 1.3, 0.9 + 4 * fh + 0.12), M['pflaster']))
    pflanzkasten(o, cx - 6.5, cy - (D - 2)/2 - 1.9, 0.9 + 4 * fh + 0.5, w=5.0)
    pflanzkasten(o, cx + 5.5, cy - (D - 2)/2 - 1.9, 0.9 + 4 * fh + 0.5, w=5.0)
    # Pergola auf dem Penthouse-Dachvorsprung
    for px in (-3.2, 3.2):
        for py in (-1.6, 1.6):
            o.append(box("pergola_pfosten", (0.18, 0.18, 2.3), (cx - 3 + px, cy + 2 + py, 0.9 + 8 * fh + 1.15), M['stamm']))
    for i in range(9):
        o.append(box("pergola_lat­te", (7.4, 0.22, 0.12), (cx - 3, cy + 2 - 1.7 + i * 0.425, 0.9 + 8 * fh + 2.36), M['stamm']))
    for py in (-1.6, 1.6):
        o.append(box("pergola_balken", (7.4, 0.18, 0.16), (cx - 3, cy + 2 + py, 0.9 + 8 * fh + 2.28), M['stamm']))
    # Eingang mit Stahl-Vordach
    o.append(box("eingang_glas", (4.2, 0.3, 3.2), (cx - 4, cy - D/2 - 0.12, 0.9 + 1.6), M['glas']))
    o.append(box("eingang_dach", (5.4, 2.4, 0.18), (cx - 4, cy - D/2 - 1.1, 0.9 + 3.4), M['metall']))
    o.append(box("briefkaesten", (1.6, 0.5, 1.5), (cx - 0.9, cy - D/2 - 0.4, 0.9 + 0.75), M['stahl']))
    # Fahrradständer
    for i in range(4):
        o.append(cyl("fahrrad_rahmen", 0.45, 0.08, (cx + 6.5 + i * 0.85, cy - D/2 - 1.15, 0.95), M['metall'], rot=(0, math.pi/2, 0), segs=16))
    return finish(o, "Wohnblock_Modern")

# ── 3 · Glasturm (abgesetzt, leuchtende Krone, Antenne) ──────────────────
def glasturm(cx=4, cy=0):
    o = []
    th = 3.9
    # Podium (Lobby + Gewerbe)
    o.append(box("podium", (26, 19, 4.6), (cx, cy, 2.3), M['weiss']))
    for i in range(9):
        wx = cx - 11.5 + i * 2.9
        o.append(box("lobby_glas", (2.2, 0.14, 3.4), (wx, cy - 9.56, 2.1), M['glas_an'] if random.random() < 0.45 else M['glas']))
    o.append(box("podium_dach", (27, 20, 0.5), (cx, cy, 4.85), M['beton_dk']))
    for px in (-8, 8):
        for py in (-6, 6):
            tree(o, cx + px, cy + py, 1.1, 5.1)
    # Turm in 3 Staffeln
    staffeln = [(0, 18, 16, 8), (8, 15.5, 13.5, 6), (14, 13.5, 11.5, 4)]  # Startetage, B, T, Etagen
    W0, D0 = 18, 16
    total_h = 0
    for si, (start, w, d, et) in enumerate(staffeln):
        xoff = 0 if si == 0 else (-0.8 if si == 1 else 0.6)
        yoff = 0 if si == 0 else (0.7 if si == 1 else -0.5)
        z0 = 5.1 + start * th
        for f in range(et):
            zc = z0 + f * th + th / 2
            o.append(box("turm_kern", (w, d, th - 0.45), (cx + xoff, cy + yoff, zc), M['beton_dk']))
            cols = max(3, int(w / 2.6))
            for i in range(cols):
                wx = cx + xoff - w/2 + (i + 0.5) * (w / cols)
                o.append(box("turm_glas_v", (w / cols - 0.28, 0.12, th - 0.95), (wx, cy + yoff - d/2 - 0.05, zc),
                             M['glas_an'] if random.random() < 0.24 else M['glas']))
                o.append(box("turm_glas_h", (w / cols - 0.28, 0.12, th - 0.95), (wx, cy + yoff + d/2 + 0.05, zc),
                             M['glas_an'] if random.random() < 0.18 else M['glas']))
            for i in range(max(3, int(d / 2.6))):
                wy = cy + yoff - d/2 + (i + 0.5) * (d / max(3, int(d / 2.6)))
                o.append(box("turm_glas_l", (0.12, d / max(3, int(d / 2.6)) - 0.28, th - 0.95), (cx + xoff - w/2 - 0.05, wy, zc),
                             M['glas'] if random.random() < 0.75 else M['glas_an']))
                o.append(box("turm_glas_r", (0.12, d / max(3, int(d / 2.6)) - 0.28, th - 0.95), (cx + xoff + w/2 + 0.05, wy, zc),
                             M['glas'] if random.random() < 0.75 else M['glas_an']))
            total_h = z0 + (f + 1) * th
        # Horizontales Band über der Staffel
        o.append(box("staffel_band", (w + 0.5, d + 0.5, 0.55), (cx + xoff, cy + yoff, z0 + et * th - 0.2), M['stahl']))
    # Leuchtende Krone + Dachaufbau + Antenne mit Beacon
    top = total_h
    o.append(box("krone_licht", (13.5 + 0.7, 11.5 + 0.7, 1.1), (cx + 0.6, cy - 0.5, top + 0.55), M['licht_an']))
    o.append(box("krone_dach", (13.5, 11.5, 0.8), (cx + 0.6, cy - 0.5, top + 1.5), M['metall']))
    o.append(cyl("antenne", 0.16, 8, (cx + 0.6, cy - 0.5, top + 5.8), M['stahl'], segs=8))
    o.append(spheroid("beacon", 0.45, (cx + 0.6, cy - 0.5, top + 9.9), M['warnrot'], seg=12))
    o.append(box("heli_pad", (7, 7, 0.15), (cx - 5.5, cy + 2.5, 5.6), M['asphalt']))
    # Logo-Blade am Podium
    o.append(box("werbeschild", (0.5, 0.5, 6.5), (cx + 13.4, cy - 9.5, 7.5), M['orange']))
    return finish(o, "Glasturm")

# ── 4 · Bürogebäude (Rasterfassade, Podium, Fins) ────────────────────────
def buero(cx=31, cy=0):
    o = []
    W, D, et = 24, 16, 12
    fh, H = 3.8, 12 * 3.8
    o.append(box("buero_podium", (W + 4, D + 4, 1.0), (cx, cy, 0.5), M['pflaster']))
    o.append(box("buero_kern", (W, D, H), (cx, cy, 1.0 + H / 2), M['glas_dk']))
    # Weißes Raster: Stützen + Bänder vor der Glasfläche
    cols = 8
    for i in range(cols + 1):
        wx = cx - W/2 + i * (W / cols)
        o.append(box("buero_stuetze_v", (0.45, 0.3, H), (wx, cy - D/2 - 0.08, 1.0 + H / 2), M['weiss']))
        o.append(box("buero_stuetze_h", (0.45, 0.3, H), (wx, cy + D/2 + 0.08, 1.0 + H / 2), M['weiss']))
    for f in range(et + 1):
        zc = 1.0 + f * fh
        o.append(box("buero_band_v", (W + 0.3, 0.3, 0.45), (cx, cy - D/2 - 0.08, zc), M['weiss']))
        o.append(box("buero_band_h", (W + 0.3, 0.3, 0.45), (cx, cy + D/2 + 0.08, zc), M['weiss']))
    # auskragende Flossen an den Seiten (Sonnenschutz)
    for sx in (-1, 1):
        for f in range(et):
            zc = 1.0 + f * fh + fh / 2
            for i in range(4):
                wy = cy - D/2 + (i + 0.5) * (D / 4)
                o.append(box("finne", (1.1, 0.18, fh - 0.6), (cx + sx * (W/2 + 0.55), wy, zc), M['beton']))
    # Dach: Aufbau, PV-Glasdach, Begrünung
    o.append(box("dachaufbau", (10, 8, 2.6), (cx - 5, cy + 3, 1.0 + H + 1.3), M['beton']))
    o.append(box("pv_dach", (11, 9, 0.18), (cx + 6, cy - 2, 1.0 + H + 0.35), M['glas']))
    for i in range(4):
        o.append(blob("dachgruen", 1.3, (cx + 3.5 + i * 1.8, cy + 5.5, 1.0 + H + 0.8), M['blatt1']))
    # Eingang mit Vordach auf Stützen
    o.append(box("eingang_galerie", (8, 0.2, 3.6), (cx, cy - D/2 - 0.15, 2.8), M['glas_an']))
    o.append(box("eingang_vordach", (10, 3.4, 0.22), (cx, cy - D/2 - 1.7, 4.9), M['metall']))
    for sx in (-3.8, 3.8):
        o.append(cyl("vordach_pfeiler", 0.16, 3.9, (cx + sx, cy - D/2 - 3.1, 2.95), M['stahl'], segs=10))
    return finish(o, "Buero_Raster")

# ── 5 · Ladenzeile (Schaufenster, Markisen, Schriftzüge) ─────────────────
def ladenzeile(cx=56, cy=0):
    o = []
    shops = [("CAFÉ", M['teal'], (0.9, 0.95, 0.9)), ("MARKT", M['orange'], (1.0, 0.9, 0.8)), ("WERKSTATT", M['gelb'], (0.95, 0.9, 0.85))]
    W = 27
    o.append(box("laden_koerper", (W, 14, 11), (cx, cy, 5.5), M['putz']))
    o.append(box("laden_dachband", (W + 0.4, 14.4, 0.6), (cx, cy, 11.2), M['ziegel']))
    for i, (nm, sm, tm) in enumerate(shops):
        sx0 = cx - W/2 + i * (W / 3)
        sw = W / 3
        smid = sx0 + sw / 2
        # Schaufenster
        for j in range(3):
            wx = sx0 + 1.9 + j * (sw - 3.8) / 2
            o.append(box("schaufenster", (sw / 3 - 0.55, 0.14, 2.9), (wx, cy - 7.06, 2.15), M['glas_an'] if j == 1 else M['glas']))
        o.append(box("ladentuer", (1.5, 0.15, 3.1), (smid, cy - 7.08, 1.95), M['metall']))
        # Schild
        sm2 = mat(f"Schild {nm}", tm, 0.4, 0.0, emissive=tm, estr=1.6)
        o.append(box("ladenschild", (sw - 1.2, 0.3, 1.1), (smid, cy - 7.18, 4.55), sm2))
        try:
            bpy.ops.object.text_add(location=(smid, cy - 7.42, 4.32), rotation=(math.pi/2, 0, 0))
            t = bpy.context.active_object
            t.name = _name("schriftzug")
            t.data.body = nm
            t.data.align_x = 'CENTER'; t.data.align_y = 'CENTER'
            t.data.size = 0.78; t.data.extrude = 0.05
            bpy.ops.object.select_all(action='DESELECT'); t.select_set(True)
            bpy.context.view_layer.objects.active = t
            bpy.ops.object.convert(target='MESH')
            t = bpy.context.active_object
            t.data.materials.append(M['metall'])
            o.append(t)
        except Exception as e:
            print("Schriftzug", nm, "übersprungen:", e)
        # Markise (geneigt) + Stützen
        o.append(box("markise", (sw - 1.6, 2.6, 0.12), (smid, cy - 8.1, 3.85), sm, rot=(-0.42, 0, 0)))
        o.append(box("markise_kante", (sw - 1.6, 0.12, 0.5), (smid, cy - 9.25, 3.35), sm))
        # Obergeschoss-Fenster
        for j in range(3):
            wx = sx0 + 2.2 + j * (sw - 4.4) / 2
            window(o, 'front', cx, cy - 7, wx, 8.6, w=1.5, h=1.9, lit_p=0.3)
        # Gehweg-Café vor dem ersten Laden
        if i == 0:
            for tx in (-2.6, 2.6):
                o.append(cyl("cafetisch", 0.55, 0.08, (smid + tx, cy - 9.4, 1.02), M['weiss'], segs=14))
                o.append(cyl("cafefuss", 0.07, 1.0, (smid + tx, cy - 9.4, 0.5), M['metall'], segs=8))
                o.append(cyl("schirmmast", 0.05, 2.4, (smid + tx, cy - 9.4, 1.9), M['metall'], segs=8))
                o.append(cyl("schirm", 1.15, 0.45, (smid + tx, cy - 9.4, 2.95), M['orange'], segs=14, taper=0.06))
            for tx in (-3.4, -1.8, 1.8, 3.4):
                o.append(box("stuhl", (0.5, 0.5, 0.85), (smid + tx, cy - 9.45, 0.42), M['teal']))
    o.append(prism("ladendach", W + 0.8, 15.2, 3.2, (cx, cy, 11.5), M['ziegeldach']))
    return finish(o, "Ladenzeile")

# ── 6 · Industriehalle (Sägezahndach, Silos, Streifen-Schornstein) ───────
def industrie(cx=14, cy=32):
    o = []
    W, D, H = 42, 20, 10
    o.append(box("hallenwand", (W, D, H), (cx, cy, H/2), M['beton']))
    o.append(box("hallenband", (W + 0.2, D + 0.2, 1.2), (cx, cy, H - 0.4), M['beton_dk']))
    # Sägezahndach: 4 Rippen, Glasflächen nach Norden (-Y geneigt)
    for i in range(5):
        x0 = cx - W/2 + i * (W / 4)
        o.append(box("saege_rippe", (0.5, D + 0.6, 2.2), (x0, cy, H + 1.1), M['metall']))
    for i in range(4):
        xl = cx - W/2 + i * (W / 4) + W/8
        o.append(box("saege_glas", (W/4 - 0.6, D - 1.5, 0.14), (xl, cy - 1.6, H + 1.55), M['glas'], rot=(0.5, 0, 0)))
        o.append(box("saege_blech", (W/4 - 0.6, D - 0.5, 0.14), (xl, cy + 2.6, H + 1.05), M['stahl'], rot=(-0.32, 0, 0)))
    # Tor + Rampe vorne
    for tx in (-12, 0, 12):
        o.append(box("hallentor", (6.5, 0.25, 5), (cx + tx, cy - D/2 - 0.1, 2.7), M['stahl']))
        for j in range(4):
            o.append(box("tor_latte", (6.5, 0.1, 0.3), (cx + tx, cy - D/2 - 0.24, 1.0 + j * 1.2), M['metall']))
    o.append(box("rampe", (W - 6, 3, 1.0), (cx, cy - D/2 - 1.6, 0.5), M['pflaster']))
    # Silos
    for sx in (-17, -11.5):
        o.append(cyl("silo", 2.6, 13, (cx + sx, cy + D/2 - 3, 6.5), M['stahl'], segs=20))
        o.append(cyl("silo_kappe", 2.75, 1.6, (cx + sx, cy + D/2 - 3, 13.8), M['beton_dk'], segs=20, taper=0.5))
    # Schornstein mit Rot-Weiss-Streifen + Rauch
    sx, sy = cx + 22, cy + 5
    seg_h, r0 = 5.2, 2.0
    for i in range(5):
        matx = M['orange'] if i % 2 == 0 else M['weiss']
        o.append(cyl("schornstein", r0 - i * 0.16, seg_h, (sx, sy, seg_h/2 + i * seg_h), matx, segs=20, taper=r0 - (i + 1) * 0.16))
    top = 5 * seg_h
    o.append(cyl("schornstein_mund", r0 - 4 * 0.16 + 0.25, 1.2, (sx, sy, top + 0.6), M['metall'], segs=20, taper=r0 - 5 * 0.16))
    for i in range(6):
        o.append(blob("rauchwolke", 1.1 + i * 0.55, (sx + i * 0.9, sy - i * 0.7, top + 2.2 + i * 1.5), M['rauch'], scale=(1, 1, 0.75)))
    # Container + Tank
    for i, (cxi, cmat) in enumerate([(-8, M['teal']), (-1, M['orange']), (6, M['gelb'])]):
        o.append(box("container", (6.2, 2.6, 2.7), (cx + cxi, cy - D/2 - 4.2, 1.35 + (1.45 if i == 2 else 0)), cmat))
    o.append(cyl("tank", 3.2, 4.5, (cx + 16, cy - D/2 + 2, 2.25), M['weiss'], segs=20))
    o.append(cyl("tank_anschluss", 0.5, 5, (cx + 16, cy - D/2 + 2, 6.2), M['stahl'], segs=10, rot=(math.pi/2, 0, 0)))
    return finish(o, "Industriehalle")

# ── 7 · Oper (Säulenhalle + Kuppel) ──────────────────────────────────────
def oper(cx=-44, cy=34):
    o = []
    o.append(box("oper_podium", (34, 24, 1.4), (cx, cy, 0.7), M['pflaster']))
    for i in range(3):
        o.append(box("oper_stufe", (14, 1.6, 0.45), (cx, cy - 12.8 - i * 1.3, 0.22 + i * 0.45), M['beton']))
    o.append(box("oper_koerper", (28, 19, 7), (cx, cy + 1, 1.4 + 3.5), M['putz']))
    # Säulenfront (8 Stück) + Gebälk
    for i in range(8):
        sxp = cx - 12.25 + i * 3.5
        o.append(cyl("oper_saeule", 0.55, 6.6, (sxp, cy - 10.2, 1.4 + 3.3), M['weiss'], segs=14))
    o.append(box("oper_gebaelk", (29, 2.2, 1.3), (cx, cy - 10.2, 1.4 + 7.2), M['putz']))
    o.append(box("oper_fries", (29, 2.2, 0.5), (cx, cy - 10.2, 1.4 + 8.05), M['gold']))
    # Fensterbänder zwischen den Säulen
    for i in range(7):
        wx = cx - 10.5 + i * 3.5
        o.append(box("oper_glas", (2.0, 0.14, 4.4), (wx, cy - 8.45, 1.4 + 3.4), M['glas_an'] if random.random() < 0.5 else M['glas']))
    # Seitentrakte schräg
    for sx in (-1, 1):
        o.append(box("oper_fluegel", (10, 22, 5.5), (cx + sx * 18.5, cy + 2, 1.4 + 2.75), M['putz'], rot=(0, 0, sx * 0.32)))
        o.append(box("oper_fluegel_glas", (0.2, 18, 3.2), (cx + sx * 19.6, cy + 2, 1.4 + 2.6), M['glas']))
    # Kuppel mit Laterne
    o.append(cyl("oper_tambour", 9.15, 1.6, (cx, cy + 1, 1.4 + 7.8), M['putz'], segs=28))
    o.append(spheroid("oper_kuppel", 9.5, (cx, cy + 1, 1.4 + 8.6), M['kupfer'], scale=(1, 1, 0.85), seg=32))
    o.append(cyl("oper_laterne", 1.8, 2.4, (cx, cy + 1, 1.4 + 16.6), M['licht_an'], segs=16))
    o.append(spheroid("oper_kugel", 0.9, (cx, cy + 1, 1.4 + 18.3), M['gold'], seg=16))
    return finish(o, "Oper")

# ── 8 · Hängende Gärten (Terrassen-Zikkurat) ─────────────────────────────
def gaerten(cx=-14, cy=34):
    o = []
    for i in range(5):
        w = 30 - i * 4.6
        d = 24 - i * 3.8
        z = 0.8 + i * 3.1
        o.append(box(f"terrasse{i}", (w, d, 1.6), (cx, cy, z), M['beton'] if i % 2 else M['putz']))
        o.append(box("rasen", (w - 1.4, d - 1.4, 0.35), (cx, cy, z + 0.95), M['gras']))
        # Bäume auf den Rändern
        for bx in (-w/2 + 2.2, w/2 - 2.2):
            tree(o, cx + bx, cy - d/2 + 2.2, 0.9 + random.random() * 0.3, z + 1.1)
            tree(o, cx + bx, cy + d/2 - 2.2, 0.9 + random.random() * 0.3, z + 1.1)
        for by in (-d/2 + 3.4, d/2 - 3.4):
            tree(o, cx, cy + by, 0.85, z + 1.1)
        # Blumenbeete bunte Punkte
        for j in range(6):
            o.append(blob("blumenbeet", 0.55, (cx - w/2 + 3 + j * (w - 6) / 5, cy - d/2 + 1.6, z + 1.25),
                          random.choice([M['orange'], M['gelb'], M['teal']])))
    # Zentraler Pavillon mit Glashalbkugel
    o.append(cyl("pavillon_rund", 3.4, 1.2, (cx, cy, 16.4), M['weiss'], segs=20))
    o.append(spheroid("pavillon_kuppel", 3.6, (cx, cy, 17.0), M['glas'], scale=(1, 1, 0.62), seg=24))
    o.append(spheroid("pavillon_spitze", 0.7, (cx, cy, 19.4), M['gold'], seg=14))
    # Treppenrampen vorne
    for i in range(4):
        o.append(box("garten_treppe", (8, 2.2, 0.5), (cx, cy - 13.5 - i * 1.9, 1.2 + i * 0.75), M['pflaster']))
    return finish(o, "Haengende_Gaerten")

# ── 9 · Leuchtturm (Ringel-Turm) + Wärterhaus ────────────────────────────
def leuchtturm(cx=52, cy=30):
    o = []
    o.append(cyl("lt_sockel", 6.5, 2.2, (cx, cy, 1.1), M['beton_dk'], segs=24))
    segh, n = 5.4, 5
    r_b = 3.6
    for i in range(n):
        matx = M['weiss'] if i % 2 == 0 else M['orange']
        rb = r_b - i * 0.28; rt = r_b - (i + 1) * 0.28
        o.append(cyl("lt_ring", rb, segh, (cx, cy, 2.2 + segh/2 + i * segh), matx, segs=24, taper=rt))
    top = 2.2 + n * segh
    o.append(cyl("lt_galerie", r_b - (n - 1) * 0.28 + 0.9, 0.5, (cx, cy, top + 0.25), M['metall'], segs=24))
    o.append(cyl("lt_lampe", 1.85, 2.8, (cx, cy, top + 1.9), M['licht_an'], segs=20))
    o.append(cyl("lt_dach", 2.5, 2.2, (cx, cy, top + 4.4), M['schiefer'], segs=20, taper=0.15))
    # Wärterhaus
    hx, hy = cx + 9, cy - 2
    o.append(box("waerterhaus", (10, 7, 4.4), (hx, hy, 2.2), M['putz']))
    o.append(prism("waerterdach", 11, 8.4, 2.6, (hx, hy, 4.4), M['ziegeldach']))
    o.append(box("waerter_tuer", (1.4, 0.14, 2.8), (hx - 2.5, hy - 3.55, 1.4), M['teal']))
    for wx in (-3.4, 0.2, 3.6):
        o.append(box("waerter_fenster", (1.4, 0.14, 1.5), (hx + wx, hy - 3.56, 2.4), M['glas_an']))
    o.append(box("waerter_kamin", (0.9, 0.9, 2.2), (hx + 2.6, hy + 1, 6.4), M['ziegel']))
    # Steg zum Wasser
    for i in range(5):
        o.append(box("steg", (2.6, 4.2, 0.3), (cx + 2, cy + 9 + i * 4.4, 0.9), M['stamm']))
    return finish(o, "Leuchtturm")

# ── Umgebung ─────────────────────────────────────────────────────────────
def car(x, y, farbe, rotz=math.pi/2):
    o = []
    o.append(box("auto_karosse", (4.4, 1.9, 0.85), (x, y, 0.75), farbe, rot=(0, 0, rotz)))
    o.append(box("auto_kabine", (2.3, 1.75, 0.75), (x - math.cos(rotz) * 0.25, y - math.sin(rotz) * 0.25, 1.55), M['glas_dk'], rot=(0, 0, rotz)))
    for dx, dy in ((-1.45, -0.95), (1.45, -0.95), (-1.45, 0.95), (1.45, 0.95)):
        wx = x + dx * math.cos(rotz) - dy * math.sin(rotz)
        wy = y + dx * math.sin(rotz) + dy * math.cos(rotz)
        o.append(cyl("auto_rad", 0.42, 0.28, (wx, wy, 0.42), M['metall'], rot=(math.pi/2, 0, rotz), segs=14))
    o.append(box("auto_licht_v", (0.12, 1.6, 0.22), (x + math.cos(rotz) * 2.22, y + math.sin(rotz) * 2.22, 0.85), M['licht_an'], rot=(0, 0, rotz)))
    return o

def umgebung():
    o = []
    # Boden, Straße, Bürgersteig, Fahrbahnmarkierung
    o.append(box("boden", (420, 300, 0.3), (0, 10, -0.16), M['gras']))
    o.append(box("strasse", (420, 10, 0.12), (0, -17, 0.06), M['asphalt']))
    o.append(box("buergersteig", (420, 3.2, 0.16), (0, -10.6, 0.08), M['pflaster']))
    o.append(box("buergersteig2", (420, 3.2, 0.16), (0, -23.4, 0.08), M['pflaster']))
    for x in range(-205, 206, 9):
        o.append(box("fahrstreifen", (4.2, 0.28, 0.04), (x, -17, 0.14), M['weiss_p']))
    # Plätze unter den Gebäuden
    for bx in (-48, -22, 4, 31, 56):
        o.append(box("gebaeude_platz", (34, 26, 0.14), (bx, 0, 0.07), M['pflaster']))
    # Teich rechts hinten (Wasser über grauem Randring)
    o.append(cyl("teich_rand", 14.5, 0.18, (78, 34, 0.09), M['pflaster'], segs=28))
    o.append(cyl("teich", 13, 0.22, (78, 34, 0.2), M['wasser'], segs=28))
    # See am Leuchtturm (unten rechts)
    o.append(box("see", (70, 22, 0.2), (60, 58, 0.1), M['wasser']))
    # Bäume am Bürgersteig + im Parkbereich
    for x in range(-104, 105, 13):
        if -66 < x < -56 or 44 < x < 68 or -12 < x < 0:
            continue
        tree(o, x + random.uniform(-1, 1), -9.6, 1.05 + random.random() * 0.35, 0.15)
    for x, y in [(-80, 22), (-70, 40), (-30, 55), (20, 58), (58, 18), (86, -4), (-92, -6), (72, 44)]:
        tree(o, x, y, 1.5 + random.random() * 0.5)
    # Straßenlaternen
    for x in range(-100, 101, 20):
        o.append(cyl("laternenmast", 0.11, 5.2, (x, -21.8, 2.6), M['metall'], segs=10))
        o.append(box("laternenarm", (0.12, 2.6, 0.12), (x, -20.7, 5.15), M['metall']))
        o.append(spheroid("laternenkopf", 0.34, (x, -19.6, 5.15), M['licht_an'], seg=12))
    # Autos
    o += car(-38, -19.3, M['orange'])
    o += car(-34, -19.3, M['stahl'])
    o += car(18, -14.7, M['teal'], rotz=-math.pi/2)
    o += car(66, -14.7, M['gelb'], rotz=-math.pi/2)
    return finish(o, "Umgebung")

# ── Szene bauen ──────────────────────────────────────────────────────────
altbau()
wohnblock()
glasturm()
buero()
ladenzeile()
industrie()
oper_obj = oper()
gaerten_obj = gaerten()
leuchtturm_obj = leuchtturm()
umgebung()

# ── Einzel-GLBs fürs Spiel + .blend zum Weiterbauen ─────────────────────
def export_obj(obj, fname):
    outdir = ROOT / "public" / "landmarks"
    outdir.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    path = str(outdir / fname)
    for kw in (dict(use_selection=True), dict(export_use_selection=True)):
        try:
            bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_apply=True,
                                      export_yup=True, export_materials='EXPORT', export_animations=False, **kw)
            print("✅ Einzel-GLB:", path, kw)
            return
        except Exception as e:
            print("Export-Variante fehlgeschlagen:", kw, e)
    print("⚠️ Kein Export:", fname)

export_obj(oper_obj, "oper.glb")
export_obj(gaerten_obj, "gaerten.glb")
export_obj(leuchtturm_obj, "leuchtturm.glb")
try:
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / "flutwerk_buildings.blend"))
    print("✅ Blend gespeichert")
except Exception as e:
    print("Blend speichern fehlgeschlagen:", e)

# ── Welt / Licht / Kamera ────────────────────────────────────────────────
world = bpy.data.worlds.new("Himmel")
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs["Color"].default_value = (0.36, 0.55, 0.72, 1.0)
bg.inputs["Strength"].default_value = 0.55

def look_at(obj, target):
    d = Vector(target) - Vector(obj.location)
    obj.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

bpy.ops.object.light_add(type='SUN', location=(-70, -45, 55))
sun = bpy.context.active_object
sun.name = "Sonne"
sun.data.energy = 4.2
sun.data.color = (1.0, 0.82, 0.60)
try: sun.data.angle = 0.8
except Exception: pass
look_at(sun, (5, 10, 0))

bpy.ops.object.camera_add()
cam = bpy.context.active_object
cam.name = "Kamera"
scene.camera = cam
cam.data.clip_start = 0.5
cam.data.clip_end = 900

# ── Render-Einstellungen (Eevee) ─────────────────────────────────────────
engines = []
try: engines = [i.identifier for i in scene.render.bl_rna.properties['engine'].enum_items]
except Exception: pass
for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
    if eng in engines or not engines:
        try:
            scene.render.engine = eng; break
        except Exception: continue
scene.render.resolution_x = 1280
scene.render.resolution_y = 720
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
for prop, val in (('taa_render_samples', 64),):
    if hasattr(scene.eevee, prop):
        try: setattr(scene.eevee, prop, val)
        except Exception: pass
if hasattr(scene, 'view_settings'):
    scene.view_settings.view_transform = 'AgX'
    try: scene.view_settings.look = 'Medium High Contrast'
    except Exception: pass

shots = [
    ("stadt_hero", (92, -142, 62), (0, 10, 22), 30),
    ("altbau",     (-68, -37, 10), (-47, -1, 7), 44),
    ("wohnblock",  (-35, -45, 16), (-22, 0, 12), 40),
    ("turm",       (36, -56, 4),   (4, 0, 30), 36),
    ("strasse",    (-86, -64, 22), (18, 16, 12), 42),
    ("oper",       (-74, -2, 12),  (-44, 32, 9), 40),
    ("garten_industrie", (85, -25, 10), (-8, 36, 7), 40),
]
for nm, loc, tgt, lens in shots:
    cam.location = loc
    cam.data.lens = lens
    look_at(cam, tgt)
    scene.render.filepath = str(OUT / f"{nm}.png")
    bpy.ops.render.render(write_still=True)
    print("📷 gerendert:", nm)

# ── Export ───────────────────────────────────────────────────────────────
out_path = str(ROOT / "flutwerk_buildings.glb")
try:
    bpy.ops.export_scene.gltf(filepath=out_path, export_format='GLB', export_apply=True,
                              export_yup=True, export_materials='EXPORT', export_animations=False)
except Exception as e:
    print("GLB-Export (voll) fehlgeschlagen:", e)
    bpy.ops.export_scene.gltf(filepath=out_path, export_format='GLB')
print("✅ GLB exportiert:", out_path)
print("✅ Bilder in:", OUT)
