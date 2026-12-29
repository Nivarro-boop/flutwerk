# flutwerk_modelle.py — Spielmodelle für Flutwerk, gebaut in Blender.
# Start:    blender --background --factory-startup --python flutwerk_modelle.py
# Ergebnis: public/models/flutwerk.glb, flutwerk_modelle.blend und blender_renders/modelle_*.png
#
# Maße in Metern und in Spielkoordinaten: x rechts, y oben, +z zur Straße, y=0 Boden.
# Jede Fläche trägt eine Farbe (mit eingebackener Umgebungsverdeckung) und eine Oberflächenart
# ("Skin", siehe ArchitectureLook.hlsl), die als Materialname s0…s15 exportiert wird:
# 0 matt, 1 Fensterraster, 2 leuchtet nachts, 3 Schaufenster, 4 Glasfassade, 5 Glas mit warmem Innenlicht
import bpy, bmesh, math, random, time
from math import sin, cos, pi, hypot
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parent
TAU = 2 * pi
START = time.time()

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
bpy.context.preferences.filepaths.save_version=0

def lin(h):
    """Hexfarbe → linear, wie THREE.Color im Spiel."""
    v = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in v)

MATS = []
for i in range(16):
    m = bpy.data.materials.new(f"s{i}")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    att = nt.nodes.new('ShaderNodeVertexColor'); att.layer_name = 'Col'
    nt.links.new(att.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value = 0.2 if i in (4, 5) else 0.8
    if i == 2:
        nt.links.new(att.outputs['Color'], bsdf.inputs['Emission Color']); bsdf.inputs['Emission Strength'].default_value = 1.5
    MATS.append(m)

G = 0.2
LAWN, PAVE, LEAF = '#738657', '#a6a296', ['#4f7639','#688045','#395e3d','#798c42','#52713c']
MODELS = []

class Model:
    def __init__(self, name, ao=9.0, dark=0.62, floor=True):
        self.name, self.ao, self.dark, self.floor = name, ao, dark, floor
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')
        self.col = self.bm.faces.layers.float_vector.new('fc')
        self.r = random.Random(name)

    # Grundfunktion: Fläche aus Punkten in Spielkoordinaten
    def face(self, pts, color, skin=0, uv=None, smooth=False, vs=None):
        vs = vs or [self.bm.verts.new((p[0], -p[2], p[1])) for p in pts]
        try: f = self.bm.faces.new(vs)
        except ValueError: return None
        if skin==0 and color in LEAF: skin=6
        f.material_index = skin; f.smooth = smooth; f[self.col] = lin(color)
        if uv:
            for l, q in zip(f.loops, uv): l[self.uv].uv = (q[0], q[1])
        return f

    def box(self, w, h, d, x, y, z, color, skin=0, top=None, rot=0, bev=0.0, taper=1.0):
        s, k, a, b = sin(rot), cos(rot), w / 2, d / 2
        P = lambda lx, ly, lz: (x + lx * k + lz * s, y + ly, z - lx * s + lz * k)
        t = taper
        c = [P(-a, 0, b), P(a, 0, b), P(a, 0, -b), P(-a, 0, -b), P(-a * t, h, b * t), P(a * t, h, b * t), P(a * t, h, -b * t), P(-a * t, h, -b * t)]
        vs = [self.bm.verts.new((p[0], -p[2], p[1])) for p in c]
        fs = []
        for (i, j), L in (((0, 1), w), ((1, 2), d), ((2, 3), w), ((3, 0), d)):
            fs.append(self.face(None, color, skin, [(0, 0), (L, 0), (L, h), (0, h)], vs=[vs[i], vs[j], vs[j + 4], vs[i + 4]]))
        fs.append(self.face(None, top or color, skin if skin in (2,8,12) else 0, vs=[vs[4], vs[5], vs[6], vs[7]]))
        fs.append(self.face(None, color, 0, vs=[vs[3], vs[2], vs[1], vs[0]]))
        if bev:
            es = {e for f in fs for e in f.edges}
            bmesh.ops.bevel(self.bm, geom=list(es), offset=bev, segments=2 if self.name.startswith('auto') else 1, affect='EDGES', profile=0.5)
        return self

    def lathe(self, prof, x, z, color, seg=20, skin=0, smooth=True, cap=None, sx=1.0, sz=1.0, tint=None):
        """Drehkörper: prof = [(Radius, Höhe), …] von unten nach oben."""
        rings, acc = [], 0
        for r, y in prof:
            rings.append([self.bm.verts.new((x + sin(i / seg * TAU) * r * sx, -(z + cos(i / seg * TAU) * r * sz), y)) for i in range(seg)])
        rm = max(p[0] for p in prof); w = TAU * rm * (sx + sz) / 2 / seg
        for j in range(len(prof) - 1):
            y0, y1 = prof[j][1], prof[j + 1][1]
            for i in range(seg):
                k = (i + 1) % seg
                c = tint(i / seg, (y0 + y1) / 2) if tint else color
                self.face(None, c, skin, [(i * w, y0), (i * w + w, y0), (i * w + w, y1), (i * w, y1)], smooth, [rings[j][i], rings[j][k], rings[j + 1][k], rings[j + 1][i]])
        if prof[-1][0] > 0.02 and cap is not False:
            self.face([(x + sin(i / seg * TAU) * prof[-1][0] * sx, prof[-1][1], z + cos(i / seg * TAU) * prof[-1][0] * sz) for i in range(seg)], cap or color, 2 if skin == 2 and not cap else 0)
        return self

    def cyl(self, r0, r1, h, x, y, z, color, seg=14, skin=0, top=None):
        return self.lathe([(r0, y), (r1, y + h)], x, z, color, seg, skin, cap=top)

    def dome(self, r, x, y, z, color, k=1.0, seg=18, skin=0, n=5):
        return self.lathe([(max(0.01, r * cos(i / n * pi / 2)), y + r * k * sin(i / n * pi / 2)) for i in range(n + 1)], x, z, color, seg, skin)

    def outward(self, first):
        """Geschlossene Körper ab Fläche `first` so drehen, dass die Normalen nach außen zeigen."""
        self.bm.faces.ensure_lookup_table(); fs = self.bm.faces[first:]; vol = 0
        for f in fs:
            c = [l.vert.co for l in f.loops]
            for i in range(1, len(c) - 1): vol += c[0].dot(c[i].cross(c[i + 1]))
        if vol < 0: bmesh.ops.reverse_faces(self.bm, faces=fs)

    def surf(self, fn, nu, nv, color, skin=0, back=None, smooth=True, uv=(1, 1), tint=None, closed=False):
        """Freie Fläche fn(u,v)→(x,y,z); back färbt die Rückseite, closed richtet die Normalen nach außen."""
        first = len(self.bm.faces)
        g = [[self.bm.verts.new((p[0], -p[2], p[1])) for p in (fn(i / nu, j / nv) for i in range(nu + 1))] for j in range(nv + 1)]
        for j in range(nv):
            for i in range(nu):
                q = [g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]]
                self.face(None, tint((i + .5) / nu, (j + .5) / nv) if tint else color, skin, [((i + a) / nu * uv[0], (j + b) / nv * uv[1]) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))], smooth, q)
        if closed: self.outward(first)
        if back:
            self.surf(lambda u, v: fn(1 - u, v), nu, nv, back, skin, None, smooth, uv)
        return self

    def tube(self, pts, r, color, seg=6, skin=0, r1=None, cap=True, smooth=True):
        P = [Vector(p) for p in pts]; rings = []; first = len(self.bm.faces)
        for i, p in enumerate(P):
            t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
            up = Vector((0, 1, 0)) if abs(t.y) < 0.95 else Vector((1, 0, 0))
            a = t.cross(up).normalized(); b = a.cross(t); q = r + ((r1 if r1 is not None else r) - r) * i / (len(P) - 1)
            rings.append([p + a * cos(k / seg * TAU) * q + b * sin(k / seg * TAU) * q for k in range(seg)])
        vs = [[self.bm.verts.new((p.x, -p.z, p.y)) for p in rg] for rg in rings]
        for j in range(len(P) - 1):
            for k in range(seg):
                n = (k + 1) % seg
                self.face(None, color, skin, None, smooth, [vs[j][n], vs[j][k], vs[j + 1][k], vs[j + 1][n]])
        if cap:
            self.face([tuple(p) for p in rings[0]], color, skin)
            self.face([tuple(p) for p in reversed(rings[-1])], color, skin)
            if (P[0] - P[-1]).length > .01: self.outward(first)
        return self

    def blob(self, r, x, y, z, color, sub=1, sy=0.85, jit=0.14):
        ret = bmesh.ops.create_icosphere(self.bm, subdivisions=sub, radius=r)
        a = self.r.random() * TAU
        for v in ret['verts']:
            k = 1 + (self.r.random() - 0.5) * 2 * jit; c = v.co.copy()
            v.co = Vector((x + (c.x * cos(a) - c.y * sin(a)) * k, -z + (c.x * sin(a) + c.y * cos(a)) * k, y + c.z * sy * k))
        for f in {f for v in ret['verts'] for f in v.link_faces}: f[self.col] = lin(color); f.smooth = True; f.material_index = 6 if color in LEAF else 0
        return self

    def tree(self, x, z, s=1.0, y=G, color=None):
        c = color or self.r.choice(LEAF)
        # Branches and overlapping lobes. Dedicated random stream keeps the
        # placement of surrounding buildings stable when foliage is refined.
        save=self.r.getstate()
        self.tube([(x,y-.2,z),(x+.07*s,y+1.35*s,z),(x-.08*s,y+3.75*s,z)], .154*s, '#594639', 7, r1=.048*s,cap=False)
        for j in range(6):
            a=j*2.39996;u=cos(a)*s;v=sin(a)*s
            h=y+(2.6+j*.27)*s
            self.tube([(x,y+(1.3+.14*j)*s,z),(x+u*.78,h-.52*s,z+v*.78),(x+u,h,z+v)],.075*s,'#685343',5,r1=.024*s,cap=False)
            self.blob((.89+j%2*.18)*s,x+u*.9,h,z+v*.9,c if j%2 else LEAF[j%len(LEAF)],1,1.08,.22)
        self.blob(1.21*s,x-.28*s,y+4.34*s,z+.13*s,c,2,1.04,.18)
        # Individual three-leaf sprays break up the tree silhouette. The forest
        # and garden trees share scale but use different triangle budgets.
        n=34 if self.name=='baum1' else 58
        for j in range(n):
            angle=j*2.39996;u=cos(angle);v=sin(angle);height=self.r.uniform(2.42,5.47)
            radius=1.81*math.sqrt(max(0,1-((height-3.68)/1.94)**2))*self.r.uniform(.78,1.14)
            a=x+radius*u*s;b=y+height*s;d=z+radius*v*s
            for k in range(2 if self.name!='baum1' else 1):
                leaf=self.r.choice(LEAF)
                w=s*self.r.uniform(.21,.41)
                o=angle+(.78 if k else -.78)
                U=cos(o)*w;V=sin(o)*w
                p0=(a-U,b-.27*s,d-V);p1=(a+V,b+.11*s,d-U)
                p2=(a+U,b+.36*s,d+V);p3=(a-V,b-.02*s,d+U)
                self.face([p0,p1,p2,p3],leaf,6)
                self.face([p3,p2,p1,p0],leaf,6)
        self.r.setstate(save)
        return self

    def ground(self, w, d, color, cell=2.4):
        """Sockel bis 3 m unter den Boden, oben fein unterteilt, damit Kontaktschatten sichtbar werden."""
        a, b = w / 2, d / 2
        for p, q in (((-a, b), (a, b)), ((a, b), (a, -b)), ((a, -b), (-a, -b)), ((-a, -b), (-a, b))):
            self.face([(p[0], -3, p[1]), (q[0], -3, q[1]), (q[0], G, q[1]), (p[0], G, p[1])], '#9a948a')
        return self.surf(lambda u, v: (-a + u * w, G, b - v * d), max(1, round(w / cell)), max(1, round(d / cell)), color, 15 if color in (LAWN,"#8aa06a") else 9 if color==PAVE else 0, smooth=False)

    def bake(self):
        """Umgebungsverdeckung je Ecke per Strahlen, dann Mesh erzeugen."""
        bm = self.bm; bm.normal_update()
        # Surface tags only for broad faces. Tiny metal trim and painted
        # mullions must not receive the building-scale brick pattern.
        if self.floor and not self.name.startswith(('auto','baum','kombi','boot')):
            for f in bm.faces:
                if f.material_index!=0 or f.calc_area()<5:continue
                if abs(f.normal.z)<.06 and f.calc_center_median().z>1.3:
                    f.material_index=11
                elif f.normal.z>.98 and f.calc_center_median().z>3.1:
                    f.material_index=13
        tree = BVHTree.FromBMesh(bm)
        rnd = random.Random(1); dirs = []
        for i in range(28):
            u, a = (i + .5) / 28, i * 2.39996; q = math.sqrt(u); dirs.append((cos(a) * q, sin(a) * q, math.sqrt(1 - u)))
        me = bpy.data.meshes.new(self.name); cache, cols = {}, []
        bm.faces.ensure_lookup_table()
        for f in bm.faces:
            base = f[self.col]; cen = f.calc_center_median()
            for l in f.loops:
                if f.material_index == 2: cols.append((*base, 1)); continue
                n = l.vert.normal if f.smooth and l.vert.normal.length > .5 else f.normal
                p = l.vert.co.lerp(cen, 0.06) + n * 0.04
                key = (round(p.x, 1), round(p.y, 1), round(p.z, 1), round(n.x, 1), round(n.y, 1), round(n.z, 1)); ao = cache.get(key)
                if ao is None:
                    t = n.orthogonal().normalized(); b = n.cross(t); occ = 0
                    for x, y, z in dirs:
                        h = tree.ray_cast(p, t * x + b * y + n * z, self.ao)
                        if h[0] is not None: occ += 1 - (h[3] / self.ao) * .6
                    ao = cache[key] = 1 - self.dark * min(1, occ / 28 * 1.15)
                # Schatten leicht kühl statt schwarz
                cols.append((base[0] * ao, base[1] * (ao * .96 + .04), base[2] * (ao * .9 + .1), 1))
        for m in MATS: me.materials.append(m)
        bm.to_mesh(me)
        ca = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
        ca.data.foreach_set('color', [c for q in cols for c in q])
        me.color_attributes.active_color = ca; me.color_attributes.render_color_index = 0
        o = bpy.data.objects.new(self.name, me); scene.collection.objects.link(o)
        tris = sum(len(f.verts) - 2 for f in bm.faces); bm.free(); MODELS.append((o, tris)); print(f"  {self.name:12s} {tris:6d} Dreiecke  {time.time() - START:5.1f}s", flush=True)
        return o

