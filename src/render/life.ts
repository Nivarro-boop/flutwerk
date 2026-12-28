// Leben im Bild: Fußgänger, Möwen und Boote. Reine Darstellung; die Simulation weiß davon nichts und wird nicht verändert.
import * as THREE from 'three';
import { ROADS } from '../data/roads';
import type { City } from '../sim/city';
import { HALF } from '../sim/terrain';
import { clamp, curveAt, hash1, smooth } from '../sim/geom';
import { U } from '../world/env';

export interface LifeState { hour: number; weather: string; speed: number; x: number; z: number; dist: number; ferries: number[] }
const PEDS = 800, GULLS = 54, BOATS = [12, 9, 4], CELL = 6, M = Math.ceil((HALF * 2) / CELL);
const WALK: Record<string, number> = { weg: 1, strasse: 2, allee: 2.2 };
const SHIRTS = ['#c8452f', '#2f7f8f', '#e8e2d4', '#33485f', '#d9a03a', '#6f8f5a', '#8a5a7a', '#5b6670', '#b9785a', '#274653', '#d8c4b0', '#7a2f35'];
const BROLLY = ['#24323a', '#c8452f', '#2f7f8f', '#d9a03a', '#5a4a78', '#30363a'], HULLS = ['#ffffff', '#f3ead6', '#dfeaf0', '#f0d3c2', '#cfe0d8'];

/** Aufenthaltsorte auf Plätzen in Gebäudekoordinaten; at(t) mit t in 0…1, bei „frei" zufällige Punkte. */
interface Place { n: number; y: number; run?: boolean; free?: boolean; loop?: boolean; at: (t: number, u: number) => [number, number] }
const ring = (n: number, r: number, y = 0.3): Place => ({ n, y, loop: true, at: (t, u) => [Math.sin(t * 6.2832) * (r + u), Math.cos(t * 6.2832) * (r + u)] });
const rect = (n: number, x: number, z: number, w: number, d: number, y: number, run = false): Place => ({ n, y, run, free: true, at: (t, u) => [x + (t - 0.5) * w, z + u * d] });
const line = (n: number, f: (t: number) => [number, number], w: number, y = 0.28): Place => ({ n, y, at: (t, u) => { const p = f(t); return [p[0] + u * w, p[1] + u * w * 0.4]; } });
const PLACES: Record<string, Place[]> = {
  markt: [ring(16, 6.6, 0.24)], platz: [ring(7, 5.7)], sport: [rect(12, 0, 1.6, 30, 15, 0.3, true)], schule: [rect(9, -10.6, 6.4, 13, 6, 0.28, true)], bad: [rect(8, -4, 10.6, 26, 4, 0.22)],
  park: [line(14, t => { const v = 0.03 + t * 0.94; return [8.4 + Math.sin(v * 7) * 2, 23 - v * 46]; }, 1.4), line(8, t => [-22 + t * 44, -10.6 + Math.sin((t * 44 + 1) / 46 * 6) * 1.6], 1.2)],
  uni: [line(12, t => [0, 22 - t * 23], 2)], spiel: [line(6, t => [-14 + t * 28, 9], 1.2)], klinik: [line(6, t => [-20 + t * 34, 13.4], 1.4, 0.22)], bibliothek: [line(5, t => [-12 + t * 24, 10.8], 1.2, 0.22)],
};

interface Ped {
  kind: number; tone: number; place?: { b: number; p: Place; t: number; dir: number }; edge: number; side: number; s: number; dir: number; off: number;
  x: number; y: number; z: number; tx: number; ty: number; tz: number; free: boolean; yaw: number; v: number; phase: number; size: number; leave: boolean; hold: number;
}
interface Boat { kind: number; tone: number; x: number; z: number; yaw: number; want: number; v: number; think: number; size: number; roll: number; stuck: number }
interface Flock { x: number; z: number; ok: boolean; boat: number; y: number; r: number }

