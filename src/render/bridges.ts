import type { Curve } from '../sim/geom';
import type { Terrain } from '../sim/terrain';
import { curveAt } from '../sim/geom';

type Point = [number,number,number];
type Face = (a:Point,b:Point,c:Point,d:Point,color:string)=>void;

// Alle Bauteile folgen demselben Bogenlängenprofil wie Fahrbahn und Verkehr.
export function bridgeStructure(cv:Curve, hw:number, terrain:Terrain, face:Face) {
  const step = cv.len / (cv.n-1);
  function point(s:number, off:number, h:number):Point {
    const p = curveAt(cv,s);
    return [p.x-p.dz*off, p.y+h, p.z+p.dx*off];
  }
  const concrete='#b5b5ad', steel='#3f5d65', trim='#dad8c9';
  function beam(a:number,b:number,x:number,w:number,y:number,h:number,color:string,rise=0) {
    const edge=(s:number,dy:number):Point[]=>[
      point(s,x-w/2,y+dy),point(s,x+w/2,y+dy),
      point(s,x+w/2,y+dy+h),point(s,x-w/2,y+dy+h)
    ];
    const A=edge(a,0),B=edge(b,rise);
    for(let i=0;i<4;i++){const j=(i+1)%4; face(A[i],A[j],B[j],B[i],color);}
    face(A[0],A[3],A[2],A[1],color);
    face(B[0],B[1],B[2],B[3],color);
  }
  for(const {start,end} of cv.spans){
    const from=start*step,to=end*step;
    for(const s of [from,to]){
      const p=curveAt(cv,s);
      const base=Math.min(-2,terrain.height(p.x,p.z)-p.y-2);
      beam(s-1.4,s+1.4,0,hw*2,base,-base-0.18,concrete);
      beam(s-.14,s+.14,0,hw*2,-.25,.27,steel);
    }
    const bays=Math.ceil((to-from)/38), length=(to-from)/bays;
    for(let i=1;i<bays;i++){
      const s=from+i*length;
      beam(s-1.2,s+1.2,0,hw*1.77,-2.14,.86,concrete);
      for(const side of [-1,1]){
        const off=side*hw*.48, [x,y,z]=point(s,off,0);
        const bottom=Math.min(-2.6,terrain.height(x,z)-y-1.8);
        beam(s-1,s+1,off,1.3,bottom,-bottom-2,concrete);
        beam(s-1.55,s+1.55,off,2.4,bottom,1.1,'#858983');
        beam(s-.65,s+.65,off,.9,-1.47,.38,steel);
      }
    }
    for(let i=start;i<end;i++){
      const a=i*step,b=(i+1)*step;
      beam(a,b,0,hw*2,-.55,.53,concrete);
      for(const side of [-1,1]){
        const x=side*(hw-.18);
        beam(a,b,side*hw*.60,hw*.38,-1.31,.8,steel);
        beam(a,b,x,.35,0,.32,trim);
        beam(a,b,x,.115,1.08,.12,steel);
        beam(a,b,x,.08,.68,.08,steel);
        beam(a-.065,a+.065,x,.13,.31,.8,steel);
      }
    }
    // Durchlaufende Bogenbinder mit Hängern für breite Flussarme.
    if(to-from>90 && hw>=5){
      const count=Math.floor((to-from)/85)||1;
      for(let span=0;span<count;span++){
        const a=from+(to-from)*span/count, len=(to-from)/count;
        const height=(u:number)=>4*u*(1-u)*Math.min(len*.145,18);
        for(const side of [-1,1]) for(let i=0;i<32;i++){
          const u=i/32,v=(i+1)/32,s=a+u*len,x=side*(hw-.25),h=height(u);
          beam(s,a+v*len,x,.55,h,.64,'#3b747a',height(v)-h);
          if(i%2===0 && h>1) beam(s-.052,s+.052,x,.105,1,h-1,'#cbd4ce');
          if(side===1 && i%4===0 && h>6) beam(s-.16,s+.16,0,2*hw-.5,h,.32,steel);
        }
      }
    }
  }
}