# ═══ Wahrzeichen ══════════════════════════════════════════════════════════
def oper():
    m = Model('oper', 14); m.ground(47.4, 47.4, '#cfc6b3')
    # Podium mit umlaufender Lichtfuge und Freitreppe
    m.lathe([(22.6, G), (22.6, 1.5)], 0, -1, '#e2d9c6', 40, sx=1, sz=.94); m.lathe([(22.0, 1.5), (22.0, 1.75)], 0, -1, '#ffd9a0', 40, 2, sx=1, sz=.94, cap=False)
    m.lathe([(22.4, 1.75), (22.2, 2.5), (0.5, 2.52)], 0, -1, '#efe7d6', 40, sx=1, sz=.94, smooth=False)
    for i in range(6): m.box(24 - i * .7, .4, 1.1, 0, G + i * .4, 22.6 - i * .95, '#d9cfba')
    def shell(cx, cz, H, W, L, rot, s=1.0):
        c, q = cos(rot), sin(rot); y0 = 2.45; N = 7
        def raw(u, v):
            t = 2 * u - 1; rise = sin(min(1, v * 1.02) * pi / 2) ** .8
            rib = 1 + .035 * abs(sin((t * .5 + .5) * N * pi)) * v
            arch = max(0, 1 - abs(t) ** 1.55); y = H * rise * arch * rib
            x = W * (sin(v * pi / 2) ** .6) * (t * (1 - .12 * arch) ) * rib
            z = L * (v - .55) + (y / H) ** 1.7 * L * .42
            return x, y, z
        def fn(u, v):
            x, y, z = raw(u, v); return (cx + (x * c + z * q) * s, y0 + y * s, cz + (-x * q + z * c) * s)
        m.surf(lambda u, v: fn(1 - u, v), 28, 12, '#f6efe2', 0, tint=lambda u, v: '#f8f2e6' if int(v * 12) % 3 else '#ead9c4')
        inner = lambda u, v: tuple(a + b for a, b in zip(fn(u, v), (0, -.35, 0)))
        m.surf(inner, 28, 12, '#d8a184')
        m.tube([fn(i / 28, 1) for i in range(29)], .32 * s, '#fffaf0', 6)
        # verglaste Öffnung mit Sprossen, leicht zurückgesetzt
        def glass(u, v):
            a = raw(u, .9); return (cx + (a[0] * .97 * c + (a[2] * v + (L * .32) * (1 - v)) * q) * s, y0 + a[1] * v * .95 * s, cz + (-a[0] * .97 * q + (a[2] * v + (L * .32) * (1 - v)) * c) * s)
        m.surf(glass, 20, 8, '#5f8f9c', 5)
        for i in range(1, 10): m.tube([tuple(p + d for p, d in zip(glass(i / 10, j / 6), (0, 0, .12))) for j in range(7)], .1 * s, '#efe8da', 4, cap=False)
    shell(-7, -14, 15, 11, 13, pi); shell(-7, -7, 28, 13.5, 17, 0); shell(-7, 2, 21, 11.5, 14, 0); shell(-7, 9.5, 13.5, 9, 11, 0)
    shell(12.5, -10, 11, 7.5, 9, pi - .2); shell(12.3, -5, 19, 8.6, 12, -.16); shell(11.2, 2.2, 13, 7, 10, -.16)
    m.lathe([(4.6, G), (4.6, .55)], -18, 18.5, '#e8e0cf', 20, cap='#4f97a3'); m.lathe([(4.6, G), (4.6, .55)], 18, 18.5, '#e8e0cf', 20, cap='#4f97a3')
    for x, z in ((-21, -20), (21, -20), (-21.6, 11), (21.6, 11), (20, -13), (-16, -21.5)): m.tree(x, z, 1.25)
    for x in (-13, -6.5, 6.5, 13): m.cyl(.1, .08, 3.4, x, G, 23, '#3f5661', 6).dome(.3, x, 3.6, 23, '#fff0c8', 1, 8, 2, 2)
    m.bake()

