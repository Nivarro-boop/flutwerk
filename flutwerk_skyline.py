"""Weitere dichte Bauformen für Flutwerk. Läuft im Modellgenerator nach den Häusern.
Grundstücke mit 16 bzw. 32 m Front, +z zur Straße, Maße in Metern.
"""
KALK, TITAN, PETROL = '#ede7db', '#3c505c', '#217875'
KUPFER, HELL, NACHT = '#bf774c', '#fecc88', '#233d51'


def hof(m, width, entrance, accent):
    """Überdachter Eingang, kleiner Vorplatz und zwei Pflanzinseln."""
    m.ground(width, 23, PAVE)
    path(m, 4.8, 11.45 - entrance, 0, (11.45 + entrance) / 2, '#c7c3b9')
    entry(m, 0, entrance + .08, 4)
    for sign in (-1, 1):
        cx = sign * (width / 2 - 2)
        m.box(3, .48, 2.6, cx, G, 9.6, accent, top='#666044')
        m.tree(cx, 9.6, .79, G + .42)
        bench(m, sign * 3.42, 9.38, sign * pi / 2)
        if width > 16:
            hedge(m, 4.6, sign * 8.5, 9.35)
            lamp(m, sign * 11.2, 10.1)
    return m


def krone(m, x, y, z, width, depth, accent):
    """Zurückgesetzte Technikzentrale, Oberlichter, rote Positionsleuchte."""
    m.box(width * .53, 2.12, depth * .49, x, y, z, TITAN, 4)
    m.box(width * .55, .28, depth * .52, x, y + 2.12, z, accent, top='#758180')
    for s in (-1, 1):
        m.box(width * .36, .12, .14, x, y + 1.94, z + s * depth * .25, HELL, 2)
    m.tube([(x, y + 2.4, z), (x, y + 8.5, z)], .14, TITAN, 6, r1=.05)
    m.cyl(.17, .11, .33, x, y + 8.5, z, '#ed4538', 8, 2)


def beet(m, x, y, z, length, col):
    m.box(length, .51, .93, x, y, z, col, top='#64513b')
    n = max(2, round(length / 1.05))
    for j in range(n):
        xx = x + length * ((j + .5) / n - .5)
        m.blob(m.r.uniform(.47, .71), xx, y + .81, z, m.r.choice(LEAF), 1, .95)


