import { bridgeStructure } from './bridges';
// Zeichnet Straßen, Grundstücke, Gebäude, Bäume, Fahrzeuge und Vorschau.
import * as THREE from 'three';
import { ROADS, type RoadType } from '../data/roads';
import { DISTRICTS, SVC, ZONES } from '../data/buildings';
import { City, DN, type Building, type Options } from '../sim/city';
import { STRIDE } from '../sim/traffic';
import { HALF, fbm } from '../sim/terrain';
import { clamp, curveAt, hash1, hitsRoad, nodeY, rng, sampleCurve, type Curve, type P, type Rect } from '../sim/geom';
import { model, modelKey, rotorGeo, treeGeos, vehicleGeos } from './models';
import { U } from '../world/env';

export const ramp = (v: number, o = new THREE.Color()) => { v = clamp(v, 0, 1); return v < 0.5 ? o.set('#2f8f6a').lerp(new THREE.Color('#e8c04a'), v * 2) : o.set('#e8c04a').lerp(new THREE.Color('#d3412b'), v * 2 - 1); };

export function cityMaterial() {
  const m = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.82 });
  m.onBeforeCompile = s => {
    s.uniforms.uNight = U.night; s.vertexShader = 'attribute vec3 fx; varying vec3 vFx; varying float vSeed;\n' + s.vertexShader.replace('#include <begin_vertex>', `#include <begin_vertex>
      vFx=fx; vSeed=0.;
      #ifdef USE_INSTANCING
      vSeed=fract(sin(dot(instanceMatrix[3].xz,vec2(12.9898,78.233)))*43758.5453);
      #endif`);
    s.fragmentShader = 'uniform float uNight; varying vec3 vFx; varying float vSeed; float hh(vec2 p){return fract(sin(dot(p,vec2(41.3,289.1))+vSeed*97.)*43758.5453);}\n' + s.fragmentShader.replace('#include <color_fragment>', `#include <color_fragment>
      float lit=0., glass=0.; vec3 lamp=vec3(1.,.74,.42);
      if(vFx.z>.5&&vFx.z<1.5){ vec2 c=vec2(2.6,3.1), p=vFx.xy/c, i=floor(p), f=fract(p); float a=smoothstep(.22,.25,f.x)*smoothstep(.78,.75,f.x)*smoothstep(.28,.31,f.y)*smoothstep(.8,.77,f.y); diffuseColor.rgb=mix(diffuseColor.rgb*(1.-.12*step(.94,f.y)),vec3(.16,.24,.29),a); glass=a; lit=a*step(.52,hh(i))*1.1; if(hh(i+9.)>.7) lamp=vec3(1.,.86,.62); }
      else if(vFx.z>1.5&&vFx.z<2.5){ lit=1.25; lamp=diffuseColor.rgb*1.25; }
      else if(vFx.z>2.5&&vFx.z<3.5){ vec2 p=vec2(vFx.x/3.2,vFx.y/3.6), f=fract(p); float a=smoothstep(.06,.08,f.x)*smoothstep(.94,.92,f.x)*smoothstep(.1,.12,f.y)*smoothstep(.72,.7,f.y); diffuseColor.rgb=mix(diffuseColor.rgb,vec3(.22,.33,.37),a); glass=a; lit=a*.95; }
      else if(vFx.z>3.5){ vec2 p=vFx.xy/vec2(1.7,3.5), i=floor(p), f=fract(p); float a=smoothstep(.05,.09,f.x)*smoothstep(.95,.91,f.x)*smoothstep(.12,.15,f.y); diffuseColor.rgb=mix(vec3(.82,.82,.77),diffuseColor.rgb*(.62+.2*hh(i)),a); glass=a; lit=a*step(.58,hh(floor(p*vec2(.5,1.))))*.8; }`)
      .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor=mix(roughnessFactor,.18,glass);').replace('#include <emissivemap_fragment>', '#include <emissivemap_fragment>\ntotalEmissiveRadiance+=lamp*lit*smoothstep(.25,.8,uNight+hh(vec2(3.,7.))*.12);');
  }; return m;
}