def gaerten():
    m = Model('gaerten', 12); m.ground(47.4, 47.4, LAWN)
    m.lathe([(21.5, G), (21.5, .5), (20.6, .5), (20.6, .25)], 0, 0, '#ddd3bd', 36, cap='#4b95a2')
    m.box(5, .7, 9, 0, G, 19, '#e8e0cf')
    H, N = 6.1, 9
    for i in range(N):
        a, y = i * .72, G + .3 + i * H; r = 14.5 - i * .85; ox, oz = cos(a) * 2.6, sin(a) * 2.6; rc = r * .62
        m.lathe([(rc, y), (rc, y + H - .9)], 0, 0, '#86a9a6', 24, 4)
        m.lathe([(rc * .9, y + H - 1.5), (r * .93, y + H - .7), (r, y + H - .3), (r, y + H + .45), (r - .5, y + H + .45), (r - .55, y + H + .1)], ox, oz, '#f3ecdd', 30, cap='#7da45a')
        m.lathe([(r * .9, y + H - .82), (r * .9, y + H - .74)], ox, oz, '#ffd38c', 24, 2, cap=False)
        n = 13 - i // 2
        for k in range(n):
            b = k / n * TAU + a; q = r - .9; X, Z = ox + cos(b) * q, oz + sin(b) * q
            if hypot(X, Z) > rc + .9:
                if k % 3 == 0: m.tree(X * .97, Z * .97, .8 + m.r.random() * .35, y + H + .1)
                else: m.blob(.95 + m.r.random() * .55, X, y + H + .5, Z, m.r.choice(LEAF))
            if k % 2: # hängende Ranken
                m.blob(.75, ox + cos(b + .2) * (r + .05), y + H - .35, oz + sin(b + .2) * (r + .05), m.r.choice(LEAF), 1, 1.9)
    top = G + .3 + N * H
    m.lathe([(4.9, top), (4.9, top + 1.2)], 0, 0, '#f3ecdd', 24); m.dome(4.7, 0, top + 1.2, 0, '#8fc4c9', 1.25, 20, 5, 6)
    for k in range(8): m.tube([(cos(k / 8 * TAU) * 4.75 * cos(t), top + 1.2 + 5.95 * sin(t), sin(k / 8 * TAU) * 4.75 * cos(t)) for t in (0, .35, .7, 1.05, 1.4)], .1, '#fffaf0', 4)
    m.tube([(0, top + 7, 0), (0, top + 13, 0)], .18, '#e8c56a', 6, r1=.03)
    # Wasserfälle über drei Terrassen
    for a, y1, y0, r in ((1.35, 25, .5, 15.6), (3.6, 19, .5, 16.2), (5.4, 31, .5, 15.4)):
        m.surf(lambda u, v, a=a, y0=y0, y1=y1, r=r: (cos(a - u * .13) * (r + 1.5 - v * v * 1.6), y0 + (y1 - y0) * v, sin(a - u * .13) * (r + 1.5 - v * v * 1.6)), 3, 9, '#cfeaf0', 0, back='#cfeaf0', tint=lambda u, v: '#d9f1f5' if int(u * 3) % 2 else '#bfe2ea')
    # Lichtbäume an den Ecken
    for x, z, h in ((-19, -19, 21), (19, -18, 17), (-18.5, 18.5, 14), (19, 18.5, 19)):
        m.lathe([(1.5, G), (.8, h * .3), (.7, h * .62), (1.1, h * .8)], x, z, '#8c5a78', 10)
        for k in range(12):
            b = k / 12 * TAU; m.tube([(x + cos(b) * .8, h * .68, z + sin(b) * .8), (x + cos(b) * 1.5, h * .86, z + sin(b) * 1.5), (x + cos(b) * 4.3, h, z + sin(b) * 4.3)], .11, '#a86f8e', 4, r1=.06, cap=False)
        m.lathe([(4.2, h - .06), (4.45, h + .12), (4.2, h + .2)], x, z, '#ffc9e6', 20, 2, cap='#6f9c5b')
        for k in range(5): m.blob(.8, x + cos(k * 1.3) * .8, h * (.12 + k * .1), z + sin(k * 1.3) * .8, m.r.choice(LEAF))
    m.bake()

