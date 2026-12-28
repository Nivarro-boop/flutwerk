// Stündliche Stadtsimulation: Wasser, Versorgung, Bürger, Wirtschaft, Ereignisse.
import { ROADS } from '../data/roads';
import { SVC, type Cover, type Zone } from '../data/buildings';
import { MILESTONES, SCENARIOS, STAGES, TASKS, type Goal, type Metric } from '../data/progress';
import { City, DC, DN, HOURS, TICKS_HOUR, gridIdx, type Building, type Factor, type Household } from './city';
import { CELL, HALF, N } from './terrain';
import { clamp, dist, smooth } from './geom';
import { KIND, Traffic } from './traffic';

export type Weather = 'klar' | 'wolkig' | 'regen' | 'nebel' | 'sturm';
export interface Problem { key: string; title: string; why: string; fix: string; n: number; x?: number; z?: number; bad: boolean }
export interface Stats {
  tick: number; money: number; pop: number; happy: number; jobs: number; jobsFull: number; unemployed: number; edu: number; stage: number; demand: Record<Zone, number>;
  power: [number, number]; water: [number, number]; sewage: [number, number]; garbage: [number, number]; net: number; ledger: [string, number][]; goods: { made: number; used: number; export: number; import: number };
  level: number; forecast: number[]; surge: { at: number; height: number; on: boolean } | null; weather: Weather; riders: number; cars: number; jam: number; hist: { pop: number[]; money: number[]; happy: number[] };
  sandbox: boolean; won: boolean; lost: boolean; goals: { text: string; have: number; want: number }[]; daysLeft: number; tasks: { title: string; text: string; have: number; want: number; reward: number }[]; surges: number;
}
const COVERS: Cover[] = ['feuer', 'polizei', 'klinik', 'schule', 'park', 'uni'];

export class Sim {
  t: Traffic; wet = new Uint8Array(N * N); dike = new Float32Array(N * N); level = 0;
  noise: Float32Array = new Float32Array(DN * DN); dirt: Float32Array = new Float32Array(DN * DN); value = new Float32Array(DN * DN);
  comp = new Map<number, number>(); root = 0; cover = new Map<number, Record<Cover, number>>();
  demand: Record<Zone, number> = { R: 1, C: 0.3, I: 0.5, O: 0 }; ledger: Record<string, number> = {}; net = 0; happy = 55; edu = 20;
  sums = { power: [0, 0], water: [0, 0], sewage: [0, 0], garbage: [0, 0] } as Record<'power' | 'water' | 'sewage' | 'garbage', [number, number]>;
  goods = { made: 0, used: 0, export: 0, import: 0 }; hist = { pop: [] as number[], money: [] as number[], happy: [] as number[] };
  surge: { at: number; height: number } | null = null; nextSurge: number; surges = 0; weather: Weather = 'klar'; weatherEnd = 0; ridersYesterday = 0; broke = 0;
  private coverKey = ''; private roadsDirty = true; pop = 0; dikeLen = 0; wetChanged = true;

  constructor(public c: City, public traffic = true) {
    this.t = new Traffic(c); this.nextSurge = (c.opt.surgeEvery ? 4 : 9) * HOURS;
    c.onRoads = () => { this.roadsDirty = true; this.t.reset(); };
    this.t.flooded = e => this.edgeWet(e); this.t.onFire = id => { const b = c.buildings.get(id); if (b?.fire) { b.fire = 0; c.dirty.buildings = true; c.say('gut', 'Brand gelöscht', b.x, b.z); } };
    this.roads(); this.tide(); this.fields();
  }
  step() {
    this.c.tick++;
    if (this.traffic) this.t.step(0.1);
    if (this.c.tick % TICKS_HOUR === 0) this.hour();
  }

  // ── Gezeiten und Wasser ────────────────────────────────────────
  levelAt(h: number) {
    const amp = 0.95 + 0.3 * Math.cos((h / (HOURS * 14)) * Math.PI * 2); let v = amp * Math.sin((h / 12.4) * Math.PI * 2) * 0.9;
    if (this.surge) { const k = (h - this.surge.at) / 9; if (k > 0 && k < 1) v += Math.sin(k * Math.PI) * this.surgeHeight(); }
    return v;
  }
  /** Scheitelhöhe der Sturmflut, ein Sturmflutwehr hält drei Viertel ab. */
  surgeHeight() { return (this.surge?.height ?? 0) * (this.has('sperrwerk') ? 0.25 : 1); }
  has(k: string) { for (const b of this.c.buildings.values()) if (b.k === k) return true; return false; }
  private tide() {
    const h = this.c.tick / TICKS_HOUR; this.level = this.levelAt(h);
    const T = this.c.terrain.h, L = this.level, w = new Uint8Array(N * N), q: number[] = [];
    const put = (k: number) => { if (!w[k] && Math.max(T[k], this.dike[k]) < L) { w[k] = 1; q.push(k); } };
    for (let i = 0; i < N; i++) { put(i); put((N - 1) * N + i); put(i * N); put(i * N + N - 1); }
    for (let k = 0; k < N * N; k += 7) if (T[k] < -2.5) put(k);
    while (q.length) { const k = q.pop()!, x = k % N; if (x) put(k - 1); if (x < N - 1) put(k + 1); if (k >= N) put(k - N); if (k < N * (N - 1)) put(k + N); }
    for (const b of this.c.buildings.values()) { const r = SVC[b.k]?.drain; if (r && b.power && !b.dead) { const g = Math.ceil(r / CELL), ci = Math.round((b.x + HALF) / CELL), cj = Math.round((b.z + HALF) / CELL); for (let j = -g; j <= g; j++) for (let i = -g; i <= g; i++) { const k = (cj + j) * N + ci + i; if (ci + i >= 0 && ci + i < N && cj + j >= 0 && cj + j < N && i * i + j * j < g * g && T[k] > 0.1) w[k] = 0; } } }
    this.wet = w; this.wetChanged = true;
  }
  isWet(x: number, z: number) { return this.wet[clamp(Math.round((z + HALF) / CELL), 0, N - 1) * N + clamp(Math.round((x + HALF) / CELL), 0, N - 1)] === 1; }
  private edgeWet(id: number) { const cv = this.c.curves.get(id); if (!cv || this.level < 0.6) return false; for (let i = 0; i < cv.n; i++) if (cv.y[i] + 0.2 < this.level && this.isWet(cv.x[i], cv.z[i])) return true; return false; }

