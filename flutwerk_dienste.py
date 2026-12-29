# flutwerk_dienste.py — alle Dienstgebäude und Parks, eingebunden von flutwerk_modelle.py nach flutwerk_haeuser.py.
def dienst(name, w, d, col=PAVE, ao=8): m = Model(name, ao); m.ground(w - .6, d - .6, col); return m
def schild(m, x, y, z, w, h, color, back=DARK): return m.box(w + .4, h + .3, .2, x, y - .15, z, back).box(w, h, .3, x, y, z, color, 2)
def kreuz(m, x, y, z, s, color='#3fb072'): return m.box(s, s * .32, .3, x, y - s * .16, z, color, 2).box(s * .32, s, .32, x, y - s * .5, z, color, 2)
def zaun(m, w, d, luecke=6, color=METAL):
    a, b = w / 2 - .7, d / 2 - .7; g = luecke / 2
    for p in ((-a, b, -g, b), (g, b, a, b), (-a, -b, a, -b), (-a, -b, -a, b), (a, -b, a, b)): rail(m, *p, G, color, 1.3)
    return m
def becken(m, r, h, x, z, wasser=WATER, rand='#cfc8b8', arm=True):
    m.lathe([(r, G), (r, G + h), (r - .4, G + h), (r - .4, G + h - .5)], x, z, rand, 24, cap=wasser, smooth=False)
    if arm:
        m.box(r * 1.9, .14, .8, x, G + h + .1, z, '#8fa3a6'); rail(m, x - r * .92, z + .4, x + r * .92, z + .4, G + h + .24, TRIM, .9); m.cyl(.7, .5, 1.4, x, G + h - .4, z, METAL, 10)
    return m
def saeule(m, x, z, r, h, y=G, color='#f4eee0'): return m.box(r * 2.6, .3, r * 2.6, x, y, z, color).cyl(r, r * .84, h - .6, x, y + .3, z, color, 10).box(r * 2.5, .3, r * 2.5, x, y + h - .3, z, color)

# ── Energie ──────────────────────────────────────────────────────────────
def solarfeld():
    m = dienst('solar', 48, 32, LAWN)
    for j in range(4):
        for i in range(5):
            x, z = -18.6 + i * 9.3, -10.6 + j * 6.4
            if j == 3 and i == 4: continue
            solar(m, x, G + .5, z, 8.4, 3.6, 0, .55)
            for q in (-3, 3): m.box(.18, 1.7, .18, x + q, G, z - .4, METAL)
    m.box(5, 2.8, 3.4, 18.4, G, 9, '#dfe0d8', bev=.08).box(5.3, .2, 3.7, 18.4, G + 2.8, 9, '#2f8f83').box(1, 2, .1, 17.4, G, 10.75, METAL).box(1.6, 1.4, 1.2, 14, G, 9.4, '#8f9ea1'); zaun(m, 47.4, 31.4, 7)
    for i in range(12): shrub(m, m.r.uniform(-22, 22), m.r.choice([-14.4, 14.2]), .5)
    m.bake()
def gezeitenwerk():
    m = dienst('gezeiten', 32, 24)
    m.box(29, 4.2, 9, 0, G, 4.4, '#d9d2c2', 1).box(29.4, .5, 9.4, 0, G + 4.2, 4.4, '#2f8f83', top=GRASS); m.box(12, 2.4, .2, -7, G + 1, 8.95, '#8fb0b5', 5); gate(m, 8, 9, 4, 3.4)
    for x in (-10, 0, 10):
        m.lathe([(3.9, G), (3.9, 2.2), (3.5, 2.6), (3.5, 6), (2.8, 6.8)], x, -5.4, '#2f8f83', 20, cap='#235f58'); m.lathe([(3.56, 4.4), (3.62, 4.6), (3.56, 4.8)], x, -5.4, '#9fe6ff', 20, 2, cap=False)
        m.cyl(1.3, .9, 2, x, 6.8, -5.4, '#f0562f', 12).cyl(.35, .35, 1.3, x, 8.8, -5.4, METAL, 8)
        for k in range(6): a = k * pi / 3; m.box(.3, 3.6, .9, x + sin(a) * 3.7, 2.4, -5.4 + cos(a) * 3.7, '#287a70', rot=a)
        pipe(m, [(x, 4, -2), (x, 4, .5)], .7, '#8fa3a6')
    m.box(30, .35, 1.6, 0, 7.6, -9.6, TRIM); rail(m, -14.8, -10.3, 14.8, -10.3, 7.95)
    for x in (-14.5, -5, 5, 14.5): m.box(.5, 7.5, .5, x, G, -9.6, METAL)
    m.box(1.6, 1.6, 2.6, 6, 7.95, -9.6, '#e0a82e', bev=.1); m.bake()
def gaskraft():
    m = dienst('gas', 48, 40, '#a9a396', 12); path(m, 46, 9, 0, 15, ASPH, h=.05)
    m.box(22, 11, 17, -10.5, G, -7, '#c2b59d', 1, '#77736b'); parapet(m, 22, 17, -10.5, G + 11, -7); m.box(22.2, 1.2, 17.2, -10.5, G + 7.6, -7, '#d9562f')
    for i in range(4): ac(m, -18 + i * 5, G + 11.7, -10, 3, 2)
    m.box(12, 7.4, 13, 9.6, G, -8.5, '#8f9ea1', 0, '#6f7a7c')
    for i in range(6): m.box(.2, 7.4, .2, 4.2 + i * 2.16, G, -1.95, '#c3cbca')
    m.box(5, 13, 6, 19.4, G, -8.5, '#7d8a8d'); pipe(m, [(10, 7.6, -5), (10, 9.5, -5), (10, 9.5, 2), (10, 6, 6)], .9); pipe(m, [(16, 5, -4), (16, 5, 3), (14, 5, 6.5)], .7)
    for x in (6, 14): stack(m, x, 8, 1.7, 27, G, '#e2dccd', '#d9562f', 9) # Lage gehört zum Rauch im Spiel
    m.box(12, 1.6, 4, 10, G, 8, '#8b867b')
    m.lathe([(5, G), (4.1, 2.6), (3.5, 5.4), (3.55, 7.2), (3.9, 8.8), (3.6, 8.8), (3.3, 7.2)], -15, 11.6, '#e4ddcf', 26, cap='#8e8a82')
    tank(m, -4, 11.6, 2.8, 5, '#e2dccd', '#d9562f'); gate(m, -14, 1.55, 5, 5.4); gate(m, -7, 1.55, 5, 5.4)
    for i in range(3):
        X = 20; Z = 3.2 + i * 4; m.box(2, 2, 2, X, G, Z, '#7d8a8d'); 
        for q in (-.5, .5): m.lathe([(.2, 2.2), (.32, 2.5), (.2, 2.8), (.32, 3.1), (.15, 3.4)], X + q, Z, '#b4523c', 6, smooth=False)
    zaun(m, 47.4, 39.4, 9); m.bake()
def biowerk():
    m = dienst('bio', 40, 32, PAVE, 10); m.box(15, 8.6, 18, -10.5, G, -3.5, '#a8603f', 1); gable(m, 15, 4, 18, -10.5, G + 8.6, -3.5, '#5b6670', '#a8603f', 'z'); m.box(15.2, 1, 18.2, -10.5, G, -3.5, '#8b867b'); gate(m, -13.6, 5.6, 4.2, 4.6, '#54774a'); gate(m, -7.4, 5.6, 4.2, 4.6, '#54774a')
    for z in (-8, 5): # Fermenter mit grüner Folienhaube
        m.lathe([(6, G), (6, 4.6), (6.2, 4.6), (6.2, 5)], 10, z, '#35887e', 28, cap=False); m.dome(6.1, 10, 5, z, '#7fae5a', .62, 28, 0, 5); m.lathe([(6.06, 2.4), (6.06, 2.7)], 10, z, TRIM, 28, cap=False); m.cyl(.3, .3, 1, 10, 8.6, z, METAL, 8)
        for k in range(8): a = k * TAU / 8; m.box(.25, 4.6, .3, 10 + sin(a) * 6.05, G, z + cos(a) * 6.05, '#2b6f67', rot=a)
    stack(m, -.8, -12, 1.1, 22, G, '#d7d2c6', '#54774a', 5); pipe(m, [(4, 3.6, -8), (1, 3.6, -8), (-.6, 3.6, -11)], .4, '#c98b3f'); pipe(m, [(4, 3.4, 5), (.6, 3.4, 5), (.6, 3.4, -8)], .3, '#c98b3f')
    for i in range(6): m.box(1.9, 1.4, 1.4, -16 + (i % 3) * 2.1, G + (i // 3) * 1.4, 11.5, '#c9a45c', bev=.2)
    car(m, -3, 11.6, pi / 2, '#54774a'); m.tree(17.4, 13, 1.1).tree(-17.6, -14, 1.1); m.bake()
def erdwaerme():
    m = dienst('waerme', 40, 32, '#b7b1a2', 10); m.box(22, 6.6, 11.5, -6, G, -8, '#e8dfcc', 1); parapet(m, 22, 11.5, -6, G + 6.6, -8, '#35887e', GRASS); m.box(9.5, 10, 17, 13, G, -4, '#8fb4b0', 4); parapet(m, 9.5, 17, 13, G + 10, -4)
    for i in range(6): # Bohrköpfe und Leitungsharfe
        x = -16 + i * 4; m.lathe([(1.5, G), (1.5, 1), (.8, 1.3), (.8, 4), (1.2, 4.3), (1.2, 5.2), (.5, 5.8)], x, 4.4, '#7d8a8d', 14); m.lathe([(1.26, 4.6), (1.26, 4.9)], x, 4.4, '#e2662f', 14, cap=False); pipe(m, [(x, 3, 4.4), (x, 3, 9.4)], .32, '#e2662f' if i % 2 else '#35887e'); m.box(.3, 2.8, .3, x, G, 8.2, METAL)
    pipe(m, [(-17, 3, 9.8), (6, 3, 9.8), (8, 3, 8), (8, 3, 2)], .55, '#c9d0cc'); pipe(m, [(-12, 7, -8), (-12, 9, -8), (8, 9, -8), (8.4, 9, -7)], .6, '#c9d0cc')
    for i in range(3): m.lathe([(1.7, G + 7), (1.5, 8.6), (1.8, 9.6)], -14 + i * 5, -10, '#d7d2c6', 14, cap=DARK)
    gate(m, 13, 4.6, 4, 4); schild(m, 13, 7.4, 4.7, 5, 1, '#ff9a5a'); m.tree(17, 12, 1.1).tree(-17.6, 12.6, 1); car(m, 12, 11, pi / 2); m.bake()

# ── Wasser und Müll ──────────────────────────────────────────────────────
def ziehbrunnen():
    m = dienst('brunnen', 16, 16, LAWN, 4); m.lathe([(4.6, G), (4.6, G + .1)], 0, 0, SAND, 20)
    m.lathe([(1.9, G), (1.9, 1.5), (1.45, 1.5), (1.45, 1)], 0, 0, '#b9ad98', 16, cap=WATER, smooth=False)
    for i in range(16): a = i * TAU / 16; m.box(.62, .32, .56, sin(a) * 1.72, 1.4, cos(a) * 1.72, m.r.choice(['#c9bda6', '#a99d88', '#b9ad98']), rot=a, bev=.05)
    for q in (-1, 1): m.box(.26, 3.3, .26, q * 1.95, G, 0, '#6a4f3a')
    gable(m, 4.2, 1.5, 3.2, 0, 3.4, 0, '#2f8f83', '#6a4f3a', 'x', .3); m.tube([(-1.9, 2.6, 0), (2.5, 2.6, 0)], .13, WOOD, 7); m.tube([(0, 2.6, 0), (0, 1.9, 0)], .04, TRIM, 4); m.lathe([(.22, 1.5), (.3, 1.95)], 0, 0, '#8c6a4c', 8, cap=DARK)
    path(m, 1.8, 5, 0, 5.1, SAND); bench(m, -4.6, 2.6, .9); bench(m, 4.6, 2.6, -.9)
    for x, z in ((-5.4, -5), (5.4, -4.6), (-6, 6)): m.tree(x, z, 1.05)
    for i in range(5): shrub(m, m.r.uniform(-6, 6), -6.6, .55)
    m.bake()
def wasserturm():
    m = dienst('turm', 16, 16, LAWN, 6); m.lathe([(5.6, G), (5.6, G + .12)], 0, 0, SAND, 22)
    m.lathe([(3.3, G), (3, 3), (2.4, 9), (2.3, 15), (3.2, 18), (5.6, 20.6)], 0, 0, '#ad5b42', 20); m.lathe([(5.7, 20.6), (6, 20.8), (6, 21.3)], 0, 0, TRIM, 24)
    m.lathe([(5.7, 21.3), (5.7, 26)], 0, 0, '#ede5d3', 24, 1); m.lathe([(6.1, 26), (6.1, 26.5), (4.6, 28.6), (1.6, 30.4), (1.2, 30.5)], 0, 0, '#35887e', 24); m.cyl(1, 1, 1.6, 0, 30.5, 0, TRIM, 10).lathe([(1.3, 32.1), (.05, 33.5)], 0, 0, '#35887e', 10); m.tube([(0, 33.4, 0), (0, 36, 0)], .07, '#e8c56a', 5)
    for i in range(12): a = i * TAU / 12; m.box(.3, 5, .3, sin(a) * 5.8, 21.2, cos(a) * 5.8, '#ad5b42', rot=a)
    for i in range(4): win(m, 0, 4.4 + i * 3.4, 2.95 - i * .16, .7, 1.4)
    door(m, 0, 3.15, 1.4, 2.5); path(m, 2, 4.4, 0, 5.5, SAND); m.tree(-5.6, -5.2, 1.2).tree(5.8, -4.4, 1.05).tree(5.8, 5.8, .8); m.box(1.6, 1.4, 1.1, -4.8, G, 4.6, '#35887e', bev=.08); m.bake()
def wasserwerk():
    m = dienst('wasserwerk', 32, 32, PAVE, 9); m.box(16, 5.8, 10, -6.4, G, 6, '#dccfb6', 1); hip(m, 16, 3, 10, -6.4, G + 5.8, 6, '#3f5661', .6); m.box(4, 7.4, 1.6, -6.4, G, 10.6, '#efe6d4'); gable(m, 4, 1.8, 1.8, -6.4, G + 7.4, 10.6, '#3f5661', '#efe6d4', 'z', .3); door(m, -6.4, 11.45, 2, 3.2, 0, '#2f8f83'); m.box(1.3, 1.3, .1, -6.4, 5.2, 11.44, '#8fb0b5', 5)
    for x in (-10.4, 0, 10.4): becken(m, 4.6, 1.5, x, -8.6, '#4f97a3')
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)): m.tube([(9.6 + a * 2.9, G, 7 + b * 2.9), (9.6 + a * 2, 13, 7 + b * 2)], .24, METAL, 6)
    for y, q in ((4.6, 2.6), (9, 2.3)):
        for a in range(4): t0, t1 = a * pi / 2 + pi / 4, (a + 1) * pi / 2 + pi / 4; m.tube([(9.6 + sin(t0) * q * 1.414, y, 7 + cos(t0) * q * 1.414), (9.6 + sin(t1) * q * 1.414, y, 7 + cos(t1) * q * 1.414)], .11, METAL, 4, cap=False)
    m.lathe([(1, 12), (3.8, 13.6), (3.8, 17.4), (4.1, 17.5), (.1, 20)], 9.6, 7, '#4f97a3', 20, tint=lambda u, y: '#e8e2d4' if y > 17.4 or 15 < y < 16 else '#4f97a3'); m.tube([(9.6, G, 7), (9.6, 12.4, 7)], .45, '#8fa3a6', 8)
    pipe(m, [(-10, 1, -3.6), (-10, 1, .9)], .4, '#2f8f83'); pipe(m, [(0, 1, -3.6), (0, 1, 0), (-4, 1, .9)], .4, '#2f8f83'); m.tree(-14, 13.8, 1).tree(14, 14, .9); m.bake()