def leuchtturm():
    m = Model('leuchtturm', 10); m.ground(31.4, 31.4, '#a8b07c')
    for k in range(26):
        b = k * 2.4; q = 6 + (k % 5) * 1.35; m.blob(2 + m.r.random() * 1.6, cos(b) * q, .5, sin(b) * q - 1, m.r.choice(['#8f897d', '#7d786e', '#a19a8b']), 1, .75, .28)
    m.lathe([(8.4, G), (7.4, 3.4), (7.4, 3.9)], 0, -1, '#b7ae9c', 24, cap='#d3c8b2')
    prof = [(5.4 - 2.7 * (i / 28) ** .62, 3.9 + i * 1.62) for i in range(29)]
    m.lathe(prof, 0, -1, '#ffffff', 32, tint=lambda u, y: '#f5efe2' if ((u + y / 23) * 2) % 1 < .5 else '#e2662f')
    for i in range(9): # Fenster folgen der Wendeltreppe
        a, y = i * .9 + .3, 7 + i * 4.6; r = 5.4 - 2.7 * ((y - 3.9) / 45.4) ** .62
        m.box(1.1, 1.9, .5, sin(a) * r, y, -1 + cos(a) * r, '#3f5661', 0, rot=a).box(.75, 1.5, .62, sin(a) * r, y + .2, -1 + cos(a) * r, '#ffdc9a', 2, rot=a)
    y = 49.2
    m.lathe([(2.7, y), (4.9, y + 1.5), (4.9, y + 2)], 0, -1, '#3f5661', 28)
    for k in range(20): b = k / 20 * TAU; m.tube([(cos(b) * 4.7, y + 2, -1 + sin(b) * 4.7), (cos(b) * 4.7, y + 3.1, -1 + sin(b) * 4.7)], .06, '#f5efe2', 4, cap=False)
    m.tube([(cos(k / 28 * TAU) * 4.7, y + 3.1, -1 + sin(k / 28 * TAU) * 4.7) for k in range(29)], .09, '#f5efe2', 4)
    m.cyl(2.5, 2.5, .9, 0, y + 2, -1, '#e8dfcc', 20).cyl(1.5, 1.5, 3.6, 0, y + 2.9, -1, '#fff3c4', 14, 2)
    for k in range(10): b = k / 10 * TAU; m.tube([(cos(b) * 2.45, y + 2.9, -1 + sin(b) * 2.45), (cos(b) * 2.45, y + 6.6, -1 + sin(b) * 2.45)], .1, '#3f5661', 4, cap=False)
    m.lathe([(3.1, y + 6.5), (3.1, y + 6.9), (2.6, y + 7.7), (1.5, y + 8.9), (.4, y + 9.6), (.3, y + 10.4)], 0, -1, '#2f8f83', 20); m.dome(.5, 0, y + 10.4, -1, '#e8c56a', 1.2, 10); m.tube([(0, y + 10.8, -1), (0, y + 14, -1)], .08, '#e8c56a', 5, r1=.02)
    # Wärterhaus, Weg und Steg
    m.box(7.6, 3.6, 5.4, 9.4, G, 8.2, '#efe6d4', 1, bev=.08)
    m.surf(lambda u, v: (5.2 + u * 8.4, 6.2 - abs(v - .5) * 4.8, 11.5 - v * 6.6), 1, 2, '#b4523c', back='#8c4030', smooth=False)
    for sx in (5.6, 13.2): m.face([(sx, 3.8, 10.9), (sx, 3.8, 5.5), (sx, 6.1, 8.2)][::1 if sx > 9 else -1], '#efe6d4')
    m.box(.9, 2.4, .9, 11.6, 4.6, 7.4, '#8c5a48', bev=.06).box(1.2, 2.3, .2, 8, G, 10.95, '#2f8f83').box(1.1, 1.2, .15, 11, 1.4, 10.95, '#ffdc9a', 2)
    m.surf(lambda u, v: (-1.2 + u * 2.4 + sin(v * 3) * 1.4, G + .05, 15.6 - v * 9), 1, 8, '#d3c8b2')
    m.tree(-11.5, 10.5, 1.1).tree(-12.5, -11.5, 1.4).tree(12.5, -11, 1.2)
    m.bake()

def mondkraft():
    m = Model('mondkraft', 14); m.ground(47.4, 47.4, '#c6bda9')
    m.lathe([(22, G), (22, 2.4), (20.6, 2.4), (20.6, 1.5)], 0, 0, '#ddd4c1', 44, cap='#3f8a99')
    m.lathe([(21.95, 2.0), (22.08, 2.1), (21.95, 2.2)], 0, 0, '#9fe6ff', 44, 2, cap=False)
    # Mondsichel: geschwungener Körper, der zu den Spitzen hin ausläuft
    cy, R, a0 = 24.5, 18.5, -2.45
    def moon(w, q, ins=0):
        def fn(u, v):
            a = a0 + v * 4.9; k = max(.02, cos(a / 4.9 * pi)) ** .8; b = u * TAU
            r = R + (cos(b) * w - w * .9 - ins) * k; return (sin(a) * r, cy - cos(a) * r, sin(b) * q * k)
        return fn
    m.surf(moon(3.6, 2.7), 14, 40, '#f4ead0', tint=lambda u, v: '#f7efda' if int(v * 40) % 4 else '#dccba0', closed=True)
    for s in (-1, 1): m.tube([(lambda a: (sin(a) * (R - 3.2 * max(.02, cos(a / 4.9 * pi)) ** .8), cy - cos(a) * (R - 3.2 * max(.02, cos(a / 4.9 * pi)) ** .8), s * 2.62 * max(.02, cos(a / 4.9 * pi)) ** .8))(a0 + i / 36 * 4.9) for i in range(37)], .2, '#ffe9a8', 5, 2)
    # schwebender Kern mit Turbinenringen
    for r, t in ((8.2, .42), (6.6, .3)): m.tube([(cos(k / 36 * TAU) * r, cy + 3 + sin(k / 36 * TAU) * r, 0) for k in range(37)], t, '#3f5661' if r > 7 else '#e8c56a', 6)
    for k in range(9):
        a = k / 9 * TAU; m.surf(lambda u, v, a=a: (cos(a + (u - .5) * .5 + v * .35) * (1.6 + v * 4.8), cy + 3 + sin(a + (u - .5) * .5 + v * .35) * (1.6 + v * 4.8), (u - .5) * 1.6), 2, 5, '#dfe8ea', back='#b9c6ca')
    m.dome(1.9, 0, cy + 3, 0, '#bdf0ff', 1, 14, 2, 4); m.lathe([(.02, cy + 1.1), (1.2, cy + 1.6), (1.9, cy + 3)], 0, 0, '#bdf0ff', 14, 2)
    for a in (0, pi / 2 + .35, pi, -.35 + pi / 2): m.tube([(cos(a) * 8.2, cy + 3 - abs(sin(a)) * 16.4, 0), (cos(a) * 14.6, cy + 1.5 - abs(sin(a)) * 14.5, 0)], .28, '#3f5661', 6)
    # Fuß, Maschinenhaus, Zulaufrohre
    m.lathe([(7.4, 1.4), (6.2, 3.4), (3.4, 5.4), (3, 7)], 0, 0, '#e8dfcc', 24, sz=.8)
    m.box(15, 4.6, 7.5, 0, 1.4, -14, '#dfe0d8', 1, '#8aa06a', bev=.12).box(11, 1.2, 5, 0, 6, -14, '#5b6670', bev=.1)
    for k in range(6):
        a = pi * (.09 + k * .165); X, Z = cos(a) * 14.5, sin(a) * 14.5
        m.lathe([(2.1, 1.3), (2.1, 3.6), (1.7, 4.1)], X, Z, '#2f8f83', 14, cap='#235f58'); m.lathe([(1.2, 4.1), (1.25, 4.35)], X, Z, '#9fe6ff', 12, 2); m.tube([(X * .87, 2.4, Z * .87), (X * .62, 2.8, Z * .62), (X * .42, 3.2, Z * .35)], .5, '#5b8388', 7)
    m.box(4, .5, 6, 0, 2, 20.6, '#e8dfcc')
    for x, z in ((-21.5, 21.5), (21.5, 21.5), (-21.5, -21.5), (21.5, -21.5)): m.tree(x, z, 1.2)
    m.bake()