  // ── Netz ───────────────────────────────────────────────────────
  private roads() {
    const c = this.c; this.roadsDirty = false; this.comp.clear(); let id = 0; this.root = 0; this.coverKey = '';
    for (const n of c.nodes.values()) { if (this.comp.has(n.id)) continue; id++; const st = [n.id]; this.comp.set(n.id, id); while (st.length) { const k = st.pop()!; if (c.nodes.get(k)!.outside) this.root = id; for (const e of c.adj.get(k) ?? []) { const q = c.edges.get(e)!, o = q.a === k ? q.b : q.a; if (!this.comp.has(o)) { this.comp.set(o, id); st.push(o); } } } }
    this.dike.fill(-99); this.dikeLen = 0;
    for (const e of c.edges.values()) if (ROADS[e.type].dike) { const cv = c.curves.get(e.id)!; this.dikeLen += cv.len; const m = Math.ceil(cv.len / 2.5); for (let i = 0; i <= m; i++) { const f = (i / m) * (cv.n - 1), a = Math.min(cv.n - 2, Math.floor(f)), g = f - a, x = cv.x[a] + (cv.x[a + 1] - cv.x[a]) * g, z = cv.z[a] + (cv.z[a + 1] - cv.z[a]) * g, y = cv.y[a] + (cv.y[a + 1] - cv.y[a]) * g; if (c.terrain.height(x, z) < 0) continue; for (const [ox, oz] of [[0, 0], [4, 0], [-4, 0], [0, 4], [0, -4]]) { const k = clamp(Math.round((z + oz + HALF) / CELL), 0, N - 1) * N + clamp(Math.round((x + ox + HALF) / CELL), 0, N - 1); this.dike[k] = Math.max(this.dike[k], y); } } }
  }
  compOf(edge: number) { const e = this.c.edges.get(edge); return e ? this.comp.get(e.a) ?? 0 : 0; }
  private groupBudget(k: string) { return this.c.budget[SVC[k].group] !== undefined ? this.c.budget[SVC[k].group] / 100 : 1; }
  private covers() {
    const c = this.c; let key = JSON.stringify(c.budget); for (const b of c.buildings.values()) if (SVC[b.k]?.cover) key += b.id + (b.power && !b.dead && !b.fire ? '+' : '-'); if (key === this.coverKey) return; this.coverKey = key;
    this.cover.clear(); for (const e of c.edges.keys()) this.cover.set(e, { feuer: 0, polizei: 0, klinik: 0, schule: 0, park: 0, uni: 0 });
    for (const b of c.buildings.values()) {
      const s = SVC[b.k]; if (!s?.cover || b.dead || b.fire || !c.edges.has(b.edge)) continue; const R = s.range! * (0.6 + 0.4 * this.groupBudget(b.k)) * (b.power || s.cover === 'park' ? 1 : 0.35), D = new Map<number, number>(), e = c.edges.get(b.edge)!, q: [number, number][] = [[b.s, e.a], [c.curves.get(b.edge)!.len - b.s, e.b]];
      const mark = (id: number, d: number) => { const o = this.cover.get(id)!; o[s.cover!] = Math.min(1, Math.max(o[s.cover!], 1.25 * (1 - d / R))); }; mark(b.edge, 0);
      while (q.length) { let i = 0; for (let k = 1; k < q.length; k++) if (q[k][0] < q[i][0]) i = k; const [d, n] = q[i]; q[i] = q[q.length - 1]; q.pop(); if (d > R || D.has(n)) continue; D.set(n, d); for (const id of c.adj.get(n)!) { const L = c.curves.get(id)!.len, o = c.edges.get(id)!; mark(id, d + L / 2); q.push([d + L, o.a === n ? o.b : o.a]); } }
    }
  }
  private fields() {
    const c = this.c, n = new Float32Array(DN * DN), d = new Float32Array(DN * DN), v = this.value;
    for (const e of c.edges.values()) { const cv = c.curves.get(e.id)!, a = ROADS[e.type].noise * (2 + 26 * (this.t.load.get(e.id) ?? 0)); for (let i = 0; i < cv.n; i += 6) n[gridIdx(cv.x[i], cv.z[i])] += a; }
    for (const b of c.buildings.values()) { const k = gridIdx(b.x, b.z), s = SVC[b.k]; if (s) { n[k] += s.noise ?? 0; d[k] += s.pollution ?? 0; } else if (b.k === 'I') { const f = c.district[k] === 'hafen' ? 1.4 : 1; n[k] += 6 * f * (b.hi ? 1.6 : 1); d[k] += (b.hi ? 13 : 9) * (1.1 - b.lvl * 0.12); } else if (b.k === 'C') n[k] += 2.5; }
    const blur = (a: Float32Array, r: number, f: number) => { let s = a; for (let p = 0; p < r; p++) { const o = new Float32Array(DN * DN); for (let j = 0; j < DN; j++) for (let i = 0; i < DN; i++) { let t = s[j * DN + i] * 4, w = 4; if (i) { t += s[j * DN + i - 1]; w++; } if (i < DN - 1) { t += s[j * DN + i + 1]; w++; } if (j) { t += s[(j - 1) * DN + i]; w++; } if (j < DN - 1) { t += s[(j + 1) * DN + i]; w++; } o[j * DN + i] = (t / w) * f; } s = o; } return s; };
    this.noise = blur(n, 2, c.policy.nachtruhe ? 0.82 : 0.98); this.dirt = blur(d, 5, 1);
    for (let j = 0; j < DN; j++) for (let i = 0; i < DN; i++) { const x = i * DC + 16 - HALF, z = j * DC + 16 - HALF, k = j * DN + i, h = c.terrain.height(x, z); v[k] = clamp(24 + (h > 0.2 && c.terrain.shore(x, z, 95) ? 13 : 0) + smooth(6, 22, h) * 9 - (h < 1.2 ? 7 : 0) - Math.max(0, this.dirt[k]) * 1.5 - Math.max(0, this.noise[k] - 6) * 0.5 + (c.district[k] === 'altstadt' ? 15 : 0), 0, 100); }
    for (const b of c.buildings.values()) { const cv = this.cover.get(b.edge); if (cv) b.value = clamp(v[gridIdx(b.x, b.z)] + cv.park * 20 + cv.schule * 7 + cv.klinik * 6 + cv.polizei * 5 + cv.feuer * 4 + cv.uni * 7, 0, 100); }
  }

