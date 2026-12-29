# flutwerk_leben.py — Fußgänger, Schirm, Möwe und Boote, eingebunden von flutwerk_modelle.py.
# Eigene Bedeutung der Skins (siehe src/render/life.ts): 2 = nimmt die Farbe der einzelnen Figur an, 3 = leuchtet nachts.
# Blickrichtung ist +z. Beine liegen unter y=0.84, Arme außerhalb von |x|=0.2: daran erkennt das Spiel, was beim Gehen schwingt.
def mensch(name, rock, haar, haut, hose):
    m = Model(name, .5, .3, False)
    # Tapered limbs, a separate fitted coat, hair and shoe silhouettes.
    for side in (-1,1):
        x=side*.095
        m.lathe([(.053,.085),(.074,.27),(.066,.445),(.09,.74),(.087,.895)],x,0,hose,8,sz=1.1)
        m.lathe([(.071,.014),(.074,.073),(.055,.122)],x,.041,'#343334',9,sz=1.85)
        m.lathe([(.073,.015),(.074,.035)],x,.041,'#c7c0ae',9,sz=1.85)
    if rock:m.lathe([(.247,.58),(.196,.82),(.164,1.04)],0,0,'#ffffff',12,2,sz=.71)
    m.lathe([(.191,.8),(.192,.91),(.157,1.08),(.191,1.29),(.196,1.37),(.136,1.431),(.074,1.45)],0,0,'#ffffff',12,2,sz=.716)
    for side in (-1,1):
        m.tube([(.16*side,1.355,0),(.227*side,1.32,0),(.26*side,1.08,-.035),(.263*side,.873,.032)],.078,'#ffffff',8,2,r1=.048)
        m.lathe([(.029,.76),(.044,.804),(.037,.88)],.262*side,.043,haut,7,sz=1.22)
    m.cyl(.062,.061,.14,0,1.413,0,haut,9)
    m.lathe([(.055,1.47),(.092,1.516),(.108,1.62),(.093,1.705),(.041,1.731)],0,.017,haut,12,sz=1.1)
    m.dome(.116,0,1.638,.003,haar,1.04,12,n=4)
    m.lathe([(.1 if rock else .076,1.415 if rock else 1.53),(.115,1.616),(.108,1.67)],0,-.063,haar,12,sz=.73)
    if rock:m.blob(.07,.01,1.702,-.097,haar,2,.97,.032)
    else:
        m.lathe([(.12,.935),(.148,1.04),(.146,1.253),(.106,1.312)],0,-.153,'#384248',10,sz=.53)
        for side in (-1,1):m.tube([(.091*side,1.01,-.106),(.13*side,1.427,-.015),(.122*side,1.25,.12),(.168*side,1.053,0)],.017,'#484848',5)
    m.bake()

def schirm():
    m = Model('schirm', .3, .2, False); m.tube([(.24, 1.15, .12), (.24, 2.2, .06)], .02, '#33393c', 4)
    for k in range(8):
        a, b = k * TAU / 8, (k + 1) * TAU / 8; P = lambda t, r, y: (.24 + sin(t) * r, y, .04 + cos(t) * r); c = '#ffffff' if k % 2 else '#e2e2e2'
        m.face([P(a, .66, 2.0), P(b, .66, 2.0), P(b, .38, 2.2), P(a, .38, 2.2)], c, 2); m.face([P(a, .38, 2.2), P(b, .38, 2.2), (.24, 2.28, .04)], c, 2); m.face([P(b, .66, 2.0), P(a, .66, 2.0), (.24, 2.2, .04)], '#9a9a9a', 2)
    m.bake()

def moewe():
    m = Model('moewe', .3, .2, False)
    m.lathe([(.01, -.36), (.07, -.24), (.12, 0), (.1, .2), (.075, .27), (.08, .34), (.02, .43)], 0, 0, '#f6f5f0', 8)
    for v in m.bm.verts: x, y, z = v.co; v.co = (x, -z, -y * .85) # liegend: Längsachse nach +z
    m.face([(-.12, 0, -.48), (.12, 0, -.48), (.05, .02, -.28), (-.05, .02, -.28)], '#e9e8e2'); m.face([(.05, .02, -.28), (.12, 0, -.48), (-.12, 0, -.48), (-.05, .02, -.28)][::-1], '#e9e8e2')
    m.box(.035, .035, .13, 0, -.01, .47, '#e8a22e')
    for s in (-1, 1):
        for (x0, a0, b0), (x1, a1, b1), c in (((.05, .14, -.12), (.42, .2, -.06), '#b9c0c4'), ((.42, .2, -.06), (.74, .1, -.1), '#aab2b7'), ((.74, .1, -.1), (.95, -.06, -.13), '#2b2f33')):
            q = [(s * x0, .05, a0), (s * x0, .05, b0), (s * x1, .05, b1), (s * x1, .05, a1)]
            if s < 0: q.reverse()
            m.face(q[::-1], c); m.face(q, '#f1f0ea' if c != '#2b2f33' else c)
    m.bake()

def rumpf(m, L, W, tief, hoch, farbe, streif, deck, skin=2):
    """Bootsrumpf mit spitzem Bug und Heckspiegel."""
    def f(u, v):
        t = 2 * u; s = 1 if t <= 1 else -1; q = t if t <= 1 else 2 - t; w = W / 2 * min(1, (1.0 - q) * 1.75) ** .62 * (.62 + .38 * v ** .6); return (s * w if q < 1 else 0, -tief + v * (tief + hoch * (1 + .28 * q * q)), -L / 2 + q * L * (.92 + .08 * v))
    m.surf(lambda u, v: f(1 - u, v), 20, 4, farbe, skin, tint=lambda u, v: '#7d3a30' if v < .3 else streif if v > .74 else farbe)
    m.face([(lambda p: (p[0] * .96, p[1] - .12, p[2]))(f(1 - i / 20, 1)) for i in range(21)], deck)
    h = [f(0, j / 4) for j in range(5)]; m.face([*h, *[(-x, y, z) for x, y, z in reversed(h)]][::-1], farbe, skin); return f

