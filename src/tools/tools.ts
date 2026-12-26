// Werkzeuge: übersetzen Maus und Tastatur in Baubefehle und zeigen die Vorschau.
import { ROADS, type RoadType } from '../data/roads';
import { DISTRICTS, SVC, ZONES, type District, type Zone } from '../data/buildings';
import type { Cmd, LineKind, Stop } from '../sim/city';
import type { CityView } from '../render/cityview';
import { curveAt, dist, WET, type P } from '../sim/geom';

export type Tool = { k: 'zeiger' } | { k: 'strasse'; type: RoadType; curve: boolean } | { k: 'ausbau'; type: RoadType } | { k: 'kreuzung' } | { k: 'zone'; zone: Zone | null; hi: boolean; r: number } | { k: 'bau'; key: string } | { k: 'viertel'; d: District | null } | { k: 'linie'; kind: LineKind } | { k: 'abriss' };
export interface ToolHost { cmd(c: Cmd): void; tip(t: string | null, bad?: boolean): void; pick(): number; inspect(id: number): void; sandbox(): boolean; money(): number }
const eur = (v: number) => Math.round(v).toLocaleString('de-DE') + ' €';

export class Tools {
  tool: Tool = { k: 'zeiger' }; private a: P | null = null; private c: P | null = null; private stops: Stop[] = []; private stroke = 1; private down = false; private last: P | null = null; private p: P | null = null; private dirty = true;
  constructor(private v: CityView, private h: ToolHost) {}
  set(t: Tool) { this.tool = t; this.a = this.c = null; this.stops = []; this.down = false; this.dirty = true; this.v.showLots = t.k === 'zone'; this.v.buildLots(); this.v.showDistricts(t.k === 'viertel'); if (t.k === 'zeiger') { this.v.clearGhost(); this.h.tip(null); } }
  /** Bricht einen Schritt ab. false, wenn nichts mehr abzubrechen war. */
  cancel() { if (this.c) { this.c = null; this.dirty = true; return true; } if (this.a) { this.a = null; this.dirty = true; return true; } if (this.stops.length) { this.stops.pop(); this.dirty = true; return true; } return false; }
  finish() { if (this.tool.k === 'linie') { this.h.cmd({ t: 'line', kind: this.tool.kind, stops: this.stops }); this.stops = []; this.dirty = true; } }
  /** Rastet auf Knoten, Straßen und rechte Winkel ein. */
  private snap(p: P): P & { on: boolean } {
    const m = this.v.mirror, n = m.nearestNode(p.x, p.z, 14); if (n) return { x: n.x, z: n.z, on: true }; const e = m.nearestEdge(p.x, p.z, 11); if (e) { const q = curveAt(m.curves.get(e.e.id)!, e.s); return { x: q.x, z: q.z, on: true }; }
    const s = this.c ?? this.a; if (s && !this.c) { const near = m.nearestEdge(s.x, s.z, 6), base = near ? (() => { const q = curveAt(m.curves.get(near.e.id)!, near.s); return Math.atan2(q.dz, q.dx); })() : 0, w = Math.atan2(p.z - s.z, p.x - s.x) - base, k = Math.round(w / (Math.PI / 4)) * (Math.PI / 4); if (Math.abs(w - k) < 0.1) { const L = Math.hypot(p.x - s.x, p.z - s.z); return { x: s.x + Math.cos(k + base) * L, z: s.z + Math.sin(k + base) * L, on: false }; } } return { ...p, on: false };
  }
  move(p: P | null) { this.p = p; this.dirty = true; if (this.down && p && this.last && dist(p.x, p.z, this.last.x, this.last.z) > 6) this.brush(p); }
  private brush(p: P) { this.last = p; const t = this.tool; if (t.k === 'zone') this.h.cmd({ t: 'zone', x: p.x, z: p.z, r: t.r, zone: t.zone, hi: t.hi, stroke: this.stroke }); if (t.k === 'viertel') this.h.cmd({ t: 'district', x: p.x, z: p.z, r: 60, d: t.d }); }
  release() { this.down = false; }
  press() {
    const p = this.p, t = this.tool, m = this.v.mirror; if (t.k === 'zeiger') { this.h.inspect(this.h.pick()); return; } if (!p) return; this.dirty = true;
    if (t.k === 'zone' || t.k === 'viertel') { this.stroke = Date.now(); this.down = true; this.brush(p); return; }
    if (t.k === 'strasse') { const q = this.snap(p), s = { x: q.x, z: q.z }; if (!this.a) { if (!ROADS[t.type].dike && m.terrain.height(s.x,s.z)<WET) return this.h.tip('Startpunkt an Land wählen',true); this.a = s; return; } if (t.curve && !this.c) { this.c = { ...p }; return; } const c = this.c ?? { x: (this.a.x + s.x) / 2, z: (this.a.z + s.z) / 2 }; const plan = m.planRoad(this.a,c,s,t.type);
      if (plan.error || (!this.h.sandbox() && plan.cost > this.h.money())) return this.h.tip(plan.error ?? 'Dafür fehlt Geld',true);
      this.h.cmd({ t: 'road', a: this.a, c, b: s, type: t.type }); this.a = q.on ? null : s; this.c = null; return; }
    if (t.k === 'bau') { this.h.cmd({ t: 'place', key: t.key, x: p.x, z: p.z }); return; }
    if (t.k === 'ausbau') { const e = m.nearestEdge(p.x, p.z, 14); if (e) this.h.cmd({ t: 'upgrade', edge: e.e.id, type: t.type }); return; }
    if (t.k === 'kreuzung') { const n = m.nearestNode(p.x, p.z, 22); if (n) this.h.cmd({ t: 'ctrl', node: n.id }); return; }
    if (t.k === 'abriss') { const b = this.h.pick(); if (b) { this.h.cmd({ t: 'raze', what: 'building', id: b }); return; } const e = m.nearestEdge(p.x, p.z, 14); if (e) this.h.cmd({ t: 'raze', what: 'edge', id: e.e.id }); return; }
    if (t.k === 'linie') { const s = this.stop(p, t.kind); if (typeof s === 'string') return; const f = this.stops[0]; if (f && this.stops.length > 1 && dist(f.x, f.z, s.x, s.z) < 12) this.finish(); else if (!this.stops.some(o => dist(o.x, o.z, s.x, s.z) < 12)) this.stops.push(s); }
  }
  private stop(p: P, kind: LineKind): Stop | string {
    const m = this.v.mirror; if (kind === 'faehre') { let b = null, bd = 60; for (const o of m.buildings.values()) if (o.k === 'anleger') { const d = dist(o.x, o.z, p.x, p.z); if (d < bd) { bd = d; b = o; } } return b ? { edge: b.edge, s: b.s, x: b.x, z: b.z, b: b.id } : 'Klick auf einen Fähranleger'; }
    const e = m.nearestEdge(p.x, p.z, 16, q => (kind === 'tram' ? q.type === 'allee' : q.type !== 'schnell')); if (!e) return kind === 'tram' ? 'Tramhalte brauchen eine Allee' : 'Klick auf eine Straße'; const q = curveAt(m.curves.get(e.e.id)!, e.s); return { edge: e.e.id, s: e.s, x: q.x, z: q.z };
  }
  refresh() { this.dirty = true; }
  draw() {
    if (!this.dirty) return; this.dirty = false; const t = this.tool, v = this.v, p = this.p; if (t.k === 'zeiger') return; v.clearGhost(); if (!p) return this.h.tip(null); const m = v.mirror, poor = (c: number) => !this.h.sandbox() && c > this.h.money();
    if (t.k === 'strasse') { const q = this.snap(p); v.ghostDot(q.x, q.z, ROADS[t.type].w / 2 + 2, q.on ? '#f7d774' : '#7fe0c8'); if (!this.a) return this.h.tip('Startpunkt wählen'); const curve = t.curve && !this.c ? { x: (this.a.x + q.x) / 2, z: (this.a.z + q.z) / 2 } : this.c ?? { x: (this.a.x + q.x) / 2, z: (this.a.z + q.z) / 2 }, L = dist(this.a.x, this.a.z, q.x, q.z); if (L < 3) return; const {cost,cv,span,error} = m.planRoad(this.a, curve, q, t.type);
      const bad = !!error || poor(cost), bend = t.curve && !this.c;
      v.ghostRoad(this.a, curve, q, t.type, !bad,cv);
      this.h.tip(bend ? 'Bogen setzen' : error ?? [Math.round(cv.len)+' m', span ? 'Brücke '+Math.round(span)+' m' : '', eur(cost), poor(cost) ? 'Zu wenig Geld' : ''].filter(Boolean).join(' · '), !bend && bad); return; }
    if (t.k === 'zone') { v.ghostBrush(p.x, p.z, t.r + 6, t.zone ? ZONES[t.zone].color : '#f3ecdc'); return this.h.tip(t.zone ? `${ZONES[t.zone].name}: ziehen zum Malen` : 'Ziehen zum Löschen'); }
    if (t.k === 'viertel') { v.ghostBrush(p.x, p.z, 60, t.d ? DISTRICTS[t.d].color : '#f3ecdc'); return this.h.tip(t.d ? `${DISTRICTS[t.d].name}: ziehen zum Malen` : 'Ziehen zum Löschen'); }
    if (t.k === 'bau') { const s = m.spot(t.key, p.x, p.z), d = SVC[t.key]; if (typeof s === 'string') { v.ghostDot(p.x, p.z, d.w / 2, '#ff6a4a'); return this.h.tip(s, true); } const bad = poor(d.cost); v.ghostBuilding(t.key, s.r, !bad, d.range ?? d.drain ?? 0); return this.h.tip(`${d.name}, ${eur(d.cost)}`, bad); }
    if (t.k === 'ausbau') { const e = m.nearestEdge(p.x, p.z, 14); if (e) { v.ghostEdge(e.e.id, '#7fe0c8'); return this.h.tip(e.e.type === t.type ? 'Ist schon ' + ROADS[t.type].name : `${ROADS[e.e.type].name} wird ${ROADS[t.type].name}`, e.e.type === t.type); } return this.h.tip('Straße anklicken'); }
    if (t.k === 'kreuzung') { const n = m.nearestNode(p.x, p.z, 22), ok = n && (m.deg.get(n.id) ?? 0) > 2; if (n) v.ghostDot(n.x, n.z, 14, ok ? '#7fe0c8' : '#ff6a4a'); return this.h.tip(!n ? 'Kreuzung anklicken' : ok ? { frei: 'Rechts vor links', signal: 'Ampel', round: 'Kreisverkehr' }[m.ctrlOf(n.id)] + ', Klick wechselt' : 'Hier kreuzt sich nichts', !!n && !ok); }
    if (t.k === 'abriss') { const b = m.buildings.get(this.h.pick()); if (b) { v.ghostBrush(b.x, b.z, Math.hypot(b.w, b.d) / 2, '#ff6a4a'); return this.h.tip((SVC[b.k]?.name ?? ZONES[b.k as Zone].name) + ' abreißen'); } const e = m.nearestEdge(p.x, p.z, 14); if (e) { v.ghostEdge(e.e.id, '#ff6a4a'); return this.h.tip(ROADS[e.e.type].name + ' samt Häusern abreißen'); } return this.h.tip('Anklicken, was weg soll'); }
    if (t.k === 'linie') { for (const s of this.stops) v.ghostDot(s.x, s.z, 9, '#f0562f'); const s = this.stop(p, t.kind); if (typeof s === 'string') return this.h.tip(s, true); v.ghostDot(s.x, s.z, 9, '#7fe0c8'); this.h.tip(this.stops.length < 2 ? `Halt ${this.stops.length + 1} setzen` : `Halt ${this.stops.length + 1} setzen, Enter schließt ab`); }
  }
}
