// Übersetzt die Blender-Modelle (public/models/flutwerk.glb) in das Unity-Paket Assets/Game/Resources/Delta.bytes.
// Start im Projektordner:  node CityBuilder/Tools/modelle.mjs
// Aufbau je Modell: Name, Eckenzahl, Hülle, höchster Punkt, Ecken zu 28 Byte (Ort f32x3, Normale s8x4, Farbe u8x4, UV f32x2), Indizes.
// Farbe ist wurzelkodiert, ihr Alpha trägt die Oberflächenart (Skin·16). x ist für Unity gespiegelt.
import fs from 'node:fs';
import {gzipSync} from 'node:zlib';
import {fileURLToPath} from 'node:url';
import path from 'node:path';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'../..');
const file=fs.readFileSync(path.join(root,'public/models/flutwerk.glb')),len=file.readUInt32LE(12);
const gltf=JSON.parse(file.subarray(20,20+len)),bin=file.subarray(28+len);
const TYPES={5120:[1,'readInt8',127],5121:[1,'readUInt8',255],5122:[2,'readInt16LE',32767],5123:[2,'readUInt16LE',65535],5125:[4,'readUInt32LE',1],5126:[4,'readFloatLE',1]};
function read(i){
  const a=gltf.accessors[i],v=gltf.bufferViews[a.bufferView],n={SCALAR:1,VEC2:2,VEC3:3,VEC4:4}[a.type],[size,fn,max]=TYPES[a.componentType];
  const at=(v.byteOffset??0)+(a.byteOffset??0),stride=v.byteStride??size*n,out=new Float64Array(a.count*n);
  for(let k=0;k<a.count;k++)for(let c=0;c<n;c++)out[k*n+c]=bin[fn](at+k*stride+c*size)/(a.normalized?max:1);
  return {n,count:a.count,d:out};
}
const models=new Map();
for(const node of gltf.nodes){
  if(node.mesh===undefined)continue;
  const m={v:[],ix:[]};models.set(node.name,m);
  for(const p of gltf.meshes[node.mesh].primitives){
    const P=read(p.attributes.POSITION),N=read(p.attributes.NORMAL),C=p.attributes.COLOR_0===undefined?null:read(p.attributes.COLOR_0),T=p.attributes.TEXCOORD_0===undefined?null:read(p.attributes.TEXCOORD_0),I=read(p.indices).d;
    const skin=Number(/^s(\d+)/.exec(gltf.materials[p.material].name)?.[1]??0),base=m.v.length;
    for(let i=0;i<P.count;i++)m.v.push([P.d[i*3],P.d[i*3+1],P.d[i*3+2],N.d[i*3],N.d[i*3+1],N.d[i*3+2],...(C?[0,1,2].map(c=>C.d[i*C.n+c]):[1,1,1]),T?T.d[i*2]:0,T?1-T.d[i*2+1]:0,skin]);
    for(const q of I)m.ix.push(base+q);
  }
}
// Schilf gibt es nicht als Blender-Modell: sechs schlanke Halme.
{
  const reed={v:[],ix:[]};models.set('schilf',reed);
  const lin=h=>[1,3,5].map(i=>((parseInt(h.slice(i,i+2),16)/255+.055)/1.055)**2.4);
  for(let i=0;i<9;i++){
    const x=Math.cos(i*1.2)*.8,z=Math.sin(i*1.9)*.8,h=1.3+(i%3)*.5,c=lin(i%2?'#a9a55c':'#8c9a50');
    for(let k=0;k<4;k++){const a=k*Math.PI/2,b=a+Math.PI/2,n=a+Math.PI/4,o=reed.v.length;
      for(const [r,y,q] of [[.09,-.3,a],[.09,-.3,b],[.01,h,n]])reed.v.push([x+Math.sin(q)*r,y,z+Math.cos(q)*r,Math.sin(n),0,Math.cos(n),...c,0,0,0]);
      reed.ix.push(o,o+1,o+2);}
  }
}
const names={baum0:'tree0',baum1:'tree1',schilf:'tree2',laterne:'lamp',auto0:'car0',auto1:'car1',auto2:'car2',auto3:'car3',auto4:'car4',auto5:'car5'};
// A second detail level for distant architecture. Weld positions across UV
// and material seams for the component test only. Keep complete silhouettes,
// roof planes and facades, drop the smallest free-standing fixtures.
function distantMesh(src){
  const n=src.v.length,leader=new Int32Array(n),points=new Map();
  function find(x){while(leader[x]!==x){leader[x]=leader[leader[x]];x=leader[x];}return x;}
  for(let i=0;i<n;i++){
    const v=src.v[i],key=[0,1,2].map(j=>Math.round(v[j]*1000)).join(',');
    if(!points.has(key))points.set(key,i);
    leader[i]=points.get(key);
  }
  for(let i=0;i<src.ix.length;i+=3){
    const a=find(src.ix[i]);leader[find(src.ix[i+1])]=a;leader[find(src.ix[i+2])]=a;
  }
  const spans=new Map();
  for(let i=0;i<n;i++){
    const id=find(i),v=src.v[i];
    if(!spans.has(id))spans.set(id,[9e6,9e6,9e6,-9e6,-9e6,-9e6]);
    const b=spans.get(id);
    for(let j=0;j<3;j++){b[j]=Math.min(b[j],v[j]);b[j+3]=Math.max(b[j+3],v[j]);}
  }
  const remap=new Int32Array(n).fill(-1),v=[],ix=[];
  for(const i of src.ix){
    const b=spans.get(find(i)),a=b[3]-b[0],h=b[4]-b[1],d=b[5]-b[2];
    if(Math.max(a,d,h)<1.76&&a*h+a*d+d*h<2.8)continue;
    if(remap[i]===-1){remap[i]=v.length;v.push(src.v[i]);}
    ix.push(remap[i]);
  }
  return {v,ix};
}
let full=0,far=0;
for(const [key,model] of [...models]){
  if(!/^[RCIO][01]/.test(key))continue;
  const reduced=distantMesh(model);
  if(reduced.ix.length<36||reduced.ix.length>model.ix.length*.82)continue;
  full+=model.ix.length;far+=reduced.ix.length;
  models.set('far_'+key,reduced);
}
console.log('Gebäude in der Ferne:',full/3,'→',far/3,'Dreiecke');
import {cityKit} from './city-kit.mjs';
cityKit(models);
const out=[];const int=n=>{const b=Buffer.alloc(4);b.writeInt32LE(n);out.push(b);};
const floats=a=>out.push(Buffer.from(Float32Array.from(a).buffer));
int(0x32305746);int(models.size);let tris=0;
for(const [key,m] of models){
  // Bei Figuren und Booten heißt Skin 2 „nimmt die Farbe der Figur an" und Skin 3 „leuchtet nachts"; Pflanzen wiegen sich im Wind.
  if(/^(mensch|schirm|moewe|boot)/.test(key))for(const v of m.v)v[11]=v[11]===2?8:v[11]===3?2:0;
  if(/^(baum|schilf)/.test(key))for(const v of m.v)if(v[11]!==11)v[11]=6;
  if(!m.v.length||m.ix.length%3||m.ix.some(i=>i<0||i>=m.v.length))throw new Error('Ungültiges Mesh '+key);
  const name=names[key]??key,n=m.v.length;int(name.length);out.push(Buffer.from(name,'ascii'));int(n);
  const lo=[9e9,9e9,9e9],hi=[-9e9,-9e9,-9e9];let top=[0,-9e9,0];const b=Buffer.alloc(n*28);
  m.v.forEach((v,i)=>{
    const p=[-v[0],v[1],v[2]],o=i*28;for(let c=0;c<3;c++){lo[c]=Math.min(lo[c],p[c]);hi[c]=Math.max(hi[c],p[c]);b.writeFloatLE(p[c],o+c*4);}
    if(p[1]>top[1]+.01)top=p;
    [-v[3],v[4],v[5]].forEach((q,c)=>b.writeInt8(Math.round(Math.max(-1,Math.min(1,q))*127),o+12+c));
    for(let c=0;c<3;c++)b.writeUInt8(Math.round(Math.sqrt(Math.max(0,Math.min(1,v[6+c])))*255),o+16+c);
    b.writeUInt8(v[11]*16,o+19);b.writeFloatLE(v[9],o+20);b.writeFloatLE(v[10],o+24);
    if(!p.every(Number.isFinite))throw new Error(key+': ungültige Ecke '+i);
  });
  floats([...lo,...hi,...top]);out.push(b);int(m.ix.length);tris+=m.ix.length/3;
  const ix=new Int32Array(m.ix.length);for(let i=0;i<ix.length;i+=3){ix[i]=m.ix[i];ix[i+1]=m.ix[i+2];ix[i+2]=m.ix[i+1];}
  out.push(Buffer.from(ix.buffer));
}
const pack=gzipSync(Buffer.concat(out),{level:9});