def klaerteich():
    m = dienst('sicker', 32, 24, LAWN, 5)
    for cx, cz, rx, rz, c in ((-5.5, 0, 8.6, 9, '#5d7f6a'), (9.4, -2.4, 4.6, 6.6, '#6d8a72')):
        m.lathe([(1, G), (1.06, G + .5), (.96, G + .55), (.9, G + .2)], cx, cz, '#a39c86', 30, sx=rx, sz=rz, cap=c)
        for i in range(26):
            a = m.r.random() * TAU; q = m.r.uniform(.84, .95); X, Z = cx + sin(a) * rx * q, cz + cos(a) * rz * q; t = m.r.uniform(1.3, 2.4); c2 = m.r.choice(['#8c9a50', '#a9a55c', '#6d8f4c'])
            for k in range(3): b = k * 2.1; m.face([(X + cos(b) * .12, G + .2, Z + sin(b) * .12), (X - cos(b) * .12, G + .2, Z - sin(b) * .12), (X + sin(b) * .3, G + t, Z + cos(b) * .3)], c2); m.face([(X - cos(b) * .12, G + .2, Z - sin(b) * .12), (X + cos(b) * .12, G + .2, Z + sin(b) * .12), (X + sin(b) * .3, G + t, Z + cos(b) * .3)], c2)
        for i in range(7): a = m.r.random() * TAU; q = m.r.random() * .7; m.lathe([(.5, G + .24), (.5, G + .27)], cx + sin(a) * rx * q, cz + cos(a) * rz * q, '#7fa84a', 7)
    m.box(1.4, .16, 6, 3.4, G + .5, 4.6, WOOD); m.box(3, 2.4, 2.6, 11.6, G, 8, '#a8603f'); gable(m, 3, 1, 2.6, 11.6, G + 2.4, 8, '#5b6670', '#a8603f', 'x', .25, .1); door(m, 11.6, 9.35, .9, 2); pipe(m, [(2.6, .8, -2), (5.2, .8, -2)], .3)
    for x, z in ((-14, -10), (14, -10), (-14.4, 9.8), (5, 10)): m.tree(x, z, 1)
    m.bake()
def pflanzenklaer():
    m = dienst('filter', 48, 32, LAWN, 5)
    for i, x in enumerate((-16.5, -3, 10.5)):
        for j, z in enumerate((-7.6, 7)):
            m.box(12, .6, 12.4, x, G, z, '#cfc6b3').box(11.2, .1, 11.6, x, G + .58, z, '#4f8f8a' if (i + j) % 2 else '#6f9a6a')
            for k in range(26):
                X, Z = x + m.r.uniform(-5, 5), z - 4.8 + (k % 5) * 2.4 + m.r.uniform(-.4, .4); t = m.r.uniform(.8, 1.7); c = m.r.choice(['#7b9641', '#9faf54', '#5f8450', '#b0a85a'])
                m.lathe([(.42, G + .66), (.6, G + .66 + t * .6), (.05, G + .66 + t)], X, Z, c, 5, smooth=False)
    for x in (-9.75, 3.75): m.box(1.1, .3, 29, x, G + .5, 0, WOOD)
    m.box(40, .3, 1.1, -3, G + .5, -.2, WOOD); m.box(4.6, 3.4, 11, 20.4, G, -7, '#a8603f', 1); m.box(5.1, .35, 11.5, 20.4, G + 3.4, -7, TRIM, top=GRASS); door(m, 20.4, -1.4, 1.2, 2.3); solar(m, 20.4, G + 3.8, -8, 3.6, 3)
    m.lathe([(2.2, G), (2.2, 1.8)], 20.4, 5, '#cfc8b8', 16, cap=WATER); pipe(m, [(16.4, .9, 5), (18.4, .9, 5)], .3, '#2f8f83'); m.tree(20.6, 12.6, 1.2); bench(m, 20.4, 9.4); m.bake()
def klaerwerk():
    m = dienst('klaerwerk', 48, 32, PAVE, 8)
    for x in (-16.4, -3.8, 8.8): becken(m, 5.7, 1.9, x, -7.6, '#4d7f80')
    m.box(17, 4.8, 7.4, -13, G, 8, '#dccfb6', 1); parapet(m, 17, 7.4, -13, G + 4.8, 8, '#2f8f83', GRASS); gate(m, -17.6, 11.8, 3.6, 3.4); door(m, -9, 11.75, 1.4, 2.4)
    for x, z in ((2.6, 7.4), (13.4, 7.4)): # Faultürme in Eiform
        m.lathe([(2.6, G), (4.2, 2.6), (4.8, 5.2), (4.3, 8), (2.8, 10.2), (1.3, 11.4)], x, z, '#e4ddcf', 22, tint=lambda u, y: '#2f8f83' if 5 < y < 6.8 else '#e4ddcf'); m.cyl(1.4, 1.4, .8, x, 11.4, z, METAL, 10)
    m.box(10.8, .25, 1.4, 8, 11.6, 7.4, METAL); rail(m, 2.6, 8, 13.4, 8, 11.85); m.box(2.4, 12.4, 2.4, 8, G, 7.4, '#8f9ea1', 4)
    m.lathe([(2.4, G), (2.4, 1.2)], 20, -8, '#cfc8b8', 16, cap='#5d7f6a'); m.lathe([(2.4, G), (2.4, 1.2)], 20, -1.6, '#cfc8b8', 16, cap='#5d7f6a'); pipe(m, [(-10.6, .8, -7.6), (-9.6, .8, -7.6)], .4); pipe(m, [(2, .8, -7.6), (3, .8, -7.6)], .4)
    for x in (19.4, 22, -22): m.tree(x, 13, .95)
    m.bake()
def pumpwerk():
    m = dienst('pumpwerk', 16, 16, PAVE, 5); c = '#b0593f'; m.box(8.4, 5, 8, 0, G, -1.4, c); gable(m, 8.4, 2.8, 8, 0, G + 5, -1.4, '#3f5661', c, 'z', .4); m.box(8.6, .7, 8.2, 0, G, -1.4, '#a39c8f')
    for q in (-1, 1): m.box(.5, 5, .3, q * 4, G, 2.65, '#8a4632'); win(m, q * 2.7, G + 1.4, 2.6, 1.2, 2.4)
    m.box(8.6, .3, .3, 0, G + 4.8, 2.6, TRIM); gate(m, 0, 2.62, 2.2, 3.2, '#2f8f83'); win(m, 0, G + 5.7, 2.6, 1.1, 1.1); row(m, 4.2, -1.4, 7, 3, G + 1.4, 1, 2.4, pi / 2); row(m, -4.2, -1.4, 7, 3, G + 1.4, 1, 2.4, -pi / 2)
    for q in (-1, 1): pipe(m, [(q * 4.2, 1.4, -4), (q * 5.8, 1.4, -4), (q * 6.2, 1.4, -3.4), (q * 6.2, 1.4, 1), (q * 6.2, .6, 2.4), (q * 6.2, -1, 2.6)], .55, '#2f8f83'); m.box(1.4, .3, 1.4, q * 6.2, G, 2.6, '#8b867b')
    m.lathe([(.7, 2), (.7, 2.3)], 6.2, -1, '#e0a82e', 10); m.box(1.2, 1.4, .8, -4.6, G, 5.4, '#8f9ea1', bev=.06); m.tree(6, 6, .8); path(m, 3, 5, 0, 5.2, ASPH, h=.05); m.bake()
