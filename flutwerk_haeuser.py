# flutwerk_haeuser.py — Wohnhäuser, Läden, Fabriken, Büros und alle Dienstgebäude.
# Wird von flutwerk_modelle.py eingebunden (dort stehen Model, Maße, Farben und Oberflächenarten).
TRIM, METAL, GLAS, DARK, WOOD, WARM = '#f2ebdc', '#5c7077', '#9fb8c4', '#4d5254', '#8a6a48', '#ffd9a0'
GRASS, ASPH, SAND, WATER = '#8aa06a', '#5a5f61', '#d3c8b2', '#3f8a99'

# ── Zusätzliche Bauteile ─────────────────────────────────────────────────
def gable(m, w, h, d, x, y, z, roof, wall, along='x', over=.45, t=.16):
    """Satteldach mit Dachstärke, First entlang x oder z."""
    ax = along == 'x'; L, D = (w, d) if ax else (d, w); a, b = L / 2 + over, D / 2 + over; e = h * over / (D / 2)
    P = (lambda u, v, q: (x + u, y + v, z + q)) if ax else (lambda u, v, q: (x + q, y + v, z - u))
    for s in (1, -1):
        o = [P(-a * s, -e + t, b * s), P(a * s, -e + t, b * s), P(a * s, h + t, 0), P(-a * s, h + t, 0)]; m.face(o, roof, 10)
        i = [P(-a * s, -e, b * s), P(a * s, -e, b * s), P(a * s, h, 0), P(-a * s, h, 0)]; m.face(i[::-1], TRIM)
        m.face([i[0], i[1], o[1], o[0]], TRIM); m.face([i[1], i[2], o[2], o[1]], TRIM); m.face([i[3], i[0], o[0], o[3]], TRIM)
    m.tube([P(-a,h+t,0),P(a,h+t,0)],.128,roof,8)
    for side in (-1,1):
        m.tube([P(-a,-e,b*side),P(a,-e,b*side)],.085,'#576267',7)
        if L>4 and h>1.5:
            u=side*(L*.5-.31)
            m.tube([P(u,-e,b*side),P(u,-e-.36,D*.5*side),P(u,G-y+.18,D*.5*side)],.067,'#667579',7)
    m.face([P(L / 2, 0, D / 2), P(L / 2, 0, -D / 2), P(L / 2, h, 0)], wall); m.face([P(-L / 2, 0, -D / 2), P(-L / 2, 0, D / 2), P(-L / 2, h, 0)], wall)
    return m

def hip(m, w, h, d, x, y, z, roof, over=.5, ridge=None):
    """Walmdach."""
    a, b = w / 2 + over, d / 2 + over; r = max(0.05, (w - d) / 2) if ridge is None else ridge
    c = [(x - a, y, z + b), (x + a, y, z + b), (x + a, y, z - b), (x - a, y, z - b)]; R, L = (x + r, y + h, z), (x - r, y + h, z)
    m.face([c[0], c[1], R, L], roof,10); m.face([c[2], c[3], L, R], roof,10); m.face([c[1], c[2], R], roof,10); m.face([c[3], c[0], L], roof,10); m.face(c[::-1], TRIM); return m

def vault(m, w, h, d, x, y, z, color, skin=0, along='x', n=8, wall=None):
    """Tonnendach."""
    ax = along == 'x'; L, D = (w, d) if ax else (d, w)
    P = (lambda u, v, q: (x + u, y + v, z + q)) if ax else (lambda u, v, q: (x + q, y + v, z - u))
    arc = lambda u, v: P((u - .5) * L, h * sin(pi * v), D / 2 * cos(pi * v))
    m.surf(arc, max(1, round(L / 6)), n, color, skin, uv=(L, D * 1.3))
    m.face([arc(1, 1 - i / n) for i in range(n + 1)], wall or color, skin if not wall else 0, [(i, h * sin(pi * i / n)) for i in range(n + 1)])
    m.face([arc(0, i / n) for i in range(n + 1)], wall or color, skin if not wall else 0, [(i, h * sin(pi * i / n)) for i in range(n + 1)]); return m

def win(m, x, y, z, w=1.1, h=1.4, rot=0, frame=TRIM, sill=True):
    """Fenster mit Rahmen; die Scheibe liegt in genau einer Rasterzelle und leuchtet nachts daher einzeln."""
    s, k = sin(rot), cos(rot); P = lambda lx, ly, o: (x + lx * k + o * s, y + ly, z - lx * s + o * k); a, f = w / 2 + .12, .07
    q = [(-a, -.12), (a, -.12), (a, h + .12), (-a, h + .12)]
    m.face([P(*p, f) for p in q], frame)
    for i in range(4): u, v = q[i], q[(i + 1) % 4]; m.face([P(*u, 0), P(*v, 0), P(*v, f), P(*u, f)], frame)
    c = (m.r.randrange(2,60),m.r.randrange(3,40))
    for q0,q1 in ((-w/2,-.032),(.032,w/2)):
        m.face([P(q0,0,f+.02),P(q1,0,f+.02),P(q1,h,f+.02),P(q0,h,f+.02)],'#5d7782',14,[(c[0]+u,c[1]+v) for u,v in ((0,0),(.5,0),(.5,1),(0,1))])
    if h>1.22:
        m.face([P(-w/2,h*.74,f+.04),P(w/2,h*.74,f+.04),P(w/2,h*.74+.05,f+.04),P(-w/2,h*.74+.05,f+.04)],frame)
    if sill: m.face([P(-a - .1, -.12, f + .16), P(a + .1, -.12, f + .16), P(a + .1, -.12, 0), P(-a - .1, -.12, 0)], frame)
    return m

def row(m, cx, cz, L, n, y, w=1.1, h=1.4, rot=0, frame=TRIM, sill=True):
    for i in range(n): q = ((i + .5) / n - .5) * L; win(m, cx + cos(rot) * q, y, cz - sin(rot) * q, w, h, rot, frame, sill)
    return m

def path(m, w, d, x, z, color=PAVE, y=G, h=.06): return m.box(w, h, d, x, y, z, color)
def hedge(m,w,x,z,d=.6,h=.9):
    leaf=m.r.choice(['#537443','#586f36','#44653b'])
    m.box(w,.66*h,d,x,G,z,leaf,6,bev=.1)
    rng=random.Random(m.name+str(x))
    n=max(1,round(w/.54))
    for j in range(n):
        xx=x+((j+.5)/n-.5)*w
        m.blob(.421,xx,G+h*rng.uniform(.59,.71),z+rng.uniform(-.08,.08),rng.choice(LEAF),1,.82,.16)
    return m
def shrub(m, x, z, r=.6, y=G): return m.blob(r, x, y + r * .5, z, m.r.choice(LEAF))
def ac(m,x,y,z,w=2.2,d=1.6):
    m.box(w,.97,d,x,y,z,'#8e9490',bev=.052)
    m.box(w+.06,.095,d+.055,x,y+.978,z,'#b3b6b0')
    m.cyl(.553,.547,.093,x,y+1.073,z,'#4e5659',14,top='#293132')
    m.cyl(.158,.129,.072,x,y+1.163,z,'#80888b',10)
    for j in range(5):
        a=j*TAU/5
        m.box(.14,.04,.366,x+sin(a)*.321,y+1.168,z+cos(a)*.321,'#868e8d',rot=a+.31)
    for j in range(4):m.box(w*.77,.063,.042,x,y+.24+j*.16,z+d*.5,'#4f5b5e')
    return m
