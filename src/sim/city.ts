// Stadtzustand und alle Bauaktionen. Läuft ohne DOM und ohne Three.js.
import { ROADS, type RoadType } from '../data/roads';
import { SVC, CAPACITY, ZONES, type Zone, type District, type Policy, type Cover } from '../data/buildings';
import { STAGES } from '../data/progress';
import { Terrain, HALF, type MapKind } from './terrain';
import { Grid, bez, clamp, corners, curveAt, curveHits, dist, hitsRoad, nearestT, nodeY, rectsOverlap, rng, sampleCurve, subCtrl, type Curve, type P, type REdge, type RNode, type Rect } from './geom';

export interface Lot extends Rect { id: number; edge: number; s: number; side: number; zone: Zone | null; hi: boolean; b: number }
export type Factor = [string, number];
export interface Building extends Rect {
  id: number; k: string; hi: boolean; lvl: number; y: number; edge: number; s: number; lots: number[]; v: number;
  pop: number; cap: number; jobs: number; work: number; hap: number; value: number; age: number; bad: number;
  power: boolean; water: boolean; sewage: boolean; garbage: boolean; link: boolean; dead: boolean; fire: number; flood: number; dmg: number; f: Factor[];
}
export interface Household { id: number; home: number; work: number; n: number; kids: number; edu: number; age: number; seed: number; trip: number; mode: 0 | 1 | 2 }
export interface Stop { edge: number; s: number; x: number; z: number; b?: number }
export type LineKind = 'bus' | 'tram' | 'faehre';
export interface Line { id: number; kind: LineKind; name: string; color: string; stops: Stop[]; cars: number; riders: number; today: number; ok: boolean }
export interface Loan { amount: number; left: number; perDay: number }

export type Cmd =
  | { t: 'road'; a: P; c: P; b: P; type: RoadType } | { t: 'zone'; x: number; z: number; r: number; zone: Zone | null; hi: boolean; stroke: number }
  | { t: 'place'; key: string; x: number; z: number } | { t: 'raze'; what: 'edge' | 'building'; id: number } | { t: 'upgrade'; edge: number; type: RoadType }
  | { t: 'ctrl'; node: number } | { t: 'district'; x: number; z: number; r: number; d: District | null } | { t: 'policy'; p: Policy; on: boolean }
  | { t: 'tax'; zone: Zone; v: number } | { t: 'budget'; k: string; v: number } | { t: 'loan'; amount: number } | { t: 'repay'; i: number }
  | { t: 'line'; kind: LineKind; stops: Stop[] } | { t: 'lineCars'; id: number; cars: number } | { t: 'lineDel'; id: number } | { t: 'undo' };
export interface Result { ok: boolean; msg?: string; cost?: number }

interface Journal { eAdd: Set<number>; eDel: Map<number, REdge>; nAdd: Set<number>; nDel: Map<number, RNode>; lAdd: Set<number>; lDel: Map<number, Lot>; lZone: Map<number, [Zone | null, boolean]>; lEdge: Map<number, [number, number]>; bEdge: Map<number, [number, number]>; bAdd: Set<number>; bDel: Map<number, Building>; money: number; stroke?: number }
const journal = (): Journal => ({ eAdd: new Set(), eDel: new Map(), nAdd: new Set(), nDel: new Map(), lAdd: new Set(), lDel: new Map(), lZone: new Map(), lEdge: new Map(), bEdge: new Map(), bAdd: new Set(), bDel: new Map(), money: 0 });

export interface Options { seed: number; kind: MapKind; money: number; sandbox: boolean; scenario?: string; name: string; surgeEvery?: number }
export const DC = 32, DN = 64; // Raster für Viertel, Bodenwert, Lärm, Schmutz
export const gridIdx = (x: number, z: number) => clamp(Math.floor((z + HALF) / DC), 0, DN - 1) * DN + clamp(Math.floor((x + HALF) / DC), 0, DN - 1);
export const TICKS_HOUR = 50, HOURS = 24;

export class City {
  terrain: Terrain; rand; opt: Options;
  tick = 8 * TICKS_HOUR; nextId = 1; money: number;
  nodes = new Map<number, RNode>(); edges = new Map<number, REdge>(); lots = new Map<number, Lot>(); buildings = new Map<number, Building>();
  homes = new Map<number, Household>(); lines = new Map<number, Line>(); loans: Loan[] = [];
  curves = new Map<number, Curve>(); adj = new Map<number, number[]>(); nodeR = new Map<number, number>(); deg = new Map<number, number>();
  lotGrid = new Grid(); bGrid = new Grid(); eGrid = new Grid();
  district: (District | null)[] = new Array(DN * DN).fill(null);
  tax: Record<Zone, number> = { R: 9, C: 9, I: 9, O: 9 };
  budget: Record<string, number> = { energie: 100, wasser: 100, dienste: 100, parks: 100, verkehr: 100 };
  policy: Record<Policy, boolean> = { pfahl: false, freifahrt: false, trennung: false, nachtruhe: false };
  stage = 0; task = 0; taskList: number[] = [0, 1, 2]; doneTasks: number[] = []; milestonesDone = 0;
  won = false; lost = false;
  dirty = { roads: true, lots: true, buildings: true, district: true };
  undoStack: Journal[] = []; private j: Journal | null = null;
  news: { tick: number; kind: 'gut' | 'info' | 'warn'; text: string; x?: number; z?: number }[] = [];
  onRoads: (() => void) | null = null;