def sperrwerk():
    m = Model('sperrwerk', 11); m.ground(47.4, 31.4, '#b3ac9d')
    for x in (-18.6, -6.2, 6.2, 18.6):
        m.box(3.4, 11, 24, x, -2, 0, '#ddd5c5', bev=.35)
        def sail(u, v, x=x): # geschwungener Turm
            a = u * TAU; k = 1 - v * .72; return (x + cos(a) * 1.55 * (1 - .25 * v), 9 + v * 19, -7 + sin(a) * 6.2 * k + (v ** 2) * 7.5)
        m.surf(lambda u, v: sail(1 - u, v), 16, 10, '#f3ecdd', closed=True); m.blob(1.2, x, 28, .5, '#f3ecdd', 2, .5, 0)
        m.box(.5, .5, .5, x, 28.7, .5, '#ff4a33', 2); m.box(.3, 7, .3, x, 14, 3.05 - 5.2, '#ffd9a0', 2)
        m.tube([(x + s * 1.9, 5.4, 8) for s in (-1, 1)], 1.3, '#e2662f', 14)
    for x in (-12.4, 0, 12.4): # Segmenttore, halb gehoben
        gate = lambda u, v, x=x, o=0: (x - 4.4 + u * 8.8, 5.4 + sin(-1.05 + v * .95) * (11.5 + o), 8 - cos(-1.05 + v * .95) * (11.5 + o))
        m.surf(lambda u, v: gate(1 - u, v, o=.35), 6, 7, '#2f8f83'); m.surf(lambda u, v: gate(u, v), 6, 7, '#3fa596')
        for u in (0, .33, .66, 1): m.tube([gate(u, v / 7, o=.5) for v in range(8)], .2, '#efe8da', 4)
        for s in (-3.9, 3.9): m.tube([(x + s, 5.4, 8), gate(.5 + s / 8.8, .25)], .32, '#e2662f', 6); m.tube([(x + s, 5.4, 8), gate(.5 + s / 8.8, .85)], .32, '#e2662f', 6)
    m.box(46.6, .9, 5.4, 0, 9, 9, '#cfc7b6', top='#4d5254', bev=.1)
    for z in (6.5, 11.5):
        m.box(46.6, .12, .12, 0, 10.9, z, '#efe8da')
        for i in range(24): m.box(.12, 1, .12, -23 + i * 2, 9.9, z, '#efe8da')
    for i in range(6): m.cyl(.1, .07, 4.6, -20 + i * 8, 9.9, 11.3, '#3f5661', 6).dome(.32, -20 + i * 8, 14.4, 11.3, '#ffe2ae', 1, 8, 2, 2)
    m.box(9, 5, 5, -17, 9.9, -11, '#8fa8ad', 4, '#5b6670', bev=.1)
    m.bake()

def wind():
    m = Model('wind', 5); m.ground(15.4, 15.4, LAWN)
    m.lathe([(2.4, G), (2.2, .6)], 0, 0, '#cfc7b6', 18); m.lathe([(1.05, .5), (.8, 9), (.62, 18), (.5, 25.4)], 0, 0, '#f4f0e8', 16)
    m.box(1.5, 1.5, 4.2, 0, 25.4, .1, '#ece7dc', bev=.35).box(.25, .25, .25, 0, 26.9, -1.2, '#ff4a33', 2)
    m.box(1.1, 2.1, .2, 0, .6, .95, '#5b6670'); m.box(1.8, 1.7, 1.4, 4.4, G, -3, '#8f9ea1', bev=.08)
    for x, z in ((-5, 4.5), (-4.4, -5), (5.6, 4)): m.blob(.9, x, .6, z, m.r.choice(LEAF))
    m.box(2.35,.085,6.42,0,G,4.35,'#9b9686',9)
    for i in range(4):m.box(1.43,.12,.34,0,G+i*.096,2.38-i*.31,'#9c9b94')
    for i in range(2):
        m.cyl(.932-i*.196,.928-i*.196,.13,0,4.59+i*8.15,0,'#b7b7af',18)
    for j in range(6):m.box(1.55,.055,.05,4.4,.82+j*.12,-2.283,'#536164')
    for side in (-1,1):
        m.tube([(side*.72,.55,2.65),(side*.72,1.36,2.65),(side*.72,1.52,1.38)],.042,'#606b71',6)
        m.box(.12,.58,.21,side*.74,25.9,-1.23,'#4e616a')
    m.bake()
    r = Model('rotor', 1.5, .4); r.lathe([(.02, 0), (.5, .15), (.72, .6), (.72, 1.0)], 0, 0, '#ece7dc', 12)
    for v in r.bm.verts: v.co = Vector((v.co.x, -(0.9 - v.co.z), -v.co.y)) # Nabe nach vorn drehen
    for i in range(3):
        a = i * TAU / 3
        def blade(u, v, a=a):
            w = (.42 + .5 * sin(min(1, v * 3.2) * pi / 2)) * (1 - v * .82); t = (1 - v) * .55; b = u * TAU; px, pz = cos(b) * w, sin(b) * .16 * (1.3 - v)
            q, z = px * cos(t) - pz * sin(t), px * sin(t) + pz * cos(t); l = .5 + v * 11.2; return (cos(a) * l - sin(a) * (q + w * .4), sin(a) * l + cos(a) * (q + w * .4), .45 + z + v * v * .5)
        r.surf(blade, 8, 12, '#f7f4ec', tint=lambda u, v: '#e2502f' if .8 < v < .93 else '#f7f4ec', closed=True)
    r.bake()

# ═══ Hochhäuser (Stufen 4 und 5, Grundstück 15 oder 31 m breit) ═══════════
def base(m, W, col=PAVE):
    m.ground(W, 23, col)
    m.tree(-W / 2 + 1.8, 9.6, .95).tree(W / 2 - 1.8, 9.6, 1.05)

def entry(m, x, z, w=5):
    for side in (-1,1):
        m.cyl(.113,.115,3.32,x+side*(w*.5+.35),G,z+1.97,'#54646c',9)
        m.box(.08,2.45,.14,x+side*.867,G,z+.21,'#455764')
        m.box(.041,.6,.11,x+side*.14,G+.83,z+.3,'#c7c3b0')
    m.box(w+.59,.135,2.45,x,G,z+1.275,'#a5a49d',9)
    m.box(1.68,2.44,.076,x,G,z+.2,'#304450',12)
    m.box(.082,2.43,.12,x,G,z+.244,'#49575d')
    for j in range(7):m.box(.058,.136,2.26,x+(j-3)*w/6,G+3.578,z+1.16,'#9ea2a1')
    m.box(w, 3, .3, x, G, z, '#7fa3ab', 3).box(w + 1.8, .28, 2.6, x, G + 3.3, z + 1.1, '#efe8da', bev=.06).box(w + 1.6, .06, .1, x, G + 3.24, z + 2.35, '#ffd9a0', 2)

def twist(m, x, z, s, h, glass, turn, frame='#e8ecec'):
    """Verdrehter Glasturm mit hellen Kanten und Geschossbändern."""
    n = 22; P = lambda k, v, q=1.0: (lambda a, r: (x + sin(a) * r, G + 3.5 + v * h, z + cos(a) * r))(k * pi / 2 + pi / 4 + v * turn, s * .7071 * q * (1 - v * .12))
    for k in range(4):
        def side(u, v, k=k): p, q = P(k, v), P(k + 1, v); return tuple(a + (b - a) * u for a, b in zip(p, q))
        m.surf(side, 3, n, glass, 4, uv=(s, h)); m.tube([P(k, i / n, 1.01) for i in range(n + 1)], .28, frame, 4)
    for f in range(1, 7):
        v = f / 7; ps = [P(k, v, 1.03) for k in range(5)]
        for k in range(4): m.tube([ps[k], ps[k + 1]], .2, frame, 4, cap=False)
    m.face([P(k, 1) for k in range(4)], '#5f6b6e'); top = [P(k, 1, 1.02) for k in range(5)]
    for k in range(4): m.tube([top[k], top[k + 1]], .35, '#fff0cf', 4, 2)
    m.tube([(x, G + 3.5 + h, z), (x, G + 3.5 + h + 11, z)], .3, '#d7d2c6', 6, r1=.04).box(.45, .45, .45, x, G + h + 14.4, z, '#ff4a33', 2)

