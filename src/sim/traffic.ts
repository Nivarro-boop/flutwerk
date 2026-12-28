// Verkehr: Wegsuche mit Staukosten, einzelne Fahrzeuge, Ampeln, Linien, Fähren.
import { ROADS } from '../data/roads';
import type { City, Household, Line, Building } from './city';
import { HALF } from './terrain';
import { bez, clamp, curveAt, dist } from './geom';

export interface Leg { e: number; d: 1 | -1 }
interface Car { id: number; kind: number; legs: Leg[]; i: number; u: number; v: number; lane: number; cross: number; clen: number; go: boolean; goal: number; stuck: number; born: number; free: number; home: number; line: number; stop: number; wait: number; x: number; y: number; z: number; dx: number; dz: number; fire: number }
interface Ship { id: number; line: number; stop: number; path: number[]; s: number; wait: number; x: number; z: number; dx: number; dz: number }
/** Fahrzeugarten im Positionsstrom. */
export const KIND = { car: 0, truck: 1, bus: 2, tram: 3, fire: 4, ship: 5 };
export const STRIDE = 7;
const LEN = [5, 9, 11, 22, 8];

class Heap { k: number[] = []; v: number[] = [];
  push(key: number, val: number) { let i = this.k.length; this.k.push(key); this.v.push(val); while (i) { const p = (i - 1) >> 1; if (this.k[p] <= key) break; this.k[i] = this.k[p]; this.v[i] = this.v[p]; i = p; } this.k[i] = key; this.v[i] = val; }
  pop() { const r = this.v[0], key = this.k.pop()!, val = this.v.pop()!, n = this.k.length; if (n) { let i = 0; for (;;) { let c = 2 * i + 1; if (c >= n) break; if (c + 1 < n && this.k[c + 1] < this.k[c]) c++; if (this.k[c] >= key) break; this.k[i] = this.k[c]; this.v[i] = this.v[c]; i = c; } this.k[i] = key; this.v[i] = val; } return r; }
}

export class Traffic {
  cars: Car[] = []; ships: Ship[] = []; load = new Map<number, number>(); slow = new Map<number, number>(); max = 2000;
  private next = 1; private buckets = new Map<number, Car[]>(); private stamp = new Map<number, number>(); private arms = new Map<number, Map<number, number>>(); time = 0; private sea = new Map<string, number[] | null>();
  weatherSpeed = 1;
  flooded: (e: number) => boolean = () => false; onFire: (b: number) => void = () => {}; arrived = 0; lost = 0;
  constructor(public c: City) {}
  reset() { this.arms.clear(); this.cars = this.cars.filter(k => k.legs.every(l => this.c.edges.has(l.e))); }

