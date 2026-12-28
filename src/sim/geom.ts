// Gemeinsame Geometrie für Simulation und Darstellung (ohne Three.js).
import type { Terrain } from './terrain';
import { ROADS, type RoadType } from '../data/roads';

export interface P { x: number; z: number }
export interface RNode { id: number; x: number; z: number; ctrl: 'auto' | 'signal' | 'round'; outside?: boolean }
export interface REdge { id: number; a: number; b: number; cx: number; cz: number; type: RoadType }

/** Abgetastete Kante: Punkte in gleichmäßigem Abstand mit Höhe. */
export interface Curve { n: number; len: number; x: Float32Array; y: Float32Array; z: Float32Array; bridge: boolean; spans: {start:number; end:number}[]; error?: string }

export const clamp = (v: number, a: number, b: number) => (v < a ? a : v > b ? b : v);
export const lerp = (a: number, b: number, t: number) => a + (b - a) * t;
export const smooth = (a: number, b: number, v: number) => { const t = clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
export const dist = (ax: number, az: number, bx: number, bz: number) => Math.hypot(ax - bx, az - bz);

export function rng(seed: number) {
  let s = seed >>> 0;
  const f = () => { s = (s + 0x6d2b79f5) >>> 0; let t = s; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  return { next: f, get state() { return s; }, set state(v: number) { s = v >>> 0; } };
}
export const hash1 = (n: number) => { let t = Math.imul(n ^ 0x9e3779b9, 0x85ebca6b); t ^= t >>> 13; t = Math.imul(t, 0xc2b2ae35); return ((t ^ (t >>> 16)) >>> 0) / 4294967296; };

export const bez = (a: P, c: P, b: P, t: number): P => {
  const u = 1 - t;
  return { x: u * u * a.x + 2 * u * t * c.x + t * t * b.x, z: u * u * a.z + 2 * u * t * c.z + t * t * b.z };
};
/** Kontrollpunkt des Teilstücks t0..t1 (de Casteljau / Blossom). */
export const subCtrl = (a: P, c: P, b: P, t0: number, t1: number): P => {
  const f = (p: number, q: number, r: number) => (1 - t0) * ((1 - t1) * p + t1 * q) + t0 * ((1 - t1) * q + t1 * r);
  return { x: f(a.x, c.x, b.x), z: f(a.z, c.z, b.z) };
};
export function polyline(a: P, c: P, b: P, n = 24): P[] { const o: P[] = []; for (let i = 0; i <= n; i++) o.push(bez(a, c, b, i / n)); return o; }

/** Nächster Kurvenparameter und Abstand zu einem Punkt. */
export function nearestT(a: P, c: P, b: P, x: number, z: number) {
  let bt = 0, bd = Infinity;
  const n = 32;
  for (let i = 0; i <= n; i++) { const p = bez(a, c, b, i / n), d = dist(p.x, p.z, x, z); if (d < bd) { bd = d; bt = i / n; } }
  let step = 1 / n;
  for (let k = 0; k < 8; k++) {
    step /= 2;
    for (const t of [bt - step, bt + step]) if (t >= 0 && t <= 1) { const p = bez(a, c, b, t), d = dist(p.x, p.z, x, z); if (d < bd) { bd = d; bt = t; } }
  }
  return { t: bt, d: bd };
}
/** Schnittparameter zweier Kurven (über Polylinien). */
export function curveHits(a: P, c: P, b: P, a2: P, c2: P, b2: P): { t: number; u: number }[] {
  const n = 24, p = polyline(a, c, b, n), q = polyline(a2, c2, b2, n), out: { t: number; u: number }[] = [];
  for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) {
    const rx = p[i + 1].x - p[i].x, rz = p[i + 1].z - p[i].z, sx = q[j + 1].x - q[j].x, sz = q[j + 1].z - q[j].z;
    const den = rx * sz - rz * sx; if (Math.abs(den) < 1e-9) continue;
    const wx = q[j].x - p[i].x, wz = q[j].z - p[i].z;
    const s = (wx * sz - wz * sx) / den, v = (wx * rz - wz * rx) / den;
    if (s >= 0 && s < 1 && v >= 0 && v < 1) out.push({ t: (i + s) / n, u: (j + v) / n });
  }
  return out;
}

export const BRIDGE_Y = 5;
export const WET = 1.15; // Oberhalb des normalen Springhochwassers
export function nodeY(t: Terrain, x: number, z: number) { const h = t.height(x, z); return h < 0.25 ? BRIDGE_Y : h + 0.3; }

export function sampleCurve(t: Terrain, a: P, c: P, b: P, type: RoadType): Curve {
  const raw = polyline(a, c, b, 48), cum = [0];
  for (let i = 1; i < raw.length; i++) cum.push(cum[i - 1] + dist(raw[i].x, raw[i].z, raw[i - 1].x, raw[i - 1].z));
  const len = Math.max(cum[48], 0.01), n = Math.max(2, Math.ceil(len / 3)) + 1;
  const x = new Float32Array(n), y = new Float32Array(n), z = new Float32Array(n), wet = new Uint8Array(n), g = new Float32Array(n);
  const hw = ROADS[type].w / 2;
  let k = 0, bridge = false;
  for (let i = 0; i < n; i++) {
    const s = (i / (n - 1)) * len;
    while (k < 47 && cum[k + 1] < s) k++;
    const f = clamp((s - cum[k]) / Math.max(cum[k + 1] - cum[k], 1e-6), 0, 1);
    x[i] = lerp(raw[k].x, raw[k + 1].x, f); z[i] = lerp(raw[k].z, raw[k + 1].z, f);
    const dx = raw[k + 1].x - raw[k].x, dz = raw[k + 1].z - raw[k].z, l = Math.hypot(dx, dz) || 1, nx = (-dz / l) * hw, nz = (dx / l) * hw;
    const hm = t.height(x[i], z[i]);
    const left = t.height(x[i] + nx, z[i] + nz), right = t.height(x[i] - nx, z[i] - nz);
    g[i] = Math.max(hm, left, right) + 0.3;
    if (Math.min(hm, left, right) < WET) wet[i] = 1;
  }
  const ya = nodeY(t, a.x, a.z), yb = nodeY(t, b.x, b.z), st = len / (n - 1), lift = ROADS[type].dike ?? 0;
  const spans: Curve['spans'] = [];
  // Deichstraße bleibt Erddamm; jede andere Querung bekommt automatisch eine Brücke – ohne Fehler und ohne Raster-Sprung.
  if (!lift) {
    for (let i = 0; i < n; i++) if (wet[i]) {
      const first = i;
      while (i + 1 < n && wet[i + 1]) i++;
      const start = Math.max(0, first - Math.ceil(5 / st)), end = Math.min(n - 1, i + Math.ceil(5 / st));
      const prev = spans[spans.length - 1];
      if (prev && (start - prev.end) * st < 24) prev.end = end;
      else spans.push({ start, end });
    }
    bridge = spans.length > 0;
  }
  for (let i = 0; i < n; i++) y[i] = g[i] + Math.min(lift, i * st * 0.16, (n - i - 1) * st * 0.16);
  if (bridge) {
    const grade = type === 'schnell' ? 0.06 : 0.09, deckMin = BRIDGE_Y + 0.4;
    // Deck folgt dem höchsten Ufer, steigt aber sanft aus dem Gelände heraus (30 m Übergang).
    for (let i = 0; i < n; i++) for (const { start, end } of spans) {
      if (i >= start && i <= end) y[i] = Math.max(y[i], deckMin, g[i] + 0.55);
      else { const dEnd = (i < start ? start - i : i - end) * st, f = clamp(1 - dEnd / 30, 0, 1), s = f * f * (3 - 2 * f); if (s > 0) y[i] = Math.max(y[i], lerp(y[i], deckMin, s)); }
    }
    for (let pass = 0; pass < 2; pass++) {
      for (let j = 1; j < n; j++) y[j] = Math.max(y[j], y[j - 1] - grade * st);
      for (let j = n - 2; j >= 0; j--) y[j] = Math.max(y[j], y[j + 1] - grade * st);
    }
    for (let p = 0; p < 2; p++) { const rawY = y.slice(); for (let j = 1; j < n - 1; j++) y[j] = Math.max(g[j] + 0.15, (rawY[j - 1] + 2 * rawY[j] + rawY[j + 1]) / 4); }
    // Enden weich an die Knotenhöhen angleichen statt harter Kante.
    const blend = Math.min(n - 1, Math.max(2, Math.round(18 / st)));
    for (let j = 0; j < blend; j++) { const f = j / blend, s = f * f * (3 - 2 * f); y[j] = lerp(ya, y[j], s); }
    for (let j = 0; j < blend; j++) { const i = n - 1 - j, f = j / blend, s = f * f * (3 - 2 * f); y[i] = lerp(yb, y[i], s); }
  }
  y[0] = ya; y[n - 1] = yb;
  return { n, len, x, y, z, bridge, spans };
}
export function curveAt(c: Curve, s: number) {
  const f = clamp(s / c.len, 0, 1) * (c.n - 1), i = Math.min(c.n - 2, Math.floor(f)), k = f - i;
  const dx = c.x[i + 1] - c.x[i], dz = c.z[i + 1] - c.z[i], l = Math.hypot(dx, dz) || 1;
  return { x: c.x[i] + dx * k, y: lerp(c.y[i], c.y[i + 1], k), z: c.z[i] + dz * k, dx: dx / l, dz: dz / l };
}

/** Gedrehtes Rechteck. rot dreht die lokale +z-Achse (Front) zur Straße. */
export interface Rect { x: number; z: number; rot: number; w: number; d: number }
export function corners(r: Rect): P[] {
  const s = Math.sin(r.rot), c = Math.cos(r.rot), w = r.w / 2, d = r.d / 2;
  return [[-w, -d], [w, -d], [w, d], [-w, d]].map(([lx, lz]) => ({ x: r.x + lx * c + lz * s, z: r.z - lx * s + lz * c }));
}
export function rectsOverlap(a: Rect, b: Rect, slack = 0.4): boolean {
  const dx = b.x - a.x, dz = b.z - a.z;
  const ax = [[Math.cos(a.rot), -Math.sin(a.rot)], [Math.sin(a.rot), Math.cos(a.rot)]], bx = [[Math.cos(b.rot), -Math.sin(b.rot)], [Math.sin(b.rot), Math.cos(b.rot)]];
  const ha = [a.w / 2, a.d / 2], hb = [b.w / 2, b.d / 2];
  for (const [ux, uz] of [...ax, ...bx]) {
    const ra = ha[0] * Math.abs(ax[0][0] * ux + ax[0][1] * uz) + ha[1] * Math.abs(ax[1][0] * ux + ax[1][1] * uz);
    const rb = hb[0] * Math.abs(bx[0][0] * ux + bx[0][1] * uz) + hb[1] * Math.abs(bx[1][0] * ux + bx[1][1] * uz);
    if (Math.abs(dx * ux + dz * uz) > ra + rb - slack) return false;
  }
  return true;
}
export function pointRectDist(r: Rect, x: number, z: number) {
  const s = Math.sin(r.rot), c = Math.cos(r.rot), dx = x - r.x, dz = z - r.z;
  return Math.hypot(Math.max(0, Math.abs(dx * c - dz * s) - r.w / 2), Math.max(0, Math.abs(dx * s + dz * c) - r.d / 2));
}
export function hitsRoad(r: Rect, c: Curve, hw: number) {
  const reach = Math.hypot(r.w, r.d) / 2 + hw + 3;
  for (let i = 0; i < c.n; i++) if (Math.abs(c.x[i] - r.x) < reach && Math.abs(c.z[i] - r.z) < reach && pointRectDist(r, c.x[i], c.z[i]) < hw - 0.3) return true;
  return false;
}

/** Räumlicher Index über ein grobes Raster. */
export class Grid {
  private m = new Map<number, Set<number>>();
  constructor(private s = 48) {}
  private each(x: number, z: number, r: number, f: (k: number) => void) {
    const a = Math.floor((x - r) / this.s), b = Math.floor((x + r) / this.s), c = Math.floor((z - r) / this.s), d = Math.floor((z + r) / this.s);
    for (let i = a; i <= b; i++) for (let j = c; j <= d; j++) f((i + 500) * 1000 + j + 500);
  }
  add(id: number, x: number, z: number, r: number) { this.each(x, z, r, k => { let s = this.m.get(k); if (!s) this.m.set(k, (s = new Set())); s.add(id); }); }
  del(id: number, x: number, z: number, r: number) { this.each(x, z, r, k => { this.m.get(k)?.delete(id); }); }
  near(x: number, z: number, r: number): Set<number> { const o = new Set<number>(); this.each(x, z, r, k => { const s = this.m.get(k); if (s) for (const i of s) o.add(i); }); return o; }
}