  /** Abgeleitete Felder nach dem Laden wiederherstellen. */
  refresh() { this.roads(); this.tide(); this.covers(); this.fields(); this.marks.clear(); for (const b of this.c.buildings.values()) if (SVC[b.k]) this.marks.add(b.k); }

  // ── Stundentakt ────────────────────────────────────────────────
  hour() {
    const c = this.c, h = Math.floor(c.tick / TICKS_HOUR), hod = h % HOURS; if (this.roadsDirty) this.roads();
    this.events(h); this.tide(); this.utilities(); this.covers(); if (h % 2 === 0) this.fields();
    this.people(hod); this.zones(); this.economy(hod);
    if (this.traffic) { this.t.hourly(); this.trips(hod); }
    else for (const b of this.homesSample(200)) { const w = c.buildings.get(b.work), a = c.buildings.get(b.home); if (w && a) { b.trip = dist(w.x, w.z, a.x, a.z) / 8 + 8; const l = this.t.transit(a, w, c.rand.next()); if (l) l.today += 2; } }
    this.progress(); if (hod === 0) this.newDay();
  }
  private homesSample(n: number) { const a = [...this.c.homes.values()], o: Household[] = []; for (let i = 0; i < n && a.length; i++) o.push(a[Math.floor(this.c.rand.next() * a.length)]); return o; }
  private events(h: number) {
    const c = this.c, r = c.rand;
    if (h >= this.weatherEnd) { const x = r.next(); this.weather = x < 0.42 ? 'klar' : x < 0.68 ? 'wolkig' : x < 0.88 ? 'regen' : 'nebel'; this.weatherEnd = h + 8 + Math.floor(r.next() * 20); }
    if (!this.surge && h >= this.nextSurge - 24) { this.surge = { at: this.nextSurge, height: 1.3 + r.next() * 1.1 + Math.min(0.7, c.day * 0.006) }; c.say('warn', `Sturmflut in ${this.nextSurge - h} Stunden, rund ${this.surgeHeight().toFixed(1).replace('.', ',')} m über Normal`); }
    if (this.surge) {
      if (h === this.surge.at) { this.weather = 'sturm'; this.weatherEnd = h + 10; c.say('warn', 'Die Sturmflut läuft auf'); }
      if (h > this.surge.at + 10) { this.surge = null; this.surges++; this.nextSurge = h + (c.opt.surgeEvery ?? 11) * HOURS + Math.floor(r.next() * 5 * HOURS); c.say('info', 'Die Sturmflut ist vorüber'); }
    }
  }
  generatorFactor(key:string) {
    const hour=this.c.hour, weather=this.weather;
    if (key==='solar') return Math.max(0, Math.sin(Math.PI*(hour-6)/12)) *
      ({klar:1,wolkig:.68,nebel:.38,regen:.29,sturm:.12})[weather];
    if (key==='wind') return weather==='sturm' ? .35 : Math.min(1,.83+.14*Math.sin(this.c.tick/165)+(weather==='regen'?.14:0));
    if (key==='gezeiten' || key==='mondkraft') return .38+.62*Math.abs(Math.cos(this.c.tick/TICKS_HOUR*2*Math.PI/12.4));
    return 1;
  }
  private utilities() {
    this.t.weatherSpeed=({klar:1,wolkig:1,regen:.84,nebel:.72,sturm:.57})[this.weather];
    const c = this.c, sum = new Map<number, Record<string, [number, number]>>(), keys = ['power', 'water', 'sewage', 'garbage'] as const, of = (k: number) => { let s = sum.get(k); if (!s) sum.set(k, (s = { power: [0, 0], water: [0, 0], sewage: [0, 0], garbage: [0, 0] })); return s; };
    const need = (b: Building): [number, number, number, number] => { const s = SVC[b.k]; if (s) return [s.power ? 0 : s.group === 'parks' ? 0.5 : 4 + s.jobs * 0.5, s.jobs * 0.2, s.jobs * 0.2, s.jobs * 0.1]; if (b.dead) return [0, 0, 0, 0]; const u = b.k === 'R' ? b.pop : b.work, i = b.k === 'I' ? 2.2 : b.k === 'R' ? 0.8 : 1.2; return [1 + u * i, 0.5 + u * (b.k === 'I' ? 1.4 : 0.9), 0.5 + u * (b.k === 'I' ? 1.3 : 0.9), u * (b.k === 'I' ? 0.9 : 0.55) * (c.policy.trennung ? 0.7 : 1)]; };
    for (const b of c.buildings.values()) { const s = of(this.compOf(b.edge)), n = need(b), d = SVC[b.k]; keys.forEach((k, i) => (s[k][1] += n[i])); if (d && !b.dead && !b.fire) for (const k of keys) if (d[k]) s[k][0] += d[k]! * (k==='power' ? this.generatorFactor(b.k) : 1) * (0.5 + 0.5 * this.groupBudget(b.k)) * (k === 'power' || b.power ? 1 : 0.2); }
    for (const k of keys) this.sums[k] = [0, 0];
    for (const s of [of(this.root)]) for (const k of keys) { this.sums[k][0] += s[k][0]; this.sums[k][1] += s[k][1]; }
    for (const b of c.buildings.values()) { const s = of(this.compOf(b.edge)); b.link = this.compOf(b.edge) === this.root; for (const k of keys) { const q = s[k], ratio = q[1] <= 0 ? 1 : q[0] / q[1]; b[k] = ratio >= 1 || (b.v % 100) / 100 < ratio; } const pop = this.pop; if (pop < 150) b.garbage = true; if (pop < 60) b.sewage = true; }
  }
  private factors(b: Building): Factor[] {
    const c = this.c, f: Factor[] = [], g = gridIdx(b.x, b.z), cv = this.cover.get(b.edge), home = b.k === 'R', add = (n: string, v: number) => { v = Math.round(v); if (v) f.push([n, v]); };
    if (!b.link) add('Kein Straßenanschluss zum Festland', -45); if (!b.power) add('Kein Strom', -28); if (!b.water) add('Kein Wasser', -24); if (!b.sewage) add('Abwasser staut sich', -14); if (!b.garbage) add('Müll bleibt liegen', -12);
    if (b.flood > 0.05) add('Hochwasser im Haus', -30); if (b.dmg > 5) add('Gebäudeschäden', -b.dmg * 0.3);
    const need = smooth(80, 900, this.pop), dirt = this.dirt[g], noise = this.noise[g];
    if (cv) { if (home) { add('Parks in der Nähe', cv.park * 14); add(cv.schule > 0.3 ? 'Schule erreichbar' : 'Keine Schule', cv.schule > 0.3 ? 5 : -7 * need); add(cv.klinik > 0.3 ? 'Ärzte erreichbar' : 'Keine Ärzte', cv.klinik > 0.3 ? 6 : -9 * need); }
      add(cv.polizei > 0.3 ? 'Sichere Gegend' : 'Unsichere Gegend', cv.polizei > 0.3 ? 4 : -8 * smooth(450, 2500, this.pop)); if (cv.feuer < 0.3) add('Keine Feuerwehr', -4 * need); }
    add('Steuern', (9 - c.tax[b.k as Zone]) * 2.6); if (dirt > 3) add('Schmutzige Luft', -Math.min(28, dirt * 1.5) * (home ? 1 : b.k === 'I' ? 0 : 0.5)); if (noise > 9) add('Lärm', -Math.min(16, (noise - 9) * 0.6) * (home ? 1 : 0.3));
    if (c.district[g] === 'garten') add('Gartenviertel', 8); let w = 0; for (const k of ['oper', 'leuchtturm', 'gaerten', 'mondkraft', 'uni']) if (this.marks.has(k)) w += SVC[k].happy ?? 0; add('Stolz auf die Stadt', w);
    if (!home) { add(b.k === 'O' ? 'Fachkräfte' : 'Personal', b.work >= b.jobs * 0.7 ? 8 : -14 * (1 - b.work / Math.max(1, b.jobs))); if (b.k === 'C') { const q = this.pop * 0.16 / Math.max(1, this.jobsBy.C); add(q > 0.8 ? 'Genug Kundschaft' : 'Zu wenig Kundschaft', q > 0.8 ? 6 : -18 * (1 - q)); } }
    return f;
  }
  marks = new Set<string>(); jobsBy: Record<Zone, number> = { R: 0, C: 0, I: 0, O: 0 };
  private people(hod: number) {
    const c = this.c, r = c.rand, by = new Map<number, Household[]>(); this.marks.clear(); this.jobsBy = { R: 0, C: 0, I: 0, O: 0 };
    for (const b of c.buildings.values()) { b.work = 0; if (SVC[b.k]) this.marks.add(b.k); else { const cap = c.capacity(b); b.cap = cap; b.jobs = b.k === 'R' || b.dead ? 0 : cap; if (!b.dead) this.jobsBy[b.k as Zone] += b.jobs; } }
    for (const h of c.homes.values()) { if (!c.buildings.has(h.home)) { c.homes.delete(h.id); continue; } const w = c.buildings.get(h.work); if (w && !w.dead) w.work++; else h.work = 0; let a = by.get(h.home); if (!a) by.set(h.home, (a = [])); a.push(h); }
    // Offene Stellen vermitteln
    const open: Building[] = []; for (const b of c.buildings.values()) if (b.jobs > b.work && !b.dead && b.link) open.push(b);
    let unemployed = 0;
    for (const h of c.homes.values()) if (!h.work) {
      const a = c.buildings.get(h.home)!; let best: Building | null = null, bd = 1e9;
      for (let i = 0; i < 6 && open.length; i++) { const b = open[Math.floor(r.next() * open.length)]; if (b.work >= b.jobs || (b.k === 'O' && h.edu < 1) || this.compOf(b.edge) !== this.compOf(a.edge)) continue; const d = dist(a.x, a.z, b.x, b.z) * (b.k === 'O' && h.edu > 0 ? 0.5 : 1); if (d < bd) { bd = d; best = b; } }
      if (best) { h.work = best.id; best.work++; h.trip = dist(a.x, a.z, best.x, best.z) / 8 + 8; } else unemployed++;
    }
    this.unemployed = unemployed; let hs = 0, hp = 0, ed = 0, pop = 0;
    for (const b of [...c.buildings.values()]) {
      b.age++; const l = this.level - b.y - 0.15; b.flood = l > 0 && this.isWet(b.x, b.z) ? l : 0;
      if (b.flood > 0.05) { b.dmg = Math.min(100, b.dmg + b.flood * 9); if (b.flood > 0.3 && b.dmg < 14) c.say('warn', 'Wasser dringt in Häuser ein', b.x, b.z); } else b.dmg = Math.max(0, b.dmg - 0.8);
      this.blaze(b); if (!c.buildings.has(b.id)) continue; if (SVC[b.k]) continue;
      b.f = this.factors(b); let s = 58; for (const q of b.f) s += q[1];
      if (b.k === 'R') {
        const a = by.get(b.id) ?? []; let idle = 0, tr = 0, wk = 0; for (const h of a) { if (!h.work) idle++; else { tr += h.trip; wk++; } }
        if (a.length) { const i = idle / a.length; if (i > 0.05) { const v = -Math.round(i * 22); b.f.push(['Arbeit fehlt', v]); s += v; } if (wk) { const t = tr / wk, v = t < 45 ? 4 : -Math.round(Math.min(22, (t - 70) / 7)); if (v > 0 || v < -1) { b.f.push([v > 0 ? 'Kurzer Arbeitsweg' : 'Langer Arbeitsweg', v]); s += v; } } }
        b.hap += (clamp(s, 0, 100) - b.hap) * 0.12;
        b.pop = 0; for (const h of a) b.pop += h.n;
        if (b.hap < 28 && a.length && r.next() < 0.35) { const h = a.pop()!; c.homes.delete(h.id); b.pop -= h.n; }
        else if (!b.dead && b.pop < b.cap && b.hap > 34 && b.link && !b.fire && b.flood <= 0) { let k = Math.ceil(b.cap * 0.12 * this.demand.R); while (k-- > 0 && b.pop < b.cap && this.demand.R > 0.03) { const n = Math.min(b.cap - b.pop, 1 + Math.floor(r.next() * 3.6)), h: Household = { id: c.nextId++, home: b.id, work: 0, n, kids: n > 2 ? n - 2 : 0, edu: r.next() < 0.25 ? 1 : 0, age: 22 + Math.floor(r.next() * 45), seed: Math.floor(r.next() * 1e6), trip: 30, mode: 0 }; c.homes.set(h.id, h); b.pop += n; } }
        const cv = this.cover.get(b.edge); if (cv && hod === 6) for (const h of a) { if (h.edu < 1 && cv.schule > 0.2 && r.next() < 0.14 * cv.schule) h.edu = 1; else if (h.edu === 1 && cv.uni > 0.1 && r.next() < 0.1 * cv.uni) h.edu = 2; }
        for (const h of a) ed += h.edu >= 2 ? h.n : h.edu ? h.n * 0.6 : 0; pop += b.pop; hs += b.hap * b.pop; hp += b.pop;
      } else b.hap += (clamp(s, 0, 100) - b.hap) * 0.12;
      const empty = b.k === 'R' ? b.pop === 0 : b.work === 0; b.bad = (empty && b.age > 30) || b.hap < 18 ? b.bad + 1 : Math.max(0, b.bad - 2);
      if (!b.dead && b.bad > 48) { b.dead = true; c.dirty.buildings = true; } else if (b.dead && b.bad > 96) { c.delBuilding(b.id); continue; } else if (b.dead && b.hap > 45 && b.bad < 60) { b.dead = false; b.bad = 0; c.dirty.buildings = true; }
      const max = c.district[gridIdx(b.x, b.z)] === 'altstadt' && b.hi ? 2 : 5, th = [0, 30, 42, 54, 66][b.lvl] ?? 999;
      if (!b.dead && b.lvl < max && b.age > 20 * b.lvl && b.hap > 58 && b.value > th && (b.k === 'R' ? b.pop > b.cap * 0.8 : b.work > b.jobs * 0.7) && r.next() < 0.06) { b.lvl++; b.age = 0; c.dirty.buildings = true; }
    }
    this.pop = pop; this.happy = hp ? hs / hp : 55; this.edu = pop ? (ed / pop) * 100 : 0;
  }
  unemployed = 0;
  private blaze(b: Building) {
    const c = this.c, r = c.rand, cv = this.cover.get(b.edge)?.feuer ?? 0;
    if (b.fire) {
      b.fire++; b.dmg = Math.min(100, b.dmg + 7); if (r.next() < cv * 0.22) { b.fire = 0; c.dirty.buildings = true; return; }
      if (b.fire > 5 && r.next() < 0.12) for (const id of c.bGrid.near(b.x, b.z, 26)) { const o = c.buildings.get(id)!; if (o !== b && !o.fire && dist(o.x, o.z, b.x, b.z) < 30 && r.next() < 0.25) this.ignite(o); }
      if (b.fire > 14) { c.say('warn', (SVC[b.k]?.name ?? 'Ein Haus') + ' ist abgebrannt', b.x, b.z); c.delBuilding(b.id); }
    } else if (this.pop > 250 && b.age > 24 && r.next() < 0.000035 * (b.k === 'I' ? 3 : 1) * (this.weather === 'regen' ? 0.3 : 1) * (1.4 - cv)) this.ignite(b);
  }
  ignite(b: Building) {
    b.fire = 1; const c = this.c; c.dirty.buildings = true; c.say('warn', 'Es brennt: ' + (SVC[b.k]?.name ?? 'Wohn- oder Geschäftshaus'), b.x, b.z);
    if (!this.traffic) return; let best: Building | null = null, bd = 1e9; for (const o of c.buildings.values()) if (SVC[o.k]?.cover === 'feuer' && !o.dead && !o.fire && o.power) { const d = dist(o.x, o.z, b.x, b.z); if (d < bd) { bd = d; best = o; } } if (best && bd < 1400) this.t.spawn(KIND.fire, best.edge, best.s, b.edge, b.s, { fire: b.id });
  }
  private zones() {
    const c = this.c, r = c.rand, J = this.jobsBy, pop = this.pop, work = c.homes.size; let svc = 0, full = 0, vac = 0; for (const b of c.buildings.values()) { if (SVC[b.k]) svc += b.jobs; full += b.work; if (b.k === 'R' && !b.dead) vac += b.cap - b.pop; }
    const jobs = J.C + J.I + J.O + svc, open = jobs - full, mood = (this.happy - 55) / 90;
    this.demand.R = clamp(0.45 + (open - this.unemployed * 1.1) / (24 + work * 0.2) + mood - (c.tax.R - 9) * 0.05 - vac / (60 + pop * 0.15) * 0.5, 0, 1);
    const want = (w: number, have: number, z: Zone) => clamp((w - have) / (8 + w * 0.12) + (this.unemployed / Math.max(20, work)) * 0.8 - (c.tax[z] - 9) * 0.05, 0, 1) * (open > 20 + work * 0.25 ? 0.15 : 1);
    this.demand.C = want(6 + work * 0.36, J.C, 'C'); const office = c.unlocked(3) ? Math.min(0.42, this.edu * 0.007) : 0;
    this.demand.I = want(18 + work * (0.68 - office), J.I, 'I'); this.demand.O = c.unlocked(3) ? want(work * office, J.O, 'O') : 0;
    const free: Record<Zone, number[]> = { R: [], C: [], I: [], O: [] }; for (const l of c.lots.values()) if (l.zone && !l.b && this.compOf(l.edge) === this.root) free[l.zone].push(l.id);
    const P = this.sums, okP = P.power[0] > P.power[1] * 1.02 + 2, okW = P.water[0] > P.water[1] * 1.02 + 1; this.blocked = !okP ? 'Strom' : !okW ? 'Wasser' : '';
    if (!okP || !okW) return;
    for (const z of ['R', 'C', 'I', 'O'] as Zone[]) {
      let n = Math.min(10, Math.ceil(this.demand[z] * (1.4 + pop / 900) - 0.12));
      while (n-- > 0 && free[z].length) {
        const l = c.lots.get(free[z][Math.floor(r.next() * free[z].length)])!; if (l.b || this.isWet(l.x, l.z)) continue;
        let lots = [l.id], x = l.x, zz = l.z, w = 15; if (l.hi) for (const id of c.lotGrid.near(l.x, l.z, 12)) { const o = c.lots.get(id)!; if (o !== l && o.edge === l.edge && o.side === l.side && o.zone === z && o.hi && !o.b && Math.abs(Math.abs(o.s - l.s) - 16) < 0.8 && Math.abs(Math.sin(o.rot - l.rot)) < 0.06) { lots = [l.id, o.id]; x = (l.x + o.x) / 2; zz = (l.z + o.z) / 2; w = 31; break; } }
        c.putBuilding(c.make(z, { x, z: zz, rot: l.rot, w, d: 23 }, l.edge, l.s, lots, l.hi)); if (c.policy.pfahl && !c.opt.sandbox) c.money -= 250;
      }
    }
  }
  blocked = '';
  private economy(hod: number) {
    const c = this.c, L: Record<string, number> = {}, add = (k: string, v: number) => (L[k] = (L[k] ?? 0) + v); let made = 0, used = 0;
    for (const b of c.buildings.values()) {
      const s = SVC[b.k]; if (s) { add(s.group === 'energie' ? 'Energie' : s.group === 'wasser' ? 'Wasser und Müll' : s.group === 'gross' ? 'Großprojekte' : s.group === 'parks' ? 'Parks' : 'Dienste', -s.upkeep * this.groupBudget(b.k)); continue; }
      if (b.dead) continue; const d = c.district[gridIdx(b.x, b.z)], g = d === 'garten' ? 0.85 : 1, q = 0.75 + b.lvl * 0.13, ok = b.power && b.flood <= 0 ? 1 : 0.3;
      if (b.k === 'R') add('Steuern Wohnen', b.pop * 2.3 * (c.tax.R / 9) * q * g); else if (b.k === 'C') { add('Steuern Gewerbe', b.work * 5.6 * (c.tax.C / 9) * q * g * ok * (c.policy.nachtruhe ? 0.92 : 1)); used += b.work * 1.1; } else if (b.k === 'I') { const m = b.work * 1.5 * ok * (d === 'hafen' ? 1.25 : 1); made += m; add('Steuern Industrie', b.work * 5.2 * (c.tax.I / 9) * q * g * ok * (d === 'hafen' ? 1.25 : 1)); } else add('Steuern Büro', b.work * 7.2 * (c.tax.O / 9) * q * g * ok * (d === 'technik' ? 1.25 : 1));
    }
    const ex = Math.max(0, made - used), im = Math.max(0, used - made); this.goods = { made, used, export: ex, import: im }; add('Warenexport', ex * 1.6 * (this.marks.has('hafen') ? 2 : 1)); add('Warenimport', -im * 1.3);
    let road = 0; for (const e of c.edges.values()) if (!c.nodes.get(e.a)!.outside) road += c.curves.get(e.id)!.len * ROADS[e.type].upkeep; add('Straßen', -road * (c.budget.verkehr / 100));
    let ln = 0; for (const l of c.lines.values()) ln += l.cars * { bus: 45, tram: 110, faehre: 85 }[l.kind]; add('Nahverkehr', -ln * (c.budget.verkehr / 100)); if (!c.policy.freifahrt) add('Fahrkarten', this.ridersYesterday * 0.9); if (c.policy.trennung) add('Mülltrennung', -this.pop * 0.15);
    add('Verwaltung', -this.pop * (0.4 + 3.4 * smooth(400, 11000, this.pop)));
    for (const l of c.loans) add('Kreditraten', -Math.min(l.left, l.perDay));
    for (const l of c.loans) l.left -= l.perDay / HOURS; c.loans = c.loans.filter(l => l.left > 0.5);
    this.ledger = L; this.net = Object.values(L).reduce((a, b) => a + b, 0); if (!c.opt.sandbox) c.money += this.net / HOURS;
    if (hod === 12 && c.money < 0 && !c.opt.sandbox) { this.broke++; c.say('warn', this.broke > 14 ? 'Die Stadt ist zahlungsunfähig' : 'Die Stadtkasse ist leer'); if (this.broke > 14) c.lost = true; } else if (c.money > 0) this.broke = 0;
  }
  private trips(hod: number) {
    const rush = [0.1, 0.05, 0.05, 0.05, 0.2, 0.5, 1, 1.2, 1, 0.6, 0.5, 0.6, 0.7, 0.6, 0.6, 0.8, 1.1, 1.2, 0.9, 0.7, 0.5, 0.4, 0.3, 0.2][hod], n = Math.min(210, Math.ceil(this.c.homes.size * 0.05 * rush));
    for (const h of this.homesSample(n)) this.t.commute(h, hod < 13);
    const I = [...this.c.buildings.values()].filter(b => (b.k === 'I' || b.k === 'C') && b.work && b.link), out = [...this.c.edges.values()].find(e => this.c.nodes.get(e.a)!.outside || this.c.nodes.get(e.b)!.outside);
    for (let i = 0; i < Math.min(26, I.length * 0.025 * (0.4 + rush)); i++) { const a = I[Math.floor(this.c.rand.next() * I.length)], b = I[Math.floor(this.c.rand.next() * I.length)]; if (out && this.c.rand.next() < 0.5) { const o = this.c.nodes.get(out.a)!.outside ? 2 : this.c.curves.get(out.id)!.len - 2; if (this.c.rand.next() < 0.5) this.t.plan(KIND.truck, out.id, o, a.edge, a.s); else this.t.plan(KIND.truck, a.edge, a.s, out.id, o); } else if (a !== b) this.t.plan(KIND.truck, a.edge, a.s, b.edge, b.s); }
  }
  private newDay() {
    let r = 0; for (const l of this.c.lines.values()) { l.riders = l.today; r += l.today; l.today = 0; } this.ridersYesterday = r;
    this.hist.pop.push(this.pop); this.hist.money.push(Math.round(this.c.money)); this.hist.happy.push(Math.round(this.happy)); for (const a of Object.values(this.hist)) if (a.length > 120) a.shift();
  }

