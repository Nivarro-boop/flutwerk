"""Straßenraum für Flutwerk. Aus flutwerk_modelle.py aufgerufen.
Meter, Fahrzeugfront +Z. Lokale Transformationen erlauben dieselbe Silhouette
auf der Straße und auf den Parkflächen der Gebäudemodelle.
"""

def pkw(m, x=0, z=0, rot=0, farbe='#ffffff', typ=0, parkend=False):
    base = G + .055 if parkend else 0
    k, s = cos(rot), sin(rot)
    def p(a,b,c):
        return (x + a*k + c*s, base+b, z - a*s + c*k)
    def box(w,h,d,a,b,c,col,skin=0,bev=0):
        m.box(w,h,d,*p(a,b,c),col,skin,rot=rot,bev=bev)
    def beam(a,b,r,c,seg=6):
        m.tube([p(*a),p(*b)],r,c,seg)
    def loft(sections,col,skin=0):
        first=len(m.bm.faces)
        rings=[]
        for q,w,lo,hi,top in sections:
            # Sills, shoulders, rounded waistline and sloping top.
            ring=[(-w*.86,lo),(-w,lo+.064),(-w,hi-.072),(-top,hi-.018),
                  (0,hi),(top,hi-.018),(w,hi-.072),(w,lo+.064),(w*.86,lo)]
            rings.append([p(a,b,q) for a,b in ring])
        for a,b in zip(rings,rings[1:]):
            for i in range(len(a)):
                j=(i+1)%len(a)
                m.face([a[i],a[j],b[j],b[i]],col,skin)
        m.face(rings[0][::-1],col,skin);m.face(rings[-1],col,skin)
        m.outward(first)
    trim, glass, rim = '#20272b','#304452','#aab5bc'
    paint=0 if parkend else 8
    estate=typ==1
    height=1.5 if estate else 1.39
    rear=-1.52 if estate else -1.03
    loft([(-2.11,.77,.34,.81,.65),(-1.88,.89,.26,.92,.78),(-1.34,.92,.25,.96,.78),
          (.74,.91,.24,.89,.78),(1.4,.9,.26,.855,.79),(1.93,.84,.29,.775,.73),
          (2.12,.73,.34,.67,.67)],farbe,paint)
    loft([(-1.91 if estate else -1.65,.795,.84,.99,.73),(rear,.8,.86,height,.65),
          (.24,.8,.84,height+.02,.65),(1.09,.77,.8,.92,.68)],glass,12)
    box(1.34,.055,.34-rear,0,height-.032,(rear+.34)*.5,farbe,paint,.021)
    if not parkend:
        box(1.06,.029,.768,0,height+.019,-.268,'#1d292f',12,.01)
    for edge in (-1,1):
        q0=-1.85 if estate else -1.6
        beam((edge*.72,height-.025,-.405),(edge*.812,.92,-.42),.038,trim)
        beam((edge*.747,height-.046,.272),(edge*.814,.895,1.054),.038,trim)
        beam((edge*.716,height-.041,rear),(edge*.805,.925,q0),.044,trim)
    for side in (-1,1):
        for u,v in ((rear,-1.89 if estate else -1.64),(.26,1.08),(-.42,-.42)):
            beam((side*.665,height-.015,u),(side*.806,.9,v),.045,trim if u==v else farbe)
        beam((side*.855,.91,-1.58),(side*.855,.86,1.09),.018,rim,4)
        box(.04,.083,2.12,side*.903,.24,0,trim)
        box(.35,.102,.056,side*.535,.575,2.092,'#fff5de',2,.019)
        box(.43,.11,.056,side*.565,.65,-2.093,'#bc3127',2,.02)
        if not parkend:
            box(.19,.109,.15,side*.94,.91,.72,trim,0,.033)
            for door in (-.99,.04):
                box(.03,.033,.165,side*.92,.714,door,rim)
            beam((side*.915,.33,-.43),(side*.915,.83,-.43),.009,trim,4)
        if estate:beam((side*.59,height+.06,-1.45),(side*.59,height+.06,.18),.028,rim)
        for axle in (-1.32,1.32):
            beam((side*.7,.324,axle),(side*.942,.324,axle),.324,'#1b2024',10 if parkend else 16)
            beam((side*.942,.324,axle),(side*.955,.324,axle),.203,rim,10)
            if not parkend:
                beam((side*.956,.324,axle),(side*.965,.324,axle),.146,trim,10)
                for j in range(5):
                    a=j*TAU/5
                    beam((side*.975,.324,axle),(side*.975,.324+.169*sin(a),axle+.169*cos(a)),.021,rim,4)
    for t in (-1,1):
        box(1.51,.088,.087,0,.302,t*2.08,trim)
        if t==1:box(.87,.175,.064,0,.42,2.106,trim)
        box(.468,.114,.041,0,.445,t*2.13,'#e1e3de')
    # A thin chrome surround and rear diffuser.
    box(1.3,.033,.062,0,.543,-2.118,'#90979b')
    box(1.002,.066,.059,0,.682,-2.114,'#302f2e')
    box(.145,.076,.064,.412,.267,-2.11,'#424647')
    return m