def buero(v, lvl, wide):
    W = 31 if wide else 15; m = Model(f"O1{lvl}{v}{'w' if wide else ''}", 9); base(m, W); fl = (23 if lvl == 4 else 32) + v * 2; h = fl * 3.5
    if v == 0:
        if wide:
            m.box(27, 3.5, 13, 0, G, -1.5, '#e4ddcf', 3, '#7f8a86', bev=.05); twist(m, -7.6, -1.5, 10.4, h, '#7fa9b8', pi / 2); twist(m, 7.6, -1.5, 10.0, h * .74, '#8fb4b0', -pi / 2)
            m.box(8, 3.2, 3.4, 0, G + 3.5 + h * .42, -1.5, '#a9c4ca', 4, '#efe8da')
        else: m.box(11.6, 3.5, 12.6, 0, G, -1.5, '#e4ddcf', 3, '#7f8a86', bev=.05); twist(m, 0, -1.5, 9.9, h, '#7fa9b8', pi / 2)
        entry(m, 0, 5.1)
    elif v == 1: # gewölbter Rundturm mit Rautennetz
        sx, r = (2.0, 6.4) if wide else (1.0, 6.3); R = lambda t: r * (.86 + .2 * sin(min(1, t * 1.15) * pi * .8)) * (1 - max(0, t - .72) ** 1.6 * 4.2)
        n = 24; m.lathe([(max(.4, R(i / n)), G + i / n * h) for i in range(n + 1)], 0, -1.5, '#83b0a8', 28, 4, sx=sx)
        S = 10 if not wide else 14
        for d in (-1, 1):
            for k in range(S): m.tube([(sin(k / S * TAU + d * t / 24 * 2.4) * (max(.4, R(t / 24)) + .1) * sx, G + t / 24 * h, -1.5 + cos(k / S * TAU + d * t / 24 * 2.4) * (max(.4, R(t / 24)) + .1)) for t in range(0, 25, 2)], .17, '#f1efe6', 3, cap=False)
        m.lathe([(R(1) + .3, G + h - .5), (R(1) + .3, G + h + .4)], 0, -1.5, '#ffe6b4', 20, 2, sx=sx, cap='#5f6b6e'); m.tube([(0, G + h, -1.5), (0, G + h + 9, -1.5)], .25, '#d7d2c6', 6, r1=.04)
        entry(m, 0, 5.2)
    else: # gestaffelter Turm mit Dachgärten und Lichtkrone
        bw, n = W - 3.5, 5; y = G
        for i in range(n):
            q = 1 - i * .13; hh = h * (.3, .24, .19, .15, .12)[i]; w, d, ox = bw * q, 13 * (1 - i * .1), (-1) ** i * (1.0 if wide else .3) * min(i, 1)
            m.box(w, hh, d, ox, y, -1.5, '#b3a58c' if i % 2 else '#8a9aa3', 4, '#7da45a')
            nf = max(3, round(w / 3.4))
            for k in range(nf + 1):
                X = ox - w / 2 + k * w / nf
                for zz in (-1.5 + d / 2 + .08, -1.5 - d / 2 - .08): m.box(.34, hh, .34, X, y, zz, '#efe6d2')
            for k in range(4):
                for xx in (-w / 2 - .08, w / 2 + .08): m.box(.3, hh, .3, ox + xx, y, -1.5 - d / 2 + (k + .5) * d / 4, '#efe6d2')
            y += hh; m.box(w + .5, .7, d + .5, ox, y - .5, -1.5, '#efe6d2', top='#7da45a')
            if i < n - 1:
                for k in range(3 + wide * 3): m.blob(.6, ox - w * .44 + k * w * .88 / (2 + wide * 3), y + .4, -1.5 + d / 2 - .35, m.r.choice(LEAF))
        m.box(w * .8, 4, d * .8, ox, y, -1.5, '#ffe6b4', 2, '#efe6d2'); m.box(w * .86, .5, d * .86, ox, y + 4, -1.5, '#efe6d2'); m.tube([(ox, y + 4, -1.5), (ox, y + 14, -1.5)], .28, '#e8c56a', 6, r1=.03)
        entry(m, 0, 5.1)
    m.bake()

def wohnen(v, lvl, wide):
    W = 31 if wide else 15; m = Model(f"R1{lvl}{v}{'w' if wide else ''}", 7); base(m, W, LAWN); fl = (13 if lvl == 4 else 18) + v; F = 3.1; bw = W - 4
    m.surf(lambda u, q: (-W / 2 + .5 + u * (W - 1), G + .05, 11 - q * 4.6), 6, 2, PAVE, smooth=False)
    if v == 0: # Wellenbalkone
        m.box(bw - 1.6, fl * F, 9.6, 0, G, -1.6, '#cbb9a0', 1, '#8aa06a'); N = 36 if wide else 26
        for f in range(1, fl + 1):
            y = G + f * F; ph = f * .55
            def edge(k, e=0, ph=ph):
                a = k / N * TAU; c, s = cos(a), sin(a); q = (abs(c) ** 5 + abs(s) ** 5) ** -.2; w = .45 * sin(a * (5 if wide else 3) + ph)
                return (c * q * (bw / 2 - .15 + w - e), -1.6 + s * q * (5.6 + w - e))
            ps = [edge(-k) for k in range(N)]; qs = [edge(-k, .22) for k in range(N)]
            m.face([(p[0], y, p[1]) for p in ps], '#efe6d6'); m.face([(p[0], y - .28, p[1]) for p in reversed(ps)], '#d9cdb8')
            for k in range(N):
                a, b = ps[k], ps[(k + 1) % N]; m.face([(a[0], y - .28, a[1]), (b[0], y - .28, b[1]), (b[0], y + (.1 if f < fl else .7), b[1]), (a[0], y + (.1 if f < fl else .7), a[1])], '#fbf6ea', smooth=True)
                if f < fl and k % 2 == 0:
                    c, d = qs[k], qs[(k + 2) % N]; m.face([(c[0], y, c[1]), (d[0], y, d[1]), (d[0], y + .95, d[1]), (c[0], y + .95, c[1])], '#8fb7bd')
        y = G + fl * F; m.box(bw * .4, 2.8, 4.6, 0, y, -2.4, '#e4ddcf', 1, '#8e8a82')
        for k in range(4 + wide * 4): m.blob(.8, (k / (3 + wide * 4) - .5) * (bw - 2.5), y + .5, 1.9, m.r.choice(LEAF))
    elif v == 1: # versetzte Kuben mit Dachgärten
        n = 5; y = G
        for i in range(n):
            hh = round(fl * F / n / F) * F; ox = (.0, 1.0, -1.0, .8, -.5)[i] * (2.2 if wide else .55); oz = -1.4 + (.5, -.5, .4, -.4, 0)[i]; w = bw - (3.6 if wide else 1.3) - i * .35; d = 11 - i * .4
            m.box(w, hh - .5, d, ox, y + .5, oz, ('#c98a68', '#e8dcc6', '#a9b9b6', '#d8b48a', '#efe6d4')[i], 1, '#8aa06a').box(w - .7, .5, d - .7, ox, y, oz, '#4d5254')
            m.box(w + .24, .35, d + .24, ox, y + hh - .3, oz, '#f7f0e2', top='#8aa06a')
            for f in range(1, round(hh / F)):
                for k in range(1 + wide * 2):
                    X = ox + (k - wide) * w / 3 + (w * .18 if f % 2 else -w * .18) * (1 if not wide else .3)
                    m.box(3.2, .16, 1.4, X, y + .5 + f * F, oz + d / 2 + .7, '#f7f0e2').box(3.2, .85, .07, X, y + .6 + f * F, oz + d / 2 + 1.36, '#8fb7bd')
                    if m.r.random() < .5: m.blob(.42, X + 1, y + 1.1 + f * F, oz + d / 2 + 1, m.r.choice(LEAF))
            y += hh
            for k in range(2 + wide * 2): m.blob(.7, ox + (k / (1 + wide * 2) - .5) * (w - 1.4), y + .3, oz + d / 2 - .5, m.r.choice(LEAF))
        m.tree(-1.5, -2, .7, y).tree(1.8, -3, .8, y)
    else: # Backstein-Zwillinge mit Rahmenraster und verbindender Dachbrücke
        h = fl * F; tw = bw * .43
        for s, hh in ((-1, h), (1, h - 4 * F)):
            X = s * bw * .275; m.box(tw, hh, 11.4, X, G, -1.6, '#b5674c' if s < 0 else '#c9a184', 1, '#8e8a82'); n = max(2, round(tw / 2.6))
            for k in range(n + 1): m.box(.3, hh + .5, .35, X - tw / 2 + k * tw / n, G, 4.2, '#f1e7d5' if s > 0 else '#8a4632')
            for f in range(3, fl, 3):
                if f * F < hh: m.box(tw + .3, .3, 11.7, X, G + f * F, -1.6, '#f1e7d5')
            m.box(tw + .5, .7, 11.9, X, G + hh, -1.6, '#f1e7d5', top='#7da45a')
            for k in range(2 + wide): m.blob(.7, X + (k - .5 - wide * .5) * 2.2, G + hh + 1, 2.8, m.r.choice(LEAF))
            m.cyl(1.05, 1.05, 2.1, X, G + hh + 1.6, -4, '#8c6a4c', 10).lathe([(1.25, G + hh + 3.7), (.05, G + hh + 4.7)], X, -4, '#5b6670', 10)
        for q in (.38, .68): m.box(bw * .16, 2.7, 4.4, 0, G + round(fl * q) * F, -1.6, '#9cc0c6', 4, '#efe8da')
    entry(m, 0 if v != 2 else -bw * .275, 4.35 if v != 2 else 4.4, 3 if not wide else 4.4)
    m.bake()