def deponie():
    m = dienst('deponie', 48, 32, '#9a8f74', 7)
    m.lathe([(1, G), (.86, 2.4), (.6, 5), (.32, 6.8), (.1, 7.4)], -9, -2.4, '#8b7f66', 14, sx=13, sz=11.4, smooth=False, tint=lambda u, y: '#7f9a58' if y < 3 else m.r.choice(['#8b7f66', '#7d725b', '#96896d'])); m.lathe([(1, G), (.8, 1.8), (.4, 3.8), (.1, 4.4)], 9, -7, '#9c8b6b', 12, sx=8, sz=6.6, smooth=False)
    for i in range(60):
        a, q = m.r.random() * TAU, m.r.random() ** .6; X, Z = -9 + sin(a) * 11 * q, -2.4 + cos(a) * 9.6 * q; m.box(m.r.uniform(.4, 1.1), m.r.uniform(.3, .8), m.r.uniform(.4, 1), X, 7 * (1 - q) ** .8 + .3, Z, m.r.choice(['#d9562f', '#f1ede4', '#3d6f9e', '#e0a82e', '#5b6670', '#2f8f83']), rot=a)
    m.box(8, 4.2, 6, 17.6, G, 8.6, '#c98b3f', 0, '#5b6670'); parapet(m, 8, 6, 17.6, G + 4.2, 8.6); gate(m, 17.6, 11.75, 4.4, 3.4); win(m, 13.6, G + 1.4, 8.6, 1.6, 1.4, -pi / 2)
    m.box(4, .3, 9, 9.6, G, 9.6, '#8f9ea1') # Waage
    # Bagger
    m.box(4.4, .9, .8, 2, G, 8, DARK, bev=.2).box(4.4, .9, .8, 2, G, 10.4, DARK, bev=.2).box(3.6, 1.5, 2.6, 2, 1.1, 9.2, '#e0a82e', bev=.15).box(1.5, 1.6, 1.3, 1, 2.6, 9.9, '#2b3a42', top='#e0a82e'); m.tube([(.6, 2.4, 8.8), (-2.2, 5.6, 7.6), (-4.6, 3.2, 6.6)], .28, '#e0a82e', 5); m.box(1.3, 1, 1.2, -4.7, 2.2, 6.5, DARK)
    for x, z in ((-1, -4), (-15, 2)): m.tube([(x, 2, z), (x, 8.6, z)], .16, TRIM, 6)
    zaun(m, 47.4, 31.4, 8); m.bake()