  // ── Fortschritt ────────────────────────────────────────────────
  metric(m: Metric): number {
    const c = this.c, cnt = (f: (b: Building) => boolean) => { let n = 0; for (const b of c.buildings.values()) if (f(b)) n++; return n; };
    switch (m) {
      case 'pop': return this.pop; case 'happy': return this.pop > 100 ? this.happy : 0; case 'money': return c.money; case 'jobs': return c.homes.size - this.unemployed; case 'stage': return c.stage; case 'income': return this.net; case 'edu': return this.edu; case 'transit': return this.ridersYesterday;
      case 'export': return this.goods.export; case 'parks': return cnt(b => SVC[b.k]?.group === 'parks'); case 'dikes': return this.dikeLen; case 'surges': return this.pop > 0 ? this.surges : 0; case 'landmarks': return cnt(b => SVC[b.k]?.group === 'gross'); case 'days': return c.day;
      case 'clean': { const h = cnt(b => b.k === 'R'); return h > 20 ? (100 * cnt(b => b.k === 'R' && this.dirt[gridIdx(b.x, b.z)] < 3)) / h : 0; }
    }
  }
  private progress() {
    const c = this.c;
    while (c.stage < STAGES.length - 1 && this.pop >= STAGES[c.stage + 1].pop) { c.stage++; const s = STAGES[c.stage]; if (!c.opt.sandbox) c.money += s.reward; c.say('gut', `Stadtstufe erreicht: ${s.name}. Prämie ${s.reward.toLocaleString('de-DE')} €`); }
    while (c.milestonesDone < MILESTONES.length && this.pop >= MILESTONES[c.milestonesDone].pop) { const m = MILESTONES[c.milestonesDone++]; if (!c.opt.sandbox) c.money += m.reward; c.say('gut', `Meilenstein erreicht: ${m.name} (${m.pop.toLocaleString('de-DE')} Einwohner). +${m.reward.toLocaleString('de-DE')} €`); }
    for (const i of [...c.taskList]) if (this.metric(TASKS[i].goal.m) >= TASKS[i].goal.v) { c.taskList = c.taskList.filter(k => k !== i); c.doneTasks.push(i); if (!c.opt.sandbox) c.money += TASKS[i].reward; c.say('gut', `Auftrag erfüllt: ${TASKS[i].title}. +${TASKS[i].reward.toLocaleString('de-DE')} €`); const n = TASKS.findIndex((_, k) => !c.doneTasks.includes(k) && !c.taskList.includes(k)); if (n >= 0) c.taskList.push(n); }
    const sc = this.scenario(); if (sc && !c.won && !c.lost) { if (sc.goals.every(g => this.metric(g.m) >= g.v)) { c.won = true; c.say('gut', `Szenario geschafft: ${sc.name}`); } else if (c.day >= sc.days) c.lost = true; }
  }
  scenario() { return SCENARIOS.find(s => s.key === this.c.opt.scenario); }
  /** Berater: erklärt die größten Probleme mit Ursache und Lösung. */
  problems(): Problem[] {
    const c = this.c, o: Problem[] = [], add = (key: string, title: string, why: string, fix: string, l: { x: number; z: number }[] | number, bad = true) => { const n = typeof l === 'number' ? l : l.length; if (n) { const p = typeof l === 'number' ? undefined : l[Math.floor(l.length / 2)]; o.push({ key, title, why, fix, n, x: p?.x, z: p?.z, bad }); } };
    const B = [...c.buildings.values()], z = B.filter(b => !SVC[b.k] && !b.dead), S = this.sums, f = (n: number) => Math.round(n).toLocaleString('de-DE'), zoned = [...c.lots.values()].filter(l => l.zone).length;
    if (c.edges.size < 2) add('start', 'Noch keine Straßen', 'Häuser entstehen nur an Straßen, die mit der Schnellstraße verbunden sind.', 'Zieh eine Straße vom Ende der Schnellstraße ins Land.', 1, false); else if (!zoned) add('zone', 'Noch keine Zonen', 'Entlang der Straßen liegen freie Grundstücke.', 'Male Wohnen, etwas Gewerbe und Industrie an die Straßen.', 1, false);
    if (this.blocked === 'Strom') add('power', 'Strom reicht nicht', `Erzeugt ${f(S.power[0])}, gebraucht ${f(S.power[1])}. Ohne Reserve baut niemand.`, 'Stell ein Windrad oder ein größeres Kraftwerk an eine Straße.', 1); if (S.water[0] <= S.water[1] * 1.02 + 1) add('water', 'Wasser reicht nicht', `Gefördert ${f(S.water[0])}, gebraucht ${f(S.water[1])}. Ohne Reserve baut niemand.`, 'Bau einen Brunnen oder ein Wasserwerk am Ufer.', 1);
    add('link', 'Häuser ohne Anschluss', 'Kein Straßenweg führt von hier zum Festland.', 'Verbinde die Straße mit dem übrigen Netz.', z.filter(b => !b.link)); add('sewage', 'Abwasser staut sich', `Klärung ${f(S.sewage[0])}, Anfall ${f(S.sewage[1])}.`, 'Bau einen Klärteich oder ein Klärwerk.', z.filter(b => !b.sewage)); add('garbage', 'Müll bleibt liegen', `Entsorgt ${f(S.garbage[0])}, Anfall ${f(S.garbage[1])}.`, 'Bau eine Deponie abseits der Wohnhäuser.', z.filter(b => !b.garbage));
    add('fire', 'Es brennt', 'Feuer greift auf Nachbarn über.', 'Bau eine Feuerwache in Reichweite und halte Straßen frei.', B.filter(b => b.fire)); add('flood', 'Häuser unter Wasser', `Der Pegel steht bei ${this.level.toFixed(1).replace('.', ',')} m, diese Häuser liegen tiefer.`, 'Zieh eine Deichstraße zwischen Wasser und Häuser. Pumpwerke helfen im Umkreis.', B.filter(b => b.flood > 0.05));
    const jam = [...c.edges.values()].filter(e => (this.t.slow.get(e.id) ?? 0) > 0.55 && (this.t.load.get(e.id) ?? 0) > 0.25).map(e => { const cv = c.curves.get(e.id)!, i = cv.n >> 1; return { x: cv.x[i], z: cv.z[i] }; }); add('jam', 'Stau', 'Hier kommen mehr Autos an, als die Kreuzung schafft.', 'Bau die Straße aus, stell die Kreuzung um, schaffe einen zweiten Weg oder eine Buslinie.', jam);
    if (this.unemployed > 15 + c.homes.size * 0.12) add('work', 'Arbeit fehlt', `${f(this.unemployed)} Haushalte suchen eine Stelle.`, 'Weise Gewerbe, Industrie oder Büros aus.', 1); add('staff', 'Betriebe suchen Personal', 'Zu wenige Arbeitskräfte erreichen diese Betriebe. Büros brauchen Schulbildung.', 'Mehr Wohnraum ausweisen, Schulen bauen.', z.filter(b => b.k !== 'R' && b.age > 40 && b.work < b.jobs * 0.35));
    if (this.net < 0 && this.pop > 60) { const w = Object.entries(this.ledger).sort((a, b) => a[1] - b[1])[0]; add('money', 'Minus in der Kasse', `Der größte Posten ist „${w[0]}“ mit ${f(w[1])} € am Tag.`, 'Mehr Steuerzahler anlocken, Budgets senken oder Steuern leicht anheben.', 1); }
    const why = new Map<string, Building[]>(); for (const b of z) if (b.k === 'R' && b.hap < 45) { const w = [...b.f].sort((p, q) => p[1] - q[1])[0]; if (w && w[1] < -5 && !/Strom|Wasser|Abwasser|Müll|Festland|Hoch/.test(w[0])) { let a = why.get(w[0]); if (!a) why.set(w[0], (a = [])); a.push(b); } }
    const tip: Record<string, string> = { 'Schmutzige Luft': 'Halte Industrie, Deponie und Gaskraft von Wohnhäusern fern. Parks und höhere Industriestufen helfen.', 'Lärm': 'Leite Durchgangsverkehr um oder nutze Wohnwege.', 'Keine Ärzte': 'Bau ein Ärztehaus in der Nähe.', 'Keine Schule': 'Bau eine Schule in der Nähe.', 'Unsichere Gegend': 'Bau einen Polizeiposten.', 'Arbeit fehlt': 'Weise mehr Gewerbe oder Industrie aus.', 'Langer Arbeitsweg': 'Bring Arbeit näher an die Wohnungen oder richte eine Linie ein.', 'Steuern': 'Senk die Steuer für Wohnen.' }; for (const [k, l] of why) add('u' + k, 'Unzufriedene Bewohner', `Häufigster Grund: ${k}.`, tip[k] ?? 'Klick ein Haus an, um alle Gründe zu sehen.', l);
    add('dead', 'Verlassene Gebäude', 'Sie standen zu lange leer oder ihre Bewohner waren zu unzufrieden.', 'Behebe die Ursache oder reiß sie ab.', B.filter(b => b.dead)); return o;
  }
  stats(): Stats {
    const c = this.c, h = c.tick / TICKS_HOUR, sc = this.scenario(), g = (q: Goal) => ({ text: q.text, have: this.metric(q.m), want: q.v }); let jam = 0, n = 0; for (const v of this.t.slow.values()) if (v > 0.02) { jam += v; n++; }
    let jobs = 0, full = 0; for (const b of c.buildings.values()) { jobs += b.jobs; full += b.work; } let riders = this.ridersYesterday; if (!riders) for (const l of c.lines.values()) riders += l.today;
    return { tick: c.tick, money: c.money, pop: this.pop, happy: this.happy, jobs, jobsFull: full, unemployed: this.unemployed, edu: this.edu, stage: c.stage, demand: { ...this.demand }, power: this.sums.power, water: this.sums.water, sewage: this.sums.sewage, garbage: this.sums.garbage, net: this.net, ledger: Object.entries(this.ledger), goods: this.goods, level: this.levelAt(h), forecast: Array.from({ length: 49 }, (_, i) => this.levelAt(h + i / 2)), surge: this.surge ? { ...this.surge, height: this.surgeHeight(), on: h >= this.surge.at } : null, weather: this.weather, riders, cars: this.t.cars.length + this.t.ships.length, jam: n ? jam / n : 0, hist: this.hist, sandbox: c.opt.sandbox, won: c.won, lost: c.lost, goals: sc ? sc.goals.map(g) : [], daysLeft: sc ? sc.days - c.day : 0, tasks: c.taskList.map(i => ({ title: TASKS[i].title, reward: TASKS[i].reward, ...g(TASKS[i].goal) })), surges: this.surges };
  }
}