# ═══ Natur, Laternen, Fahrzeuge ═══════════════════════════════════════════
def natur():
    m = Model('baum0', 2.2, .75)
    m.tube([(0,-.55,0),(0,6.45,0)],.21,'#544438',6,r1=.034,cap=False)
    for i in range(10):
        y=.95+.534*i; r=2.14-i*.185
        ring=[]
        for j in range(16):
            a=.57*i+TAU*j/16
            length=r*m.r.uniform(.78,1.04)*(1 if j%2 else .65)
            ring.append((sin(a)*length,y+(.28 if j%2==0 else -.12)+m.r.uniform(-.17,.17),cos(a)*length))
        for j,a in enumerate(ring):
            b=ring[(j+1)%16]
            m.face([a,b,(0,y+1.6-i*.07,0)],m.r.choice(['#355a43','#385d44','#446949','#3a6146']))
            m.face([b,a,(0,y+.43,0)],'#263f33')
    m.bake()
    m = Model('baum1', 2.4, .76)
    m.tree(0,0,1.15,0,'#52783e')
    m.bake()
    m = Model('laterne', 2, .4, False); m.lathe([(.2, -.6), (.17, .5), (.08, .9), (.06, 4.9)], 0, 0, '#3f4a50', 6)
    m.tube([(0, 4.85, 0), (0, 5.2, .35), (0, 5.25, 1.1)], .05, '#3f4a50', 4); m.box(.26, .1, .8, 0, 5.18, 1.25, '#3f4a50').box(.2, .06, .62, 0, 5.12, 1.25, '#ffe2ae', 2)
    m.bake()

def fahrzeuge():
    def wheels(m, zs, w, r=.36):
        for z in zs:
            for s in (-1, 1): m.tube([(s * (w / 2 - .24), r, z), (s * (w / 2 + .02), r, z)], r, '#24282a', 10); m.tube([(s * w / 2, r, z), (s * (w / 2 + .05), r, z)], r * .55, '#c3c8c9', 8)
    def lights(m, l, w, y):
        for s in (-1, 1): m.box(.42, .17, .08, s * w * .34, y, l / 2, '#fff3cf', 2).box(.4, .15, .08, s * w * .35, y, -l / 2, '#ff4a33', 2)
    verkehr()
    m = Model('auto1', 2, .55); wheels(m, (-2.9, -1.8, 2.6), 2.3, .48); lights(m, 8.1, 2.3, .85)
    m.box(2.3, 2.1, 2.1, 0, .55, 2.95, '#ffffff', bev=.2).box(2.34, .75, 1.3, 0, 1.65, 3.2, '#2b3a42').box(2.05, .8, .1, 0, 1.6, 3.98, '#2b3a42').box(2.4, 2.7, 5.7, 0, .85, -1.15, '#ece6d9', bev=.08).box(2.2, .4, 7.4, 0, .45, 0, '#33393c')
    for side in (-1,1):
        for i in range(16):m.box(.035,2.38,.05,side*1.21,1,-3.78+i*.345,'#c7c7bc')
        m.box(.05,.074,5.63,side*1.22,1,-1.15,'#cb7349')
        m.box(.13,.41,.19,side*1.24,2.04,3.8,'#252d30')
    for i in range(4):m.box(1.41,.054,.072,0,.98+i*.14,4.01,'#354148')
    for x in (-.98,-.31,.31,.98):
        m.box(.047,2.47,.049,x,.963,-4.019,'#667579')
        for y in (1.09,2.87):m.box(.14,.125,.095,x,y,-4.04,'#82888a')
    m.box(2.36,.108,.073,0,.94,-4.052,'#ab554a')
    m.box(2.26,.084,.085,0,3.45,-4.06,'#bf7550')
    m.box(2.28,.13,1.8,0,2.64,2.89,'#d7dcde',bev=.045)
    m.bake()
    m = Model('auto2', 2, .5); wheels(m, (-3.4, 3.2), 2.5, .48); lights(m, 10.56, 2.4, .8)
    m.box(2.52, 2.75, 10.5, 0, .4, 0, '#ffffff', bev=.18).box(2.58, 1.0, 9.5, 0, 1.55, 0, '#2f4048', 2).box(2.2, 1.3, .1, 0, 1.4, 5.24, '#2f4048').box(1.5, .3, .08, 0, 2.75, 5.26, '#ffc75a', 2).box(1.6, .35, 3, 0, 3.15, -1, '#d8d2c4', bev=.08)
    for side in (-1,1):
        for j in range(8):m.box(.08,1.03,.095,side*1.295,1.54,-4.41+j*1.26,'#1d292f')
        m.box(.08,.15,9.78,side*1.28,1.22,0,'#435f65')
    for z in (-2.2, 2.2):
        m.box(.08,2.12,1.25,1.3,.52,z,'#1b2c33')
        m.box(.1,2.12,.065,1.31,.52,z,'#a5acae')
    m.box(2.12,.31,.16,0,2.68,-5.22,'#202d31')
    m.bake()
    m = Model('auto3', 2, .5); lights(m, 21.2, 2.3, .8)
    for z in (-7.2, 0, 7.2): m.box(2.42, 2.65, 6.75, 0, .45, z, '#ffffff', bev=.2).box(2.48, 1.1, 5.9, 0, 1.45, z, '#2f4048', 2).box(2.0, .5, 3.6, 0, .02, z, '#33393c').box(1.4, .3, 4, 0, 3.1, z, '#d9d3c5', bev=.06)
    for z in (-3.6, 3.6): m.box(2.0, 2.4, .7, 0, .55, z, '#33393c')
    m.box(2.0, 1.2, .1, 0, 1.5, 10.6, '#2f4048').tube([(0, 3.3, 0), (0, 3.9, .8), (0, 4.6, 0)], .06, '#5b6670', 4).box(1.7, .08, .2, 0, 4.6, 0, '#5b6670'); m.bake()
    m = Model('auto4', 2, .55); wheels(m, (-2.5, 2.4), 2.4, .5); lights(m, 8.1, 2.3, .9)
    m.box(2.42, 2.2, 7.95, 0, .5, 0, '#d13a28', bev=.15).box(2.46, .8, 1.7, 0, 1.65, 2.7, '#2b3a42').box(2.46, .22, 7.6, 0, 1.2, 0, '#f4eee0').box(1.6, .3, .45, 0, 2.7, 3.1, '#6fb2ff', 2)
    for side in (-1,1):
        for j in range(3):
            m.box(.055,1.42,1.65,side*1.217,1.09,-2.841+j*1.812,'#a5afae')
            for k in range(7):m.box(.072,.029,1.645,side*1.229,1.18+k*.19,-2.841+j*1.812,'#798488')
        m.box(.38,.16,.3,side*.894,2.744,3.29,'#4797e3',2)
    for s in (-.35, .35): m.box(.1, .14, 6.6, s, 3.0, -.5, '#d8d2c4')
    for i in range(8): m.box(.7, .08, .1, 0, 3.02, -3.4 + i * .8, '#d8d2c4')
    m.bake()
    m = Model('auto5', 3, .5) # Fähre
    def hull(u, v):
        t = 2 * u; s = 1 if t <= 1 else -1; q = t if t <= 1 else 2 - t; w = 3.4 * min(1, (1.02 - q) * 2.6) ** .6 * (.72 + .28 * v); return (s * w if q < 1 else 0, -.8 + v * 2.4, -10.8 + q * 21.8 * (.95 + .05 * v))
    m.surf(lambda u, v: hull(1 - u, v), 28, 3, '#ffffff', tint=lambda u, v: '#33505c' if v < .34 else '#ffffff')
    m.face([(p[0], 1.35, p[2]) for p in (hull(1 - i / 28, 1) for i in range(29))], '#c9ab80'); m.face([(3.35, -.8, -10.3), (-3.35, -.8, -10.3), (-3.4, 1.6, -10.8), (3.4, 1.6, -10.8)], '#ffffff')
    m.box(5.2, 2.4, 11, 0, 1.4, -2.6, '#f4eee0', 3, bev=.1).box(5.6, .2, 12, 0, 3.8, -2.6, '#ffffff').box(4.0, 2, 4.4, 0, 4, .4, '#f4eee0', 3, bev=.1).box(4.4, .2, 4.9, 0, 6, .4, '#ffffff')
    m.lathe([(.8, 4), (.65, 6.6)], 0, -5, '#f0562f', 12, cap='#33393c', sz=1.4).tube([(0, 6.2, 0), (0, 9.4, -.3)], .08, '#5b6670', 5).box(.25, .25, .25, 0, 9.4, -.3, '#fff3cf', 2)
    for s in (-1, 1):
        for z in (-6, -3, 0): m.tube([(s * 2.75, 2.1, z - .9), (s * 2.75, 2.1, z + .9)], .3, '#e2662f', 6)
    m.bake()

