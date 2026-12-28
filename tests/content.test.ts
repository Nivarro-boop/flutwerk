import {it,expect} from 'vitest';
import {Shape,model,modelKey,registerModels,vehicleGeos,treeGeos,lampGeo,rotorGeo} from '../src/render/models';
import {SVC} from '../src/data/buildings';
import {City,TICKS_HOUR} from '../src/sim/city';
import {Sim} from '../src/sim/sim';
import {GLTFLoader} from 'three/addons/loaders/GLTFLoader.js';
import type {BufferGeometry} from 'three';
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {gzipSync} from 'node:zlib';

it('regelt Erzeugung nach Sonne, Wetter und Tide',()=>{
 const c=new City({seed:11,kind:'delta',sandbox:true,name:'probe',money:75000});
 const s=new Sim(c,false);c.tick=12*TICKS_HOUR;
 expect(s.generatorFactor('solar')).toBe(1);s.weather='regen';expect(s.generatorFactor('solar')).toBeLessThan(.5);
 c.tick=0;expect(s.generatorFactor('solar')).toBe(0);
 expect(s.generatorFactor('gezeiten')).toBe(1);c.tick=155;expect(s.generatorFactor('gezeiten')).toBeCloseTo(.38);
});
it('prüft Gebäudekatalog und exportiert auf Anforderung die eigenen Modelle für Unity',async()=>{
 const meshes=new Map<string,BufferGeometry>();
 const raw=readFileSync('public/models/flutwerk.glb');
 const glb=await new GLTFLoader().parseAsync(Uint8Array.from(raw).buffer,'');
 registerModels(glb.scene);
 for(const [k,d] of Object.entries(SVC)){
   const g=model({k,w:d.w,hi:false,v:0,lvl:1});meshes.set(k,g);
   expect(g.attributes.position.count,k).toBeGreaterThan(30);
 }
 for(const k of ['R','C','I','O']) for(const hi of [false,true])for(const w of [16,32])for(let lvl=1;lvl<=5;lvl++)for(let v=0;v<3;v++){
   const b={k,w,lvl,hi,v};meshes.set(modelKey(b),model(b));
 }
 treeGeos().forEach((g,i)=>meshes.set('tree'+i,g));
 vehicleGeos().forEach((g,i)=>meshes.set('car'+i,g));
 const pedestrian=new Shape().box(.8,.41,.8,0,-.055,0,'#2d7280').cyl(.32,.33,.16,0,.36,0,'#c38b63',8);
 for(const side of [-1,1])pedestrian.box(.31,.45,.48,.22*side,-.5,0,'#324150').box(.2,.37,.45,.5*side,-.07,0,'#427e91');
 meshes.set('pedestrian',pedestrian.geo());
 meshes.set('lamp',lampGeo()!);meshes.set('rotor',rotorGeo());
 const chunks:Buffer[]=[];
 function int(n:number){const b=Buffer.alloc(4);b.writeInt32LE(n);chunks.push(b);}
 int(meshes.size);
 for(const [name,g] of meshes){
   const {position:p,normal:n,color:c,fx:f}=g.attributes;
   expect([p,n,c,f].every(a=>a.count===p.count && a.array.every(Number.isFinite)),name).toBe(true);
   if(!process.env.EXPORT_UNITY)continue;
   int(name.length);chunks.push(Buffer.from(name));int(p.count);
   const attrs=new Float32Array(p.count*12);
   for(let j=0;j<p.count;j++)for(const [i,a] of [p,n,c,f].entries())attrs.set([a.getX(j),a.getY(j),a.getZ(j)],j*12+3*i);
   chunks.push(Buffer.from(attrs.buffer));
   const idx=g.index?Int32Array.from(g.index.array):Int32Array.from({length:p.count},(_,i)=>i);
   int(idx.length);chunks.push(Buffer.from(idx.buffer));
 }
 if(process.env.EXPORT_UNITY){
   const dir='CityBuilder/Assets/Game/Resources/';mkdirSync(dir,{recursive:true});
   writeFileSync(dir+'Delta.bytes',gzipSync(Buffer.concat(chunks)));
   writeFileSync(dir+'Services.txt',Object.entries(SVC).map(([k,d])=>[k,d.name,d.group,d.cost,d.upkeep,d.w,d.d,d.jobs,d.power??0,d.water??0,d.sewage??0,d.garbage??0,d.cover??'-',d.range??0,d.pollution??0,d.noise??0,d.shore?1:0,d.happy??0,d.drain??0,d.info].join('|')).join('\n'));
 }
},30000);
