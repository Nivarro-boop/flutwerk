// Extra modular architecture. Units are metres. +Z points towards the street.
export function cityKit(models){
  let m
  const model=name=>{m={v:[],ix:[]};models.set(name,m)}
  const add=(a,b)=>a.map((v,i)=>v+b[i]), sub=(a,b)=>a.map((v,i)=>v-b[i])
  const mul=(a,s)=>a.map(v=>v*s),unit=a=>mul(a,1/Math.hypot(...a))
  const cross=([x,y,z],[a,b,c])=>[y*c-z*b,z*a-x*c,x*b-y*a]
  const white='e5e3d9',steel='3f525e',al='bac5c7',tile='bcb9ae',aqua='16cbbf',navy='193040',gold='f9ad33',ink='283039',glass='477b90',red='d54a35'
  const pi=Math.PI,s=Math.sin,c=Math.cos
  function face(p,u,v,color,skin=0){
    const norm=unit(cross(u,v)),rgb=color.match(/../g).map(h=>(parseInt(h,16)/255)**2.2)
    const n=m.v.length
    for(const [x,y] of [[0,0],[1,0],[1,1],[0,1]]){
      const q=add(p,add(mul(u,x),mul(v,y)))
      m.v.push([...q,...norm,...rgb,x*Math.hypot(...u),y*Math.hypot(...v),skin])
    }
    m.ix.push(n,n+1,n+2,n,n+2,n+3)
  }
  function block(o,u,v,w,color,skin){
    for(const [a,b,d] of [[u,v,w],[v,w,u],[w,u,v]]){
      const p=sub(o,mul(add(a,b),.5))
      face(add(p,mul(d,.5)),a,b,color,skin)
      face(sub(p,mul(d,.5)),b,a,color,skin)
    }
  }
  function box(x,y,z,w,h,d,color,skin=0,t=0){
    block([x,y,z],[w*c(t),0,-w*s(t)],[0,h,0],[d*s(t),0,d*c(t)],color,skin)
  }
  function beam(p,q,r,color,skin=0){
    const u=sub(q,p),v=mul(unit(cross(u,Math.abs(unit(u)[1])>.98?[1,0,0]:[0,1,0])),r)
    block(mul(add(p,q),.5),u,v,mul(unit(cross(u,v)),r),color,skin)
  }
  const base=(w,d)=>box(0,-1.47,0,w-.6,3.28,d-.6,tile,9)
  function terrace(x,z,w,d,h,color){
    box(x,h/2,z,w,h,d,color,4)
    for(let i=-w/2;i<w/2+.1;i+=3)box(x+i,h/2,z+d/2,.18,h,.42,white)
    box(x,h+.1,z,w+1,.48,d+1,white)
    box(x,h-.34,z+d/2,w,.16,.22,aqua,2)
  }
  // Platforms and passenger halls
  model('bahnhof');base(48,24)
  terrace(0,1,32,12,6.6,glass)
  box(0,4.25,8,14,.32,4,steel)
  for(let i=-6;i<=6;i+=3)box(i,2.1,9,.16,4,.16,al)
  box(0,5.3,7.4,8,1.3,.3,navy)
  for(let i=-3;i<=3;i++)box(i,5.3,7.62,.65,.25,.16,aqua,2)
  model('platform')
  for(const a of [-1,1]){
    for(let i=-18;i<=18;i+=9)box(i,3.4,a*5,.74,6.8,.9,al)
    box(0,7.3,a*5.63,43,.85,3.08,white)
    box(0,7.78,a*4.32,43,.08,.23,gold)
    for(let i=-18;i<=18;i+=6)box(i,9.5,a*6.66,.18,4,.2,steel)
    box(0,11.55,a*5.24,42,.35,4.8,navy)
    box(0,11.29,a*4.9,42,.1,.16,white,2)
    box(0,8.35,a*7,42,1.32,.12,glass,12)
    for(let x of [-14,0,14]){
      box(x,8.21,a*6.3,4,.26,.7,'b47848')
      box(x,8.58,a*6.68,4,.78,.2,'935832')
      for(let j of [-1,1])box(x+j*1.6,7.96,a*6.32,.18,.62,.54,ink)
    }
    for(let x of [-10,10]){
      box(x,10.43,a*5.76,3,.8,.18,navy)
      box(x,10.43,a*5.76,2.1,.12,.21,aqua,2)
    }
  }
  model('metro');base(24,16)
  box(0,.27,-1,17,.4,7,ink)
  for(const a of [-1,1]){
    box(a*8,1.4,-1,.45,2.5,7,steel)
    for(let i=-4;i<=2;i+=2)box(a*8,2.3,i,.24,4.6,.24,navy)
    beam([a*6,.6,3],[a*6,2.8,-4],.38,white)
  }
  for(let i=0;i<6;i++)box(0,.52+i*.06,2-i*.95,11,.12,.87,'636a72')
  box(0,4.6,-1,19,.5,9,navy)
  box(0,4.3,3.45,19,.18,.16,aqua,2)
  box(0,5.65,3,2.5,2.4,.4,'0a609f')
  for(let a of [-.61,.61])box(a,5.73,3.25,.25,1.34,.12,white,2)
  box(0,5.1,3.25,1.45,.24,.12,white,2)
  model('schutzraum');base(32,24)
  box(0,3,-2,26,6,16,'a4aba6',11)
  box(0,6.14,-2,27,.56,17,'717d81',13)
  for(let x=-11;x<=11;x+=5.5){
    box(x,2,6,3.5,3.8,.32,navy)
    for(let i=0;i<6;i++)box(x,.7+i*.51,6.18,3.4,.05,.1,al)
    box(x,4.54,6.32,3,.18,.1,aqua,2)
  }
  box(0,4.1,7,26,.36,3.3,'e77631')
  for(let i=-10;i<=10;i+=5)box(i,6.7,-3,3,.9,2,steel)
  box(0,6,6.55,3,3,.6,'1d8377')
  box(0,6,6.93,2.2,.6,.22,white,2);box(0,6,6.93,.6,2.2,.24,white,2)

  // Stadium: alternating turf, stepped stands, cantilevered roof and floodlights
  model('stadion');base(72,64)
  for(let i=0;i<12;i++)box(-16.5+3*i,.28,0,3,.25,22,i%2?'48935d':'549d62')
  for(let x of [-17,0,17])box(x,.43,0,.13,.04,20,white)
  for(let a of [-1,1]){
    box(0,.43,a*10,34,.04,.14,white)
    for(let b of [-1,1])box(a*17,1.42,b*2,.15,2,.15,white)
    box(a*17,2.42,0,.15,.15,4,white)
  }
  for(let i=0;i<24;i++){
    let t=i*pi/12,x=31*s(t),z=25*c(t)
    for(let j=0;j<7;j++){
      const radius=7-j
      box(x-radius*s(t),.48+j*.86,z-radius*c(t),8,.8,1.3,i%4==0?tile:j%3?'15628c':'2fbab3',0,t)
    }
    box(x,4,z,8.35,8,1.2,i%3?steel:glass,i%3?0:4,t)
    box(x+1.1*s(t),4,z+1.1*c(t),.55,8.4,.65,white,0,t)
    box(x-2*s(t),8.65,z-2*c(t),8.9,.63,7.5,white,0,t)
    box(x+1.75*s(t),7.8,z+1.75*c(t),9,.35,.3,aqua,2,t)
  }
  for(let a of [-1,1])for(let b of [-1,1]){
    box(a*24,8,b*18,.5,16,.5,steel)
    box(a*24,15.8,b*18,5,2,.6,navy)
    for(let j=-2;j<=2;j++)box(a*24+j,15.8,b*18,.81,1.5,.75,'fffad5',2)
  }
  // Coastal regional airfield
  model('airport');base(144,72)
  box(0,.22,-19,141,.13,23,'444c54',7)
  for(let i=-65;i<=65;i+=5)box(i,.3,-19,2.5,.04,.34,white)
  for(let a of [-1,1]){
    box(0,.31,-19+10*a,140,.04,.23,white)
    for(let x=-69;x<=69;x+=6)box(x,.42,-19+11*a,.31,.2,.31,aqua,2)
    for(let i=-4;i<=4;i++)box(61*a,.3,-19+i*2,7,.04,.85,white)
  }
  terrace(0,22,66,19,9,glass)
  box(0,.22,2,99,.09,18,'949288',9)
  for(let i=-30;i<=30;i+=10){
    box(i,10,22,.55,1.15,20,steel)
    box(i+2,9.42,22,2.7,.26,17,glass,12)
  }
  for(let i=-24;i<=24;i+=24){
    box(i+2,4,10,3,3,6,al)
    box(i+2,4,10,3.1,1.55,5,glass,4)
    box(i+2,4,7.7,3.7,3.5,1.72,navy)
    box(i+2,1.46,8,.6,2.94,.6,ink)
    box(i,.29,-.5,.18,.043,13,gold)
    box(i,.29,5.8,5,.043,.19,gold)
    for(let a of [-1,1]){
      box(i+10*a,.29,-1,.16,.04,11,white)
      box(i+8.8*a,.64,5,1,.69,2.2,white)
      box(i+8.8*a,1.14,5.6,1,.55,.72,glass,12)
    }
  }
  box(0,4.6,33,58,.44,4,al)
  for(let i=-27;i<=27;i+=6)box(i,2.39,34,.21,4.84,.24,navy)
  for(let a of [-1,1]){
    for(let i=0;i<8;i++){
      box(36*a,.23,13+i*2.7,4.7,.06,.16,white)
      box(66*a,.23,13+i*2.7,4.7,.06,.16,white)
    }
    box(a*51,.28,-19,.98,.04,4,white)
    box(a*53,.28,-19,.98,.04,4,white)
  }
  box(48,11,15,4,22,4,'cac9ba')
  box(48,21,15,10,4,9,glass,4)
  box(48,23.2,15,11,.65,10,white)
  box(48,26,15,.36,6,.36,steel)
  box(48,29,15,.62,.56,.62,red,2)
  for(let i=-1;i<=1;i++){
    box(-50,4,14+i*11,21,8,10,'b2b7ad',11)
    box(-50,8.13,14+i*11,21.6,.38,10.32,al)
    box(-50,8.35,14+i*11,18,.2,1.5,glass,12)
    box(-50,3.4,8.92+i*11,19,6.52,.23,steel)
    for(let j=-9;j<=9;j+=3)box(-50+j,3.32,8.83+i*11,.18,6.56,.23,al)
    box(-50,6.56,8.74+i*11,19,.25,.16,white,2)
  }
  model('plane')
  // Rounded nose, passenger cabin and tapered rear fuselage
  const sections=[[-8.8,.08,2.4],[-6,.86,2.16],[-4.5,1.18,1.94],[5.8,1.18,1.94],[7.3,1,1.85],[8.46,.63,1.69],[9,.04,1.64]]
  const vertex=([z,r,y],i)=>[r*c(pi*i/6),y+r*s(pi*i/6),z]
  for(let k=1;k<sections.length;k++)for(let j=0;j<12;j++){
    const a=vertex(sections[k-1],j),b=vertex(sections[k-1],j+1)
    const p=vertex(sections[k],j),q=vertex(sections[k],j+1)
    const normal=unit(cross(sub(b,a),sub(p,a)))
    const color=(k===5&&j>=0&&j<=5)?navy:(j>=7&&j<=10)?'187a92':white
    const rgb=color.match(/../g).map(h=>(parseInt(h,16)/255)**2.2),n=m.v.length
    for(const v of [a,b,q,p])m.v.push([...v,...normal,...rgb,0,0,0])
    m.ix.push(n,n+1,n+2,n,n+2,n+3)
  }
  for(const [x,z] of [[0,5.4],[-1.88,-1.7],[1.88,-1.7]]){
    box(x,.8,z,.18,1.17,.16,steel)
    box(x,.28,z,.45,.55,.64,ink)
  }
  box(0,3.6,-7,.41,4,3,'147b94')
  for(let a of [-1,1]){
    box(a*4.7,1.5,-1,9.2,.34,3,al,0,a*.25)
    box(a*2.1,2,-7,4.6,.29,1.65,white)
    box(a*3,1,.6,1.21,1.28,3,navy)
    box(a*8.9,1.73,-2,.42,.3,.3,a>0?red:aqua,2)
    for(let i=-5;i<7;i++)box(1.14*a,2.36,i,.1,.46,.54,glass,12)
  }

  model('track')
  box(0,-.62,0,7.9,.78,1,al)
  box(0,-.23,0,7.6,.1,1,'535b5c')
  for(const a of [-1,1]){
    for(const b of [-1,1])box(a*1.92+b*.76,-.065,0,.14,.21,1,'909c9c')
    box(a*3.86,-.12,0,.22,.85,1,navy)
    box(a*3.96,-.24,0,.07,.15,1,'c8d6dd')
    box(a*2.3,-1.03,0,.74,.36,1,steel)
  }
  model('ties')
  for(let j=-3;j<=3;j++)for(const a of [-1,1])
    box(a*1.92,-.13,j,2.71,.12,.34,'8e8f83')
  model('pier');box(0,-.5,0,1.46,1,1.32,'9d9c95')
  for(const [name,band] of [['zug','d63938'],['ubahn','13b8be']]){
    model(name)
    box(0,1.77,0,2.95,2.81,13.2,white)
    box(0,3.21,0,2.65,.23,13,al)
    box(0,.41,0,2.32,.56,12,ink)
    box(0,1.12,0,2.98,.51,13.27,band)
    for(let side of [-1,1]){
      box(0,2.3,6.6*side,2.7,1.35,.2,navy)
      for(let x of [-1,1])box(x,.99,6.69*side,.5,.24,.13,'fff3d4',2)
      for(let i=-5;i<=5;i++){
        if(Math.abs(i)==4){box(1.48*side,1.79,i,.1,2.78,1.21,band);continue}
        box(1.48*side,2.21,i,.08,1.13,.91,'5c9ab4',5)
      }
    }
  }
  model('blitz');box(0,0,0,.68,.31,.43,'2e95ff',2)
  model('brake');box(0,0,0,.54,.2,.11,'ff260b',2)
  model('site')
  box(0,.05,0,15.3,.24,23,'977f65')
  for(let a of [-1,1]){
    box(a*7.42,.84,0,.09,1.52,22,steel)
    for(let i=-10;i<=10;i+=2)box(a*7.42,1,i,.13,2,.13,al)
    box(a*5,.7,11,5,1.2,.19,'e07b2a')
    for(let i=0;i<5;i++)box(a*(3+i),.7,11.12,.32,1,.04,white)
  }
  for(let i=0;i<5;i++)box(-4,.32+i*.27,8.5,5,.25,1.8,i%2?al:tile)
  box(4,.98,8,2.7,1.7,4.2,navy)
  box(4,1.94,8,2.76,.28,4.4,gold)
  model('slab')
  box(0,.18,0,11,.36,13,'b6b3a9')
  for(let x of [-5,0,5])for(let z of [-6,0,6])box(x,1.68,z,.45,3,.45,al)
  for(let x of [-5,5])box(x,1.1,0,.12,.19,12,gold)
  model('mast')
  for(let a of [-.56,.56])for(let b of [-.56,.56])box(a,10,b,.15,20,.15,gold)
  for(let j=0;j<16;j++)for(let a of [-.56,.56]){
    const b=j%2?.56:-.56
    beam([a,j*1.25,b],[a,j*1.25+1.25,-b],.09,gold)
    beam([b,j*1.25,a],[-b,j*1.25+1.25,a],.09,gold)
  }
  model('jib')
  box(0,.6,4,1.2,.24,20,gold)
  box(0,1.72,4,.21,.21,20,gold)
  for(let i=-6;i<14;i++)for(let a of [-.56,.56])beam([a,.64,i],[0,1.7,i+.5],.1,gold)
  box(0,2.35,0,.41,4.2,.4,gold)
  for(let z of [-5,12])beam([0,4.36,0],[0,1.7,z],.085,steel)
  box(0,-.15,-4,1.86,1.78,3,steel)
  box(.74,-.45,1.3,1.26,1.9,1.5,glass,4)
  box(0,-3.1,9,.07,7.2,.07,ink);box(0,-6.84,9,.46,.58,.41,red)
  box(0,4.63,0,.3,.3,.3,red,2)
  // Tubular shop signs. Model space is mirrored by the GLB converter.
  const glyphs={H:['101','101','111','101','101'],A:['010','101','111','101','101'],F:['111','100','110','100','100'],E:['111','100','110','100','111'],N:['1001','1101','1111','1011','1001'],K:['101','101','110','101','101'],I:['111','010','010','010','111'],O:['111','101','101','101','111'],S:['111','100','111','001','111']}
  for(const [label,col] of [['HAFEN','41e5ed'],['KIOSK','ff548d']]){
    model('neon'+label)
    box(0,0,0,6.1,1.84,.24,navy)
    let off=-2.51
    for(const ch of label){
      const rows=glyphs[ch]
      rows.forEach((row,j)=>[...row].forEach((v,i)=>{
        if(v==='1')box(off+i*.256,(2-j)*.25,.17,.206,.2,.18,col,2)
      }))
      off+=(rows[0].length+1)*.26
    }
    for(let a of [-1,1])box(a*2,-1.2,0,.16,1.8,.18,steel)
  }
}