/** Skin 2 nimmt die Figurenfarbe an, Skin 3 leuchtet nachts. mode: 0 starr, 1 gehend, 2 fliegend. */
function lifeMaterial(mode: 0 | 1 | 2) {
  const m = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.8 });
  m.onBeforeCompile = s => {
    s.uniforms.uNight = U.night;
    s.vertexShader = `attribute vec3 fx; ${mode ? 'attribute vec2 aw;' : ''} varying float vGlow;\n` + s.vertexShader.replace('#include <begin_vertex>', `#include <begin_vertex>
      vGlow=step(2.5,fx.z); if(fx.z<1.5||fx.z>2.5) vColor.rgb=color.rgb;
      ${mode === 1 ? `float sw=sin(aw.x)*aw.y, sg=sign(position.x);
      if(position.y<.84) transformed.z+=sw*sg*(.84-position.y)*.62; else if(abs(position.x)>.2&&position.y<1.41) transformed.z-=sw*sg*(1.41-position.y)*.62;
      transformed.y+=abs(cos(aw.x))*.035*aw.y;` : mode === 2 ? 'transformed.y+=(sin(aw.x)*aw.y+.12)*position.x*position.x*.8;' : ''}`);
    s.fragmentShader = 'uniform float uNight; varying float vGlow;\n' + s.fragmentShader.replace('#include <emissivemap_fragment>', '#include <emissivemap_fragment>\ntotalEmissiveRadiance+=diffuseColor.rgb*vGlow*uNight*1.6;');
  };
  return m;
}