interface Pool { mesh: THREE.InstancedMesh; ids: number[] }
export class CityView {
  mirror!: City; group = new THREE.Group(); mat = cityMaterial(); private pools = new Map<string, Pool>(); private rotors: THREE.InstancedMesh | null = null; private born = new Map<number, number>(); private seen = new Set<number>(); private first = true; private clock = 0;
  private road: THREE.Mesh | null = null; private roadMat: THREE.MeshStandardMaterial; private lotMesh: THREE.Mesh | null = null; private lamps: THREE.Points | null = null; private trees: THREE.InstancedMesh[] = []; private spots: { x: number; y: number; z: number; s: number; r: number; k: number }[] = [];
  private vm: THREE.InstancedMesh[] = []; private prev = new Map<number, Float32Array>(); private cur: Float32Array = new Float32Array(0); private curT = 0; private gap = 0.1; private shown = new Map<number, number[]>(); private fires: THREE.Points; private smoke: { x: number; y: number; z: number }[] = [];
  view = 'aus'; private tint = new Map<number, number>(); private edgeTint: Map<number, number> | null = null; showLots = false; private overTex = new THREE.DataTexture(new Uint8Array(DN * DN * 4), DN, DN); ghost = new THREE.Group(); lineGroup = new THREE.Group(); selected = 0; private ring: THREE.Mesh;
  constructor(scene: THREE.Scene) {
    scene.add(this.group, this.ghost, this.lineGroup); this.overTex.magFilter = THREE.LinearFilter; U.overlay.value = this.overTex;
    this.roadMat = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.92, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -1 });
    this.roadMat.onBeforeCompile = s => { s.uniforms.wetness = U.wetness; s.vertexShader = 'attribute vec4 rd; varying vec4 vR; varying float vJ; attribute float jn;\n' + s.vertexShader.replace('#include <begin_vertex>', '#include <begin_vertex>\nvR=rd; vJ=jn;'); s.fragmentShader = `varying vec4 vR; varying float vJ; uniform float wetness;\n` + s.fragmentShader.replace('#include <color_fragment>', `#include <color_fragment>
      if(vR.w>.5){ float hw=vR.z, x=vR.x*hw, ax=abs(x), v=vR.y; float t=vR.w; vec3 as=diffuseColor.rgb; float walk=t<1.5?1.:t<2.5?2.:t<3.5?2.2:t<4.5?.8:1.2; float ed=hw-walk; vec3 c=as; vec3 paint=vec3(.86,.84,.76);
        if(ax>ed){ c=t>4.5?vec3(.45,.55,.3):t>3.5?vec3(.42,.42,.4):vec3(.66,.63,.57)*(.94+.06*step(.06,fract(v/1.5))); c*=mix(.62,1.,smoothstep(ed,ed+.25,ax)); }
        else { float far=step(3.,vJ); if(t>1.5&&t<2.5&&ax<.09) c=mix(c,paint,step(.45,fract(v/7.))*far); if(t>2.5&&t<4.5){ if(abs(ax-.35)<.09) c=paint; if(ax<.26&&t>3.5) c=vec3(.5,.55,.4); if(abs(ax-4.05)<.08) c=mix(c,paint,step(.5,fract(v/8.))*far); } if(abs(ax-ed+.28)<.07&&t>1.5) c=mix(c,paint,.7);
          if(t>1.5&&t<3.5&&vJ<2.8&&vJ>.5) c=mix(c,paint,step(.5,fract(x/1.1))*.9); if(vJ<0.) c=as; }
        diffuseColor.rgb=c*(1.-wetness*.3); }`).replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor=mix(roughnessFactor,.3,wetness);'); };
    vehicleGeos().forEach(g => { const m = new THREE.InstancedMesh(g, this.mat, 2200); m.count = 0; m.castShadow = true; m.frustumCulled = false; m.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(2200 * 3).fill(1), 3); this.vm.push(m); this.group.add(m); });
    const fg = new THREE.BufferGeometry(); fg.setAttribute('position', new THREE.BufferAttribute(new Float32Array(600 * 3), 3)); fg.setAttribute('aS', new THREE.BufferAttribute(new Float32Array(600 * 2), 2)); this.fires = new THREE.Points(fg, new THREE.ShaderMaterial({ transparent: true, depthWrite: false, vertexShader: 'attribute vec2 aS; varying vec2 v; void main(){ v=aS; vec4 m=modelViewMatrix*vec4(position,1.); gl_PointSize=aS.x*900./-m.z; gl_Position=projectionMatrix*m; }', fragmentShader: 'varying vec2 v; void main(){ float d=length(gl_PointCoord-.5)*2.; if(d>1.) discard; vec3 c=v.y<.35?mix(vec3(1.,.85,.4),vec3(1.,.35,.08),v.y/.35):vec3(.32,.31,.3); gl_FragColor=vec4(c,(1.-d)*(v.y<.35?.9:.55*(1.-v.y))); }' })); this.fires.frustumCulled = false; this.group.add(this.fires);
    this.ring = new THREE.Mesh(new THREE.RingGeometry(0.94, 1, 48).rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial({ color: '#f0562f', depthTest: false, transparent: true })); this.ring.visible = false; this.ring.renderOrder = 9; this.group.add(this.ring);
  }
  reset(opt: Options) {
    this.mirror = new City(opt, false); this.first = true; this.seen.clear(); this.born.clear(); this.prev.clear(); this.shown.clear(); this.cur = new Float32Array(0); this.selected = 0; for (const p of this.pools.values()) p.mesh.count = 0; this.clearGhost(); this.lineGroup.clear();
    this.trees.forEach(t => { this.group.remove(t); t.dispose(); }); this.spots = []; const r = rng(opt.seed + 5), T = this.mirror.terrain;
    for (let i = 0; i < 26000 && this.spots.length < 11000; i++) { const x = r.next() * 2040 - 1020, z = r.next() * 2040 - 1020, h = T.height(x, z), n = fbm(opt.seed + 40, x / 130, z / 130, 3); if (h > 0.35 && h < 1.5 && r.next() < 0.45) this.spots.push({ x, y: h, z, s: 0.8 + r.next() * 0.9, r: r.next() * 6, k: 2 }); else if (h > 1.5 && n > 0.46 + r.next() * 0.16) this.spots.push({ x, y: h, z, s: 0.9 + r.next() * 1.1, r: r.next() * 6, k: h > 9 || n > 0.64 ? 0 : 1 }); }
    this.trees = treeGeos().map((g, k) => { const m = new THREE.InstancedMesh(g, this.mat, Math.max(1, this.spots.filter(s => s.k === k).length)); m.castShadow = k < 2; m.receiveShadow = true; m.frustumCulled = false; this.group.add(m); return m; });
  }
  sync(q: { nodes?: any[]; edges?: any[]; lots?: any[]; buildings?: Building[]; district?: any[] }) {
    const c = this.mirror as any;
    if (q.nodes && q.edges) { c.nodes = new Map(q.nodes.map(n => [n.id, n])); c.edges = new Map(); c.curves = new Map(); c.eGrid = new (c.eGrid.constructor)(); for (const e of q.edges) { c.edges.set(e.id, e); c.indexEdge(e); } c.topology(); this.buildRoads(); }
    if (q.lots) { c.lots = new Map(q.lots.map(l => [l.id, l])); c.lotGrid = new (c.lotGrid.constructor)(); for (const l of q.lots) c.lotGrid.add(l.id, l.x, l.z, 15); }
    if (q.buildings) { c.buildings = new Map(); c.bGrid = new (c.bGrid.constructor)(); for (const b of q.buildings) { c.buildings.set(b.id, b); c.bGrid.add(b.id, b.x, b.z, Math.hypot(b.w, b.d) / 2); } this.buildHouses(); }
    if (q.district) c.district = q.district;
    if (q.lots || q.buildings || q.district) this.buildLots(); if (q.nodes || q.buildings) this.plantTrees();
  }
  private roadGeo(list: { cv: Curve; type: RoadType; a: number; b: number; tint?: number }[], nodes: { x: number; z: number; y: number; r: number; round: boolean; type: RoadType }[]) {
    const p: number[] = [], n: number[] = [], c: number[] = [], rd: number[] = [], jn: number[] = [], col = new THREE.Color(), T = this.mirror.terrain, ti: Record<RoadType, number> = { weg: 1, strasse: 2, allee: 3, schnell: 4, deich: 5 };
    const V = (x: number, y: number, z: number, nx: number, ny: number, nz: number, a: number, b: number, h: number, t: number, j: number) => { p.push(x, y, z); n.push(nx, ny, nz); c.push(col.r, col.g, col.b); rd.push(a, b, h, t); jn.push(j); };
    for (const e of list) {
      const cv = e.cv, hw = ROADS[e.type].w / 2, st = cv.len / (cv.n - 1), dk = !!ROADS[e.type].dike; const S = Array.from({ length: cv.n }, (_, i) => { const q = curveAt(cv, i * st); return { x: cv.x[i], y: cv.y[i], z: cv.z[i], nx: -q.dz, nz: q.dx, s: i * st }; });
      for (let i = 0; i + 1 < cv.n; i++) {
        const A = S[i], B = S[i + 1], j = (s: number) => Math.min(e.a ? s - e.a : 99, e.b ? cv.len - s - e.b : 99); if (e.tint === undefined) col.set(e.type === 'weg' ? '#7b7468' : e.type === 'deich' ? '#8a8172' : '#4d5254'); else ramp(e.tint, col); const t = e.tint === undefined ? ti[e.type] : 0;
        const q = (o: typeof A, s: number) => V(o.x + o.nx * hw * s, o.y, o.z + o.nz * hw * s, 0, 1, 0, s, o.s, hw, t, j(o.s)); q(A, -1); q(A, 1); q(B, 1); q(A, -1); q(B, 1); q(B, -1);
        if (cv.spans.some(span => i >= span.start && i < span.end)) continue;
        for (const s of [-1, 1]) { // Böschung, Brückenkante oder Deichflanke
          const w = (o: typeof A) => { const ox = o.x + o.nx * hw * s, oz = o.z + o.nz * hw * s, g = T.height(ox, oz), br = false, out = dk ? Math.max(0, o.y - g) * 1.5 + 1 : 0.5, yb = br ? o.y - 1.1 : g - 1; return [ox, o.y, oz, ox + (br ? 0 : o.nx * out * s), yb, oz + (br ? 0 : o.nz * out * s)]; }, a = w(A), b = w(B); col.set(dk ? '#7f9a5a' : a[1] - a[4] > 1 && a[0] === a[3] ? '#cfc8b8' : '#8a8272'); const sg = s, N = [A.nx * sg * 0.8, 0.6, A.nz * sg * 0.8];
          for (const [x, y, z] of [[a[0], a[1], a[2]], [a[3], a[4], a[5]], [b[3], b[4], b[5]], [a[0], a[1], a[2]], [b[3], b[4], b[5]], [b[0], b[1], b[2]]]) V(x, y, z, N[0], N[1], N[2], 0, 0, 1, 0, 9);
        }
      }
      bridgeStructure(cv,hw,T,(a,b,d,f,color)=>{
        col.set(color);
        const u=new THREE.Vector3().fromArray(f).sub(new THREE.Vector3().fromArray(a));
        const v=new THREE.Vector3().fromArray(b).sub(new THREE.Vector3().fromArray(a));
        const normal=u.cross(v).normalize();
        for(const [x,y,z] of [a,f,d,a,d,b]) V(x,y,z,normal.x,normal.y,normal.z,0,0,1,0,9);
      });
    }
    for (const o of nodes) { const disc = (r: number, y: number, k: string) => { col.set(k); for (let i = 0; i < 20; i++) { const a = (i / 20) * 6.2832, b = ((i + 1) / 20) * 6.2832; for (const [x, z] of [[o.x, o.z], [o.x + Math.cos(b) * r, o.z + Math.sin(b) * r], [o.x + Math.cos(a) * r, o.z + Math.sin(a) * r]]) V(x, y, z, 0, 1, 0, 0, 0, 1, 0, 9); } }; const as = o.type === 'weg' ? '#7b7468' : o.type === 'deich' ? '#8a8172' : '#4d5254'; if (o.round) { disc(o.r + 1.4, o.y + 0.03, '#a8a192'); disc(o.r, o.y + 0.05, as); disc(o.r - 8, o.y + 0.22, '#d8d0bd'); disc(o.r - 8.7, o.y + 0.3, '#7da45a'); } else disc(o.r, o.y + 0.045, as); }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(n, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(c, 3)); g.setAttribute('rd', new THREE.Float32BufferAttribute(rd, 4)); g.setAttribute('jn', new THREE.Float32BufferAttribute(jn, 1)); return g;
  }
  private buildRoads() {
    const c = this.mirror, walk: Record<RoadType, number> = { weg: 1, strasse: 2, allee: 2.2, schnell: 0.8, deich: 1.2 }; if (this.road) { this.group.remove(this.road); this.road.geometry.dispose(); }
    const list = [...c.edges.values()].map(e => ({ cv: c.curves.get(e.id)!, type: e.type, a: (c.deg.get(e.a) ?? 0) > 2 ? c.nodeR.get(e.a)! : 0, b: (c.deg.get(e.b) ?? 0) > 2 ? c.nodeR.get(e.b)! : 0, tint: this.edgeTint ? this.edgeTint.get(e.id) ?? 0 : undefined }));
    const nodes = [...c.nodes.values()].map(n => { const es = (c.adj.get(n.id) ?? []).map(e => c.edges.get(e)!), w = es.reduce((a, e) => (ROADS[e.type].w > ROADS[a.type].w ? e : a), es[0]); return w && { x: n.x, z: n.z, y: nodeY(c.terrain, n.x, n.z), type: w.type, round: c.ctrlOf(n.id) === 'round', r: c.ctrlOf(n.id) === 'round' ? c.nodeR.get(n.id)! : ROADS[w.type].w / 2 - walk[w.type] + (es.length > 2 ? 0.7 : 0) }; }).filter(Boolean) as any[];
    this.road = new THREE.Mesh(this.roadGeo(list, nodes), this.roadMat); this.road.castShadow = this.road.receiveShadow = true; this.group.add(this.road);
    const lp: number[] = []; for (const e of c.edges.values()) { const cv = c.curves.get(e.id)!, hw = ROADS[e.type].w / 2; for (let s = 14, k = 0; s < cv.len - 8; s += 30, k++) { if (cv.spans.some(k => s >= k.start * cv.len / (cv.n-1) && s <= k.end * cv.len / (cv.n-1))) continue; const q = curveAt(cv, s), sd = k % 2 ? 1 : -1; lp.push(q.x - q.dz * hw * sd, q.y + 5, q.z + q.dx * hw * sd); } }
    if (this.lamps) { this.group.remove(this.lamps); this.lamps.geometry.dispose(); } const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(lp, 3)); this.lamps = new THREE.Points(g, new THREE.ShaderMaterial({ uniforms: { night: U.night }, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, vertexShader: 'void main(){ vec4 m=modelViewMatrix*vec4(position,1.); gl_PointSize=clamp(9500./-m.z,3.,90.); gl_Position=projectionMatrix*m; }', fragmentShader: 'uniform float night; void main(){ float d=length(gl_PointCoord-.5)*2.; if(d>1.||night<.1) discard; gl_FragColor=vec4(vec3(1.,.72,.38)*(pow(1.-d,3.)*.75+smoothstep(.16,.05,d)),night); }' })); this.lamps.frustumCulled = false; this.group.add(this.lamps);
  }
  private quadsOnGround(rects: { r: Rect; color: string }[], opacity: number) {
    const p: number[] = [], c: number[] = [], col = new THREE.Color(), T = this.mirror.terrain;
    for (const { r, color } of rects) { col.set(color); const s = Math.sin(r.rot), k = Math.cos(r.rot), nx = Math.ceil(r.w / 6), nz = Math.ceil(r.d / 6), P = (i: number, j: number) => { const lx = (i / nx - 0.5) * (r.w - 1), lz = (j / nz - 0.5) * (r.d - 1), x = r.x + lx * k + lz * s, z = r.z - lx * s + lz * k; return [x, T.height(x, z) + 0.35, z]; }; for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) for (const [a, b] of [[0, 0], [0, 1], [1, 1], [0, 0], [1, 1], [1, 0]]) { p.push(...P(i + a, j + b)); c.push(col.r, col.g, col.b); } }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(c, 3)); return new THREE.Mesh(g, new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }));
  }
  buildLots() {
    if (this.lotMesh) { this.group.remove(this.lotMesh); this.lotMesh.geometry.dispose(); this.lotMesh = null; } const L = [...this.mirror.lots.values()].filter(l => !l.b && (this.showLots || l.zone));
    if (L.length) { this.lotMesh = this.quadsOnGround(L.map(l => ({ r: l, color: l.zone ? (l.hi ? '#' + new THREE.Color(ZONES[l.zone].color).multiplyScalar(0.62).getHexString() : ZONES[l.zone].color) : '#f4eee0' })), this.showLots ? 0.55 : 0.28); this.group.add(this.lotMesh); }
  }
  private plantTrees() {
    const c = this.mirror, m = new THREE.Matrix4(), q = new THREE.Quaternion(), up = new THREE.Vector3(0, 1, 0), cnt = [0, 0, 0];
    for (const t of this.spots) { let hit = false; for (const id of c.bGrid.near(t.x, t.z, 2)) { const b = c.buildings.get(id)!, s = Math.sin(b.rot), k = Math.cos(b.rot), dx = t.x - b.x, dz = t.z - b.z; if (Math.abs(dx * k - dz * s) < b.w / 2 + 1 && Math.abs(dx * s + dz * k) < b.d / 2 + 1) { hit = true; break; } } if (!hit) for (const id of c.eGrid.near(t.x, t.z, 2)) if (hitsRoad({ x: t.x, z: t.z, rot: 0, w: 2.5, d: 2.5 }, c.curves.get(id)!, ROADS[c.edges.get(id)!.type].w / 2 + (ROADS[c.edges.get(id)!.type].dike ? 5 : 1.5))) { hit = true; break; } if (hit) continue;
      m.compose(new THREE.Vector3(t.x, t.y, t.z), q.setFromAxisAngle(up, t.r), new THREE.Vector3(t.s, t.s, t.s)); this.trees[t.k].setMatrixAt(cnt[t.k]++, m); }
    this.trees.forEach((t, k) => { t.count = cnt[k]; t.instanceMatrix.needsUpdate = true; });
  }
  private colorOf(b: Building, o: THREE.Color) {
    if (this.view === 'glueck' || this.view === 'strom') { const v = this.tint.get(b.id); return v === undefined ? o.set('#6d7470') : ramp(1 - v, o); } if (this.view !== 'aus') return o.set('#8b918d'); if (b.dead) return o.set('#6f6a62'); if (b.dmg > 40) return o.set('#a39a8c');
    if (!SVC[b.k]) { const d = this.mirror.district[clamp(Math.floor((b.z + HALF) / 32), 0, 63) * 64 + clamp(Math.floor((b.x + HALF) / 32), 0, 63)]; o.setHSL(hash1(b.id) * 0.12 + 0.04, 0.18, 0.9 + hash1(b.id + 7) * 0.08); if (d) o.lerp(new THREE.Color(DISTRICTS[d].color), 0.22); return o; } return o.set('#ffffff');
  }
  buildHouses() {
    const by = new Map<string, Building[]>(), wind: Building[] = []; this.smoke = []; for (const b of this.mirror.buildings.values()) { const k = modelKey(b); let a = by.get(k); if (!a) by.set(k, (a = [])); a.push(b); if (b.k === 'wind') wind.push(b); if (b.fire) this.smoke.push({ x: b.x, y: b.y + 5, z: b.z }); if (!this.seen.has(b.id)) { this.seen.add(b.id); if (!this.first) this.born.set(b.id, this.clock); } } this.first = false; const col = new THREE.Color();
    for (const [k, p] of this.pools) if (!by.has(k)) { p.mesh.count = 0; p.ids = []; }
    for (const [k, a] of by) { let p = this.pools.get(k); if (!p || p.mesh.instanceMatrix.count < a.length) { if (p) { this.group.remove(p.mesh); p.mesh.dispose(); } const m = new THREE.InstancedMesh(model(a[0]), this.mat, Math.ceil(a.length * 1.6) + 4); m.castShadow = m.receiveShadow = true; m.userData.pick = true; this.group.add(m); this.pools.set(k, (p = { mesh: m, ids: [] })); } p.ids = a.map(b => b.id); a.forEach((b, i) => { p!.mesh.setMatrixAt(i, this.matrix(b)); p!.mesh.setColorAt(i, this.colorOf(b, col)); }); p.mesh.count = a.length; p.mesh.instanceMatrix.needsUpdate = true; if (p.mesh.instanceColor) p.mesh.instanceColor.needsUpdate = true; p.mesh.computeBoundingSphere(); }
    if (this.rotors) { this.group.remove(this.rotors); this.rotors.dispose(); this.rotors = null; } if (wind.length) { this.rotors = new THREE.InstancedMesh(rotorGeo(), this.mat, wind.length); this.rotors.castShadow = true; this.rotors.userData.b = wind; this.rotors.frustumCulled = false; this.group.add(this.rotors); }
  }
  private M = new THREE.Matrix4(); private Q = new THREE.Quaternion(); private E = new THREE.Euler(); private S = new THREE.Vector3(); private V = new THREE.Vector3();
  private matrix(b: Building) { const t = this.born.get(b.id); let s = 1; if (t !== undefined) { const a = (this.clock - t) / 0.9; if (a >= 1) this.born.delete(b.id); else s = Math.max(0.02, 1 - Math.pow(1 - a, 3) + Math.sin(a * 9) * 0.06 * (1 - a)); } return this.M.compose(this.V.set(b.x, b.y, b.z), this.Q.setFromEuler(this.E.set(0, b.rot, 0)), this.S.set(1, s, 1)); }
  setCars(p: Float32Array) { this.prev.clear(); for (const [id, a] of this.shown) this.prev.set(id, Float32Array.from(a)); this.cur = p; this.gap = clamp(this.curT, 0.06, 0.3) * 0.5 + this.gap * 0.5; this.curT = 0; }
  update(dt: number, lines: { id: number; color: string }[], paused: boolean) {
    this.clock += dt; this.curT += dt; const col = new THREE.Color(), n = this.vm.map(() => 0), f = Math.min(1, this.curT / this.gap), next = new Map<number, number[]>(); void paused;
    for (let i = 0; i < this.cur.length; i += STRIDE) {
      const id = this.cur[i], k = this.cur[i + 1], o = this.prev.get(id); let x = this.cur[i + 2], y = this.cur[i + 3], z = this.cur[i + 4], dx = this.cur[i + 5], dz = this.cur[i + 6]; if (o && Math.abs(o[0] - x) + Math.abs(o[2] - z) < 60) { x = o[0] + (x - o[0]) * f; y = o[1] + (y - o[1]) * f; z = o[2] + (z - o[2]) * f; dx = o[3] + (dx - o[3]) * f; dz = o[4] + (dz - o[4]) * f; } next.set(id, [x, y, z, dx, dz]); if (n[k] >= 2200) continue;
      this.M.compose(this.V.set(x, y + 0.05, z), this.Q.setFromEuler(this.E.set(0, Math.atan2(dx, dz), 0)), this.S.set(1, 1, 1)); this.vm[k].setMatrixAt(n[k], this.M); const pal = ['#d9562f', '#2f8f83', '#f1ede4', '#3d6f9e', '#e0a82e', '#5b6670', '#8f9ea1', '#b9a27f', '#274653']; col.set(k === 4 ? '#ffffff' : k === 2 ? '#e8a13c' : k === 3 ? '#e4572e' : k === 5 ? '#2e86ab' : pal[Math.floor(hash1(id) * pal.length)]); this.vm[k].setColorAt(n[k], col); n[k]++;
    } this.shown = next; void lines;
    this.vm.forEach((m, k) => { m.count = n[k]; m.instanceMatrix.needsUpdate = true; m.instanceColor!.needsUpdate = true; });
    if (this.born.size) for (const p of this.pools.values()) { let ch = false; p.ids.forEach((id, i) => { if (this.born.has(id)) { const b = this.mirror.buildings.get(id); if (b) { p.mesh.setMatrixAt(i, this.matrix(b)); ch = true; } } }); if (ch) p.mesh.instanceMatrix.needsUpdate = true; }
    if (this.rotors) { (this.rotors.userData.b as Building[]).forEach((b, i) => { this.M.compose(this.V.set(b.x + Math.sin(b.rot) * 2.3, b.y + 26.3, b.z + Math.cos(b.rot) * 2.3), this.Q.setFromEuler(this.E.set(0, b.rot, this.clock * 1.4 + b.id, 'YXZ')), this.S.set(1, 1, 1)); this.rotors!.setMatrixAt(i, this.M); }); this.rotors.instanceMatrix.needsUpdate = true; }
    const P = this.fires.geometry.attributes.position as THREE.BufferAttribute, A = this.fires.geometry.attributes.aS as THREE.BufferAttribute; let k = 0; for (const s of this.smoke) for (let i = 0; i < 22 && k < 600; i++, k++) { const t = (this.clock * 0.35 + hash1(i * 31)) % 1; P.setXYZ(k, s.x + (hash1(i) - 0.5) * 9 + t * 6, s.y + t * 26, s.z + (hash1(i + 50) - 0.5) * 9); A.setXY(k, 3 + t * 9, t); } this.fires.geometry.setDrawRange(0, k); P.needsUpdate = A.needsUpdate = true;
    const b = this.mirror?.buildings.get(this.selected); this.ring.visible = !!b; if (b) { const r = Math.hypot(b.w, b.d) / 2 + 2 + Math.sin(this.clock * 3) * 0.4; this.ring.position.set(b.x, b.y + 0.6, b.z); this.ring.scale.setScalar(r); }
  }
  setView(q: { v: string; grid?: Float32Array; edges?: [number, number][]; buildings?: [number, number][] }) {
    const old = this.view; this.view = q.v; U.flood.value = q.v === 'flut' ? 1 : 0; U.overlayOn.value = q.grid ? 1 : 0; const had = !!this.edgeTint; this.edgeTint = q.edges ? new Map(q.edges) : null; if (this.edgeTint || had) this.buildRoads();
    if (q.grid) { const d = this.overTex.image.data as Uint8Array, c = new THREE.Color(); q.grid.forEach((v, i) => { ramp(q.v === 'wert' ? 1 - v : v, c).convertLinearToSRGB(); d.set([c.r * 255, c.g * 255, c.b * 255, 190], i * 4); }); this.overTex.colorSpace = THREE.SRGBColorSpace; this.overTex.needsUpdate = true; }
    this.tint = new Map(q.buildings ?? []); if (old !== q.v || q.buildings) this.buildHouses();
  }
  showDistricts(on: boolean) { if (this.view !== 'aus') return; U.overlayOn.value = on ? 1 : 0; if (!on) return; const d = this.overTex.image.data as Uint8Array, c = new THREE.Color(); this.mirror.district.forEach((v, i) => { if (v) { c.set(DISTRICTS[v].color).convertLinearToSRGB(); d.set([c.r * 255, c.g * 255, c.b * 255, 170], i * 4); } else d.set([0, 0, 0, 0], i * 4); }); this.overTex.colorSpace = THREE.SRGBColorSpace; this.overTex.needsUpdate = true; }

  // ── Vorschau ────────────────────────────────────────────────────
  clearGhost() { for (const o of [...this.ghost.children]) { this.ghost.remove(o); const m = o as THREE.Mesh; if (!m.userData.shared) m.geometry?.dispose(); (m.material as THREE.Material)?.dispose?.(); } }
  ghostRoad(a: P, c: P, b: P, type: RoadType, ok: boolean, cv = sampleCurve(this.mirror.terrain, a, c, b, type)) { const g = this.roadGeo([{ cv, type, a: 0, b: 0 }], []), m = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ color: ok ? '#7fe0c8' : '#ff6a4a', transparent: true, opacity: 0.72, side: THREE.DoubleSide, depthTest: false })); m.renderOrder = 8; this.ghost.add(m); }
  ghostDot(x: number, z: number, r: number, color: string, y?: number) { const m = new THREE.Mesh(new THREE.RingGeometry(r * 0.72, r, 32).rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.9, depthTest: false })); m.position.set(x, y ?? Math.max(nodeY(this.mirror.terrain, x, z), this.mirror.terrain.height(x, z)) + 0.6, z); m.renderOrder = 9; this.ghost.add(m); }
  ghostBrush(x: number, z: number, r: number, color: string) { const p: number[] = [], T = this.mirror.terrain, y = (a: number, q: number) => { const X = x + Math.cos(a) * q, Z = z + Math.sin(a) * q; p.push(X, Math.max(T.height(X, Z), U.level.value) + 0.7, Z); }; for (let i = 0; i < 64; i++) { const a = (i / 64) * 6.2832, b = ((i + 1) / 64) * 6.2832; y(a, r); y(b, r - 1); y(a, r - 1); y(a, r); y(b, r); y(b, r - 1); } const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); const m = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ color, side: THREE.DoubleSide, transparent: true, depthTest: false })); m.renderOrder = 9; this.ghost.add(m); }
  ghostBuilding(key: string, r: Rect, ok: boolean, range = 0) { const m = new THREE.Mesh(model({ k: key, hi: false, lvl: 1, v: 0, w: r.w }), new THREE.MeshBasicMaterial({ color: ok ? '#8ff0d4' : '#ff6a4a', transparent: true, opacity: 0.6 })); m.userData.shared = true; m.position.set(r.x, this.mirror.baseY(r), r.z); m.rotation.y = r.rot; this.ghost.add(m); if (range) this.ghostBrush(r.x, r.z, range * 0.75, '#f7d774'); }
  ghostEdge(id: number, color: string) { const e = this.mirror.edges.get(id), cv = this.mirror.curves.get(id); if (!e || !cv) return; const m = new THREE.Mesh(this.roadGeo([{ cv, type: e.type, a: 0, b: 0 }], []), new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.6, side: THREE.DoubleSide, depthTest: false })); m.renderOrder = 8; this.ghost.add(m); }
  drawLines(lines: { color: string; stops: { x: number; z: number }[] }[]) { for (const o of [...this.lineGroup.children] as THREE.Mesh[]) { this.lineGroup.remove(o); o.geometry.dispose(); } const T = this.mirror.terrain; lines.forEach((l, k) => { const p = [...l.stops, l.stops[0]].filter(Boolean).map(s => new THREE.Vector3(s.x, Math.max(T.height(s.x, s.z), 0) + 9 + k * 0.7, s.z)); if (p.length > 1) { const ln = new THREE.Line(new THREE.BufferGeometry().setFromPoints(p), new THREE.LineBasicMaterial({ color: l.color, depthTest: false })); ln.renderOrder = 9; this.lineGroup.add(ln); } for (const s of l.stops) { const m = new THREE.Mesh(new THREE.CylinderGeometry(2.4, 2.4, 9, 12), new THREE.MeshBasicMaterial({ color: l.color, transparent: true, opacity: 0.85 })); m.position.set(s.x, Math.max(T.height(s.x, s.z), 0) + 4.5, s.z); this.lineGroup.add(m); } }); }
  pick(ray: THREE.Raycaster): number { let best = 1e9, id = 0; for (const p of this.pools.values()) { if (!p.mesh.count) continue; for (const h of ray.intersectObject(p.mesh, false)) if (h.distance < best && h.instanceId !== undefined) { best = h.distance; id = p.ids[h.instanceId]; } } return id; }
  drawCalls() { return this.pools.size; }
}