  constructor(opt: Options, fresh = true) {
    this.opt = opt; this.money = opt.money; this.terrain = new Terrain(opt.seed, opt.kind); this.rand = rng(opt.seed * 7919 + 13);
    if (fresh) {
      const x = this.terrain.entryX, a = this.addNode(x, -1020), b = this.addNode(x, -740); a.outside = true;
      this.addEdge(a.id, b.id, x, -880, 'schnell'); this.topology();
    }
  }
  say(kind: 'gut' | 'info' | 'warn', text: string, x?: number, z?: number) { this.news.push({ tick: this.tick, kind, text, x, z }); if (this.news.length > 60) this.news.shift(); }
  get hour() { return (this.tick / TICKS_HOUR) % HOURS; }
  get day() { return Math.floor(this.tick / TICKS_HOUR / HOURS); }
  unlocked(level: number) { return this.opt.sandbox || this.stage >= level; }

  // ── Grundbausteine ──────────────────────────────────────────────
  private spend(v: number) { if (!this.opt.sandbox) this.money -= v; if (this.j) this.j.money += v; }
  can(v: number) { return this.opt.sandbox || this.money >= v; }
  addNode(x: number, z: number): RNode { const n: RNode = { id: this.nextId++, x, z, ctrl: 'auto' }; this.nodes.set(n.id, n); this.j?.nAdd.add(n.id); return n; }
  private indexEdge(e: REdge) {
    const a = this.nodes.get(e.a)!, b = this.nodes.get(e.b)!, c = sampleCurve(this.terrain, a, { x: e.cx, z: e.cz }, b, e.type);
    this.curves.set(e.id, c); const m = curveAt(c, c.len / 2); this.eGrid.add(e.id, m.x, m.z, c.len / 2 + 14);
  }
  addEdge(a: number, b: number, cx: number, cz: number, type: RoadType): REdge {
    const e: REdge = { id: this.nextId++, a, b, cx, cz, type }; this.edges.set(e.id, e); this.indexEdge(e); this.j?.eAdd.add(e.id); return e;
  }
  private delEdge(id: number) {
    const e = this.edges.get(id); if (!e) return;
    const c = this.curves.get(id)!, m = curveAt(c, c.len / 2); this.eGrid.del(id, m.x, m.z, c.len / 2 + 14);
    this.edges.delete(id); this.curves.delete(id);
    if (this.j) { if (this.j.eAdd.has(id)) this.j.eAdd.delete(id); else this.j.eDel.set(id, e); }
  }
  private delNode(id: number) { const n = this.nodes.get(id); if (!n) return; this.nodes.delete(id); if (this.j) { if (this.j.nAdd.has(id)) this.j.nAdd.delete(id); else this.j.nDel.set(id, n); } }
  private putLot(l: Lot) { this.lots.set(l.id, l); this.lotGrid.add(l.id, l.x, l.z, 15); this.j?.lAdd.add(l.id); }
  private delLot(id: number) { const l = this.lots.get(id); if (!l) return; this.lots.delete(id); this.lotGrid.del(id, l.x, l.z, 15); if (this.j) { if (this.j.lAdd.has(id)) this.j.lAdd.delete(id); else this.j.lDel.set(id, l); } }
  putBuilding(b: Building) { this.buildings.set(b.id, b); this.bGrid.add(b.id, b.x, b.z, Math.hypot(b.w, b.d) / 2); for (const l of b.lots) { const q = this.lots.get(l); if (q) q.b = b.id; } this.dirty.buildings = true; }
  delBuilding(id: number) {
    const b = this.buildings.get(id); if (!b) return;
    this.buildings.delete(id); this.bGrid.del(id, b.x, b.z, Math.hypot(b.w, b.d) / 2);
    for (const l of b.lots) { const q = this.lots.get(l); if (q) q.b = 0; }
    if (this.j) { if (this.j.bAdd.has(id)) this.j.bAdd.delete(id); else this.j.bDel.set(id, b); }
    this.dirty.buildings = true;
  }
  /** Nachbarschaften, Kreuzungsradien und Verkehrsregelung neu ableiten. */
  topology() {
    this.adj.clear(); this.nodeR.clear(); this.deg.clear();
    for (const n of this.nodes.keys()) this.adj.set(n, []);
    for (const e of this.edges.values()) { this.adj.get(e.a)!.push(e.id); this.adj.get(e.b)!.push(e.id); }
    for (const [n, es] of this.adj) {
      let w = 0; for (const e of es) w = Math.max(w, ROADS[this.edges.get(e)!.type].w / 2);
      const nd = this.nodes.get(n)!; this.deg.set(n, es.length);
      this.nodeR.set(n, es.length < 2 ? 0 : es.length === 2 ? 2.5 : nd.ctrl === 'round' ? w + 9 : w + 2);
    }
    this.dirty.roads = this.dirty.lots = true; this.onRoads?.();
  }
  ctrlOf(n: number): 'signal' | 'round' | 'frei' {
    if ((this.deg.get(n) ?? 0) < 3) return 'frei';
    const c = this.nodes.get(n)!.ctrl; if (c !== 'auto') return c;
    return this.adj.get(n)!.some(e => ROADS[this.edges.get(e)!.type].lanes > 1) ? 'signal' : 'frei';
  }