def hafenkontor(m, width, floors):
    # Blaugrüne Geschosse mit durchlaufenden Terrassen und lichten Fugen.
    w, d, z = width - 2.5, 15, -1.5
    hof(m, width, z + d / 2, TITAN)
    m.box(w, 4.2, d, 0, G, z, '#82979e', 3)
    y = G + 4.2
    count = 3 if floors < 24 else 4
    for i in range(count):
        h = (floors // count + int(i < floors % count)) * 3.5
        ww = w * (1 - .052 * i) - 1
        dd = d - 2.1 * i
        x = (-1 if i % 2 else 1) * (w - ww - 1) / 2
        cz = z + (dd - d) / 2
        m.box(ww + 1.25, .6, dd + 1.25, x, y - .28, cz, KALK, top='#8b996c')
        m.box(ww, h, dd, x, y, cz, '#44797f' if i % 2 else '#4c777e', 4)
        for side in (-1, 1):
            # Doppelstützen und außenliegende Lamellen mit unterschiedlichen Tiefen.
            for j in range(5):
                m.box(.31 if j % 4 else .62, h, .33, x + side * ww / 2, y, cz + (j / 4 - .5) * dd, KALK)
            nf = round(ww / 2)
            for j in range(nf + 1):
                m.box(.14, h, .41, x + ww * (j / nf - .5), y, cz + side * dd / 2, '#b9c9c4')
        for j in range(1, round(h / 3.5)):
            m.box(ww + .36, .17, dd + .28, x, y + j * 3.5 - .08, cz, '#d4d7cc')
        y += h
        m.box(ww + 1, .6, dd + 1.1, x, y - .3, cz, KALK, top='#789358')
        m.box(ww, .14, .12, x, y - .36, cz + dd / 2 + .61, '#73ebda', 2)
        beet(m, x, y + .3, cz + dd / 2 - .16, ww - 1, PETROL)
        m.tree(x - ww * .27, cz + dd / 2 - .77, .65, y + .26)
    krone(m, x, y + .31, cz - .35, ww, dd, KALK)


def segelturm(m, width, floors):
    # Achtkantgrundriss. Zur Wasserseite geneigtes Glasdach und helle Diagriden.
    a, d, z = (width - 2.4) / 2, 7.6, -1.75
    hof(m, width, z + d, NACHT)
    m.box(2*a, 4.2, 2*d, 0, G, z, '#598095', 3, bev=.15)
    m.box(2*a+.94, .33, 2*d+.94, 0, G+4.1, z, '#d5ddd9')
    y0 = G+4.42
    h = floors*3.5
    corners = [(-a*.68,d),(a*.68,d),(a,d*.67),(a,-d*.67),(a*.68,-d),(-a*.68,-d),(-a,-d*.67),(-a,d*.67)]
    def corner(i,t):
        x,depth = corners[i%8]
        return (x*(1-.18*t*t), y0 + t*h + (x/a+.3*depth/d)*min(9,h*.12)*t**3, z+depth*(1-.07*t))
    for i in range(8):
        def facade(u,v):
            return tuple(p+(q-p)*u for p,q in zip(corner(i,v),corner(i+1,v)))
        p,q=corner(i,0),corner(i+1,0)
        m.surf(facade, 2, 18, '#537493' if i%2==0 else '#324861', 4,
               smooth=False, uv=(hypot(p[0]-q[0],p[2]-q[2]),h))
        m.tube([corner(i,j/18) for j in range(19)],.16,KALK,5,cap=False)
        if i%2==0:
            n=4 if floors<23 else 6
            for j in range(n):
                sign=j%2
                m.tube([facade(abs(k/6-sign),(j+k/6)/n) for k in range(7)],.155,'#b4c8cb',5,cap=False)
        m.tube([corner(i,1),corner(i+1,1)],.32,'#c7e9ef',6,2)
        m.tube([corner(i,.94),corner(i+1,.94)],.33,NACHT,5,cap=False)
    m.face([corner(i,1) for i in range(8)],'#30475c')
    for j in range(1,7):
        def ridge(k,l):
            return tuple(p+(q-p)*j/7 for p,q in zip(corner(k,1),corner(l,1)))
        m.tube([ridge(0,1),ridge(5,4)],.1,'#a1b7c8',5,cap=False)
    x,y,z1=corner(2,1)
    m.tube([(x,y,z1),(x,y+4.8,z1)],.12,KALK,5,r1=.04)
    m.box(.27,.29,.27,x,y+4.8,z1,'#fe534a',2)


def speicher(m, width, floors):
    # Roter Klinkersockel, hohe Lisenen und ein gestaffeltes Kupferdach.
    w, d, z = width - 2.2, 14.6, -1.25
    hof(m,width,z+d*.5,'#99523b')
    m.box(w,6.8,d,0,G,z,'#a05a43',1)
    for s in (-1,1):
        m.box(w*.23,5.6,.33,s*w*.326,G,z+d*.5,'#719099',3)
    y = G+6.8
    for i in range(3):
        hh = (floors - 8 if i==0 else 4 if i==1 else 2)*3.5
        ww,dd = w*(1-i*.15), d-i*2.35
        m.box(ww+.45,.5,dd+.45,0,y-.3,z,KALK,top='#809173')
        m.box(ww,hh,dd,0,y,z,'#5a6b75',4)
        for sign in (-1,1):
            for side,length in enumerate((ww,dd)):
                n = max(3,round(length/2.5))
                for j in range(n+1):
                    edge = j in (0,n)
                    along = (j/n-.5)*length
                    x,zz = (along,sign*dd*.5) if side==0 else (sign*ww*.5,along)
                    m.box(.64 if edge else .41,hh+.44,.64 if edge else .41,x,y,z+zz,'#ddb187' if edge else '#c58866')
                    if edge:m.box(.41,2.25,.41,x,y+hh,z+zz,HELL,2)
        for j in range(1,round(hh/3.5)):
            m.box(ww+.23,.49,dd+.24,0,y+j*3.5-.22,z,'#954b39')
        y+=hh
        m.box(ww+.85,.64,dd+.85,0,y-.42,z,'#e1c69e',top='#659789')
    m.box(ww*.88,4.6,dd*.88,0,y+.18,z,'#40877d',0,taper=.69)
    m.box(ww*.64,2.2,dd*.64,0,y+4.75,z,HELL,2)
    krone(m,0,y+7,z,ww,dd,'#b18262')


def wohnkai(m, width, floors, style):
    # Drei unterschiedliche Grundrisse mit Arkaden, echten Loggien und Dachterrassen.
    accent = (PETROL,'#87503a','#8e7c55')[style-3]
    wall = ('#d7e3df','#ae6149','#e1bf8a')[style-3]
    w=width-2.8
    hof(m,width,5.4,accent)
    m.box(w,4.2,14.4,0,G,-1.8,'#93a9af',3)
    for sign in (-1,1):
        m.box(.55,4.23,1.3,sign*(w*.5-.24),G,5.4,accent)
    y0=G+4.2
    m.box(w+.92,.45,15.2,0,y0-.33,-1.8,KALK)
    # Durch das Achsraster bleiben die Fenster hinter den Brüstungen frei.
    wings = 2 if width>16 else 1
    for wing in range(wings):
        x=(wing-.5)*w/2 if wings>1 else 0
        ww=w/wings
        count=floors-wing*2
        top=y0+count*3.1
        z=-1.85+wing*.54
        d=13.1
        light = '#e6ceac' if wing and style==4 else wall
        m.box(ww,top-y0,d,x,y0,z,light,1,GRASS)
        if style==3:
            # Helle horizontale Brüstungen und eine gläserne Eckloggia.
            m.box(3.35,top-y0,3.8,x+ww*.5-.98,y0,z+4.9,'#73a7b0',4)
            m.box(2.4,top-y0,.6,x-ww*.32,y0,z-d*.5,accent,1)
        elif style==4:
            for side in (-1,1):
                m.box(2.7,top-y0,.86,x+ww*.32*side,y0,z+d*.5,'#527779',1)
                m.box(.34,top-y0,.2,x+ww*.44*side,y0,z-d*.5,KALK)
            for i in range(0,count,4):m.box(ww+.33,.34,d+.36,x,y0+i*3.1,z,'#ebd1b3')
        else:
            m.box(3.45,top-y0,.65,x-ww*.28,y0,z+d*.5,'#e3e1ce',1)
            m.box(4.4,top-y0,1.5,x+ww*.2,y0,z-d*.5,'#ab6544',1)
        for i in range(count):
            y=y0+i*3.1
            if style==3:
                x1,bw=x,ww+.1
                m.box(ww+.23,.23,d+1.8,x,y-.12,z+.47,KALK)
            elif style==4:
                x1,bw=x,min(4.6,ww*.39)
            else:
                x1,bw=x+ww*(.21 if (i//3)%2 else -.17),ww*.45
            bz=z+d*.5+.81
            m.box(bw,.21,1.78,x1,y,bz,KALK)
            m.box(bw,.8,.125,x1,y+.21,bz+.8,accent if style==4 else '#88adb3',12 if style!=4 else 0)
            m.box(bw+.03,.101,.17,x1,y+1,bz+.8,KALK)
            for s in (-1,1):
                m.box(.15,.94,1.5,x1+s*(bw/2-.08),y+.21,bz,KALK)
            if i%3==1:
                beet(m,x1+.18*bw,y+.24,bz+.39,bw*.36,accent)
            if i%4==0 and style!=3:
                m.box(bw+.6,.1,1.4,x1,y+2.56,bz,'#df9f53' if style==4 else PETROL)
        m.box(ww+.4,.51,d+.51,x,top-.24,z,KALK,top='#809458')
        m.box(ww*.58,2.77,6.6,x,top+.27,z-.8,'#ede7d7',1)
        m.box(ww*.6,.37,6.96,x,top+3,z-.8,accent)
        solar(m,x,top+3.38,z-1,ww*.46,2.6)
        beet(m,x,top+.28,z+5.9,ww-.8,accent)
        m.tree(x-ww*.25,z+4,.77,top+.3)
        if style==4:
            for s in (-1,1):m.cyl(.55,.38,3,x+s*ww*.29,top+2.3,z-3.1,'#954c3c',10)
        elif style==5:para(m,x+ww*.21,z+4,'#e2af62',top+.35)
        else:
            for s in (-1,1):
                for dz in (3,5.4):m.box(.14,2.5,.14,x+s*2,top+.3,z+dz,TITAN)
            for j in range(7):m.box(.19,.18,3,x-2+j*2/3,top+2.8,z+4.2,WOOD)


def quartier():
    for level in (3,4,5):
        for style in (3,4,5):
            for wide in (False,True):
                width=31 if wide else 15
                suffix=f"1{level}{style}"+('w' if wide else '')
                m=Model('O'+suffix,10)
                floors=((15,21,28),(18,26,34),(14,19,25))[style-3][level-3]
                (hafenkontor,segelturm,speicher)[style-3](m,width,floors)
                m.bake()
                m=Model('R'+suffix,8)
                wohnkai(m,width,(9,14,19)[level-3]+style-4,style)
                m.bake()


quartier()