def solar(m, x, y, z, w, d, rot=0, tilt=.45):
    s, k = sin(rot), cos(rot); P = lambda lx, ly, lz: (x + lx * k + lz * s, y + ly, z - lx * s + lz * k); a, b = w / 2, d / 2; hi = d * tilt
    m.face([P(-a, .12, b), P(a, .12, b), P(a, hi + .12, -b), P(-a, hi + .12, -b)], '#2b4a6b'); m.face([P(a, .06, b), P(-a, .06, b), P(-a, hi + .06, -b), P(a, hi + .06, -b)], '#8e9698')
    n = max(2, round(w / 1.3))
    for i in range(n + 1):
        q = -a + i * w / n; m.face([P(q - .035, .15, b), P(q + .035, .15, b), P(q + .035, hi + .15, -b), P(q - .035, hi + .15, -b)], '#c9d3d6')
    for t in (0, .5, 1): m.face([P(-a, .14 + hi * t - .02, b - d * t + .04), P(a, .14 + hi * t - .02, b - d * t + .04), P(a, .16 + hi * t, b - d * t - .04), P(-a, .16 + hi * t, b - d * t - .04)], '#c9d3d6')
    return m
def car(m, x, z, rot=0, color=None):
    c=color or m.r.choice(['#943d30','#3d655f','#d8d6ca','#32475e','#676a69','#8d999e'])
    return pkw(m,x,z,rot,c,parkend=True)
def para(m, x, z, color, y=G): return m.lathe([(1.45, y + 2.0), (.05, y + 2.65)], x, z, color, 8, smooth=False).tube([(x, y, z), (x, y + 2.2, z)], .05, TRIM, 4, cap=False).cyl(.55, .55, .08, x, y + .72, z, '#efe8da', 8)
def bench(m, x, z, rot=0): return m.box(1.9, .1, .55, x, G + .42, z, WOOD, rot=rot).box(1.7, .4, .35, x, G, z, DARK, rot=rot)
def lamp(m, x, z, h=4): return m.tube([(x, G, z), (x, G + h, z)], .08, '#3f5661', 5).box(.42, .3, .42, x, G + h, z, '#fff0c8', 2)
def rail(m, x0, z0, x1, z1, y, color=METAL, h=1.0):
    n = max(1, round(hypot(x1 - x0, z1 - z0) / 2.2)); m.tube([(x0, y + h, z0), (x1, y + h, z1)], .05, color, 4, cap=False)
    for i in range(n + 1): t = i / n; m.tube([(x0 + (x1 - x0) * t, y, z0 + (z1 - z0) * t), (x0 + (x1 - x0) * t, y + h, z0 + (z1 - z0) * t)], .045, color, 4, cap=False)
    return m
def parapet(m, w, d, x, y, z, color=TRIM, top='#8e8a82', h=.7): return m.box(w + .4, h, d + .4, x, y, z, color).box(w - .3, .04, d - .3, x, y + h, z, top)
def door(m,x,z,w=1.2,h=2.2,rot=0,color='#6a4334'):
    s,k=sin(rot),cos(rot)
    def part(a,b,u,v,tone,depth):
        m.box(a,b,.05,x+u*k+s*depth,G+v,z-u*s+k*depth,tone,rot=rot)
    m.box(w+.25,h+.128,.18,x,G,z,TRIM,rot=rot).box(w,h,.245,x,G,z,color,rot=rot)
    part(w*.68,h*.374,0,h*.543,'#344c55',.125)
    part(w*.68,.055,0,h*.719,TRIM,.153)
    part(.056,.2,-w*.388,h*.438,'#c6ba96',.165)
    part(.179,.033,-w*.34,h*.49,'#c6ba96',.208)
    return m
def gate(m, x, z, w, h, color='#66757a', y=G):
    m.box(w + .5, h + .25, .2, x, y, z, TRIM).box(w, h, .3, x, y, z, color)
    for i in range(1, 5): m.box(w, .06, .36, x, y + i * h / 5, z, DARK)
    return m