  /** Kürzester Weg zwischen zwei Punkten auf Kanten. */
  route(e1: number, s1: number, e2: number, s2: number): { legs: Leg[]; time: number } | null {
    const c = this.c, A = c.edges.get(e1), B = c.edges.get(e2); if (!A || !B) return null;
    const cost = (id: number) => { const e = c.edges.get(id)!, l = this.load.get(id) ?? 0; return (c.curves.get(id)!.len / ROADS[e.type].speed) * (1 + 3.5 * l * l) + (this.flooded(id) ? 900 : 0) + 1.5; };
    if (e1 === e2) return { legs: [{ e: e1, d: s2 >= s1 ? 1 : -1 }], time: Math.abs(s2 - s1) / ROADS[A.type].speed };
    const la = c.curves.get(e1)!.len, lb = c.curves.get(e2)!.len, g = new Map<number, number>(), from = new Map<number, Leg & { n: number }>(), done = new Set<number>(), h = new Heap(), ca = cost(e1), cb = cost(e2);
    const tx = (c.nodes.get(B.a)!.x + c.nodes.get(B.b)!.x) / 2, tz = (c.nodes.get(B.a)!.z + c.nodes.get(B.b)!.z) / 2, est = (n: number) => { const q = c.nodes.get(n)!; return Math.max(0, dist(q.x, q.z, tx, tz) - lb) / 27; };
    const relax = (n: number, v: number, l: Leg & { n: number }) => { if (v < (g.get(n) ?? 1e9)) { g.set(n, v); from.set(n, l); h.push(v + est(n), n); } };
    relax(A.b, ca * (1 - s1 / la), { e: e1, d: 1, n: -1 }); relax(A.a, (ca * s1) / la, { e: e1, d: -1, n: -1 });
    let best = 1e9, end = -1;
    while (h.k.length) {
      if (h.k[0] >= best) break; const n = h.pop(); if (done.has(n)) continue; done.add(n); const gn = g.get(n)!;
      if (n === B.a && gn + (cb * s2) / lb < best && from.get(n)!.e !== e2) { best = gn + (cb * s2) / lb; end = n; }
      if (n === B.b && gn + cb * (1 - s2 / lb) < best && from.get(n)!.e !== e2) { best = gn + cb * (1 - s2 / lb); end = n; }
      for (const id of c.adj.get(n)!) { if (id === from.get(n)!.e) continue; const e = c.edges.get(id)!; relax(e.a === n ? e.b : e.a, gn + cost(id), { e: id, d: e.a === n ? 1 : -1, n }); }
    }
    if (end < 0) return null;
    const legs: Leg[] = [{ e: e2, d: end === B.a ? 1 : -1 }]; let n = end;
    while (n >= 0) { const f = from.get(n)!; legs.push({ e: f.e, d: f.d }); n = f.n; }
    return { legs: legs.reverse(), time: best };
  }
  private u(l: Leg, s: number) { const L = this.c.curves.get(l.e)!.len; return clamp(l.d > 0 ? s : L - s, 0, L); }
  spawn(kind: number, e1: number, s1: number, e2: number, s2: number, x: Partial<Car> = {}): Car | null {
    const r = this.route(e1, s1, e2, s2); if (!r) return null;
    const k: Car = { id: this.next++, kind, legs: r.legs, i: 0, u: this.u(r.legs[0], s1), v: 0, lane: 0, cross: -1, clen: 0, go: false, goal: this.u(r.legs[r.legs.length - 1], s2), stuck: 0, born: this.time, free: r.time, home: 0, line: 0, stop: 0, wait: 0, x: 0, y: 0, z: 0, dx: 1, dz: 0, fire: 0, ...x };
    k.lane = this.pickLane(r.legs[0]); this.pose(k); this.cars.push(k); return k;
  }
  /** Wartende Fahrten: starten verteilt und nur in eine echte Lücke. */
  queue: { kind: number; e1: number; s1: number; e2: number; s2: number; home: number; tries: number }[] = [];
  plan(kind: number, e1: number, s1: number, e2: number, s2: number, home = 0) { if (this.queue.length < 600) this.queue.push({ kind, e1, s1, e2, s2, home, tries: 0 }); }
  private release() {
    let n = this.queue.length ? 1 + Math.floor(this.queue.length / 45) : 0;
    while (n-- > 0 && this.queue.length) {
      const q = this.queue.shift()!; if (!this.c.edges.has(q.e1) || !this.c.edges.has(q.e2)) continue;
      const L = this.c.curves.get(q.e1)!.len, close = (d: 1 | -1) => { const u = d > 0 ? q.s1 : L - q.s1; for (let k = 0; k < ROADS[this.c.edges.get(q.e1)!.type].lanes; k++) if (this.buckets.get(this.key({ e: q.e1, d }, k))?.some(o => Math.abs(o.u - u) < 13)) return true; return false; };
      if (this.cars.length >= this.max || (close(1) && close(-1))) { if (++q.tries < 25) this.queue.push(q); continue; }
      const k = this.spawn(q.kind, q.e1, q.s1, q.e2, q.s2, { home: q.home }); if (!k) { const h = this.c.homes.get(q.home); if (h) h.trip = 400; continue; }
      if (close(k.legs[0].d)) { this.cars.pop(); if (++q.tries < 25) this.queue.push(q); continue; }
      const key = this.key(k.legs[0], k.lane), b = this.buckets.get(key); if (b) b.push(k); else this.buckets.set(key, [k]);
    }
  }
  private key(l: Leg, lane: number) { return l.e * 8 + (l.d > 0 ? 0 : 4) + lane; }
  private pickLane(l: Leg) { const n = ROADS[this.c.edges.get(l.e)!.type].lanes; if (n < 2) return 0; return (this.buckets.get(this.key(l, 0))?.length ?? 0) <= (this.buckets.get(this.key(l, 1))?.length ?? 0) ? 0 : 1; }
  private lanePos(l: Leg, lane: number, u: number) {
    const cv = this.c.curves.get(l.e)!, p = curveAt(cv, l.d > 0 ? u : cv.len - u), d = ROADS[this.c.edges.get(l.e)!.type], dx = p.dx * l.d, dz = p.dz * l.d, o = d.lanes > 1 ? 2.4 + lane * 3.3 : d.w < 10 ? 1.5 : 2;
    return { x: p.x - dz * o, y: p.y, z: p.z + dx * o, dx, dz };
  }
  private endNode(l: Leg) { const e = this.c.edges.get(l.e)!; return l.d > 0 ? e.b : e.a; }
  private green(n: number, e: number) {
    let m = this.arms.get(n);
    if (!m) { // gegenüberliegende Arme teilen sich eine Phase
      m = new Map(); const nd = this.c.nodes.get(n)!, a = this.c.adj.get(n)!.map(id => { const cv = this.c.curves.get(id)!, p = curveAt(cv, this.c.edges.get(id)!.a === n ? 12 : cv.len - 12); return { id, w: Math.atan2(p.z - nd.z, p.x - nd.x) }; });
      let ph = 0; for (const q of a) { if (m.has(q.id)) continue; m.set(q.id, ph); const o = a.find(r => !m!.has(r.id) && Math.cos(r.w - q.w) < -0.7); if (o) m.set(o.id, ph); ph++; }
      m.set(-1, ph); this.arms.set(n, m);
    }
    const ph = m.get(-1)!, T = 9; return Math.floor(this.time / T) % ph === m.get(e) && this.time % T < T - 1.6;
  }
  private pose(k: Car) {
    const l = k.legs[k.i], cv = this.c.curves.get(l.e)!;
    if (k.cross < 0) { const p = this.lanePos(l, k.lane, k.u); k.x = p.x; k.y = p.y; k.z = p.z; k.dx = p.dx; k.dz = p.dz; return; }
    const n = this.endNode(l), r = this.c.nodeR.get(n)!, m = k.legs[k.i + 1], a = this.lanePos(l, k.lane, cv.len - Math.min(r, cv.len * 0.45)), b = this.lanePos(m, Math.min(k.lane, ROADS[this.c.edges.get(m.e)!.type].lanes - 1), Math.min(r, this.c.curves.get(m.e)!.len * 0.45)), nd = this.c.nodes.get(n)!;
    let cx = nd.x + (-a.dz + -b.dz) * 1, cz = nd.z + (a.dx + b.dx) * 1;
    if (this.c.ctrlOf(n) === 'round') { const ax = (a.x + b.x) / 2 - nd.x - (a.dz + b.dz) * 9, az = (a.z + b.z) / 2 - nd.z + (a.dx + b.dx) * 9, q = Math.hypot(ax, az) || 1; cx = nd.x + (ax / q) * r * 1.25; cz = nd.z + (az / q) * r * 1.25; }
    const p = bez(a, { x: cx, z: cz }, b, k.cross), q = bez(a, { x: cx, z: cz }, b, Math.min(1, k.cross + 0.05)), o = bez(a, { x: cx, z: cz }, b, Math.max(0, k.cross - 0.05)), d = Math.hypot(q.x - o.x, q.z - o.z) || 1;
    k.x = p.x; k.z = p.z; k.y = a.y + (b.y - a.y) * k.cross; k.dx = (q.x - o.x) / d; k.dz = (q.z - o.z) / d; k.clen = Math.max(4, dist(a.x, a.z, b.x, b.z) * 1.1);
  }
  step(dt: number) {
    this.time += dt; const c = this.c; this.buckets.clear();
    for (const k of this.cars) { if (k.cross >= 0) continue; const q = this.key(k.legs[k.i], k.lane); let b = this.buckets.get(q); if (!b) this.buckets.set(q, (b = [])); b.push(k); }
    for (const b of this.buckets.values()) if (b.length > 1) b.sort((p, q) => q.u - p.u);
    this.release(); for (const b of this.buckets.values()) if (b.length > 1) b.sort((p, q) => q.u - p.u);
    const dead = new Set<Car>();
    const drive = (k: Car, lead: Car | null) => {
      const l = k.legs[k.i], cv = c.curves.get(l.e)!, last = k.i === k.legs.length - 1; let want = this.weatherSpeed * ROADS[c.edges.get(l.e)!.type].speed * (k.kind === 1 || k.kind === 3 ? 0.82 : 1) * (this.flooded(l.e) ? 0.3 : 1);
      if (k.wait > 0) { k.wait -= dt; k.v = 0; return; }
      if (lead) want = Math.min(want, Math.max(0, (lead.u - k.u - (LEN[k.kind] + LEN[lead.kind]) / 2 - 2) * 1.1 + lead.v * 0.4));
      const n = this.endNode(l), r = Math.min(c.nodeR.get(n)!, cv.len * 0.45), end = last ? k.goal : cv.len - r, d = end - k.u;
      if (last) { want = Math.min(want, Math.max(2, d * 1.2)); if (d < 0.8) { this.arrive(k, dead); return; } }
      else if (!k.go) {
        if (d < 22) {
          const m = k.legs[k.i + 1], ctrl = c.ctrlOf(n), lane = this.pickLane(m), tail = this.buckets.get(this.key(m, lane)), rn = Math.min(c.nodeR.get(n)!, c.curves.get(m.e)!.len * 0.45), t = tail?.[tail.length - 1], room = !t || t.u - rn > (LEN[k.kind] + LEN[t.kind]) / 2 + 1.5;
          const sk = ctrl === 'signal' ? this.key(l, k.lane) + 0.5 : -n, gap = ctrl === 'signal' ? 1.1 : ctrl === 'round' ? 0.7 : (c.deg.get(n) ?? 0) < 3 ? 0 : 1;
          if (room && (ctrl !== 'signal' || this.green(n, l.e)) && this.time - (this.stamp.get(sk) ?? -9) >= gap) { k.go = true; if (gap) this.stamp.set(sk, this.time); }
        }
        if (!k.go) want = Math.min(want, Math.max(0, d * 0.9));
      } else if (c.ctrlOf(n) !== 'frei' || (c.deg.get(n) ?? 0) > 2) want = Math.min(want, 9 + d * 0.4);
      k.v += clamp(want - k.v, -9 * dt, 3.2 * dt); if (k.v < 0.05) k.v = 0; k.u += k.v * dt;
      if (k.v < 0.4) { k.stuck += dt; if (k.stuck > 75) { dead.add(k); this.lost++; this.note(k, 2.6); return; } } else k.stuck = Math.max(0, k.stuck - dt * 2);
      if (!last && k.go && k.u >= end) { k.cross = 0; k.u = end; }
      this.pose(k);
    };
    for (const b of this.buckets.values()) for (let i = 0; i < b.length; i++) drive(b[i], i ? b[i - 1] : null);
    for (const k of this.cars) if (k.cross >= 0 && !dead.has(k)) {
      k.v = Math.max(k.v, 5); k.v = Math.min(k.v + 2 * dt, 13); k.cross += (k.v * dt) / Math.max(k.clen, 4);
      if (k.cross >= 1) { const n = this.endNode(k.legs[k.i]); k.i++; k.lane = this.pickLane(k.legs[k.i]); k.u = Math.min(c.nodeR.get(n)!, c.curves.get(k.legs[k.i].e)!.len * 0.45); k.cross = -1; k.go = false; }
      this.pose(k);
    }
    if (dead.size) this.cars = this.cars.filter(k => !dead.has(k));
    this.sail(dt);
  }
  private note(k: Car, f?: number) { const h = this.c.homes.get(k.home); if (h) { const t = (this.time - k.born) * (f ?? 1); h.trip = h.trip * 0.4 + t * 0.6; } }
  private arrive(k: Car, dead: Set<Car>) {
    if (k.line) { const l = this.c.lines.get(k.line); if (!l) { dead.add(k); return; } const a = l.stops[k.stop]; k.stop = (k.stop + 1) % l.stops.length; const b = l.stops[k.stop], r = this.route(a.edge, a.s, b.edge, b.s); if (!r) { dead.add(k); l.ok = false; return; } k.legs = r.legs; k.i = 0; k.u = this.u(r.legs[0], a.s); k.goal = this.u(r.legs[r.legs.length - 1], b.s); k.wait = 3; k.v = 0; k.go = false; k.stuck = 0; l.ok = true; return; }
    if (k.fire) this.onFire(k.fire); this.arrived++; this.note(k); dead.add(k);
  }
  /** Auslastung glätten, Linienfahrzeuge nachführen. Einmal je Spielstunde. */
  hourly() {
    const cnt = new Map<number, [number, number]>();
    for (const k of this.cars) { const e = k.legs[k.i].e, q = cnt.get(e) ?? [0, 0]; q[0]++; q[1] += k.v; cnt.set(e, q); }
    for (const e of this.c.edges.values()) {
      const q = cnt.get(e.id), d = ROADS[e.type], cap = Math.max(2, (this.c.curves.get(e.id)!.len / 13) * d.lanes * 2);
      this.load.set(e.id, (this.load.get(e.id) ?? 0) * 0.6 + 0.4 * Math.min(1.5, (q?.[0] ?? 0) / cap));
      const s = q && q[0] > 2 ? clamp(1 - q[1] / q[0] / (d.speed * 0.6), 0, 1) : 0; this.slow.set(e.id, (this.slow.get(e.id) ?? 0) * 0.65 + s * 0.35);
    }
    for (const m of [this.load, this.slow]) for (const id of m.keys()) if (!this.c.edges.has(id)) m.delete(id);
    for (const l of this.c.lines.values()) {
      if (l.kind === 'faehre' && l.stops.some(s => s.b && !this.c.buildings.has(s.b))) { l.ok = false; this.ships = this.ships.filter(s => s.line !== l.id); continue; } // Anleger abgerissen
      if (l.kind === 'faehre') { const have = this.ships.filter(s => s.line === l.id).length; for (let i = have; i < l.cars; i++) this.launch(l, i); if (have > l.cars) this.ships.splice(this.ships.findIndex(s => s.line === l.id), 1); continue; }
      const mine = this.cars.filter(k => k.line === l.id); if (mine.length > l.cars) this.cars.splice(this.cars.indexOf(mine[0]), 1);
      else if (mine.length < l.cars) { const i = mine.length ? Math.floor((mine.length / l.cars) * l.stops.length) : 0, a = l.stops[i], j = (i + 1) % l.stops.length, b = l.stops[j]; l.ok = !!this.spawn(l.kind === 'bus' ? KIND.bus : KIND.tram, a.edge, a.s, b.edge, b.s, { line: l.id, stop: j }); }
    }
    this.cars = this.cars.filter(k => !k.line || this.c.lines.has(k.line)); this.ships = this.ships.filter(s => this.c.lines.has(s.line));
  }
  /** Wählt Bus, Tram oder Fähre, wenn Halte nah an Wohnung und Arbeit liegen. */
  transit(a: Building, b: Building, coin: number): Line | null {
    let best: Line | null = null, bd = 620;
    for (const l of this.c.lines.values()) { if (!l.ok) continue; let p = 1e9, q = 1e9; for (const s of l.stops) { p = Math.min(p, dist(s.x, s.z, a.x, a.z)); q = Math.min(q, dist(s.x, s.z, b.x, b.z)); } if (p < 380 && q < 380 && p + q < bd && l.today < l.cars * { bus: 260, tram: 720, faehre: 420 }[l.kind]) { bd = p + q; best = l; } }
    return best && coin < (this.c.policy.freifahrt ? 0.85 : 0.6) * (this.c.budget.verkehr / 100) ? best : null;
  }
  commute(h: Household, toWork: boolean) {
    const a = this.c.buildings.get(h.home), b = this.c.buildings.get(h.work); if (!a || !b) return;
    const l = this.transit(a, b, this.c.rand.next()); if (l) { l.today += h.n > 1 ? 2 : 1; h.mode = 1; h.trip = h.trip * 0.5 + (dist(a.x, a.z, b.x, b.z) / 11 + 14) * 0.5; return; }
    h.mode = 2; const [p, q] = toWork ? [a, b] : [b, a];
    this.plan(KIND.car, p.edge, p.s, q.edge, q.s, h.id);
  }
  // ── Fähren ──
  private seaPath(ax: number, az: number, bx: number, bz: number): number[] | null {
    const S = 32, M = 64, id = (x: number, z: number) => clamp(Math.floor((z + HALF) / S), 0, M - 1) * M + clamp(Math.floor((x + HALF) / S), 0, M - 1), px = (i: number) => (i % M) * S + 16 - HALF, pz = (i: number) => Math.floor(i / M) * S + 16 - HALF, t = this.c.terrain, wet = (i: number) => t.height(px(i), pz(i)) < -1.6;
    const near = (x: number, z: number) => { let b = -1, bd = 130; const o = id(x, z); for (let j = -4; j <= 4; j++) for (let i = -4; i <= 4; i++) { const k = o + j * M + i; if (k >= 0 && k < M * M && wet(k)) { const d = dist(px(k), pz(k), x, z); if (d < bd) { bd = d; b = k; } } } return b; };
    const s = near(ax, az), g = near(bx, bz); if (s < 0 || g < 0) return null;
    const D = new Map([[s, 0]]), F = new Map<number, number>(), h = new Heap(); h.push(0, s);
    while (h.k.length) { const n = h.pop(); if (n === g) { const o: number[] = []; for (let k: number | undefined = g; k !== undefined; k = F.get(k)) o.unshift(px(k), pz(k)); return o; } for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) { if (!i && !j) continue; const x = (n % M) + i, z = Math.floor(n / M) + j; if (x < 0 || z < 0 || x >= M || z >= M) continue; const k = z * M + x; if (!wet(k)) continue; const v = D.get(n)! + Math.hypot(i, j); if (v < (D.get(k) ?? 1e9)) { D.set(k, v); F.set(k, n); h.push(v + dist(px(k), pz(k), px(g), pz(g)) / S, k); } } }
    return null;
  }
  private leg(l: Line, i: number) { const a = l.stops[i], b = l.stops[(i + 1) % l.stops.length], k = [a.x, a.z, b.x, b.z].map(Math.round).join(); if (!this.sea.has(k)) this.sea.set(k, this.seaPath(a.x, a.z, b.x, b.z)); return this.sea.get(k)!; }
  private launch(l: Line, i: number) { const st = i % l.stops.length, p = this.leg(l, st); l.ok = !!p; if (p) this.ships.push({ id: this.next++, line: l.id, stop: st, path: p, s: 0, wait: i * 4, x: p[0], z: p[1], dx: 1, dz: 0 }); }
  private sail(dt: number) {
    for (const s of this.ships) {
      if (s.wait > 0) { s.wait -= dt; continue; } s.s += (dt * 10) / 32; const n = s.path.length / 2 - 1, i = Math.floor(s.s);
      if (i >= n) { const l = this.c.lines.get(s.line); if (!l) continue; s.stop = (s.stop + 1) % l.stops.length; const p = this.leg(l, s.stop); if (p) s.path = p; s.s = 0; s.wait = 7; continue; }
      const f = s.s - i, x = s.path[i * 2] * (1 - f) + s.path[i * 2 + 2] * f, z = s.path[i * 2 + 1] * (1 - f) + s.path[i * 2 + 3] * f, d = Math.hypot(x - s.x, z - s.z);
      if (d > 0.01) { s.dx = s.dx * 0.9 + ((x - s.x) / d) * 0.1; s.dz = s.dz * 0.9 + ((z - s.z) / d) * 0.1; } s.x = x; s.z = z;
    }
  }
  positions(level: number) {
    const o = new Float32Array((this.cars.length + this.ships.length) * STRIDE); let i = 0;
    for (const k of this.cars) { o[i++] = k.id; o[i++] = k.kind; o[i++] = k.x; o[i++] = k.y; o[i++] = k.z; o[i++] = k.dx; o[i++] = k.dz; }
    for (const s of this.ships) { o[i++] = s.id; o[i++] = KIND.ship; o[i++] = s.x; o[i++] = level; o[i++] = s.z; o[i++] = s.dx; o[i++] = s.dz; }
    return o;
  }
}