def boote():
    m = Model('boot0', 1.2, .4, False); rumpf(m, 8.4, 2.6, .5, .95, '#fbfaf5', '#ffffff', '#c39a68') # Segelboot, Segel in Bootsfarbe
    m.box(1.5, .55, 3, 0, .85, .5, '#f4f1e8', taper=.86, bev=.08); m.box(1.36, .2, 2.2, 0, 1.05, .5, '#2f4048'); m.box(1.5, .1, 1.7, 0, .86, -2.4, '#8d6a45')
    m.tube([(0, .8, 1), (0, 11, .8)], .07, '#d7d2c6', 6, r1=.04); m.tube([(0, 1.9, .9), (0, 1.95, -3.2)], .05, '#d7d2c6', 5)
    gross = lambda u, v: (sin(u * pi) * .5 * (1 - v) ** .6, 2.05 + v * 8.6, .85 - (1 - v) * u * 3.9); m.surf(gross, 5, 7, '#ffffff', 2, back='#f1efe6')
    fock = lambda u, v: (sin(u * pi) * .42 * (1 - v) ** .6, 1.35 + v * 8.2, 4.1 - v * 3.1 - (1 - v) * u * 2.9); m.surf(fock, 5, 7, '#ffffff', 2, back='#f1efe6')
    m.tube([(0, 1.1, 4.2), (0, 9.7, .9)], .02, '#8f9ea1', 3).tube([(0, 1, -4.1), (0, 11, .8)], .02, '#8f9ea1', 3); m.box(.22, .22, .22, 0, 11, .8, '#fff3cf', 3); m.box(.4, .75, .35, .3, .95, -2.6, '#d9562f').box(.2, .22, .22, .3, 1.7, -2.6, '#e0b896'); m.bake()
    m = Model('boot1', 1, .4, False); rumpf(m, 6.4, 2.3, .4, .75, '#fbfaf5', '#ffffff', '#d9cdb8') # Motorboot, passt unter die Brücken
    m.box(1.5, .5, .1, 0, .75, .75, '#8fb0b5').box(1.5, .3, .9, 0, .62, 1.3, '#f4f1e8', taper=.8)
    for z in (-.1, -1.6): m.box(1.5, .3, .5, 0, .62, z, '#b4523c').box(1.5, .4, .14, 0, .85, z - .28, '#b4523c')
    m.box(.5, .8, .5, 0, .3, -3.4, '#2b3a42', bev=.08); m.box(.38, .55, .28, .35, .85, -.05, '#e0a82e').box(.2, .22, .22, .35, 1.4, -.05, '#c99870'); m.box(.38, .5, .28, -.35, .85, -.05, '#3d6f9e').box(.2, .22, .22, -.35, 1.35, -.05, '#e0b896'); m.box(.14, .1, .1, 0, .78, 3.05, '#fff3cf', 3); m.bake()
    m = Model('boot2', 1.6, .45, False); rumpf(m, 13, 4, .8, 1.5, '#f2f0ea', '#ffffff', '#a98a5e') # Krabbenkutter
    m.box(2.3, 2.1, 2.6, 0, 1.4, 1.6, '#f4f1e8', bev=.1).box(2.4, .7, 2.2, 0, 2.35, 1.65, '#ffd998', 3).box(2.7, .16, 3, 0, 3.5, 1.6, '#c8452f'); m.box(1.5, .5, 1.4, 0, 1.4, -1.4, '#8d6a45').box(1.1, .5, 1.1, -.6, 1.4, -4, '#2f8f83')
    m.tube([(0, 3.5, .7), (0, 8.4, .5)], .11, '#c98b3f', 6, r1=.06)
    for s in (-1, 1):
        m.tube([(s * .2, 3.4, .4), (s * 3.6, 6.8, -.8)], .08, '#c98b3f', 5); m.tube([(0, 8.1, .5), (s * 3.6, 6.8, -.8)], .02, DARK, 3)
        net = lambda u, v, s=s: (s * (3.6 - v * .5 + sin(u * pi) * .25), 6.7 - v * 3.4, -.8 + (u - .5) * 1.7 * (1 - v * .6)); m.surf(net, 4, 4, '#4a7a66', back='#4a7a66')
        for z in (-3, -1, 1): m.tube([(s * 1.98, 1.1, z), (s * 2.1, 1.1, z)], .34, '#24282a', 8)
    m.tube([(0, 8.3, .5), (0, 1.9, 6)], .02, DARK, 3).tube([(0, 8.3, .5), (0, 1.8, -6)], .02, DARK, 3); m.box(.25, .25, .25, 0, 8.4, .5, '#fff3cf', 3); m.box(.42, .75, .32, .7, 1.4, -2.8, '#e8c04a').box(.2, .22, .22, .7, 2.15, -2.8, '#e0b896'); m.bake()

mensch('mensch0', False, '#4a3426', '#e0b08c', '#35475a'); mensch('mensch1', True, '#8a5a32', '#e8bd9c', '#35475a'); mensch('mensch2', False, '#1f1b1a', '#8d5f43', '#6b5d4c'); mensch('mensch3', True, '#201a18', '#b98058', '#35475a')
schirm(); moewe(); boote()