export class Life {
  wake: THREE.InstancedMesh; private city: City | null = null; private people: THREE.InstancedMesh[] = []; private brolly: THREE.InstancedMesh | null = null; private birds: THREE.InstancedMesh | null = null; private hulls: THREE.InstancedMesh[] = [];
  private peds: Ped[] = []; private boats: Boat[] = []; private flocks: Flock[] = []; private nav = new Uint8Array(M * M); private dirty = true; private clock = 0; private scan = 0; private pool: { id: number; w: number }[] = []; private poolSum = 0; private want = 0; private spotsNear: { b: number; p: Place }[] = [];
  private byEdge = new Map<number, number>(); private rain = 0; private calm = 1; private day = 1; private look = { x: 0, z: 0, r: 200 };
  private m4 = new THREE.Matrix4(); private q = new THREE.Quaternion(); private e = new THREE.Euler(0, 0, 0, 'YXZ'); private p = new THREE.Vector3(); private sc = new THREE.Vector3(); private c = new THREE.Color();
  constructor(private group: THREE.Group) {
    const g = new THREE.PlaneGeometry(2, 1, 1, 1).rotateX(-Math.PI / 2).translate(0, 0, -0.5);
    this.wake = new THREE.InstancedMesh(g, new THREE.ShaderMaterial({ transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2, uniforms: { night: U.night, time: U.time }, vertexShader: 'attribute float str; varying float vS; varying vec2 u; varying vec2 w; void main(){ u=vec2(position.x,-position.z); vS=str; vec4 p=modelMatrix*instanceMatrix*vec4(position,1.); w=p.xz; gl_Position=projectionMatrix*viewMatrix*p; }', fragmentShader: `varying float vS; varying vec2 u,w; uniform float night,time;
      float h(vec2 p){ p=fract(p*vec2(123.34,345.45)); p+=dot(p,p+34.345); return fract(p.x*p.y); } float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); }
      void main(){ float x=abs(u.x), y=u.y, v=.16+.74*y, a=smoothstep(.1+y*.06,0.,abs(x-v))*pow(1.-y,1.4)*.8+smoothstep(.2+y*.1,0.,x)*pow(1.-y,2.2)*.75; a*=smoothstep(0.,.14,y)*(.45+.75*n(w*1.6+time*.4)); gl_FragColor=vec4(vec3(.9,.96,.96)*(1.-night*.72),clamp(a*vS,0.,.85));
      #include <tonemapping_fragment>
      #include <colorspace_fragment>
      }` }), BOATS.reduce((a, b) => a + b));
    g.setAttribute('str', new THREE.InstancedBufferAttribute(new Float32Array(this.wake.count), 1)); this.wake.count = 0; this.wake.frustumCulled = false; this.wake.renderOrder = 3; group.add(this.wake);
  }
  /** Erst mit den Blender-Modellen gibt es Figuren; ohne sie bleibt die Stadt schlicht leer. */
  useModels(get: (k: string) => THREE.BufferGeometry | undefined) {
    const make = (key: string, n: number, mode: 0 | 1 | 2, shadow: boolean) => {
      const src = get(key); if (!src) return null; const g = src.clone(); if (mode) g.setAttribute('aw', new THREE.InstancedBufferAttribute(new Float32Array(n * 2), 2).setUsage(THREE.DynamicDrawUsage));
      const m = new THREE.InstancedMesh(g, lifeMaterial(mode), n); m.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(n * 3).fill(1), 3); m.count = 0; m.frustumCulled = false; m.castShadow = shadow; m.receiveShadow = shadow; this.group.add(m); return m;
    };
    for (const m of [...this.people, ...this.hulls, this.brolly, this.birds]) if (m) { this.group.remove(m); m.geometry.dispose(); (m.material as THREE.Material).dispose(); m.dispose(); }
    this.people = [0, 1, 2, 3].map(i => make('mensch' + i, PEDS, 1, true)).filter(m => m !== null); this.brolly = make('schirm', PEDS, 0, true); this.birds = make('moewe', GULLS, 2, false); this.hulls = BOATS.map((n, i) => make('boot' + i, n, 0, true)).filter(m => m !== null);
  }
  reset(city: City) { this.city = city; this.peds = []; this.boats = []; this.flocks = []; this.dirty = true; this.scan = 0; }
  /** Straßen oder Gebäude haben sich geändert: Wasserwege und Gehwege neu lesen. */
  changed() { this.dirty = true; }

  // ── Wasserkarte: 0 gesperrt, 1 frei, 2 nur für flache Boote (unter Brücken) ──
  private chart() {
    const C = this.city!, T = C.terrain, nav = this.nav, at = (x: number, z: number, r: number, f: (i: number) => void) => { const a = Math.max(0, Math.floor((x - r + HALF) / CELL)), b = Math.min(M - 1, Math.floor((x + r + HALF) / CELL)), c = Math.max(0, Math.floor((z - r + HALF) / CELL)), d = Math.min(M - 1, Math.floor((z + r + HALF) / CELL)); for (let j = c; j <= d; j++) for (let i = a; i <= b; i++) f(j * M + i); };
    for (let j = 0; j < M; j++) for (let i = 0; i < M; i++) nav[j * M + i] = i < 4 || j < 4 || i > M - 5 || j > M - 5 || T.height((i + 0.5) * CELL - HALF, (j + 0.5) * CELL - HALF) > -2.4 ? 0 : 1;
    for (const e of C.edges.values()) {
      const cv = C.curves.get(e.id); if (!cv) continue; const hw = ROADS[e.type].w / 2, st = cv.len / (cv.n - 1);
      for (let i = 0; i < cv.n; i++) { const deck = cv.spans.some(s => i > s.start && i < s.end); at(cv.x[i], cv.z[i], hw + 5, k => { if (nav[k]) nav[k] = deck ? 2 : 0; }); }
      for (const s of cv.spans) { const from = s.start * st, to = s.end * st, bays = Math.ceil((to - from) / 38); for (let i = 1; i < bays; i++) { const q = curveAt(cv, from + ((to - from) * i) / bays); for (const o of [-hw - 3, -hw * 0.5, 0, hw * 0.5, hw + 3]) at(q.x - q.dz * o, q.z + q.dx * o, 3.2, k => { nav[k] = 0; }); } }
    }
    for (const n of C.nodes.values()) at(n.x, n.z, 15, k => { nav[k] = 0; });
    for (const b of C.buildings.values()) at(b.x, b.z, Math.max(b.w, b.d) / 2 + (b.k === 'hafen' ? 26 : 8), k => { nav[k] = 0; });
    this.byEdge.clear(); for (const b of C.buildings.values()) if (!b.dead) this.byEdge.set(b.edge, (this.byEdge.get(b.edge) ?? 0) + 1 + Math.sqrt(Math.max(0, b.pop + b.work)) * 0.42 + (b.k === 'C' ? 2 : 0));
  }
  private water(x: number, z: number, low: boolean) { const i = Math.floor((x + HALF) / CELL), j = Math.floor((z + HALF) / CELL); if (i < 0 || j < 0 || i >= M || j >= M) return false; const v = this.nav[j * M + i]; return v === 1 || (low && v === 2 && U.level.value < 1.35); }

  update(dt: number, s: LifeState) {
    if (!this.city || !this.people.length) return; this.clock += dt; const sp = s.speed <= 0 ? 0 : s.speed < 2 ? 1 : s.speed < 4 ? 1.5 : 2.2, wet = s.weather === 'regen' ? 1 : s.weather === 'sturm' ? 2 : 0, k = Math.min(1, dt * 0.8);
    this.rain += ((wet ? 1 : 0) - this.rain) * k; this.calm += ((wet === 2 ? 0 : 1) - this.calm) * k; this.day += ((s.hour > 5.5 && s.hour < 20.5 ? 1 : 0) - this.day) * k;
    this.scan -= dt; if (this.scan <= 0) { this.scan = 0.8; if (this.dirty) { this.dirty = false; this.chart(); } this.survey(s, wet); }
    this.walk(dt, sp, s); this.sail(dt, sp, s); this.fly(dt, s);
  }

  // ── Fußgänger ────────────────────────────────────────────────────
  /** Welche Gehwege und Plätze liegen im Blick, und wie viele Leute gehören dorthin? */
  private survey(s: LifeState, wet: number) {
    const C = this.city!, r = clamp(s.dist * 1.15, 130, 340), h = s.hour; this.look = { x: s.x, z: s.z, r }; this.pool = []; this.poolSum = 0; this.spotsNear = [];
    const time = h < 5 ? 0.06 : h < 8 ? 0.06 + ((h - 5) / 3) * 0.94 : h < 19 ? 1 : h < 23 ? 1 - ((h - 19) / 4) * 0.72 : 0.28 - (h - 23) * 0.22, f = time * [1, 0.5, 0.06][wet];
    if (s.dist < 620) {
      for (const e of C.edges.values()) { const w = this.byEdge.get(e.id), cv = C.curves.get(e.id); if (!w || !cv || !WALK[e.type]) continue; const m = cv.n >> 1; if (Math.hypot(cv.x[m] - s.x, cv.z[m] - s.z) > r + cv.len / 2) continue; const v = Math.min(w * 1.5, cv.len * 0.28); this.pool.push({ id: e.id, w: v }); this.poolSum += v; }
      for (const b of C.bGrid.near(s.x, s.z, r)) { const q = C.buildings.get(b); if (q && !q.dead && PLACES[q.k]) for (const p of PLACES[q.k]) this.spotsNear.push({ b, p }); }
    }
    this.want = Math.min(PEDS - 160, Math.round(this.poolSum * f)); let n = 0; const inPlace = new Map<string, number>(), key = (b: number, p: Place) => b + ':' + PLACES[C.buildings.get(b)?.k ?? '']?.indexOf(p);
    for (const p of this.peds) {
      if (Math.hypot(p.x - s.x, p.z - s.z) > r * 1.5 + 60 || p.y + 0.2 < U.level.value) p.leave = true;
      if (p.place) { if (!C.buildings.has(p.place.b)) p.leave = true; else if (!p.leave) { const q = key(p.place.b, p.place.p), c = (inPlace.get(q) ?? 0) + 1; if (c > Math.ceil(p.place.p.n * f)) p.leave = true; else inPlace.set(q, c); } }
      else { if (!C.edges.has(p.edge)) p.leave = true; if (!p.leave && ++n > this.want) { p.leave = true; n--; } }
    }
    for (; n < this.want && this.peds.length < PEDS && this.pool.length; n++) this.spawnWalk();
    for (const q of this.spotsNear) for (let c = inPlace.get(key(q.b, q.p)) ?? 0; c < Math.floor(q.p.n * f + 0.3) && this.peds.length < PEDS; c++) this.spawnPlace(q.b, q.p);
  }
  private person(): Ped { return { kind: Math.floor(Math.random() * this.people.length), tone: Math.floor(Math.random() * 1e4), edge: 0, side: 1, s: 0, dir: 1, off: 0, x: 0, y: 0, z: 0, tx: 0, ty: 0, tz: 0, free: false, yaw: 0, v: 1.05 + Math.random() * 0.55, phase: Math.random() * 6, size: 0, leave: false, hold: 0 }; }
  private limits(id: number) { const C = this.city!, e = C.edges.get(id)!, len = C.curves.get(id)!.len, r = (n: number) => ((C.deg.get(n) ?? 0) > 1 ? (C.nodeR.get(n) ?? 0) + 0.6 : 1.5), a = r(e.a), b = len - r(e.b); return a < b ? [a, b] : [len / 2, len / 2]; }
  private kerb(id: number, side: number, s: number, off: number) { const C = this.city!, q = curveAt(C.curves.get(id)!, s), t = C.edges.get(id)!.type, d = side * (ROADS[t].w / 2 - WALK[t] * 0.5 + off * WALK[t] * 0.28); return { x: q.x - q.dz * d, y: q.y + 0.05, z: q.z + q.dx * d, dx: q.dx, dz: q.dz }; }
  private spawnWalk() {
    let r = Math.random() * this.poolSum, id = this.pool[0].id; for (const q of this.pool) { r -= q.w; if (r <= 0) { id = q.id; break; } }
    if (!this.city!.edges.has(id)) return; const p = this.person(), [a, b] = this.limits(id); p.edge = id; p.side = Math.random() < 0.5 ? 1 : -1; p.dir = Math.random() < 0.5 ? 1 : -1; p.off = Math.random() * 2 - 1; p.s = a + Math.random() * (b - a);
    const k = this.kerb(id, p.side, p.s, p.off); p.x = k.x; p.y = k.y; p.z = k.z; p.yaw = Math.atan2(k.dx * p.dir, k.dz * p.dir); this.peds.push(p);
  }
  private spawnPlace(b: number, q: Place) { const p = this.person(); p.place = { b, p: q, t: Math.random(), dir: Math.random() < 0.5 ? 1 : -1 }; p.off = Math.random() - 0.5; if (q.run) p.v = 2.6 + Math.random() * 1.4; this.aim(p); p.x = p.tx; p.y = p.ty; p.z = p.tz; this.aim(p); p.yaw = Math.atan2(p.tx - p.x, p.tz - p.z); this.peds.push(p); }
  /** Nächstes Ziel auf einem Platz. */
  private aim(p: Ped) {
    const q = p.place!, b = this.city!.buildings.get(q.b); if (!b) { p.leave = true; return; }
    if (q.p.free) { q.t = Math.random(); p.off = Math.random() - 0.5; } else { q.t += q.dir * (q.p.loop ? 0.045 : 0.05); if (q.p.loop) q.t = (q.t + 1) % 1; else if (q.t > 1 || q.t < 0) { q.t = clamp(q.t, 0, 1); q.dir *= -1; p.off = Math.random() - 0.5; } }
    const [x, z] = q.p.at(q.t, p.off), s = Math.sin(b.rot), c = Math.cos(b.rot); p.tx = b.x + x * c + z * s; p.tz = b.z - x * s + z * c; p.ty = b.y + q.p.y; p.free = true; if (!q.p.run && Math.random() < 0.12) p.hold = 1 + Math.random() * 4;
  }
  /** Am Ende eines Gehwegs: meist um die Ecke, manchmal über die Straße in eine andere. */
  private turn(p: Ped) {
    const C = this.city!, e = C.edges.get(p.edge)!, node = p.dir > 0 ? e.b : e.a, out: { id: number; side: number; s: number; dir: number; d: number }[] = [];
    for (const id of C.adj.get(node) ?? []) { const q = C.edges.get(id)!; if (!WALK[q.type]) continue; const [a, b] = this.limits(id), s = q.a === node ? a : b, dir = q.a === node ? 1 : -1; for (const side of [-1, 1]) { if (id === p.edge && side === p.side) continue; const k = this.kerb(id, side, s, p.off); out.push({ id, side, s, dir, d: Math.hypot(k.x - p.x, k.z - p.z) }); } }
    if (!out.length) { p.dir *= -1; return; } out.sort((a, b) => a.d - b.d); const n = out[Math.random() < 0.68 ? 0 : Math.floor(Math.random() * Math.min(3, out.length))], k = this.kerb(n.id, n.side, n.s, p.off);
    p.edge = n.id; p.side = n.side; p.s = n.s; p.dir = n.dir; p.tx = k.x; p.ty = k.y; p.tz = k.z; p.free = true;
  }
  private walk(dt: number, sp: number, s: LifeState) {
    const cnt = this.people.map(() => 0), C = this.city!, big = 1.18 + clamp(s.dist - 120, 0, 400) * 0.0016, wetNow = this.rain > 0.35; let nb = 0, keep = 0;
    for (const p of this.peds) {
      p.size = clamp(p.size + dt * (p.leave ? -2.2 : 2), 0, 1); if (p.leave && p.size <= 0) continue; this.peds[keep++] = p; const step = p.v * dt * sp * (wetNow && !p.place?.p.run ? 1.25 : 1); let go = step > 0 ? 1 : 0;
      if (!p.leave && step > 0) {
        if (p.hold > 0) { p.hold -= dt * sp; go = 0; }
        else if (p.free) { const dx = p.tx - p.x, dz = p.tz - p.z, d = Math.hypot(dx, dz); if (d <= step + 0.05) { p.x = p.tx; p.y = p.ty; p.z = p.tz; p.free = false; if (p.place) this.aim(p); } else { p.x += (dx / d) * step; p.z += (dz / d) * step; p.y += (p.ty - p.y) * Math.min(1, step / d); this.face(p, Math.atan2(dx, dz), dt); } }
        else if (C.edges.has(p.edge)) { const [a, b] = this.limits(p.edge); p.s += p.dir * step; if (p.s > b || p.s < a) { p.s = clamp(p.s, a, b); this.turn(p); } else { const k = this.kerb(p.edge, p.side, p.s, p.off); p.x = k.x; p.y = k.y; p.z = k.z; this.face(p, Math.atan2(k.dx * p.dir, k.dz * p.dir), dt); } }
        if (go) p.phase += step * (p.place?.p.run ? 3.1 : 4.3) / big;
      }
      if (p.y + 0.2 < U.level.value) continue; const m = this.people[p.kind], i = cnt[p.kind]++, z = big * p.size * (0.94 + hash1(p.tone) * 0.12);
      this.m4.compose(this.p.set(p.x, p.y, p.z), this.q.setFromEuler(this.e.set(0, p.yaw, 0)), this.sc.set(z, z, z)); m.setMatrixAt(i, this.m4); const team = p.place?.p === PLACES.sport[0]; m.setColorAt(i, this.c.set(team ? (p.tone % 2 ? '#d13a28' : '#f4f1e8') : SHIRTS[p.tone % SHIRTS.length]));
      (m.geometry.attributes.aw as THREE.InstancedBufferAttribute).setXY(i, p.phase, go ? (p.place?.p.run ? 1.35 : 0.85) : 0);
      if (wetNow && this.brolly && hash1(p.tone + 9) < 0.72 && !p.place?.p.run) { this.brolly.setMatrixAt(nb, this.m4); this.brolly.setColorAt(nb++, this.c.set(BROLLY[p.tone % BROLLY.length])); }
    }
    this.peds.length = keep; this.people.forEach((m, i) => this.flush(m, cnt[i])); if (this.brolly) this.flush(this.brolly, nb);
  }
  private face(p: { yaw: number }, to: number, dt: number) { const d = Math.atan2(Math.sin(to - p.yaw), Math.cos(to - p.yaw)); p.yaw += d * Math.min(1, dt * 9); }
  private flush(m: THREE.InstancedMesh, n: number) { m.count = n; m.visible = n > 0; if (!n) return; m.instanceMatrix.needsUpdate = true; m.instanceColor!.needsUpdate = true; if (m.geometry.attributes.aw) m.geometry.attributes.aw.needsUpdate = true; }

  // ── Boote ────────────────────────────────────────────────────────
  private launch(kind: number): Boat | null {
    for (let i = 0; i < 40; i++) { const x = (Math.random() - 0.5) * 1900, z = (Math.random() - 0.5) * 1900; if (!this.water(x, z, false)) continue; let ok = true; for (let a = 0; a < 8 && ok; a++) ok = this.water(x + Math.cos(a * 0.785) * 18, z + Math.sin(a * 0.785) * 18, false); if (!ok) continue; const yaw = Math.random() * 6.28; return { kind, tone: Math.floor(Math.random() * 1e4), x, z, yaw, want: yaw, v: 0, think: 0, size: 0, roll: 0, stuck: 0 }; } return null;
  }
  /** Freie Strecke in Fahrtrichtung, höchstens 84 m; Fähren und andere Boote zählen als Hindernis. */
  private clear(b: Boat, yaw: number, s: LifeState) {
    const dx = Math.sin(yaw), dz = Math.cos(yaw), low = b.kind === 1; let d = 6; for (; d < 84; d += 6) if (!this.water(b.x + dx * d, b.z + dz * d, low) || !this.water(b.x + dx * d + dz * 5, b.z + dz * d - dx * 5, low) || !this.water(b.x + dx * d - dz * 5, b.z + dz * d + dx * 5, low)) break;
    const meet = (x: number, z: number, r: number) => { const rx = x - b.x, rz = z - b.z, f = rx * dx + rz * dz; if (f > 0 && f < 60 && Math.abs(rx * dz - rz * dx) < r) d = Math.min(d, Math.max(0, f - r)); };
    for (let i = 0; i < s.ferries.length; i += 2) meet(s.ferries[i], s.ferries[i + 1], 20); for (const o of this.boats) if (o !== b) meet(o.x, o.z, 13); return d;
  }
  private sail(dt: number, sp: number, s: LifeState) {
    if (!this.hulls.length) return; const total = BOATS.reduce((a, b) => a + b), cnt = this.hulls.map(() => 0); let w = 0;
    if (this.boats.length < total && this.scan > 0.7) for (let i = 0; i < 3 && this.boats.length < total; i++) { const have = [0, 0, 0]; for (const b of this.boats) have[b.kind]++; const kind = [0, 1, 2].filter(k => have[k] < BOATS[k]).sort((a, b) => have[a] / BOATS[a] - have[b] / BOATS[b])[0], b = this.launch(kind); if (b) this.boats.push(b); }
    const str = this.wake.geometry.attributes.str as THREE.InstancedBufferAttribute;
    this.boats = this.boats.filter(b => {
      // Bei Sturm sind alle im Hafen, nachts nur noch die Kutter unterwegs.
      const out = this.calm > 0.5 && (b.kind === 2 || this.day > 0.4), top = [3.6, 7.2, 3.4][b.kind]; b.size = clamp(b.size + dt * (out && b.stuck < 6 ? 0.9 : -0.9), 0, 1); if (b.stuck >= 6 && b.size <= 0) return false; if (b.size <= 0) return true;
      if (sp > 0) {
        b.think -= dt * sp; if (b.think <= 0) { b.think = 0.45 + Math.random() * 0.3; if (Math.random() < 0.05) b.want += (Math.random() - 0.5) * 0.9; let best = -1, yaw = b.want; for (const o of [0, 0.3, -0.3, 0.65, -0.65, 1.1, -1.1, 1.7, -1.7, 2.4, -2.4, 3.14]) { const c = this.clear(b, b.want + o, s) - Math.abs(o) * 9; if (c > best) { best = c; yaw = b.want + o; } if (c > 70) break; } b.want = yaw; }
        const d = Math.atan2(Math.sin(b.want - b.yaw), Math.cos(b.want - b.yaw)), free = this.clear(b, b.yaw, s), rate = clamp(d, -1, 1) * (b.kind === 1 ? 0.9 : 0.55); b.yaw += rate * dt * sp; b.roll += (rate * (b.kind === 1 ? -0.22 : 0.1) - b.roll) * Math.min(1, dt * 2); b.v += (top * clamp((free - 4) / 34, 0.06, 1) * (1 - Math.min(0.6, Math.abs(d) * 0.4)) - b.v) * Math.min(1, dt * sp * 0.7);
        const nx = b.x + Math.sin(b.yaw) * b.v * dt * sp, nz = b.z + Math.cos(b.yaw) * b.v * dt * sp; if (this.water(nx, nz, b.kind === 1)) { b.x = nx; b.z = nz; b.stuck = Math.max(0, b.stuck - dt); } else { b.v = 0; b.stuck += dt * sp; }
      }
      const t = this.clock, h = hash1(b.tone) * 6, lv = U.level.value, heel = b.kind === 0 ? 0.13 * Math.sin(b.yaw - 0.8) : 0, m = this.hulls[b.kind], i = cnt[b.kind]++, z = b.size * (b.kind === 0 ? 1.15 : 1.1), pitch = b.kind === 1 ? -b.v * 0.012 : 0;
      this.m4.compose(this.p.set(b.x, lv + 0.02 + Math.sin(t * 1.1 + h) * 0.07 - (1 - b.size) * 1.5, b.z), this.q.setFromEuler(this.e.set(pitch + Math.sin(t * 0.9 + h) * 0.018, b.yaw, heel + b.roll + Math.sin(t * 0.8 + h * 2) * 0.03)), this.sc.set(z, z, z)); m.setMatrixAt(i, this.m4); m.setColorAt(i, this.c.set(HULLS[b.tone % HULLS.length]));
      const L = [4.2, 3.2, 6.5][b.kind], wd = [2.6, 3.6, 4.6][b.kind], ln = 5 + b.v * [3.4, 3.6, 5][b.kind]; this.m4.compose(this.p.set(b.x + Math.sin(b.yaw) * L * 0.75, lv + 0.06, b.z + Math.cos(b.yaw) * L * 0.75), this.q.setFromEuler(this.e.set(0, b.yaw, 0)), this.sc.set(wd * (0.7 + b.v * 0.16), 1, ln + L * 1.5)); this.wake.setMatrixAt(w, this.m4); str.setX(w++, b.size * clamp(b.v / top, 0, 1) * (sp > 0 ? 1 : 0.8)); return true;
    });
    this.hulls.forEach((m, i) => this.flush(m, cnt[i])); this.wake.count = w; this.wake.instanceMatrix.needsUpdate = true; str.needsUpdate = true;
  }

  // ── Möwen ────────────────────────────────────────────────────────
  private fly(dt: number, s: LifeState) {
    const m = this.birds; if (!m) return; const per = 9, show = smooth(0.2, 0.8, this.day) * smooth(0.3, 0.9, this.calm), aw = m.geometry.attributes.aw as THREE.InstancedBufferAttribute; let n = 0; while (this.flocks.length < GULLS / per) this.flocks.push({ x: 0, z: 0, ok: false, boat: this.flocks.length < 2 ? this.flocks.length : -1, y: 20 + this.flocks.length * 4, r: 16 + this.flocks.length * 5 });
    const cutters = this.boats.filter(b => b.kind === 2 && b.size > 0.5);
    this.flocks.forEach((f, k) => {
      const cut = f.boat >= 0 ? cutters[f.boat] : undefined, far = !f.ok || Math.hypot(f.x - s.x, f.z - s.z) > 620;
      if (cut) { if (!f.ok) { f.x = cut.x; f.z = cut.z; f.ok = true; } const q = Math.min(1, dt * 0.8); f.x += (cut.x - f.x) * q; f.z += (cut.z - f.z) * q; f.y = 10; f.r = 9; }
      else if (far) { f.ok = false; for (let i = 0; i < 4 && !f.ok; i++) { const a = Math.random() * 6.28, r = 40 + Math.random() * 380, x = s.x + Math.cos(a) * r, z = s.z + Math.sin(a) * r; if (this.water(x, z, true)) Object.assign(f, { x, z, ok: true, y: 24 + Math.random() * 16, r: 15 + Math.random() * 26 }); } }
      if (!f.ok || show < 0.02) return;
      for (let i = 0; i < per; i++) {
        const id = k * per + i, h = hash1(id * 7 + 3), g = hash1(id * 13 + 1), dir = k % 2 ? 1 : -1, w = (0.2 + h * 0.14) * (cut ? 1.7 : 1), a = this.clock * w * dir + g * 6.28, r = f.r * (0.55 + h * 0.8) + Math.sin(this.clock * 0.23 + g * 9) * 4, x = f.x + Math.cos(a) * r + Math.sin(this.clock * 0.11 + k) * 12 * (cut ? 0 : 1), z = f.z + Math.sin(a) * r, y = U.level.value + f.y + (g - 0.5) * 9 * (cut ? 0.5 : 1) + Math.sin(this.clock * 0.5 + h * 9) * 1.6, yaw = Math.atan2(-Math.sin(a) * dir, Math.cos(a) * dir), glide = smooth(-0.2, 0.5, Math.sin(this.clock * 0.6 + g * 17)), z1 = show * (1.7 + clamp(s.dist - 150, 0, 400) * 0.0022);
        this.m4.compose(this.p.set(x, y, z), this.q.setFromEuler(this.e.set(0, yaw, dir * 0.42 * (1 - glide * 0.4))), this.sc.set(z1, z1, z1)); m.setMatrixAt(n, this.m4); m.setColorAt(n, this.c.set('#ffffff')); aw.setXY(n++, this.clock * (6.5 + h * 2) + g * 9, 0.1 + glide * 0.75);
      }
    });
    this.flush(m, n);
  }
  counts() { return { menschen: this.peds.length, plaetze: this.peds.filter(p => p.place).length, moewen: this.birds?.count ?? 0, boote: this.boats.map(b => ({ k: b.kind, x: Math.round(b.x), z: Math.round(b.z), v: +b.v.toFixed(1), s: +b.size.toFixed(1) })) }; }
}