  // ── Straßen ─────────────────────────────────────────────────────
  nearestEdge(x: number, z: number, r: number, filter?: (e: REdge) => boolean) {
    let best: { e: REdge; t: number; d: number; s: number } | null = null;
    for (const id of this.eGrid.near(x, z, r)) {
      const e = this.edges.get(id)!; if (filter && !filter(e)) continue;
      const c = this.curves.get(id)!; let bi = 0, bd = 1e9;
      for (let i = 0; i < c.n; i++) { const d = dist(c.x[i], c.z[i], x, z); if (d < bd) { bd = d; bi = i; } }
      if (bd > r + 5 || (best && bd > best.d + 5)) continue;
      const q = nearestT(this.nodes.get(e.a)!, { x: e.cx, z: e.cz }, this.nodes.get(e.b)!, x, z);
      if (q.d <= r && (!best || q.d < best.d)) best = { e, t: q.t, d: q.d, s: (bi / (c.n - 1)) * c.len };
    }
    return best;
  }
  nearestNode(x: number, z: number, r: number) { let b: RNode | null = null, bd = r; for (const n of this.nodes.values()) { const d = dist(n.x, n.z, x, z); if (d < bd) { bd = d; b = n; } } return b; }
  private split(id: number, t: number): RNode {
    const e = this.edges.get(id)!, a = this.nodes.get(e.a)!, b = this.nodes.get(e.b)!, c = { x: e.cx, z: e.cz }, p = bez(a, c, b, t);
    if (dist(p.x, p.z, a.x, a.z) < 9) return a; if (dist(p.x, p.z, b.x, b.z) < 9) return b;
    const n = this.addNode(p.x, p.z), c1 = subCtrl(a, c, b, 0, t), c2 = subCtrl(a, c, b, t, 1);
    this.delEdge(id);
    const e1 = this.addEdge(a.id, n.id, c1.x, c1.z, e.type), e2 = this.addEdge(n.id, b.id, c2.x, c2.z, e.type);
    this.reattach(id, [e1.id, e2.id]); return n;
  }
  private reattach(old: number, to: number[]) {
    const pick = (x: number, z: number) => {
      let be = to[0], bs = 0, bd = 1e9;
      for (const id of to) { const c = this.curves.get(id)!; for (let i = 0; i < c.n; i++) { const d = dist(c.x[i], c.z[i], x, z); if (d < bd) { bd = d; be = id; bs = (i / (c.n - 1)) * c.len; } } }
      return [be, bs] as [number, number];
    };
    for (const l of this.lots.values()) if (l.edge === old) { if (this.j && !this.j.lEdge.has(l.id)) this.j.lEdge.set(l.id, [l.edge, l.s]); [l.edge, l.s] = pick(l.x, l.z); }
    for (const b of this.buildings.values()) if (b.edge === old) { if (this.j && !this.j.bEdge.has(b.id)) this.j.bEdge.set(b.id, [b.edge, b.s]); [b.edge, b.s] = pick(b.x, b.z); }
    for (const li of this.lines.values()) for (const s of li.stops) if (s.edge === old) [s.edge, s.s] = pick(s.x, s.z);
  }
  planRoad(a: P, c: P, b: P, type: RoadType) {
    const cv = sampleCurve(this.terrain, a, c, b, type), step = cv.len / (cv.n - 1);
    const span = cv.spans.reduce((m, s) => m + (s.end - s.start) * step, 0);
    const cost = Math.round((cv.len + 2.2 * span) * ROADS[type].cost);
    let error = cv.error;
    if (dist(a.x, a.z, b.x, b.z) < 14) error = 'Zu kurz';
    else if (cv.len > 900) error = 'Zu lang. Bau in Abschnitten.';
    for (let i = 1; !error && i < cv.n; i++) {
      if (Math.abs(cv.y[i] - cv.y[i - 1]) > step * (cv.bridge ? 0.4 : 0.55)) error = 'Zu steil';
    }
    for (const id of this.nearBuildings(cv, ROADS[type].w / 2)) {
      const d = SVC[this.buildings.get(id)!.k];
      if (d) error = d.name + ' steht im Weg';
    }
    return {cv, cost, error, span};
  }
  roadCost(a: P, c: P, b: P, type: RoadType) { return this.planRoad(a,c,b,type).cost; }
  private buildRoad(p0: P, ctrl: P, p1: P, type: RoadType): Result {
    if (!this.unlocked(ROADS[type].level)) return { ok: false, msg: 'Noch nicht freigeschaltet' };
    const lim = HALF - 14; for (const p of [p0, p1, ctrl]) { p.x = clamp(p.x, -lim, lim); p.z = clamp(p.z, -lim, lim); }
    const {cv, cost, error} = this.planRoad(p0, ctrl, p1, type), hw = ROADS[type].w / 2;
    if (error) return { ok:false, msg:error };
    if (!this.can(cost)) return { ok: false, msg: 'Dafür fehlt Geld' };
    const crash: number[] = [];
    for (const id of this.nearBuildings(cv, hw)) { const b = this.buildings.get(id)!; if (SVC[b.k]) return { ok: false, msg: SVC[b.k].name + ' steht im Weg' }; crash.push(id); }
    const snap = (p: P): RNode => { const n = this.nearestNode(p.x, p.z, 14); if (n) return n; const e = this.nearestEdge(p.x, p.z, 11); return e ? this.split(e.e.id, e.t) : this.addNode(p.x, p.z); };
    const A = snap(p0), B = snap(p1); if (A === B) return { ok: false, msg: 'Zu kurz' };
    crash.forEach(id => this.delBuilding(id));
    // Schnittpunkte sammeln
    const marks: { t: number; n: number }[] = [];
    for (const id of [...this.edges.keys()]) {
      const e = this.edges.get(id)!, a = this.nodes.get(e.a)!, b = this.nodes.get(e.b)!;
      const hits = curveHits(A, ctrl, B, a, { x: e.cx, z: e.cz }, b).filter(h => { const p = bez(A, ctrl, B, h.t); return dist(p.x, p.z, A.x, A.z) > 8 && dist(p.x, p.z, B.x, B.z) > 8; }).sort((p, q) => q.u - p.u);
      let cur = id, prev = 1;
      for (const h of hits) { // von hinten nach vorn teilen, damit u gültig bleibt
        const n = this.split(cur, h.u / prev); marks.push({ t: h.t, n: n.id });
        if (!this.edges.has(cur)) { const e1 = [...this.edges.values()].reverse().find(q => q.b === n.id && q.a === e.a); if (!e1) break; cur = e1.id; prev = h.u; }
      }
    }
    for (const n of this.nodes.values()) if (n !== A && n !== B && !marks.some(m => m.n === n.id)) { const q = nearestT(A, ctrl, B, n.x, n.z); if (q.d < 7 && q.t > 0.01 && q.t < 0.99) marks.push({ t: q.t, n: n.id }); }
    marks.sort((a, b) => a.t - b.t);
    const seq = [{ t: 0, n: A.id }, ...marks, { t: 1, n: B.id }], made: number[] = [];
    for (let i = 0; i + 1 < seq.length; i++) {
      const u = seq[i], v = seq[i + 1]; if (u.n === v.n) continue;
      const k = subCtrl(A, ctrl, B, u.t, v.t), dup = [...this.edges.values()].find(e => ((e.a === u.n && e.b === v.n) || (e.a === v.n && e.b === u.n)) && dist(e.cx, e.cz, k.x, k.z) < 14);
      if (dup) { if (dup.type !== type) { this.delEdge(dup.id); const e = this.addEdge(dup.a, dup.b, dup.cx, dup.cz, type); this.reattach(dup.id, [e.id]); made.push(e.id); } continue; }
      made.push(this.addEdge(u.n, v.n, k.x, k.z, type).id);
    }
    if (!made.length) return { ok: false, msg: 'Hier liegt schon eine Straße' };
    // Auch nach Einrasten und Teilen müssen die Teilstücke baubar bleiben.
    for (const id of this.j!.eAdd) {
      const part = this.curves.get(id)!;
      if (part.error) return {ok:false, msg:'Keine Kreuzung auf der Brücke oder ihrer Rampe'};
      for (const bid of this.nearBuildings(part, ROADS[this.edges.get(id)!.type].w / 2)) {
        const d = SVC[this.buildings.get(bid)!.k];
        if (d) return {ok:false, msg:d.name + ' steht im Weg'};
      }
    }
    this.topology();
    for (const id of made) this.clearLots(id);
    const near = new Set<number>(); for (const id of made) { near.add(id); const e = this.edges.get(id)!; for (const n of [e.a, e.b]) for (const q of this.adj.get(n)!) near.add(q); }
    for (const id of near) this.fillLots(id);
    this.spend(cost); return { ok: true, cost };
  }
  private nearBuildings(cv: Curve, hw: number) {
    const out = new Set<number>(), m = curveAt(cv, cv.len / 2);
    for (const id of this.bGrid.near(m.x, m.z, cv.len / 2 + 30)) if (hitsRoad(this.buildings.get(id)!, cv, hw)) out.add(id);
    return out;
  }
  private clearLots(edge: number) {
    const cv = this.curves.get(edge)!, hw = ROADS[this.edges.get(edge)!.type].w / 2, m = curveAt(cv, cv.len / 2);
    for (const id of this.lotGrid.near(m.x, m.z, cv.len / 2 + 20)) { const l = this.lots.get(id)!; if (hitsRoad(l, cv, hw)) { if (l.b) this.delBuilding(l.b); this.delLot(id); } }
  }
  /** Ergänzt freie Grundstücke entlang einer Kante. Mehrfach aufrufbar. */
  fillLots(edge: number) {
    const e = this.edges.get(edge); if (!e || !ROADS[e.type].lots) return;
    const cv = this.curves.get(edge)!, off = ROADS[e.type].w / 2 + 12.6, r0 = Math.max(this.nodeR.get(e.a)! + 1, 1), r1 = Math.max(this.nodeR.get(e.b)! + 1, 1);
    const cnt = Math.floor((cv.len - r0 - r1) / 16); if (cnt < 1) return; const pad = (cv.len - r0 - r1 - cnt * 16) / 2;
    for (let i = 0; i < cnt; i++) for (const side of [1, -1]) {
      const s = r0 + pad + 8 + i * 16, p = curveAt(cv, s), nx = -p.dz * side, nz = p.dx * side;
      if (cv.bridge && p.y - this.terrain.height(p.x,p.z) > 1.25) continue;
      const l: Lot = { id: 0, edge, s, side, x: p.x + nx * off, z: p.z + nz * off, rot: Math.atan2(-nx, -nz), w: 16, d: 24, zone: null, hi: false, b: 0 };
      if (this.fits(l, edge)) { l.id = this.nextId++; this.putLot(l); }
    }
    this.dirty.lots = true;
  }
  private groundOk(r: Rect, slope = 7) { let lo = 1e9, hi = -1e9; for (const p of [...corners(r), r]) { if (Math.abs(p.x) > HALF - 20 || Math.abs(p.z) > HALF - 20) return false; const h = this.terrain.height(p.x, p.z); lo = Math.min(lo, h); hi = Math.max(hi, h); } return lo > 0.2 && hi - lo < slope; }
  private fits(r: Rect, own: number) {
    if (!this.groundOk(r)) return false;
    for (const id of this.lotGrid.near(r.x, r.z, 20)) if (rectsOverlap(r, this.lots.get(id)!, 1)) return false;
    for (const id of this.bGrid.near(r.x, r.z, 20)) if (rectsOverlap(r, this.buildings.get(id)!, 1)) return false;
    return !this.roadIn(r, own);
  }
  private roadIn(r: Rect, own: number) { for (const id of this.eGrid.near(r.x, r.z, 30)) if (hitsRoad(r, this.curves.get(id)!, ROADS[this.edges.get(id)!.type].w / 2 - (id === own ? 1 : 0))) return true; return false; }

