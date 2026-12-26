import {it,expect} from 'vitest';
import {City} from '../src/sim/city';
import {bridgeStructure} from '../src/render/bridges';
import {curveAt} from '../src/sim/geom';
import {N,CELL,HALF} from '../src/sim/terrain';
function river(){
 const c=new City({seed:11,kind:'delta',sandbox:false,name:'probe',money:75000},false);
 for(let i=0;i<N*N;i++) c.terrain.h[i]=Math.abs(i%N*CELL-HALF)<65?-6:2;
 return c;
}
const road=(x=-170,end=170,z=0)=>({t:'road' as const,a:{x,z:0},c:{x:(x+end)/2,z},b:{x:end,z:0},type:'strasse' as const});
it.each([0,72])('Durchfahrt, Rampen und Tragwerk, Bogen %i',z=>{
 const c=river(), cmd=road(-170,170,z);
 const plan=c.planRoad(cmd.a,cmd.c,cmd.b,cmd.type);
 expect(c.exec(cmd)).toEqual({ok:true,cost:plan.cost});
 const v=[...c.curves.values()][0],ds=v.len/(v.n-1);
 expect(plan.span).toBeGreaterThan(125);
 expect(curveAt(v,v.len/2).y).toBeGreaterThan(5);
 for(let i=1;i<v.n;i++)expect(Math.abs(v.y[i]-v.y[i-1])/ds).toBeLessThan(.081);
 expect([...c.lots.values()].every(l=>Math.abs(l.x)>75)).toBe(true);
 const ys:number[]=[];
 bridgeStructure(v,6,c.terrain,(a,b,d,f)=>{for(const p of [a,b,d,f]){expect(p.every(Number.isFinite)).toBe(true);ys.push(p[1]);}});
 expect(Math.min(...ys)).toBeLessThan(-6);
 expect(Math.max(...ys)).toBeGreaterThan(12);
 expect(c.exec({t:'undo'}).ok).toBe(true); expect(c.money).toBe(75000);expect(c.edges.size).toBe(0);
});
it('Wasser-Enden und zu kurze Rampen verändern nichts',()=>{
 const c=river();
 for(const cmd of [road(-160,0),road(0,160),road(-85,85)])expect(c.exec(cmd).ok).toBe(false);
 expect(c.nodes.size).toBe(0);expect(c.money).toBe(75000);
});
it('Kreuzung auf dem Überbau wird vollständig zurückgerollt',()=>{
 const c=river();expect(c.exec(road()).ok).toBe(true);
 const before=[...c.edges.values()],money=c.money;
 const result=c.exec({...road(),a:{x:-170,z:-110},b:{x:170,z:110}});
 expect(result.ok).toBe(false);expect(c.money).toBe(money);expect([...c.edges.values()]).toEqual(before);expect(c.nodes.size).toBe(2);
});
it('Schnellstraßen verlieren die alten Grundstücke bis zum Undo',()=>{
 const c=river();c.opt.sandbox=true;c.exec(road(-340,-160));
 const count=c.lots.size;expect(count).toBeGreaterThan(0);
 expect(c.exec({t:'upgrade',edge:[...c.edges.keys()][0],type:'schnell'}).ok).toBe(true);
 expect(c.lots.size).toBe(0);c.undo();expect(c.lots.size).toBe(count);
});