def richtungsschild(name, ziel, ausfahrt):
    # A mesh, including lettering, so all signs share the road material.
    m=Model(name,3,.43,False)
    steel,blau,weiss='#839093','#104780','#f1f3ea'
    for s in (-1,1):
        m.cyl(.21,.156,7.86,s*5.22,-.28,0,steel,10)
        m.box(.69,.7,.69,s*5.22,-.19,0,'#908f88')
        m.box(.62,.085,.62,s*5.22,.5,0,'#565e64')
    for h in (6.2,7.44):m.tube([(-5.4,h,0),(5.4,h,0)],.14,steel,8)
    for j in range(13):
        m.tube([(-5.2+j*.8,6.2+j%2*1.24,0),(-4.4+j*.8,7.44-j%2*1.24,0)],.056,steel,6)
    m.box(9.55,2.66,.19,0,5.75,.28,weiss,bev=.08)
    m.box(9.39,2.51,.08,0,5.825,.41,blau,bev=.025)
    def label(text,x,y,width,h):
        curve=bpy.data.curves.new('Beschriftung','FONT')
        curve.body=text;curve.align_x='CENTER';curve.align_y='CENTER';curve.resolution_u=3
        ob=bpy.data.objects.new('Schrift',curve);scene.collection.objects.link(ob)
        deps=bpy.context.evaluated_depsgraph_get();ev=ob.evaluated_get(deps)
        mesh=ev.to_mesh();mesh.calc_loop_triangles()
        scale=min(width/max(.1,ob.dimensions.x),h/max(.1,ob.dimensions.y))
        for tri in mesh.loop_triangles:
            pts=[(x+mesh.vertices[v].co.x*scale,y+mesh.vertices[v].co.y*scale,.461) for v in tri.vertices]
            m.face(pts,weiss)
        ev.to_mesh_clear();bpy.data.objects.remove(ob,do_unlink=True);bpy.data.curves.remove(curve)
    # Back lettering would be mirrored after x reflection at import. The
    # positive local x axis faces the reader's left in Unity.
    label(ziel,0,7.59,8.52,.83)
    label('A 7' if not ausfahrt else '12',0,6.47,1.18,.52)
    for s in (-1,1):
        x=s*2.8
        m.box(.139,.58,.048,x,6.35,.463,weiss)
        for d in (-1,1):m.tube([(x,6.21,.477),(x+.31*d,6.53,.477)],.085,weiss,6)
    m.bake()

def ampel(frei):
    m=Model('signal_green' if frei else 'signal_red',1.8,.51,False)
    m.lathe([(.165,-.18),(.135,.62),(.087,.84),(.074,3.54)],0,0,'#444f51',10)
    m.box(.51,1.37,.32,0,2.38,.157,'#242b2c',bev=.045)
    for i,c in enumerate(('#ef3626','#eda128','#4cf79b')):
        y=3.45-i*.402
        on=(i==0 and not frei) or (i==2 and frei)
        m.tube([(0,y,.31),(0,y,.364)],.156,c if on else '#141d20',12,2 if on else 0)
        m.box(.368,.045,.243,0,y+.169,.421,'#263033',bev=.017)
    m.bake()

def wiese():
    m=Model('wiese',.4,.31,False)
    for j in range(49):
        a=m.r.random()*TAU
        x=sin(a)*m.r.uniform(0,2.8);z=cos(a)*m.r.uniform(0,2.8)
        for k in range(3):
            u,v=sin(a+k*2.15),cos(a+k*2.15)
            w=m.r.uniform(.066,.142);h=m.r.uniform(.19,.62)
            p0=(x-u*w,-.16,z-v*w);p1=(x+u*w,-.16,z+v*w)
            tip=(x+v*.22,h,z-u*.22)
            c=m.r.choice(['#839052','#788849','#a09664','#837d45','#687741'])
            m.face([p0,p1,tip],c,6);m.face([p1,p0,tip],c,6)
    m.bake()

def verkehr():
    ampel(True);ampel(False);wiese()
    pkw(Model('auto0',1.5,.52)).bake()
    pkw(Model('kombi',1.5,.52),typ=1).bake()
    richtungsschild('schild_stadt','Marschhafen',True)
    richtungsschild('schild_west','Westhafen',False)
    richtungsschild('schild_ost','Deichstadt',False)