  // ── Gebäude ─────────────────────────────────────────────────────
  baseY(r: Rect) { let y = -9; for (const p of [...corners(r), r]) y = Math.max(y, this.terrain.height(p.x, p.z)); return y + 0.15; }
  make(k: string, r: Rect, edge: number, s: number, lots: number[], hi = false): Building {
    return { id: this.nextId++, k, x: r.x, z: r.z, rot: r.rot, w: r.w, d: r.d, y: this.baseY(r) + (this.policy.pfahl && !SVC[k] ? 1.6 : 0), hi, lvl: 1, edge, s, lots, v: Math.floor(this.rand.next() * 1000), pop: 0, cap: 0, jobs: SVC[k]?.jobs ?? 0, work: 0, hap: 55, value: 0, age: 0, bad: 0, power: true, water: true, sewage: true, garbage: true, link: true, dead: false, fire: 0, flood: 0, dmg: 0, f: [] };
  }
  capacity(b: Building) { return Math.round(CAPACITY[b.k as Zone][b.hi ? 1 : 0][b.lvl - 1] * (b.w > 20 ? 2 : 1) * (1 + Math.max(0, this.stage - 3) * 0.15)); } // Verdichtung: große Städte bauen dichter
  /** Wo würde das Gebäude an dieser Stelle stehen? */
  spot(key: string, x: number, z: number): { r: Rect; edge: number; s: number } | string {
    const d = SVC[key], q = this.nearestEdge(x, z, 60, e => e.type !== 'schnell'); if (!q) return 'Zu weit von einer Straße entfernt';
    const cv = this.curves.get(q.e.id)!, p = curveAt(cv, q.s), side = (x - p.x) * -p.dz + (z - p.z) * p.dx >= 0 ? 1 : -1, off = ROADS[q.e.type].w / 2 + 0.8 + d.d / 2, nx = -p.dz * side, nz = p.dx * side;
    const r: Rect = { x: p.x + nx * off, z: p.z + nz * off, rot: Math.atan2(-nx, -nz), w: d.w, d: d.d };
    if (cv.bridge && p.y - this.terrain.height(p.x,p.z) > 1.25) return 'Kein Zugang von der Brücke';
    if (!this.groundOk(r, 10)) return d.shore ? 'Zu nass oder zu steil. Such eine Stelle knapp am Ufer.' : 'Boden zu nass oder zu steil';
    if (d.shore && !this.terrain.shore(r.x, r.z, 40 + d.d)) return 'Muss am Ufer stehen';
    if (this.roadIn(r, q.e.id)) return 'Eine Straße ist im Weg';
    for (const id of this.bGrid.near(r.x, r.z, 45)) if (rectsOverlap(r, this.buildings.get(id)!, 0.8)) return 'Hier steht schon etwas';
    return { r, edge: q.e.id, s: q.s };
  }
  private place(key: string, x: number, z: number): Result {
    const d = SVC[key]; if (!d) return { ok: false, msg: 'Unbekannt' };
    if (!this.unlocked(d.level)) return { ok: false, msg: `Ab Stadtstufe „${STAGES[d.level].name}“` };
    if (d.group === 'gross' && [...this.buildings.values()].some(b => b.k === key)) return { ok: false, msg: 'Dieses Großprojekt gibt es nur einmal' };
    if (!this.can(d.cost)) return { ok: false, msg: 'Dafür fehlt Geld' };
    const p = this.spot(key, x, z); if (typeof p === 'string') return { ok: false, msg: p };
    for (const id of this.lotGrid.near(p.r.x, p.r.z, 45)) if (rectsOverlap(p.r, this.lots.get(id)!, 0.8)) this.delLot(id);
    const b = this.make(key, p.r, p.edge, p.s, []); this.putBuilding(b); this.j?.bAdd.add(b.id); this.spend(d.cost); this.dirty.lots = true;
    return { ok: true, cost: d.cost };
  }
  private raze(what: 'edge' | 'building', id: number): Result {
    if (what === 'building') {
      const b = this.buildings.get(id); if (!b) return { ok: false };
      this.delBuilding(id); if (SVC[b.k]) { this.spend(-Math.round(SVC[b.k].cost * 0.4)); this.fillLots(b.edge); }
      else for (const l of b.lots) this.setZone(l, null, false);
      this.dirty.lots = true; return { ok: true };
    }
    const e = this.edges.get(id); if (!e) return { ok: false };
    if (this.nodes.get(e.a)!.outside || this.nodes.get(e.b)!.outside) return { ok: false, msg: 'Die Verbindung zum Festland muss bleiben' };
    for (const b of [...this.buildings.values()]) if (b.edge === id) { if (SVC[b.k]) this.spend(-Math.round(SVC[b.k].cost * 0.4)); this.delBuilding(b.id); }
    for (const l of [...this.lots.values()]) if (l.edge === id) this.delLot(l.id);
    this.spend(-Math.round(this.curves.get(id)!.len * ROADS[e.type].cost * 0.4)); this.delEdge(id); this.topology();
    for (const n of [e.a, e.b]) if (!this.adj.get(n)?.length) this.delNode(n);
    this.topology(); for (const n of [e.a, e.b]) for (const q of this.adj.get(n) ?? []) this.fillLots(q);
    return { ok: true };
  }
  private setZone(id: number, z: Zone | null, hi: boolean) { const l = this.lots.get(id); if (!l || (l.zone === z && l.hi === hi)) return false; if (this.j && !this.j.lZone.has(id)) this.j.lZone.set(id, [l.zone, l.hi]); l.zone = z; l.hi = hi; return true; }
  private paint(c: Extract<Cmd, { t: 'zone' }>): Result {
    if (c.zone && !this.unlocked(c.hi ? ZONES[c.zone].hiLevel : ZONES[c.zone].level)) return { ok: false, msg: 'Noch nicht freigeschaltet' };
    let n = 0; const kill = new Set<number>();
    for (const id of this.lotGrid.near(c.x, c.z, c.r)) { const l = this.lots.get(id)!; if (dist(l.x, l.z, c.x, c.z) > c.r + 6) continue; if (l.b && (l.zone !== c.zone || l.hi !== c.hi)) kill.add(l.b); if (this.setZone(id, c.zone, c.hi)) n++; }
    kill.forEach(b => this.delBuilding(b)); if (n) this.dirty.lots = true; return { ok: n > 0 };
  }
  private upgrade(id: number, type: RoadType): Result {
    const e = this.edges.get(id); if (!e || e.type === type) return { ok: false }; if (!this.unlocked(ROADS[type].level)) return { ok: false, msg: 'Noch nicht freigeschaltet' };
    if (this.nodes.get(e.a)!.outside || this.nodes.get(e.b)!.outside) return { ok: false, msg: 'Die Verbindung zum Festland bleibt Schnellstraße' };
    const cost = Math.round(this.curves.get(id)!.len * Math.max(4, ROADS[type].cost - ROADS[e.type].cost * 0.5)); if (!this.can(cost)) return { ok: false, msg: 'Dafür fehlt Geld' };
    const wide = ROADS[type].w > ROADS[e.type].w, cv = sampleCurve(this.terrain, this.nodes.get(e.a)!, { x: e.cx, z: e.cz }, this.nodes.get(e.b)!, type);
    if (cv.error) return {ok:false, msg:cv.error};
    if (wide) for (const b of this.nearBuildings(cv, ROADS[type].w / 2)) if (SVC[this.buildings.get(b)!.k]) return { ok: false, msg: SVC[this.buildings.get(b)!.k].name + ' steht im Weg' };
    const zones = [...this.lots.values()].filter(l => l.edge === id && l.zone).map(l => ({ x: l.x, z: l.z, zone: l.zone, hi: l.hi }));
    this.delEdge(id); const n = this.addEdge(e.a, e.b, e.cx, e.cz, type); this.reattach(id, [n.id]);
    if (!ROADS[type].lots) for (const l of [...this.lots.values()]) if (l.edge === n.id) {
      if (l.b) this.delBuilding(l.b);
      this.delLot(l.id);
    }
    this.topology(); this.clearLots(n.id); this.fillLots(n.id);
    for (const l of this.lots.values()) if (l.edge === n.id && !l.zone) { const q = zones.find(o => dist(o.x, o.z, l.x, l.z) < 13); if (q) { l.zone = q.zone; l.hi = q.hi; } }
    this.spend(cost); return { ok: true, cost };
  }