def wertstoffhof():
    m = dienst('recycling', 48, 32, '#a9a396', 8); m.box(25, 7.6, 15, -9.6, G, -6, '#7ea08a', 0, '#5b7a68'); vault(m, 25, 2.6, 15, -9.6, G + 7.6, -6, '#6f9280', 0, 'x', 8, '#7ea08a')
    for i in range(12): m.box(.16, 7.6, .14, -21.6 + i * 2.18, G, 1.56, '#c5d5c8')
    m.box(24, 1.2, .16, -9.6, G + 5.8, 1.6, '#8fb0b5', 5)
    for x in (-17, -9.6, -2.2): gate(m, x, 1.6, 4.6, 4.6, '#35887e')
    for k in range(3): # Kreislaufzeichen
        a = k * TAU / 3
    cs = ['#d9562f', '#2f8f83', '#e0a82e', '#5b8fd0', '#8f9ea1', '#7a5cc2']
    for i, c in enumerate(cs): # offene Container mit Inhalt
        x, z = 8 + (i % 2) * 8, -11.4 + (i // 2) * 7; m.box(6, 2.2, 3.4, x, G, z, c); m.box(5.6, .05, 3, x, G + 2.2, z, DARK)
        for q in range(4): m.box(.14, 2.2, 3.56, x - 2.4 + q * 1.6, G, z, TRIM)
        for q in range(6): m.box(.9, .7, .8, x + m.r.uniform(-2.2, 2.2), G + 1.9, z + m.r.uniform(-1, 1), m.r.choice(['#c9d0cc', '#b9a27f', '#8fb7bd', c]), rot=m.r.random() * 3)
    m.box(16, .5, 2.6, -9.6, G, 7, '#8b867b'); m.tube([(-17, 1.2, 6.8), (-4, 1.2, 6.8), (1, 3.6, 6.8)], .5, DARK, 4)
    for i in range(6): m.box(1.7, 1.5, 1.5, -19 + (i % 3) * 1.9, G + (i // 3) * 1.5, 11, ['#8fb7bd', '#c9b79a', '#d9a08a'][i % 3], bev=.06)
    car(m, -6, 11.6, pi / 2, '#f1ede4'); m.box(4, 2.8, 3, 20.4, G, 12, TRIM).box(4.4, .2, 3.4, 20.4, G + 2.8, 12, '#35887e'); win(m, 20.4, G + 1.1, 13.5, 1.8, 1.2); m.bake()

# ── Dienste ──────────────────────────────────────────────────────────────
def turm_q(m, x, z, w, h, c, dach='#5b6670'):
    m.box(w, h, w, x, G, z, c); m.box(w + .7, .6, w + .7, x, G + h, z, TRIM)
    for s in range(4):
        for f in range(int(h // 4)): win(m, x + sin(s * pi / 2) * w / 2, G + 1.6 + f * 3.7, z + cos(s * pi / 2) * w / 2, 1.2, 1.7, s * pi / 2)
    return hip(m, w, 2.2, w, x, G + h + .6, z, dach, .1, .05)
def feuerwache():
    m = dienst('wache', 32, 24, PAVE, 7); c = '#c4513a'; m.box(21, 5.4, 12, -4, G, -3.6, c); m.box(21.2, .8, 12.2, -4, G, -3.6, '#a39c8f'); parapet(m, 21, 12, -4, G + 5.4, -3.6)
    for x in (-11, -5.6, -.2): gate(m, x, 2.45, 4.2, 4.2, '#f1ede4'); m.box(3.6, .7, .3, x, G + 3, 2.5, '#8fb0b5', 5)
    m.box(4, 2.6, .12, 4.5, G + 1.2, 2.44, '#8fb0b5', 5); schild(m, -5.6, G + 4.9, 2.6, 15, .55, '#f7d774', '#8a3426'); turm_q(m, 11, -5.6, 4.8, 14.5, c); m.box(1, .7, .7, 11, G + 13, -3, '#6fb2ff', 2)
    m.box(9, 2.8, 8, -8, G + 5.4, -5, '#d9cdb8'); m.box(9.4, .3, 8.4, -8, G + 8.2, -5, TRIM, top=GRASS); row(m, -8, -1, 8.4, 3, G + 6.4, 1.4, 1.2); row(m, -4, -9.6, 20, 7, G + 1.8, 1.2, 1.5, pi)
    # Löschfahrzeug vor dem Tor
    m.box(2.3, 2.1, 6.4, -5.6, G + .5, 7, '#d13a28', bev=.12).box(2.36, .8, 1.4, -5.6, G + 1.6, 9.1, '#2b3a42').box(1.5, .25, .4, -5.6, G + 2.6, 9.2, '#6fb2ff', 2).box(.8, .16, 5, -5.6, G + 2.65, 6.4, '#d8d2c4')
    for q in (-1, 1): m.box(2.4, .8, .8, -5.6, G, 7 + q * 2, '#24282a', bev=.15)
    for x in (-13.6, -8.3, -2.9, 2.5): m.box(.14, .03, 7, x, G, 7, TRIM)
    m.tube([(13.6, G, 9), (13.6, 8, 9)], .08, TRIM, 5); m.box(1.8, 1.1, .06, 12.6, 6.7, 9, '#d9562f'); m.tree(8, 9, 1); hedge(m, 5, 11, 7); m.bake()
def berufsfeuerwehr():
    m = dienst('loeschzug', 40, 32, PAVE, 9); c = '#b8442f'; m.box(34, 6.6, 15, 0, G, -4, c, 1); m.box(34.2, 1, 15.2, 0, G, -4, '#a39c8f'); parapet(m, 34, 15, 0, G + 6.6, -4)
    for i in range(6): x = -13.5 + i * 5.4; gate(m, x, 3.55, 4.3, 4.8, '#f1ede4'); m.box(3.7, .7, .3, x, G + 3.4, 3.62, '#8fb0b5', 5); m.box(3.8, .22, .2, x, G + 5.4, 3.7, WARM, 2)
    m.box(14, 5.2, 11, 8, G + 6.6, -5, '#e8dfcc', 1); parapet(m, 14, 11, 8, G + 11.8, -5, TRIM, GRASS); solar(m, 6, G + 12.6, -4, 6, 2.4); ac(m, 12, G + 12.6, -7)
    # Übungsturm mit offenen Etagen und Außentreppe
    X, Z = -12.5, -7.6; m.box(6.4, 24, 6.4, X, G, Z, c)
    for f in range(6):
        y = G + 3.4 + f * 3.6; m.box(6.9, .3, 6.9, X, y - .5, Z, TRIM)
        for s in range(4): m.box(2.2, 2.2, .3, X + sin(s * pi / 2) * 3.15, y, Z + cos(s * pi / 2) * 3.15, '#2b3a42' if (f + s) % 3 else '#ffb060', 0 if (f + s) % 3 else 2, rot=s * pi / 2)
    m.box(7.4, .6, 7.4, X, G + 24, Z, TRIM); rail(m, X - 3.4, Z + 3.4, X + 3.4, Z + 3.4, G + 24.6); rail(m, X - 3.4, Z - 3.4, X + 3.4, Z - 3.4, G + 24.6); m.box(1, .6, .6, X, G + 24.6, Z, '#6fb2ff', 2); m.tube([(X, G + 24.6, Z), (X, G + 31, Z)], .12, TRIM, 5, r1=.03)
    for i, x in enumerate((-8.1, 8.1)): m.box(2.4, 2.1, 7, x, G + .5, 9.2, '#d13a28', bev=.12).box(2.46, .8, 1.5, x, G + 1.6, 11.6, '#2b3a42').box(1.5, .25, .4, x, G + 2.6, 11.7, '#6fb2ff', 2); m.box(.7, .25, 6.6, x, G + 2.75, 8.6, '#d8d2c4').box(2.5, .8, .9, x, G, 11, '#24282a', bev=.15).box(2.5, .8, .9, x, G, 7.2, '#24282a', bev=.15)
    for i in range(7): m.box(.14, .03, 8.6, -16.2 + i * 5.4, G, 9, TRIM)
    m.tree(18, 13.4, .9).tree(-18, 13.4, .9); m.bake()
def polizeiposten():
    m = dienst('polizei', 24, 24, PAVE, 7); m.box(17, 7.4, 11.4, 0, G, -3.2, '#e6e3d9'); m.box(17.2, .9, 11.6, 0, G, -3.2, '#8b867b'); m.box(17.3, .9, 11.7, 0, G + 3.5, -3.2, '#2f5f88'); parapet(m, 17, 11.4, 0, G + 7.4, -3.2, '#2f5f88')
    for f in (0, 1):
        for q in (-6.6, -4.2, 4.2, 6.6): win(m, q, G + 1.3 + f * 3.6, 2.5, 1.4, 1.5, 0, '#2f5f88')
        row(m, 0, -8.9, 16, 6, G + 1.3 + f * 3.6, 1.3, 1.5, pi, '#2f5f88'); row(m, 8.5, -3.2, 10, 4, G + 1.3 + f * 3.6, 1.2, 1.5, pi / 2, '#2f5f88'); row(m, -8.5, -3.2, 10, 4, G + 1.3 + f * 3.6, 1.2, 1.5, -pi / 2, '#2f5f88')
    m.box(5, 7.9, 1.4, 0, G, 2.8, '#8fb4c4', 4).box(6, .3, 3, 0, G + 3.1, 4.4, '#2f5f88'); door(m, 0, 3.55, 2, 2.5, 0, '#2b3a42'); schild(m, 0, G + 5.6, 3.6, 3.4, .9, '#6fb2ff', '#22455f')
    m.tube([(5, G + 8, -5), (5, G + 16, -5)], .14, '#d7d2c6', 5, r1=.04); m.lathe([(.9, G + 13.4), (1.3, G + 13.9)], 5, -5, TRIM, 10); ac(m, -4, G + 8.1, -5)
    for x in (-8, -4.8): car(m, x, 7.6, 0, '#2f6fa8'); m.box(1, .2, .35, x, G + 1.48, 7.6, '#6fb2ff', 2)
    for x in (-9.6, -6.4, -3.2): m.box(.12, .03, 5, x, G, 7.6, TRIM)
    m.tree(9.4, 9, 1).tree(6, 9.6, .85); lamp(m, 3, 9.6); m.bake()
def praesidium():
    m = dienst('revier', 40, 32, PAVE, 10); b = '#284984'; m.box(34, 4.8, 17, 0, G, -4, '#e8e2d4', 3); m.box(34.6, .8, 17.6, 0, G + 4.8, -4, b, top=GRASS)
    m.box(18, 15, 14, -7, G + 5.6, -4, '#7f9fb4', 4); 
    for i in range(9): m.box(.3, 15.4, .5, -15.8 + i * 2.2, G + 5.6, 3.2, TRIM)
    for f in (5, 10): m.box(18.4, .4, 14.4, -7, G + 5.6 + f, -4, b)
    parapet(m, 18, 14, -7, G + 20.6, -4); m.lathe([(4, G + 21.3), (4, G + 21.6)], -9, -4, '#5b6670', 20); m.box(.4, .05, 3, -10, G + 21.6, -4, TRIM).box(.4, .05, 3, -8, G + 21.6, -4, TRIM).box(2, .05, .4, -9, G + 21.6, -4, TRIM)
    m.box(12, 7.4, 13, 9.6, G + 5.6, -4.4, '#e8e2d4', 1); parapet(m, 12, 13, 9.6, G + 13, -4.4, b, GRASS); m.tube([(12, G + 13.6, -7), (12, G + 25, -7)], .2, '#d7d2c6', 6, r1=.05); m.box(.4, .4, .4, 12, G + 25, -7, '#ff4a33', 2)
    m.box(9, .4, 4.4, -3, G + 4, 6.4, b); 
    for q in (-3.8, 3.8): m.box(.35, 3.9, .35, -3 + q, G, 8.2, TRIM)
    schild(m, -3, G + 4.55, 8.4, 7, .9, '#6fb2ff', b)
    for i in range(4): car(m, 6 + i * 3.2, 11, 0, '#2f6fa8' if i % 2 else '#f1ede4'); m.box(1, .2, .35, 6 + i * 3.2, G + 1.48, 11, '#6fb2ff', 2)
    for i in range(5): m.box(.12, .03, 5, 4.4 + i * 3.2, G, 11, TRIM)
    m.tree(-17.6, 12.6, 1.1).tree(-12, 13, 1); hedge(m, 7, -13.6, 9.4); m.bake()
def aerztehaus():
    m = dienst('praxis', 24, 24, PAVE, 6); m.box(16, 6.8, 10.4, 0, G, -3, '#f1ede4'); m.box(16.2, .8, 10.6, 0, G, -3, '#3f9b6c'); parapet(m, 16, 10.4, 0, G + 6.8, -3, TRIM, GRASS)
    for f in (0, 1): row(m, 0, 2.2, 15, 6 if f else 1, G + 1.2 + f * 3.3, 1.5 if f else .8, 1.5) if f else None; row(m, 0, -8.2, 15, 5, G + 1.2 + f * 3.3, 1.4, 1.5, pi); row(m, 8, -3, 9, 3, G + 1.2 + f * 3.3, 1.4, 1.5, pi / 2); row(m, -8, -3, 9, 3, G + 1.2 + f * 3.3, 1.4, 1.5, -pi / 2)
    m.box(8, 2.6, .14, -3, G + .4, 2.24, '#8fb0b5', 5)
    for i in range(5): m.box(.12, 2.6, .22, -7 + i * 2, G + .4, 2.26, TRIM)
    m.box(6, .3, 3, 3.6, G + 3, 3.8, '#3f9b6c'); m.box(.2, 3, .2, 6.2, G, 5, TRIM); m.box(.2, 3, .2, 1, G, 5, TRIM); door(m, 3.6, 2.3, 2, 2.4, 0, '#8fb0b5'); kreuz(m, 6.4, G + 8.8, 1.6, 2.2); m.box(.2, 1.2, .2, 6.4, G + 7, 1.6, METAL)
    solar(m, -3, G + 7.5, -3, 6, 2.2); ac(m, 3, G + 7.5, -5.6)
    m.tree(-9.4, 8.6, 1).tree(9.4, 8.6, 1); bench(m, -4.6, 7.4); hedge(m, 6, -5, 5); car(m, 5.4, 9, pi / 2); m.box(1.6, .05, 1.6, 1.4, G + .02, 9, '#3d6f9e'); m.bake()
def rettungsstation():
    m = dienst('rettung', 24, 16, PAVE, 5); m.box(19, 4.6, 8.6, 0, G, -2.4, '#f1ede4'); m.box(19.2, .7, 8.8, 0, G, -2.4, '#8b867b'); m.box(19.3, .7, 8.9, 0, G + 3.9, -2.4, '#c83e31'); parapet(m, 19, 8.6, 0, G + 4.6, -2.4)
    for x in (-7, -2.4): gate(m, x, 1.95, 3.7, 3.1, '#f1ede4'); m.box(3, .6, .3, x, G + 2, 2, '#8fb0b5', 5)
    door(m, 2.6, 1.95, 1.3, 2.4, 0, '#c83e31'); win(m, 5.6, G + 1.2, 1.9, 2, 1.5); row(m, 0, -6.7, 17, 5, G + 1.4, 1.3, 1.4, pi); win(m, 9.5, G + 1.3, -2.4, 1.6, 1.4, pi / 2); win(m, -9.5, G + 1.3, -2.4, 1.6, 1.4, -pi / 2); kreuz(m, 7.8, G + 6.8, 1.5, 1.9, '#ff5a48'); m.box(.2, 1.2, .2, 7.8, G + 5, 1.5, METAL)
    m.box(2.1, 1.9, 5, -7, G + .4, 4.9, '#f4f1ea', bev=.12).box(2.16, .3, 4.8, -7, G + 1.1, 4.9, '#e2662f').box(2.14, .7, 1, -7, G + 1.4, 6.6, '#2b3a42').box(1.4, .22, .4, -7, G + 2.3, 6.4, '#6fb2ff', 2)
    for q in (3.4, 6.4): m.box(2.2, .7, .7, -7, G, q, '#24282a', bev=.12)
    m.lathe([(2.1, G), (2.1, G + .06)], 5.6, 5, '#5b6670', 16) ; ac(m, 0, G + 5.3, -4); m.tree(10, 6, .8); hedge(m, 3, 7.4, 6.8); m.bake()
def klinikum():
    m = dienst('klinik', 48, 40, PAVE, 11); t = '#3f9b6c'; m.box(43, 10.6, 11.6, 0, G, -12.6, '#f1ede4', 1); parapet(m, 43, 11.6, 0, G + 10.6, -12.6, TRIM, GRASS)
    m.box(13, 25, 13, -12, G, -9, '#e3e9e6', 1)
    for f in range(2, 9): m.box(13.4, .3, 13.4, -12, G + f * 3.1 - .1, -9, TRIM)
    m.box(3, 25.6, .3, -12, G, -2.4, '#8fb4bc', 4); parapet(m, 13, 13, -12, G + 25, -9); kreuz(m, -12, G + 29.2, -4, 4.4); m.box(.4, 2, .4, -12, G + 25.4, -4.2, METAL); ac(m, -15, G + 25.7, -11, 3, 2); ac(m, -9, G + 25.7, -11, 3, 2)
    m.box(12, 7.6, 17, 15, G, 2, '#f1ede4', 1); parapet(m, 12, 17, 15, G + 7.6, 2, t); m.lathe([(5, G + 8.4), (5.3, G + 8.4), (5.3, G + 8.9), (5, G + 8.9)], 15, 2, DARK, 26, cap='#5b6670')
    for q in (-1.5, 1.5): m.box(.8, .06, 4.6, 15 + q, G + 8.92, 2, '#f7f3e8')
    m.box(3, .06, .8, 15, G + 8.92, 2, '#f7f3e8')
    for k in range(10): a = k * TAU / 10; m.box(.35, .16, .35, 15 + cos(a) * 5.1, G + 8.92, 2 + sin(a) * 5.1, '#9fffb0', 2)
    # Hubschrauber
    m.blob(1.1, 15, G + 10.3, 2.6, '#d13a28', 2, .8, 0); m.tube([(15, G + 10.5, 2), (15, G + 10.7, -1.6)], .3, '#f1ede4', 6, r1=.12); m.box(.12, .9, .5, 15, G + 10.5, -1.6, '#d13a28'); m.box(7, .05, .22, 15, G + 11.5, 2.4, DARK).box(.22, .05, 7, 15, G + 11.5, 2.4, DARK)
    for q in (-.7, .7): m.tube([(15 + q, G + 9.1, 1), (15 + q, G + 9.1, 4)], .06, DARK, 4)
    m.box(14, 4.4, 9, -2, G, -3, '#8fb0b5', 3); m.box(15, .5, 11, -2, G + 4.4, -2.2, t, top=GRASS); door(m, -2, 1.55, 3, 2.8, 0, '#2b3a42'); schild(m, -2, G + 4.9, 3.2, 8, .7, '#9fffc4', '#235f45')
    path(m, 34, 5, -5, 9.4, ASPH, h=.05); m.lathe([(4, G + .06), (4, G + .3)], -4, 9.4, '#8aa06a', 20); m.tree(-4, 9.4, 1.1)
    for x in (4, 7): m.box(2.1, 1.9, 5, x + 4, G + .4, 15, '#f4f1ea', bev=.12).box(2.16, .3, 4.8, x + 4, G + 1.1, 15, '#d13a28').box(1.4, .22, .4, x + 4, G + 2.3, 16.4, '#6fb2ff', 2)
    for x, z in ((-21, 16), (-15, 17), (-9, 16.6), (20.6, 16.4), (-21, 3)): m.tree(x, z, 1.1)
    bench(m, -12, 14.4); bench(m, -18, 14.4); hedge(m, 9, -15, 12.6); m.bake()
def kita():
    m = dienst('kita', 24, 24, LAWN, 5)
    for j, (c, x) in enumerate((('#35887e', -7), ('#eaaa4c', 0), ('#c9694c', 7))): # drei bunte Giebelhäuser
        m.box(6.5, 3.8, 10.4, x, G, -4.6, c); gable(m, 6.5, 2.4, 10.4, x, G + 3.8, -4.6, '#5b6670', c, 'z', .25); m.box(3.6, 2.4, .14, x, G + .5, .64, '#8fb0b5', 5); win(m, x, G + 4.2, .6, 1, 1)
        for q in (-1.8, 0, 1.8): m.box(.12, 2.4, .22, x + q, G + .5, .66, TRIM)
        win(m, x, G + 1.2, -9.8, 1.8, 1.4, pi)
    for s in (-1, 1): row(m, s * 10.25, -4.6, 9, 3, G + 1.2, 1.1, 1.3, s * pi / 2)
    m.box(20.5, .2, 2, 0, G + 3.2, 1.6, TRIM); path(m, 20.5, 2.4, 0, 1.9, '#d9b48a')
    m.lathe([(2.3, G), (2.3, G + .35), (2, G + .35), (2, G + .22)], -6.4, 7.2, '#c9694c', 14, cap='#e3cf9a') # Sandkasten
    m.box(.5, .4, .5, -6.8, G + .2, 7, '#3d6f9e').box(.4, .3, .4, -5.8, G + .2, 7.8, '#d9562f')
    for q in (-1.4, 1.4): m.tube([(q, G, 6.4), (q, G + 2.5, 7.2), (q, G, 8)], .08, '#d9562f', 5)
    m.tube([(-1.4, G + 2.5, 7.2), (1.4, G + 2.5, 7.2)], .08, '#d9562f', 5)
    for q in (-.6, .6): m.tube([(q - .2, G + 2.5, 7.2), (q - .2, G + .7, 7.2)], .025, DARK, 4); m.tube([(q + .2, G + 2.5, 7.2), (q + .2, G + .7, 7.2)], .025, DARK, 4); m.box(.55, .08, .3, q, G + .65, 7.2, '#e0a82e')
    m.box(1.3, 1.6, 1.3, 6.4, G, 6.2, '#3d6f9e'); hip(m, 1.3, .9, 1.3, 6.4, G + 2.9, 6.2, '#d9562f', .3, .05); m.surf(lambda u, v: (6.05 + u * .7, G + 1.6 - v * 1.45, 6.9 + v * 2.6), 1, 5, '#e0a82e', back='#e0a82e')
    for a, b in ((-.6, -.6), (.6, -.6), (.6, .6), (-.6, .6)): m.box(.1, 2.9, .1, 6.4 + a, G, 6.2 + b, WOOD)
    for i in range(20): m.box(.35, 1 + .15 * (i % 2), .12, -10.6 + i * 1.12, G, 11, ['#d9562f', '#e0a82e', '#35887e', '#3d6f9e'][i % 4]) if abs(-10.6 + i * 1.12 - 3.4) > 1 else None
    m.tree(-10.2, 9.4, .85).tree(10.2, 9.2, .9); m.bake()
def schule():
    m = dienst('schule', 40, 24, PAVE, 7); c, k, ro = '#e3b77c', '#d9a566', '#a4503c'
    m.box(27, 7, 8.4, -4, G, -6.4, c); m.box(27.2, .8, 8.6, -4, G, -6.4, '#a39c8f'); gable(m, 27, 3, 8.4, -4, G + 7, -6.4, ro, c); m.box(27.1, .25, 8.6, -4, G + 3.7, -6.4, TRIM)
    m.box(8.4, 7, 13, 14, G, -3.6, k); m.box(8.6, .8, 13.2, 14, G, -3.6, '#a39c8f'); gable(m, 8.4, 3, 13, 14, G + 7, -3.6, ro, k, 'z')
    for f in (0, 1):
        y = G + 1.3 + f * 3.5
        for q in (-15, -12.4, -9.8, .8, 3.4, 6, 8.4): win(m, q, y, -2.2, 1.6, 1.7)
        row(m, -4, -10.6, 26, 9, y, 1.6, 1.7, pi); row(m, 14, 2.9, 7.6, 3, y, 1.5, 1.7); row(m, 18.2, -3.6, 12, 4, y, 1.5, 1.7, pi / 2); row(m, -17.5, -6.4, 7, 2, y, 1.4, 1.7, -pi / 2)
    m.box(6, 8.4, 1.6, -4.4, G, -1.8, '#efe6d4'); gable(m, 6, 2, 1.8, -4.4, G + 8.4, -1.8, ro, '#efe6d4', 'z', .3); door(m, -4.4, -.95, 2.4, 3, 0, '#2f8f83'); win(m, -4.4, G + 4.4, -1, 2.4, 2); m.box(3.4, .25, 1.6, -4.4, G, -.2, SAND)
    m.box(2.8, 3.2, 2.8, -4.4, G + 9.4, -6.4, '#f1ede4'); hip(m, 2.8, 2.6, 2.8, -4.4, G + 12.6, -6.4, '#3f5661', .35, .05); m.box(1.5, 1.5, .1, -4.4, G + 10.4, -4.95, TRIM).box(.12, .6, .16, -4.4, G + 11.1, -4.95, DARK).box(.5, .12, .16, -4.2, G + 11.1, -4.95, DARK); m.tube([(-4.4, G + 15, -6.4), (-4.4, G + 17, -6.4)], .06, '#e8c56a', 4)
    path(m, 15, 8, -10.6, 6.4, '#c97f5e', h=.05) # Sportfeld
    m.box(13.6, .02, .12, -10.6, G + .06, 3.2, TRIM).box(13.6, .02, .12, -10.6, G + .06, 9.6, TRIM).box(.12, .02, 6.4, -10.6, G + .06, 6.4, TRIM)
    for q in (-17.2, -4): m.box(.14, 3, .14, q, G, 6.4, METAL); m.box(.1, .9, 1.4, q + (.2 if q < -10 else -.2), G + 2.6, 6.4, TRIM)
    m.box(4, .06, 5, 3, G, 8, ASPH) ; 
    for i in range(5): m.tube([(1.6 + i * .7, G, 7.2), (1.6 + i * .7, G + .8, 7.2), (1.6 + i * .7, G + .8, 8.4), (1.6 + i * .7, G, 8.4)], .04, METAL, 4)
    m.tree(17.4, 8.6, 1.1).tree(12, 9.6, 1.2).tree(7.6, 6, 1).tree(-18.4, 1, 1); bench(m, 10, 6); m.bake()
def bibliothek():
    m = dienst('bibliothek', 32, 24, PAVE, 7); m.box(26, 4.2, 14, 0, G, -2.6, '#e8dfcc', 3); m.box(28.6, 6.6, 15.4, 0, G + 4.4, -2.6, '#8fb4b0', 4, GRASS); m.box(29.2, .5, 16, 0, G + 4.1, -2.6, TRIM); m.box(29.2, .6, 16, 0, G + 11, -2.6, TRIM, top=GRASS)
    for i in range(24): # Lamellen wie Buchrücken
        x = -14 + i * 1.217; m.box(.42, 6.5, .7, x, G + 4.6, 5.4, ['#b5865c', '#c99a6a', '#a8754c', '#d9b48a'][m.r.randrange(4)])
    for s in (-1, 1):
        for i in range(12): m.box(.7, 6.5, .42, s * 14.6, G + 4.6, -9.6 + i * 1.26, m.r.choice(['#b5865c', '#c99a6a', '#a8754c']))
    vault(m, 14, 2.2, 6, -3, G + 11.6, -3, '#9fc9cc', 5, 'x', 6); solar(m, 9, G + 11.7, -3, 6, 2.6); m.box(5, 3.2, .3, 0, G, 4.5, '#7fa3ab', 3); m.box(9, .35, 3.4, 0, G + 3.5, 6, WOOD); schild(m, 0, G + 3.95, 7.6, 5, .55, WARM)
    for i, (w, c) in enumerate(((2.6, '#d9562f'), (2.3, '#2f8f83'), (2.4, '#e0a82e'), (2, '#3d6f9e'))): m.box(w, .42, 1.6, 9.6, G + i * .42, 8.4, c, rot=.25 * i - .3).box(w - .1, .3, 1.62, 9.64, G + .06 + i * .42, 8.4, TRIM, rot=.25 * i - .3) # Bücherstapel
    m.tree(-12.6, 9, 1.15).tree(13.6, 9.6, 1); bench(m, -7.4, 8.6); bench(m, -4.4, 9.6); m.lathe([(2.4, G), (2.4, G + .4)], -12.6, 9, '#cfc6b3', 14, cap='#8aa06a'); m.bake()
def hochschule():
    m = dienst('uni', 48, 48, LAWN, 12); c = '#dccfb6'; ro = '#5b6670'
    m.box(44, 9.6, 10, 0, G, -17, c, 1); hip(m, 44, 3.4, 10, 0, G + 9.6, -17, ro)
    for s in (-1, 1): m.box(9.6, 9.6, 27, s * 17.2, G, 1.4, c, 1); gable(m, 9.6, 3.2, 27, s * 17.2, G + 9.6, 1.4, ro, c, 'z', .4); m.box(10, 4, .5, s * 17.2, G, 15, '#efe6d4', 3); m.box(9.9, .4, 27.3, s * 17.2, G + 4.6, 1.4, TRIM)
    m.box(44.3, .4, 10.3, 0, G + 4.6, -17, TRIM)
    m.box(15, 12.4, 12, 0, G, -14.6, '#efe6d4', 1); m.box(15.6, .7, 12.6, 0, G + 12.4, -14.6, TRIM); m.lathe([(6.2, G + 13.1), (6.2, G + 16)], 0, -14.6, '#efe6d4', 24); m.dome(6.4, 0, G + 16, -14.6, '#2f8f83', 1, 24, 0, 7); m.lathe([(1.3, G + 22), (1.3, G + 24.4)], 0, -14.6, WARM, 10, 2, cap='#2f8f83'); m.lathe([(1.6, G + 24.4), (.05, G + 26.4)], 0, -14.6, '#2f8f83', 10)
    for k in range(12): a = k * TAU / 12; m.box(.7, 2.9, .4, sin(a) * 6.2, G + 13.1, -14.6 + cos(a) * 6.2, TRIM, rot=a); m.tube([(sin(a) * 6.45 * cos(t), G + 16 + 6.45 * sin(t), -14.6 + cos(a) * 6.45 * cos(t)) for t in (0, .5, 1, 1.35)], .12, '#e8c56a', 4, cap=False)
    for i in range(6): saeule(m, -6 + i * 2.4, -6.6, .5, 9, G + 1.2) # Portikus
    m.box(14.6, 1, 3.6, 0, G + 10.2, -7, TRIM); gable(m, 14.6, 2.8, 3.8, 0, G + 11.2, -7, ro, '#efe6d4', 'z', .3)
    for i in range(6): m.box(16 - i * .3, .2, .5, 0, G + i * .2, -3.3 - i * .45, SAND)
    m.box(15, 1.2, 4, 0, G, -7.6, SAND); door(m, 0, -8.5, 2.6, 5.4, 0, '#6a4334')
    path(m, 3, 26, 0, 9.6, SAND); path(m, 24, 3, 0, 8, SAND); m.lathe([(3.6, G), (3.6, G + .8), (3.2, G + .8), (3.2, G + .5)], 0, 8, '#cfc6b3', 22, cap='#5aa3ae'); m.lathe([(.5, G + .5), (.4, 2.2), (1.3, 2.6), (1.3, 2.8)], 0, 8, '#cfc6b3', 12, cap='#8fd0d8')
    for x, z in ((-7.6, 2.6), (7.6, 2.6), (-7.6, 14), (7.6, 14), (-8, 20), (8, 20)): m.tree(x, z, 1.35)
    for x, z in ((-4.6, 4), (4.6, 4), (-4.6, 12), (4.6, 12)): bench(m, x, z)
    for z in (0, 16, 21): lamp(m, -2.4, z); lamp(m, 2.4, z)
    m.bake()
def faehranleger():
    m = dienst('anleger', 16, 24, PAVE, 5); m.box(8.4, 3.6, 6.4, 0, G, 5.4, '#f1ede4'); hip(m, 8.4, 2.4, 6.4, 0, G + 3.6, 5.4, '#2e86ab', .9); m.box(6.6, 2.2, .14, 0, G + .7, 8.64, '#8fb0b5', 5); m.box(6.6, 2.2, .14, 0, G + .7, 2.16, '#8fb0b5', 5)
    for i in range(5):
        for z in (8.7, 2.1): m.box(.12, 2.2, .2, -3.3 + i * 1.65, G + .7, z, TRIM)
    m.box(1.8, 2.2, 1.8, 0, G + 5.6, 5.4, TRIM); m.box(1.3, 1.3, 1.9, 0, G + 6.1, 5.4, WARM, 2); hip(m, 1.8, 1.4, 1.8, 0, G + 7.8, 5.4, '#2e86ab', .25, .05); schild(m, 0, G + 3.3, 9, 4.4, .5, '#8fd6ff', '#1f5a75')
    m.box(3.6, .3, 24, 0, 1.2, -11, '#9a7a56') # Steg Richtung Wasser
    for i in range(18): m.box(3.7, .05, .12, 0, 1.5, .4 - i * 1.3, '#7a5c3c')
    for z in (-3, -8, -13, -18, -22.4):
        for s in (-1, 1): m.tube([(s * 1.8, -5, z), (s * 1.8, 2.7, z)], .24, '#6a4f3a', 7); m.lathe([(.28, 2.7), (.05, 3)], s * 1.8, z, TRIM, 7)
    rail(m, -1.8, 1, -1.8, -22.4, 1.5, TRIM); rail(m, 1.8, 1, 1.8, -17.6, 1.5, TRIM); m.box(7, .3, 5, 0, 1.2, -20.6, '#9a7a56'); m.box(2.4, .1, 1.8, 0, 3.9, -20.6, '#2e86ab') ; m.box(.12, 2.4, .12, -.9, 1.5, -20.6, TRIM).box(.12, 2.4, .12, .9, 1.5, -20.6, TRIM)
    for s in (-1, 1): m.tube([(s * 3.2, 1.5, -22.4), (s * 3.2, 2.2, -22.4)], .3, '#f0562f', 8); m.box(.3, .3, .3, s * 1.8, 3, -22.4, '#ffe2ae', 2)
    m.tube([(-6, G + .5, -6), (-6, G + .5, -9)], .5, '#e2662f', 8); m.tree(-6, 9.4, .9).tree(6, 9.4, .85); bench(m, 5.4, 1); m.bake()
def frachthafen():
    m = dienst('hafen', 48, 48, '#a9a396', 12); m.box(47.4, .35, 3, 0, G, -22, '#8b867b')
    m.box(21, 8.4, 15, -12.4, G, 14, '#8f9ea1', 0, '#5f6d70'); gable(m, 21, 2.6, 15, -12.4, G + 8.4, 14, '#6d7c80', '#8f9ea1', 'x', .4)
    for i in range(10): m.box(.16, 8.4, .14, -22.6 + i * 2.27, G, 6.44, '#c3cbca').box(.16, 8.4, .14, -22.6 + i * 2.27, G, 21.56, '#c3cbca')
    for x in (-19, -12.4, -5.8): gate(m, x, 6.5 - .3, 4.4, 5, '#3d6f9e')
    for x in (-17, -8): gate(m, x, 21.6, 4.6, 5, '#3d6f9e')
    cs = ['#d9562f', '#2f8f83', '#e0a82e', '#3d6f9e', '#b9b2a4', '#8a4632']
    for cx, cz, nx, nz in ((13.4, 13, 2, 5), (0, -8, 3, 3), (-15, -5.6, 2, 3)): # Containerstapel
        for i in range(nx):
            for j in range(nz):
                for k in range(m.r.choice([1, 2, 2, 3])):
                    X, Z, Y = cx + (i - (nx - 1) / 2) * 6.6, cz + (j - (nz - 1) / 2) * 2.9, G + k * 2.55; c = m.r.choice(cs); m.box(6, 2.5, 2.45, X, Y, Z, c)
                    for q in (-2, -1, 0, 1, 2): m.box(.12, 2.3, 2.55, X + q * 1.3, Y + .1, Z, c)
                    m.box(.1, 2.5, .1, X - 2.98, Y, Z, DARK)
    for x in (-13, 9): # Brückenkräne über dem Wasser
        c = '#e2562f'
        for a in (-4.6, 4.6):
            for z in (-21, -13): m.box(1, 18, 1, x + a, G + .6, z, c); m.box(1.6, .8, 1.8, x + a, G, z, DARK)
            m.tube([(x + a, 4, -21), (x + a, 17, -13)], .25, c, 5); m.box(.9, .9, 9, x + a, 17.4, -17, c)
        for z in (-21, -13): m.box(10.2, 1, .9, x, 17.4, z, c)
        for q in (-1.3, 1.3): m.box(.6, 1.1, 36, x + q, 19.4, -22, c)
        for q in range(9): m.box(2.6, .25, .3, x, 19.8, -39 + q * 4.2, TRIM)
        m.tube([(x, 20.4, -13), (x, 27, -15)], .35, c, 6); m.tube([(x, 27, -15), (x, 20.6, -38)], .12, DARK, 4); m.tube([(x, 27, -15), (x, 20.6, -5)], .12, DARK, 4); m.box(3, 2, 3, x, 20.5, -9, '#f1ede4', bev=.1); m.box(2, 1.6, 2, x, 17.6, -31, '#2b3a42')
        for q in (-1, 1): m.tube([(x + q, 19.4, -34), (x + q, 11, -34)], .05, DARK, 4, cap=False)
        m.box(6, 2.5, 2.5, x, 8.6, -34, m.r.choice(cs)); m.box(.5, .5, .5, x, 27, -15, '#ff4a33', 2)
    for i in range(9): m.box(1.6, .8, .5, -21 + i * 5.2, G, -23.2, '#24282a')
    car(m, 3, 20, pi / 2, '#f1ede4'); lamp(m, 1, 6, 9); lamp(m, 21.6, -4, 9); m.bake()

# ── Parks und Plätze ─────────────────────────────────────────────────────
def plaetzchen():
    m = dienst('platz', 16, 16, LAWN, 4); m.lathe([(6.6, G), (6.6, G + .1)], 0, 0, SAND, 24); m.lathe([(5, G + .1), (5, G + .13), (4.4, G + .13)], 0, 0, '#c2a98a', 24, cap=SAND)
    for a in range(4): t = a * pi / 2; path(m, 2, 2.4, sin(t) * 6.4, cos(t) * 6.4, SAND)
    m.lathe([(2.6, G), (2.8, G + .8), (2.4, G + .8), (2.4, G + .55)], 0, 0, '#cfc6b3', 20, cap='#5aa3ae'); m.lathe([(.5, G + .5), (.3, 1.6), (1.3, 2), (1.3, 2.15)], 0, 0, '#cfc6b3', 14, cap='#8fd0d8'); m.lathe([(.2, 2.1), (.16, 2.7), (.55, 2.9), (.02, 3.1)], 0, 0, '#cfc6b3', 10)
    for k in range(6): a = k * pi / 3; m.tube([(0, 3, 0), (cos(a) * .8, 3.2, sin(a) * .8), (cos(a) * 1.7, 1, sin(a) * 1.7)], .06, '#d9f1f5', 4, cap=False)
    for x, z in ((-5.6, -5.6), (5.6, -5.6), (-5.6, 5.6), (5.6, 5.6)): m.tree(x, z, 1.05); m.lathe([(1.2, G), (1.2, G + .3)], x, z, '#cfc6b3', 10, cap='#6f8f4c')
    for a in (pi / 4, 3 * pi / 4, 5 * pi / 4, 7 * pi / 4): bench(m, sin(a) * 4.4, cos(a) * 4.4, a)
    lamp(m, -3.6, 6.6, 3.4); lamp(m, 3.6, 6.6, 3.4); m.bake()
def spielwiese():
    m = dienst('spiel', 32, 24, LAWN, 4); m.box(14, .12, 11, -5.4, G, .6, '#e0c98f', bev=0); 
    for q in (-6, 6): m.box(.3, .4, 11.3, -5.4 + q * 1.18, G, .6, WOOD)
    # Kletterturm mit Rutsche
    X, Z = -8.4, 1
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)): m.box(.2, 4.4, .2, X + a, G, Z + b, WOOD)
    m.box(2.4, .2, 2.4, X, G + 2, Z, WOOD); hip(m, 2.2, 1.4, 2.2, X, G + 4.4, Z, '#d9562f', .3, .05); rail(m, X - 1, Z - 1, X + 1, Z - 1, G + 2.2, '#e0a82e', .8); m.surf(lambda u, v: (X + 1.1 + v * 3.6, G + 2.2 - sin(v * pi / 2) * 2, Z - .45 + u * .9), 1, 7, '#2f8f83', back='#2f8f83'); m.surf(lambda u, v: (X + 1.1 + v * 3.6, G + 2.2 - sin(v * pi / 2) * 2, Z + .45 - u * .9), 1, 7, '#2f8f83', back='#2f8f83')
    for i in range(5): m.box(.9, .1, .12, X, G + .3 + i * .4, Z + 1.3, '#e0a82e')
    for q in (-2.4, 2.4): m.tube([(-3 + q, G, -4.2), (-3 + q, G + 3, -3.2), (-3 + q, G, -2.2)], .1, '#d9562f', 5) # Schaukel
    m.tube([(-5.4, G + 3, -3.2), (-.6, G + 3, -3.2)], .1, '#d9562f', 5)
    for q in (-4.2, -1.8):
        for e in (-.3, .3): m.tube([(q + e, G + 3, -3.2), (q + e, G + .7, -3)], .03, DARK, 4)
        m.box(.8, .08, .35, q, G + .65, -3, '#3d6f9e')
    m.lathe([(1.5, G + .3), (1.5, G + .45)], -1.4, 3.4, '#e0a82e', 14); m.tube([(-1.4, G, 3.4), (-1.4, G + 1.2, 3.4)], .09, METAL, 6)
    for k in range(4): a = k * pi / 2; m.tube([(-1.4, G + 1.2, 3.4), (-1.4 + cos(a) * 1.3, G + .45, 3.4 + sin(a) * 1.3)], .05, METAL, 4)
    # Kletterkuppel
    for k in range(8): a = k * TAU / 8; m.tube([(8 + cos(a) * 2.6 * cos(t), G + 2.4 * sin(t), 2 + sin(a) * 2.6 * cos(t)) for t in (0, .5, 1, 1.5)], .06, '#7a5cc2', 4, cap=False)
    for t in (.5, 1): m.tube([(8 + cos(k * TAU / 8) * 2.6 * cos(t), G + 2.4 * sin(t), 2 + sin(k * TAU / 8) * 2.6 * cos(t)) for k in range(9)], .06, '#7a5cc2', 4, cap=False)
    path(m, 30, 1.8, 0, 9, SAND); 
    for x in (-10, 0, 10): bench(m, x, 7.4)
    for x, z, s in ((13, -8, 1.4), (13.4, 7, 1.2), (-13.6, -9, 1.4), (3.4, -8.6, 1.2), (9, -9, 1.1), (-13.8, 7.2, 1)): m.tree(x, z, s)
    for i in range(8): shrub(m, m.r.uniform(-14, 14), -10.6, .55)
    lamp(m, -5, 10.4, 3.6); lamp(m, 5, 10.4, 3.6); m.bake()
def stadtpark():
    m = dienst('park', 48, 48, LAWN, 6)
    teich = lambda u, v, o=0: (-8 + cos(u * TAU) * (10 + sin(u * TAU * 3) * 1.2 + o) * v, G + .06, 5 - sin(u * TAU) * (8.4 + cos(u * TAU * 2) * 1.4 + o) * v)
    m.surf(lambda u, v: (lambda p: (p[0], G + .04, p[2]))(teich(u, 1 - v, 1.1)), 30, 1, SAND); m.surf(lambda u, v: (lambda p: (p[0], G + .12, p[2]))(teich(u, 1 - v)), 30, 2, '#4f97a3')
    for i in range(22): a = m.r.random(); p = teich(a, 1.02); m.blob(m.r.uniform(.3, .7), p[0], G + .15, p[2], m.r.choice(['#a19a8b', '#8f897d', '#b9b2a4']), 1, .6, .25)
    for i in range(10): p = teich(m.r.random(), m.r.uniform(.3, .8)); m.lathe([(.55, G + .15), (.55, G + .18)], p[0], p[2], '#7fa84a', 7); (m.blob(.2, p[0], G + .3, p[2], '#f3c6d4') if i % 2 else None)
    for t in range(9): # geschwungene Holzbrücke
        q = t / 8
    kurve = lambda u, w, f: (f(u)[0] + w[0], G + .05, f(u)[1] + w[1])
    m.surf(lambda u, v: (8.4 + sin(v * 7) * 2 + (u - .5) * 2.4, G + .07, 23 - v * 46), 1, 24, SAND); m.surf(lambda u, v: (-23 + u * 46, G + .06, -10.6 + sin(u * 6) * 1.6 - (v - .5) * 2.4), 24, 1, SAND)
    # Musikpavillon
    X, Z = 15.6, -16.4; m.lathe([(4.4, G), (4.4, G + .7)], X, Z, '#e8e2d4', 8, smooth=False); m.lathe([(4.9, 4.8), (3.2, 6.2), (1, 7.4), (.05, 8.6)], X, Z, '#2f8f83', 8, smooth=False); m.lathe([(4.7, 4.5), (4.9, 4.8)], X, Z, TRIM, 8, cap=False)
    for k in range(8): a = (k) * TAU / 8; m.cyl(.16, .14, 3.8, X + sin(a) * 4, G + .7, Z + cos(a) * 4, TRIM, 6); b = a + TAU / 8; (rail(m, X + sin(a) * 4, Z + cos(a) * 4, X + sin(b) * 4, Z + cos(b) * 4, G + .7, TRIM, .8) if k not in (5, 7) else None)
    # Café am Teich
    m.box(7, 3.2, 5, -15.6, G, 19, '#e8dfcc'); hip(m, 7, 1.8, 5, -15.6, G + 3.2, 19, '#d9562f', .7); m.box(5.6, 2, .14, -15.6, G + .6, 16.44, '#8fb0b5', 5); m.box(5.6, 2, .14, -15.6, G + .6, 21.56, '#8fb0b5', 5); para(m, -10, 19.4, '#e0a82e'); para(m, -7.4, 17.4, '#f4eee0')
    for i in range(6): # Blumenbeete
        x, z = 14 + (i % 3) * 3.4, 6 + (i // 3) * 5; m.lathe([(1.3, G), (1.2, G + .3)], x, z, '#6f8f4c', 10)
        for k in range(6): a = k * 1.05; m.blob(.3, x + cos(a) * .75, G + .4, z + sin(a) * .75, ['#d9562f', '#e8c56a', '#d64580', '#f3ecdd', '#7a5cc2', '#e2a99e'][i])
    n = 0
    while n < 26:
        x, z = m.r.uniform(-21.6, 21.6), m.r.uniform(-21.6, 21.6)
        if hypot((x + 8) / 13, (z - 5) / 11.4) < 1 or abs(x - 8.4) < 4 or abs(z + 10.6) < 3.4 or hypot(x - X, z - Z) < 7 or (x < -5 and z > 14) or (12 < x < 23 and 4 < z < 13): continue
        m.tree(x, z, m.r.uniform(1, 1.7)); n += 1
    for x, z in ((4.6, 12), (4.8, 0), (12.6, -7.6), (-14, -8.4), (-3, -8), (12.4, 19)): bench(m, x, z); lamp(m, x + 1.8, z, 3.6)
    m.bake()
def marktplatz():
    m = dienst('markt', 32, 32, SAND, 6)
    for i in range(7): m.box(30, .03, .18, 0, G, -13.5 + i * 4.5, '#b9a684').box(.18, .03, 30, -13.5 + i * 4.5, G, 0, '#b9a684')
    # Marktbrunnen mit Säule
    m.lathe([(2.9, G), (2.9, G + .9), (2.5, G + .9), (2.5, G + .6)], 0, 0, '#cfc6b3', 8, cap='#5aa3ae', smooth=False); m.cyl(.55, .45, 4.4, 0, G, 0, '#cfc6b3', 10).box(1.4, .3, 1.4, 0, G + 4.4, 0, '#cfc6b3'); m.blob(.6, 0, G + 5.2, 0, '#e8c56a', 2, 1.3, 0)
    cs = ['#d9562f', '#2f8f83', '#e0a82e', '#7a5cc2', '#3d6f9e', '#d64580', '#54774a', '#c98b3f']
    for i, c in enumerate(cs): # Marktstände mit gestreiften Dächern
        x, z, ro = [(-9.6, -9.4, 0), (0, -9.8, 0), (9.6, -9.4, 0), (-10.4, .4, pi / 2), (10.4, .4, -pi / 2), (-9.6, 9.6, pi), (0, 10.4, pi), (9.6, 9.6, pi)][i]; s, k = sin(ro), cos(ro); P = lambda lx, y, lz: (x + lx * k + lz * s, y, z - lx * s + lz * k)
        for a, b in ((-2.6, -1.4), (2.6, -1.4), (2.6, 1.4), (-2.6, 1.4)): p = P(a, 0, b); m.box(.14, 2.7, .14, p[0], G, p[2], TRIM, rot=ro)
        p = P(0, 0, .7); m.box(5, .95, 1.2, p[0], G, p[2], WOOD, rot=ro); p = P(0, 0, -1); m.box(5, 1.5, .5, p[0], G, p[2], '#9a7a56', rot=ro)
        for q in range(6): p = P(-2.1 + q * .84, 0, .7); m.box(.72, .3, .95, p[0], G + .95, p[2], m.r.choice(['#d9562f', '#7fa84a', '#e0a82e', '#b4523c', '#f3ecdd', '#8fbf5a', '#e28a3c']), rot=ro, bev=.06)
        for q in range(8):
            a, b = -3 + q * .75, -2.25 + q * .75; col = c if q % 2 else '#f4eee0'
            for lz in (1, -1): f = [P(a if lz > 0 else b, 2.8, 2 * lz), P(b if lz > 0 else a, 2.8, 2 * lz), P(b if lz > 0 else a, 3.9, 0), P(a if lz > 0 else b, 3.9, 0)]; m.face(f, col); m.face(f[::-1], '#e8e2d4'); g = [P(a if lz > 0 else b, 2.45, 2 * lz), P(b if lz > 0 else a, 2.45, 2 * lz), P(b if lz > 0 else a, 2.8, 2 * lz), P(a if lz > 0 else b, 2.8, 2 * lz)]; m.face(g, col); m.face(g[::-1], col)
        for e in (3, -3): f = [P(e, 2.8, 2), P(e, 2.8, -2), P(e, 3.9, 0)]; m.face(f if e > 0 else f[::-1], c)
        p = P(0, 0, 1.6); m.box(.3, .3, .3, p[0], G + 2.4, p[2], '#ffe2ae', 2)
    for x, z in ((-13.6, 13.6), (13.6, -13.6), (13.6, 13.6), (-13.6, -13.6)): m.lathe([(1.4, G), (1.4, G + .5)], x, z, '#cfc6b3', 10, cap='#6f8f4c'); m.tree(x, z, 1.05)
    for a in (pi / 4, 3 * pi / 4, 5 * pi / 4, 7 * pi / 4): bench(m, sin(a) * 4.6, cos(a) * 4.6, a); lamp(m, sin(a) * 6, cos(a) * 6)
    m.bake()
def sportplatz():
    m = dienst('sport', 48, 32, LAWN, 7); m.lathe([(1, G), (1, G + .05)], 0, 1.6, '#c1694c', 40, sx=22.6, sz=13.4, smooth=False)
    for i in range(10): m.box(3.6, .09, 19, -16.2 + i * 3.6, G, 1.6, '#4b974f' if i % 2 else '#5aa35c')
    y = G + .1
    for z in (-7.6, 10.8): m.box(35.4, .02, .16, 0, y, z, TRIM)
    for x in (-17.6, 0, 17.6): m.box(.16, .02, 18.5, x, y, 1.6, TRIM)
    m.tube([(cos(k / 24 * TAU) * 3, y, 1.6 + sin(k / 24 * TAU) * 3) for k in range(25)], .07, TRIM, 4)
    for s in (-1, 1):
        for z in (-3.2, 6.4): m.box(5, .02, .16, s * 15.2, y, z, TRIM)
        m.box(.16, .02, 9.6, s * 12.7, y, 1.6, TRIM)
        for z in (-1, 4.2): m.box(.14, 2.3, .14, s * 17.6, y, z, '#ffffff')
        m.box(.14, .14, 5.3, s * 17.6, y + 2.3, 1.6, '#ffffff'); m.surf(lambda u, v, s=s: (s * (17.7 + v * 1.4), y + 2.3 - v * 2.2, -1 + u * 5.2), 6, 3, '#dfe6e4', back='#dfe6e4')
        for z in (-12.6, 13.4): m.lathe([(.3, G), (.16, 15)], s * 21.6, z, METAL, 7); m.box(3.4, 1.7, .4, s * 21.4, 14.6, z, METAL); [m.box(.7, .55, .5, s * 21.4 - 1.1 + q * 1.1, 14.8 + e * .8, z, '#fff3cf', 2) for q in range(3) for e in (0, 1)]
    for i in range(5): # Tribüne mit Dach
        m.box(28, .65 + i * .62, 1, 0, G, -10.4 - i, '#a7adab')
        for q in range(27): m.box(.7, .5, .3, -13.5 + q * 1.04, G + .65 + i * .62, -10.7 - i, ['#d9562f', '#2f8f83', '#f1ede4'][(q // 9 + i) % 3]) if q % 1 == 0 else None
    m.surf(lambda u, v: (-14.6 + u * 29.2, G + 6 + v * 1.0 + sin(v * pi) * .5, -15 + (1 - v) * 0 + v * 6), 6, 5, TRIM, back='#2f8f83', smooth=False); m.surf(lambda u, v: (14.6 - u * 29.2, G + 5.95 + v * 1.0 + sin(v * pi) * .5, -15 + v * 6), 6, 5, '#d8d2c4')
    for x in (-14, -7, 0, 7, 14): m.box(.3, 6, .3, x, G, -15, METAL)
    m.box(5, 2.6, .5, 0, G + 1.6, 14.4, '#22303a').box(1.6, 1.1, .56, -1.1, G + 2.4, 14.36, WARM, 2).box(1.6, 1.1, .56, 1.1, G + 2.4, 14.36, WARM, 2); m.box(.3, 1.6, .3, -2, G, 14.4, METAL).box(.3, 1.6, .3, 2, G, 14.4, METAL); m.bake()
def freibad():
    m = dienst('bad', 40, 32, '#8bb068', 5); m.box(25, .16, 19, -5.4, G, -4, '#e8dfcc')
    def pool(w, d, x, z, c): m.box(w + .8, .12, d + .8, x, G + .16, z, TRIM); m.box(w, .06, d, x, G + .27, z, c)
    pool(20, 9, -5.4, -7, '#3bafc3'); pool(8, 5, -11.4, 1.8, '#6fcfd8')
    for i in range(5): m.box(19.4, .02, .1 if i else .1, -5.4, G + .34, -10.4 + i * 1.7, '#e8c54b' if i % 2 else '#d9562f')
    m.lathe([(1, G + .2), (1, G + .34)], .4, 1.8, '#6fcfd8', 20, sx=3.4, sz=2.6); m.lathe([(.12, G + .3), (.12, 2.2), (1.4, 2.6), (.05, 3.3)], .4, 1.8, '#e2662f', 10)
    for k in range(8): a = k * TAU / 8; m.tube([(.4 + cos(a) * 1.35, 2.6, 1.8 + sin(a) * 1.35), (.4 + cos(a) * 1.5, G + .3, 1.8 + sin(a) * 1.5)], .05, '#d9f1f5', 4, cap=False)
    # Sprungturm
    m.box(.7, 6.4, 1.4, -17, G, -7, TRIM); m.box(4.2, .2, 1.3, -15.6, G + 6.2, -7, '#3d6f9e'); m.box(3.4, .2, 1.3, -15.8, G + 3.2, -7, '#3d6f9e'); rail(m, -17.4, -7.6, -14.8, -7.6, G + 6.4, TRIM, .9); rail(m, -17.4, -6.4, -14.8, -6.4, G + 6.4, TRIM, .9)
    for i in range(14): m.box(.1, .08, 1, -17.7, G + .4 + i * .43, -7, METAL)
    # Rutsche: Spirale ins Becken
    sp = [(7.6 + cos(t * 1.0) * 2.4, G + 6.4 - t * .62, -8 + sin(t) * 2.4) for t in [i * .45 for i in range(19)]] + [(5, G + .6, -6.6)]; m.tube(sp, .55, '#e0a82e', 7, cap=False); m.tube([(7.6, G, -8), (7.6, G + 7, -8)], .22, METAL, 6); m.lathe([(1.5, G + 6.2), (1.5, G + 6.4)], 10.2, -8, TRIM, 10)
    m.tube([(11.2, G, -8), (11.2, G + 6.4, -8)], .16, METAL, 5)
    m.box(6, 3.4, 20, 16, G, -4, '#efe6d4'); m.box(6.6, .3, 20.6, 16, G + 3.4, -4, '#2f8f83', top=GRASS)
    for i in range(6): m.box(.12, 2.4, 2.4, 12.96, G, -12.4 + i * 3.3, ['#d9562f', '#e0a82e', '#3d6f9e'][i % 3])
    m.box(4, 1.4, .14, 16, G + 1.2, 6.06, '#8fb0b5', 5)
    for i in range(7): # Liegewiese
        x = -16.6 + i * 4.2; (para(m, x, 9.4, ['#d9562f', '#f4eee0', '#2f8f83'][i % 3]) if i % 2 == 0 else None); m.box(.8, .22, 2, x + 1.6, G + .12, 9 + (i % 2) * 1.8, ['#3d6f9e', '#d64580', '#e0a82e', '#f4eee0'][i % 4]); m.box(.8, .14, .8, x + 1.6, G + .4, 8.1 + (i % 2) * 1.8, TRIM)
    for x, z in ((-18, 13.6), (-9, 14), (3, 13.8), (12, 12.6), (18, 13)): m.tree(x, z, 1.05)
    rail(m, -19, 15.1, 19, 15.1, G, METAL, 1.1); m.bake()
def kirschgarten():
    m = dienst('pavillon', 24, 24, '#80985b', 5); P = ['#eeb7c4', '#e79fb2', '#f3cbd3']
    m.lathe([(1, G), (1, G + .06)], -5.6, 4.8, '#cfc6b3', 20, sx=4.6, sz=3.6); m.lathe([(1, G + .06), (1, G + .1)], -5.6, 4.8, '#4f97a3', 20, sx=4.1, sz=3.1)
    for i in range(9): m.box(1.1, .16, .9, 1.2 + sin(i * .8) * .5, G, 11 - i * 1.1, '#b9b2a4', rot=i * .4, bev=.05)
    m.lathe([(4.8, G), (4.8, G + .6)], 1.4, -3, '#cfc6b3', 8, smooth=False); m.lathe([(4.4, G + .6), (4.4, G + .7)], 1.4, -3, WOOD, 8, smooth=False)
    for k in range(8): a = k * TAU / 8; m.cyl(.17, .17, 3.3, 1.4 + sin(a) * 3.6, G + .7, -3 + cos(a) * 3.6, '#a83f2f', 7)
    # geschwungenes Doppeldach
    m.lathe([(5.7, 4.5), (5.8, 4.65), (4.6, 5), (3.2, 5.9), (2.4, 6.9)], 1.4, -3, '#3f5661', 8, smooth=False); m.lathe([(5.6, 4.45), (3.4, 4.3)], 1.4, -3, '#a83f2f', 8, smooth=False, cap=False); m.lathe([(2.1, 6.8), (2.1, 7.8)], 1.4, -3, '#efe6d4', 8, 5, smooth=False); m.lathe([(3.4, 7.7), (3.5, 7.85), (2.4, 8.3), (1, 9.4), (.2, 10.8)], 1.4, -3, '#3f5661', 8, smooth=False); m.blob(.3, 1.4, 10.9, -3, '#e8c56a', 2, 1, 0)
    for k in range(8): a = k * TAU / 8 + TAU / 16; m.box(.4, .55, .4, 1.4 + sin(a) * 4.7, 3.7, -3 + cos(a) * 4.7, '#ff9a6a', 2)
    m.box(1.4, .5, 1.4, 1.4, G + .7, -3, WOOD)
    m.surf(lambda u, v: (-9.6 + v * 8.4, G + .25 + sin(v * pi) * 1.2, 4.2 + u * 1.4), 1, 9, '#a83f2f', back='#a83f2f')
    for z in (4.2, 5.6): m.tube([(-9.6 + i / 8 * 8.4, G + 1.1 + sin(i / 8 * pi) * 1.2, z) for i in range(9)], .07, '#a83f2f', 4)
    for x, z, s in ((-8.6, -8.4, 1.5), (-8.8, -1.2, 1.2), (8.8, -8.8, 1.3), (9, 0, 1.4), (8.6, 8.4, 1.4), (-9.4, 10, 1.05), (-2.6, -9.8, 1.2)): m.tree(x, z, s, G, m.r.choice(P)); [m.lathe([(.2, G + .02), (.2, G + .05)], x + m.r.uniform(-2, 2), z + m.r.uniform(-2, 2), m.r.choice(P), 5) for _ in range(7)]
    m.box(.5, 1, .5, 4.6, G, 5, '#b9b2a4').box(1, .3, 1, 4.6, G + 1, 5, '#b9b2a4').box(.55, .5, .55, 4.6, G + 1.3, 5, WARM, 2); hip(m, .9, .5, .9, 4.6, G + 1.8, 5, '#a19a8b', .15, .02)
    for i in range(6): m.blob(m.r.uniform(.4, .8), -5.6 + sin(i * 1.05) * 4.7, G + .15, 4.8 + cos(i * 1.05) * 3.7, '#a19a8b', 1, .6, .2)
    m.bake()

for _f in (solarfeld, gezeitenwerk, gaskraft, biowerk, erdwaerme, ziehbrunnen, wasserturm, wasserwerk, klaerteich, pflanzenklaer, klaerwerk, pumpwerk, deponie, wertstoffhof, feuerwache, berufsfeuerwehr, polizeiposten, praesidium, aerztehaus, rettungsstation, klinikum, kita, schule, bibliothek, hochschule, faehranleger, frachthafen, plaetzchen, spielwiese, stadtpark, marktplatz, sportplatz, freibad, kirschgarten): _f()


def heizkraftwerk():
    m=dienst('heizkraft',56,48,'#898b87',13)
    # Hyperbolic cooling shell on V piers. A second inner profile keeps
    # the rim open from above, and a dark wet basin sits below the throat.
    x,z=-12,-7
    profile=[(10.3,3.8),(9.65,5.3),(8.64,8.35),(7.55,12.5),(6.92,16.3),
             (6.51,20.2),(6.45,22.7),(6.57,25.9),(6.88,29.3),(7.32,32)]
    m.cyl(10.9,10.9,1,x,G,z,'#84857f',40,top='#253638')
    for j in range(30):
        a=j*TAU/30
        for sign in (-1,1):
            m.tube([(x+10.5*sin(a),1,z+10.5*cos(a)),(x+10.1*sin(a+.1047*sign),4.15,z+10.1*cos(a+.1047*sign))],.175,'#a5a29a',7)
    m.lathe(profile,x,z,'#c2bbab',48,cap=False,tint=lambda u,y:'#bdb8ab' if y>11 else '#aea99e')
    m.lathe([(r-.29,y) for r,y in reversed(profile)],x,z,'#706e68',48,cap=False)
    m.lathe([(7.44,31.54),(7.46,32.13),(6.91,32.13),(6.92,31.52)],x,z,'#847f75',48,cap=False)
    for j in range(6):
        a=j*TAU/6;m.cyl(.105,.1,.22,x+7.13*sin(a),32.12,z+7.13*cos(a),'#ff4521',8,2)
    # Boiler and turbine halls, exhaust stacks, service deck and heat pipes.
    m.box(18,13.2,22,12,G,-5,'#995742',1)
    m.box(18.6,1.22,22.6,12,13.4,-5,'#435763',top='#8c9091')
    for a in range(7):
        m.box(.2,12.93,.36,3.1+a*2.96,.28,6.09,'#c5bca8')
    for a in range(4):ac(m,6+3.99*a,14.61,-2,2.7,4.2)
    for a in (8,16):
        stack(m,a,-10,1.52,40,G+14.4,'#e5e0d4','#a94736',8)
        m.cyl(.17,.14,.29,a,40,-10,'#ed3b25',8,2)
    for a in (6.1,14.9):gate(m,a,6.29,4.32,4.21)
    for i,c in enumerate(('#af613f','#b4bfc0','#557e87')):
        y=2.3+i*1.14
        pipe(m,[(-11,y,2),(-11,y,7.8),(-9,y,9.3),(.48,y,9.3),(1.2,y,7),(1.2,y,-2),(3.1,y,-2)],.422,c)
    for a in (-8,-4,0):m.box(.32,4.36,.41,a,G,9.38,'#555d5e')
    for i in range(3):
        a=-21+i*6
        m.box(4.5,2.75,4.5,a,G,16.3,'#59666a')
        for d in range(6):m.box(.13,2.3,.52,a-1.6+d*.63,.32,18.64,'#94a0a4')
        for d in (-1,0,1):m.lathe([(.23,2.92),(.21,3.3),(.34,3.51),(.17,3.73),(.2,4.2)],a+d,16,'#7b5543',8)
    path(m,51,6,0,12.25,'#494f51')
    path(m,12,5.87,7,18.16,'#63696a')
    for j in range(4):m.box(.102,.025,5.6,2.5+j*3,.269,18.27,'#c8c8bc')
    for a in (4,7,10):car(m,a,18.34)
    for j in range(13):m.box(.97,.019,.106,-24+j*3.86,.27,12.45,'#ebd3a2')
    for x in (4.25,19.4):lamp(m,x,8,7.1)
    for y in (5.24,10.09):
        m.box(15.8,.12,1.19,11.8,y,6.53,'#797f80')
        rail(m,4.03,7.04,19.55,7.04,y,'#b4843e',1.04)
    for j in range(5):
        a=-25+j*1.994
        m.tree(a,21.82,.57+.14*(j%3))
    for j in range(4):m.tree(24.67,-14+j*5.25,.78)
    for i in range(8):
        angle=i*TAU/8
        m.tube([(-12+sin(angle)*10.97,G,-7+cos(angle)*10.97),(-12+sin(angle)*10.97,1.6,-7+cos(angle)*10.97)],.083,'#616762',6)
    for y in (1.57,1.16):
        m.tube([(-12+sin(i*TAU/24)*10.97,y,-7+cos(i*TAU/24)*10.97) for i in range(25)],.065,'#b58343',6)
    for i in range(12):m.box(.165,2.31,.172,4.5+i*1.35,14.46,-13.28,'#747f82')
    m.box(15.07,.359,.37,11.95,16.65,-13.28,'#a9aeae')
    for a in (21,24):lamp(m,a,11,7)
    zaun(m,55.4,47.4,10)
    m.bake()
heizkraftwerk()