// Jedes Haus und jeder Dienst muss dabei sein, sonst fehlt er später im Spiel.
const services=fs.readFileSync(path.join(root,'CityBuilder/Assets/Game/Resources/Services.txt'),'utf8').trim().split('\n').map(l=>l.split('|')[0]);
const need=[...services,'auto0','auto1','auto2','auto3','auto4','auto5','kombi','wiese','signal_green','signal_red','schild_west','schild_ost','schild_stadt','baum0','baum1','rotor','laterne'];for(const k of 'RCIO')for(const h of '01')for(let l=1;l<6;l++)for(let s=0;s<3;s++){need.push(k+h+l+s);if(h==='1')need.push(k+h+l+s+'w');}
for(let level=1;level<=5;level++)for(let style=3;style<6;style++)need.push('R0'+level+style);
for(const zone of 'RO')for(let level=3;level<=5;level++)for(let style=3;style<6;style++)
  for(const suffix of ['', 'w'])need.push(zone+'1'+level+style+suffix);
const miss=need.filter(k=>!models.has(k));if(miss.length)throw new Error('Modelle fehlen: '+miss);
fs.writeFileSync(path.join(root,'CityBuilder/Assets/Game/Resources/Delta.bytes'),pack);
console.log(`${models.size} Modelle, ${tris} Dreiecke, ${(pack.length/1e6).toFixed(1)} MB`);