def crates(m, x, z, n=3):
    for i in range(n): m.box(1.7, 1.1, 1.7, x + (i % 2) * 1.9 + (i // 3) * .5, G + (i // 2) * 1.1, z + (i % 2) * .3, ['#c98b3f', '#8a6a48', '#5b8388', '#b9793f'][i % 4], rot=i * .1)
    return m
def pipe(m, pts, r=.3, color='#8fa3a6'): return m.tube(pts, r, color, 7)
def tank(m, x, z, r, h, color='#d5d0c2', roof=None, y=G, seg=16):
    m.lathe([(r, y), (r, y + h)], x, z, color, seg, cap=roof or color); m.dome(r, x, y + h, z, roof or color, .28, seg, 0, 2)
    for q in (.33, .66): m.lathe([(r + .07, y + h * q - .12), (r + .07, y + h * q + .12)], x, z, METAL, seg, cap=False)
    m.tube([(x + r + .15, y, z), (x + r + .15, y + h, z)], .07, METAL, 4, cap=False); return m
def stack(m, x, z, r, top, y=G, a=TRIM, b='#b95f49', n=6):
    prof = [(r * (1 - .3 * i / n), y + (top - y) * i / n) for i in range(n + 1)]
    m.lathe(prof, x, z, a, 12, tint=lambda u, q: b if int((q - y) / (top - y) * n) % 2 == 0 else a, cap='#33393c'); m.lathe([(r * .7 + .16, top - .5), (r * .7 + .16, top)], x, z, DARK, 12, cap=False); return m

# ═══ Wohnhäuser ══════════════════════════════════════════════════════════
def haus(lvl, v):
    m = Model(f'R0{lvl}{v}', 5, .6); r = m.r; m.ground(15, 23, LAWN)
    wall = [['#efe3cf', '#e3c9a4', '#f0dcc0', '#d9dcd2', '#efe6d6'], ['#b8664c', '#c9d6d6', '#b4603f', '#e8d3c4', '#a9563f'], ['#e8d3c4', '#dfe0d8', '#f3eee2', '#efe9dc', '#f4f0e6'], ['#d9a05b', '#b95f49', '#7fa3ab', '#e8d3c4', '#c9d6d6'], ['#f0e6d4', '#e3c9a4', '#d9dcd2', '#efe9dc', '#f4f0e6'], ['#b4603f', '#efe3cf', '#8a9a7b', '#d9a05b', '#b95f49']][v][lvl - 1]
    roof = [['#a4503c', '#7d5a48', '#a4503c', '#5b6670', '#8f4634'], ['#5b6670', '#a4503c', '#3f5661', '#7d5a48', '#3f4d57'], ['#7d5a48', '#5b6670', '#4d5254', '#4d5254', '#4d5254'], ['#5b4a3f', '#7d5a48', '#a4503c', '#3f5661', '#54503f'], ['#8f4634', '#5b6670', '#7d5a48', '#a4503c', '#3f4d57'], ['#a4503c', '#3f5661', '#8f4634', '#5b6670', '#7d5a48']][v][lvl - 1]
    WT = {3: [5.6, 5.8, 6.2, 6.6, 7], 4: [9.5, 10, 10.5, 11, 11.5], 5: [7.4, 7.8, 8.2, 8.6, 9]}
    DT = {3: [7, 7.6, 8.4, 9, 9.6], 4: [8, 8.4, 8.8, 9.2, 9.6], 5: [7, 7.6, 8.4, 9, 9.6]}
    w = WT.get(v, [7, 7.6, 8.2, 8.8, 9.4])[lvl - 1]; d = DT.get(v, [7, 7.6, 8.4, 9, 9.6])[lvl - 1]; fl = 1 if v == 4 else (2 if v == 3 else (1 if lvl < 3 else 2)); h = .35 + fl * 2.85; s = -1 if v in (1, 5) else 1
    x = s * 1.7 if lvl > 1 else [0, -1.2, 1, 0, -1.5, -1.2][v]; z = -1.8; zf = z + d / 2; modern = v == 2 and lvl > 2; frame = '#4d5a5e' if modern else TRIM
    m.box(w + .24, .35, d + .24, x, G, z, '#a39c8f')
    if not modern:
        m.box(w, h, d, x, G, z, wall)
        rh = (3.1 + lvl * .18) if v == 3 else (2.0 + lvl * .18) if v == 4 else 2.5 + lvl * .22
        if v in (2, 4): hip(m, w, 2.3, d, x, G + h, z, roof)
        else: gable(m, w, rh, d, x, G + h, z, roof, wall, 'z' if v == 1 else 'x')
        for f in range(fl):
            y = G + 1.05 + f * 2.85; n = 3 if w > 8 else 2
            if f: row(m, x, zf, w * .92, n, y, 1.1, 1.35, 0, frame)
            else:
                for q in ((-w * .31, w * .31) if v != 1 else (-w * .3, w * .3)): win(m, x + q, y, zf, 1.5, 1.35, 0, frame)
            row(m, x, z - d / 2, w * .9, n, y, 1.1, 1.35, pi, frame); row(m, x + w / 2, z, d * .85, 2, y, 1.0, 1.35, pi / 2, frame); row(m, x - w / 2, z, d * .85, 2, y, 1.0, 1.35, -pi / 2, frame)
        if v == 1: win(m, x, G + h + .7, zf, 1.1, 1.2, 0, frame)
        elif v == 0: win(m, x + w / 2, G + h + .6, z, .9, 1, pi / 2, frame); win(m, x - w / 2, G + h + .6, z, .9, 1, -pi / 2, frame)
        m.box(.8, 2.2, .8, x + w * .26, G + h + .9, z - d * .18, '#8c5a48').box(1, .18, 1, x + w * .26, G + h + 3.1, z - d * .18, '#6d6a64')
        if v == 3: # Reihenhaus: Erker mit Flachdach überm Eingang
            m.box(2.3, 2.7, 1.1, x - w * .18, G, zf + .35, wall).box(2.6, .25, 1.4, x - w * .18, G + 2.7, zf + .35, TRIM)
            win(m, x - w * .18, G + .75, zf + .95, 1.5, 1.5, 0, frame, False)
        if v == 4: # Bungalow: Pergola im Garten
            for px in (-1.9, 1.9):
                for pz in (-1.4, 1.4): m.box(.16, 2.4, .16, x + px, G, z - d / 2 - 2.6 + pz, WOOD)
            for i in range(6): m.box(4.4, .12, .2, x, G + 2.45, z - d / 2 - 4 + i * .56, WOOD)
        if v == 5: # Winkelhaus: Seitenflügel in L-Form
            wx = x + w / 2 + 1.9; m.box(4.4, h * .78, d * .72, wx, G, z + .6, wall)
            gable(m, 4.4, rh * .72, d * .72, wx, G + h * .78, z + .6, roof, wall, 'z')
            row(m, wx, z + .6 + d * .36, 3.6, 2, G + 1.1, 1.0, 1.3, 0, frame)
        if v == 0 and lvl >= 3:
            for q in ((-.24, .24) if lvl > 3 else (0,)): # Gauben
                X = x + q * w; m.box(1.7, 1.5, 2.2, X, G + h + .5, z + d * .27, wall); gable(m, 1.7, .8, 2.4, X, G + h + 2, z + d * .27, roof, wall, 'z', .22, .1); win(m, X, G + h + .8, z + d * .27 + 1.1, .9, .95, 0, frame, False)
        if v == 1 and lvl >= 3: # Fachwerk oder Backsteinbänder
            for q in (-.5, -.17, .17, .5): m.box(.2, h - 2.95, .1, x + q * w * .96, G + 2.95, zf + .04, '#6a4334' if lvl in (4,) else TRIM)
            m.box(w, .22, .12, x, G + 2.95, zf + .04, '#6a4334' if lvl == 4 else TRIM); m.box(w, .22, .12, x, G + h - .1, zf + .04, '#6a4334' if lvl == 4 else TRIM)
        dx = x if v != 0 else x; door(m, dx, zf + .04, 1.1, 2.15, 0, r.choice(['#6a4334', '#2f8f83', '#b4523c', '#3f5661']))
        m.box(2.4, .2, 1.5, dx, G, zf + .8, '#b9b2a4'); gable(m, 2.3, .65, 1.6, dx, G + 2.45, zf + .8, roof, wall, 'z', .15, .1)
        for q in (-1, 1): m.box(.14, 2.3, .14, dx + q, G + .2, zf + 1.45, TRIM)
        if lvl > 1 and v != 2: # Fensterläden
            sc = ['#2f8f83', '#54774a', '#3f5661', '#b95f49'][(lvl + v) % 4]
            for q in (-w * .31, w * .31):
                for e in (-1.08, 1.08): m.box(.42, 1.5, .1, x + q + e, G + 1, zf + .05, sc)
        if lvl == 5: solar(m, x + (w * .18 if v == 1 else -w * .2), G + h + .55, z + (.2 if v == 1 else d * .27), 2.6, 1.8, pi / 2 if v == 1 else 0, .62)
    else: # moderne Villa aus versetzten Kuben
        m.box(w, 3, d, x, G, z, wall); parapet(m, w, d, x, G + 3, z, TRIM, GRASS, .35); W2, D2 = w * .72, d * .82; X2, Z2 = x - w * .1 * s, z + .5
        m.box(W2, 2.9, D2, X2, G + 3.35, Z2, ['#c98a68', '#8a6a48', '#6d6f6c'][lvl - 3]); parapet(m, W2, D2, X2, G + 6.25, Z2, TRIM, '#8e8a82', .4)
        m.box(w * .52, 2.3, .16, x - w * .16, G + .45, zf + .02, '#8fb0b5', 5).box(W2 * .7, 1.9, .16, X2, G + 3.9, Z2 + D2 / 2 + .02, '#8fb0b5', 5)
        for q in range(4): m.box(.09, 2.3, .22, x - w * .16 + (q / 3 - .5) * w * .52, G + .45, zf + .04, DARK)
        for q in range(4): m.box(.09, 1.9, .22, X2 + (q / 3 - .5) * W2 * .7, G + 3.9, Z2 + D2 / 2 + .04, DARK)
        row(m, x, z - d / 2, w * .9, 3, G + 1, 1.5, 1.4, pi, frame, False); row(m, x + w / 2, z, d * .8, 2, G + 1, 1.3, 1.4, pi / 2, frame, False); row(m, X2 - W2 / 2, Z2, D2 * .8, 2, G + 4.1, 1.3, 1.4, -pi / 2, frame, False)
        door(m, x + w * .3, zf + .04, 1.2, 2.3, 0, '#8a6a48'); m.box(w * .5, .22, 2.4, x + w * .22, G + 2.85, zf + 1, TRIM).box(.14, 2.85, .14, x + w * .44, G, zf + 2, DARK); path(m, w * .5, 2.4, x + w * .22, zf + 1.2, '#cfc7b6', h=.16)
        if lvl > 3: rail(m, x - w * .1 - w * .36, zf - .15, x - w * .1 + w * .36, zf - .15, G + 3.35, '#cfd8d8', .8)
        if lvl == 5: solar(m, X2, G + 6.7, Z2 - 1, W2 * .7, 1.8, 0, .4); m.blob(.7, x + w * .4, G + 3.8, z + d * .3, r.choice(LEAF))
    # Small attic dormers on the inland slopes. Roof planes overlap the
    # main gable at the back, leaving an actual shadowed window recess.
    if not modern and v in (0,3,5) and lvl!=5:
        for xx in (x-w*.25,x+w*.25) if w>=8.4 else (x-w*.215,):
            yy=G+h+rh*.27
            zz=z+d*.31
            m.box(1.55,1.54,1.63,xx,yy-.24,zz-.41,wall)
            gable(m,1.55,.51,1.78,xx,yy+1.29,zz-.41,roof,wall,'z',.165,.094)
            win(m,xx,yy+.31,zz+.405,.871,.73)
    if not modern:
        for xx in (x-.31*w,x+.31*w):
            m.box(1.72,.201,.276,xx,G+.773,zf+.171,'#86563c')
            for j in range(4):
                m.blob(.178,xx-.55+j*.36,G+1.017,zf+.192,LEAF[j],1,.85,.12)
                m.blob(.084,xx-.52+j*.36,G+1.14,zf+.213,['#f2b987','#d35553','#d5d6b3'][v%3],1)
        m.box(.24,.273,.17,x+.79,G+1.81,zf+.11,'#3b4544')
        m.box(.17,.18,.13,x+.79,G+1.86,zf+.186,'#ffe7c0',2)
    # Letterbox, timber posts and a garden fence.
    m.box(.092,1.08,.092,x+.912,G,10.36,'#464845')
    m.box(.434,.328,.25,x+.912,G+.87,10.36,'#33444d',bev=.026)
    m.box(.315,.036,.027,x+.912,G+1.074,10.491,'#bbc1bd')
    for j in range(8):
        m.box(.102,1.03,.102,-7.327,G,-10.9+j*2.94,'#706250')
    for yy in (.295,.81):
        m.box(.07,.105,20.7,-7.327,G+yy,-.59,'#927b5e')
    for j in range(7):
        a=x+(-1 if v%2 else 1)*(1.56+j*.32)
        m.blob(.275,a,G+.2,9.3-.18*sin(j),LEAF[(j+v)%5],1,1.19,.25)
        m.blob(.135,a,G+.51,9.3-.18*sin(j),['#f5cb6a','#b65154','#bf9268'][v%3],1,.91)
    # Garage, Garten, Zaun
    gx = x - s * (w / 2 + 1.55)
    if lvl > 1 and v != 5:
        m.box(3, 2.55, 5.4, gx, G, z + .4, wall if not modern else '#cfc7b6'); (m.box(3.3, .2, 5.7, gx, G + 2.55, z + .4, roof if not modern else TRIM)); gate(m, gx, z + 3.12, 2.4, 2.05, '#d9d3c5'); path(m, 2.6, 11.4 - z - 3.4, gx, (11.4 + z + 3.2) / 2, '#a9a396')
        if lvl > 2: car(m, gx, 7.6, 0)
    else: m.box(2.2, 1.9, 1.8, -5.6 if x >= 0 else 5.4, G, -8.6, WOOD); gable(m, 2.2, .7, 1.8, -5.6 if x >= 0 else 5.4, G + 1.9, -8.6, '#5b6670', WOOD, 'x', .15, .08)
    path(m, 1.4, 11.47 - zf, x, (11.47 + zf) / 2, '#bdb8ac')
    for n in range(1,int(11.45-zf)):
        m.box(1.398,.009,.019,x,G+.06,n+zf,'#686d6b')
    if lvl > 3: path(m, 5.6, 3.5, x, -9.3, '#e5dcc8', h=.12); m.box(4.8, .05, 2.7, x, G + .12, -9.3, '#5fb4c4')
    elif lvl > 2: path(m, 4, 2, x, z - d / 2 - 1, '#c9a98a', h=.12); para(m, x - 1, z - d / 2 - 1.4, '#e0a82e')
    for a, b in ((-7.1, x - 1), (x + 1, 7.1)):
        lo, hi_ = (a, b); 
        if lvl > 1:
            if s > 0 and a < 0: lo = gx + 1.5
            if s < 0 and b > 6: hi_ = gx - 1.5
        if hi_ - lo > .8:
            if v == 1: rail(m, lo, 11.1, hi_, 11.1, G, TRIM, .8)
            else: hedge(m, hi_ - lo, (lo + hi_) / 2, 11.1)
    m.tree(-s * 5.9 if lvl == 1 else s * 6, 8.2, .8 + r.random() * .3).tree(5.8 * (1 if v != 1 else -1), -9.2, .95 + r.random() * .3)
    for i in range(3): shrub(m, x + (i - 1) * w * .36 + .5, zf + .7, .42) if abs((i - 1) * w * .36 + .5) > 1.6 else None
    m.bake()

# ═══ Mehrfamilienhäuser, Stufen 1–3 ══════════════════════════════════════
def balkon(m, x, y, z, w=3.2, trim=TRIM, glas='#8fb7bd'):
    m.box(w, .18, 1.45, x, y - .09, z + .72, trim).box(w, .85, .07, x, y + .1, z + 1.4, glas)
    for s in (-1, 1): m.box(.07, .85, 1.35, x + s * w / 2, y + .1, z + .72, glas)
def etage(lvl, v, wide):
    W = 31 if wide else 15; m = Model(f"R1{lvl}{v}{'w' if wide else ''}", 7); m.ground(W, 23, LAWN); F = 3.1; fl = [4, 6, 9][lvl - 1] + v; h = fl * F; bw = W - 3.4; r = m.r
    path(m, W - 1, 4.6, 0, 8.8); k2 = 2 if wide else 1
    if v == 0: # Zeile mit Loggien, Treppenhaus und farbigem Sockel
        c, a = [('#e6d2b0', '#c9694c'), ('#dfe0d8', '#2f8f83'), ('#efe3cf', '#d08b3e')][lvl - 1]; m.box(bw, h, 11.4, 0, G, -1.6, c, 1); m.box(bw + .1, F, 11.5, 0, G, -1.6, a, 1); parapet(m, bw, 11.4, 0, G + h, -1.6)
        for q in range(k2):
            X = (q - (k2 - 1) / 2) * bw / 2; m.box(2.2, h + 1.6, 1.1, X, G, 4.4, TRIM); m.box(1.5, h - 2.6, .2, X, G + 3.4, 4.92, '#8fb0b5', 4); door(m, X, 4.98, 1.4, 2.4, 0, a); m.box(3, .2, 1.8, X, G + 2.9, 5.8, a)
            for f in range(1, fl):
                for s in (-1, 1): balkon(m, X + s * (bw / k2) * .31, G + f * F, 4.1, 3, TRIM if (f + q) % 2 else a)
        ac(m, bw * .3, G + h + .7, -4); m.box(3, 2.4, 3, -bw * .2, G + h + .7, -3.5, '#a39e94')
        for q in range(2 + wide * 3): solar(m, -bw * .36 + q * 3.4, G + h + .75, .6, 2.8, 1.7)
    elif v == 1: # Gründerzeit: Klinkerfassade, Gesimse, Erker, Mansarddach
        c = ['#b8735c', '#c79a72', '#a65f4a'][lvl - 1]; m.box(bw, h - F, 11.6, 0, G, -1.6, c, 1).box(bw + .16, 3.3, 11.76, 0, G, -1.6, '#d9cdb8', 3)
        for f in [1] + list(range(3, fl - 1, 2)): m.box(bw + .4, .28, 12, 0, G + f * F + .1, -1.6, TRIM)
        y = G + h - F; m.box(bw + .7, .4, 12.3, 0, y, -1.6, TRIM); m.box(bw + .1, F + .3, 11.7, 0, y + .4, -1.6, '#4f5b63', top='#6d6a64', taper=.86)
        n = 6 if wide else 3
        for i in range(n):
            X = ((i + .5) / n - .5) * bw * .9
            for zz, ro in ((4.0, 0), (-7.2, pi)): m.box(1.5, 1.9, 1.3, X, y + .7, zz - (.45 if ro == 0 else -.45), TRIM); win(m, X, y + 1, zz + (.2 if ro == 0 else -.2), 1, 1.3, ro, TRIM, False)
        for q in range(k2):
            X = (q - (k2 - 1) / 2) * bw / 2
            m.box(3.2, h - 2 * F - .2, 1.3, X, G + F + .4, 4.6, c, 1); hip(m, 3.2, 1.6, 1.4, X, G + h - F + .2, 4.6, '#2f8f83', .15, .3); door(m, X, 4.36, 1.6, 2.6, 0, '#6a4334')
            for f in range(2, fl - 1, 2): balkon(m, X + bw / k2 * .33, G + f * F, 4.15, 2.2, TRIM, '#5b6670')
            m.box(1, 2.4, 1.6, X + bw / k2 * .3, y + F + .2, -4, '#8c5a48')
    else: # Terrassenhaus mit bepflanzten Stufen
        c = ['#dcd3c2', '#c98a68', '#b9c4bd'][lvl - 1]; y = G; parts = [.45, .33, .22]
        for i, p in enumerate(parts):
            hh = max(1, round(fl * p)) * F; w = bw - i * (4.6 if wide else 2.4); d = 12 - i * 2; ox = i * (2.1 if wide else 1.0); oz = -1.4 - i * .9; m.box(w, hh, d, ox, y, oz, c if i % 2 == 0 else '#efe6d4', 1, GRASS)
            m.box(w + .3, .3, d + .3, ox, y + hh - .15, oz, TRIM, top=GRASS)
            nb = (3 if wide else 1) if i < 2 else 1
            for f in range(1, round(hh / F)):
                for q in range(nb): balkon(m, ox + ((q + .5) / nb - .5) * w * .85 + (.8 if f % 2 else -.8), y + f * F, oz + d / 2, 3.4)
            y += hh
            for q in range(3 + wide * 3): m.blob(.55, ox + ((q + .5) / (3 + wide * 3) - .5) * (w - 1), y + .4, oz + d / 2 - .4, r.choice(LEAF))
            if i < 2: m.tree(-w / 2 + ox + 1.1, oz - 1, .55, y)
        m.box(3, 2.4, 3, ox, y, oz, '#a39e94'); entry(m, 0, 4.6, 3)
    m.tree(-W / 2 + 1.8, 9.6, 1).tree(W / 2 - 1.8, 9.6, 1.1).tree(W / 2 - 2.4, -9.8, 1.05); bench(m, -W / 2 + 4.4, 9.8); hedge(m, 3, W / 2 - 4.6, 6.6)
    if wide: m.tree(-W / 2 + 3, -9.8, 1.1); bench(m, 6, 9.8); lamp(m, 3.4, 10.4)
    m.bake()

# ═══ Läden ═══════════════════════════════════════════════════════════════
def laden(lvl, v):
    m = Model(f'C0{lvl}{v}', 5, .6); m.ground(15, 23, PAVE); sign = ['#d9562f', '#2f8f83', '#e0a82e'][v]; w = 9 + lvl * .8; up = (0, 0, 1, 1, 2)[lvl - 1]; h = 3.7 + up * 3.1; zf = 5.2; r = m.r
    wall = [['#d9b48a', '#e4d8c3', '#b8735c', '#efe3cf', '#a9563f'], ['#a8bdc2', '#e4d8c3', '#d9cdb8', '#8fa8a2', '#efe9dc'], ['#e8d3c4', '#b8735c', '#efe3cf', '#c99a6a', '#dfe0d8']][v][lvl - 1]
    m.box(w, 3.7, 12.6, 0, G, -1.1, wall, 0)
    m.box(w - 1, 2.7, .12, 0, G + .35, zf + .03, '#8fb0b5', 5)
    for i in range(5): m.box(.14, 2.8, .24, (i / 4 - .5) * (w - 1), G + .3, zf + .06, sign)
    m.box(w - .8, .14, .26, 0, G + 2.35, zf + .06, sign); door(m, w * .12, zf + .1, 1.3, 2.4, 0, DARK)
    if up:
        m.box(w, up * 3.1, 12.6, 0, G + 3.7, -1.1, wall)
        for f in range(up): y = G + 4.6 + f * 3.1; row(m, 0, zf, w * .94, 4, y, 1.2, 1.6); row(m, 0, -7.4, w * .9, 3, y, 1.2, 1.5, pi); row(m, w / 2, -1.1, 10, 3, y, 1.1, 1.5, pi / 2); row(m, -w / 2, -1.1, 10, 3, y, 1.1, 1.5, -pi / 2)
        m.box(w + .3, .25, 12.9, 0, G + 3.7, -1.1, TRIM)
    if v == 2 and lvl != 4: gable(m, w, 2.9, 12.6, 0, G + h, -1.1, '#a4503c' if lvl % 2 else '#5b6670', wall, 'z', .35); win(m, 0, G + h + .6, zf, 1.4, 1.2)
    else:
        parapet(m, w, 12.6, 0, G + h, -1.1); ac(m, w * .2, G + h + .7, -4.5); m.cyl(.25, .25, 1.6, -w * .3, G + h + .7, -5, METAL, 6)
        if lvl > 2: solar(m, -1.5, G + h + .75, -1.5, 5, 2)
    # gestreifte Markise, Leuchtschild, Ausleger
    n = 9
    for i in range(n):
        a, b = (i / n - .5) * (w - .6), ((i + 1) / n - .5) * (w - .6); c = sign if i % 2 == 0 else '#f4eee0'
        m.face([(a, G + 2.75, zf + 1.9), (b, G + 2.75, zf + 1.9), (b, G + 3.35, zf + .1), (a, G + 3.35, zf + .1)], c); m.face([(b, G + 2.73, zf + 1.9), (a, G + 2.73, zf + 1.9), (a, G + 3.33, zf + .1), (b, G + 3.33, zf + .1)], '#e8e2d4'); m.face([(a, G + 2.45, zf + 1.9), (b, G + 2.45, zf + 1.9), (b, G + 2.75, zf + 1.9), (a, G + 2.75, zf + 1.9)], c)
    m.box(w * .62, .85, .2, 0, G + 3.45, zf + .12, DARK).box(w * .56, .5, .3, 0, G + 3.62, zf + .12, sign, 2); m.box(.14, 1, 1, -w / 2 + .4, G + 3.4, zf + .7, sign, 2)
    if v == 0: # Gemüsestiegen
        for i in range(5):
            X = -w / 2 + 1 + i * 1.05; m.box(.95, .7, .8, X, G, zf + 1, WOOD); m.box(.8, .16, .65, X, G + .7, zf + 1, ['#d9562f', '#7fa84a', '#e0a82e', '#b4523c', '#8fbf5a'][i], bev=.05)
        car(m, 5.2, 9.2, pi / 2); crates(m, -5.6, -9.4, 3)
    elif v == 1: # Straßencafé
        for X, Z in ((-4.4, 9), (-.8, 9.6), (3, 9)):
            para(m, X, Z, sign)
            for a in (0, 2.1, 4.2): m.box(.45, .45, .45, X + cos(a) * .95, G, Z + sin(a) * .95, WOOD)
        for q in (-1, 1): m.box(.8, .6, .8, q * 6.6, G, 7.8, '#8c5a48'); shrub(m, q * 6.6, 7.8, .55, G + .5)
    else: bench(m, -2.6, 9.6); m.tree(-5.6, 9.4, .95).tree(5.6, 9.4, 1.05); m.box(1.3, .9, .5, 2, G, 8.6, sign)
    m.box(2.6, 1.4, 1.5, 5, G, -9.6, '#54774a', bev=.1)
    if v != 2: m.tree(-6.2, 10, .8)
    m.bake()

# ═══ Kaufhäuser ══════════════════════════════════════════════════════════
def kaufhaus(lvl, v, wide):
    W = 31 if wide else 15; m = Model(f"C1{lvl}{v}{'w' if wide else ''}", 8); m.ground(W, 23, PAVE); sign = ['#d9562f', '#2f8f83', '#e0a82e'][v]; fl = [3, 4, 6, 8, 11][lvl - 1]; h = fl * 3.4; bw = W - 2.6; r = m.r
    m.box(bw, 4.4, 15.4, 0, G, -1.8, '#e9e1d0', 3); m.box(bw + .5, .35, 16.2, 0, G + 4.4, -1.6, TRIM, top='#8e8a82'); m.box(bw + .3, .1, .1, 0, G + 4.3, 6.45, WARM, 2); H = h - 4.4; y = G + 4.75
    if v == 0: # Lamellenfassade mit Leuchtband
        m.box(bw * .94, H, 13, 0, y, -2.4, '#c9d0cc', 4, '#8e8a82'); n = 22 if wide else 11
        for i in range(n + 1): t = i / n; m.box(.16, H + .4, .7 + .5 * sin(t * pi * 3), (t - .5) * bw * .94, y, 4.4, TRIM if i % 4 else sign)
        for q in (-1, 1):
            for i in range(6): m.box(.6, H + .2, .16, q * (bw * .47 + .2), y, -8 + i * 2.3, TRIM)
        parapet(m, bw * .94, 13, 0, y + H, -2.4); m.box(bw * .5, 1.7, .4, 0, y + H + .9, 3.4, DARK).box(bw * .46, 1.1, .5, 0, y + H + 1.2, 3.4, sign, 2)
        for q in (-.35, .35): m.box(.2, 1, .2, bw * q * .6, y + H + .5, 3.3, METAL)
    elif v == 1: # gläserne Galerie mit Tonnendach
        a = bw * .32; m.box(a, H * .92, 13, -bw * .33, y, -2.4, '#9fb3b8', 1, GRASS).box(a, H, 13, bw * .33, y, -2.4, '#d9cdb8', 1, GRASS)
        for q, k in ((-1, .92), (1, 1)): m.box(a + .3, .5, 13.3, q * bw * .33, y + H * k, -2.4, TRIM, top=GRASS)
        gw = bw * .34; m.box(gw, H * .8, 14, 0, y, -2.2, '#8fc0c4', 4); vault(m, gw, gw * .42, 14.4, 0, y + H * .8, -2.2, '#9fc9cc', 5, 'z', 8)
        for i in range(6): Z = 5 - i * 2.85; m.tube([(cos(t / 8 * pi) * (gw / 2 + .08), y + H * .8 + sin(t / 8 * pi) * (gw * .42 + .08), Z) for t in range(9)], .1, TRIM, 4, cap=False)
        m.box(gw * .8, 1.1, .3, 0, y + .5, 4.95, sign, 2)
        for q in (-1, 1):
            for i in range(3 + wide * 2): m.blob(.6, q * bw * .33 + (i / (2 + wide * 2) - .5) * a * .8, y + H * (1 if q > 0 else .92) + .8, 3.4, r.choice(LEAF))
    else: # Kontorhaus aus Klinker mit Pfeilern und Staffelgeschossen
        yy = y; parts = ((1, .62), (.86, .24), (.68, .14)) if fl > 5 else ((1, 1),)
        for i, (k, p) in enumerate(parts):
            hh = H * p; w, d = bw * .96 * k, 13 * (1 - i * .14); m.box(w, hh, d, 0, yy, -2.4, ['#b0705a', '#a3624c', '#c08064'][i], 1, GRASS if i < len(parts) - 1 else '#8e8a82'); n = max(2, round(w / 2.6))
            for q in range(n + 1):
                for zz in (-2.4 + d / 2 + .12, -2.4 - d / 2 - .12): m.box(.42, hh + .4, .34, (q / n - .5) * w, yy, zz, '#8a4632')
            m.box(w + .5, .45, d + .5, 0, yy + hh, -2.4, TRIM, top=GRASS if i < len(parts) - 1 else '#8e8a82'); yy += hh + .3
        m.box(1.1, H * .55, 1, bw * .4, y + H * .1, 4.7, DARK).box(.7, H * .5, 1.15, bw * .4, y + H * .12, 4.7, sign, 2)
        m.cyl(1.3, 1.3, 2, -w * .25, yy + 1.2, -4, '#8c6a4c', 10); m.lathe([(1.5, yy + 3.2), (.05, yy + 4.4)], -w * .25, -4, '#5b6670', 10)
        for a_, b_ in ((-1, -1), (1, -1), (1, 1), (-1, 1)): m.box(.16, 1.2, .16, -w * .25 + a_ * .8, yy, -4 + b_ * .8, DARK)
    ty = y + H + .8; 
    if v != 2: ac(m, bw * .28 if v == 0 else bw * .33, ty, -5, 3, 2); ac(m, -bw * .3, ty - (H * .08 if v == 1 else 0), -6)
    m.box(4.4, 3.2, .4, 0, G, 5.95, '#7fa3ab', 3).box(6, .3, 2.6, 0, G + 3.5, 7.2, sign).box(5.6, .08, .1, 0, G + 3.45, 8.45, WARM, 2)
    m.tree(-W / 2 + 1.8, 9.8, .9).tree(W / 2 - 1.8, 9.8, .9); bench(m, -3.4, 10.2); lamp(m, 4.6, 10.6)
    if wide: bench(m, 9, 10.2); lamp(m, -9, 10.6); para(m, 7.4, 8.6, sign); para(m, 10.6, 8.8, '#f4eee0')
    m.bake()

# ═══ Industrie ═══════════════════════════════════════════════════════════
def fabrik(lvl, v, hi, wide):
    W = 31 if wide else 15; m = Model(f"I{hi}{lvl}{v}{'w' if wide else ''}", 7); m.ground(W, 23, '#a29b8d'); wall = ['#b9a27f', '#8f9ea1', '#b0705a'][v]; h = (8 if hi else 5) + lvl * .8; bw = W - 2.5; r = m.r; zf = 4.5; skin = 1 if lvl > 3 else 0
    path(m, bw, 6, 0, 8.2, ASPH, h=.05); m.box(bw, h, 14, 0, G, -2.5, wall, skin, '#78756d'); m.box(bw + .12, .9, 14.12, 0, G, -2.5, '#8b867b'); y = G + h
    if not skin:
        for q in range(round(bw / 2.4) + 1): # Wellblechrippen
            X = (q / round(bw / 2.4) - .5) * bw
            for zz in (zf + .04, -9.54): m.box(.16, h, .12, X, G, zz, '#d8cdb8' if v != 1 else '#c3cbca')
        for q in (-1, 1):
            for i in range(5): m.box(.12, h, .16, q * (bw / 2 + .04), G, -8.4 + i * 3, '#d8cdb8' if v != 1 else '#c3cbca')
        m.box(bw * .94, .9, .12, 0, G + h - 1.7, zf + .1, '#8fb0b5', 5).box(bw * .94, .9, .12, 0, G + h - 1.7, -9.6, '#8fb0b5', 5)
    if v == 0: # Sheddach
        n = 5 if wide else 3; b = bw / n
        for i in range(n):
            a, c = -bw / 2 + i * b, -bw / 2 + (i + 1) * b
            m.face([(a, y, 4.4), (c, y + 2.2, 4.4), (c, y + 2.2, -9.4), (a, y, -9.4)], '#8f9a9c'); m.face([(c, y + 2.2, 4.4), (c, y, 4.4), (c, y, -9.4), (c, y + 2.2, -9.4)][::-1], '#9dc0c6', 5)
            m.face([(a, y, 4.4), (c, y, 4.4), (c, y + 2.2, 4.4)], wall); m.face([(c, y, -9.4), (a, y, -9.4), (c, y + 2.2, -9.4)], wall)
            for q in range(5): Z = 4.4 - q * 3.45; m.tube([(c + .05, y, Z), (c + .05, y + 2.25, Z)], .07, TRIM, 4, cap=False)
    else:
        parapet(m, bw, 14, 0, y, -2.5, '#cfc6b3' if v == 1 else '#8a4632', '#78756d', .6)
        for q in range(2 + wide * 2): X = -bw * .3 + q * 4.4; (m.box(2.4, .7, 4, X, y + .6, .5, '#9dc0c6', 5, '#9dc0c6', taper=.8) if X < bw / 2 - 4 else None)
    if v == 1: # Silos mit Laufsteg
        n = 4 if wide else 2
        for i in range(n): tank(m, -bw / 2 + 2.6 + i * 4.7, -7, 2.1, h + 3.4 + (i % 2) * .8, '#d3cfc3', '#8e8a82', seg=14)
        L = -bw / 2 + 2.6 + (n - 1) * 4.7; m.box(L + bw / 2 + 1, .2, 1.1, (L - bw / 2 + 2) / 2, y + 4.7, -4.9, METAL); rail(m, -bw / 2 + 1, -4.4, L + 1.4, -4.4, y + 4.9)
        pipe(m, [(-bw / 2 + 2.6, y + 5.6, -7), (-bw / 2 + 2.6, y + 6.4, -4), (0, y + 3.2, 0), (0, y + .5, 1)], .28)
    if v == 2 or hi: # Schornstein: Position gehört zum Rauch im Spiel (cityview.ts, extras)
        stack(m, bw / 2 - 2.5, -7.5, 1.15, G + h + 9); m.box(2.9, 1.4, 2.9, bw / 2 - 2.5, y, -7.5, '#8a4632')
    if v == 2:
        n = 4 if wide else 2
        for q in range(n + 1): m.box(.5, h + .5, .4, (q / n - .5) * bw, G, zf + .12, '#8a4632')
        for q in range(n): m.box(bw / n * .55, .3, .3, ((q + .5) / n - .5) * bw, G + h - .55, zf + .14, TRIM)
        pipe(m, [(-bw * .3, y, -6), (-bw * .3, y + 2.6, -6), (bw / 2 - 5, y + 2.6, -7), (bw / 2 - 3.4, y + 1.2, -7.4)], .38)
    if hi: # Nebenanlage auf dem Dach und an der Seite
        m.box(bw * .3, 3.2, 5, -bw * .28 if v != 1 else bw * .05, y + (0 if v else 2.2), .3 if v == 1 else -3.6, '#7d8a8d', 1 if lvl > 2 else 0); ac(m, bw * .1, y + (.6 if v else 2.2), 1.6)
        pipe(m, [(-bw / 2 - .4, G + .6, -8), (-bw / 2 - .4, G + h * .7, -8), (-bw / 2 - .4, G + h * .7, 2), (-bw / 2 - .4, G + .5, 2)], .26, '#c98b3f')
        for i in range(lvl // 2 + 1): m.lathe([(.55, y), (.55, y + 1.5), (.8, y + 1.7), (.05, y + 2.2)], -bw * .1 + i * 2, -7.6, '#b9bdb9', 8, smooth=False)
    # Tore, Laderampe, Hof
    for X in ((-bw * .27, bw * .18) if not wide else (-bw * .36, -bw * .14, bw * .12, bw * .34)): gate(m, X, zf + .12, 3.1, 3.3); m.box(3.9, .16, 1.7, X, G + 3.75, zf + .95, METAL)
    m.box(bw * .92, .1, .1, 0, G + 4.3, zf + .3, WARM, 2)
    crates(m, -W / 2 + 2, 8.6, 2 + min(lvl, 4)); car(m, W / 2 - 3.4, 9.2, pi / 2, '#f1ede4')
    if wide: crates(m, 4, 9, 4); tank(m, W / 2 - 3, 7, 1.3, 2.6, '#c98b3f', '#8a6a48', seg=10)
    rail(m, -W / 2 + .3, 11.2, -W / 2 + W * .36, 11.2, G, METAL, 1.2); rail(m, W / 2 - W * .28, 11.2, W / 2 - .3, 11.2, G, METAL, 1.2)
    m.bake()

# ═══ Büros: flach (O0) und Stufen 1–3 dicht (O1) ═════════════════════════
def kontor(lvl, v, hi, wide):
    W = 31 if wide else 15; m = Model(f"O{hi}{lvl}{v}{'w' if wide else ''}", 8); base(m, W); F = 3.5; fl = ([7, 11, 16][lvl - 1] + v * 2) if hi else 2 + lvl; h = fl * F; bw = W - 3.4; r = m.r; g = ['#7fa3ab', '#83a89a', '#b3a58c'][v]
    if v == 0: # Glaskubus mit Deckenbändern und versetztem Oberteil
        k = .68 if hi else 1; h1 = round(fl * k) * F; m.box(bw, h1, 12.4, 0, G, -1.6, g, 4, GRASS)
        for f in range(1, round(h1 / F) + 1): m.box(bw + .7, .22, 13.1, 0, G + f * F - .1, -1.6, TRIM, top=GRASS if f * F > h1 - 1 else TRIM)
        if hi:
            w2 = bw * .72; ox = bw * .1; m.box(w2, h - h1, 10, ox, G + h1, -2, '#8fb4bc', 4)
            for i in range(round(w2 / 1.7) + 1): m.box(.14, h - h1 + .8, .4, ox + (i / round(w2 / 1.7) - .5) * w2, G + h1, 3.15, TRIM)
            m.box(w2 + .3, .4, 10.6, ox, G + h, -1.9, TRIM, top='#7f8a86'); ac(m, ox, G + h + .4, -4, 3); m.tube([(ox + 2, G + h, -2), (ox + 2, G + h + 7, -2)], .15, '#d7d2c6', 5, r1=.03)
            for i in range(3 + wide * 3): m.blob(.6, (i / (2 + wide * 3) - .5) * (bw - 1.5), G + h1 + .5, 4, r.choice(LEAF))
        else: solar(m, -bw * .22, G + h + .1, -2.4, bw * .4, 2.2); solar(m, bw * .24, G + h + .1, -2.4, bw * .4, 2.2); solar(m, 0, G + h + .1, -5.8, bw * .7, 2.2)
    elif v == 1: # abgerundeter Baukörper mit senkrechten Lamellen
        sx = bw / 12.4; q8 = lambda a, e=0: (lambda c, s, q: (c * q * (bw / 2 + e), -1.6 + s * q * (6.2 + e)))(cos(a), sin(a), (abs(cos(a)) ** 5 + abs(sin(a)) ** 5) ** -.2); N = 28 if not wide else 40; per = 2 * (bw + 12.4) * .93
        m.surf(lambda u, t: (lambda p: (p[0], G + t * h, p[1]))(q8(-u * TAU)), N, 1, g, 4, uv=(per, h))
        ps = [q8(-i / N * TAU, .3) for i in range(N)]
        for f in range(1, fl + 1, 1 if fl < 9 else 2):
            yy = G + f * F; m.face([(p[0], yy + .14, p[1]) for p in ps], TRIM if f < fl else GRASS); m.face([(p[0], yy - .14, p[1]) for p in reversed(ps)], TRIM)
            for i in range(N): a, b = ps[i], ps[(i + 1) % N]; m.face([(a[0], yy - .14, a[1]), (b[0], yy - .14, b[1]), (b[0], yy + .14, b[1]), (a[0], yy + .14, a[1])], TRIM, smooth=True)
        m.box(bw * .4, 2.6, 5, 0, G + h + .1, -2, '#cfd3cc', 0, '#8e8a82'); ac(m, bw * .3, G + h + .14, -3)
        for i in range(4 + wide * 3): m.blob(.55, (i / (3 + wide * 3) - .5) * bw * .7, G + h + .5, 3.2, r.choice(LEAF))
        if hi: m.box(bw * .3, .9, .2, 0, G + h + 1.4, .55, '#ffe6b4', 2)
    else: # Steinfassade mit tiefem Raster, dicht: gestaffelt
        parts = ((1, .55), (.84, .28), (.66, .17)) if hi else ((1, 1),); y = G
        for i, (k, p) in enumerate(parts):
            hh = max(1, round(fl * p)) * F; w, d = bw * k, 12.4 * (1 - i * .12); ox = (0, .5, -.4)[i] * (2 if wide else .6); m.box(w, hh, d, ox, y, -1.6, '#8a9aa3', 4, GRASS); n = max(3, round(w / 2.5))
            for q in range(n + 1):
                for zz in (-1.6 + d / 2 + .15, -1.6 - d / 2 - .15): m.box(.42, hh, .5, ox + (q / n - .5) * w, y, zz, '#dccfb6')
            for q in range(5):
                for s in (-1, 1): m.box(.5, hh, .42, ox + s * (w / 2 + .15), y, -1.6 + (q / 4 - .5) * d, '#dccfb6')
            for f in range(0, round(hh / F) + 1): m.box(w + .5, .4, d + .5, ox, y + f * F - .1, -1.6, '#dccfb6', top=GRASS if f == round(hh / F) else '#dccfb6')
            y += hh
            for q in range(3 + wide * 2): m.blob(.5, ox + (q / (2 + wide * 2) - .5) * (w - 1.2), y + .6, -1.6 + d / 2 - .5, r.choice(LEAF))
        m.box(3.4, 2.4, 3, ox, y + .3, -2.4, '#a39e94'); 
        if hi: m.tube([(ox, y + 2.4, -2.4), (ox, y + 8, -2.4)], .14, '#d7d2c6', 5, r1=.03).box(.35, .35, .35, ox, y + 8, -2.4, '#ff4a33', 2)
    entry(m, 0, 5, 3.6 if not wide else 5); path(m, 5, 5, 0, 8.8, '#d3cbbb'); bench(m, -4, 10); bench(m, 4, 10)
    if wide: lamp(m, -8, 10.4); lamp(m, 8, 10.4); hedge(m, 5, -10, 7.2); hedge(m, 5, 10, 7.2)
    m.bake()

for _l in range(1, 6):
    for _v in range(3, 6): haus(_l, _v)
    for _v in range(3):
        haus(_l, _v); laden(_l, _v); fabrik(_l, _v, 0, 0); kontor(_l, _v, 0, 0)
        for _w in (0, 1):
            kaufhaus(_l, _v, _w); fabrik(_l, _v, 1, _w)
            if _l < 4: etage(_l, _v, _w); kontor(_l, _v, 1, _w)