print("Modelle:")
oper(); gaerten(); leuchtturm(); mondkraft(); sperrwerk(); wind()
for lvl in (4, 5):
    for v in range(3):
        for wide in (0, 1): buero(v, lvl, wide); wohnen(v, lvl, wide)
exec(compile((ROOT/'flutwerk_strasse.py').read_text('utf8'),'flutwerk_strasse.py','exec'))
natur(); fahrzeuge()
for teil in ('flutwerk_haeuser.py', 'flutwerk_dienste.py', 'flutwerk_leben.py', 'flutwerk_skyline.py'):
    if (ROOT / teil).exists(): exec(compile((ROOT / teil).read_text('utf8'), teil, 'exec'))

# ── Export: alle Modelle liegen im Ursprung, das Spiel findet sie über den Namen ──
out = ROOT / 'public' / 'models'; out.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.gltf(filepath=str(out / 'flutwerk.glb'), export_format='GLB', export_yup=True, export_animations=False, export_materials='EXPORT', export_vertex_color='ACTIVE', export_all_vertex_colors=False)
print("Dreiecke gesamt", sum(t for _, t in MODELS), "GLB", round((out / 'flutwerk.glb').stat().st_size / 1e6, 2), "MB")

import os, sys
if os.environ.get('NUR_GLB'): print(f'Fertig in {time.time() - START:.0f}s (ohne Bilder)'); sys.exit(0)
# ── Schaubild: Modelle nebeneinander aufstellen, rendern, .blend sichern ──
obj = {o.name: o for o, _ in MODELS}
def place(rows):
    y = 0
    for names, gap, dy in rows:
        for i, n in enumerate(names): obj[n].location = ((i - (len(names) - 1) / 2) * gap, y, 0)
        y += dy
place([(['oper', 'gaerten', 'leuchtturm', 'mondkraft', 'sperrwerk', 'wind'], 56, 75), (['O150', 'O150w', 'O151', 'O151w', 'O152', 'O152w', 'R150', 'R150w', 'R151', 'R151w', 'R152', 'R152w'], 34, 60), (['O140', 'O140w', 'O141', 'O141w', 'O142', 'O142w', 'R140', 'R140w', 'R141', 'R141w', 'R142', 'R142w'], 34, 0)])
for i, n in enumerate(['baum0', 'baum1', 'laterne', 'auto0', 'auto1', 'auto2', 'auto3', 'auto4', 'auto5']): obj[n].location = (-40 + i * 9, -62, .8 if n == 'auto5' else 0)
for n, (x, y, z) in {'mensch0': (60, -62, 0), 'mensch1': (61.4, -62, 0), 'mensch2': (62.8, -62, 0), 'mensch3': (64.2, -62, 0), 'schirm': (64.2, -62, 0), 'moewe': (66.5, -62, 1.6), 'boot1': (73, -60, .4), 'boot0': (82, -58, .5), 'boot2': (93, -56, .8)}.items(): obj[n].location = (x, y, z)
# übrige Häuser und Dienste in Reihen dahinter
rest = [n for n, o in obj.items() if o.location.length == 0 and n not in ('rotor', 'mondkraft', 'baum0')]
for zone, y0 in (('R', 240), ('C', 492), ('I', 702), ('O', 912)):
    names = sorted(n for n in rest if len(n) in (4, 5) and n[0] == zone and n[1].isdigit()); per = 15
    for i, n in enumerate(names): obj[n].location = ((i % per - 7) * 36, y0 + i // per * 42, 0)
dienst = [n for n in rest if not n[1].isdigit()]
for i, n in enumerate(dienst): obj[n].location = ((i % 9 - 4) * 60, -150 - i // 9 * 62, 0)
obj['rotor'].location = (obj['wind'].location.x, -2.3, 26.3)
bpy.ops.mesh.primitive_plane_add(size=4000, location=(0, 0, -.05)); pl = bpy.context.active_object; pm = bpy.data.materials.new('Boden'); pm.use_nodes = True; next(n for n in pm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (.24, .33, .16, 1); pl.data.materials.append(pm)
w = bpy.data.worlds.new('Himmel'); scene.world = w; w.use_nodes = True; bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.5, .68, .82, 1); bg.inputs[1].default_value = .7
def aim(o, t): o.rotation_euler = (Vector(t) - o.location).to_track_quat('-Z', 'Y').to_euler()
sd = bpy.data.lights.new('Sonne', 'SUN'); sd.energy = 3.6; sd.color = (1, .9, .76); sd.angle = .05; so = bpy.data.objects.new('Sonne', sd); so.location = (-60, -80, 90); scene.collection.objects.link(so); aim(so, (0, 0, 0))
cd = bpy.data.cameras.new('Kamera'); cd.clip_end = 2000; co = bpy.data.objects.new('Kamera', cd); scene.collection.objects.link(co); scene.camera = co
eng = [e.identifier for e in scene.render.bl_rna.properties['engine'].enum_items]; scene.render.engine = next((e for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT') if e in eng), eng[0])
scene.render.resolution_x, scene.render.resolution_y = 1500, 820; scene.view_settings.view_transform = 'Standard'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'flutwerk_modelle.blend'))
if os.environ.get('OHNE_RENDER'):sys.exit(0)
for nm, loc, t, lens in (('modelle_leben', (74, -84, 7), (78, -58, 2.6), 26), ('modelle_leute', (62.5, -67.5, 2.2), (63.6, -62, 1.1), 30), ('modelle_wahrzeichen_1', (-95, -88, 48), (-86, 0, 16), 30), ('modelle_wahrzeichen_2', (88, -92, 46), (86, 0, 15), 30), ('modelle_tuerme', (-20, -110, 90), (0, 80, 50), 24), ('modelle_haeuser', (-30, 172, 62), (-30, 262, 0), 22), ('modelle_laeden', (-30, 345, 70), (-30, 430, 5), 22), ('modelle_fabriken', (-30, 545, 80), (-30, 650, 5), 22), ('modelle_bueros', (-30, 750, 90), (-30, 860, 15), 22), ('modelle_dienste', (0, -420, 190), (0, -225, 0), 24), ('modelle_kleines', (-4, -92, 11), (-4, -62, 2), 24)):
    co.location = loc; cd.lens = lens; aim(co, t); scene.render.filepath = str(ROOT / 'blender_renders' / f'{nm}.png'); bpy.ops.render.render(write_still=True)
print(f"Fertig in {time.time() - START:.0f}s")