  // ── Befehle ─────────────────────────────────────────────────────
  exec(c: Cmd): Result {
    if (c.t === 'undo') return this.undo();
    const build = c.t === 'road' || c.t === 'zone' || c.t === 'place' || c.t === 'raze' || c.t === 'upgrade';
    if (build) {
      const top = this.undoStack[this.undoStack.length - 1], join = c.t === 'zone' && top?.stroke === c.stroke;
      this.j = join ? top : journal(); if (c.t === 'zone') this.j.stroke = c.stroke;
      const r = c.t === 'road' ? this.buildRoad({ ...c.a }, { ...c.c }, { ...c.b }, c.type) : c.t === 'zone' ? this.paint(c) : c.t === 'place' ? this.place(c.key, c.x, c.z) : c.t === 'raze' ? this.raze(c.what, c.id) : this.upgrade(c.edge, c.type);
      const j = this.j; this.j = null;
      if (r.ok && !join) { this.undoStack.push(j); if (this.undoStack.length > 30) this.undoStack.shift(); }
      if (!r.ok && !join && (j.eAdd.size || j.eDel.size || j.nAdd.size || j.bDel.size)) this.revert(j);
      return r;
    }
    switch (c.t) {
      case 'ctrl': { const n = this.nodes.get(c.node); if (!n || (this.deg.get(n.id) ?? 0) < 3) return { ok: false, msg: 'Hier kreuzt sich nichts' }; n.ctrl = n.ctrl === 'auto' ? 'signal' : n.ctrl === 'signal' ? 'round' : 'auto'; this.topology(); return { ok: true, msg: n.ctrl === 'auto' ? 'Regelung: automatisch' : n.ctrl === 'signal' ? 'Regelung: Ampel' : 'Regelung: Kreisverkehr' }; }
      case 'district': for (let i = 0; i < DN * DN; i++) if (dist((i % DN) * DC + DC / 2 - HALF, Math.floor(i / DN) * DC + DC / 2 - HALF, c.x, c.z) < c.r) this.district[i] = c.d; this.dirty.district = true; return { ok: true };
      case 'policy': this.policy[c.p] = c.on; return { ok: true };
      case 'tax': this.tax[c.zone] = clamp(Math.round(c.v), 0, 20); return { ok: true };
      case 'budget': if (c.k in this.budget) this.budget[c.k] = clamp(Math.round(c.v), 50, 150); return { ok: true };
      case 'loan': if (this.loans.length >= 3) return { ok: false, msg: 'Mehr als drei Kredite gibt keine Bank' }; if (![25000, 80000, 250000].includes(c.amount)) return { ok: false }; this.loans.push({ amount: c.amount, left: Math.round(c.amount * 1.12), perDay: Math.round((c.amount * 1.12) / 30) }); this.money += c.amount; return { ok: true, msg: 'Kredit ausgezahlt' };
      case 'repay': { const l = this.loans[c.i]; if (!l) return { ok: false }; if (this.money < l.left) return { ok: false, msg: 'Dafür fehlt Geld' }; this.money -= l.left; this.loans.splice(c.i, 1); return { ok: true, msg: 'Kredit getilgt' }; }
      case 'line': {
        const need = c.kind === 'bus' ? 1 : c.kind === 'faehre' ? 2 : 3; if (!this.unlocked(need)) return { ok: false, msg: `Ab Stadtstufe „${STAGES[need].name}“` }; if (c.stops.length < 2) return { ok: false, msg: 'Eine Linie braucht mindestens zwei Halte' };
        const cost = c.kind === 'bus' ? 1500 : c.kind === 'tram' ? 9000 : 5000; if (!this.can(cost)) return { ok: false, msg: 'Dafür fehlt Geld' };
        const same = [...this.lines.values()].filter(l => l.kind === c.kind).length + 1, col = ['#e4572e', '#2e86ab', '#f2b134', '#7a5cc2', '#3f9b6c', '#d64580', '#3c6e71', '#b5651d'];
        const id = this.nextId++; this.lines.set(id, { id, kind: c.kind, name: { bus: 'Bus', tram: 'Tram', faehre: 'Fähre' }[c.kind] + ' ' + same, color: col[this.lines.size % 8], stops: c.stops.slice(0, 16), cars: 2, riders: 0, today: 0, ok: true }); this.spend(cost); return { ok: true, cost };
      }
      case 'lineCars': { const l = this.lines.get(c.id); if (l) l.cars = clamp(c.cars, 1, 8); return { ok: !!l }; }
      case 'lineDel': return { ok: this.lines.delete(c.id) };
    }
  }
  undo(): Result { const j = this.undoStack.pop(); if (!j) return { ok: false, msg: 'Nichts rückgängig zu machen' }; this.revert(j); return { ok: true, msg: 'Rückgängig gemacht' }; }
  private revert(j: Journal) {
    for (const id of j.bAdd) this.delBuilding(id);
    for (const id of j.lAdd) { const l = this.lots.get(id); if (l?.b) this.delBuilding(l.b); this.delLot(id); }
    // Kanten: Linienhalte und Anhängsel wandern auf die wiederhergestellten zurück
    const gone = [...j.eAdd]; for (const n of j.nDel.values()) this.nodes.set(n.id, n);
    for (const e of j.eDel.values()) { this.edges.set(e.id, e); this.indexEdge(e); }
    for (const id of gone) this.delEdge(id);
    for (const [id, [e, s]] of j.lEdge) { const l = this.lots.get(id) ?? j.lDel.get(id); if (l) { l.edge = e; l.s = s; } }
    for (const [id, [e, s]] of j.bEdge) { const b = this.buildings.get(id) ?? j.bDel.get(id); if (b) { b.edge = e; b.s = s; } }
    for (const id of j.nAdd) this.nodes.delete(id);
    for (const l of j.lDel.values()) { this.lots.set(l.id, l); this.lotGrid.add(l.id, l.x, l.z, 15); l.b = 0; }
    for (const [id, [z, hi]] of j.lZone) { const l = this.lots.get(id); if (l) { if (l.b && (l.zone !== z || l.hi !== hi)) this.delBuilding(l.b); l.zone = z; l.hi = hi; } }
    for (const b of j.bDel.values()) { b.pop = b.work = 0; this.putBuilding(b); }
    // Gewachsene Häuser auf verschwundenen Kanten neu zuordnen
    for (const o of [...this.lots.values(), ...this.buildings.values()]) if (!this.edges.has(o.edge)) { const q = this.nearestEdge(o.x, o.z, 60); if (q) { o.edge = q.e.id; o.s = q.s; } }
    for (const li of this.lines.values()) for (const s of li.stops) if (!this.edges.has(s.edge)) { const q = this.nearestEdge(s.x, s.z, 40); if (q) { s.edge = q.e.id; s.s = q.s; } }
    if (!this.opt.sandbox) this.money += j.money; this.topology(); this.dirty.lots = this.dirty.buildings = true;
  }
  nodeHeight(n: RNode) { return nodeY(this.terrain, n.x, n.z); }
}
export type { Cover };
